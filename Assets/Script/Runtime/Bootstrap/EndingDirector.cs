using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Aethoria.Characters;
using Aethoria.Fx;
using Aethoria.Stages;
using Aethoria.UI;

namespace Aethoria.Bootstrap
{
    // 엔딩 연출(2026-12-04). 일러스트만 넘기던 엔딩 사이사이에 인게임 장면을 끼운다.
    //   1) 절망의 언덕: 루나벨이 사라진 자리에서 붉은 하늘이 새벽빛으로 바뀌고, 네크로시아가 동이 트는 쪽을 바라본다.
    //   2) 일러스트 ending_1(두 장), ending_2
    //   3) 노아의 마을: 마을 오른쪽 끝에서 걸어 들어오고, 엘리가 반기고, 노아 앞에서 "다녀왔다". 축제 등불·불꽃놀이.
    //   4) 일러스트 ending_3
    //   5) 이리아의 성소: 이리아 앞까지 걸어가 짧은 대화, 위에서 빛이 내려앉는다.
    //   6) 일러스트 ending_4 → 크레딧 → 마을 노아 앞으로 돌아가 저장.
    // 장면 대사는 화면 위아래를 가리는 검은 띠(레터박스)의 아래 띠에 자막으로 쓴다(Z로 넘김).
    // Esc를 누르면 어디서든 남은 엔딩을 전부 건너뛰고 마을로 돌아간다. 엔딩 곡은 처음부터 끝까지 끊기지 않는다.
    public class EndingDirector : MonoBehaviour
    {
        private const float LetterboxHeight = 78f;      // 캔버스 기준(1280x720)
        private const float CharsPerSecond = 24f;
        private static readonly Color NecrosiaColor = new Color(0.78f, 0.62f, 1f);
        private static readonly Color NoaColor = new Color(1f, 0.8f, 0.55f);
        private static readonly Color IriaColor = new Color(1f, 0.93f, 0.7f);
        private static readonly Color LineColor = new Color(0.95f, 0.93f, 0.98f);

        private EndingCreditsUI ui;
        private Character player;
        private CharacterMovement2D movement;
        private CameraFollow follow;

        private RectTransform topBar, bottomBar;
        private Text speakerText, lineText, hintText;
        private Image black, wash;
        private float letterbox;   // 0~1
        private bool skipped;
        private readonly List<GameObject> worldFx = new();
        private readonly List<WorldMote> motes = new();

        private bool Skipped => skipped || (ui != null && ui.Skipped);

        private class WorldMote
        {
            public SpriteRenderer Renderer;
            public Vector2 Offset, Velocity;   // 카메라 기준 위치
            public float Age, Life, Size, Phase;
            public Color Color;
        }

        private enum MoteStyle { Dawn, Holy }

        private void Start()
        {
            ui = GameBootstrap.EndingUI;
            player = GameBootstrap.EndingPlayer;
            movement = player != null ? player.GetComponent<CharacterMovement2D>() : null;
            if (Camera.main != null) follow = Camera.main.GetComponent<CameraFollow>();
            try
            {
                BuildOverlay();
            }
            catch (System.Exception e)
            {
                // 연출을 못 띄우면 플레이어가 묶인 채 멈추지 않게 바로 마을로 돌려보낸다.
                Debug.LogException(e);
                ui?.Close();
                GameBootstrap.EndingFinish();
                Destroy(gameObject);
                return;
            }
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            ui?.BeginSequence();

            // 1) 언덕의 새벽
            yield return Scene(DawnScene());
            yield return Pages(0, 3);

            // 2) 마을 귀환
            if (!Skipped)
            {
                GameBootstrap.EndingBuildVillage();
                yield return EnterScene();
                yield return Scene(VillageScene());
            }
            yield return Pages(3, 1);

            // 3) 이리아의 성소
            if (!Skipped)
            {
                GameBootstrap.EndingBuildSanctuary();
                yield return EnterScene();
                yield return Scene(SanctuaryScene());
            }
            yield return Pages(4, 1);

            // 4) 크레딧
            if (!Skipped && ui != null)
            {
                SetBlack(1f);
                var credits = StartCoroutine(ui.RunCredits());
                SetBlack(0f); // 크레딧 화면은 엔딩 화면 자체의 검은 덮개가 맡는다
                yield return credits;
            }

            yield return FinishAndReturn();
        }

        // ---------------- 장면 ----------------

