using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Aethoria.Bootstrap;
using Aethoria.Characters;

namespace Aethoria.Fx
{
    // 보스를 쓰러뜨린 순간의 마무리 연출(2026-12-02). 모든 보스가 같은 무게감으로 끝나도록 한곳에서 낸다.
    //  - 슬로모션: 0.18배로 확 느려졌다가 실제 시간 KillSlowTime에 걸쳐 원래 속도로 돌아온다.
    //  - 번쩍임: 화면 전체가 하얗게 번쩍였다가 사라진다.
    //  - 폭발: 보스 몸에서 빛 조각과 고리가 사방으로 퍼진다. 화면도 한 번 크게 흔들린다.
    // 보스마다 있는 처치 대사·사망 모션은 그대로 이어진다(슬로모션 동안 조금 늦게 시작할 뿐).
    // 다른 연출이 timeScale을 쓰고 있으면(대사 일시정지 등) 슬로모션은 건너뛴다.
    // 2026-12-05 (루나벨 결착과 통일감): 번쩍이기 직전 아주 짧게 배경이 까맣게 꺼지는 임팩트 컷(캐릭터만 떠오른다),
    // 화면이 살짝 당겨지는 줌 펀치, 음악이 순간 잦아들었다 돌아오는 정적을 더했다.
    public class BossKillFx : MonoBehaviour
    {
        private const float SlowScale = 0.18f;
        private const float KillSlowTime = 1.1f;     // 실제 시간
        private const float HoldFraction = 0.35f;    // 이만큼은 가장 느린 채로 버티고, 나머지 동안 원래 속도로 돌아온다
        private const float FlashTime = 0.45f;

        private static BossKillFx instance;
        private Image flash;
        private bool slowing;
        private Coroutine bgmRoutine;
        private const float ImpactTime = 0.09f;      // 실제 시간
        private const int ImpactOrder = -1;          // 배경·바닥 위, 캐릭터(0~1) 아래
        private static Sprite whiteSprite;

        // duckMusic: 음악을 순간 잦아들게 했다가 되돌린다. 음악을 스스로 다루는 연출(루나벨 결착)은 false로 부른다.
        public static void Play(Vector3 bossPosition, bool duckMusic = true)
        {
            if (instance == null)
            {
                var go = new GameObject("BossKillFx");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<BossKillFx>();
                instance.BuildFlash();
            }
            instance.StartCoroutine(instance.Impact());
            instance.StartCoroutine(instance.Flash());
            if (duckMusic)
            {
                if (instance.bgmRoutine != null) instance.StopCoroutine(instance.bgmRoutine);
                instance.bgmRoutine = instance.StartCoroutine(instance.DuckMusic());
            }
            // 처치 타격의 히트스톱(timeScale이 아주 작음)이 걸려 있어도 슬로모션이 이어받는다. 0(일시정지)이면 건너뛴다.
            if (!instance.slowing && Time.timeScale > 0f) instance.StartCoroutine(instance.SlowMotion());

            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            follow?.Shake(0.6f, 0.28f);
            follow?.Punch(0.07f, 1.0f);
            if (!SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.9f)) SfxPlayer.TryPlay(SfxPlayer.ItemPickup);

            FxUtil.Burst(bossPosition + Vector3.up * 0.8f, new FxUtil.BurstSpec
            {
                count = 60, lifeMin = 0.6f, lifeMax = 1.4f, speedMin = 3f, speedMax = 11f,
                sizeMin = 0.12f, sizeMax = 0.34f, sizeEnd = 0.1f, gravity = 0.4f, drag = 2.2f,
                radius = 0.5f,
                colorA = new Color(1f, 0.97f, 0.85f, 1f), colorB = new Color(1f, 0.7f, 0.35f, 1f),
                texture = FxUtil.Sparkle, sortingOrder = 40,
            });
            FxUtil.Burst(bossPosition + Vector3.up * 0.8f, new FxUtil.BurstSpec
            {
                count = 3, lifeMin = 0.5f, lifeMax = 0.8f, speedMin = 0f, speedMax = 0.1f,
                sizeMin = 2.5f, sizeMax = 3.5f, sizeEnd = 3.2f, radius = 0.01f,
                colorA = new Color(1f, 1f, 1f, 0.9f), colorB = new Color(1f, 0.85f, 0.6f, 0.7f),
                texture = FxUtil.Ring, sortingOrder = 39,
            });
        }

