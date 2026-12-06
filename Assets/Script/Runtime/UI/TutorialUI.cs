using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Aethoria.Characters;

namespace Aethoria.UI
{
    // 새 게임 튜토리얼(ForestTutorial)에서 쓰는 화면 요소들을 모아 둔다.
    // 1) 안내창: 여러 장으로 나눠 보여주고, Z/Enter로 다음 장, X/Esc로 전부 건너뛴다(열려 있는 동안 시간 정지).
    // 2) 단계 안내: 할 일이 있는 곳 공중에 키캡 + 짧은 글을 띄우고, 해내면 초록으로 반짝이며 떠오르듯 사라진다.
    // 3) 눈꺼풀: 위/아래 검은 막이 화면을 덮었다가 두어 번 깜빡이며 열린다(숲에서 눈을 뜨는 연출).
    // 4) 머리 위 혼잣말: 조작을 멈추지 않고 네크로시아 머리 위에 잠깐 떴다 사라지는 말풍선.
    // 5) 화면 물들이기: 화면 전체에 옅은 색(붉은 달빛 등)을 덮었다 걷는다.
    public class TutorialUI : MonoBehaviour
    {
        public readonly struct Page
        {
            public readonly string Title;
            public readonly string Body;
            public Page(string title, string body) { Title = title; Body = body; }
        }

        // 숲 튜토리얼의 조작 안내는 장애물 위 공중에 띄우는 키캡 안내(ShowGuide)로만 보여 준다. 마을에 처음 들어왔을 때 띄우던 여러 장짜리
        // 안내창은 2026-12-05에 없앴다 — 그 내용은 상황 안내(FieldTips)가 필요해지는 순간마다 하나씩 알려 준다.

        private static readonly Color GuideColor = new Color(0.95f, 0.85f, 0.2f);
        private static readonly Color GuideDoneColor = new Color(0.45f, 0.95f, 0.5f);
        private const float GuideDoneHold = 0.7f;

        private GameObject panel;
        private Text titleText;
        private Text bodyText;
        private Text pageText;
        private Text hintText;
        private CharacterMovement2D playerMovement;
        private Page[] pages = System.Array.Empty<Page>();
        private int pageIndex;
        private System.Action onClosed;

        private GameObject guideBox;
        private RectTransform guideRect;
        private CanvasGroup guideGroup;
        private readonly System.Collections.Generic.List<Text> guideTexts = new();
        private readonly System.Collections.Generic.List<Outline> guideKeyOutlines = new();
        private System.Func<Vector3> guideAnchor;   // 안내를 띄울 월드 위치(없으면 화면 위쪽 가운데)
        private float guideShownAt;
        private int guideSerial;   // 완료 표시가 끝나기 전에 다음 안내가 떴으면 그 안내는 내리지 않는다
        private bool guideCompleting;
        private bool guideHidden;
        private bool guideActive;

        private RectTransform topLid;
        private RectTransform bottomLid;

        public bool IsOpen => panel != null && panel.activeSelf;
        public bool GuideActive => guideActive;

        public void Initialize(CharacterMovement2D movement)
        {
            playerMovement = movement;
            BuildTint();
            BuildBark();
            BuildEyelids();
            BuildGuide();
            BuildPanel();
        }

        // ---- 화면 물들이기 ----
        // 튜토리얼 끝에 붉은 달빛이 짙어지는 연출처럼, 화면 전체에 옅은 색을 덮는다(다른 창들보다 뒤).

        private Image tint;

        private void BuildTint()
        {
            var go = new GameObject("TutorialTint", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            tint = go.GetComponent<Image>();
            tint.raycastTarget = false;
            tint.color = Color.clear;
            go.SetActive(false);
        }

        public IEnumerator FadeTint(Color target, float duration)
        {
            if (tint == null) yield break;
            tint.gameObject.SetActive(true);
            Color from = tint.color;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (tint == null) yield break;
                tint.color = Color.Lerp(from, target, t / duration);
                yield return null;
            }
            SetTint(target);
        }

        public void SetTint(Color color)
        {
            if (tint == null) return;
            tint.color = color;
            tint.gameObject.SetActive(color.a > 0.001f);
        }

        // ---- 머리 위 혼잣말 ----
        // 조작을 멈추지 않는 짧은 혼잣말. 따라갈 대상(네크로시아) 머리 위에 작은 말풍선으로 떴다가 몇 초 뒤 저절로 사라진다.

