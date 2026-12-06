using System.Collections.Generic;
using UnityEngine;

namespace Aethoria.Fx
{
    public enum Surface { Grass, Stone, Sand, Wet, Wood }

    public enum Ambience { None, Forest, Wind, Desert, Sea, Cave, Heaven, Crimson }

    public enum HitSound { Normal, Critical, Kill }

    // 짧은 연출용 소리: 몬스터가 알아챔(!)/놓침(?), 풀숲 바스락, 물 첨벙, 새 날갯짓·지저귐, 영혼 흡수, 돌풍.
    public enum Cue { Alert, Lost, Rustle, Splash, Flap, Chirp, Soul, Gust, Ready, ReadyBig, Blip }

    // 소리 파일 없이 코드로 합성한 발소리와 맵 배경 앰비언스. 전체 볼륨(AudioListener.volume)을 그대로 따른다.
    public class ProceduralAudio : MonoBehaviour
    {
        private const int Rate = 22050;
        private const float FootstepVolume = 0.32f;
        private const float AmbienceVolume = 0.22f;

        private static ProceduralAudio instance;
        private readonly Dictionary<Surface, AudioClip[]> footsteps = new Dictionary<Surface, AudioClip[]>();
        private readonly Dictionary<Ambience, AudioClip> ambienceClips = new Dictionary<Ambience, AudioClip>();
        private const float HitVolume = 0.7f; // 예전 monster_hit 파일을 0.7로 내던 것과 같은 크기
        // 광역기로 여러 마리를 한꺼번에 때려도 소리가 겹겹이 쌓여 터지지 않게, 이 간격 안의 일반 타격음은 건너뛴다.
        private const float HitSoundGap = 0.035f;

        private readonly Dictionary<HitSound, AudioClip[]> hitClips = new Dictionary<HitSound, AudioClip[]>();
        private AudioSource hitShot; // 발소리와 음 높이가 섞이지 않게 따로 둔다
        private float lastHitSoundTime = -10f;
        private AudioSource oneShot;
        private AudioSource ambienceA, ambienceB;
        private bool aIsActive = true;
        private Ambience currentAmbience = Ambience.None;
        private float fade = 1f;

        private static ProceduralAudio Instance
        {
            get
            {
                if (instance != null) return instance;
                // 씬과 함께 사라지게 둔다(타이틀로 돌아가면 맵 환경음이 남지 않는다).
                var go = new GameObject("ProceduralAudio");
                instance = go.AddComponent<ProceduralAudio>();
                return instance;
            }
        }

        private void Awake()
        {
            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            hitShot = gameObject.AddComponent<AudioSource>();
            hitShot.playOnAwake = false;
            ambienceA = MakeLoopSource();
            ambienceB = MakeLoopSource();
        }

        private AudioSource MakeLoopSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.volume = 0f;
            return s;
        }

        public static void PlayFootstep(Surface surface)
        {
            var self = Instance;
            if (!self.footsteps.TryGetValue(surface, out var clips))
            {
                // Resources/Audio/Sfx/footstep_<재질>_1~4 파일이 있으면 그걸, 없으면 합성한다.
                clips = LoadVariants("footstep_" + surface.ToString().ToLowerInvariant());
                if (clips == null)
                {
                    clips = new AudioClip[3];
                    for (int i = 0; i < clips.Length; i++) clips[i] = MakeFootstep(surface, i * 7919 + (int)surface * 31);
                }
                self.footsteps[surface] = clips;
            }
            self.oneShot.pitch = Random.Range(0.9f, 1.1f);
            self.oneShot.PlayOneShot(clips[Random.Range(0, clips.Length)], FootstepVolume * Aethoria.Save.GameSettings.SfxVolume);
        }

