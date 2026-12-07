using UnityEngine;

namespace Aethoria.Bootstrap
{
    // 배경 음악. GameBootstrap이 맵을 지을 때마다 그 맵의 곡을 고른다(곡이 없는 맵이면 끈다).
    // 맵에 들어오면 곡을 처음부터 틀고, 곡이 끝나면 처음이 아니라 loopStart초부터 다시 튼다
    // (도입부는 들어왔을 때 한 번만 듣고, 싸움이 길어지면 본 곡만 되풀이된다). 볼륨은 AudioListener(전체 볼륨)를 따른다.
    public class BgmPlayer : MonoBehaviour
    {
        private static BgmPlayer instance;

        private AudioSource source;
        private float loopStart;
        private float lastTime;
        // 연출용 볼륨 배율(설정 볼륨에 곱한다). 결착의 대치 장면처럼 음악을 잠깐 죽였다 살릴 때 FadeTo로 바꾼다.
        private static float duck = 1f, duckTarget = 1f, duckSpeed = 1f;
        // 일시정지 메뉴가 떠 있는 동안 음악을 낮춘다(2026-12-05). 연출의 FadeTo와 따로 곱하므로 서로 덮어쓰지 않는다.
        public static bool Paused { get; set; }
        private static float pauseMul = 1f;
        private const float PausedLevel = 0.35f;
        // 보스 효과음 덕킹(2026-12-07). 효과음이 나는 동안 빠르게 내렸다가 끝나면 천천히 되돌린다. FadeTo·일시정지와 따로 곱한다.
        private static float sfxDuck = 1f, sfxDuckLevel = 1f, sfxDuckUntil;
        private const float SfxDuckDownSpeed = 8f, SfxDuckUpSpeed = 1.5f;

        // level(0~1)까지 배경음을 낮추고 seconds 동안 유지한다. 겹치면 더 낮은 쪽·더 늦게 끝나는 쪽을 따른다.
        public static void DuckForSfx(float level, float seconds)
        {
            float now = Time.unscaledTime;
            if (now >= sfxDuckUntil) sfxDuckLevel = 1f;
            sfxDuckLevel = Mathf.Min(sfxDuckLevel, Mathf.Clamp01(level));
            sfxDuckUntil = Mathf.Max(sfxDuckUntil, now + seconds);
        }

        // 실제 시간 duration 동안 볼륨 배율을 target(0~1)으로 바꾼다. 새 곡을 틀면 1로 돌아간다.
        public static void FadeTo(float target, float duration)
        {
            duckTarget = Mathf.Clamp01(target);
            if (duration <= 0f) { duck = duckTarget; return; }
            duckSpeed = Mathf.Max(0.01f, Mathf.Abs(duckTarget - duck) / duration);
        }

        // restartIfPlaying=false면 같은 곡이 이미 나오고 있을 때 처음으로 되감지 않고 그대로 둔다.
        // startSeconds: 파일 맨 앞에 무음이 들어 있는 곡은 그만큼 건너뛰고 튼다.
        // fallbackPath: resourcePath에 곡 파일이 아직 없으면 대신 틀 곡(예: 전용 곡이 나오기 전까지 비슷한 곡을 임시로).
        public static void Play(string resourcePath, float loopStartSeconds, bool restartIfPlaying = true, float startSeconds = 0f,
            string fallbackPath = null)
        {
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null && !string.IsNullOrEmpty(fallbackPath))
            {
                Debug.Log($"Aethoria: 배경 음악 파일이 아직 없어 임시 곡을 틉니다 ({resourcePath} → {fallbackPath})");
                clip = Resources.Load<AudioClip>(fallbackPath);
                resourcePath = fallbackPath;
            }
            if (!restartIfPlaying && instance != null && instance.source.clip == clip && clip != null) return;
            if (clip == null)
            {
                Debug.LogWarning($"Aethoria: 배경 음악을 찾을 수 없음 ({resourcePath})");
                Stop();
                return;
            }
            var bgm = GetInstance();
            bgm.source.Stop();
            bgm.source.clip = clip;
            bgm.loopStart = Mathf.Clamp(loopStartSeconds, 0f, clip.length - 1f);
            float start = Mathf.Clamp(startSeconds, 0f, clip.length - 1f);
            bgm.source.time = start;
            bgm.lastTime = start;
            duck = duckTarget = 1f;
            bgm.source.Play();
        }

        public static void Stop()
        {
            if (instance == null) return;
            instance.source.Stop();
            instance.source.clip = null;
        }

        private static BgmPlayer GetInstance()
        {
            if (instance != null) return instance;
            var go = new GameObject("BgmPlayer");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BgmPlayer>();
            instance.source = go.AddComponent<AudioSource>();
            instance.source.playOnAwake = false;
            instance.source.loop = false;
            instance.source.spatialBlend = 0f;
            return instance;
        }

        private void Update()
        {
            duck = Mathf.MoveTowards(duck, duckTarget, duckSpeed * Time.unscaledDeltaTime);
            pauseMul = Mathf.MoveTowards(pauseMul, Paused ? PausedLevel : 1f, 4f * Time.unscaledDeltaTime);
            float sfxTarget = Time.unscaledTime < sfxDuckUntil ? sfxDuckLevel : 1f;
            sfxDuck = Mathf.MoveTowards(sfxDuck, sfxTarget,
                (sfxTarget < sfxDuck ? SfxDuckDownSpeed : SfxDuckUpSpeed) * Time.unscaledDeltaTime);
            source.volume = Aethoria.Save.GameSettings.BgmVolume * duck * pauseMul * sfxDuck;// 설정의 배경음 볼륨(전체 볼륨은 AudioListener가 곱한다)
            var clip = source.clip;
            if (clip == null) return;
            if (source.isPlaying)
            {
                lastTime = source.time;
                return;
            }
            // 곡 끝까지 다 들었을 때만 이어 튼다(창이 포커스를 잃어 잠깐 멈춘 것과 구분한다).
            if (lastTime >= clip.length - 0.5f)
            {
                source.time = loopStart;
                lastTime = loopStart;
                source.Play();
            }
        }
    }
}
