using System.Collections.Generic;
using UnityEngine;
using Aethoria.Characters;

namespace Aethoria.Fx
{
    // 네크로시아의 움직임 연출(추가 그림 없음):
    //  - 방향 전환: 돌아서는 순간 가로로 살짝 찌그러졌다가 튕기듯 펴진다(스쿼시&스트레치).
    //  - 점프/착지/공중 점프: 발밑(또는 공중)에 먼지가 퍼진다.
    //  - 잔상: 대시 말고도 빠르게 움직이는 동안(넉백·스킬 이동 등) 반투명 잔상을 남긴다. 대시는 원래 잔상을 그대로 쓴다.
    //  - 발소리: 걷는 동안 맵 바닥 재질(Surface)에 맞는 발소리를 낸다.
    //  - 발자국: 모래(폐허)·물가(바다)에서는 걸음마다 발자국이 남았다가 사라지고, 물가에서는 물결이 퍼진다.
    //    숲·평야 풀밭에서는 걸음마다 풀잎이 살짝 차여 튀고, 착지하면 바스락 소리와 함께 풀잎이 흩어진다.
    // 크기 연출은 Visual 트랜스폼에 곱해서 얹는다. 애니메이터들이 매 프레임 Visual 크기를 정하므로(SkillFrameNormalizer),
    // 프레임 맨 처음에 원래 크기로 되돌리고 맨 마지막(LateUpdate)에 다시 곱한다.
    [DefaultExecutionOrder(-1000)]
    public class PlayerMotionFx : MonoBehaviour
    {
        public static Surface CurrentSurface = Surface.Grass;

        private const float SquashDuration = 0.16f;
        private const float StepInterval = 0.33f;     // 걷기 8프레임 한 바퀴(0.67초)에 두 걸음
        private const float GhostSpeed = 7f;          // 이보다 빠르면 잔상(평소 걷기 4)
        private const float GhostInterval = 0.05f;
        private const float GhostLife = 0.28f;
        private static readonly Color GhostColor = new Color(0.75f, 0.55f, 1f, 0.5f);

        private CharacterMovement2D movement;
        private CharacterSkillDash dash;
        private Transform visual;
        private SpriteRenderer visualRenderer;
        private Collider2D bodyCollider;

        private float lastFacing;
        private float squashTimer = -1f;
        private Vector3 restoreScale;
        private bool scaleApplied;

        private bool wasGrounded = true;
        private float airTime;
        private float minVerticalVelocity;
        private float stepTimer;
        private int stepCount;

        private const int MaxFootprints = 28;
        private readonly Queue<GameObject> footprints = new Queue<GameObject>();
        private Transform stageRoot;

        private Vector3 lastPosition;
        private float nextGhostTime;
        private readonly List<(SpriteRenderer sr, float born)> ghosts = new List<(SpriteRenderer, float)>();

        private void Awake()
        {
            movement = GetComponent<CharacterMovement2D>();
            dash = GetComponent<CharacterSkillDash>();
            bodyCollider = GetComponent<Collider2D>();
            visual = transform.Find("Visual");
            if (visual != null) visualRenderer = visual.GetComponent<SpriteRenderer>();
            lastFacing = movement != null ? movement.FacingDirection.x : 1f;
            lastPosition = transform.position;
            LootFx.Target = transform;
            // 물가 반사·방치 연출(둘 다 알아서 켜지고 꺼진다).
            if (visualRenderer != null) WaterReflection.Attach(gameObject, visualRenderer, bodyCollider);
            if (GetComponent<PlayerIdleFx>() == null) gameObject.AddComponent<PlayerIdleFx>();
        }

        private void OnEnable()
        {
            if (movement != null) movement.OnDoubleJump += HandleDoubleJump;
        }

        private void OnDisable()
        {
            if (movement != null) movement.OnDoubleJump -= HandleDoubleJump;
            RestoreScale();
            foreach (var g in ghosts) if (g.sr != null) Destroy(g.sr.gameObject);
            ghosts.Clear();
            foreach (var f in footprints) if (f != null) Destroy(f);
            footprints.Clear();
        }

