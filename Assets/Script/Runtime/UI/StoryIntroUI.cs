using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aethoria.UI
{
    // 새 게임을 시작하면 숲 튜토리얼에 앞서 한 번 나오는 도입 스토리. 장마다 일러스트(UI/Story/...)를 띄우고
    // 문장을 한 글자씩 써 내려간다. 그림 모양에 따라 배치가 바뀐다:
    //   가로 그림 — 화면 가득 깔고 아래쪽 띠에 문장. 세로 그림 — 왼쪽에 통째로 보여 주고 오른쪽에 문장.
    //   그림 없는 장 — 검은 화면 가운데에 문장만.
    // Z/Enter: 쓰는 중이면 문장을 한 번에 다 보여주고, 다 썼으면 다음 장. Esc: 남은 스토리를 전부 건너뛴다.
    // 그림이 바뀌는 장에서는 화면이 어두워졌다가 다시 밝아지고, 같은 그림이 이어지면 문장만 바뀐다.
    // 시간 정지와 무관하게 돌도록 전부 실시간으로 잰다.
    public class StoryIntroUI : MonoBehaviour
    {
        private readonly struct StoryPage
        {
            public readonly string Illustration;
            public readonly string Text;
            public StoryPage(string illustration, string text) { Illustration = illustration; Text = text; }
        }

        // 문장은 줄바꿈(\n)으로 나눠 쓴다. 일러스트 경로는 Resources 기준(확장자 없이), null이면 그림 없는 장.
        // 그림 파일이 아직 없으면 그 장은 검은 화면에 문장만 나온다. 장면별 그림 설명은 Sprite/Story/스토리 이미지 프롬프트.md.
        private const string ReaperScene = "UI/Story/intro_01";    // 신전에서 영혼을 달로 보내는 네크로시아
        private const string MoonSongScene = "UI/Story/intro_02";  // 은빛 달 아래 노래하는 옛 루나벨
        private const string RedMoonScene = "UI/Story/intro_03";   // 붉은 달, 언덕으로 향하는 기사들
        private const string DuelScene = "UI/Story/intro_04";      // 절망의 언덕 결투
        private const string DefeatScene = "UI/Story/intro_05";    // 낫이 꺾이고 피를 빨리는 네크로시아
        private const string FallScene = "UI/Story/intro_06";      // 어둠의 숲으로 떨어져 덩굴에 덮이는 사신
        private const string YearsScene = "UI/Story/intro_07";     // 숲 바닥에 쓰러진 채 보랏빛 눈을 뜨는 네크로시아(얼굴 클로즈업)

        private static readonly StoryPage[] Pages =
        {
            new StoryPage(ReaperScene, "아주 먼 옛날, 이 땅의 밤에는 주인이 있었다.\n길 잃은 영혼을 거두어 달빛 너머로 보내는 사신, 네크로시아."),
            new StoryPage(ReaperScene, "사람들은 신전을 세워 사신을 섬겼고,\n밤은 두려움이 아닌 안식의 시간이었다."),
            new StoryPage(MoonSongScene, "같은 하늘 아래, 달의 노래를 지키는 이가 있었다.\n그 이름은 루나벨."),
            new StoryPage(MoonSongScene, "그러나 언제부터였을까.\n그 노래에서 피 냄새가 나기 시작한 것은."),
            new StoryPage(RedMoonScene, "그리고 그 밤, 하늘에 붉은 달이 떴다.\n짐승들은 미쳐 날뛰었고, 언덕으로 향한 기사들은\n누구 하나 돌아오지 못했다."),
            new StoryPage(DuelScene, "마지막으로 언덕에 오른 것은 사신이었다.\n밤을 지켜 온 낫과, 달을 삼킨 피가 맞부딪쳤다."),
            new StoryPage(DefeatScene, "피의 여왕은 웃으며, 사신의 피를 한 방울씩 삼켰다."),
            new StoryPage(DefeatScene, "그리고 처음으로... 사신의 낫이 꺾였다."),
            new StoryPage(FallScene, "힘도, 이름도, 영광도 빼앗긴 사신은\n언덕 아래 어둠의 숲으로 떨어졌다."),
            new StoryPage(FallScene, "숲은 아무 말 없이, 그녀를 깊이 덮어 감추었다."),
            new StoryPage(YearsScene, "오랜 세월이 흘렀다.\n사신을 섬기던 신전은 폐허가 되었고, 사람들은 그 이름조차 잊었다."),
            new StoryPage(YearsScene, "하늘에는 여전히, 붉은 달이 걸려 있었다."),
            // 마지막 각성 장은 원래 스토리처럼 검은 화면에 문장만 띄우고 곧장 숲 튜토리얼로 넘어간다.
            new StoryPage(null, "어둠의 숲 깊은 곳.\n잊혀진 사신이, 다시 눈을 뜬다."),
        };

        // 가로세로 비율이 이보다 작으면(세로로 길면) 왼쪽 그림 + 오른쪽 문장 배치를 쓴다.
        private const float PortraitAspectLimit = 1.2f;
        private const int DefaultFontSize = 28;
        private const int PortraitFontSize = 25;

        private const float CharsPerSecond = 28f;
        private const float FadeDuration = 0.45f;
        private const float FirstPageDelay = 0.4f;

        private GameObject panel;
        private RawImage illustration;
        private RectTransform illustrationArea;
        private AspectRatioFitter illustrationFitter;
        private RectTransform bandRect;
        private Image bandImage;
        private Text storyText;
        private Text hintText;
        private Image fade;
        private System.Action onFinished;
        private Coroutine routine;

        public bool IsOpen => panel != null && panel.activeSelf;

        public void Initialize()
        {
            BuildPanel();
        }

        private void BuildPanel()
        {
            panel = new GameObject("StoryIntro", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)panel.transform;
            rect.SetParent(transform, false);
            Stretch(rect);
            panel.GetComponent<Image>().color = Color.black;

            // 그림이 놓일 칸(배치마다 위치가 바뀐다). 그림은 이 칸 안에서 비율을 지키며 맞춰진다(AspectRatioFitter).
            var areaGO = new GameObject("IllustrationArea", typeof(RectTransform));
            illustrationArea = (RectTransform)areaGO.transform;
            illustrationArea.SetParent(rect, false);
            Stretch(illustrationArea);

            var illustGO = new GameObject("Illustration", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            var illustRect = (RectTransform)illustGO.transform;
            illustRect.SetParent(illustrationArea, false);
            Stretch(illustRect);
            illustration = illustGO.GetComponent<RawImage>();
            illustration.raycastTarget = false;
            illustrationFitter = illustGO.GetComponent<AspectRatioFitter>();
            illustrationFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

            // 문장 띠: 단색 반투명 판. 위치는 배치마다 바뀐다(ApplyLayout).
            var bandGO = new GameObject("TextBand", typeof(RectTransform), typeof(Image));
            bandRect = (RectTransform)bandGO.transform;
            bandRect.SetParent(rect, false);
            bandRect.offsetMin = Vector2.zero;
            bandRect.offsetMax = Vector2.zero;
            bandImage = bandGO.GetComponent<Image>();
            bandImage.raycastTarget = false;

            storyText = BuildText(bandRect, "Text", new Vector2(0.1f, 0.18f), new Vector2(0.9f, 0.95f), DefaultFontSize, new Color(0.93f, 0.9f, 0.97f), TextAnchor.MiddleCenter);
            storyText.lineSpacing = 1.25f;
            hintText = BuildText(bandRect, "Hint", new Vector2(0.6f, 0f), new Vector2(0.98f, 0.2f), 18, new Color(0.73f, 0.55f, 0.91f), TextAnchor.MiddleRight);
            hintText.text = "[Z] 다음   [Esc] 건너뛰기";

            var fadeGO = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            var fadeRect = (RectTransform)fadeGO.transform;
            fadeRect.SetParent(rect, false);
            Stretch(fadeRect);
            fade = fadeGO.GetComponent<Image>();
            fade.color = Color.black;
            fade.raycastTarget = false;

            panel.SetActive(false);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Text BuildText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, int fontSize, Color color, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        public void Play(System.Action finished = null)
        {
            onFinished = finished;
            panel.SetActive(true);
            // 다른 HUD 요소보다 위에 그려지게 맨 뒤 자식으로 옮긴다.
            panel.transform.SetAsLastSibling();
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            SetFade(1f);
            storyText.text = "";
            yield return new WaitForSecondsRealtime(FirstPageDelay);

            for (int i = 0; i < Pages.Length; i++)
            {
                // 같은 그림이 이어지는 장은 화면을 다시 어둡게 하지 않고 문장만 바꾼다.
                bool sameScene = i > 0 && Pages[i].Illustration == Pages[i - 1].Illustration;
                if (!sameScene) ShowIllustration(Pages[i].Illustration);
                storyText.text = "";
                if (!sameScene) yield return Fade(1f, 0f);
                if (SkipPressed()) break;

                bool skipped = false;
                yield return TypeText(Pages[i].Text, () => skipped = true);
                if (skipped) break;

                // 다 쓴 문장을 넘기는 입력. 문장을 한 번에 띄운 그 프레임의 입력으로 바로 넘어가지 않게 한 프레임 쉰다.
                yield return null;
                while (!AdvancePressed())
                {
                    if (SkipPressed())
                    {
                        skipped = true;
                        break;
                    }
                    yield return null;
                }
                if (skipped) break;

                bool nextSameScene = i + 1 < Pages.Length && Pages[i + 1].Illustration == Pages[i].Illustration;
                if (!nextSameScene) yield return Fade(0f, 1f);
            }

            Finish();
        }

        private IEnumerator TypeText(string text, System.Action onSkip)
        {
            float shown = 0f;
            while (shown < text.Length)
            {
                yield return null;
                if (SkipPressed())
                {
                    onSkip();
                    yield break;
                }
                if (AdvancePressed())
                {
                    break;
                }
                shown += Time.unscaledDeltaTime * CharsPerSecond * Aethoria.Save.GameSettings.DialogueSpeedMultiplier;
                storyText.text = text.Substring(0, Mathf.Min(text.Length, Mathf.FloorToInt(shown)));
            }
            storyText.text = text;
        }

        private void ShowIllustration(string path)
        {
            var texture = string.IsNullOrEmpty(path) ? null : Resources.Load<Texture2D>(path);
            illustration.texture = texture;
            illustration.enabled = texture != null;
            if (texture == null)
            {
                ApplyLayout(Layout.TextOnly);
                return;
            }
            float aspect = (float)texture.width / texture.height;
            illustrationFitter.aspectRatio = aspect;
            ApplyLayout(aspect < PortraitAspectLimit ? Layout.Portrait : Layout.Wide);
        }

        private enum Layout { Wide, Portrait, TextOnly }

        private void ApplyLayout(Layout layout)
        {
            switch (layout)
            {
                case Layout.Wide:
                    // 화면 가득 + 아래쪽 띠.
                    SetAnchors(illustrationArea, 0f, 0f, 1f, 1f);
                    illustrationFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    SetAnchors(bandRect, 0f, 0f, 1f, 0.3f);
                    bandImage.color = new Color(0f, 0f, 0f, 0.72f);
                    break;
                case Layout.Portrait:
                    // 왼쪽에 세로 그림을 통째로, 오른쪽에 문장.
                    SetAnchors(illustrationArea, 0.03f, 0.03f, 0.5f, 0.97f);
                    illustrationFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    SetAnchors(bandRect, 0.5f, 0.25f, 0.99f, 0.75f);
                    bandImage.color = new Color(0f, 0f, 0f, 0f);
                    SetAnchors(storyText.rectTransform, 0.02f, 0.18f, 0.98f, 0.95f);
                    storyText.fontSize = PortraitFontSize;
                    return;
                default:
                    // 검은 화면 가운데에 문장만.
                    SetAnchors(bandRect, 0.1f, 0.3f, 0.9f, 0.7f);
                    bandImage.color = new Color(0f, 0f, 0f, 0f);
                    break;
            }
            SetAnchors(storyText.rectTransform, 0.1f, 0.18f, 0.9f, 0.95f);
            storyText.fontSize = DefaultFontSize;
        }

        private static void SetAnchors(RectTransform rect, float x0, float y0, float x1, float y1)
        {
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private IEnumerator Fade(float from, float to)
        {
            for (float t = 0f; t < FadeDuration; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, to, t / FadeDuration));
                yield return null;
            }
            SetFade(to);
        }

        private void SetFade(float alpha)
        {
            fade.color = new Color(0f, 0f, 0f, alpha);
        }

        private void Finish()
        {
            routine = null;
            panel.SetActive(false);
            illustration.texture = null;
            var finished = onFinished;
            onFinished = null;
            finished?.Invoke();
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
