using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Aethoria.Bootstrap;

namespace Aethoria.UI
{
    // 도입 스토리의 장면 전환(그림 겹쳐 넘기기)과 핵심 장면 컷인(2026-12-04).
    // 컷인은 엔딩 결착 연출의 그림을 다시 쓴다(새 그림 없음):
    //   결투  — 진홍 잔상을 끌며 돌진하는 루나벨(LunabelDashTrail)과 보랏빛 일섬(RedFlashSlash를 보라로 물들임)이 두 번 엇갈린다.
    //   꺾임  — 화면이 숨을 죽였다가, 붉은 사선이 그어지며 번쩍·흔들림·확 다가감. 핏방울이 흩어진다.
    //   각성  — 검은 화면 가운데에 사신의 눈(EyeCutIn)이 천천히 뜨이고, 보랏빛 번쩍임과 함께 각성 그림이 드러난다.
    // 모든 컷인은 Esc로 끊을 수 있다(남은 스토리 전체를 건너뜀). Z는 컷인을 끊지 않는다(문장 넘기기 입력과 겹치지 않게).
    public partial class StoryIntroUI
    {
        private enum CutIn { None, Duel, Break, Eye }

        private const float CrossfadeSeconds = 1.1f;
        private const float PunchSeconds = 0.5f;
        private const float PunchAmount = 0.07f;

        private static readonly Color NecrosiaSlashTint = new Color(0.78f, 0.55f, 1f);
        private static readonly Color BreakSlashTint = new Color(1f, 0.18f, 0.16f);

        private RawImage previousIllustration;
        private AspectRatioFitter previousFitter;
        private RectTransform cutLayer;
        private Image cutFlash;
        private float cutFlashAlpha;
        private Color cutFlashColor = Color.white;
        private float punchUntil;
        private readonly List<GameObject> cutObjects = new();

        private Sprite[] dashTrailFrames, slashFrames, eyeFrames, lunaEyeFrames, reaperSlashFrames, scytheBreakFrames;

        // ---------------- 짓기 ----------------

