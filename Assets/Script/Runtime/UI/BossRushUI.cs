using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Aethoria.UI
{
    // 보스 러시 화면 표시.
    //  - 가운데 배너: "보스 러시 2 / 5" + 보스 이름을 잠깐 띄웠다가 지운다. 완주·실패 결과도 여기에 띄운다.
    //  - 오른쪽 위 시계: 도전하는 동안 흐른 시간(그 아래 최고 기록).
    // 맵을 새로 지어도 남도록 따로 캔버스를 만든다(DontDestroyOnLoad).
    public class BossRushUI : MonoBehaviour
    {
        private static BossRushUI instance;

        private CanvasGroup bannerGroup;
        private Text bannerTitle, bannerSub;
        private GameObject timerRoot;
        private Text timerText, bestText;
        private Coroutine bannerRoutine;
        private float timerStart;
        private bool timerRunning;

        private static readonly Color Gold = new Color(1f, 0.83f, 0.42f);
        private static readonly Color Crimson = new Color(1f, 0.42f, 0.5f);

        private static BossRushUI Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("BossRushUI", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 850; // HUD 위, 화면 전환 암막(900) 아래
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            instance = go.AddComponent<BossRushUI>();
            instance.Build();
            return instance;
        }

        private void Build()
        {
            // 가운데 배너
            var banner = new GameObject("Banner", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            var rect = (RectTransform)banner.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.68f);
            rect.sizeDelta = new Vector2(560f, 110f);
            var plate = banner.GetComponent<Image>();
            plate.color = new Color(0.05f, 0.01f, 0.03f, 0.72f);
            plate.raycastTarget = false;
            bannerGroup = banner.GetComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
            bannerTitle = NewText(rect, "Title", 40, Gold, new Vector2(0f, 0.45f), new Vector2(1f, 1f));
            bannerSub = NewText(rect, "Sub", 24, Color.white, new Vector2(0f, 0f), new Vector2(1f, 0.5f));

            // 오른쪽 위 시계
            timerRoot = new GameObject("Timer", typeof(RectTransform));
            var t = (RectTransform)timerRoot.transform;
            t.SetParent(transform, false);
            t.anchorMin = t.anchorMax = new Vector2(1f, 1f);
            t.pivot = new Vector2(1f, 1f);
            t.anchoredPosition = new Vector2(-20f, -70f);
            t.sizeDelta = new Vector2(240f, 60f);
            timerText = NewText(t, "Time", 28, Gold, new Vector2(0f, 0.45f), new Vector2(1f, 1f), TextAnchor.MiddleRight);
            bestText = NewText(t, "Best", 16, new Color(1f, 1f, 1f, 0.75f), new Vector2(0f, 0f), new Vector2(1f, 0.45f), TextAnchor.MiddleRight);
            timerRoot.SetActive(false);
        }

        private static Text NewText(RectTransform parent, string name, int size, Color color, Vector2 min, Vector2 max,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = min;
            r.anchorMax = max;
            r.offsetMin = r.offsetMax = Vector2.zero;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            go.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return text;
        }

        // ---------------- 밖에서 부르는 것 ----------------

        public static void ShowBanner(string title, string sub, float hold = 2.2f, bool crimson = false)
        {
            var ui = Get();
            ui.bannerTitle.text = title;
            ui.bannerTitle.color = crimson ? Crimson : Gold;
            ui.bannerSub.text = sub;
            if (ui.bannerRoutine != null) ui.StopCoroutine(ui.bannerRoutine);
            ui.bannerRoutine = ui.StartCoroutine(ui.BannerRoutine(hold));
        }

        public static void StartTimer(float bestSeconds)
        {
            var ui = Get();
            ui.timerStart = Time.time;
            ui.timerRunning = true;
            ui.bestText.text = bestSeconds > 0f ? "최고 " + Format(bestSeconds) : "최고 기록 없음";
            ui.timerRoot.SetActive(true);
        }

        // 시계를 멈추고 흐른 시간을 돌려준다.
        public static float StopTimer()
        {
            if (instance == null) return 0f;
            instance.timerRunning = false;
            instance.timerRoot.SetActive(false);
            return Time.time - instance.timerStart;
        }

        public static float Elapsed => instance != null && instance.timerRunning ? Time.time - instance.timerStart : 0f;

        public static string Format(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int centi = Mathf.Clamp(Mathf.FloorToInt((seconds - total) * 100f), 0, 99);
            return $"{total / 60}:{total % 60:00}.{centi:00}";
        }

        private void Update()
        {
            if (timerRunning) timerText.text = Format(Time.time - timerStart);
        }

        private IEnumerator BannerRoutine(float hold)
        {
            for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime) { bannerGroup.alpha = t / 0.25f; yield return null; }
            bannerGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(hold);
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime) { bannerGroup.alpha = 1f - t / 0.5f; yield return null; }
            bannerGroup.alpha = 0f;
            bannerRoutine = null;
        }
    }
}
