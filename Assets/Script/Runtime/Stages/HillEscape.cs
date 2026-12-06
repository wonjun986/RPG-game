using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Fx;
using Aethoria.Monsters;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 절망의 언덕 추격전: 맵 끝의 제단(HillAltar)까지 달아나는 탈출 구간. 제단을 작동시키면 StopChase로 추격이 끝난다.
    //  - 붉은 톱날 무리: 루나벨이 풀어 놓은 원형 톱날 여러 개가 바닥부터 머리 위까지 층층이 겹쳐 왼쪽에서 굴러온다.
    //    맨 앞 톱날 줄(sawFront)에 닿으면 그 자리에서 쓰러지고 추격을 처음부터 다시 한다(톱날 사이로 빠져나갈 수는 없다).
    //    톱날은 네크로시아보다 조금 느리지만, 화면 왼쪽 밖으로 너무 멀어지면 빠르게 따라붙어 늘 화면 왼쪽 끝에 보인다.
    //  - 피의 가시: 달려갈 자리를 미리 읽어 바닥에 붉은 띠를 깔고, 잠시 뒤 가시 무더기가 솟는다(점프로 넘거나 윗길로 피한다).
    //    맞으면 체력이 깎이고 잠깐 멈칫해 그만큼 톱날이 가까워진다.
    //  - 제단이 작동하면(StopChase) onCleared로 알려서, 이후 보스전에서 쓰러지면 결전장 입구에서 다시 시작하게 한다.
    //    (goalX를 넘으면 톱날이 물러나는 길도 남아 있지만, 맵 끝 벽 때문에 지금은 쓰이지 않는다.)
    // 톱날 그림: Art/Props/Hill/Saw/saw_blade(정면에서 본 톱날 한 장, 코드로 돌린다). 없으면 코드로 그린 톱날을 쓴다.
    public class HillEscape : MonoBehaviour
    {
        // 톱날 무리
        private const float SawStartBehind = 4f;      // 추격이 시작될 때 맵 왼쪽 끝에서 이만큼 더 뒤에서 나온다
        private const float SawSpeed = 3.3f;          // 네크로시아 달리기(4)보다 조금 느리다
        private const float SawCatchUpSpeed = 6.5f;
        private const float SawCatchUpGap = 7.5f;     // 이보다 멀어지면(화면 왼쪽 밖) 빠르게 따라붙는다
        private const float SawSpeedChange = 6f;      // 따라붙기 속도와 평소 속도 사이를 이만큼(초당) 부드럽게 오간다
        private const float SawBite = 0.35f;          // 맨 앞 톱날 끝보다 이만큼 더 들어오면 잡힌 것으로 본다
        private const int SawSortingOrder = 30;
        private const string SawArtPath = "Art/Props/Hill/Saw/saw_blade";
        private static readonly Color SawGlowColor = new Color(1f, 0.22f, 0.25f);

        // 톱날 배치(맨 앞 줄 기준): 반지름, 바닥에서 중심까지 높이, 앞 줄에서 뒤로 물러난 거리, 위아래 흔들림 폭.
        // 바닥부터 윗길 발판(약 7유닛)까지 층층이 덮는다. 앞에 큰 것, 뒤에 작은 것이 겹쳐 무리처럼 보인다.
        private static readonly (float Radius, float Height, float Back, float Bob)[] SawLayout =
        {
            (1.55f, 1.25f, 0.00f, 0.05f),  // 바닥을 긁으며 구르는 큰 톱날(불똥)
            (1.15f, 3.45f, 0.55f, 0.30f),
            (1.35f, 5.55f, 0.15f, 0.35f),
            (0.95f, 7.55f, 0.90f, 0.30f),
            (1.05f, 2.20f, 2.30f, 0.25f),  // 뒤에서 따라오는 작은 톱날들
            (0.85f, 4.60f, 2.70f, 0.30f),
            (1.20f, 0.95f, 3.60f, 0.05f),
            (0.80f, 6.70f, 3.20f, 0.30f),
        };

        private struct Saw
        {
            public Transform Root;
            public SpriteRenderer Sr;
            public float Radius, Height, Back, Bob, Spin, Phase;
            public Color Tint;
        }

        // 피의 가시
        private const float FirstAttackDelay = 2.2f;
        private const float AttackInterval = 1.6f;
        private const float HitDamageRatio = 0.12f;   // 맞을 때마다 최대 체력의 12%

        private const float ThornWarnTime = 0.75f;
        private const float ThornLead = 0.75f;        // 달리는 속도로 이 시간 뒤에 있을 자리를 노린다
        private const float ThornClusterWidth = 1.9f;
        private const float ThornHitHeight = 1.9f;
        private const float ThornFrameDuration = 0.05f;
        private const float ThornHold = 0.3f;
        private const float ThornFade = 0.2f;
        private const float ThornGroundLinePx = 37f;

        private Character player;
        private Collider2D playerCollider;
        private Rigidbody2D playerBody;
        private NpcDialogueUI dialogueUI;
        private float mapLeft, goalX, floorY;
        private Action onCleared;

        private bool running, finished;
        private float sawFront;            // 맨 앞 톱날의 오른쪽 끝(x)
        private float sawSpeed = SawSpeed;
        private float spinScale = 1f;      // 굴러들 때 빨라지고, 물러날 때 느려진다
        private float sawAlpha = 1f;
        private Transform sawRoot;
        private Saw[] saws;
        private ParticleSystem sparks;
        private UnityEngine.Rendering.Universal.Light2D sawLight;
        private Sprite[] thornFrames;
        private Coroutine attackLoop;

        private static Sprite proceduralSaw;

        // 언덕에 들어서면 톱날이 몰아치기 전에 주고받는 대사([Z]로 넘긴다). 조작은 잠겨 있다.
        // 한 번 본 뒤(추격 중 쓰러져 다시 할 때)는 건너뛰고 바로 톱날이 몰아친다.
        private static readonly (bool Necrosia, string Text)[] OpeningLines =
        {
            (false, "...또 왔구나, 사신. 이번엔 어디까지 달아날 수 있을까?"),
            (true, "루나벨... 어디 숨어 있지. 모습을 드러내라."),
            (false, "후후, 성급하긴. 난 이 언덕 꼭대기에서 기다릴게. 살아서 올라온다면 말이지."),
            (false, "자, 그럼... 내 붉은 톱날들이 노래하는 소리를 들어 봐."),
        };
        private const string LunabelNextHint = "   <color=#E07A8A>[Z]</color>";
        private const string NecrosiaNextHint = "   <color=#B98CE8>[Z]</color>";
        private const float SurgeTime = 0.9f;          // 대사 뒤 톱날 무리가 화면 왼쪽 밖에서 확 굴러드는 시간
        private const float SurgeFromBehind = 14f;     // 이만큼 더 뒤에서 출발해 SawStartBehind 자리까지 굴러온다

        private bool skipOpeningTalk;
        private Action onOpeningTalkShown;

        public void SetOpeningTalk(bool skip, Action shown)
        {
            skipOpeningTalk = skip;
            onOpeningTalkShown = shown;
        }

        public void Initialize(Character target, NpcDialogueUI dialogue, float left, float arenaX, float mapFloorY, Action cleared)
        {
            player = target;
            playerCollider = target != null ? target.GetComponent<Collider2D>() : null;
            playerBody = target != null ? target.GetComponent<Rigidbody2D>() : null;
            dialogueUI = dialogue;
            mapLeft = left;
            goalX = arenaX;
            floorY = mapFloorY;
            onCleared = cleared;
            thornFrames = LoadSorted(FinalBossAI.BloodThornPath);
        }

        private IEnumerator Start()
        {
            var movement = player != null ? player.GetComponent<CharacterMovement2D>() : null;
            if (movement != null) movement.SetCutsceneLocked(true);

            // 1) 톱날이 오기 전: 루나벨의 목소리와 대사를 주고받는다.
            if (!skipOpeningTalk && dialogueUI != null)
            {
                yield return null; // 언덕을 짓는 프레임의 입력이 첫 줄을 넘기지 않게
                foreach (var line in OpeningLines)
                {
                    if (line.Necrosia) dialogueUI.ShowNecrosia(line.Text + NecrosiaNextHint);
                    else dialogueUI.ShowLunabel(line.Text + LunabelNextHint);
                    while (!NpcDialogueUI.AdvancePressed(Keyboard.current))
                    {
                        if (IsPlayerGone()) yield break;
                        yield return null;
                    }
                }
                dialogueUI.Hide();
                onOpeningTalkShown?.Invoke();
            }
            if (finished || IsPlayerGone()) yield break;

            // 2) 톱날이 몰아친다: 땅이 울리고, 화면 왼쪽 밖에서 톱날 무리가 확 굴러든다.
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            follow?.Shake(SurgeTime + 0.4f, 0.15f);
            float start = mapLeft - SawStartBehind - SurgeFromBehind;
            float end = mapLeft - SawStartBehind;
            sawFront = start;
            spinScale = 1.6f; // 굴러드는 동안은 더 빨리 돈다
            BuildSaws();
            dialogueUI?.ShowNecrosia("...뒤에서 쇳소리가 몰려온다. 톱날이다, 달려야 한다!");
            for (float t = 0f; t < SurgeTime; t += Time.deltaTime)
            {
                float k = t / SurgeTime;
                sawFront = Mathf.Lerp(start, end, 1f - (1f - k) * (1f - k));
                yield return null; // 위치·회전은 Update의 UpdateSaws가 그린다
            }
            sawFront = end;
            spinScale = 1f;

            // 3) 도망친다.
            if (movement != null) movement.SetCutsceneLocked(false);
            running = true;
            attackLoop = StartCoroutine(AttackLoop());
            StartCoroutine(TremorLoop());

            yield return WaitLine(1.4f);
            if (!finished) dialogueUI?.Hide();
        }

        // ── 땅울림: 루나벨에게 가까워질수록 땅이 더 자주, 더 세게 흔들린다 ──
        // 진행도(맵 왼쪽 0 → 결전장 입구 1)에 따라 간격이 TremorIntervalFar→Near로 줄고 흔들림·소리가 커진다.
        // 한 번 울릴 때마다 화면 위에서 돌 부스러기가 떨어지고, 발밑 몇 군데서 먼지가 피어오른다(피해 없음, 연출만).
        private const float TremorFirstDelay = 2.5f;
        private const float TremorIntervalFar = 8.5f, TremorIntervalNear = 3.8f;
        private static readonly Color RockColorA = new Color(0.32f, 0.2f, 0.2f, 1f);
        private static readonly Color RockColorB = new Color(0.18f, 0.1f, 0.11f, 1f);
        private static readonly Color DustColorA = new Color(0.55f, 0.36f, 0.34f, 0.55f);
        private static readonly Color DustColorB = new Color(0.36f, 0.2f, 0.22f, 0.45f);

        private IEnumerator TremorLoop()
        {
            yield return new WaitForSeconds(TremorFirstDelay);
            while (running && !finished && !IsPlayerGone())
            {
                float k = Progress();
                Tremor(k);
                float wait = Mathf.Lerp(TremorIntervalFar, TremorIntervalNear, k) + UnityEngine.Random.Range(-0.8f, 0.8f);
                yield return new WaitForSeconds(wait);
            }
        }

        private float Progress()
        {
            if (player == null || goalX <= mapLeft) return 0f;
            return Mathf.Clamp01((player.transform.position.x - mapLeft) / (goalX - mapLeft));
        }

        private void Tremor(float k)
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.GetComponent<CameraFollow>()?.Shake(Mathf.Lerp(0.7f, 1.3f, k), Mathf.Lerp(0.07f, 0.2f, k));
            SfxPlayer.TryPlay(SfxPlayer.HillTremor, Mathf.Lerp(0.45f, 0.95f, k));

            float halfW = cam.orthographicSize * cam.aspect;
            float camX = cam.transform.position.x;
            float top = cam.transform.position.y + cam.orthographicSize + 0.4f;

            // 돌 부스러기: 화면 위 여러 자리에서 우수수 떨어진다.
            int clumps = Mathf.RoundToInt(Mathf.Lerp(4f, 8f, k));
            for (int i = 0; i < clumps; i++)
            {
                float x = camX + UnityEngine.Random.Range(-halfW, halfW);
                FxUtil.Burst(new Vector3(x, top, 0f), new FxUtil.BurstSpec
                {
                    count = UnityEngine.Random.Range(3, 7), lifeMin = 1.4f, lifeMax = 2.2f, speedMin = 0.3f, speedMax = 1.6f,
                    sizeMin = 0.07f, sizeMax = 0.2f, sizeEnd = 0.9f, gravity = 0.9f,
                    arcStart = 240f, arc = 60f, radius = 0.5f,
                    colorA = RockColorA, colorB = RockColorB, texture = FxUtil.Gem, sortingOrder = 6,
                });
            }

            // 발밑 먼지: 바닥 몇 군데서 낮게 피어오른다.
            int puffs = Mathf.RoundToInt(Mathf.Lerp(3f, 6f, k));
            for (int i = 0; i < puffs; i++)
            {
                float x = camX + UnityEngine.Random.Range(-halfW * 0.95f, halfW * 0.95f);
                FxUtil.Burst(new Vector3(x, floorY + 0.05f, 0f), new FxUtil.BurstSpec
                {
                    count = 8, lifeMin = 0.7f, lifeMax = 1.3f, speedMin = 0.4f, speedMax = 1.4f,
                    sizeMin = 0.35f, sizeMax = 0.8f, sizeEnd = 2.4f, gravity = -0.03f, drag = 1.5f,
                    arcStart = 20f, arc = 140f, radius = 0.6f,
                    colorA = DustColorA, colorB = DustColorB, texture = FxUtil.SoftCircle, sortingOrder = 3,
                });
            }
        }

        private IEnumerator WaitLine(float hold)
        {
            float t = 0f;
            while (dialogueUI != null && dialogueUI.IsBusy && t < 6f) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(hold);
        }

        private bool IsPlayerGone() => player == null || player.IsDead;

        // 제단이 작동했다: 가시를 멈추고 추격을 끝낸다.
        public void StopChase()
        {
            if (finished) return;
            finished = true;
            if (attackLoop != null) StopCoroutine(attackLoop);
            onCleared?.Invoke();
            // 땅이 솟기 시작하면 톱날은 힘을 잃고 물러나 사라진다.
            running = false;
            if (sawRoot != null) StartCoroutine(Recede());
        }

        private void Update()
        {
            if (running && !finished)
            {
                if (IsPlayerGone())
                {
                    running = false;
                    if (attackLoop != null) StopCoroutine(attackLoop);
                    if (sparks != null) sparks.Stop();
                }
                else if (player.transform.position.x >= goalX)
                {
                    Finish();
                }
                else
                {
                    float px = player.transform.position.x;
                    float targetSpeed = px - sawFront > SawCatchUpGap ? SawCatchUpSpeed : SawSpeed;
                    sawSpeed = Mathf.MoveTowards(sawSpeed, targetSpeed, SawSpeedChange * Time.deltaTime);
                    sawFront = Mathf.Min(sawFront + sawSpeed * Time.deltaTime, goalX - 0.5f);
                    spinScale = sawSpeed / SawSpeed;

                    float back = playerCollider != null ? playerCollider.bounds.min.x : px;
                    if (back < sawFront - SawBite)
                    {
                        // 톱날에 걸림: 불사의 가호도 버티지 못하는 확정 피해(최대 체력의 10배).
                        player.TakeDamage(player.MaxHp * 10f, new Vector2(sawFront, player.transform.position.y), hitReaction: false);
                        if (sparks != null) sparks.Emit(40);
                    }
                }
            }
            UpdateSaws(); // 대사 중·굴러드는 중·물러나는 중에도 계속 돈다
        }

        private void Finish()
        {
            finished = true;
            running = false;
            if (attackLoop != null) StopCoroutine(attackLoop);
            onCleared?.Invoke();
            StartCoroutine(Recede());
        }

        // 추격이 끝나면 톱날이 느려지며 뒤로 굴러가 흐려진다.
        private IEnumerator Recede()
        {
            if (sparks != null) sparks.Stop();
            const float time = 1.4f;
            float startFront = sawFront;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = t / time;
                sawFront = startFront - 7f * k * k;
                spinScale = Mathf.Lerp(1f, 0.15f, k);
                sawAlpha = 1f - k * k;
                yield return null;
            }
            if (sawRoot != null) Destroy(sawRoot.gameObject);
            sawRoot = null;
            saws = null;
        }

        // ---------------- 붉은 톱날 무리 ----------------

        private void BuildSaws()
        {
            sawRoot = new GameObject("SawSwarm").transform;
            sawRoot.SetParent(transform, false);

            var art = Resources.Load<Sprite>(SawArtPath);
            var sprite = art != null ? art : ProceduralSaw();
            saws = new Saw[SawLayout.Length];
            for (int i = 0; i < SawLayout.Length; i++)
            {
                var l = SawLayout[i];
                var root = new GameObject("Saw" + i).transform;
                root.SetParent(sawRoot, false);
                bool front = l.Back < 1f;
                // 앞 줄은 위에, 뒤에서 따라오는 작은 톱날은 조금 어둡게 큰 톱날 뒤로 겹친다.
                var tint = front ? Color.white : new Color(0.72f, 0.64f, 0.66f);
                var sr = NewSprite("Blade", sprite, tint, SawSortingOrder + (front ? 2 : 0), root, lit: true);
                float s = l.Radius * 2f / sprite.bounds.size.x;
                sr.transform.localScale = new Vector3(s, s, 1f);
                saws[i] = new Saw
                {
                    Root = root, Sr = sr, Tint = tint,
                    Radius = l.Radius, Height = l.Height, Back = l.Back, Bob = l.Bob,
                    // 굴러가는 방향(오른쪽, 시계 방향)으로 돈다. 작은 톱날일수록 빨리 돈다.
                    Spin = 520f / l.Radius * (i % 3 == 2 ? 1.15f : 1f),
                    Phase = i * 1.7f,
                };
                root.localRotation = Quaternion.Euler(0f, 0f, i * 37f);
            }

            // 톱날들이 내는 붉은 빛: 어두운 언덕에서도 톱날 무리가 보이게.
            sawLight = SceneLighting.AddPointLight(sawRoot, new Vector3(-1f, 4f, 0f), SawGlowColor, 7.5f, 1.1f);
            sparks = MakeSparks(sawRoot);
            UpdateSaws();
        }

        private void UpdateSaws()
        {
            if (sawRoot == null || saws == null) return;
            sawRoot.position = new Vector3(sawFront, floorY, 0f);
            float dt = Time.deltaTime;
            for (int i = 0; i < saws.Length; i++)
            {
                ref var saw = ref saws[i];
                if (saw.Root == null) continue;
                float bob = Mathf.Sin(Time.time * 2.6f + saw.Phase) * saw.Bob;
                float sway = Mathf.Sin(Time.time * 1.9f + saw.Phase * 1.3f) * 0.18f; // 앞뒤로 살짝 들쭉날쭉
                saw.Root.localPosition = new Vector3(-saw.Radius - saw.Back + sway, saw.Height + bob, 0f);
                saw.Root.Rotate(0f, 0f, -saw.Spin * spinScale * dt);
                var c = saw.Tint;
                c.a = sawAlpha;
                saw.Sr.color = c;
            }
            if (sawLight != null) sawLight.intensity = 1.1f * (1f + 0.15f * Mathf.Sin(Time.time * 9f)) * sawAlpha;
            if (sparks != null && saws[0].Root != null)
            {
                // 바닥을 긁는 큰 톱날의 밑동에서 불똥이 뒤로 튄다.
                var p = saws[0].Root.localPosition;
                sparks.transform.localPosition = new Vector3(p.x + saws[0].Radius * 0.3f, 0.05f, 0f);
            }
        }

        // 바닥을 긁는 큰 톱날에서 왼쪽 위로 튀는 불똥.
        private static ParticleSystem MakeSparks(Transform parent)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.6f, 0.35f), new Color(1f, 0.25f, 0.2f));
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            var emission = ps.emission;
            emission.rateOverTime = 45f;
            var shape = ps.shape;
            shape.enabled = false;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-7f, -2.5f);
            velocity.y = new ParticleSystem.MinMaxCurve(1.5f, 5f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FxUtil.MaterialFor(FxUtil.SoftCircle);
            renderer.sortingOrder = SawSortingOrder + 3;
            ps.Play();
            return ps;
        }

        // ---------------- 피의 가시 ----------------

        private IEnumerator AttackLoop()
        {
            yield return new WaitForSeconds(FirstAttackDelay);
            while (running && !finished)
            {
                yield return ThornRoutine();
                yield return new WaitForSeconds(AttackInterval);
            }
        }

        private IEnumerator ThornRoutine()
        {
            if (thornFrames.Length == 0 || IsPlayerGone()) yield break;
            float vx = playerBody != null ? playerBody.linearVelocity.x : 0f;
            float x = Mathf.Min(player.transform.position.x + vx * ThornLead, goalX - 1.5f);
            DangerFx.GroundZone(new Vector2(x, floorY), ThornClusterWidth, ThornWarnTime);
            yield return new WaitForSeconds(ThornWarnTime);
            if (!running || finished) yield break;

            // 가운데가 크고 양옆이 작은 가시 셋.
            StartCoroutine(Thorn(new Vector2(x - 0.6f, floorY), UnityEngine.Random.Range(0.45f, 0.55f), -1f));
            StartCoroutine(Thorn(new Vector2(x + 0.6f, floorY), UnityEngine.Random.Range(0.45f, 0.55f), 1f));
            StartCoroutine(Thorn(new Vector2(x, floorY), UnityEngine.Random.Range(0.65f, 0.75f), 1f));

            // 솟는 동안 가시 무더기 안에 있으면 한 번 맞는다.
            float riseTime = thornFrames.Length * ThornFrameDuration;
            var box = new Rect(x - ThornClusterWidth * 0.5f, floorY, ThornClusterWidth, ThornHitHeight);
            for (float t = 0f; t < riseTime + ThornHold; t += Time.deltaTime)
            {
                if (!running || finished) yield break;
                if (t >= ThornFrameDuration && Overlaps(box))
                {
                    Hit(new Vector2(x, floorY));
                    break;
                }
                yield return null;
            }
        }

        private IEnumerator Thorn(Vector2 bottomCenter, float scale, float facing)
        {
            var sr = NewSprite("BloodThorn", thornFrames[0], Color.white, 3, transform);
            float sink = ThornGroundLinePx / thornFrames[0].pixelsPerUnit * scale;
            sr.transform.position = bottomCenter + Vector2.down * sink;
            sr.transform.localScale = new Vector3(scale, scale, 1f);
            sr.flipX = facing < 0f;
            float riseTime = thornFrames.Length * ThornFrameDuration;
            for (float t = 0f; t < riseTime + ThornHold; t += Time.deltaTime)
            {
                if (sr == null) yield break;
                sr.sprite = thornFrames[Mathf.Min(thornFrames.Length - 1, Mathf.FloorToInt(t / ThornFrameDuration))];
                yield return null;
            }
            for (float t = 0f; t < ThornFade; t += Time.deltaTime)
            {
                if (sr == null) yield break;
                sr.color = new Color(1f, 1f, 1f, 1f - t / ThornFade);
                yield return null;
            }
            if (sr != null) Destroy(sr.gameObject);
        }

        private bool Overlaps(Rect box)
        {
            if (IsPlayerGone()) return false;
            if (playerCollider == null) return box.Contains(player.transform.position);
            var b = playerCollider.bounds;
            return b.max.x > box.xMin && b.min.x < box.xMax && b.max.y > box.yMin && b.min.y < box.yMax;
        }

        private void Hit(Vector2 source)
        {
            if (IsPlayerGone()) return;
            player.TakeDamage(player.MaxHp * HitDamageRatio, source, hitReaction: true);
        }

        // ---------------- 그림 ----------------

        // lit: 맵 소품처럼 2D 조명(언덕의 붉은 어둠)을 받는다. 아니면 조명과 상관없이 원래 밝기로 그린다(가시 등 이펙트).
        private static SpriteRenderer NewSprite(string name, Sprite sprite, Color color, int order, Transform parent, bool lit = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (!lit) sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        private static Sprite[] LoadSorted(string path)
        {
            var frames = Resources.LoadAll<Sprite>(path) ?? new Sprite[0];
            Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        // 톱날 그림이 없을 때 쓰는 코드로 그린 톱날: 검붉은 쇠 원판, 비스듬한 톱니, 붉게 빛나는 룬 고리, 가운데 축.
        private static Sprite ProceduralSaw()
        {
            if (proceduralSaw != null) return proceduralSaw;
            const int size = 256;
            const int teeth = 18;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            var steel = new Color(0.42f, 0.36f, 0.38f);
            var dark = new Color(0.16f, 0.1f, 0.11f);
            var rune = new Color(1f, 0.2f, 0.25f);
            float c0 = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c0) / c0, dy = (y - c0) / c0;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dy, dx);
                float tooth = Mathf.Repeat(a / (Mathf.PI * 2f) * teeth, 1f); // 0→1: 톱니 하나
                float outer = 0.8f + 0.2f * tooth;                            // 비스듬한 톱니 끝
                float alpha = Mathf.Clamp01((outer - r) * c0 * 0.9f);
                if (alpha <= 0f) { px[y * size + x] = Color.clear; continue; }
                // 바깥 날은 밝은 쇠, 안쪽 원판은 어둡게.
                float light = 0.75f + 0.25f * (-dx * 0.6f + dy * 0.8f);
                var col = Color.Lerp(dark, steel, Mathf.SmoothStep(0.55f, 0.8f, r)) * light;
                col *= 0.92f + 0.08f * Mathf.Sin(r * 90f); // 원판의 동심원 결
                // 붉은 룬 고리(끊어진 마디)와 축.
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.5f) / 0.025f, 2f));
                float marks = Mathf.Repeat(a / (Mathf.PI * 2f) * 6f, 1f) < 0.55f ? 1f : 0.25f;
                col = Color.Lerp(col, rune, ring * marks);
                float hub = Mathf.SmoothStep(0.2f, 0.16f, r);
                col = Color.Lerp(col, new Color(0.3f, 0.25f, 0.27f) * light, hub);
                col = Color.Lerp(col, rune * 0.9f, Mathf.Exp(-Mathf.Pow(r / 0.06f, 2f)));
                // 날 끝은 붉게 달아올랐다.
                col = Color.Lerp(col, new Color(0.9f, 0.3f, 0.3f), Mathf.SmoothStep(0.86f, 0.98f, r) * 0.6f);
                col.a = alpha;
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply();
            proceduralSaw = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return proceduralSaw;
        }
    }
}
