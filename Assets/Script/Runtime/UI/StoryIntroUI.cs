using System.Collections;
using System.Collections.Generic;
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
    // 그림이 바뀌는 장에서는 책장이 넘어가고(StoryIntroUI.Book.cs), 같은 그림이 이어지면 문장만 바뀐다.
    // 시간 정지와 무관하게 돌도록 전부 실시간으로 잰다.
    // 연출(2026-11-30): 장면마다 그림이 아주 천천히 확대·이동하고(SceneMotion), 그림 위로 분위기 입자(영혼 불빛·핏빛 불씨·
    // 낙엽·먼지)가 떠다닌다. "사신의 낫이 꺾였다" 장은 번쩍임과 흔들림으로 강조한다(Impact). 마지막에는 검은 화면 문장 뒤에
    // 숲 바닥에서 보랏빛 눈을 뜨는 그림(intro_08)이 문장 없이 잠깐 떠오르고, 그대로 튜토리얼의 눈꺼풀 연출로 이어진다.
    // 2026-12-04: 그림이 바뀔 때 검게 끊지 않고 겹쳐 넘어가고(가로 그림끼리), 핵심 세 장면에 컷인이 들어간다
    // (결투: 루나벨 돌진과 사신의 일섬이 엇갈림 / 낫이 꺾임: 붉은 사선 / 각성: 눈을 뜨는 클로즈업). StoryIntroUI.CutIns.cs.
    public partial class StoryIntroUI : MonoBehaviour
    {
        private readonly struct StoryPage
        {
            public readonly string Illustration;
            public readonly string Text;
            public readonly bool Impact; // 이 장이 시작될 때 화면이 번쩍이고 흔들린다
            public readonly CutIn CutIn;  // 이 장이 시작될 때 도는 컷인(있으면 Impact 대신)
            public readonly float Music;  // 이 장이 시작될 때 배경 음악 볼륨 배율(0~1). 음수면 그대로 둔다
            public readonly float MusicFade;
            public StoryPage(string illustration, string text, bool impact = false, CutIn cutIn = CutIn.None, float music = -1f, float musicFade = 1.5f)
            {
                Illustration = illustration; Text = text; Impact = impact; CutIn = cutIn; Music = music; MusicFade = musicFade;
            }
        }

        private enum Mote { None, Souls, Silver, Embers, Clash, Blood, Leaves, Dust }

        // 장면마다 그림 움직임(확대 from→to, 이동 from→to: -1~1 = 확대로 생긴 여백 끝까지)과 입자 종류.
        private readonly struct SceneMotion
        {
            public readonly float ZoomFrom, ZoomTo;
            public readonly Vector2 PanFrom, PanTo;
            public readonly Mote Mote;
            public readonly float Tremble; // 계속 잔잔히 떨리는 정도(px)
            public SceneMotion(float zoomFrom, float zoomTo, Vector2 panFrom, Vector2 panTo, Mote mote, float tremble = 0f)
            {
                ZoomFrom = zoomFrom; ZoomTo = zoomTo; PanFrom = panFrom; PanTo = panTo; Mote = mote; Tremble = tremble;
            }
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
        private const string AwakenScene = "UI/Story/intro_08";    // 각성: 어둠 속에서 보랏빛 눈을 번쩍 뜨는 순간(문장 없이 잠깐)

        private static SceneMotion MotionFor(string scene)
        {
            switch (scene)
            {
                case ReaperScene: return new SceneMotion(1.04f, 1.13f, new Vector2(0f, -0.4f), new Vector2(0f, 0.5f), Mote.Souls);
                case MoonSongScene: return new SceneMotion(1.13f, 1.04f, new Vector2(0f, 0.5f), Vector2.zero, Mote.Silver);
                case RedMoonScene: return new SceneMotion(1.1f, 1.12f, new Vector2(-0.8f, 0f), new Vector2(0.8f, 0f), Mote.Embers);
                case DuelScene: return new SceneMotion(1.06f, 1.16f, Vector2.zero, new Vector2(0f, 0.2f), Mote.Clash, 1.5f);
                case DefeatScene: return new SceneMotion(1.14f, 1.05f, new Vector2(0.2f, 0.3f), Vector2.zero, Mote.Blood);
                case FallScene: return new SceneMotion(1.12f, 1.12f, new Vector2(0f, 0.9f), new Vector2(0f, -0.9f), Mote.Leaves);
                case YearsScene: return new SceneMotion(1.03f, 1.12f, Vector2.zero, new Vector2(0.1f, 0.1f), Mote.Dust);
                case AwakenScene: return new SceneMotion(1.0f, 1.12f, Vector2.zero, Vector2.zero, Mote.Souls);
                default: return new SceneMotion(1f, 1f, Vector2.zero, Vector2.zero, Mote.None);
            }
        }

        private static readonly StoryPage[] Pages =
        {
            new StoryPage(ReaperScene, "아주 먼 옛날, 이 땅의 밤에는 주인이 있었다.\n길 잃은 영혼을 거두어 달빛 너머로 보내는 사신, 네크로시아.", music: 1f, musicFade: 0f),
            new StoryPage(ReaperScene, "사람들은 신전을 세워 사신을 섬겼고,\n밤은 두려움이 아닌 안식의 시간이었다."),
            new StoryPage(MoonSongScene, "같은 하늘 아래, 달의 노래를 지키는 이가 있었다.\n그 이름은 루나벨."),
            new StoryPage(MoonSongScene, "그러나 언제부터였을까.\n그 노래에서 피 냄새가 나기 시작한 것은."),
            new StoryPage(RedMoonScene, "그리고 그 밤, 하늘에 붉은 달이 떴다.\n짐승들은 미쳐 날뛰었고, 언덕으로 향한 기사들은\n누구 하나 돌아오지 못했다.", music: 0.7f, musicFade: 2.5f),
            new StoryPage(DuelScene, "마지막으로 언덕에 오른 것은 사신이었다.\n밤을 지켜 온 낫과, 달을 삼킨 피가 맞부딪쳤다.", cutIn: CutIn.Duel),
            new StoryPage(DefeatScene, "피의 여왕은 웃으며, 사신의 피를 한 방울씩 삼켰다."),
            new StoryPage(DefeatScene, "그리고 처음으로... 사신의 낫이 꺾였다.", cutIn: CutIn.Break, music: 0f, musicFade: 0.5f),
            new StoryPage(FallScene, "힘도, 이름도, 영광도 빼앗긴 사신은\n언덕 아래 어둠의 숲으로 떨어졌다.", music: 0.4f, musicFade: 3.5f),
            new StoryPage(FallScene, "숲은 아무 말 없이, 그녀를 깊이 덮어 감추었다."),
            new StoryPage(YearsScene, "오랜 세월이 흘렀다.\n사신을 섬기던 신전은 폐허가 되었고, 사람들은 그 이름조차 잊었다."),
            new StoryPage(YearsScene, "부러진 낫은 그녀의 곁에서 조용히 다시 이어졌지만,\n사신은 깨어나지 않았다."),
            new StoryPage(YearsScene, "하늘에는 여전히, 붉은 달이 걸려 있었다."),
            // 각성 장은 원래 스토리처럼 검은 화면에 문장만 띄운다.
            new StoryPage(null, "어둠의 숲 깊은 곳.\n잊혀진 사신이, 다시 눈을 뜬다.", music: 0f, musicFade: 2.5f),
            // 그다음 문장 없이, 보랏빛 눈을 뜨는 그림을 잠깐 띄우고 숲 튜토리얼(눈꺼풀이 열리는 연출)로 넘어간다. 그림이 없으면 건너뛴다.
            new StoryPage(AwakenScene, "", cutIn: CutIn.Eye),
        };

        private const float SceneMotionSeconds = 16f;   // 한 장면의 확대·이동이 끝나는 시간(이후엔 멈춰 있다)
        private const float RevealHoldSeconds = 2.6f;   // 문장 없는 장(각성 그림)을 보여 주는 시간
        private const float ImpactShake = 22f;          // px
        private const float ImpactShakeSeconds = 0.55f;
        private const int MaxMotes = 46;

        // 가로세로 비율이 이보다 작으면(세로로 길면) 왼쪽 그림 + 오른쪽 문장 배치를 쓴다.
        private const float PortraitAspectLimit = 1.2f;
        private const int DefaultFontSize = 28;
        private const int PortraitFontSize = 25;

        private const float CharsPerSecond = 28f;
        private const float FadeDuration = 0.45f;
        private const float FirstPageDelay = 1.0f;      // 시작 직후 검은 화면으로 한 박자 쉰다
        private const float FirstFadeDuration = 1.8f;   // 첫 장은 천천히 밝아진다
        private const float TextFadeSeconds = 0.25f;    // 같은 그림에서 문장이 바뀔 때 앞 문장이 스러지는 시간
        private const string HeartbeatSfx = "Audio/Sfx/low_hp_heartbeat";
        // 도입 스토리 전용 곡(Sound/Game Bgm/1_시스템/스토리 도입). 파일이 아직 없으면 튜토리얼 숲 곡을 튼다.
        private const string StoryBgmPath = "Audio/Bgm/story_intro";
        private const string StoryBgmFallbackPath = "Audio/Bgm/tutorial_forest";

        private GameObject panel;
        private RawImage illustration;
        private RectTransform illustrationArea;
        private AspectRatioFitter illustrationFitter;
        private RectTransform bandRect;
        private Image bandImage;
        private Text storyText;
        private Text hintText;
        private Image fade;
        private Image flash;
        private RectTransform illustrationRect;
        private RectTransform moteLayer;
        private System.Action onFinished;

        private SceneMotion motion;
        private float sceneStart;
        private float shakeUntil;
        private float flashAlpha;
        private Color flashColor = Color.white;
        private float moteTimer;

        private struct MoteState
        {
            public Image Image;
            public Vector2 Pos, Vel;
            public float Life, MaxLife, Size, Phase, Spin;
            public Color Color;
            public bool Alive;
        }
        private readonly List<MoteState> motes = new List<MoteState>();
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
            illustrationRect = illustRect;
            illustrationFitter = illustGO.GetComponent<AspectRatioFitter>();
            illustrationFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            areaGO.AddComponent<RectMask2D>(); // 확대·흔들림으로 그림이 칸 밖으로 나가지 않게
            BuildPageLayers(); // 책장 넘김(그림 위, 입자 아래)

            // 분위기 입자 층(그림 위, 문장 띠 아래).
            var moteGO = new GameObject("Motes", typeof(RectTransform));
            moteLayer = (RectTransform)moteGO.transform;
            moteLayer.SetParent(illustrationArea, false);
            Stretch(moteLayer);
            var moteSprite = Aethoria.Fx.FxUtil.SoftCircleSprite;
            for (int i = 0; i < MaxMotes; i++)
            {
                var go = new GameObject("Mote", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(moteLayer, false);
                var img = go.GetComponent<Image>();
                img.sprite = moteSprite;
                img.raycastTarget = false;
                img.enabled = false;
                motes.Add(new MoteState { Image = img });
            }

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

            // 강조 번쩍임(Impact). 페이드보다 아래라 장면 전환 중에는 함께 가려진다.
            var flashGO = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            var flashRect = (RectTransform)flashGO.transform;
            flashRect.SetParent(rect, false);
            Stretch(flashRect);
            flashRect.SetSiblingIndex(fadeRect.GetSiblingIndex());
            flash = flashGO.GetComponent<Image>();
            flash.color = Color.clear;
            flash.raycastTarget = false;

            BuildCutLayer(rect); // 맨 위(페이드보다도 위): 각성 컷인은 검은 화면 위에 뜬다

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
            Aethoria.Bootstrap.BgmPlayer.Play(StoryBgmPath, 0f, fallbackPath: StoryBgmFallbackPath);
            panel.SetActive(true);
            // 다른 HUD 요소보다 위에 그려지게 맨 뒤 자식으로 옮긴다.
            panel.transform.SetAsLastSibling();
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            SetFade(1f);
            musicLevel = 1f;
            storyText.text = "";
            SetBandVisible(false);
            yield return new WaitForSecondsRealtime(FirstPageDelay);

            // 책 표지가 떠올랐다가 넘어가며 첫 그림이 드러난다.
            bool bookSkipped = false;
            yield return OpenBook(() => bookSkipped = true);
            if (bookSkipped) { Finish(); yield break; }
            bool bookOpened = illustration.enabled;

            bool crossIn = false; // 앞 장이 검게 끊지 않고 끝났다: 이번 장은 책장을 넘겨 드러낸다
            for (int i = 0; i < Pages.Length; i++)
            {
                bool opened = i == 0 && bookOpened; // 첫 장은 표지를 넘기며 이미 드러났다
                // 같은 그림이 이어지는 장은 화면을 다시 어둡게 하지 않고 문장만 바꾼다.
                bool sameScene = i > 0 && Pages[i].Illustration == Pages[i - 1].Illustration;
                bool reveal = string.IsNullOrEmpty(Pages[i].Text);
                // 문장 없는 장(각성 그림)은 그림이 없으면 건너뛴다.
                if (reveal && (string.IsNullOrEmpty(Pages[i].Illustration) || Resources.Load<Texture2D>(Pages[i].Illustration) == null)) continue;
                if (Pages[i].Music >= 0f) SetMusic(Pages[i].Music, Pages[i].MusicFade);
                // 같은 그림에서 문장만 바뀌면 앞 문장을 툭 지우지 않고 스러지게 한다.
                if (sameScene && storyText.text.Length > 0) yield return FadeTextOut();
                storyText.text = "";
                SetTextAlpha(1f);
                bool cutSkipped = false;
                if (!sameScene && !opened)
                {
                    if (crossIn) yield return PageTurnTo(Pages[i].Illustration, () => cutSkipped = true);
                    else ShowIllustration(Pages[i].Illustration);
                }
                if (cutSkipped) break;
                SetBandVisible(!reveal);
                if (opened && !reveal) yield return FadeBandIn();
                // 각성 컷인은 검은 화면 위에서 눈을 뜬 뒤 그림을 드러낸다.
                if (Pages[i].CutIn == CutIn.Eye)
                {
                    yield return EyeCutIn(() => cutSkipped = true);
                    if (cutSkipped) break;
                }
                else if (!sameScene && !crossIn && !opened) yield return Fade(1f, 0f, i == 0 ? FirstFadeDuration : FadeDuration);
                crossIn = false;
                // 그림 없이 검은 화면에 문장만 뜨는 장(각성 직전): 정적 속에 심장 소리.
                if (!reveal && string.IsNullOrEmpty(Pages[i].Illustration)) Aethoria.Bootstrap.SfxPlayer.TryPlay(HeartbeatSfx, 0.85f);
                if (SkipPressed()) break;
                if (Pages[i].CutIn == CutIn.Duel) yield return DuelCutIn(() => cutSkipped = true);
                else if (Pages[i].CutIn == CutIn.Break) yield return BreakCutIn(() => cutSkipped = true);
                else if (Pages[i].Impact) TriggerImpact(reveal ? new Color(0.72f, 0.45f, 1f) : new Color(1f, 0.85f, 0.85f));
                if (cutSkipped) break;

                if (reveal)
                {
                    // 문장 없이 잠깐 보여 주고(입력하면 바로) 넘어간다.
                    bool revealSkipped = false;
                    for (float t = 0f; t < RevealHoldSeconds; t += Time.unscaledDeltaTime)
                    {
                        yield return null;
                        if (SkipPressed()) { revealSkipped = true; break; }
                        if (AdvancePressed()) break;
                    }
                    if (revealSkipped) break;
                    if (i + 1 >= Pages.Length || Pages[i + 1].Illustration != Pages[i].Illustration) yield return Fade(0f, 1f);
                    continue;
                }

                bool skipped = false;
                yield return TypeText(Pages[i].Text, () => skipped = true);
                if (skipped) break;

                // 다 쓴 문장을 넘기는 입력. 문장을 한 번에 띄운 그 프레임의 입력으로 바로 넘어가지 않게 한 프레임 쉰다.
                yield return null;
                float waitStart = Time.unscaledTime;
                while (!AdvancePressed())
                {
                    if (SkipPressed())
                    {
                        skipped = true;
                        break;
                    }
                    // 다 쓴 뒤에는 넘기기 안내가 천천히 숨 쉬듯 깜빡인다.
                    SetHintAlpha(0.55f + 0.45f * Mathf.Cos((Time.unscaledTime - waitStart) * 3.2f));
                    yield return null;
                }
                if (skipped) break;

                bool nextSameScene = i + 1 < Pages.Length && Pages[i + 1].Illustration == Pages[i].Illustration;
                if (!nextSameScene)
                {
                    if (CanTurnPage(i, i + 1)) crossIn = true;
                    else yield return Fade(0f, 1f);
                }
            }

            Finish();
        }

        // 한 글자씩 쓴다. 아직 안 쓴 글자도 투명하게 미리 깔아 두어(가운데 정렬) 줄이 쓰는 동안 좌우·위아래로 출렁이지 않는다.
        // 쉼표·마침표·줄바꿈 뒤에는 잠깐 숨을 고른다("..."는 점마다 짧게 끊어 말줄임처럼).
        private IEnumerator TypeText(string text, System.Action onSkip)
        {
            float speed = Mathf.Max(0.1f, Aethoria.Save.GameSettings.DialogueSpeedMultiplier);
            float shown = 0f;
            float hold = 0f;
            int count = 0;
            SetHintAlpha(0.3f);
            SetTyped(text, 0);
            while (count < text.Length)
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
                float dt = Time.unscaledDeltaTime;
                if (hold > 0f)
                {
                    hold -= dt;
                    continue;
                }
                shown += dt * CharsPerSecond * speed;
                int target = Mathf.Min(text.Length, Mathf.FloorToInt(shown));
                while (count < target)
                {
                    count++;
                    float pause = count < text.Length ? PauseAfter(text, count - 1) : 0f;
                    if (pause > 0f)
                    {
                        hold = pause / speed;
                        shown = count;
                        break;
                    }
                }
                SetTyped(text, count);
            }
            storyText.text = text;
            SetHintAlpha(1f);
        }

        private static float PauseAfter(string text, int index)
        {
            char c = text[index];
            char next = index + 1 < text.Length ? text[index + 1] : '\0';
            switch (c)
            {
                case '\n': return 0.32f;
                case '.': return next == '.' ? 0.13f : 0.32f;
                case ',': return 0.18f;
                case '?':
                case '!': return 0.3f;
                default: return 0f;
            }
        }

        private void SetTyped(string text, int count)
        {
            if (count >= text.Length) { storyText.text = text; return; }
            storyText.text = text.Substring(0, count) + "<color=#00000000>" + text.Substring(count) + "</color>";
        }

        private IEnumerator FadeTextOut()
        {
            for (float t = 0f; t < TextFadeSeconds; t += Time.unscaledDeltaTime)
            {
                SetTextAlpha(1f - t / TextFadeSeconds);
                yield return null;
            }
            SetTextAlpha(0f);
        }

        private void SetTextAlpha(float alpha)
        {
            var c = storyText.color;
            storyText.color = new Color(c.r, c.g, c.b, alpha);
        }

        private void SetHintAlpha(float alpha)
        {
            var c = hintText.color;
            hintText.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        }

        // 도입 스토리의 음악 흐름: 평온한 주제곡 → 붉은 달에서 낮아짐 → 낫이 꺾이며 정적 → 숲에서 다시 낮게 → 각성 직전 정적.
        private float musicLevel = 1f;

        private void SetMusic(float level, float seconds)
        {
            musicLevel = level;
            Aethoria.Bootstrap.BgmPlayer.FadeTo(level, seconds);
        }

        private void ShowIllustration(string path)
        {
            var texture = string.IsNullOrEmpty(path) ? null : Resources.Load<Texture2D>(path);
            illustration.texture = texture;
            illustration.enabled = texture != null;
            // 새 장면: 움직임을 처음부터, 지난 장면의 입자는 지운다.
            motion = texture != null ? MotionFor(path) : MotionFor(null);
            sceneStart = Time.unscaledTime;
            moteTimer = 0f;
            ClearMotes();
            ApplyMotion();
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

        private IEnumerator Fade(float from, float to, float duration = FadeDuration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration)));
                yield return null;
            }
            SetFade(to);
        }

        private void SetFade(float alpha)
        {
            fade.color = new Color(0f, 0f, 0f, alpha);
        }

        private void SetBandVisible(bool visible)
        {
            bandRect.gameObject.SetActive(visible);
        }

        private void TriggerImpact(Color color)
        {
            flashColor = color;
            flashAlpha = 0.85f;
            shakeUntil = Time.unscaledTime + ImpactShakeSeconds;
            // 효과음 파일(Audio/Sfx/story_impact)이 있으면 함께 튼다.
            Aethoria.Bootstrap.SfxPlayer.TryPlay(Aethoria.Bootstrap.SfxPlayer.StoryImpact);
        }

        private void Update()
        {
            if (panel == null || !panel.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            ApplyMotion();

            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.Max(0f, flashAlpha - dt / 0.4f);
                flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, flashAlpha);
            }
            TickMotes(dt);
            TickCutFlash(dt);
        }

        // 확대·이동(천천히 감속) + 잔잔한 떨림 + 강조 흔들림.
        private void ApplyMotion()
        {
            if (illustrationRect == null) return;
            float t = Mathf.Clamp01((Time.unscaledTime - sceneStart) / SceneMotionSeconds);
            float e = 1f - (1f - t) * (1f - t);
            float zoom = Mathf.Lerp(motion.ZoomFrom, motion.ZoomTo, e);
            if (zoom <= 0f) zoom = 1f;
            if (Time.unscaledTime < punchUntil)
            {
                float pk = (punchUntil - Time.unscaledTime) / PunchSeconds;
                zoom *= 1f + PunchAmount * pk * pk;
            }
            illustrationRect.localScale = new Vector3(zoom, zoom, 1f);

            Vector2 size = illustrationRect.rect.size;
            Vector2 margin = size * (zoom - 1f) * 0.5f;
            Vector2 pan = Vector2.Lerp(motion.PanFrom, motion.PanTo, e);
            Vector2 offset = new Vector2(pan.x * margin.x, pan.y * margin.y);

            float now = Time.unscaledTime;
            if (motion.Tremble > 0f)
                offset += new Vector2(Mathf.PerlinNoise(now * 3f, 0f) - 0.5f, Mathf.PerlinNoise(0f, now * 3f) - 0.5f) * 2f * motion.Tremble;
            if (now < shakeUntil)
            {
                float k = (shakeUntil - now) / ImpactShakeSeconds;
                offset += Random.insideUnitCircle * ImpactShake * k * k;
            }
            illustrationRect.anchoredPosition = offset;
        }

        private void ClearMotes()
        {
            for (int i = 0; i < motes.Count; i++)
            {
                var m = motes[i];
                m.Alive = false;
                if (m.Image != null) m.Image.enabled = false;
                motes[i] = m;
            }
        }

        private float MoteInterval(Mote mote)
        {
            switch (mote)
            {
                case Mote.Souls: return 0.22f;
                case Mote.Silver: return 0.3f;
                case Mote.Embers: return 0.12f;
                case Mote.Clash: return 0.08f;
                case Mote.Blood: return 0.2f;
                case Mote.Leaves: return 0.28f;
                case Mote.Dust: return 0.25f;
                default: return 0f;
            }
        }

        private void TickMotes(float dt)
        {
            if (moteLayer == null) return;
            if (motion.Mote != Mote.None && illustration.enabled && !pageTurning)
            {
                moteTimer -= dt;
                if (moteTimer <= 0f)
                {
                    moteTimer = MoteInterval(motion.Mote) * Random.Range(0.6f, 1.4f);
                    SpawnMote(motion.Mote);
                }
            }

            Vector2 area = moteLayer.rect.size;
            float now = Time.unscaledTime;
            for (int i = 0; i < motes.Count; i++)
            {
                var m = motes[i];
                if (!m.Alive) continue;
                m.Life += dt;
                if (m.Life >= m.MaxLife)
                {
                    m.Alive = false;
                    m.Image.enabled = false;
                    motes[i] = m;
                    continue;
                }
                float sway = Mathf.Sin(now * 1.6f + m.Phase);
                m.Pos += (m.Vel + new Vector2(sway * 18f / Mathf.Max(1f, area.x), 0f)) * dt;
                float u = m.Life / m.MaxLife;
                float alpha = Mathf.Sin(u * Mathf.PI); // 서서히 나타났다 사라진다
                var c = m.Color;
                c.a *= alpha;
                m.Image.color = c;
                var rt = m.Image.rectTransform;
                rt.anchoredPosition = new Vector2((m.Pos.x - 0.5f) * area.x, (m.Pos.y - 0.5f) * area.y);
                if (m.Spin != 0f)
                {
                    rt.localRotation = Quaternion.Euler(0f, 0f, m.Phase * 57f + now * m.Spin);
                    rt.localScale = new Vector3(0.35f + 0.65f * Mathf.Abs(Mathf.Sin(now * 1.3f + m.Phase)), 1f, 1f);
                }
                motes[i] = m;
            }
        }

        // 위치는 0~1(입자 층 비율), 속도는 px/초를 층 크기로 나눠 비율로 저장한다.
        private void SpawnMote(Mote mote)
        {
            int slot = -1;
            for (int i = 0; i < motes.Count; i++) if (!motes[i].Alive) { slot = i; break; }
            if (slot < 0) return;
            Vector2 area = moteLayer.rect.size;
            if (area.x < 1f || area.y < 1f) return;

            var m = motes[slot];
            m.Alive = true;
            m.Life = 0f;
            m.Phase = Random.value * Mathf.PI * 2f;
            m.Spin = 0f;
            Vector2 velPx;
            switch (mote)
            {
                case Mote.Souls: // 보랏빛 영혼 불빛이 아래에서 위로 천천히
                    m.Pos = new Vector2(Random.Range(0.1f, 0.9f), Random.Range(0.0f, 0.45f));
                    velPx = new Vector2(Random.Range(-10f, 10f), Random.Range(28f, 55f));
                    m.Size = Random.Range(10f, 22f);
                    m.Color = Color.Lerp(new Color(0.72f, 0.5f, 1f, 0.85f), new Color(0.92f, 0.85f, 1f, 0.85f), Random.value);
                    m.MaxLife = Random.Range(4f, 6.5f);
                    break;
                case Mote.Silver: // 은빛 달빛 가루
                    m.Pos = new Vector2(Random.Range(0f, 1f), Random.Range(0.2f, 1f));
                    velPx = new Vector2(Random.Range(-8f, 8f), Random.Range(-6f, 10f));
                    m.Size = Random.Range(4f, 9f);
                    m.Color = new Color(0.9f, 0.92f, 1f, 0.8f);
                    m.MaxLife = Random.Range(3.5f, 6f);
                    break;
                case Mote.Embers: // 핏빛 불씨가 바람에 날리며 오른다
                    m.Pos = new Vector2(Random.Range(-0.05f, 0.9f), Random.Range(0f, 0.35f));
                    velPx = new Vector2(Random.Range(25f, 60f), Random.Range(40f, 90f));
                    m.Size = Random.Range(5f, 11f);
                    m.Color = Color.Lerp(new Color(1f, 0.25f, 0.15f, 0.9f), new Color(1f, 0.6f, 0.3f, 0.9f), Random.value);
                    m.MaxLife = Random.Range(2.5f, 4.5f);
                    break;
                case Mote.Clash: // 결투: 보랏빛과 진홍빛 불꽃이 가운데에서 튄다
                {
                    m.Pos = new Vector2(Random.Range(0.4f, 0.6f), Random.Range(0.45f, 0.7f));
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    velPx = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(60f, 160f);
                    m.Size = Random.Range(5f, 12f);
                    m.Color = Random.value < 0.5f ? new Color(0.75f, 0.45f, 1f, 0.95f) : new Color(1f, 0.25f, 0.2f, 0.95f);
                    m.MaxLife = Random.Range(1f, 2f);
                    break;
                }
                case Mote.Blood: // 핏방울 같은 붉은 가루가 천천히 가라앉는다
                    m.Pos = new Vector2(Random.Range(0.1f, 0.9f), Random.Range(0.6f, 1f));
                    velPx = new Vector2(Random.Range(-6f, 6f), Random.Range(-35f, -18f));
                    m.Size = Random.Range(5f, 10f);
                    m.Color = new Color(0.85f, 0.08f, 0.12f, 0.85f);
                    m.MaxLife = Random.Range(3.5f, 5.5f);
                    break;
                case Mote.Leaves: // 검푸른 잎이 뒤집히며 떨어진다
                    m.Pos = new Vector2(Random.Range(0f, 1f), Random.Range(0.85f, 1.05f));
                    velPx = new Vector2(Random.Range(-20f, 20f), Random.Range(-70f, -40f));
                    m.Size = Random.Range(12f, 20f);
                    m.Color = Color.Lerp(new Color(0.18f, 0.32f, 0.2f, 0.9f), new Color(0.45f, 0.3f, 0.6f, 0.9f), Random.value);
                    m.MaxLife = Random.Range(4f, 6f);
                    m.Spin = Random.Range(-90f, 90f);
                    break;
                default: // Dust: 빛줄기 속 먼지
                    m.Pos = new Vector2(Random.Range(0f, 1f), Random.Range(0.1f, 1f));
                    velPx = new Vector2(Random.Range(-6f, 12f), Random.Range(-5f, 5f));
                    m.Size = Random.Range(3f, 7f);
                    m.Color = new Color(1f, 0.95f, 0.8f, 0.6f);
                    m.MaxLife = Random.Range(4f, 7f);
                    break;
            }
            m.Vel = new Vector2(velPx.x / area.x, velPx.y / area.y);
            var rt = m.Image.rectTransform;
            rt.sizeDelta = new Vector2(m.Size, m.Spin != 0f ? m.Size * 0.5f : m.Size);
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
            m.Image.enabled = true;
            m.Image.color = new Color(m.Color.r, m.Color.g, m.Color.b, 0f);
            motes[slot] = m;
        }

        private void Finish()
        {
            routine = null;
            ClearMotes();
            ClearCutIns();
            HidePage();
            cutFlashAlpha = 0f;
            if (cutFlash != null) cutFlash.color = Color.clear;
            flashAlpha = 0f;
            if (flash != null) flash.color = Color.clear;
            SetBandVisible(true);
            SetTextAlpha(1f);
            SetHintAlpha(1f);
            // 음악 볼륨을 되돌린다(스토리 뒤 숲 곡은 GameBootstrap이 따로 서서히 올린다).
            musicLevel = 1f;
            Aethoria.Bootstrap.BgmPlayer.FadeTo(1f, 1.5f);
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
