using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Aethoria.Bootstrap;

namespace Aethoria.UI
{
    // 엔딩 화면(일러스트 에필로그 + 크레딧). 2026-12-04부터 엔딩 연출(GameBootstrap.Ending)이 인게임 장면 사이사이에
    // 이 화면을 끼워 쓴다: RunPages(몇 장만) → 화면을 걷어 인게임 장면(RevealWorld) → 다시 덮고(CoverWorld) → 다음 장들 → RunCredits.
    //   - 에필로그: 장마다 일러스트(UI/Ending/...)를 깔고 문장을 한 글자씩 쓴다. 그림이 천천히 확대·이동하고(도입 스토리처럼),
    //     장면에 맞는 빛 입자가 떠오른다. 그림이 바뀔 때는 검게 끊지 않고 겹쳐서 넘어간다.
    //   - 크레딧: 검은 화면 아래에서 위로 글이 천천히 올라간다. Z/Enter를 누르고 있으면 빨리 올라간다.
    // Esc를 누르면 Skipped가 켜지고 남은 장을 건너뛴다(엔딩 연출이 보고 나머지 장면도 건너뛴다).
    // 시간 정지와 상관없이 돌도록 전부 실시간으로 잰다.
    public class EndingCreditsUI : MonoBehaviour
    {
        public const string EndingBgmPath = "Audio/Bgm/ending";
        public const string FallbackBgmPath = "Audio/Bgm/village";

        private enum Mote { None, Dawn, Lantern, Holy, Souls }

        private readonly struct EpiloguePage
        {
            public readonly string Illustration;
            public readonly string Text;
            public readonly Mote Mote;
            public readonly Vector2 PanFrom, PanTo;   // 그림 이동(화면 비율, 0.01 = 화면 폭의 1%)
            public readonly float ZoomFrom, ZoomTo;
            public EpiloguePage(string illustration, string text, Mote mote, float zoomFrom, float zoomTo, Vector2 panFrom, Vector2 panTo)
            {
                Illustration = illustration; Text = text; Mote = mote;
                ZoomFrom = zoomFrom; ZoomTo = zoomTo; PanFrom = panFrom; PanTo = panTo;
            }
        }

        // 일러스트 경로는 Resources 기준(확장자 없이). 그림이 없으면 검은 화면에 문장만 나온다.
        // 같은 그림이 이어지는 장은 움직임도 이어진다(앞 장의 끝 자리에서 계속).
        private static readonly EpiloguePage[] Epilogue =
        {
            new EpiloguePage("UI/Ending/ending_1", "붉은 달이 저물었다.\n오랜 밤 끝에, 하늘은 처음으로 푸른빛을 되찾았다.",
                Mote.Dawn, 1.04f, 1.10f, new Vector2(0f, -0.015f), new Vector2(0f, 0.01f)),
            new EpiloguePage("UI/Ending/ending_1", "피의 여왕이 남긴 핏빛 결정은 바람에 흩어졌고,\n그녀에게 묶여 있던 기사들과 정령들도 마침내 잠들었다.",
                Mote.Dawn, 1.10f, 1.15f, new Vector2(0f, 0.01f), new Vector2(0.01f, 0.02f)),
            new EpiloguePage("UI/Ending/ending_2", "마을 사람들은 거리로 나와 하늘을 올려다보았다.\n노아는 누구보다 먼저, 돌아오는 사신을 알아보았다.",
                Mote.Lantern, 1.12f, 1.05f, new Vector2(-0.015f, 0f), new Vector2(0.01f, 0f)),
            new EpiloguePage("UI/Ending/ending_3", "천상의 신전에서는 이리아가 오래 미뤄 둔 기도를 올렸다.\n이번에는, 두려움이 아닌 감사의 기도를.",
                Mote.Holy, 1.05f, 1.12f, new Vector2(0f, 0.015f), new Vector2(0f, -0.005f)),
            new EpiloguePage("UI/Ending/ending_4", "한때 꺾였던 낫은 다시 벼려졌다.\n그리고 사신 네크로시아는, 다시 이 땅의 밤을 지킨다.",
                Mote.Souls, 1.14f, 1.04f, new Vector2(0.01f, 0.015f), Vector2.zero),
        };

        public static int PageCount => Epilogue.Length;

