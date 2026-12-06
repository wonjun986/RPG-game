using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Save;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Fx;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 절망의 언덕 추격 구간 끝의 제단. 톱날에 쫓겨 도착해 [Z]로 손을 얹으면:
    //  1) 룬이 타오르며 땅이 울리고, 추격이 끝난다.
    //  1-1) 톱날 무리는 느려지며 물러나 사라진다(HillEscape.StopChase).
    //  2) 제단 앞 네크로시아가 선 땅(lift_top)만 돌기둥(lift_pillar)을 밀어 올리며 천천히 솟는다(제단은 땅에 그대로 남는다).
    //     카메라도 함께 오른다.
    //  3) 어느 높이에서 카메라는 멈추고 땅이 확 가속해 화면 위로 날아간다. 네크로시아가 화면 밖으로 빠지면
    //     암전 → onReachedTop(결전장: 왕좌의 루나벨과 마주하는 등장 연출).
    // 그림: Art/Props/Hill/Altar/{Idle,Active}, Art/Props/Hill/Lift/{lift_top, lift_pillar, Burst}.
    // 없으면 언덕 소품(hill_pillar_mid, hill_ledge_b)과 코드로 칠한 돌기둥으로 대신한다.
    public class HillAltar : MonoBehaviour
    {
        public const string AltarFolder = "Art/Props/Hill/Altar/";
        public const string LiftFolder = "Art/Props/Hill/Lift/";
        private const string HillPropFolder = "Art/Props/Hill/";

        private const float AltarHeight = 2.2f;          // 제단 몸체 키
        private const float AltarBodyFraction = 160f / 340f; // 제단 칸(272x340) 중 몸체가 차지하는 높이(위쪽은 작동할 때 솟는 빛)
        private const float LiftWidth = 5f;
        private const float AltarOffsetX = LiftWidth * 0.5f + 1.7f; // 제단은 솟는 땅 오른쪽 맨땅에 선다(오브젝트 원점 = 솟는 땅 가운데)
        private const float StandMargin = 0.45f;        // 솟는 땅 가장자리에서 이만큼 안쪽에 서야 함께 오른다
        private const float LiftTopInset = 0.07f;       // 발판 그림 위 끝에서 밟는 면까지(그림 높이 비율)
        private const float RiseHeight = 5f;            // 천천히 솟는 높이(이후 화면 위로 날아간다)
        private const float RiseDelay = 0.9f;
        private const float RiseTime = 3.5f;
        private const float LaunchStartSpeed = 3f;
        private const float LaunchAcceleration = 45f;
        private const float LaunchMaxSpeed = 40f;
        private const float FrameRate = 8f;
        private static readonly Color PillarColor = new Color(0.17f, 0.06f, 0.07f);
        private static readonly Color RuneColor = new Color(1f, 0.25f, 0.3f);

        private Character player;
        private NpcDialogueUI dialogueUI;
        private HillEscape escape;
        private Action onReachedTop;
        private float floorY;

        private Transform lift;
        private Transform altarRoot;
        private SpriteRenderer altar;
        private Sprite[] idleFrames, activeFrames, burstFrames;
        private UnityEngine.Rendering.Universal.Light2D glow;
        private TextMesh prompt;
        private ParticleSystem dust;
        private bool used;

        private static Sprite solidSprite;

        public static HillAltar Spawn(Transform parent, Character target, NpcDialogueUI dialogue, HillEscape chase,
            float x, float mapFloorY, Action reachedTop)
        {
            var go = new GameObject("HillAltar");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, mapFloorY, 0f);
            var altar = go.AddComponent<HillAltar>();
            altar.player = target;
            altar.dialogueUI = dialogue;
            altar.escape = chase;
            altar.floorY = mapFloorY;
            altar.onReachedTop = reachedTop;
            altar.Build();
            return altar;
        }

        // ---------------- 세우기 ----------------

        private void Build()
        {
            idleFrames = LoadSorted(AltarFolder + "Idle");
            activeFrames = LoadSorted(AltarFolder + "Active");
            burstFrames = LoadSorted(LiftFolder + "Burst");

            // 제단은 땅에 고정, 솟는 부분(발판·돌기둥)만 lift 아래에 모은다. lift의 높이 = 지금까지 솟은 높이(처음 0 = 밟는 면이 땅과 같다).
            lift = new GameObject("Lift").transform;
            lift.SetParent(transform, false);

            // 땅속은 가린다: 바닥 줄 아래를 덮는 SpriteMask. 솟는 부분만 "가림판 밖에서만 보이기"로 둔다.
            var maskGO = new GameObject("GroundMask", typeof(SpriteMask));
            maskGO.transform.SetParent(transform, false);
            var mask = maskGO.GetComponent<SpriteMask>();
            mask.sprite = Solid();
            maskGO.transform.localScale = new Vector3(LiftWidth + 2f, 40f, 1f);
            maskGO.transform.localPosition = new Vector3(0f, -20f - 0.02f, 0f);

            // 발판 윗면.
            var topSprite = Resources.Load<Sprite>(LiftFolder + "lift_top");
            float inset = LiftTopInset;
            if (topSprite == null)
            {
                topSprite = Resources.Load<Sprite>(HillPropFolder + "hill_ledge_b");
                if (topSprite != null) inset = 31f / topSprite.rect.height;
            }
            float slabBottom = -1.2f;
            if (topSprite != null)
            {
                var slab = NewSprite("LiftTop", topSprite, lift, -4);
                float s = LiftWidth / topSprite.bounds.size.x;
                slab.transform.localScale = new Vector3(s, s, 1f);
                float height = topSprite.bounds.size.y * s;
                float surfaceAboveBottom = height * (1f - inset);
                // 피벗은 아래 가운데라고 보고, 밟는 면이 lift 원점에 오게 내린다.
                float pivotFromBottom = topSprite.pivot.y / topSprite.pixelsPerUnit * s;
                slab.transform.localPosition = new Vector3(0f, -surfaceAboveBottom + pivotFromBottom, 0f);
                slab.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
                slabBottom = -surfaceAboveBottom * 0.45f;
            }

            // 발판 아래 돌기둥: 솟은 높이만큼 드러난다(미리 끝까지 길게 깔아 두고 땅속은 가린다).
            var pillar = NewPillar("LiftPillar", lift, LiftWidth * 0.82f, 70f, -5); // 화면 위로 날아가는 동안에도 땅까지 이어지게 길게
            pillar.transform.localPosition = new Vector3(0f, slabBottom, 0f); // 발판 뒤(정렬 -5)에서 발판 가운데 높이부터 뻗는다
            pillar.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;

            // 제단: 솟는 땅 오른쪽 맨땅 위, 아래 가운데가 바닥에 닿는다. 솟지 않는다.
            altarRoot = new GameObject("AltarRoot").transform;
            altarRoot.SetParent(transform, false);
            altarRoot.localPosition = new Vector3(AltarOffsetX, 0f, 0f);
            var altarSprite = idleFrames.Length > 0 ? idleFrames[0] : Resources.Load<Sprite>(HillPropFolder + "hill_pillar_mid");
            altar = NewSprite("Altar", altarSprite, altarRoot, -3);
            if (altarSprite != null)
            {
                float body = idleFrames.Length > 0 ? altarSprite.bounds.size.y * AltarBodyFraction : altarSprite.bounds.size.y;
                float s = AltarHeight / body;
                altar.transform.localScale = new Vector3(s, s, 1f);
                if (idleFrames.Length == 0) altar.color = new Color(1f, 0.75f, 0.78f);
            }
            glow = SceneLighting.AddPointLight(altarRoot, new Vector3(0f, AltarHeight * 0.6f, 0f), RuneColor, 3.2f, 0.9f);

            BuildPrompt();
            dust = MakeDust();
        }

        private void BuildPrompt()
        {
            var go = new GameObject("AltarPrompt");
            go.transform.SetParent(altarRoot, false);
            go.transform.localPosition = new Vector3(-0.6f, AltarHeight + 0.7f, 0f);
            prompt = go.AddComponent<TextMesh>();
            prompt.text = "[Z] 제단에 손을 얹는다";
            prompt.characterSize = 0.08f;
            prompt.fontSize = 42;
            prompt.alignment = TextAlignment.Center;
            prompt.anchor = TextAnchor.MiddleCenter;
            prompt.color = Color.white;
            InteractPromptStyle.Apply(prompt);
            go.SetActive(false);
        }

        // ---------------- 작동 ----------------

        private void Update()
        {
            if (used) return;
            if (idleFrames.Length > 0) altar.sprite = idleFrames[Mathf.FloorToInt(Time.time * FrameRate * 0.5f) % idleFrames.Length];
            if (glow != null) glow.intensity = 0.8f + 0.25f * Mathf.Sin(Time.time * 2.2f);

            // 솟는 땅 위(제단 바로 앞)에 서 있을 때만 손을 얹을 수 있다.
            float px = player != null ? player.transform.position.x - transform.position.x : 999f;
            bool inRange = player != null && !player.IsDead
                && px > -LiftWidth * 0.5f && px < AltarOffsetX - 0.6f
                && player.transform.position.y < floorY + 1.5f;
            if (prompt != null && prompt.gameObject.activeSelf != inRange) prompt.gameObject.SetActive(inRange);
            if (!inRange || ScreenFade.Busy) return;

            var keyboard = Keyboard.current;
            if (KeyBindings.InteractPressed(keyboard)) StartCoroutine(Activate());
        }

        private IEnumerator Activate()
        {
            used = true;
            if (prompt != null) prompt.gameObject.SetActive(false);

            var movement = player.GetComponent<CharacterMovement2D>();
            var body = player.GetComponent<Rigidbody2D>();
            if (movement != null)
            {
                movement.SetCutsceneLocked(true);
                movement.Face(Vector2.right);
            }
            escape?.StopChase();
            StartCoroutine(StepOntoLift(body));

            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            dialogueUI?.ShowNecrosia("...제단이 반응한다. 땅이 울린다!");
            follow?.Shake(RiseDelay, 0.12f);
            if (glow != null) glow.intensity = 2.2f;

            // 룬이 타오른다.
            float t0 = 0f;
            while (t0 < RiseDelay)
            {
                ShowActiveFrame(t0);
                t0 += Time.deltaTime;
                yield return null;
            }
            StartCoroutine(Burst());

            // 1) 땅이 천천히 솟는다: 발판·제단·네크로시아가 함께 오르고, 카메라도 같은 만큼 오른다.
            float gravity = body != null ? body.gravityScale : 0f;
            if (body != null) { body.gravityScale = 0f; body.linearVelocity = Vector2.zero; }
            float camStart = Camera.main != null ? Camera.main.transform.position.y : floorY + 2.4f;
            float risen = 0f;
            float t = 0f;
            for (; t < RiseTime; t += Time.deltaTime)
            {
                float k = t / RiseTime;
                float h = RiseHeight * k * k * (3f - 2f * k) * 0.85f + RiseHeight * 0.15f * k; // 끝에서도 멈추지 않고 계속 오른다
                MoveLift(h - risen, body);
                risen = h;
                follow?.OverrideViewY(camStart + h);
                ShowActiveFrame(RiseDelay + t);
                if (dust != null && UnityEngine.Random.value < Time.deltaTime * 30f) dust.Emit(1);
                if (follow != null && UnityEngine.Random.value < Time.deltaTime * 2f) follow.Shake(0.25f, 0.06f);
                if (t > 1.6f && dialogueUI != null && !dialogueUI.IsBusy) dialogueUI.Hide();
                yield return null;
            }
            dialogueUI?.Hide();

            // 2) 카메라는 그 자리에 남고, 땅이 확 가속해 화면 위로 날아가 사라진다.
            float camY = camStart + risen;
            follow?.OverrideViewY(camY);
            follow?.Shake(0.5f, 0.2f);
            if (dust != null) dust.Emit(40);
            float viewTop = camY + (Camera.main != null ? Camera.main.orthographicSize : 4f);
            float speed = LaunchStartSpeed;
            bool fading = false;
            for (float lt = 0f; lt < 2.5f; lt += Time.deltaTime)
            {
                speed = Mathf.Min(speed + LaunchAcceleration * Time.deltaTime, LaunchMaxSpeed);
                MoveLift(speed * Time.deltaTime, body);
                ShowActiveFrame(RiseDelay + t + lt);
                if (dust != null && UnityEngine.Random.value < Time.deltaTime * 60f) dust.Emit(1);
                // 네크로시아가 화면 위로 빠져나가면 암전을 건다(암전되는 동안에도 계속 날아간다).
                if (!fading && player != null && player.transform.position.y > viewTop + 0.5f)
                {
                    fading = true;
                    if (body != null) body.gravityScale = gravity;
                    // 암전된 순간 결전장으로: 왕좌의 루나벨과 마주하는 등장 연출이 이어진다. 잠금은 그 연출이 다시 건다.
                    ScreenFade.Run(() =>
                    {
                        if (movement != null) movement.SetCutsceneLocked(false);
                        follow?.ClearViewOverride();
                        onReachedTop?.Invoke();
                    }, 0.7f, 0.6f, 0.6f);
                }
                yield return null;
            }
        }

        // 제단 쪽으로 너무 붙어 섰으면 솟는 땅 안쪽으로 살짝 옮겨 세운다(룬이 타오르는 동안).
        private IEnumerator StepOntoLift(Rigidbody2D body)
        {
            if (player == null) yield break;
            float half = LiftWidth * 0.5f - StandMargin;
            float fromX = player.transform.position.x;
            float toX = Mathf.Clamp(fromX, transform.position.x - half, transform.position.x + half);
            if (Mathf.Abs(toX - fromX) < 0.01f) yield break;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                var p = player.transform.position;
                p.x = Mathf.Lerp(fromX, toX, Mathf.SmoothStep(0f, 1f, t / 0.35f));
                player.transform.position = p;
                if (body != null) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                yield return null;
            }
            var end = player.transform.position;
            end.x = toX;
            player.transform.position = end;
        }

        private void MoveLift(float delta, Rigidbody2D body)
        {
            lift.localPosition += new Vector3(0f, delta, 0f);
            if (player != null) player.transform.position += new Vector3(0f, delta, 0f);
            if (body != null) body.linearVelocity = Vector2.zero;
        }

        private void ShowActiveFrame(float t)
        {
            if (activeFrames.Length > 0) altar.sprite = activeFrames[Mathf.FloorToInt(t * FrameRate) % activeFrames.Length];
            else if (idleFrames.Length == 0) altar.color = Color.Lerp(new Color(1f, 0.75f, 0.78f), new Color(1f, 0.45f, 0.5f), Mathf.PingPong(t * 3f, 1f));
        }

        // 땅이 갈라지며 돌조각이 튄다(그림이 없으면 먼지만).
        private IEnumerator Burst()
        {
            if (dust != null) dust.Emit(30);
            if (burstFrames.Length == 0) yield break;
            var sr = NewSprite("Burst", burstFrames[0], transform, -1);
            float s = (LiftWidth + 1f) / burstFrames[0].bounds.size.x;
            sr.transform.localScale = new Vector3(s, s, 1f);
            for (int i = 0; i < burstFrames.Length; i++)
            {
                sr.sprite = burstFrames[i];
                yield return new WaitForSeconds(0.07f);
            }
            Destroy(sr.gameObject);
        }

        // 솟는 땅 가장자리에서 떨어지는 흙먼지·돌가루.
        private ParticleSystem MakeDust()
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.2f, 0.2f, 0.9f), new Color(0.6f, 0.15f, 0.18f, 0.8f));
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(LiftWidth, 0.2f, 0.1f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FxUtil.MaterialFor(FxUtil.SoftCircle);
            renderer.sortingOrder = 4;
            return ps;
        }

        // ---------------- 그림 ----------------

        private static SpriteRenderer NewSprite(string name, Sprite sprite, Transform parent, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        // 위 끝이 원점에 오고 아래로 height만큼 뻗는 돌기둥. lift_pillar 그림이 있으면 세로로 이어 붙이고, 없으면 단색.
        private static SpriteRenderer NewPillar(string name, Transform parent, float width, float height, int order)
        {
            var sprite = Resources.Load<Sprite>(LiftFolder + "lift_pillar");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var holder = new GameObject("Tiles");
            holder.transform.SetParent(go.transform, false);
            var sr = holder.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            if (sprite != null)
            {
                // 그림 폭을 width에 맞추고, 세로는 Tiled로 이어 붙인다.
                float s = width / sprite.bounds.size.x;
                sr.sprite = sprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(sprite.bounds.size.x, height / s);
                holder.transform.localScale = new Vector3(s, s, 1f);
                // Tiled도 그림의 피벗을 기준으로 그려진다: 위 끝이 원점에 오도록 피벗 위쪽 길이만큼 내린다.
                float pivotNorm = sprite.pivot.y / sprite.rect.height;
                holder.transform.localPosition = new Vector3(0f, -(1f - pivotNorm) * height, 0f);
            }
            else
            {
                sr.sprite = Solid();
                sr.color = PillarColor;
                holder.transform.localScale = new Vector3(width, height, 1f);
                holder.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);
            }
            return sr;
        }

        // 1x1유닛 흰 사각형(가운데 기준).
        private static Sprite Solid()
        {
            if (solidSprite != null) return solidSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            solidSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return solidSprite;
        }

        private static Sprite[] LoadSorted(string path)
        {
            var frames = Resources.LoadAll<Sprite>(path) ?? new Sprite[0];
            Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }
    }
}