        private const float BarkHeight = 2.5f;
        private const float BarkFade = 0.2f;

        private RectTransform barkRect;
        private CanvasGroup barkGroup;
        private Text barkText;
        private Transform barkTarget;
        private float barkShownAt;
        private float barkHideAt;

        private void BuildBark()
        {
            var go = new GameObject("TutorialBark", typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            barkRect = (RectTransform)go.transform;
            barkRect.SetParent(transform, false);
            barkRect.anchorMin = Vector2.zero;
            barkRect.anchorMax = Vector2.zero;
            barkRect.pivot = new Vector2(0.5f, 0f);
            var image = go.GetComponent<Image>();
            image.color = new Color(0.05f, 0.03f, 0.08f, 0.85f);
            image.raycastTarget = false;
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 7, 7);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = go.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            barkGroup = go.GetComponent<CanvasGroup>();
            barkGroup.blocksRaycasts = false;

            var textGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGO.transform.SetParent(barkRect, false);
            barkText = textGO.GetComponent<Text>();
            barkText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            barkText.fontSize = 18;
            barkText.color = new Color(0.93f, 0.88f, 1f);
            barkText.alignment = TextAnchor.MiddleCenter;
            barkText.horizontalOverflow = HorizontalWrapMode.Overflow;
            barkText.raycastTarget = false;
            go.SetActive(false);
        }

        public void ShowBark(Transform target, string line, float duration = 2.8f)
        {
            if (barkRect == null) return;
            barkTarget = target;
            barkText.text = line;
            barkShownAt = Time.unscaledTime;
            barkHideAt = barkShownAt + duration;
            barkGroup.alpha = 0f;
            barkRect.gameObject.SetActive(true);
            PlaceBark();
        }

        public void HideBark()
        {
            if (barkRect != null) barkRect.gameObject.SetActive(false);
            barkTarget = null;
        }

        private void PlaceBark()
        {
            var cam = Camera.main;
            if (cam == null || barkTarget == null) return;
            // 화면 오버레이 캔버스라 화면 픽셀 좌표를 그대로 넣으면 된다.
            barkRect.position = cam.WorldToScreenPoint(barkTarget.position + Vector3.up * BarkHeight);
        }

        private void LateUpdate()
        {
            PlaceGuide();
            if (barkRect == null || !barkRect.gameObject.activeSelf) return;
            float now = Time.unscaledTime;
            if (barkTarget == null || now >= barkHideAt)
            {
                HideBark();
                return;
            }
            PlaceBark();
            barkGroup.alpha = Mathf.Min(Mathf.Clamp01((now - barkShownAt) / BarkFade), Mathf.Clamp01((barkHideAt - now) / BarkFade));
        }

        private void BuildPanel()
        {
            panel = new GameObject("TutorialPanel", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)panel.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);

            // 안내창 틀(UI/TutorialPanel, Sprite/UI/Tutorial_UI 1983x793): 왼쪽에 네크로시아 초상화, 위쪽 작은 칸에 제목,
            // 오른쪽 큰 어두운 칸에 본문을 쓴다. 틀 그림이 없으면 예전처럼 어두운 판에 글자만 쓴다.
            var frameTexture = Resources.Load<Texture2D>(PanelFramePath);
            var boxGO = new GameObject("Box", typeof(RectTransform), typeof(RawImage));
            var boxRect = (RectTransform)boxGO.transform;
            boxRect.SetParent(rect, false);
            boxRect.anchorMin = new Vector2(0.5f, 0.5f);
            boxRect.anchorMax = new Vector2(0.5f, 0.5f);
            boxRect.pivot = new Vector2(0.5f, 0.5f);
            var box = boxGO.GetComponent<RawImage>();
            box.raycastTarget = false;