        // 크레딧. "#"으로 시작하는 줄은 제목(크게, 보라색), 빈 줄은 간격이다.
        private static readonly string[] CreditLines =
        {
            "#블랙 레퀴엠",
            "",
            "",
            "#기획 · 개발",
            "허원준",
            "",
            "#그래픽",
            "허원준",
            "",
            "#음악 · 효과음",
            "허원준",
            "",
            "#등장인물",
            "네크로시아",
            "노아 · 이시스 · 엘리 · 릴리",
            "이리아",
            "알리아스 · 아쿠아 · 루나벨",
            "",
            "",
            "#플레이해 주셔서 감사합니다",
        };

        private const int EpilogueFontSize = 28;
        private const int CreditFontSize = 26;
        private const int CreditTitleFontSize = 34;
        private const float CharsPerSecond = 26f;
        private const float FadeDuration = 0.6f;
        private const float CrossfadeDuration = 0.9f;
        private const float PageMotionTime = 9f;         // 한 장의 확대·이동이 끝까지 가는 시간(실제 시간)
        private const float CreditScrollSpeed = 60f;     // 캔버스 단위/초
        private const float CreditFastMultiplier = 4f;   // Z/Enter를 누르고 있을 때
        private const float CreditEndHold = 2.5f;        // 마지막 줄이 화면 가운데에 온 뒤 멈춰 있는 시간
        private const int MoteCount = 28;

        private static readonly Color TextColor = new Color(0.93f, 0.9f, 0.97f);
        private static readonly Color TitleColor = new Color(0.73f, 0.55f, 0.91f);

        private GameObject panel;
        private Image backdrop;
        private RawImage illustration;
        private RawImage previousIllustration; // 그림이 바뀔 때 옅어지며 사라지는 앞 그림
        private AspectRatioFitter illustrationFitter;
        private AspectRatioFitter previousFitter;
        private RectTransform moteRoot;
        private readonly List<MoteDot> motes = new();
        private Image band;
        private Text epilogueText;
        private Text hintText;
        private RectTransform creditsRoot;
        private Text creditsText;
        private Image fade;
        private Coroutine routine;
        private System.Action onFinished;

        // 지금 장의 움직임
        private int motionPage = -1;
        private float motionTime;
        private Mote currentMote = Mote.None;

        private class MoteDot
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Life, Age, Size, Phase;
            public Color Color;
        }

        public bool IsOpen => panel != null && panel.activeSelf;
        // 이번 엔딩에서 Esc로 건너뛰었는지. 엔딩 연출이 보고 나머지 장면도 건너뛴다.
        public bool Skipped { get; private set; }

        public void Initialize()
        {
            BuildPanel();
        }

        // 예전처럼 처음부터 끝까지(에필로그 전부 → 크레딧) 한 번에 돈다.
        public void Play(System.Action finished = null)
        {
            onFinished = finished;
            BeginSequence();
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(PlayAll());
        }

        private IEnumerator PlayAll()
        {
            yield return RunPages(0, Epilogue.Length);
            yield return RunCredits();
            Finish();
        }

        // 엔딩 연출을 시작할 때 한 번 부른다(건너뛰기 표시를 지우고 엔딩 곡을 튼다).
        public void BeginSequence()
        {
            Skipped = false;
            BgmPlayer.Play(EndingBgmPath, 0f, restartIfPlaying: false, fallbackPath: FallbackBgmPath);
        }

        // 에필로그 start번째부터 count장. 검은 화면에서 그림이 떠오르고, 끝나면 다시 검은 화면으로 덮인 채(패널은 열린 채) 돌아온다.
        public IEnumerator RunPages(int start, int count)
        {
            OpenPanel(blackBackdrop: true);
            creditsRoot.gameObject.SetActive(false);
            hintText.text = "[Z] 다음   [Esc] 건너뛰기";
            if (fade.color.a < 0.99f) yield return Fade(fade.color.a, 1f);
            yield return new WaitForSecondsRealtime(0.25f);

            int end = Mathf.Min(Epilogue.Length, start + count);
            for (int i = start; i < end && !Skipped; i++)
            {
                bool first = i == start;
                bool sameScene = !first && Epilogue[i].Illustration == Epilogue[i - 1].Illustration;
                epilogueText.text = "";
                if (first)
                {
                    ShowIllustration(i, crossfade: false);
                    yield return FadeWithMotion(1f, 0f);
                }
                else if (!sameScene)
                {
                    yield return CrossfadeTo(i);
                }
                else
                {
                    ContinueMotion(i);
                }

                yield return TypeText(Epilogue[i].Text);
                if (Skipped) break;

                yield return null; // 문장을 한 번에 띄운 입력으로 바로 넘어가지 않게
                while (!AdvancePressed())
                {
                    if (SkipPressed()) { Skipped = true; break; }
                    TickVisuals();
                    yield return null;
                }
            }
            epilogueText.text = "";
            yield return FadeWithMotion(fade.color.a, 1f);
            ClearMotes();
        }