        private Vector2 Feet => bodyCollider != null
            ? new Vector2(bodyCollider.bounds.center.x, bodyCollider.bounds.min.y)
            : (Vector2)transform.position;

        private int Order => visualRenderer != null ? visualRenderer.sortingOrder : 0;

        // 프레임 맨 처음: 지난 프레임에 곱해 둔 크기 연출을 걷어 내서 다른 스크립트가 원래 크기를 보게 한다.
        private void Update()
        {
            RestoreScale();
            if (movement == null) return;

            // 방향 전환
            float facing = movement.FacingDirection.x;
            if (Mathf.Sign(facing) != Mathf.Sign(lastFacing) && Mathf.Abs(facing) > 0.01f)
            {
                squashTimer = 0f;
                if (movement.IsGrounded) Dust(Feet, 4, 0.6f, 0.25f, 180f);
            }
            lastFacing = facing;

            // 점프/착지 먼지
            bool grounded = movement.IsGrounded;
            if (!grounded)
            {
                airTime += Time.deltaTime;
                minVerticalVelocity = Mathf.Min(minVerticalVelocity, movement.VerticalVelocity);
            }
            if (wasGrounded && !grounded && movement.VerticalVelocity > 1f)
            {
                Dust(Feet, 7, 1.4f, 0.35f, 180f);
            }
            else if (!wasGrounded && grounded && airTime > 0.18f)
            {
                float impact = Mathf.Clamp01(-minVerticalVelocity / 18f);
                Dust(Feet, 8 + Mathf.RoundToInt(impact * 8f), 1.6f + impact * 2f, 0.35f + impact * 0.25f, 180f);
                squashTimer = impact > 0.35f ? 0f : squashTimer;
                LandFx(impact);
                if (-minVerticalVelocity >= HeavyLandSpeed) HeavyLandFx();
            }
            if (grounded) { airTime = 0f; minVerticalVelocity = 0f; }
            wasGrounded = grounded;

            // 발소리
            if (grounded && movement.IsMoving && !movement.IsInputLocked)
            {
                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f)
                {
                    stepTimer = StepInterval;
                    ProceduralAudio.PlayFootstep(CurrentSurface);
                    StepFx();
                }
            }
            else
            {
                stepTimer = 0.08f; // 걷기 시작하자마자 첫 발소리
            }

            UpdateGhosts();
        }

        private void LateUpdate()
        {
            // 빠른 이동 잔상(대시는 자체 잔상이 있어서 뺀다)
            Vector3 position = transform.position;
            float speed = Time.deltaTime > 0f ? (position - lastPosition).magnitude / Time.deltaTime : 0f;
            lastPosition = position;
            bool dashing = dash != null && dash.IsDashing;
            if (!dashing && speed > GhostSpeed && speed < 60f && Time.time >= nextGhostTime && visualRenderer != null && visualRenderer.enabled)
            {
                nextGhostTime = Time.time + GhostInterval;
                SpawnGhost();
            }

            // 크기 연출 얹기
            if (visual == null || squashTimer < 0f) return;
            squashTimer += Time.deltaTime;
            float t = squashTimer / SquashDuration;
            if (t >= 1f) { squashTimer = -1f; return; }
            // 처음엔 납작(가로 0.72, 세로 1.1)했다가 살짝 넘치게 펴진 뒤(가로 1.06) 원래대로.
            float sx = t < 0.45f ? Mathf.Lerp(1f, 0.72f, Mathf.Sin(t / 0.45f * Mathf.PI * 0.5f))
                                 : Mathf.LerpUnclamped(0.72f, 1f, EaseOutBack((t - 0.45f) / 0.55f));
            float sy = 1f + (1f - sx) * 0.4f;
            restoreScale = visual.localScale;
            visual.localScale = new Vector3(restoreScale.x * sx, restoreScale.y * sy, restoreScale.z);
            scaleApplied = true;
        }