        private IEnumerator DawnScene()
        {
            ShowLetterbox(true);
            yield return Wait(0.6f);
            movement?.Face(Vector2.right);
            StartDawnPose(); // 바람에 망토가 날리는 새벽 전용 대기(DawnIdle)

            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : player.transform.position;
            float halfW = cam != null ? cam.orthographicSize * cam.aspect : 9f;
            float halfH = cam != null ? cam.orthographicSize : 5f;

            // 동쪽(오른쪽) 하늘 끝에서 떠오르는 해의 번짐과 비스듬한 빛줄기. 카메라를 따라다니게 한다.
            var sun = Glow("DawnSun", new Vector2(halfW * 0.85f, halfH * 0.35f), new Color(1f, 0.72f, 0.42f, 0f), 11f, -8);
            var sunCore = Glow("DawnSunCore", new Vector2(halfW * 0.85f, halfH * 0.35f), new Color(1f, 0.92f, 0.75f, 0f), 4f, -8);
            var rays = new List<SpriteRenderer>();
            for (int i = 0; i < 4; i++)
            {
                var ray = Glow("DawnRay", new Vector2(halfW * (0.55f - i * 0.28f), halfH * 0.2f), new Color(1f, 0.8f, 0.55f, 0f), 1f, -7);
                ray.transform.localScale = new Vector3(0.9f + i * 0.25f, halfH * 3.2f, 1f);
                ray.transform.rotation = Quaternion.Euler(0f, 0f, -32f - i * 4f);
                rays.Add(ray);
            }

            var lighting = SceneLighting.Instance;
            Color fromColor = lighting != null ? lighting.AmbientColor : Color.white;
            float fromIntensity = lighting != null ? lighting.AmbientIntensity : SceneLighting.DefaultAmbient;
            var toColor = new Color(1f, 0.84f, 0.68f);
            const float toIntensity = 1.02f;
            if (follow != null && follow.BaseOrthoSize > 0f) follow.ZoomTo(follow.BaseOrthoSize * 0.86f, 6f);

            const float rise = 5f;
            float t = 0f;
            bool spoke = false;
            IEnumerator talk = null;
            while (true)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / rise));
                lighting?.SetAmbient(Color.Lerp(fromColor, toColor, k), Mathf.Lerp(fromIntensity, toIntensity, k));
                SetAlpha(sun, 0.42f * k);
                SetAlpha(sunCore, 0.55f * k);
                for (int i = 0; i < rays.Count; i++)
                    SetAlpha(rays[i], k * (0.07f + 0.04f * Mathf.Sin(Time.unscaledTime * (0.8f + i * 0.3f) + i * 1.7f)));
                wash.color = new Color(1f, 0.72f, 0.45f, 0.09f * k);
                TickMotes(MoteStyle.Dawn, k);
                TickDawnPose();
                FollowCamera();

