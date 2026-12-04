using UnityEngine;

namespace Aethoria.Fx
{
    // 영혼 흡수: 일반 몬스터가 쓰러지면 몸에서 작은 영혼 빛 몇 개가 빠져나와 잠깐 떠올랐다가,
    // 휘어지며 네크로시아에게 빨려 들어온다. 닿는 순간 작게 반짝이고 맑은 소리가 난다.
    // 꼬리는 TrailRenderer, 빛은 코드로 만든 부드러운 원(조명 영향 없는 재질)이라 어느 맵에서나 같은 색으로 보인다.
    public class SoulWispFx : MonoBehaviour
    {
        private const float RiseTime = 0.38f;   // 처음 떠오르는 시간
        private const float MaxLife = 2.6f;     // 그래도 못 닿으면 이 시간에 그냥 닿은 것으로 친다
        private const float MaxSpeed = 15f;
        private const int SortingOrder = 6;     // 캐릭터(1)·몬스터 위

        private static readonly Color CoreColor = new Color(0.92f, 0.85f, 1f, 1f);
        private static readonly Color GlowColor = new Color(0.62f, 0.4f, 1f, 0.75f);
        private static float lastArriveSound = -10f;

        private Transform target;
        private Vector2 velocity;
        private float age;
        private float wobbleSeed;
        private SpriteRenderer glow;

        // from: 몬스터 몸 가운데, size: 몸 높이(큰 몬스터일수록 영혼을 더 많이 낸다).
        public static void Spawn(Vector2 from, float size, Transform target)
        {
            if (target == null) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(2f + size * 1.2f), 3, 6);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("SoulWisp");
                go.transform.position = from + Random.insideUnitCircle * 0.25f * Mathf.Max(1f, size * 0.5f);
                var wisp = go.AddComponent<SoulWispFx>();
                // 위쪽 부채꼴로 흩어지며 떠오른다.
                float angle = Random.Range(40f, 140f) * Mathf.Deg2Rad;
                wisp.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(1.8f, 3.2f);
                wisp.target = target;
                wisp.wobbleSeed = Random.value * 10f;
                wisp.age = -i * 0.05f; // 한꺼번에가 아니라 줄줄이
                wisp.Build();
            }
        }

        private void Build()
        {
            glow = FxUtil.MakeSprite("Glow", FxUtil.SoftCircleSprite, transform.position, GlowColor, SortingOrder, transform);
            glow.transform.localScale = Vector3.one * 0.5f;
            var core = FxUtil.MakeSprite("Core", FxUtil.SoftCircleSprite, transform.position, CoreColor, SortingOrder + 1, transform);
            core.transform.localScale = Vector3.one * 0.18f;

            var trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = FxUtil.MaterialFor(FxUtil.SoftCircle);
            trail.time = 0.22f;
            trail.minVertexDistance = 0.03f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.14f), new Keyframe(1f, 0f));
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(CoreColor, 0f), new GradientColorKey(GlowColor, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.sortingOrder = SortingOrder;
            trail.emitting = age >= 0f;
        }

        private void Update()
        {
            if (target == null) { Destroy(gameObject); return; }
            float dt = Time.deltaTime;
            age += dt;
            if (age < 0f) return;
            var trail = GetComponent<TrailRenderer>();
            if (trail != null && !trail.emitting) trail.emitting = true;

            Vector2 pos = transform.position;
            Vector2 aim = (Vector2)target.position + new Vector2(0f, 0.9f); // 가슴께
            if (age < RiseTime)
            {
                // 떠오르며 느려진다(잠깐 머뭇거리는 느낌).
                velocity *= Mathf.Exp(-dt * 4f);
                velocity.y += dt * 0.6f;
            }
            else
            {
                // 목표 쪽으로 점점 세게 끌려간다. 옆으로 살짝 흔들려 곧게 날아가지 않는다.
                float pull = 30f + (age - RiseTime) * 60f;
                Vector2 toAim = aim - pos;
                Vector2 side = new Vector2(-toAim.y, toAim.x).normalized;
                velocity += (toAim.normalized * pull + side * Mathf.Sin((age + wobbleSeed) * 9f) * 6f) * dt;
                float maxSpeed = Mathf.Min(MaxSpeed, 4f + (age - RiseTime) * 22f);
                if (velocity.magnitude > maxSpeed) velocity = velocity.normalized * maxSpeed;
                if (toAim.sqrMagnitude < 0.09f || age > MaxLife) { Arrive(aim); return; }
            }
            transform.position = pos + velocity * dt;

            // 은은하게 깜빡인다.
            float pulse = 0.85f + 0.15f * Mathf.Sin((age + wobbleSeed) * 18f);
            glow.transform.localScale = Vector3.one * 0.5f * pulse;
        }

        private void Arrive(Vector2 at)
        {
            FxUtil.Burst(at, new FxUtil.BurstSpec
            {
                count = 5, lifeMin = 0.18f, lifeMax = 0.3f, speedMin = 0.8f, speedMax = 1.6f,
                sizeMin = 0.06f, sizeMax = 0.12f, sizeEnd = 0.3f, drag = 3f,
                colorA = CoreColor, colorB = GlowColor, texture = FxUtil.Sparkle, sortingOrder = SortingOrder + 1,
            });
            // 영혼 여러 개가 연달아 닿아도 소리는 한 번만.
            if (Time.time - lastArriveSound > 0.25f)
            {
                lastArriveSound = Time.time;
                ProceduralAudio.PlayCue(Cue.Soul, 0.7f);
            }
            // 꼬리는 잠깐 남겨 자연스럽게 사라지게 하고, 빛 덩어리만 먼저 끈다.
            enabled = false;
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>()) sr.enabled = false;
            var trail = GetComponent<TrailRenderer>();
            if (trail != null) trail.emitting = false;
            Destroy(gameObject, 0.3f);
        }
    }
}