        private void RestoreScale()
        {
            if (!scaleApplied || visual == null) return;
            visual.localScale = restoreScale;
            scaleApplied = false;
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        private void HandleDoubleJump()
        {
            FxUtil.Burst(Feet, new FxUtil.BurstSpec
            {
                count = 10, lifeMin = 0.25f, lifeMax = 0.4f, speedMin = 1.5f, speedMax = 2.5f,
                sizeMin = 0.12f, sizeMax = 0.2f, sizeEnd = 0.3f, drag = 3f,
                colorA = new Color(0.8f, 0.6f, 1f, 0.9f), colorB = new Color(1f, 1f, 1f, 0.8f),
                texture = FxUtil.Sparkle, sortingOrder = Order + 1,
            });
            var ring = FxUtil.MakeSprite("JumpRing", FxUtil.RingSprite, Feet, new Color(0.8f, 0.65f, 1f, 0.8f), Order - 1);
            ring.gameObject.AddComponent<FadeScale>().Init(0.3f, new Vector3(0.4f, 0.15f, 1f), new Vector3(1.6f, 0.5f, 1f));
        }

        private const int FootprintOrder = -4; // 그림자와 같은 층: 발판·바닥 위, 캐릭터 아래

        private static bool OnGrassField =>
            CurrentSurface == Surface.Grass
            && (AmbientFx.CurrentPreset == AmbientPreset.Forest || AmbientFx.CurrentPreset == AmbientPreset.Plains);

        // 걸음마다: 모래·물가는 발자국(+물결), 풀밭은 풀잎 몇 가닥.
        private void StepFx()
        {
            stepCount++;
            float facing = Mathf.Sign(lastFacing == 0f ? 1f : lastFacing);
            Vector2 feet = Feet;
            if (CurrentSurface == Surface.Sand || CurrentSurface == Surface.Wet)
            {
                // 왼발·오른발을 번갈아 조금 앞뒤로(옆에서 보면 겹쳐 보이지 않게).
                bool left = (stepCount & 1) == 0;
                var at = feet + new Vector2(facing * (left ? 0.07f : -0.05f), left ? 0.012f : -0.008f);
                SpawnFootprint(at, facing);
                if (CurrentSurface == Surface.Wet) Ripple(at, 0.5f);
            }
            else if (OnGrassField)
            {
                GrassKick(feet, facing, 2 + (stepCount % 2), 1f);
            }
        }

        // 높은 곳에서 떨어진 묵직한 착지(2026-12-08): 일반 점프(낙하 속도 약 11)·2단 점프(약 16)로는 나오지 않고,
        // 절벽 같은 높은 곳에서 떨어졌을 때만 화면이 짧게 흔들리고 발밑 양옆으로 흙먼지가 낮게 뿜어진다.
        private const float HeavyLandSpeed = 17f;

        private void HeavyLandFx()
        {
            if (movement.IsInputLocked) return; // 연출 중 강제 이동은 빼고
            var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (cam != null) cam.Shake(0.16f, 0.08f);
            Vector2 feet = Feet;
            foreach (float side in new[] { 0f, 180f })
            {
                FxUtil.Burst(feet + new Vector2(0f, 0.04f), new FxUtil.BurstSpec
                {
                    count = 7, lifeMin = 0.4f, lifeMax = 0.7f, speedMin = 2.5f, speedMax = 4.5f,
                    sizeMin = 0.25f, sizeMax = 0.45f, sizeEnd = 2.2f, gravity = -0.03f, drag = 5f,
                    arcStart = side - 8f, arc = 16f, radius = 0.1f,
                    colorA = DustColor(0.6f), colorB = DustColor(0.4f),
                    texture = FxUtil.SoftCircle, sortingOrder = Order + 1,
                });
            }
        }

        private void LandFx(float impact)
        {
            Vector2 feet = Feet;
            if (CurrentSurface == Surface.Wet)
            {
                ProceduralAudio.PlayCue(Cue.Splash, 0.6f + impact * 0.6f);
                Ripple(feet, 0.8f + impact * 0.6f);
                FxUtil.Burst(feet + new Vector2(0f, 0.05f), new FxUtil.BurstSpec
                {
                    count = 8 + Mathf.RoundToInt(impact * 10f), lifeMin = 0.3f, lifeMax = 0.55f,
                    speedMin = 2f, speedMax = 3.5f + impact * 2.5f, sizeMin = 0.05f, sizeMax = 0.1f, sizeEnd = 0.6f,
                    gravity = 1.2f, arcStart = 35f, arc = 110f, radius = 0.12f,
                    colorA = new Color(0.8f, 0.93f, 1f, 0.9f), colorB = new Color(1f, 1f, 1f, 0.75f),
                    texture = FxUtil.SoftCircle, sortingOrder = Order + 1,
                });
                SpawnFootprint(feet + new Vector2(-0.06f, 0f), 1f);
                SpawnFootprint(feet + new Vector2(0.06f, 0.01f), 1f);
            }
            else if (CurrentSurface == Surface.Sand)
            {
                SpawnFootprint(feet + new Vector2(-0.07f, 0f), 1f);
                SpawnFootprint(feet + new Vector2(0.07f, 0.01f), 1f);
            }
            else if (OnGrassField)
            {
                ProceduralAudio.PlayCue(Cue.Rustle, 0.5f + impact * 0.5f);
                GrassKick(feet, 1f, 5 + Mathf.RoundToInt(impact * 6f), 1.3f + impact);
            }
        }

        private void SpawnFootprint(Vector2 at, float facing)
        {
            bool wet = CurrentSurface == Surface.Wet;
            var color = wet ? new Color(0.22f, 0.33f, 0.45f, 0.42f) : new Color(0.42f, 0.3f, 0.17f, 0.5f);
            // 맵(StageRoot)에 붙여 두어 방을 옮기면 맵과 함께 사라지게 한다.
            if (stageRoot == null) { var root = GameObject.Find("StageRoot"); stageRoot = root != null ? root.transform : null; }
            var sr = FxUtil.MakeSprite("Footprint", FxUtil.FootprintSprite, at, color, FootprintOrder, stageRoot);
            sr.transform.position = at;
            sr.flipX = facing < 0f;
            var print = sr.gameObject.AddComponent<FootprintFade>();
            // 물가 발자국은 물이 금방 메워서 빨리 사라진다.
            print.Init(wet ? 1.4f : 3f, wet ? 1.2f : 1.8f);
            footprints.Enqueue(sr.gameObject);
            while (footprints.Count > MaxFootprints)
            {
                var old = footprints.Dequeue();
                if (old != null) Destroy(old);
            }
            // 이미 사라진 것들은 앞에서부터 걷어 낸다.
            while (footprints.Count > 0 && footprints.Peek() == null) footprints.Dequeue();
        }

        // 납작한 고리가 옆으로 퍼지는 물결(옆에서 본 수면).
        private void Ripple(Vector2 at, float size)
        {
            var ring = FxUtil.MakeSprite("Ripple", FxUtil.RingSprite, at + new Vector2(0f, 0.02f), new Color(0.82f, 0.95f, 1f, 0.6f), FootprintOrder + 1);
            ring.gameObject.AddComponent<FadeScale>().Init(0.55f, new Vector3(0.25f * size, 0.06f * size, 1f), new Vector3(1.1f * size, 0.22f * size, 1f));
        }

        // 발에 차인 풀잎이 걸어가는 반대쪽 위로 살짝 튀었다가 떨어진다.
        private void GrassKick(Vector2 at, float facing, int count, float strength)
        {
            bool night = AmbientFx.CurrentPreset == AmbientPreset.Forest;
            var a = night ? new Color(0.32f, 0.52f, 0.38f, 0.95f) : new Color(0.45f, 0.75f, 0.3f, 0.95f);
            var b = night ? new Color(0.48f, 0.64f, 0.36f, 0.9f) : new Color(0.72f, 0.86f, 0.36f, 0.9f);
            FxUtil.Burst(at + new Vector2(-facing * 0.1f, 0.06f), new FxUtil.BurstSpec
            {
                count = count, lifeMin = 0.45f, lifeMax = 0.8f, speedMin = 0.9f * strength, speedMax = 1.8f * strength,
                sizeMin = 0.07f, sizeMax = 0.12f, sizeEnd = 0.7f, gravity = 0.45f, drag = 1.5f,
                arcStart = facing > 0f ? 95f : 25f, arc = 60f, radius = 0.08f,
                colorA = a, colorB = b, texture = FxUtil.Blade, sortingOrder = Order + 1,
            });
        }

        private void Dust(Vector2 at, int count, float speed, float size, float arc)
        {
            FxUtil.Burst(at + new Vector2(0f, 0.05f), new FxUtil.BurstSpec
            {
                count = count, lifeMin = 0.35f, lifeMax = 0.6f, speedMin = speed * 0.5f, speedMax = speed,
                sizeMin = size * 0.6f, sizeMax = size, sizeEnd = 1.8f, gravity = -0.05f, drag = 4f,
                arcStart = 0f, arc = arc, radius = 0.15f,
                colorA = DustColor(0.55f), colorB = DustColor(0.35f),
                texture = FxUtil.SoftCircle, sortingOrder = Order + 1,
            });
        }

        private static Color DustColor(float alpha)
        {
            Color c = CurrentSurface switch
            {
                Surface.Sand => new Color(0.86f, 0.74f, 0.52f),
                Surface.Wet => new Color(0.75f, 0.88f, 1f),
                Surface.Stone => new Color(0.72f, 0.7f, 0.74f),
                Surface.Wood => new Color(0.7f, 0.6f, 0.5f),
                _ => new Color(0.78f, 0.76f, 0.66f),
            };
            c.a = alpha;
            return c;
        }

        private void SpawnGhost()
        {
            var go = new GameObject("MotionGhost");
            go.transform.SetPositionAndRotation(visual.position, visual.rotation);
            go.transform.localScale = visual.lossyScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = visualRenderer.sprite;
            sr.flipX = visualRenderer.flipX;
            sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            sr.sortingLayerID = visualRenderer.sortingLayerID;
            sr.sortingOrder = visualRenderer.sortingOrder - 1;
            sr.color = GhostColor;
            ghosts.Add((sr, Time.time));
        }

        private void UpdateGhosts()
        {
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var (sr, born) = ghosts[i];
                float age = Time.time - born;
                if (sr == null || age >= GhostLife)
                {
                    if (sr != null) Destroy(sr.gameObject);
                    ghosts.RemoveAt(i);
                    continue;
                }
                var c = GhostColor;
                c.a *= 1f - age / GhostLife;
                sr.color = c;
            }
        }
    }

    // 발자국: 잠깐 그대로 남았다가 서서히 옅어지며 사라진다.
    public class FootprintFade : MonoBehaviour
    {
        private float hold, fade, age;
        private SpriteRenderer sr;
        private Color baseColor;

        public void Init(float holdSeconds, float fadeSeconds)
        {
            hold = holdSeconds;
            fade = Mathf.Max(0.05f, fadeSeconds);
            sr = GetComponent<SpriteRenderer>();
            baseColor = sr.color;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age < hold) return;
            float t = (age - hold) / fade;
            if (t >= 1f) { Destroy(gameObject); return; }
            var c = baseColor;
            c.a *= 1f - t;
            sr.color = c;
        }
    }

    // 정해진 시간 동안 커지며(또는 작아지며) 사라지는 한 장짜리 이펙트.
    public class FadeScale : MonoBehaviour
    {
        private float life, age;
        private Vector3 from, to;
        private SpriteRenderer sr;
        private Color baseColor;
        private bool unscaled;

        public void Init(float duration, Vector3 startScale, Vector3 endScale, bool useUnscaledTime = false)
        {
            life = duration;
            from = startScale;
            to = endScale;
            unscaled = useUnscaledTime;
            sr = GetComponent<SpriteRenderer>();
            baseColor = sr != null ? sr.color : Color.white;
            transform.localScale = from;
        }

        private void Update()
        {
            age += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(age / Mathf.Max(0.01f, life));
            transform.localScale = Vector3.Lerp(from, to, 1f - (1f - t) * (1f - t));
            if (sr != null) { var c = baseColor; c.a *= 1f - t; sr.color = c; }
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