        private void BuildPreviousIllustration()
        {
            var go = new GameObject("PreviousIllustration", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            var r = (RectTransform)go.transform;
            r.SetParent(illustrationArea, false);
            Stretch(r);
            previousIllustration = go.GetComponent<RawImage>();
            previousIllustration.raycastTarget = false;
            previousIllustration.enabled = false;
            previousFitter = go.GetComponent<AspectRatioFitter>();
            previousFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        private void BuildCutLayer(RectTransform root)
        {
            var go = new GameObject("CutIns", typeof(RectTransform));
            cutLayer = (RectTransform)go.transform;
            cutLayer.SetParent(root, false);
            Stretch(cutLayer);
            cutLayer.SetAsLastSibling();

            var flashGO = new GameObject("CutFlash", typeof(RectTransform), typeof(Image));
            var flashRect = (RectTransform)flashGO.transform;
            flashRect.SetParent(root, false);
            Stretch(flashRect);
            flashRect.SetAsLastSibling();
            cutFlash = flashGO.GetComponent<Image>();
            cutFlash.color = Color.clear;
            cutFlash.raycastTarget = false;
        }

        private void LoadCutFrames()
        {
            if (dashTrailFrames != null) return;
            dashTrailFrames = LoadSorted("Art/Effects/LunabelDashTrail");
            slashFrames = LoadSorted("Art/Effects/RedFlashSlash");
            eyeFrames = LoadSorted("Art/Necrosia/EyeCutIn");
            lunaEyeFrames = LoadSorted("Art/Effects/LunabelEyeCutIn");
            reaperSlashFrames = LoadSorted("Art/Effects/ReaperSlash");
            scytheBreakFrames = LoadSorted("Art/Effects/ScytheBreak");
        }

        private static Sprite[] LoadSorted(string path)
        {
            var frames = Resources.LoadAll<Sprite>(path) ?? new Sprite[0];
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        // ---------------- 그림 겹쳐 넘기기 ----------------

        // 두 장 모두 가로 그림이 있고 다음 장이 문장 있는 장이면 검게 끊지 않고 겹쳐 넘긴다.
        private bool CanCrossfade(int from, int to)
        {
            if (to >= Pages.Length) return false;
            if (string.IsNullOrEmpty(Pages[to].Text) || Pages[to].CutIn == CutIn.Eye) return false;
            return IsWide(Pages[from].Illustration) && IsWide(Pages[to].Illustration);
        }

        private static bool IsWide(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            var tex = Resources.Load<Texture2D>(path);
            return tex != null && (float)tex.width / tex.height >= PortraitAspectLimit;
        }

        private IEnumerator CrossfadeTo(string path, System.Action onSkip)
        {
            // 떠나는 그림을 지금 모습(확대·위치) 그대로 뒤에 깔아 두고, 새 그림을 그 위로 서서히 띄운다.
            previousIllustration.texture = illustration.texture;
            previousFitter.aspectRatio = illustrationFitter.aspectRatio;
            var prevRect = previousIllustration.rectTransform;
            prevRect.localScale = illustrationRect.localScale;
            prevRect.anchoredPosition = illustrationRect.anchoredPosition;
            previousIllustration.color = Color.white;
            previousIllustration.enabled = previousIllustration.texture != null;

            ShowIllustration(path);
            illustration.color = new Color(1f, 1f, 1f, 0f);
            for (float t = 0f; t < CrossfadeSeconds; t += Time.unscaledDeltaTime)
            {
                if (SkipPressed()) { onSkip(); break; }
                float k = Mathf.SmoothStep(0f, 1f, t / CrossfadeSeconds);
                illustration.color = new Color(1f, 1f, 1f, k);
                previousIllustration.color = new Color(1f, 1f, 1f, 1f - k * k);
                prevRect.localScale *= 1f + 0.035f * Time.unscaledDeltaTime; // 떠나는 그림은 조금 더 다가가며 사라진다
                yield return null;
            }
            illustration.color = Color.white;
            previousIllustration.enabled = false;
            previousIllustration.texture = null;
        }

        // ---------------- 컷인: 결투 ----------------

        private IEnumerator DuelCutIn(System.Action onSkip)
        {
            LoadCutFrames();
            var dim = MakeFull("DuelDim", new Color(0f, 0f, 0f, 0f));
            var size = cutLayer.rect.size;
            bool skipped = false;
            BgmPlayer.FadeTo(musicLevel * 0.25f, 0.3f); // 시선이 마주치는 동안 음악이 숨을 죽인다

            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
            {
                dim.color = new Color(0f, 0f, 0f, 0.5f * t / 0.2f);
                yield return null;
            }

            // 시선이 마주친다: 위 띠에 사신의 눈, 아래 띠에 루나벨의 눈이 동시에 뜨인다.
            yield return EyesMeet(() => skipped = true);

            // 두 합: 첫 합은 위쪽에서 가볍게, 두 번째는 아래쪽에서 더 크게.
            for (int pass = 0; pass < 2 && !skipped; pass++)
            {
                float y = pass == 0 ? size.y * 0.1f : -size.y * 0.06f;
                float tilt = pass == 0 ? -7f : 9f;

                // 루나벨: 오른쪽에서 왼쪽으로 진홍 잔상을 끌며 돌진(그림은 오른쪽으로 달리는 모양이라 좌우를 뒤집는다).
                Image trail = null;
                if (dashTrailFrames.Length > 0)
                {
                    trail = MakeCutImage("LunaTrail", dashTrailFrames[0], size.x * 1.05f, Color.white);
                    trail.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                    trail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
                }
                const float dash = 0.2f;
                for (float t = 0f; t < dash; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { skipped = true; break; }
                    float k = t / dash;
                    if (trail != null)
                    {
                        // 잔상 머리(그림의 한쪽 끝)가 화면 오른쪽 밖에서 가운데 조금 왼쪽까지 온다.
                        float headX = Mathf.Lerp(size.x * 0.75f, -size.x * 0.1f, 1f - (1f - k) * (1f - k));
                        trail.rectTransform.anchoredPosition = new Vector2(headX + trail.rectTransform.sizeDelta.x * 0.5f, y); // 뒤집혀서 머리가 왼쪽 끝
                        trail.sprite = dashTrailFrames[Mathf.Min(2, Mathf.FloorToInt(k * 3f))];
                    }
                    yield return null;
                }
                if (skipped) break;

                // 네크로시아: 엇갈리며 보랏빛 일섬(전용 초승달 궤적이 있으면 그것, 없으면 붉은 일섬을 보라로 물들여).
                bool crescent = reaperSlashFrames.Length >= 4;
                var slashSet = crescent ? reaperSlashFrames : slashFrames;
                Image slash = null;
                if (slashSet.Length > 0)
                {
                    float slashWidth = crescent ? size.x * (pass == 0 ? 0.62f : 0.8f) : size.x * (pass == 0 ? 0.85f : 1.05f);
                    slash = MakeCutImage("ReaperSlash", slashSet[0], slashWidth, crescent ? Color.white : NecrosiaSlashTint);
                    slash.rectTransform.anchoredPosition = new Vector2(0f, y);
                    float angle = crescent ? (pass == 0 ? 10f : -14f) : -tilt * 2.2f;
                    slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                    if (crescent && pass == 1) slash.rectTransform.localScale = new Vector3(1f, -1f, 1f); // 두 번째는 올려 벤다
                    if (slashSet.Length > 1) { yield return WaitReal(0.04f); slash.sprite = slashSet[1]; }
                }

                // 부딪치는 순간.
                CutFlash(pass == 0 ? new Color(1f, 0.9f, 1f) : Color.white, pass == 0 ? 0.55f : 0.8f);
                shakeUntil = Time.unscaledTime + ImpactShakeSeconds * (pass == 0 ? 0.6f : 1f);
                punchUntil = Time.unscaledTime + PunchSeconds * (pass == 0 ? 0.6f : 1f);
                for (int s = 0; s < (pass == 0 ? 10 : 18); s++) SpawnMote(Mote.Clash);
                SfxPlayer.TryPlay(pass == 0 ? SfxPlayer.SkillA : SfxPlayer.StoryImpact, pass == 0 ? 0.7f : 1f);

                // 일섬은 번지며 사라지고, 잔상도 흩어진다.
                int flare = Mathf.Max(0, slashSet.Length - 2);
                float flareTime = crescent ? 0.42f : 0.32f;
                for (float t = 0f; t < flareTime; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { skipped = true; break; }
                    float k = t / flareTime;
                    if (slash != null && flare > 0) slash.sprite = slashSet[2 + Mathf.Min(flare - 1, Mathf.FloorToInt(k * flare))];
                    if (trail != null)
                    {
                        if (dashTrailFrames.Length > 3) trail.sprite = dashTrailFrames[3 + Mathf.Min(dashTrailFrames.Length - 4, Mathf.FloorToInt(k * (dashTrailFrames.Length - 3)))];
                        trail.color = new Color(1f, 1f, 1f, 1f - k);
                    }
                    yield return null;
                }
                if (slash != null) Destroy(slash.gameObject);
                if (trail != null) Destroy(trail.gameObject);
                if (!skipped && pass == 0) yield return WaitReal(0.22f);
            }

            if (!skipped)
            {
                for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
                {
                    dim.color = new Color(0f, 0f, 0f, 0.5f * (1f - t / 0.35f));
                    yield return null;
                }
            }
            BgmPlayer.FadeTo(musicLevel, 1.2f);
            ClearCutIns();
            if (skipped) onSkip();
        }

        // ---------------- 컷인: 낫이 꺾임 ----------------

        private IEnumerator BreakCutIn(System.Action onSkip)
        {
            LoadCutFrames();
            var size = cutLayer.rect.size;
            var dim = MakeFull("BreakDim", new Color(0f, 0f, 0f, 0f));
            bool skipped = false;

            // 숨을 죽인다: 화면이 천천히 어두워지고 그림이 미세하게 떨린다.
            for (float t = 0f; t < 0.55f; t += Time.unscaledDeltaTime)
            {
                if (SkipPressed()) { skipped = true; break; }
                dim.color = new Color(0.05f, 0f, 0f, 0.4f * t / 0.55f);
                yield return null;
            }

            if (!skipped && scytheBreakFrames.Length >= 6)
            {
                yield return ScytheShatter(dim, () => skipped = true);
            }
            else if (!skipped)
            {
                // 붉은 사선이 화면을 가로지른다.
                Image slash = null;
                if (slashFrames.Length > 0)
                {
                    slash = MakeCutImage("BreakSlash", slashFrames[0], size.x * 1.35f, BreakSlashTint);
                    slash.rectTransform.anchoredPosition = new Vector2(0f, size.y * 0.04f);
                    slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 24f);
                    if (slashFrames.Length > 1) { yield return WaitReal(0.05f); slash.sprite = slashFrames[1]; }
                }
                dim.color = Color.clear;
                CutFlash(new Color(1f, 0.82f, 0.82f), 0.9f);
                shakeUntil = Time.unscaledTime + ImpactShakeSeconds * 1.3f;
                punchUntil = Time.unscaledTime + PunchSeconds;
                for (int s = 0; s < 22; s++) SpawnMote(Mote.Blood);
                SfxPlayer.TryPlay(SfxPlayer.StoryImpact);

                int flare = Mathf.Max(0, slashFrames.Length - 2);
                for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { skipped = true; break; }
                    float k = t / 0.5f;
                    if (slash != null && flare > 0) slash.sprite = slashFrames[2 + Mathf.Min(flare - 1, Mathf.FloorToInt(k * flare))];
                    yield return null;
                }
            }
            ClearCutIns();
            if (skipped) onSkip();
        }

        // 낫이 부서지는 그림(6장): 보랏빛으로 빛나는 낫 → 붉은 금 → 금에서 빛이 터짐 → 두 동강 → 파편이 흩어짐.
        private IEnumerator ScytheShatter(Image dim, System.Action onSkip)
        {
            var size = cutLayer.rect.size;
            var frames = scytheBreakFrames;
            float height = size.y * 0.78f;
            float width = height * frames[0].rect.width / frames[0].rect.height;
            var scythe = MakeCutImage("ScytheBreak", frames[0], width, new Color(1f, 1f, 1f, 0f));
            scythe.rectTransform.anchoredPosition = new Vector2(0f, size.y * 0.03f);

            // 그림과 함께 화면이 더 어두워지며 낫이 떠오른다.
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                if (SkipPressed()) { onSkip(); yield break; }
                float k = t / 0.35f;
                scythe.color = new Color(1f, 1f, 1f, k);
                dim.color = new Color(0.05f, 0f, 0f, Mathf.Lerp(0.4f, 0.7f, k));
                yield return null;
            }
            // 장마다 머무는 시간과, 그 장이 시작될 때의 충격(번쩍임 세기, 흔들림 배율).
            float[] holds = { 0.45f, 0.35f, 0.3f, 0.5f, 0.28f, 0.45f };
            float[] hits = { 0f, 0.25f, 0.6f, 0.95f, 0.3f, 0f };
            for (int f = 0; f < frames.Length; f++)
            {
                scythe.sprite = frames[f];
                if (hits[f] > 0f)
                {
                    CutFlash(f == 3 ? new Color(1f, 0.8f, 0.8f) : new Color(1f, 0.35f, 0.4f), hits[f]);
                    shakeUntil = Time.unscaledTime + ImpactShakeSeconds * hits[f] * 1.3f;
                    if (f >= 2) punchUntil = Time.unscaledTime + PunchSeconds * hits[f];
                    if (f == 3)
                    {
                        for (int s = 0; s < 24; s++) SpawnMote(Mote.Blood);
                        SfxPlayer.TryPlay(SfxPlayer.StoryImpact);
                    }
                    else if (f == 2) SfxPlayer.TryPlay(SfxPlayer.SkillA, 0.5f);
                }
                for (float t = 0f; t < holds[f]; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { onSkip(); yield break; }
                    // 부딪친 장은 그림 자체도 잠깐 떨린다.
                    float jitter = hits[f] * 10f * Mathf.Clamp01(1f - t / 0.25f);
                    scythe.rectTransform.anchoredPosition = new Vector2(0f, size.y * 0.03f) + Random.insideUnitCircle * jitter;
                    if (f == frames.Length - 1) scythe.color = new Color(1f, 1f, 1f, 1f - t / holds[f]); // 마지막 장은 흩어지며 사라진다
                    yield return null;
                }
            }
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                dim.color = new Color(0.05f, 0f, 0f, 0.7f * (1f - t / 0.3f));
                yield return null;
            }
        }

