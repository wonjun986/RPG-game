using UnityEngine;

namespace Aethoria.Fx
{
    public enum AmbientPreset { None, Forest, Village, Plains, Desert, Sea, Heaven, Crimson, Indoor }

    // 맵 분위기에 맞는 떠다니는 입자(먼지·반딧불·꽃잎·모래·물방울·빛 알갱이)와 배경 앰비언스, 발소리 재질을 정한다.
    // 메인 카메라에 붙어 화면을 따라다니지만 입자는 월드 공간에 남아서, 카메라가 움직이면 자연스럽게 지나간다.
    public class AmbientFx : MonoBehaviour
    {
        private static AmbientFx instance;
        private ParticleSystem primary;
        private ParticleSystem secondary;
        private AmbientPreset current = (AmbientPreset)(-1);

        // 지금 맵의 분위기(풀잎·새·발자국 연출이 어느 맵인지 볼 때 쓴다).
        public static AmbientPreset CurrentPreset { get; private set; } = AmbientPreset.None;

        public static void Apply(AmbientPreset preset)
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (instance == null)
            {
                instance = cam.GetComponent<AmbientFx>();
                if (instance == null) instance = cam.gameObject.AddComponent<AmbientFx>();
            }
            instance.SetPreset(preset);
        }

        private void SetPreset(AmbientPreset preset)
        {
            CurrentPreset = preset;
            PlayerMotionFx.CurrentSurface = SurfaceFor(preset);
            // 밤의 어둠의 숲에서는 네크로시아 주변만 은은하게 밝힌다.
            PlayerLantern.Set(preset == AmbientPreset.Forest);
            ProceduralAudio.SetAmbience(AmbienceFor(preset));
            if (preset == current) return;
            current = preset;
            gustTimer = Random.Range(6f, 12f);
            gustAge = -1f;

            if (primary != null) Destroy(primary.gameObject);
            if (secondary != null) Destroy(secondary.gameObject);
            primary = secondary = null;

            switch (preset)
            {
                case AmbientPreset.Forest:
                    primary = Make("Fireflies", FxUtil.SoftCircle, 5f, 4f, 7f, 0.08f, 0.16f, new Color(0.75f, 1f, 0.45f), new Color(1f, 0.95f, 0.5f), 0.25f, 0f, true);
                    secondary = Make("Dust", FxUtil.SoftCircle, 6f, 6f, 9f, 0.03f, 0.06f, new Color(1f, 1f, 0.9f, 0.5f), new Color(1f, 1f, 1f, 0.3f), 0.15f, -0.01f, false);
                    break;
                case AmbientPreset.Village:
                    primary = Make("Petals", FxUtil.Gem, 4f, 6f, 9f, 0.08f, 0.13f, new Color(1f, 0.75f, 0.85f, 0.9f), new Color(1f, 0.9f, 0.95f, 0.8f), 0.6f, 0.03f, false, drift: 0.6f, spin: true);
                    secondary = Make("Fireflies", FxUtil.SoftCircle, 2.5f, 4f, 7f, 0.07f, 0.13f, new Color(1f, 0.9f, 0.55f), new Color(1f, 1f, 0.75f), 0.25f, 0f, true);
                    break;
                case AmbientPreset.Plains:
                    primary = Make("Pollen", FxUtil.SoftCircle, 7f, 6f, 10f, 0.04f, 0.08f, new Color(1f, 1f, 0.8f, 0.7f), new Color(1f, 1f, 1f, 0.5f), 0.4f, -0.01f, false, drift: 0.5f);
                    break;
                case AmbientPreset.Desert:
                    primary = Make("Sand", FxUtil.SoftCircle, 14f, 2.5f, 4f, 0.03f, 0.07f, new Color(0.95f, 0.8f, 0.55f, 0.75f), new Color(0.85f, 0.7f, 0.45f, 0.5f), 0.4f, 0.02f, false, drift: -2.2f);
                    break;
                case AmbientPreset.Sea:
                    primary = Make("Bubbles", FxUtil.Ring, 5f, 4f, 7f, 0.08f, 0.2f, new Color(0.75f, 0.95f, 1f, 0.8f), new Color(1f, 1f, 1f, 0.6f), 0.3f, -0.08f, false);
                    secondary = Make("Glints", FxUtil.Sparkle, 3f, 1.5f, 2.5f, 0.08f, 0.16f, new Color(0.7f, 0.95f, 1f), Color.white, 0.1f, 0f, true);
                    break;
                case AmbientPreset.Heaven:
                    primary = Make("Motes", FxUtil.Sparkle, 6f, 4f, 7f, 0.08f, 0.18f, new Color(1f, 0.95f, 0.75f), Color.white, 0.25f, -0.03f, true);
                    secondary = Make("Feathers", FxUtil.Gem, 1.5f, 7f, 10f, 0.1f, 0.15f, new Color(1f, 1f, 1f, 0.85f), new Color(1f, 0.97f, 0.9f, 0.7f), 0.4f, 0.02f, false, drift: 0.3f, spin: true);
                    break;
                case AmbientPreset.Crimson:
                    primary = Make("Embers", FxUtil.SoftCircle, 8f, 3f, 5f, 0.05f, 0.1f, new Color(1f, 0.3f, 0.2f), new Color(1f, 0.6f, 0.3f), 0.35f, -0.06f, true);
                    secondary = Make("Petals", FxUtil.Gem, 2.5f, 5f, 8f, 0.08f, 0.13f, new Color(0.75f, 0.05f, 0.12f, 0.9f), new Color(0.5f, 0.02f, 0.08f, 0.8f), 0.5f, 0.03f, false, drift: -0.4f, spin: true);
                    break;
                case AmbientPreset.Indoor:
                    primary = Make("Dust", FxUtil.SoftCircle, 5f, 7f, 10f, 0.03f, 0.06f, new Color(1f, 0.95f, 0.85f, 0.55f), new Color(1f, 1f, 1f, 0.35f), 0.12f, -0.005f, false);
                    break;
            }
        }