        // 몬스터 타격음. 종류마다 3가지 변형을 만들어 두고 골라 쓰며, 칠 때마다 음 높이를 살짝 바꿔 기계적으로 들리지 않게 한다.
        public static void PlayHit(HitSound kind)
        {
            var self = Instance;
            float now = Time.unscaledTime;
            if (kind == HitSound.Normal && now - self.lastHitSoundTime < HitSoundGap) return;
            self.lastHitSoundTime = now;

            if (!self.hitClips.TryGetValue(kind, out var clips))
            {
                // Resources/Audio/Sfx/hit_normal|critical|kill_1~4 파일이 있으면 그걸, 없으면 합성한다.
                clips = LoadVariants("hit_" + kind.ToString().ToLowerInvariant());
                if (clips == null)
                {
                    clips = new AudioClip[3];
                    for (int i = 0; i < clips.Length; i++) clips[i] = MakeHit(kind, i * 4271 + (int)kind * 97 + 13);
                }
                self.hitClips[kind] = clips;
            }
            self.hitShot.pitch = Random.Range(0.92f, 1.08f);
            float volume = kind == HitSound.Kill ? HitVolume * 1.2f : HitVolume;
            self.hitShot.PlayOneShot(clips[Random.Range(0, clips.Length)], volume * Aethoria.Save.GameSettings.SfxVolume);
        }