        private void BuildFlash()
        {
            var canvasGO = new GameObject("BossKillFlash", typeof(Canvas));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var imageGO = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            imageGO.transform.SetParent(canvasGO.transform, false);
            var rect = (RectTransform)imageGO.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            flash = imageGO.GetComponent<Image>();
            flash.raycastTarget = false;
            flash.color = new Color(1f, 1f, 1f, 0f);
        }

        // 임팩트 컷: 배경 위·캐릭터 아래에 검은 막을 아주 잠깐 깔아 보스와 주인공만 도드라지게 한 뒤 걷는다.
        private IEnumerator Impact()
        {
            var cam = Camera.main;
            if (cam == null) yield break;
            if (whiteSprite == null)
                whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            var veil = FxUtil.MakeSprite("BossKillImpact", whiteSprite,
                new Vector3(cam.transform.position.x, cam.transform.position.y, 0f), new Color(0f, 0f, 0f, 0.88f), ImpactOrder);
            veil.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(veil.sprite != null ? veil.sprite.texture : null);
            veil.transform.localScale = new Vector3(200f, 120f, 1f);
            yield return new WaitForSecondsRealtime(ImpactTime);
            for (float t = 0f; t < 0.15f && veil != null; t += Time.unscaledDeltaTime)
            {
                veil.color = new Color(0f, 0f, 0f, 0.88f * (1f - t / 0.15f));
                yield return null;
            }
            if (veil != null) Destroy(veil.gameObject);
        }

        // 처치 순간 음악이 확 잦아들어 정적이 흐르고, 천천히 돌아온다(그사이 곡이 바뀌면 BgmPlayer.Play가 원래 크기로 되돌린다).
        private IEnumerator DuckMusic()
        {
            BgmPlayer.FadeTo(0.15f, 0.12f);
            yield return new WaitForSecondsRealtime(1.6f);
            BgmPlayer.FadeTo(1f, 1.8f);
            bgmRoutine = null;
        }

        private IEnumerator Flash()
        {
            // 임팩트 컷이 먼저 보이고 나서 하얗게 번쩍인다.
            yield return new WaitForSecondsRealtime(ImpactTime);
            for (float t = 0f; t < FlashTime; t += Time.unscaledDeltaTime)
            {
                float k = t / FlashTime;
                flash.color = new Color(1f, 0.98f, 0.92f, 0.75f * (1f - k) * (1f - k));
                yield return null;
            }
            flash.color = new Color(1f, 1f, 1f, 0f);
        }

        private IEnumerator SlowMotion()
        {
            slowing = true;
            Time.timeScale = SlowScale;
            float hold = KillSlowTime * HoldFraction;
            for (float t = 0f; t < KillSlowTime; t += Time.unscaledDeltaTime)
            {
                // 다른 연출이 timeScale을 가져가면(대사 정지 등) 손을 뗀다.
                if (Time.timeScale <= 0f || Time.timeScale > 1f) { slowing = false; yield break; }
                float k = t < hold ? 0f : (t - hold) / (KillSlowTime - hold);
                Time.timeScale = Mathf.Lerp(SlowScale, 1f, k * k);
                yield return null;
            }
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            slowing = false;
        }

        private void OnDisable()
        {
            if (slowing && Time.timeScale > 0f) Time.timeScale = 1f;
            slowing = false;
        }
    }
}
