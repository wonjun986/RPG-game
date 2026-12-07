using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Aethoria.UI
{
    // 도입 스토리를 오래된 책처럼 넘긴다(2026-12-06).
    //   시작 — 검은 화면에서 가죽 표지(초승달 문장, 금박 테두리)가 떠오르고, 잠깐 뒤 표지가 넘어가며 첫 그림이 드러난다.
    //   장면 전환 — 그림이 바뀔 때 앞 장이 오른쪽 아래 귀퉁이부터 말려 넘어가고(뒷면은 낡은 종이), 밑장에 그림자가 진다.
    //                각성 직전의 검은 화면 장도 같은 식으로 넘겨 드러낸다.
    // 넘기는 장은 떠나는 그림을 지금 모습(확대·위치) 그대로 본뜬 PageCurlGraphic 세 겹(그림자·앞면·뒷면)이다.
    public partial class StoryIntroUI
    {
        private const float PageTurnSeconds = 1.15f;
        private const float CoverTurnSeconds = 1.5f;
        private const float CoverFadeSeconds = 1.4f;
        private const float CoverHoldSeconds = 1.6f;

        private static readonly Color PagePaper = new Color(0.66f, 0.58f, 0.46f);
        private static readonly Color CoverLining = new Color(0.36f, 0.24f, 0.32f);

        private PageCurlGraphic pageShadow, pageFront, pageBack;
        private Texture2D coverTexture;
        private bool pageTurning;

        private void BuildPageLayers()
        {
            pageShadow = MakeCurl("PageShadow", PageCurlGraphic.Part.Shadow);
            pageFront = MakeCurl("PageFront", PageCurlGraphic.Part.Front);
            pageBack = MakeCurl("PageBack", PageCurlGraphic.Part.Back);
        }

        private PageCurlGraphic MakeCurl(string name, PageCurlGraphic.Part part)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(PageCurlGraphic));
            var r = (RectTransform)go.transform;
            r.SetParent(illustrationArea, false);
            Stretch(r);
            var g = go.GetComponent<PageCurlGraphic>();
            g.part = part;
            g.raycastTarget = false;
            g.enabled = false;
            return g;
        }

        // 넘김 장 세 겹을 지금 그림 자리에 그대로 겹친다.
        private void LayPage(Texture front, Color back)
        {
            foreach (var g in new[] { pageShadow, pageFront, pageBack })
            {
                var r = g.rectTransform;
                r.anchorMin = illustrationRect.anchorMin;
                r.anchorMax = illustrationRect.anchorMax;
                r.pivot = illustrationRect.pivot;
                r.sizeDelta = illustrationRect.sizeDelta;
                r.anchoredPosition = illustrationRect.anchoredPosition;
                r.localScale = illustrationRect.localScale;
                g.color = Color.white;
                g.enabled = true;
            }
            pageFront.texture = front;
            pageBack.paperColor = back;
            SetTurn(0f);
        }

        private void SetTurn(float k)
        {
            // 귀퉁이를 비스듬히 들어 올렸다가, 넘어갈수록 접힘선이 곧게 선다. 가운데쯤에서 종이가 가장 크게 휜다.
            float angle = Mathf.Lerp(-24f, -6f, k);
            float radius = Mathf.Lerp(0.07f, 0.15f, Mathf.Sin(k * Mathf.PI));
            pageShadow.SetTurn(k, angle, radius);
            pageFront.SetTurn(k, angle, radius);
            pageBack.SetTurn(k, angle, radius);
        }

        private void HidePage()
        {
            pageTurning = false;
            if (pageShadow == null) return;
            pageShadow.enabled = pageFront.enabled = pageBack.enabled = false;
            pageFront.texture = null;
        }

        // 넘김 장을 끝까지 넘긴다. 처음엔 천천히 들리고, 가운데서 휙, 끝에서 살며시 내려앉는다.
        private IEnumerator TurnPage(float seconds, System.Action onSkip)
        {
            pageTurning = true;
            ClearMotes();
            UiSfx.Play(UiSfx.Kind.PageTurn);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (SkipPressed()) { onSkip(); break; }
                float u = t / seconds;
                float k = u < 0.5f ? 2f * u * u : 1f - Mathf.Pow(-2f * u + 2f, 2.2f) / 2f;
                SetTurn(k);
                yield return null;
            }
            // 끝까지 다 넘긴 모습을 한 프레임 보여 준 뒤 치운다(덜 넘어간 조각이 툭 사라지지 않게).
            SetTurn(1f);
            yield return null;
            HidePage();
            // 새 장의 확대·이동은 밑에 깔린 순간부터 이미 흐르고 있다. 여기서 다시 세면 그림이 처음 크기로 툭 돌아가 끊겨 보인다.
        }

        // 떠나는 그림을 넘김 장으로 옮기고, 그 밑에 새 그림(없으면 검은 장)을 깐 뒤 넘긴다.
        private IEnumerator PageTurnTo(string path, System.Action onSkip)
        {
            var leaving = illustration.texture;
            LayPage(leaving, PagePaper);
            ShowIllustration(path);
            yield return TurnPage(PageTurnSeconds, onSkip);
        }

        // 그림이 있는 장 → 문장 있는 장(그림이 있거나 검은 장)이면 책장을 넘긴다. 각성 그림(문장 없음)은 예전처럼 어둡게 넘어간다.
        private bool CanTurnPage(int from, int to)
        {
            if (to >= Pages.Length) return false;
            if (string.IsNullOrEmpty(Pages[to].Text) || Pages[to].CutIn == CutIn.Eye) return false;
            return IsWide(Pages[from].Illustration) && (string.IsNullOrEmpty(Pages[to].Illustration) || IsWide(Pages[to].Illustration));
        }

        // 표지: 첫 그림을 밑에 깔아 두고 그 위에 표지를 덮는다 → 어둠에서 떠오름 → 잠깐 머묾(Z로 넘김) → 표지가 넘어간다.
        // 표지를 넘겼으면 true(Esc로 건너뛰었으면 false).
        private IEnumerator OpenBook(System.Action onSkip)
        {
            ShowIllustration(Pages[0].Illustration);
            if (!illustration.enabled) yield break;
            if (coverTexture == null) coverTexture = BuildCoverTexture(640, 360);
            LayPage(coverTexture, CoverLining);
            pageTurning = true; // 표지 위에 분위기 입자가 뜨지 않게

            yield return Fade(1f, 0f, CoverFadeSeconds);
            for (float t = 0f; t < CoverHoldSeconds; t += Time.unscaledDeltaTime)
            {
                yield return null;
                if (SkipPressed()) { onSkip(); yield break; }
                if (AdvancePressed()) break;
            }
            bool skipped = false;
            yield return TurnPage(CoverTurnSeconds, () => skipped = true);
            if (skipped) onSkip();
        }

        // 낡은 가죽 표지: 검붉은 가죽 결, 가장자리로 갈수록 어둡고 닳은 빛, 금박 이중 테두리와 귀퉁이 장식, 가운데 초승달 문장.
        private static Texture2D BuildCoverTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "StoryBookCover" };
            var px = new Color32[w * h];
            var leather = new Color(0.16f, 0.07f, 0.1f);
            var gold = new Color(0.78f, 0.62f, 0.34f);
            var moon = new Color(0.86f, 0.78f, 0.95f);
            Vector2 center = new Vector2(w * 0.5f, h * 0.53f);
            float moonR = h * 0.17f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // 가죽 결(굵은 얼룩 + 잔 주름).
                    float grain = Mathf.PerlinNoise(x * 0.018f, y * 0.018f) * 0.6f + Mathf.PerlinNoise(x * 0.11f + 30f, y * 0.11f) * 0.4f;
                    Color c = leather * (0.72f + 0.5f * grain);
                    // 가장자리 닳음·어두움, 왼쪽(책등 쪽)은 접히는 자리라 더 어둡다.
                    float ex = Mathf.Min(x, w - 1 - x) / (float)w, ey = Mathf.Min(y, h - 1 - y) / (float)h;
                    float vignette = Mathf.Clamp01(Mathf.Min(ex, ey) * 7f);
                    c *= 0.55f + 0.45f * vignette;
                    if (x < w * 0.05f) c *= Mathf.Lerp(0.45f, 1f, x / (w * 0.05f));

                    // 금박 이중 테두리.
                    float inset = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    float wear = 0.7f + 0.3f * Mathf.PerlinNoise(x * 0.06f, y * 0.06f + 70f);
                    if (Band(inset, 18f, 3f) || Band(inset, 27f, 1.2f)) c = Color.Lerp(c, gold * wear, 0.9f);

                    // 귀퉁이 마름모 장식.
                    float cx = x < w / 2 ? x - 27f : (w - 1 - x) - 27f;
                    float cy = y < h / 2 ? y - 27f : (h - 1 - y) - 27f;
                    float diamond = Mathf.Abs(cx) + Mathf.Abs(cy);
                    if (diamond < 9f) c = Color.Lerp(c, gold * wear, diamond < 6f ? 0.95f : 0.5f);

                    // 가운데 문장: 가는 둥근 고리 안에 초승달.
                    Vector2 p = new Vector2(x, y) - center;
                    float dist = p.magnitude;
                    if (Mathf.Abs(dist - moonR * 1.45f) < 1.3f) c = Color.Lerp(c, gold * wear, 0.85f);
                    if (Mathf.Abs(dist - moonR * 1.62f) < 0.7f) c = Color.Lerp(c, gold * wear, 0.6f);
                    float inner = (p - new Vector2(moonR * 0.42f, moonR * 0.18f)).magnitude;
                    if (dist < moonR && inner > moonR * 0.86f)
                    {
                        float soft = Mathf.Clamp01((moonR - dist) / 2f) * Mathf.Clamp01((inner - moonR * 0.86f) / 2f);
                        c = Color.Lerp(c, moon * (0.85f + 0.15f * grain), soft);
                    }
                    else if (dist < moonR * 1.35f)
                    {
                        // 초승달 둘레의 은은한 보랏빛.
                        float glow = Mathf.Clamp01(1f - dist / (moonR * 1.35f));
                        c += new Color(0.25f, 0.12f, 0.35f) * glow * glow * 0.5f;
                    }
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // 문장 띠가 툭 나타나지 않고 서서히 떠오른다(표지를 넘긴 직후 첫 장).
        private IEnumerator FadeBandIn(float seconds = 0.45f)
        {
            Color target = bandImage.color;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                bandImage.color = new Color(target.r, target.g, target.b, target.a * k);
                SetHintAlpha(0.3f * k);
                yield return null;
            }
            bandImage.color = target;
        }

        private static bool Band(float inset, float at, float half) => Mathf.Abs(inset - at) <= half;
    }
}