                if (!spoke && t > 1.6f)
                {
                    spoke = true;
                    talk = Talk(
                        ("네크로시아", NecrosiaColor, "...붉은 달이, 진다."),
                        ("네크로시아", NecrosiaColor, "길고... 긴 밤이었군."));
                }
                // 대사가 다 끝나고(Step이 talk를 비운 뒤에도) 새벽이 다 밝았으면 다음으로.
                if (talk != null) Step(ref talk);
                if (spoke && talk == null && t > rise + 0.8f) break;
                yield return null;
            }

            // 잠시 새벽을 바라본 채 머문다.
            for (float h = 0f; h < 1.4f; h += Time.unscaledDeltaTime)
            {
                TickMotes(MoteStyle.Dawn, 1f);
                TickDawnPose();
                FollowCamera();
                yield return null;
            }
        }

        private IEnumerator VillageScene()
        {
            yield return Wait(0.5f);
            float stopX = GameBootstrap.EndingVillageNoaStopX;
            float ellyX = GameBootstrap.EndingVillageEllyX;
            bool ellySaid = false;

            movement?.SetCutsceneWalk(-1f);
            for (float t = 0f; t < 7f; t += Time.unscaledDeltaTime)
            {
                float x = player.transform.position.x;
                if (!ellySaid && x < ellyX + 2.2f)
                {
                    ellySaid = true;
                    NpcChatter.Find("elly")?.Say("어이, 네크로시아! 살아 돌아왔구나!");
                }
                if (x <= stopX) break;
                yield return null;
            }
            movement?.SetCutsceneWalk(0f);
            movement?.Face(Vector2.left);
            yield return Wait(0.5f);

            if (follow != null && follow.BaseOrthoSize > 0f) follow.ZoomTo(follow.BaseOrthoSize * 0.9f, 2.5f);
            yield return Talk(
                ("노아", NoaColor, "...어서 오세요. 무사히 돌아오셨네요."),
                ("네크로시아", NecrosiaColor, "...다녀왔다."),
                ("노아", NoaColor, "오늘 밤은 마을 전체가 축제예요. 다들 당신을 기다리고 있었어요."));

            // 카메라를 조금 물려 축제 등불과 불꽃놀이를 보여 준다.
            follow?.ResetZoom(2.5f);
            NpcChatter.Find("isis")?.Say("…축제라. 나쁘지 않아.");
            yield return Wait(1.2f);
            NpcChatter.Find("elly")?.Say("오늘은 망치 내려놓고 마시는 거야!");
            yield return Wait(2.6f);
        }

        private IEnumerator SanctuaryScene()
        {
            var cam = Camera.main;
            float halfH = cam != null ? cam.orthographicSize : 5f;
            float iriaX = GameBootstrap.EndingSanctuaryIriaX;

            // 제단 위에서 내려오는 빛기둥(장면 내내 서서히 짙어진다).
            var pillar = Glow("HolyPillar", Vector2.zero, new Color(1f, 0.96f, 0.82f, 0f), 1f, -4, followCamera: false);
            pillar.transform.position = new Vector3(iriaX, player.transform.position.y + halfH * 0.9f, 0f);
            pillar.transform.localScale = new Vector3(2.6f, halfH * 3.4f, 1f);
            float pillarLevel = 0f;

            yield return Wait(0.4f);
            movement?.SetCutsceneWalk(1f);
            for (float t = 0f; t < 6f; t += Time.unscaledDeltaTime)
            {
                pillarLevel = Mathf.MoveTowards(pillarLevel, 0.4f, Time.unscaledDeltaTime * 0.2f);
                SetAlpha(pillar, 0.16f * pillarLevel);
                TickMotes(MoteStyle.Holy, pillarLevel);
                if (player.transform.position.x >= iriaX - 1.9f) break;
                yield return null;
            }
            movement?.SetCutsceneWalk(0f);
            movement?.Face(Vector2.right);
            if (follow != null && follow.BaseOrthoSize > 0f) follow.ZoomTo(follow.BaseOrthoSize * 0.85f, 3f);

            var talk = Talk(
                ("이리아", IriaColor, "...네크로시아 님. 돌아와 주셨군요."),
                ("네크로시아", NecrosiaColor, "약속은 지킨다."),
                ("이리아", IriaColor, "붉은 달이 걷힌 하늘을 보며, 오래 미뤄 둔 기도를 올리려 해요."),
                ("이리아", IriaColor, "이번에는 두려움이 아닌... 감사의 기도를. 곁에서 들어 주시겠어요?"),
                ("네크로시아", NecrosiaColor, "...그래."));
            while (Step(ref talk))
            {
                pillarLevel = Mathf.MoveTowards(pillarLevel, 0.6f, Time.unscaledDeltaTime * 0.1f);
                SetAlpha(pillar, 0.16f * pillarLevel);
                TickMotes(MoteStyle.Holy, pillarLevel);
                yield return null;
            }

            // 기도: 빛이 짙어지며 화면이 살짝 하얗게 물든다.
            for (float t = 0f; t < 2.6f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 2.6f);
                pillarLevel = Mathf.Lerp(0.6f, 1f, k);
                SetAlpha(pillar, 0.16f * pillarLevel + 0.1f * k);
                wash.color = new Color(1f, 0.97f, 0.88f, 0.14f * k);
                TickMotes(MoteStyle.Holy, pillarLevel);
                yield return null;
            }
        }

        // ---------------- 장면 전환 ----------------

        // 일러스트 몇 장. 장면을 검게 덮고, 엔딩 화면이 그 위를 맡은 뒤 우리 덮개를 걷는다.
        private IEnumerator Pages(int start, int count)
        {
            if (Skipped || ui == null) yield break;
            SetSubtitle(null, Color.white, "");
            yield return FadeBlack(1f, 1.1f);
            ShowLetterbox(false, instant: true);
            wash.color = Color.clear;
            ClearWorldFx();
            StopDawnPose();
            var pages = StartCoroutine(ui.RunPages(start, count));
            SetBlack(0f);
            yield return pages;
        }

        // 엔딩 화면(검게 덮인 채) 뒤에서 새 장면을 지은 뒤 걷어 낸다.
        private IEnumerator EnterScene()
        {
            SetBlack(1f);
            ui?.Close();
            if (follow != null && follow.BaseOrthoSize > 0f) follow.ResetZoom(0.01f);
            ShowLetterbox(true, instant: true);
            yield return null;
            yield return FadeBlack(0f, 1.2f);
        }

        private IEnumerator FinishAndReturn()
        {
            movement?.SetCutsceneWalk(0f);
            SetSubtitle(null, Color.white, "");
            if (black.color.a < 0.99f && (ui == null || !ui.IsOpen)) yield return FadeBlack(1f, 0.6f);
            SetBlack(1f);
            ClearWorldFx();
            StopDawnPose();
            wash.color = Color.clear;
            ShowLetterbox(false, instant: true);
            ui?.Close();
            GameBootstrap.EndingFinish();
            if (follow != null && follow.BaseOrthoSize > 0f) follow.ResetZoom(0.01f);
            yield return null;
            yield return FadeBlack(0f, 1.2f);
            Destroy(gameObject);
        }

        // 장면 하나를 돌리되, Esc를 누르면 그 자리에서 끊고 엔딩 전체를 건너뛴다.
        // 장면 안에서 다른 IEnumerator를 yield해도 매 프레임 Esc를 볼 수 있게 직접 펼쳐 돌린다.
        private IEnumerator Scene(IEnumerator body)
        {
            if (Skipped) yield break;
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                if (SkipPressed()) { skipped = true; yield break; }
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return top.Current;
            }
        }

        // 다른 일을 하면서 대사를 한 프레임씩 진행할 때 쓴다(끝나면 false).
        private static bool Step(ref IEnumerator routine)
        {
            if (routine == null) return false;
            if (routine.MoveNext()) return true;
            routine = null;
            return false;
        }

        // ---------------- 자막 ----------------

        private IEnumerator Talk(params (string who, Color color, string text)[] lines)
        {
            foreach (var line in lines)
            {
                SetSubtitle(line.who, line.color, "");
                float shown = 0f;
                yield return null;
                while (shown < line.text.Length)
                {
                    if (AdvancePressed()) break;
                    shown += Time.unscaledDeltaTime * CharsPerSecond;
                    lineText.text = line.text.Substring(0, Mathf.Min(line.text.Length, Mathf.FloorToInt(shown)));
                    yield return null;
                }
                lineText.text = line.text;
                yield return null;
                // Z로 넘기거나, 가만히 있으면 읽을 시간만큼 기다렸다가 넘어간다.
                float auto = 2.4f + line.text.Length * 0.07f;
                for (float t = 0f; t < auto && !AdvancePressed(); t += Time.unscaledDeltaTime) yield return null;
            }
            SetSubtitle(null, Color.white, "");
        }

        private void SetSubtitle(string who, Color color, string text)
        {
            speakerText.text = who ?? "";
            speakerText.color = color;
            lineText.text = text;
        }

        // ---------------- 화면 위 덮개 ----------------

        private void BuildOverlay()
        {
            var canvasGO = new GameObject("EndingOverlay", typeof(Canvas), typeof(CanvasScaler));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70; // HUD와 엔딩 화면(HUD 캔버스 안)보다 위
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGO.transform;

            wash = MakeImage(root, "Wash", Color.clear);
            Stretch(wash.rectTransform);

            topBar = MakeImage(root, "LetterboxTop", Color.black).rectTransform;
            topBar.anchorMin = new Vector2(0f, 1f); topBar.anchorMax = new Vector2(1f, 1f); topBar.pivot = new Vector2(0.5f, 1f);
            bottomBar = MakeImage(root, "LetterboxBottom", Color.black).rectTransform;
            bottomBar.anchorMin = new Vector2(0f, 0f); bottomBar.anchorMax = new Vector2(1f, 0f); bottomBar.pivot = new Vector2(0.5f, 0f);
            SetBars(0f);

            speakerText = MakeText(bottomBar, "Speaker", 20, TextAnchor.UpperCenter);
            speakerText.rectTransform.anchorMin = new Vector2(0.15f, 0.62f);
            speakerText.rectTransform.anchorMax = new Vector2(0.85f, 0.98f);
            lineText = MakeText(bottomBar, "Line", 24, TextAnchor.MiddleCenter);
            lineText.rectTransform.anchorMin = new Vector2(0.1f, 0.04f);
            lineText.rectTransform.anchorMax = new Vector2(0.9f, 0.66f);
            lineText.color = LineColor;
            hintText = MakeText(topBar, "Hint", 16, TextAnchor.MiddleRight);
            hintText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            hintText.rectTransform.anchorMax = new Vector2(0.98f, 1f);
            hintText.color = new Color(0.73f, 0.55f, 0.91f, 0.8f);
            hintText.text = "[Z] 다음   [Esc] 건너뛰기";

            black = MakeImage(root, "Black", Color.clear);
            Stretch(black.rectTransform);
        }

        private void ShowLetterbox(bool on, bool instant = false)
        {
            if (instant) { letterbox = on ? 1f : 0f; SetBars(letterbox); return; }
            StartCoroutine(AnimateLetterbox(on ? 1f : 0f));
        }

        private IEnumerator AnimateLetterbox(float to)
        {
            float from = letterbox;
            for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
            {
                letterbox = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / 0.7f));
                SetBars(letterbox);
                yield return null;
            }
            letterbox = to;
            SetBars(letterbox);
        }

        private void SetBars(float k)
        {
            float h = LetterboxHeight * k;
            topBar.sizeDelta = new Vector2(0f, h);
            bottomBar.sizeDelta = new Vector2(0f, h);
            if (hintText != null) hintText.enabled = k > 0.5f; // 덮개를 짓는 도중(안내 글자를 만들기 전)에도 불린다
        }

        private IEnumerator FadeBlack(float to, float duration)
        {
            float from = black.color.a;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                SetBlack(Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            SetBlack(to);
        }

        private void SetBlack(float a) => black.color = new Color(0f, 0f, 0f, a);

        private static Image MakeImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text MakeText(Transform parent, string name, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = anchor;
            text.raycastTarget = false;
            var rect = text.rectTransform;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // ---------------- 월드 빛 ----------------

        private readonly Dictionary<SpriteRenderer, Vector2> cameraAnchored = new();

        // 부드러운 빛 덩어리. followCamera면 카메라 기준 offset 자리에 붙어 다닌다.
        private SpriteRenderer Glow(string name, Vector2 offset, Color color, float scale, int order, bool followCamera = true)
        {
            var cam = Camera.main;
            Vector3 basePos = cam != null ? cam.transform.position : Vector3.zero;
            var sr = FxUtil.MakeSprite(name, FxUtil.SoftCircleSprite, new Vector3(basePos.x + offset.x, basePos.y + offset.y, 0f), color, order);
            sr.transform.localScale = Vector3.one * scale;
            worldFx.Add(sr.gameObject);
            if (followCamera) cameraAnchored[sr] = offset;
            return sr;
        }

        private void FollowCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var c = cam.transform.position;
            foreach (var pair in cameraAnchored)
                if (pair.Key != null) pair.Key.transform.position = new Vector3(c.x + pair.Value.x, c.y + pair.Value.y, 0f);
        }

        private static void SetAlpha(SpriteRenderer sr, float a)
        {
            if (sr == null) return;
            var c = sr.color;
            c.a = a;
            sr.color = c;
        }

        private void TickMotes(MoteStyle style, float level)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float halfW = cam.orthographicSize * cam.aspect, halfH = cam.orthographicSize;
            int want = Mathf.RoundToInt(26 * Mathf.Clamp01(level * 1.5f));
            while (motes.Count < want)
            {
                var sr = FxUtil.MakeSprite("EndingMote", FxUtil.SoftCircleSprite, cam.transform.position, Color.clear, 3);
                worldFx.Add(sr.gameObject);
                var m = new WorldMote { Renderer = sr };
                Respawn(m, style, halfW, halfH);
                m.Age = Random.value * m.Life;
                motes.Add(m);
            }
            float dt = Time.unscaledDeltaTime;
            var c = cam.transform.position;
            foreach (var m in motes)
            {
                m.Age += dt;
                if (m.Age >= m.Life) Respawn(m, style, halfW, halfH);
                m.Offset += m.Velocity * dt;
                m.Offset.x += Mathf.Sin(m.Age * 1.2f + m.Phase) * 0.15f * dt;
                float a = Mathf.Sin(m.Age / m.Life * Mathf.PI) * m.Color.a * level;
                if (style == MoteStyle.Holy) a *= 0.7f + 0.3f * Mathf.Sin(m.Age * 6f + m.Phase);
                m.Renderer.color = new Color(m.Color.r, m.Color.g, m.Color.b, a);
                m.Renderer.transform.position = new Vector3(c.x + m.Offset.x, c.y + m.Offset.y, 0f);
                m.Renderer.transform.localScale = Vector3.one * m.Size;
            }
        }

        private static void Respawn(WorldMote m, MoteStyle style, float halfW, float halfH)
        {
            m.Age = 0f;
            m.Phase = Random.value * 10f;
            float x = Random.Range(-halfW, halfW);
            if (style == MoteStyle.Dawn)
            {
                m.Offset = new Vector2(x, Random.Range(-halfH, halfH * 0.2f));
                m.Velocity = new Vector2(Random.Range(-0.1f, 0.15f), Random.Range(0.25f, 0.55f));
                m.Color = Color.Lerp(new Color(1f, 0.85f, 0.55f, 0.8f), new Color(1f, 0.62f, 0.42f, 0.65f), Random.value);
                m.Size = Random.Range(0.08f, 0.18f);
                m.Life = Random.Range(3.5f, 6f);
            }
            else
            {
                m.Offset = new Vector2(x * 0.7f, Random.Range(-halfH * 0.2f, halfH));
                m.Velocity = new Vector2(Random.Range(-0.06f, 0.06f), Random.Range(-0.35f, -0.15f));
                m.Color = Color.Lerp(new Color(1f, 0.97f, 0.85f, 0.85f), new Color(0.85f, 0.92f, 1f, 0.7f), Random.value);
                m.Size = Random.Range(0.07f, 0.16f);
                m.Life = Random.Range(3.5f, 5.5f);
            }
        }

        private void ClearWorldFx()
        {
            foreach (var go in worldFx) if (go != null) Destroy(go);
            worldFx.Clear();
            motes.Clear();
            cameraAnchored.Clear();
        }

        private void OnDestroy()
        {
            ClearWorldFx();
            StopDawnPose();
        }

        // ---------------- 새벽 대기 자세 ----------------

        private const float DawnPoseFps = 8f;
        private Sprite[] dawnFrames;
        private SpriteRenderer playerVisual;
        private bool dawnPosing;
        private float dawnPoseTime;

        // 걷기·점프 애니메이터를 잠시 끄고 새벽 대기 그림을 직접 넘긴다(그림 크기는 가져올 때 평소 대기와 맞춰 두었다).
        private void StartDawnPose()
        {
            if (player == null) return;
            if (dawnFrames == null)
            {
                dawnFrames = Resources.LoadAll<Sprite>("Art/Necrosia/DawnIdle") ?? new Sprite[0];
                System.Array.Sort(dawnFrames, (a, b) => string.CompareOrdinal(a.name, b.name));
            }
            if (dawnFrames.Length == 0) return;
            var visual = player.transform.Find("Visual");
            playerVisual = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
            if (playerVisual == null) return;
            var walk = player.GetComponent<WalkSpriteAnimator>();
            var jump = player.GetComponent<JumpSpriteAnimator>();
            if (walk != null) walk.enabled = false;
            if (jump != null) jump.enabled = false;
            SkillFrameNormalizer.Reset(playerVisual.transform);
            dawnPosing = true;
            dawnPoseTime = 0f;
            TickDawnPose();
        }

        private void TickDawnPose()
        {
            if (!dawnPosing || playerVisual == null) return;
            dawnPoseTime += Time.unscaledDeltaTime;
            playerVisual.sprite = dawnFrames[Mathf.FloorToInt(dawnPoseTime * DawnPoseFps) % dawnFrames.Length];
            playerVisual.flipX = false; // 그림이 동쪽(오른쪽)을 보고 있다
        }

        private void StopDawnPose()
        {
            if (!dawnPosing) return;
            dawnPosing = false;
            if (player == null) return;
            var walk = player.GetComponent<WalkSpriteAnimator>();
            var jump = player.GetComponent<JumpSpriteAnimator>();
            if (walk != null) walk.enabled = true;
            if (jump != null) jump.enabled = true;
        }

        // ---------------- 입력·대기 ----------------

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private static bool AdvancePressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && (keyboard.zKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame);
        }

        private static bool SkipPressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        }
    }
}
