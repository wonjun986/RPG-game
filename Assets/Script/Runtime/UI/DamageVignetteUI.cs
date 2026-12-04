using UnityEngine;
using UnityEngine.UI;
using Aethoria.Bootstrap;
using Aethoria.Characters;

namespace Aethoria.UI
{
    // 피격 피드백(2026-12-02). HUD 아래(정렬 -1)에 붉은 가장자리 그림을 깔아 둔다.
    //  - 크게 맞으면(최대 체력의 BigHitFraction 이상) 가장자리가 확 붉어졌다가 빠진다. 피해가 클수록 진하다.
    //  - 체력이 LowHpFraction 아래면 가장자리가 심장 박동처럼 두 번씩 뛰고, 박동마다 낮은 심장 소리가 난다.
    // 가운데는 비어 있어서 화면을 가리지 않는다.
    public class DamageVignetteUI : MonoBehaviour
    {
        private const float BigHitFraction = 0.06f;
        private const float LowHpFraction = 0.25f;
        private const float BeatPeriod = 1.05f;           // 실제 시간
        private const float HitFadeSpeed = 1.8f;          // 초당 알파 감소
        private const string HeartbeatSfx = "Audio/Sfx/low_hp_heartbeat";

        private Character player;
        private RawImage image;
        private float hitAlpha;
        private float beatClock;
        private bool beatPlayed;

        public static DamageVignetteUI Create(Transform hudRoot, Character target)
        {
            var go = new GameObject("DamageVignette", typeof(RectTransform), typeof(Canvas), typeof(RawImage));
            go.transform.SetParent(hudRoot, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = -1;   // HUD(0) 아래, 월드 위
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var ui = go.AddComponent<DamageVignetteUI>();
            ui.image = go.GetComponent<RawImage>();
            ui.image.texture = MakeVignette();
            ui.image.raycastTarget = false;
            ui.image.color = new Color(1f, 1f, 1f, 0f);
            ui.player = target;
            if (target != null) target.OnDamaged += ui.HandleDamaged;
            return ui;
        }

        private void OnDestroy()
        {
            if (player != null) player.OnDamaged -= HandleDamaged;
        }

        private void HandleDamaged(Character who, float damage)
        {
            if (who == null || who.MaxHp <= 0f) return;
            float ratio = damage / who.MaxHp;
            if (ratio < BigHitFraction) return;
            hitAlpha = Mathf.Max(hitAlpha, Mathf.Clamp(0.35f + ratio * 2.2f, 0.35f, 0.85f));
        }

        private void Update()
        {
            if (player == null) return;
            float dt = Time.unscaledDeltaTime;
            hitAlpha = Mathf.MoveTowards(hitAlpha, 0f, HitFadeSpeed * dt);

            float lowAlpha = 0f;
            bool low = !player.IsDead && player.MaxHp > 0f && player.CurrentHp / player.MaxHp <= LowHpFraction && Time.timeScale > 0f;
            if (low)
            {
                beatClock += dt;
                if (beatClock >= BeatPeriod) { beatClock -= BeatPeriod; beatPlayed = false; }
                if (!beatPlayed) { beatPlayed = true; SfxPlayer.TryPlay(HeartbeatSfx, 0.55f); }
                // 두 번 뛰는 박동(쿵-쿵, 그리고 쉼). 체력이 적을수록 바탕도 진하다.
                float x = beatClock / BeatPeriod;
                float beat = Pulse(x, 0.04f) + 0.7f * Pulse(x, 0.27f);
                float severity = 1f - Mathf.Clamp01(player.CurrentHp / (player.MaxHp * LowHpFraction));
                lowAlpha = 0.18f + 0.15f * severity + 0.32f * beat;
            }
            else
            {
                beatClock = BeatPeriod; // 다시 낮아지면 바로 첫 박동부터
                beatPlayed = true;
            }

            image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(hitAlpha, lowAlpha)));
        }

        private static float Pulse(float x, float center)
        {
            float d = (x - center) / 0.07f;
            return Mathf.Exp(-d * d);
        }

        // 가운데는 투명하고 가장자리로 갈수록 진한 핏빛인 타원 그라데이션.
        private static Texture2D MakeVignette()
        {
            const int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                float r = Mathf.Sqrt(u * u * 0.85f + v * v);
                float a = Mathf.Clamp01((r - 0.55f) / 0.6f);
                a = a * a * (3f - 2f * a);
                px[y * w + x] = new Color32(150, 8, 16, (byte)(a * 235f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