        private static Surface SurfaceFor(AmbientPreset p) => p switch
        {
            AmbientPreset.Desert => Surface.Sand,
            AmbientPreset.Sea => Surface.Wet,
            AmbientPreset.Heaven or AmbientPreset.Crimson => Surface.Stone,
            AmbientPreset.Indoor => Surface.Wood,
            _ => Surface.Grass,
        };

        private static Ambience AmbienceFor(AmbientPreset p) => p switch
        {
            AmbientPreset.Forest => Ambience.Forest,
            AmbientPreset.Village => Ambience.Forest,
            AmbientPreset.Plains => Ambience.Wind,
            AmbientPreset.Desert => Ambience.Desert,
            AmbientPreset.Sea => Ambience.Sea,
            AmbientPreset.Heaven => Ambience.Heaven,
            AmbientPreset.Crimson => Ambience.Crimson,
            _ => Ambience.None,
        };

        // ---- 돌풍(평야·폐허) ----
        // 가끔 바람이 훅 불어온다: 바람 소리가 부풀었다 잦아들고, 화면을 가로지르는 바람 줄기와 풀잎(폐허는 모래)이 날리며,
        // 떠다니던 입자들도 바람 쪽으로 쏠렸다가 돌아온다.
        private const float GustDuration = 1.8f;
        private float gustTimer = 10f;
        private float gustAge = -1f;
        private float gustDir = 1f;

        private bool GustMap => current == AmbientPreset.Plains || current == AmbientPreset.Desert;