            if (frameTexture != null)
            {
                boxRect.sizeDelta = new Vector2(PanelWidth, PanelWidth * PanelImageHeight / PanelImageWidth);
                box.texture = frameTexture;
                titleText = BuildText(boxRect, "Title", PanelAnchor(655f, 222f), PanelAnchor(900f, 152f), 26, GuideColor, FontStyle.Bold, TextAnchor.MiddleCenter, 8f);
                titleText.resizeTextForBestFit = true;
                titleText.resizeTextMinSize = 12;
                titleText.resizeTextMaxSize = 26;
                bodyText = BuildText(boxRect, "Body", PanelAnchor(650f, 520f), PanelAnchor(1800f, 240f), 22, Color.white, FontStyle.Normal, TextAnchor.MiddleLeft, 0f);
                bodyText.resizeTextForBestFit = true;
                bodyText.resizeTextMinSize = 12;
                bodyText.resizeTextMaxSize = 22;
                pageText = BuildText(boxRect, "PageIndex", PanelAnchor(650f, 585f), PanelAnchor(1000f, 530f), 16, new Color(0.7f, 0.65f, 0.8f), FontStyle.Normal, TextAnchor.MiddleLeft, 0f);
                hintText = BuildText(boxRect, "Hint", PanelAnchor(1100f, 585f), PanelAnchor(1800f, 530f), 18, new Color(0.85f, 0.8f, 0.9f), FontStyle.Bold, TextAnchor.MiddleRight, 0f);
            }
            else
            {
                boxRect.sizeDelta = new Vector2(760f, 420f);
                box.color = new Color(0.06f, 0.04f, 0.09f, 0.97f);
                titleText = BuildText(boxRect, "Title", new Vector2(0f, 0.82f), new Vector2(1f, 1f), 30, GuideColor, FontStyle.Bold, TextAnchor.MiddleCenter);
                bodyText = BuildText(boxRect, "Body", new Vector2(0f, 0.22f), new Vector2(1f, 0.8f), 24, Color.white, FontStyle.Normal, TextAnchor.MiddleLeft);
                pageText = BuildText(boxRect, "PageIndex", new Vector2(0f, 0.1f), new Vector2(1f, 0.2f), 18, new Color(0.7f, 0.65f, 0.8f), FontStyle.Normal, TextAnchor.MiddleCenter);
                hintText = BuildText(boxRect, "Hint", new Vector2(0f, 0f), new Vector2(1f, 0.12f), 20, new Color(0.8f, 0.8f, 0.8f), FontStyle.Bold, TextAnchor.MiddleCenter);
            }

            panel.SetActive(false);
        }

        // 단계 안내(2026-12-06): 화면 위쪽의 커다란 TUTORIAL 장식판 대신, 할 일이 있는 곳(통나무·가시덤불·정령 위) 공중에
        // 키캡 + 짧은 글을 띄운다. 글 속 "[키]"는 키캡 모양으로 그린다. 살짝 위아래로 떠 있고, 해내면 초록으로 반짝이며 떠오르듯 사라진다.
        private void BuildGuide()
        {
            guideBox = new GameObject("TutorialGuide", typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            guideRect = (RectTransform)guideBox.transform;
            guideRect.SetParent(transform, false);
            guideRect.anchorMin = Vector2.zero;
            guideRect.anchorMax = Vector2.zero;
            guideRect.pivot = new Vector2(0.5f, 0f);
            var image = guideBox.GetComponent<Image>();
            image.color = new Color(0.05f, 0.03f, 0.08f, 0.72f);
            image.raycastTarget = false;
            var layout = guideBox.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 14, 6, 6);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = guideBox.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            guideGroup = guideBox.GetComponent<CanvasGroup>();
            guideGroup.blocksRaycasts = false;
            guideBox.SetActive(false);
        }

        // "[←] [→] 걷기" → 키캡 두 개 + 글. 대괄호 밖은 글, 안은 키캡.
        private void FillGuide(string text)
        {
            for (int i = guideRect.childCount - 1; i >= 0; i--) Destroy(guideRect.GetChild(i).gameObject);
            guideTexts.Clear();
            guideKeyOutlines.Clear();
            int pos = 0;
            while (pos < text.Length)
            {
                int open = text.IndexOf('[', pos);
                int close = open >= 0 ? text.IndexOf(']', open + 1) : -1;
                if (open < 0 || close < 0) { AddGuideText(text.Substring(pos)); break; }
                if (open > pos) AddGuideText(text.Substring(pos, open - pos));
                AddGuideKey(text.Substring(open + 1, close - open - 1));
                pos = close + 1;
            }
        }

        private void AddGuideText(string part)
        {
            part = part.Trim();
            if (part.Length == 0) return;
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(guideRect, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 23;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color(0.95f, 0.92f, 1f);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = part;
            go.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);
            guideTexts.Add(text);
        }