        public IEnumerator RunCredits()
        {
            if (Skipped) yield break;
            OpenPanel(blackBackdrop: true);
            if (fade.color.a < 0.99f) yield return Fade(fade.color.a, 1f);
            yield return RollCredits();
            yield return Fade(fade.color.a, 1f);
        }

        // 화면을 검게 덮는다(인게임 장면이 끝날 때). 패널은 열린 채 남는다.
        public IEnumerator CoverWorld(float duration)
        {
            OpenPanel(blackBackdrop: false);
            illustration.enabled = false;
            previousIllustration.enabled = false;
            band.enabled = false;
            epilogueText.text = "";
            creditsRoot.gameObject.SetActive(false);
            hintText.text = "";
            yield return FadeOver(fade.color.a, 1f, duration);
            backdrop.color = Color.black;
        }

        // 검은 화면을 걷어 인게임 장면을 보여 준다. 다 걷히면 패널을 닫는다.
        public IEnumerator RevealWorld(float duration)
        {
            OpenPanel(blackBackdrop: false);
            illustration.enabled = false;
            previousIllustration.enabled = false;
            band.enabled = false;
            epilogueText.text = "";
            creditsRoot.gameObject.SetActive(false);
            hintText.text = "";
            yield return FadeOver(fade.color.a, 0f, duration);
            panel.SetActive(false);
        }