        // 시선이 마주치는 컷인: 화면을 위아래 두 띠로 나눠, 위에 사신의 눈·아래에 루나벨의 눈.
        private IEnumerator EyesMeet(System.Action onSkip)
        {
            if (eyeFrames.Length == 0 || lunaEyeFrames.Length == 0) yield break;
            var size = cutLayer.rect.size;
            float bandH = size.y * 0.26f;

            RectTransform Band(string name, float centerY)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(RectMask2D));
                var r = (RectTransform)go.transform;
                r.SetParent(cutLayer, false);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(size.x * 1.2f, bandH);
                r.anchoredPosition = new Vector2(0f, centerY);
                go.GetComponent<Image>().color = Color.black;
                go.GetComponent<Image>().raycastTarget = false;
                cutObjects.Add(go);
                return r;
            }
            Image Eye(RectTransform band, Sprite first, float width)
            {
                var go = new GameObject("Eye", typeof(RectTransform), typeof(Image));
                var r = (RectTransform)go.transform;
                r.SetParent(band, false);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(width, width * first.rect.height / first.rect.width);
                var image = go.GetComponent<Image>();
                image.sprite = first;
                image.raycastTarget = false;
                return image;
            }

            var top = Band("ReaperEyeBand", bandH * 0.62f);
            var bottom = Band("LunabelEyeBand", -bandH * 0.62f);
            // 사신의 눈은 화면 폭 띠, 루나벨의 눈은 띠 높이에 맞춰(얼굴이 조금 더 가깝게) 가운데에 둔다.
            var reaper = Eye(top, eyeFrames[Mathf.Min(1, eyeFrames.Length - 1)], size.x * 1.15f);
            var luna = Eye(bottom, lunaEyeFrames[0], bandH * 1.25f * lunaEyeFrames[0].rect.width / lunaEyeFrames[0].rect.height);

            // 두 띠가 양옆에서 미끄러져 들어온다.
            const float slide = 0.22f;
            for (float t = 0f; t < slide; t += Time.unscaledDeltaTime)
            {
                if (SkipPressed()) { onSkip(); yield break; }
                float k = 1f - (1f - t / slide) * (1f - t / slide);
                top.anchoredPosition = new Vector2(Mathf.Lerp(-size.x, 0f, k), top.anchoredPosition.y);
                bottom.anchoredPosition = new Vector2(Mathf.Lerp(size.x, 0f, k), bottom.anchoredPosition.y);
                yield return null;
            }
            top.anchoredPosition = new Vector2(0f, top.anchoredPosition.y);
            bottom.anchoredPosition = new Vector2(0f, bottom.anchoredPosition.y);

            // 함께 뜨인다: 루나벨은 4장, 사신은 남은 장을 따라간다.
            int steps = lunaEyeFrames.Length;
            float[] holds = { 0.35f, 0.14f, 0.16f, 0.55f };
            for (int f = 0; f < steps; f++)
            {
                luna.sprite = lunaEyeFrames[f];
                int rf = Mathf.Min(eyeFrames.Length - 1, 1 + Mathf.RoundToInt(f * (eyeFrames.Length - 2) / (float)Mathf.Max(1, steps - 1)));
                reaper.sprite = eyeFrames[rf];
                if (f == steps - 1)
                {
                    CutFlash(new Color(1f, 0.85f, 0.95f), 0.4f);
                    SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.5f);
                }
                float hold = holds[Mathf.Min(f, holds.Length - 1)];
                for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { onSkip(); yield break; }
                    if (f == steps - 1)
                    {
                        float j = 3f * (1f - t / hold);
                        reaper.rectTransform.anchoredPosition = Random.insideUnitCircle * j;
                        luna.rectTransform.anchoredPosition = Random.insideUnitCircle * j;
                    }
                    yield return null;
                }
            }
            Destroy(top.gameObject);
            Destroy(bottom.gameObject);
        }

        // ---------------- 컷인: 각성(눈을 뜬다) ----------------

        // 화면이 검은 상태에서 부른다. 끝나면 각성 그림이 드러나 있다(페이드가 걷힘).
        private IEnumerator EyeCutIn(System.Action onSkip)
        {
            LoadCutFrames();
            if (eyeFrames.Length == 0)
            {
                yield return Fade(1f, 0f);
                TriggerImpact(new Color(0.72f, 0.45f, 1f));
                yield break;
            }

            var size = cutLayer.rect.size;
            var glow = MakeCutImage("EyeGlow", Aethoria.Fx.FxUtil.SoftCircleSprite, size.x * 0.7f, new Color(0.62f, 0.35f, 1f, 0f));
            glow.rectTransform.sizeDelta = new Vector2(size.x * 0.8f, size.y * 0.42f);
            var eye = MakeCutImage("Eye", eyeFrames[0], size.x, new Color(1f, 1f, 1f, 0f));
            bool skipped = false;

            // 감긴 눈이 어둠 속에서 떠오르고 → 파르르 → 뜬다.
            float[] holds = { 0.75f, 0.12f, 0.16f, 0.9f };
            for (int f = 0; f < eyeFrames.Length && !skipped; f++)
            {
                eye.sprite = eyeFrames[f];
                float hold = holds[Mathf.Min(f, holds.Length - 1)];
                bool open = f == eyeFrames.Length - 1;
                if (open)
                {
                    CutFlash(new Color(0.75f, 0.5f, 1f), 0.35f);
                    SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.6f);
                }
                for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { skipped = true; break; }
                    if (f == 0) eye.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / (hold * 0.8f)));
                    float glowA = open ? 0.35f + 0.1f * Mathf.Sin(t * 9f) : 0.08f * Mathf.Clamp01(t / hold);
                    glow.color = new Color(0.62f, 0.35f, 1f, glowA);
                    if (open) eye.rectTransform.anchoredPosition = Random.insideUnitCircle * 2.5f * (1f - t / hold);
                    yield return null;
                }
            }

            ClearCutIns();
            if (skipped) { onSkip(); yield break; }

            // 보랏빛 번쩍임 속에서 각성 그림이 드러난다.
            CutFlash(new Color(0.78f, 0.55f, 1f), 1f);
            shakeUntil = Time.unscaledTime + ImpactShakeSeconds * 0.7f;
            punchUntil = Time.unscaledTime + PunchSeconds;
            SetFade(0f);
        }

        // ---------------- 도우미 ----------------

        private Image MakeFull(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(cutLayer, false);
            Stretch(r);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            cutObjects.Add(go);
            return image;
        }

        // 가운데 기준, 폭 width로 그림 비율을 지켜 놓는다.
        private Image MakeCutImage(string name, Sprite sprite, float width, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(cutLayer, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            float aspect = sprite != null && sprite.rect.width > 0f ? sprite.rect.height / sprite.rect.width : 0.15f;
            r.sizeDelta = new Vector2(width, width * aspect);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.preserveAspect = false;
            cutObjects.Add(go);
            return image;
        }

        private void CutFlash(Color color, float alpha)
        {
            cutFlashColor = color;
            cutFlashAlpha = Mathf.Max(cutFlashAlpha, alpha);
        }

        // Update에서 매 프레임 부른다(번쩍임이 실제 시간으로 사그라든다).
        private void TickCutFlash(float dt)
        {
            if (cutFlash == null) return;
            if (cutFlashAlpha > 0f) cutFlashAlpha = Mathf.Max(0f, cutFlashAlpha - dt / 0.45f);
            cutFlash.color = new Color(cutFlashColor.r, cutFlashColor.g, cutFlashColor.b, cutFlashAlpha);
        }

        private void ClearCutIns()
        {
            foreach (var go in cutObjects) if (go != null) Destroy(go);
            cutObjects.Clear();
        }

        private static IEnumerator WaitReal(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }
    }
}