        // Audio/Sfx/<이름>_1, _2 ... 를 있는 만큼 읽는다(하나도 없으면 null).
        private static AudioClip[] LoadVariants(string baseName)
        {
            var list = new List<AudioClip>();
            for (int i = 1; i <= 8; i++)
            {
                var clip = Resources.Load<AudioClip>("Audio/Sfx/" + baseName + "_" + i);
                if (clip == null) break;
                list.Add(clip);
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        private readonly Dictionary<Cue, AudioClip[]> cueClips = new Dictionary<Cue, AudioClip[]>();
        private readonly Dictionary<Cue, float> lastCueTime = new Dictionary<Cue, float>();

        // 여러 마리가 한꺼번에 알아채거나 새 떼가 같이 날아도 같은 소리가 겹겹이 쌓이지 않게, 0.12초 안의 같은 소리는 건너뛴다.
        public static void PlayCue(Cue cue, float volume = 1f)
        {
            var self = Instance;
            float now = Time.unscaledTime;
            if (self.lastCueTime.TryGetValue(cue, out float last) && now - last < 0.12f) return;
            self.lastCueTime[cue] = now;
            if (!self.cueClips.TryGetValue(cue, out var clips))
            {
                clips = new AudioClip[2];
                for (int i = 0; i < clips.Length; i++) clips[i] = MakeCue(cue, i * 3089 + (int)cue * 53 + 7);
                self.cueClips[cue] = clips;
            }
            self.oneShot.pitch = Random.Range(0.94f, 1.06f);
            self.oneShot.PlayOneShot(clips[Random.Range(0, clips.Length)], 0.4f * volume * Aethoria.Save.GameSettings.SfxVolume);
        }

        // 대화 타이핑 소리. pitch로 말하는 사람마다 목소리 높이를 바꾼다(PlayCue와 달리 같은 소리를 빠르게 이어 낸다).
        private AudioSource blipShot;
        public static void PlayBlip(float pitch, float volume = 1f)
        {
            var self = Instance;
            if (self.blipShot == null) { self.blipShot = self.gameObject.AddComponent<AudioSource>(); self.blipShot.playOnAwake = false; }
            if (!self.cueClips.TryGetValue(Cue.Blip, out var clips))
            {
                clips = new[] { MakeCue(Cue.Blip, 11) };
                self.cueClips[Cue.Blip] = clips;
            }
            self.blipShot.pitch = pitch * Random.Range(0.96f, 1.04f);
            self.blipShot.PlayOneShot(clips[0], 0.35f * volume * Aethoria.Save.GameSettings.SfxVolume);
        }

        public static void SetAmbience(Ambience ambience)
        {
            var self = Instance;
            if (self.currentAmbience == ambience) return;
            self.currentAmbience = ambience;
            var next = self.aIsActive ? self.ambienceB : self.ambienceA;
            self.aIsActive = !self.aIsActive;
            if (ambience == Ambience.None)
            {
                next.Stop();
                next.clip = null;
            }
            else
            {
                if (!self.ambienceClips.TryGetValue(ambience, out var clip))
                {
                    clip = MakeAmbience(ambience);
                    self.ambienceClips[ambience] = clip;
                }
                next.clip = clip;
                next.time = Random.Range(0f, clip.length);
                next.Play();
            }
            self.fade = 0f;
        }

        private void Update()
        {
            var active = aIsActive ? ambienceA : ambienceB;
            var old = aIsActive ? ambienceB : ambienceA;
            // 맵 앰비언스는 배경음 볼륨을 따른다(설정을 바꾸면 바로 반영되도록 다 바뀐 뒤에도 매 프레임 맞춘다).
            float ambience = AmbienceVolume * Aethoria.Save.GameSettings.BgmVolume;
            if (fade >= 1f) { active.volume = ambience; return; }
            fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / 1.5f);
            active.volume = fade * ambience;
            old.volume = (1f - fade) * old.volume;
            if (fade >= 1f && old.isPlaying) { old.Stop(); old.volume = 0f; }
        }

        // ---- 합성 ----

        private static AudioClip MakeFootstep(Surface surface, int seed)
        {
            var rng = new System.Random(seed);
            float length = surface == Surface.Wet ? 0.22f : surface == Surface.Sand ? 0.16f : 0.11f;
            int n = (int)(Rate * length);
            var data = new float[n];
            float lp = 0f, lp2 = 0f;
            // 재질마다 잡음을 얼마나 거르는지(작을수록 먹먹)와 저음 쿵 소리 세기가 다르다.
            float cutoff = surface switch { Surface.Grass => 0.18f, Surface.Stone => 0.55f, Surface.Sand => 0.3f, Surface.Wet => 0.35f, _ => 0.4f };
            float thump = surface switch { Surface.Stone => 0.55f, Surface.Wood => 0.7f, Surface.Grass => 0.25f, _ => 0.15f };
            float thumpHz = surface == Surface.Wood ? 160f : 95f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t * (surface == Surface.Wet ? 18f : 38f)) * Mathf.Clamp01(t * 600f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * cutoff;
                lp2 += (lp - lp2) * cutoff;
                float body = Mathf.Sin(2f * Mathf.PI * thumpHz * t) * Mathf.Exp(-t * 60f) * thump;
                float sample = (lp2 * 1.6f + body) * env;
                if (surface == Surface.Wet) sample += Mathf.Sin(2f * Mathf.PI * (900f - t * 2500f) * t) * Mathf.Exp(-t * 25f) * 0.15f;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            var clip = AudioClip.Create("Footstep_" + surface, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 타격음: 짧게 걸러 낸 잡음(베이는 소리) + 음이 떨어지는 저음(퍽 하는 몸통 소리).
        //  - Critical: 더 밝은 잡음에 쇳소리 울림을 얹는다.
        //  - Kill: 더 낮고 길게 울리는 쿵 소리.
        private static AudioClip MakeHit(HitSound kind, int seed)
        {
            var rng = new System.Random(seed);
            float jitter = (float)rng.NextDouble();
            float length = kind == HitSound.Kill ? 0.32f : kind == HitSound.Critical ? 0.2f : 0.13f;
            float cutoff = kind == HitSound.Critical ? 0.7f : kind == HitSound.Kill ? 0.3f : 0.5f;
            float noiseDecay = kind == HitSound.Kill ? 20f : 45f;
            float bodyStart = (kind == HitSound.Kill ? 120f : 185f) + jitter * 25f;
            float bodyFall = kind == HitSound.Kill ? 220f : 650f;
            float bodyDecay = kind == HitSound.Kill ? 13f : 32f;
            float bodyGain = kind == HitSound.Kill ? 1f : 0.8f;

            int n = (int)(Rate * length);
            var data = new float[n];
            float lp = 0f, lp2 = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float attack = Mathf.Clamp01(t * 900f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * cutoff;
                lp2 += (lp - lp2) * cutoff;
                float slash = lp2 * Mathf.Exp(-t * noiseDecay) * 1.3f;

                float freq = Mathf.Max(45f, bodyStart - bodyFall * t);
                phase += 2f * Mathf.PI * freq / Rate;
                float body = Mathf.Sin(phase) * Mathf.Exp(-t * bodyDecay) * bodyGain;

                float sample = (slash + body) * attack;
                if (kind == HitSound.Critical)
                {
                    float ring = Mathf.Sin(2f * Mathf.PI * (1350f + jitter * 150f) * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 2080f * t);
                    sample += ring * Mathf.Exp(-t * 24f) * 0.22f * attack;
                }
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            var clip = AudioClip.Create("Hit_" + kind, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeAmbience(Ambience ambience)
        {
            const float length = 12f;
            int n = (int)(Rate * length);
            var data = new float[n];
            var rng = new System.Random((int)ambience * 1013 + 7);
            float brown = 0f, lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float phase = t / length * Mathf.PI * 2f; // 루프 끝과 처음이 이어지도록 주기를 길이에 맞춘다
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + white * 0.02f, -1f, 1f) * 0.998f;
                lp += (white - lp) * 0.08f;
                float s = 0f;
                switch (ambience)
                {
                    case Ambience.Wind:
                    case Ambience.Desert:
                    case Ambience.Heaven:
                    {
                        float gust = 0.55f + 0.45f * Mathf.Sin(phase * 2f) * Mathf.Sin(phase * 3f + 1f);
                        s = brown * 1.6f * gust;
                        if (ambience == Ambience.Desert) s += lp * 0.25f * gust;  // 모래가 쓸리는 쉭 소리
                        if (ambience == Ambience.Heaven) s *= 0.6f;
                        break;
                    }
                    case Ambience.Crimson:
                        s = brown * 1.2f * (0.6f + 0.4f * Mathf.Sin(phase * 2f));
                        s += Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.05f * (0.5f + 0.5f * Mathf.Sin(phase));
                        break;
                    case Ambience.Sea:
                    {
                        // 6초마다(12초에 2번) 밀려왔다 빠지는 파도.
                        float wave = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase * 2f - Mathf.PI / 2f), 2f);
                        s = (lp * 0.9f + brown * 0.8f) * (0.25f + 0.75f * wave);
                        break;
                    }
                    case Ambience.Forest:
                        s = brown * 0.7f * (0.7f + 0.3f * Mathf.Sin(phase * 3f));
                        break;
                    case Ambience.Cave:
                        s = brown * 0.5f;
                        break;
                }
                data[i] = s;
            }

            // 새소리(숲)·물방울(동굴/바다)·반짝임(천상)을 군데군데 얹는다.
            if (ambience == Ambience.Forest) AddEvents(data, rng, 7, AddChirp);
            if (ambience == Ambience.Cave || ambience == Ambience.Sea) AddEvents(data, rng, ambience == Ambience.Cave ? 9 : 4, AddDrip);
            if (ambience == Ambience.Heaven) AddEvents(data, rng, 6, AddChime);

            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create("Ambience_" + ambience, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeCue(Cue cue, int seed)
        {
            var rng = new System.Random(seed);
            float length = cue switch { Cue.Alert => 0.2f, Cue.Lost => 0.32f, Cue.Rustle => 0.28f, Cue.Splash => 0.3f, Cue.Flap => 0.36f, Cue.Soul => 0.45f, Cue.Gust => 1.8f, Cue.Ready => 0.35f, Cue.ReadyBig => 0.7f, Cue.Blip => 0.045f, _ => 0.34f };
            int n = (int)(Rate * length);
            var data = new float[n];
            float lp = 0f, lp2 = 0f, hp = 0f, phase = 0f;
            float jitter = (float)rng.NextDouble();
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sample = 0f;
                switch (cue)
                {
                    case Cue.Alert:
                    {
                        // 짧게 두 번 치솟는 "띵!": 두 번째 음이 더 높고 밝다.
                        bool second = t >= 0.07f;
                        float lt = second ? t - 0.07f : t;
                        float hz = (second ? 1480f : 1050f) + lt * 2200f;
                        phase += 2f * Mathf.PI * hz / Rate;
                        float tone = Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2f);
                        sample = tone * Mathf.Exp(-lt * (second ? 16f : 40f)) * Mathf.Clamp01(lt * 800f) * 0.5f;
                        break;
                    }
                    case Cue.Lost:
                    {
                        // 힘 빠지게 내려가는 "흐음?" 한 음.
                        float hz = 780f - t * 900f + Mathf.Sin(t * 40f) * 25f;
                        phase += 2f * Mathf.PI * hz / Rate;
                        sample = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * t / length) * 0.32f;
                        break;
                    }
                    case Cue.Rustle:
                    {
                        // 잎이 스치는 잔 잡음: 밝게 걸러 낸 잡음을 빠르게 떨리는 세기로.
                        lp += (noise - lp) * 0.55f;
                        hp = lp - lp2; lp2 += (lp - lp2) * 0.08f;
                        float flutter = 0.5f + 0.5f * Mathf.Sin(t * (70f + jitter * 30f)) * Mathf.Sin(t * 23f);
                        sample = hp * flutter * Mathf.Sin(Mathf.PI * t / length) * 0.9f;
                        break;
                    }
                    case Cue.Splash:
                    {
                        // 첨벙: 처음에 확 퍼지는 물 잡음 + 뒤따르는 작은 물방울 '똑' 두세 번.
                        lp += (noise - lp) * 0.4f;
                        lp2 += (lp - lp2) * 0.4f;
                        sample = lp2 * Mathf.Exp(-t * 14f) * Mathf.Clamp01(t * 500f) * 1.4f;
                        for (int k = 0; k < 3; k++)
                        {
                            float start = 0.06f + k * 0.07f + jitter * 0.02f;
                            if (t < start) continue;
                            float dt = t - start;
                            sample += Mathf.Sin(2f * Mathf.PI * (900f + k * 260f + 2400f * dt) * dt) * Mathf.Exp(-dt * 40f) * 0.18f;
                        }
                        break;
                    }
                    case Cue.Flap:
                    {
                        // 퍼덕퍼덕: 낮게 걸러 낸 잡음 덩어리 네 번, 점점 약하게.
                        lp += (noise - lp) * 0.22f;
                        lp2 += (lp - lp2) * 0.22f;
                        float beat = (t * 11f) % 1f;
                        float pulse = Mathf.Exp(-beat * 9f) * Mathf.Exp(-t * 3.5f);
                        sample = lp2 * pulse * 2.2f;
                        break;
                    }
                    case Cue.Soul:
                    {
                        // 영혼이 스며드는 소리: 맑은 두 음이 겹쳐 위로 미끄러지며 은은하게 사라진다.
                        float hz = 660f + t * 900f;
                        phase += 2f * Mathf.PI * hz / Rate;
                        float env = Mathf.Clamp01(t * 60f) * Mathf.Exp(-t * 7f);
                        sample = (Mathf.Sin(phase) + 0.5f * Mathf.Sin(phase * 1.5f) + 0.25f * Mathf.Sin(phase * 3f)) * env * 0.22f;
                        break;
                    }
                    case Cue.Gust:
                    {
                        // 돌풍: 낮게 걸러 낸 잡음이 부풀었다 잦아들고, 거르는 정도가 바뀌어 "휘이잉" 하고 지나간다.
                        float swell = Mathf.Sin(Mathf.PI * t / length);
                        float cutoff = 0.04f + 0.12f * swell;
                        lp += (noise - lp) * cutoff;
                        lp2 += (lp - lp2) * cutoff;
                        sample = lp2 * swell * swell * 4.5f;
                        break;
                    }
                    case Cue.Ready:
                    {
                        // 스킬 준비 완료 "칭": 높고 맑은 종소리 한 번(배음을 얹어 쇳소리처럼).
                        float env = Mathf.Clamp01(t * 400f) * Mathf.Exp(-t * 14f);
                        float f0 = 1760f;
                        sample = (Mathf.Sin(2f * Mathf.PI * f0 * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * f0 * 2.76f * t) + 0.2f * Mathf.Sin(2f * Mathf.PI * f0 * 5.4f * t)) * env * 0.22f;
                        break;
                    }
                    case Cue.ReadyBig:
                    {
                        // 궁극기 준비 완료: 낮은 울림 위로 두 음이 차례로 울리고 길게 남는다.
                        float low = Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 5f) * 0.25f;
                        float a = Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * Mathf.Exp(-t * 6f);
                        float bt = Mathf.Max(0f, t - 0.09f);
                        float b = t >= 0.09f ? (Mathf.Sin(2f * Mathf.PI * 1975.5f * bt) + 0.4f * Mathf.Sin(2f * Mathf.PI * 1975.5f * 2.76f * bt)) * Mathf.Exp(-bt * 5f) : 0f;
                        sample = (low + (a + b) * 0.2f) * Mathf.Clamp01(t * 300f);
                        break;
                    }
                    case Cue.Blip:
                    {
                        // 대화 타이핑 "톡": 아주 짧고 부드러운 음(음 높이는 PlayBlip이 말하는 사람마다 바꾼다).
                        float env = Mathf.Sin(Mathf.PI * t / length);
                        sample = (Mathf.Sin(2f * Mathf.PI * 520f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 1040f * t)) * env * env * 0.35f;
                        break;
                    }
                    case Cue.Chirp:
                    {
                        // 짹짹: 위로 휘는 짧은 음 세 번.
                        float slot = t / 0.1f;
                        int k = Mathf.FloorToInt(slot);
                        float lt = (slot - k) * 0.1f;
                        if (k < 3 && lt < 0.06f)
                        {
                            float hz = 3000f + jitter * 600f + k * 150f + 9000f * lt;
                            sample = Mathf.Sin(2f * Mathf.PI * hz * lt) * Mathf.Sin(Mathf.PI * lt / 0.06f) * 0.3f;
                        }
                        break;
                    }
                }
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            // 끝을 살짝 줄여 딸깍 소리가 나지 않게 한다.
            int tail = Mathf.Min(n, Rate / 100);
            for (int i = 0; i < tail; i++) data[n - 1 - i] *= (float)i / tail;
            var clip = AudioClip.Create("Cue_" + cue, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void AddEvents(float[] data, System.Random rng, int count, System.Action<float[], int, System.Random> add)
        {
            int margin = Rate; // 루프 이음매에서 끊기지 않게 끝 1초는 비운다
            for (int k = 0; k < count; k++) add(data, rng.Next(0, data.Length - margin), rng);
        }

        private static void AddChirp(float[] data, int start, System.Random rng)
        {
            int notes = 2 + rng.Next(3);
            float baseHz = 2600f + (float)rng.NextDouble() * 1400f;
            int offset = start;
            for (int k = 0; k < notes; k++)
            {
                int len = (int)(Rate * 0.07f);
                for (int i = 0; i < len && offset + i < data.Length; i++)
                {
                    float t = (float)i / Rate;
                    float hz = baseHz + 1800f * (t / 0.07f);
                    float env = Mathf.Sin(Mathf.PI * i / len);
                    data[offset + i] += Mathf.Sin(2f * Mathf.PI * hz * t) * env * 0.12f;
                }
                offset += (int)(Rate * 0.1f);
            }
        }

        private static void AddDrip(float[] data, int start, System.Random rng)
        {
            float hz = 1200f + (float)rng.NextDouble() * 900f;
            int len = (int)(Rate * 0.18f);
            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float t = (float)i / Rate;
                data[start + i] += Mathf.Sin(2f * Mathf.PI * (hz + 1500f * t) * t) * Mathf.Exp(-t * 30f) * 0.25f;
            }
        }

        private static void AddChime(float[] data, int start, System.Random rng)
        {
            float[] scale = { 1046.5f, 1174.7f, 1318.5f, 1568f, 1760f };
            float hz = scale[rng.Next(scale.Length)];
            int len = (int)(Rate * 1.2f);
            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float t = (float)i / Rate;
                data[start + i] += (Mathf.Sin(2f * Mathf.PI * hz * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * hz * t)) * Mathf.Exp(-t * 4f) * 0.06f;
            }
        }
    }
}