        private void Update()
        {
            if (!GustMap) return;
            if (gustAge >= 0f)
            {
                gustAge += Time.deltaTime;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(gustAge / GustDuration));
                PushAmbient(primary, gustDir * 7f * env);
                PushAmbient(secondary, gustDir * 7f * env);
                if (gustAge >= GustDuration)
                {
                    gustAge = -1f;
                    PushAmbient(primary, 0f);
                    PushAmbient(secondary, 0f);
                }
                return;
            }
            gustTimer -= Time.deltaTime;
            if (gustTimer > 0f) return;
            gustTimer = Random.Range(14f, 26f);
            StartGust();
        }

        private static void PushAmbient(ParticleSystem ps, float force)
        {
            if (ps == null) return;
            var f = ps.forceOverLifetime;
            f.enabled = Mathf.Abs(force) > 0.001f;
            f.space = ParticleSystemSimulationSpace.World;
            f.x = new ParticleSystem.MinMaxCurve(force);
            f.y = new ParticleSystem.MinMaxCurve(0f);
            f.z = new ParticleSystem.MinMaxCurve(0f);
        }

        private void StartGust()
        {
            var cam = GetComponent<Camera>();
            if (cam == null) return;
            bool desert = current == AmbientPreset.Desert;
            // 폐허는 늘 왼쪽으로 부는 모래바람(떠다니는 모래와 같은 쪽), 평야는 아무 쪽이나.
            gustDir = desert ? -1f : (Random.value < 0.5f ? -1f : 1f);
            gustAge = 0f;
            ProceduralAudio.PlayCue(Cue.Gust, 0.9f);

            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector3 center = cam.transform.position;
            center.z = 0f;
            // 바람이 불어오는 쪽 화면 바깥에서 시작한다.
            var origin = center + new Vector3(-gustDir * (halfW + 1.5f), 0f, 0f);

            // 바람 줄기: 길게 늘어난 옅은 선이 화면을 빠르게 가로지른다.
            var streaks = MakeGustParticles("GustStreaks", origin, halfH, FxUtil.SoftCircle, 16,
                new Color(1f, 1f, 1f, desert ? 0.22f : 0.28f), new Color(1f, 1f, 1f, 0.12f),
                0.05f, 0.09f, 16f, 22f, 0.9f, 1.3f);
            var streakRenderer = streaks.GetComponent<ParticleSystemRenderer>();
            streakRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            streakRenderer.velocityScale = 0.12f;
            streakRenderer.lengthScale = 2f;

            // 풀잎(폐허는 모래 알갱이): 바람에 실려 빙글빙글 돌며 날아간다.
            var bits = desert
                ? MakeGustParticles("GustSand", origin, halfH, FxUtil.SoftCircle, 40,
                    new Color(0.95f, 0.8f, 0.55f, 0.85f), new Color(0.85f, 0.68f, 0.42f, 0.6f), 0.04f, 0.08f, 9f, 14f, 1.4f, 2f)
                : MakeGustParticles("GustLeaves", origin, halfH, FxUtil.Blade, 18,
                    new Color(0.45f, 0.75f, 0.3f, 0.95f), new Color(0.75f, 0.86f, 0.36f, 0.9f), 0.08f, 0.14f, 7f, 11f, 1.6f, 2.3f);
            var rot = bits.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var noise = bits.noise;
            noise.enabled = true;
            noise.strength = 1.2f;
            noise.frequency = 0.6f;
        }

        private ParticleSystem MakeGustParticles(string name, Vector3 origin, float halfH, Texture2D texture, int count,
            Color a, Color b, float sizeMin, float sizeMax, float speedMin, float speedMax, float lifeMin, float lifeMax)
        {
            var go = new GameObject(name);
            go.transform.position = origin;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.duration = 0.9f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.maxParticles = count;

            // 화면 높이 전체에 걸쳐, 0.9초 동안 나눠서 뿜는다(한 줄로 몰려 오지 않게).
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)(count / 3)),
                new ParticleSystem.Burst(0.3f, (short)(count / 3)),
                new ParticleSystem.Burst(0.6f, (short)(count - 2 * (count / 3))),
            });
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.5f, halfH * 1.8f, 0.1f);
            // 상자 모양은 +z로 뿜으므로 바람 쪽(+x 또는 -x)을 보게 돌린다.
            shape.rotation = new Vector3(0f, gustDir > 0f ? 90f : -90f, 0f);

            FxUtil.ApplyFadeAndSize(ps, 1f, fadeInEnd: 0.15f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FxUtil.MaterialFor(texture);
            renderer.sortingOrder = 20;
            ps.Play();
            return ps;
        }

        // rate: 초당 개수, life: 수명, size: 크기, speed: 무작위 떠다님 세기, gravity: 양수면 떨어지고 음수면 떠오른다,
        // twinkle: 반딧불처럼 서서히 켜졌다 꺼짐, drift: 바람(가로 속도), spin: 꽃잎처럼 돈다.
        private ParticleSystem Make(string name, Texture2D texture, float rate, float lifeMin, float lifeMax, float sizeMin, float sizeMax,
            Color colorA, Color colorB, float speed, float gravity, bool twinkle, float drift = 0f, bool spin = false)
        {
            var cam = GetComponent<Camera>();
            float halfH = cam != null && cam.orthographic ? cam.orthographicSize : 5f;
            float halfW = halfH * (cam != null ? cam.aspect : 1.78f);

            var go = new GameObject("Ambient_" + name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -transform.position.z); // 월드 z = 0
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            main.prewarm = true;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            // 화면보다 넓게 뿌려서 카메라가 옆으로 가도 빈 곳이 없게 한다(바람이 불면 바람 반대쪽으로 더 넓게).
            shape.scale = new Vector3(halfW * 2f + 4f + Mathf.Abs(drift) * 4f, halfH * 2f + 1f, 0.1f);
            shape.position = new Vector3(-drift * 2f, 0f, 0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = speed * 0.8f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;

            if (Mathf.Abs(drift) > 0.001f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(drift * 0.7f, drift * 1.3f);
                vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            }

            if (spin)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
            }

            FxUtil.ApplyFadeAndSize(ps, 1f, fadeInEnd: 0.2f);
            if (twinkle)
            {
                var col = ps.colorOverLifetime;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.2f, 0.45f),
                            new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FxUtil.MaterialFor(texture);
            renderer.sortingOrder = 20; // 캐릭터 앞쪽을 지나간다(UI 아래)

            ps.Play();
            return ps;
        }
    }
}