        private void AddGuideKey(string label)
        {
            var go = new GameObject("Key", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(guideRect, false);
            var image = go.GetComponent<Image>();
            image.color = new Color(0.16f, 0.1f, 0.22f, 1f);
            image.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = GuideColor;
            outline.effectDistance = new Vector2(2f, -2f);
            guideKeyOutlines.Add(outline);
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 3, 3);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            var element = go.GetComponent<LayoutElement>();
            element.minWidth = 38f;
            element.minHeight = 38f;

            var textGO = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textGO.transform.SetParent(go.transform, false);
            var text = textGO.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 23;
            text.fontStyle = FontStyle.Bold;
            text.color = GuideColor;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = label;
            guideTexts.Add(text);
        }

        private void PlaceGuide()
        {
            if (guideRect == null || !guideBox.activeSelf) return;
            float now = Time.unscaledTime;
            var cam = Camera.main;
            Vector2 screen;
            if (guideAnchor != null && cam != null)
            {
                screen = cam.WorldToScreenPoint(guideAnchor());
                // 화면 밖이면 가장자리에 붙여 둔다(어디로 가야 하는지는 보이게).
                Vector2 half = guideRect.rect.size * 0.5f * guideRect.lossyScale.x;
                screen.x = Mathf.Clamp(screen.x, half.x + 12f, Screen.width - half.x - 12f);
                screen.y = Mathf.Clamp(screen.y, 12f, Screen.height - half.y * 2f - 12f);
            }
            else screen = new Vector2(Screen.width * 0.5f, Screen.height * 0.84f);

            float age = now - guideShownAt;
            if (!guideCompleting)
            {
                // 나타날 때 톡 커지고, 그 뒤로는 살짝 위아래로 떠 있다.
                float pop = Mathf.Clamp01(age / 0.18f);
                float scale = Mathf.Lerp(0.6f, 1f, 1f - (1f - pop) * (1f - pop)) + (pop >= 1f ? 0f : 0.06f * Mathf.Sin(pop * Mathf.PI));
                guideBox.transform.localScale = Vector3.one * scale;
                guideGroup.alpha = pop;
                screen.y += Mathf.Sin(age * 3.2f) * 4f * guideRect.lossyScale.y;
            }
            guideRect.position = screen + guideCompleteOffset * guideRect.lossyScale.y;
        }

        private Vector2 guideCompleteOffset;

        private void BuildEyelids()
        {
            topLid = BuildLid("EyelidTop", new Vector2(0.5f, 1f));
            bottomLid = BuildLid("EyelidBottom", new Vector2(0.5f, 0f));
            SetEyesClosed(false);
        }

        private RectTransform BuildLid(string name, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = new Vector2(0f, pivot.y);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = pivot;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            return rect;
        }

        private const string PanelFramePath = "UI/Screens/TutorialPanel";
        private const float PanelImageWidth = 1983f, PanelImageHeight = 793f;
        private const float PanelWidth = 1120f; // 캔버스(1280x720) 기준 안내창 폭

        // 안내창 틀 그림 픽셀 좌표(왼쪽 위 원점) → 앵커.
        private static Vector2 PanelAnchor(float x, float y) => new Vector2(x / PanelImageWidth, 1f - y / PanelImageHeight);

        private static Text BuildText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, int fontSize, Color color, FontStyle style, TextAnchor anchor, float sidePadding = 32f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = new Vector2(sidePadding, 0f);
            rect.offsetMax = new Vector2(-sidePadding, 0f);

            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        // ---- 안내창 ----

        public void Show(Page[] pagesToShow, System.Action closed = null)
        {
            if (pagesToShow == null || pagesToShow.Length == 0)
            {
                closed?.Invoke();
                return;
            }
            pages = pagesToShow;
            onClosed = closed;
            pageIndex = 0;
            panel.SetActive(true);
            RefreshPage();
            if (playerMovement != null) playerMovement.SetInputLocked(true);
            Time.timeScale = 0f;
        }

        private void Hide()
        {
            panel.SetActive(false);
            Time.timeScale = 1f;
            if (playerMovement != null) playerMovement.SetInputLocked(false);
            var closed = onClosed;
            onClosed = null;
            closed?.Invoke();
        }