        // 엔딩 연출이 끝났을 때(또는 건너뛸 때) 패널을 닫는다.
        public void Close()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            ClearMotes();
            panel.SetActive(false);
            illustration.texture = null;
            previousIllustration.texture = null;
        }

        public void MarkSkipped() => Skipped = true;

        private void OpenPanel(bool blackBackdrop)
        {
            backdrop.color = blackBackdrop ? Color.black : Color.clear;
            if (!panel.activeSelf) panel.SetActive(true);
            panel.transform.SetAsLastSibling(); // 다른 HUD보다 위에
        }

        private IEnumerator RollCredits()
        {
            illustration.enabled = false;
            previousIllustration.enabled = false;
            band.enabled = false;
            epilogueText.text = "";
            hintText.text = "[Z] 빨리 넘기기   [Esc] 건너뛰기";
            creditsRoot.gameObject.SetActive(true);
            creditsText.text = BuildCreditsText();

            // 글 높이를 먼저 잰 뒤, 화면 아래에서 시작해 마지막 줄이 화면 가운데에 올 때까지 올린다.
            Canvas.ForceUpdateCanvases();
            float textHeight = creditsText.preferredHeight;
            float screenHeight = ((RectTransform)panel.transform).rect.height;
            creditsText.rectTransform.sizeDelta = new Vector2(creditsText.rectTransform.sizeDelta.x, textHeight);
            float y = -screenHeight * 0.5f - textHeight * 0.5f;
            float endY = textHeight * 0.5f - CreditTitleFontSize;
            creditsText.rectTransform.anchoredPosition = new Vector2(0f, y);

            yield return Fade(1f, 0f);
            while (y < endY)
            {
                if (SkipPressed()) { Skipped = true; yield break; }
                float speed = CreditScrollSpeed * (AdvanceHeld() ? CreditFastMultiplier : 1f);
                y = Mathf.Min(endY, y + speed * Time.unscaledDeltaTime);
                creditsText.rectTransform.anchoredPosition = new Vector2(0f, y);
                yield return null;
            }

            for (float t = 0f; t < CreditEndHold; t += Time.unscaledDeltaTime)
            {
                if (SkipPressed() || AdvancePressed()) break;
                yield return null;
            }
        }

        private static string BuildCreditsText()
        {
            var sb = new System.Text.StringBuilder();
            string title = ColorUtility.ToHtmlStringRGB(TitleColor);
            foreach (var line in CreditLines)
            {
                if (line.StartsWith("#")) sb.Append($"<size={CreditTitleFontSize}><color=#{title}>{line.Substring(1)}</color></size>");
                else sb.Append(line);
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private IEnumerator TypeText(string text)
        {
            float shown = 0f;
            while (shown < text.Length)
            {
                yield return null;
                TickVisuals();
                if (SkipPressed()) { Skipped = true; yield break; }
                if (AdvancePressed()) break;
                shown += Time.unscaledDeltaTime * CharsPerSecond;
                epilogueText.text = text.Substring(0, Mathf.Min(text.Length, Mathf.FloorToInt(shown)));
            }
            epilogueText.text = text;
        }

        // ---- 그림 ----

        private void ShowIllustration(int page, bool crossfade)
        {
            var path = Epilogue[page].Illustration;
            var texture = string.IsNullOrEmpty(path) ? null : Resources.Load<Texture2D>(path);
            if (crossfade && illustration.texture != null)
            {
                previousIllustration.texture = illustration.texture;
                previousFitter.aspectRatio = illustrationFitter.aspectRatio;
                previousIllustration.rectTransform.localScale = illustration.rectTransform.localScale;
                previousIllustration.rectTransform.anchoredPosition = illustration.rectTransform.anchoredPosition;
                previousIllustration.color = Color.white;
                previousIllustration.enabled = true;
            }
            illustration.texture = texture;
            illustration.enabled = texture != null;
            if (texture != null) illustrationFitter.aspectRatio = (float)texture.width / texture.height;
            // 그림이 있으면 아래쪽 반투명 띠에, 없으면 검은 화면 가운데에 문장을 둔다.
            band.enabled = texture != null;
            SetAnchors(band.rectTransform, 0f, texture != null ? 0f : 0.3f, 1f, texture != null ? 0.3f : 0.7f);
            motionPage = page;
            motionTime = 0f;
            SetMote(Epilogue[page].Mote);
            ApplyMotion();
        }

        private void ContinueMotion(int page)
        {
            // 같은 그림의 다음 장: 앞 장 움직임의 끝 자리에서 이 장의 움직임으로 이어 간다.
            motionPage = page;
            motionTime = 0f;
            SetMote(Epilogue[page].Mote);
        }

        private IEnumerator CrossfadeTo(int page)
        {
            ShowIllustration(page, crossfade: true);
            illustration.color = new Color(1f, 1f, 1f, 0f);
            for (float t = 0f; t < CrossfadeDuration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / CrossfadeDuration);
                illustration.color = new Color(1f, 1f, 1f, k);
                previousIllustration.color = new Color(1f, 1f, 1f, 1f - k);
                // 떠나는 그림은 조금 더 다가가며 사라진다.
                previousIllustration.rectTransform.localScale *= 1f + 0.03f * Time.unscaledDeltaTime;
                TickVisuals();
                yield return null;
            }
            illustration.color = Color.white;
            previousIllustration.enabled = false;
        }

        private void TickVisuals()
        {
            motionTime += Time.unscaledDeltaTime;
            ApplyMotion();
            TickMotes();
        }

        private void ApplyMotion()
        {
            if (motionPage < 0 || !illustration.enabled) return;
            var page = Epilogue[motionPage];
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(motionTime / PageMotionTime));
            float zoom = Mathf.Lerp(page.ZoomFrom, page.ZoomTo, k);
            var pan = Vector2.Lerp(page.PanFrom, page.PanTo, k);
            var rect = illustration.rectTransform;
            var parent = (RectTransform)panel.transform;
            rect.localScale = new Vector3(zoom, zoom, 1f);
            rect.anchoredPosition = new Vector2(pan.x * parent.rect.width, pan.y * parent.rect.height);
        }

        // ---- 빛 입자(장면마다 색과 움직임이 다르다) ----

        private void SetMote(Mote mote)
        {
            if (mote == currentMote) return;
            currentMote = mote;
            foreach (var m in motes) m.Age = m.Life; // 지금 떠 있는 것은 자연스럽게 사라지고 새 색으로 다시 난다
        }

        private void TickMotes()
        {
            if (currentMote == Mote.None || moteRoot == null) return;
            var area = ((RectTransform)panel.transform).rect;
            while (motes.Count < MoteCount) motes.Add(MakeMote());
            float dt = Time.unscaledDeltaTime;
            foreach (var m in motes)
            {
                m.Age += dt;
                if (m.Age >= m.Life) Respawn(m, area);
                float life = m.Age / m.Life;
                float alpha = Mathf.Sin(life * Mathf.PI) * m.Color.a;
                var p = m.Rect.anchoredPosition + m.Velocity * dt;
                p.x += Mathf.Sin(m.Age * 1.3f + m.Phase) * 12f * dt;
                m.Rect.anchoredPosition = p;
                float twinkle = currentMote == Mote.Holy ? 0.7f + 0.3f * Mathf.Sin(m.Age * 6f + m.Phase) : 1f;
                m.Image.color = new Color(m.Color.r, m.Color.g, m.Color.b, alpha * twinkle);
                m.Rect.sizeDelta = Vector2.one * m.Size;
                m.Image.enabled = true;
            }
        }

        private MoteDot MakeMote()
        {
            var go = new GameObject("Mote", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(moteRoot, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            var image = go.GetComponent<Image>();
            image.sprite = SoftDot();
            image.raycastTarget = false;
            image.enabled = false;
            var m = new MoteDot { Rect = rect, Image = image };
            m.Age = m.Life = 1f;
            m.Age = Random.value; // 처음엔 흩어진 시점에서 나오게
            return m;
        }

        private void Respawn(MoteDot m, Rect area)
        {
            m.Age = 0f;
            m.Phase = Random.value * 10f;
            float x = Random.Range(area.xMin, area.xMax);
            switch (currentMote)
            {
                case Mote.Dawn: // 새벽빛 금가루: 천천히 떠오른다
                    m.Rect.anchoredPosition = new Vector2(x, Random.Range(area.yMin, area.yMin + area.height * 0.6f));
                    m.Velocity = new Vector2(Random.Range(-8f, 8f), Random.Range(14f, 30f));
                    m.Color = Color.Lerp(new Color(1f, 0.85f, 0.55f, 0.75f), new Color(1f, 0.6f, 0.45f, 0.6f), Random.value);
                    m.Size = Random.Range(5f, 11f); m.Life = Random.Range(4f, 7f);
                    break;
                case Mote.Lantern: // 등불 불티: 아래에서 위로 흔들리며
                    m.Rect.anchoredPosition = new Vector2(x, area.yMin + Random.Range(0f, area.height * 0.3f));
                    m.Velocity = new Vector2(Random.Range(-10f, 10f), Random.Range(30f, 55f));
                    m.Color = Color.Lerp(new Color(1f, 0.75f, 0.35f, 0.85f), new Color(1f, 0.5f, 0.25f, 0.7f), Random.value);
                    m.Size = Random.Range(4f, 9f); m.Life = Random.Range(3f, 5f);
                    break;
                case Mote.Holy: // 성소의 빛: 위에서 천천히 내려앉으며 반짝인다
                    m.Rect.anchoredPosition = new Vector2(x, Random.Range(area.yMin + area.height * 0.3f, area.yMax));
                    m.Velocity = new Vector2(Random.Range(-5f, 5f), Random.Range(-18f, -8f));
                    m.Color = Color.Lerp(new Color(1f, 0.97f, 0.85f, 0.85f), new Color(0.85f, 0.92f, 1f, 0.7f), Random.value);
                    m.Size = Random.Range(4f, 10f); m.Life = Random.Range(4f, 6f);
                    break;
                default: // 영혼 불빛: 보랏빛이 피어오른다
                    m.Rect.anchoredPosition = new Vector2(x, Random.Range(area.yMin, area.yMin + area.height * 0.5f));
                    m.Velocity = new Vector2(Random.Range(-6f, 6f), Random.Range(18f, 36f));
                    m.Color = Color.Lerp(new Color(0.75f, 0.5f, 1f, 0.8f), new Color(0.55f, 0.75f, 1f, 0.6f), Random.value);
                    m.Size = Random.Range(6f, 13f); m.Life = Random.Range(4f, 7f);
                    break;
            }
        }

        private void ClearMotes()
        {
            currentMote = Mote.None;
            foreach (var m in motes) if (m.Image != null) m.Image.enabled = false;
        }

        private static Sprite softDot;

        private static Sprite SoftDot()
        {
            if (softDot != null) return softDot;
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            for (int j = 0; j < s; j++)
            for (int i = 0; i < s; i++)
            {
                float dx = (i + 0.5f) / s * 2f - 1f, dy = (j + 0.5f) / s * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                px[j * s + i] = new Color(1f, 1f, 1f, a * a);
            }
            tex.SetPixels(px);
            tex.Apply();
            softDot = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return softDot;
        }

        // ---- 덮개 ----

        private IEnumerator Fade(float from, float to) => FadeOver(from, to, FadeDuration);

        private IEnumerator FadeWithMotion(float from, float to)
        {
            for (float t = 0f; t < FadeDuration; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, to, t / FadeDuration));
                TickVisuals();
                yield return null;
            }
            SetFade(to);
        }

        private IEnumerator FadeOver(float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            SetFade(to);
        }

        private void SetFade(float alpha) => fade.color = new Color(0f, 0f, 0f, alpha);

        private void Finish()
        {
            routine = null;
            Close();
            var finished = onFinished;
            onFinished = null;
            finished?.Invoke();
        }

        private void BuildPanel()
        {
            panel = new GameObject("EndingCredits", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)panel.transform;
            rect.SetParent(transform, false);
            SetAnchors(rect, 0f, 0f, 1f, 1f);
            backdrop = panel.GetComponent<Image>();
            backdrop.color = Color.black;
            backdrop.raycastTarget = false;

            previousIllustration = BuildIllustration(rect, "PreviousIllustration", out previousFitter);
            illustration = BuildIllustration(rect, "Illustration", out illustrationFitter);

            var motesGO = new GameObject("Motes", typeof(RectTransform));
            moteRoot = (RectTransform)motesGO.transform;
            moteRoot.SetParent(rect, false);
            SetAnchors(moteRoot, 0f, 0f, 1f, 1f);

            var bandGO = new GameObject("TextBand", typeof(RectTransform), typeof(Image));
            var bandRect = (RectTransform)bandGO.transform;
            bandRect.SetParent(rect, false);
            band = bandGO.GetComponent<Image>();
            band.color = new Color(0f, 0f, 0f, 0.72f);
            band.raycastTarget = false;
            SetAnchors(bandRect, 0f, 0.3f, 1f, 0.7f);

            epilogueText = BuildText(rect, "Epilogue", EpilogueFontSize, TextAnchor.MiddleCenter);
            // 문장은 띠 안에 둔다. 띠 Image만 꺼도(그림 없는 장) 글자는 그대로 보인다.
            epilogueText.transform.SetParent(bandRect, false);
            SetAnchors(epilogueText.rectTransform, 0.1f, 0.1f, 0.9f, 0.9f);
            epilogueText.lineSpacing = 1.25f;

            var creditsGO = new GameObject("Credits", typeof(RectTransform));
            creditsRoot = (RectTransform)creditsGO.transform;
            creditsRoot.SetParent(rect, false);
            SetAnchors(creditsRoot, 0f, 0f, 1f, 1f);
            creditsText = BuildText(creditsRoot, "CreditsText", CreditFontSize, TextAnchor.UpperCenter);
            var creditsRect = creditsText.rectTransform;
            creditsRect.anchorMin = creditsRect.anchorMax = new Vector2(0.5f, 0.5f);
            creditsRect.pivot = new Vector2(0.5f, 0.5f);
            creditsRect.sizeDelta = new Vector2(900f, 100f);
            creditsText.verticalOverflow = VerticalWrapMode.Overflow;
            creditsText.lineSpacing = 1.4f;
            creditsText.supportRichText = true;

            hintText = BuildText(rect, "Hint", 18, TextAnchor.LowerRight);
            SetAnchors(hintText.rectTransform, 0.5f, 0.02f, 0.98f, 0.08f);
            hintText.color = TitleColor;
            hintText.text = "[Z] 다음   [Esc] 건너뛰기";

            var fadeGO = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            var fadeRect = (RectTransform)fadeGO.transform;
            fadeRect.SetParent(rect, false);
            SetAnchors(fadeRect, 0f, 0f, 1f, 1f);
            fade = fadeGO.GetComponent<Image>();
            fade.raycastTarget = false;
            SetFade(1f);

            panel.SetActive(false);
        }

        private static RawImage BuildIllustration(RectTransform parent, string name, out AspectRatioFitter fitter)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            SetAnchors(r, 0f, 0f, 1f, 1f);
            var image = go.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            fitter = go.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return image;
        }

        private static Text BuildText(Transform parent, string name, int fontSize, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = TextColor;
            text.raycastTarget = false;
            return text;
        }

        private static void SetAnchors(RectTransform rect, float x0, float y0, float x1, float y1)
        {
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static bool AdvancePressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && (keyboard.zKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame);
        }

        private static bool AdvanceHeld()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && (keyboard.zKey.isPressed || keyboard.enterKey.isPressed);
        }

        private static bool SkipPressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        }
    }
}