        private void RefreshPage()
        {
            var page = pages[pageIndex];
            titleText.text = page.Title;
            bodyText.text = page.Body;
            pageText.text = $"{pageIndex + 1} / {pages.Length}";
            hintText.text = pageIndex < pages.Length - 1 ? "[Z] 다음   [X] 건너뛰기" : "[Z] 확인";
        }

        private void Update()
        {
            if (panel == null || !panel.activeSelf) return;

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.xKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)
            {
                Hide();
                return;
            }

            if (keyboard.zKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)
            {
                if (pageIndex < pages.Length - 1)
                {
                    pageIndex++;
                    RefreshPage();
                }
                else
                {
                    Hide();
                }
            }
        }

        // ---- 단계 안내 ----

        // anchor: 안내를 띄울 월드 위치(매 프레임 다시 읽어서 움직이는 정령도 따라간다). 없으면 화면 위쪽 가운데.
        public void ShowGuide(string text, System.Func<Vector3> anchor = null)
        {
            FillGuide(text);
            guideAnchor = anchor;
            guideSerial++;
            guideShownAt = Time.unscaledTime;
            guideCompleting = false;
            guideCompleteOffset = Vector2.zero;
            guideBox.SetActive(!guideHidden);
            guideActive = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate(guideRect);
            PlaceGuide();
        }

        // 해낸 단계: 키캡과 글이 초록으로 바뀌며 톡 튀었다가, 위로 떠오르며 사라진다.
        public IEnumerator CompleteGuide()
        {
            if (!guideActive) yield break;
            int serial = guideSerial;
            guideCompleting = true;
            foreach (var text in guideTexts) if (text != null) text.color = GuideDoneColor;
            foreach (var outline in guideKeyOutlines) if (outline != null) outline.effectColor = GuideDoneColor;
            float popTime = 0.16f;
            for (float t = 0f; t < popTime; t += Time.unscaledDeltaTime)
            {
                if (serial != guideSerial) yield break;
                guideBox.transform.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(t / popTime * Mathf.PI));
                yield return null;
            }
            guideBox.transform.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(GuideDoneHold * 0.6f);
            float fadeTime = 0.3f;
            for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                if (serial != guideSerial) yield break;
                guideGroup.alpha = 1f - t / fadeTime;
                guideCompleteOffset = new Vector2(0f, 26f * t / fadeTime);
                yield return null;
            }
            if (serial == guideSerial) HideGuide();
        }

        public void HideGuide()
        {
            guideActive = false;
            guideCompleting = false;
            if (guideBox != null) guideBox.SetActive(false);
        }

        // 리듬 전투처럼 화면을 덮는 창이 떠 있는 동안 안내를 잠깐 숨긴다(내용은 그대로 남는다).
        public void SetGuideHidden(bool hidden)
        {
            guideHidden = hidden;
            if (guideBox != null) guideBox.SetActive(guideActive && !hidden);
        }

        // ---- 눈꺼풀 ----

        public void SetEyesClosed(bool closed) => SetLidCover(closed ? 1f : 0f);

        // cover 1 = 완전히 감음, 0 = 완전히 뜸. 위/아래 막이 각각 화면 높이의 절반까지 덮는다.
        private void SetLidCover(float cover)
        {
            if (topLid == null) return;
            // 가운데에서 두 막이 살짝 겹치게 해서 완전히 감았을 때 틈이 보이지 않게 한다.
            float reach = Mathf.Min(0.51f, cover * 0.51f);
            topLid.anchorMin = new Vector2(0f, 1f - reach);
            bottomLid.anchorMax = new Vector2(1f, reach);
            bool visible = cover > 0.001f;
            topLid.gameObject.SetActive(visible);
            bottomLid.gameObject.SetActive(visible);
        }

        // 감긴 눈이 반쯤 떴다가 다시 감기고, 두 번째에 완전히 열린다.
        public IEnumerator OpenEyes()
        {
            SetLidCover(1f);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return AnimateLids(1f, 0.6f, 0.9f);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return AnimateLids(0.6f, 1f, 0.25f);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return AnimateLids(1f, 0.3f, 0.6f);
            yield return AnimateLids(0.3f, 0.45f, 0.15f);
            yield return AnimateLids(0.45f, 0f, 0.7f);
            SetLidCover(0f);
        }

        private IEnumerator AnimateLids(float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                SetLidCover(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration)));
                yield return null;
            }
            SetLidCover(to);
        }
    }
}
