using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Save;
using Aethoria.Monsters;
using Aethoria.Bootstrap;
using Aethoria.Fx;

namespace Aethoria.Characters
{
    // E = 사슬 결계. 네크로시아가 낫을 바닥에 내리꽂으면 발밑을 중심으로 넓은 결계(바닥 문양)가 펼쳐지고,
    // 결계 안의 적들에게 바닥에서 사슬이 솟아 휘감겨 bindDuration 동안 묶인다. 묶여 있는 동안 사슬이 조이며 약하게 연타하고,
    // 결계가 남아 있는 동안 새로 들어온 적도 붙잡힌다. 시간이 다 되면 사슬이 한꺼번에 조여들며 터진다(큰 피해·끊어 멈춤).
    //  - 낫을 꽂는 동작이 끝나면 바로 움직일 수 있다. 결계는 그 자리에 남아 혼자 돌아가므로, 묶인 적을 마음껏 때릴 수 있다.
    //  - 꽂는 동작 동안(꽂고 거두기 전까지)은 무적이다.
    // 피해(기본 공격 1타 = 1배): 조임 8타 × 0.15배 + 폭발 2.8배 ≈ 4.0배.
    // 그림: 네크로시아 Art/Necrosia/ESeal(12장), 바닥 문양 Art/Effects/ESealCircle, 사슬 Art/Effects/ESealChain,
    // 폭발 Art/Effects/ESealBurst. 아직 없는 그림은 예전 앉는 동작(ESkill)·알리아스의 마법진/사슬 그림으로 대신한다.
    [RequireComponent(typeof(Character))]
    [RequireComponent(typeof(CharacterMovement2D))]
    [RequireComponent(typeof(Rigidbody2D))]
    public class CharacterSkillE : MonoBehaviour, ISkillCooldownReset
    {
        [SerializeField] private float manaCost = 65f;
        [SerializeField] private float cooldown = 15f;

        [Header("결계")]
        [SerializeField] private float radius = 3.2f;          // 발밑 중심에서 좌우로
        [SerializeField] private float reachBelow = 1.0f;      // 결계 높이(발밑 아래·위)
        [SerializeField] private float reachAbove = 2.6f;
        [SerializeField] private float bindDuration = 2.0f;
        [SerializeField] private float tickInterval = 0.25f;   // 2초 동안 8타
        [SerializeField] private float tickDamage = 0.15f;
        [SerializeField] private float burstDamage = 2.8f;
        [SerializeField] private float burstHitStop = 0.08f;

        [Header("그림")]
        [SerializeField] private string circlePath = "Art/Effects/ESealCircle";
        [SerializeField] private string chainPath = "Art/Effects/ESealChain";
        [SerializeField] private string burstPath = "Art/Effects/ESealBurst";
        [SerializeField] private int circleLoopFrom = 4;   // 1~4 펼쳐짐, 5~8 반복
        [SerializeField] private int chainLoopFrom = 5;    // 1~5 솟아 휘감음, 6~8 조인 채 반복
        [SerializeField] private float effectFrameTime = 0.06f;
        [SerializeField] private float chainHeightScale = 1.3f; // 사슬 키 = 몬스터 몸 키 x 이 값
        [SerializeField] private float circleSquash = 0.75f;    // 바닥 문양을 조금 눌러 바닥에 누운 느낌을 더한다
        [SerializeField] private float burstHeightScale = 1.4f; // 폭발 키 = 몬스터 몸 키 x 이 값

        [Header("임시 그림 (새 그림이 없을 때)")]
        [SerializeField] private string seatingFramesPath = "Art/Necrosia/ESkill";
        [SerializeField] private float seatingFrameDuration = 0.07f;
        [SerializeField] private float standUpFrameDuration = 0.05f;
        private const string FallbackCirclePath = "Art/Effects/AliasMagicCircle"; // 정면 원이라 납작하게 눌러 바닥에 깐다
        private const string FallbackChainPath = "Art/Effects/AliasChainBind";

        private Character character;
        private CharacterMovement2D movement;
        private Rigidbody2D body;
        private ESealSpriteAnimator sealMotion;
        private SpriteRenderer visualRenderer;
        private WalkSpriteAnimator walkAnimator;
        private JumpSpriteAnimator jumpAnimator;
        private Sprite[] seatingFrames;
        private Sprite[] circleFrames, chainFrames, burstFrames;
        private bool circleIsFallback, chainIsFallback;

        private float cooldownRemaining;
        private bool isBusy;

        // 묶인 적과 그 몸에 감긴 사슬. 스킬이 끊겨도(오브젝트 비활성 등) 풀어 준다.
        private readonly Dictionary<Monster, IntroLoopEffect> bound = new Dictionary<Monster, IntroLoopEffect>();

        public float CooldownRemaining => cooldownRemaining;
        public float Cooldown => cooldown;
        public float ManaCost => manaCost;

        public void ResetCooldown() => cooldownRemaining = 0f;

        private void Awake()
        {
            character = GetComponent<Character>();
            movement = GetComponent<CharacterMovement2D>();
            body = GetComponent<Rigidbody2D>();
            walkAnimator = GetComponent<WalkSpriteAnimator>();
            jumpAnimator = GetComponent<JumpSpriteAnimator>();
            sealMotion = GetComponent<ESealSpriteAnimator>() ?? gameObject.AddComponent<ESealSpriteAnimator>();

            var visual = transform.Find("Visual");
            visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : GetComponent<SpriteRenderer>();

            seatingFrames = IntroLoopEffect.LoadSorted(seatingFramesPath);
            circleFrames = IntroLoopEffect.LoadSorted(circlePath);
            if (circleFrames.Length == 0) { circleFrames = IntroLoopEffect.LoadSorted(FallbackCirclePath); circleIsFallback = true; }
            chainFrames = IntroLoopEffect.LoadSorted(chainPath);
            if (chainFrames.Length == 0) { chainFrames = IntroLoopEffect.LoadSorted(FallbackChainPath); chainIsFallback = true; }
            burstFrames = IntroLoopEffect.LoadSorted(burstPath);
        }

        private void OnDisable()
        {
            ReleaseAll(0f);
            if (isBusy && character != null) character.SetInvincible(false);
            if (isBusy && movement != null) movement.SetInputLocked(false);
            isBusy = false;
        }

        private void Update()
        {
            if (cooldownRemaining > 0f)
            {
                cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
            }

            if (movement.IsInputLocked) return;

            var keyboard = Keyboard.current;
            if (keyboard != null && KeyBindings.Pressed(GameAction.SkillE))
            {
                TryUseSkill();
            }
        }

        private void TryUseSkill()
        {
            if (character.IsCombatLocked) return;
            if (!SkillBook.Allows(this, "E")) return; // 아직 익히지 않은 스킬(SkillBook)
            if (!movement.IsGrounded) return; // 공중에서는 공격과 스킬을 쓸 수 없다
            if (isBusy || cooldownRemaining > 0f) return;
            if (!character.TrySpendMana(manaCost)) return;

            cooldownRemaining = cooldown;
            SfxPlayer.Play(SfxPlayer.SkillE);
            StartCoroutine(CastRoutine());
        }

        // 낫을 꽂는 동작. 꽂는 순간 결계가 펼쳐지고(SealRoutine은 따로 돈다), 거두는 동작부터는 다시 움직일 수 있다.
        private IEnumerator CastRoutine()
        {
            isBusy = true;
            movement.SetInputLocked(true);
            character.SetInvincible(true);
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);

            Vector2 facing = movement.FacingDirection.x < 0f ? Vector2.left : Vector2.right;
            bool useMotion = sealMotion.HasFrames;
            if (useMotion)
            {
                bool planted = false;
                sealMotion.Play(facing, () => planted = true);
                while (!planted) yield return null;
            }
            else
            {
                BeginPose(facing);
                yield return PlayPose(0, seatingFrames.Length - 1, seatingFrameDuration);
            }

            StartCoroutine(SealRoutine(transform.position));

            if (useMotion)
            {
                float rest = sealMotion.TimeBetween(ESealSpriteAnimator.PlantFrame, 9);
                yield return new WaitForSeconds(Mathf.Max(0f, rest));
            }
            else
            {
                yield return new WaitForSeconds(0.15f);
                yield return PlayPose(seatingFrames.Length - 1, 0, standUpFrameDuration);
                EndPose();
            }

            character.SetInvincible(false);
            movement.SetInputLocked(false);
            isBusy = false;
        }

        // ---- 결계 ----

        private IEnumerator SealRoutine(Vector2 center)
        {
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            follow?.Shake(0.15f, 0.08f);

            var circle = IntroLoopEffect.Create("ESealCircle", circleFrames, center, circleIsFallback ? circleFrames.Length - 2 : circleLoopFrom, effectFrameTime, sortingOrder: -1);
            if (circle != null)
            {
                float w = radius * 2.15f / Mathf.Max(0.01f, circleFrames[circleFrames.Length - 1].bounds.size.x);
                circle.transform.localScale = new Vector3(w, w * (circleIsFallback ? 0.32f : circleSquash), 1f);
            }

            float tickTimer = 0f;
            Capture(center);
            for (float t = 0f; t < bindDuration; t += Time.deltaTime)
            {
                tickTimer += Time.deltaTime;
                if (tickTimer >= tickInterval)
                {
                    tickTimer -= tickInterval;
                    Capture(center); // 결계에 새로 들어온 적도 붙잡는다
                    foreach (var m in Alive())
                    {
                        character.DealDamage(m, tickDamage, isSkill: true);
                        StaggerBoss(m);
                    }
                }
                yield return null;
            }

            // ---- 조여들며 폭발 ----
            foreach (var pair in bound)
            {
                if (pair.Value != null) StartCoroutine(Tighten(pair.Value.transform));
            }
            yield return new WaitForSeconds(0.08f);
            Burst(center, follow);
            ReleaseAll(0.18f);
            if (circle != null) circle.Release(0.35f);
        }

        // 결계 안의 적을 사슬로 묶는다(이미 묶인 적은 그대로).
        private void Capture(Vector2 center)
        {
            Vector2 boxCenter = center + new Vector2(0f, (reachAbove - reachBelow) * 0.5f);
            Vector2 boxSize = new Vector2(radius * 2f, reachAbove + reachBelow);
            foreach (var hit in Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f))
            {
                var monster = hit.GetComponent<Monster>();
                if (monster == null || monster.IsDead || monster.Invulnerable || bound.ContainsKey(monster)) continue;
                monster.SetImmobilized(true);
                bound[monster] = SpawnChain(monster);
                StaggerBoss(monster);
            }
        }

        private IntroLoopEffect SpawnChain(Monster monster)
        {
            var col = monster.GetComponent<Collider2D>();
            Vector2 feet = col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : (Vector2)monster.transform.position;
            float bodyHeight = col != null ? col.bounds.size.y : 1.5f;
            var fx = IntroLoopEffect.Create("ESealChain", chainFrames, feet,
                chainIsFallback ? chainFrames.Length - 2 : chainLoopFrom, effectFrameTime * 0.8f, sortingOrder: 3);
            if (fx == null) return null;
            float s = bodyHeight * chainHeightScale / Mathf.Max(0.01f, chainFrames[chainFrames.Length - 1].bounds.size.y);
            fx.transform.localScale = new Vector3(s, s, 1f);
            fx.Follow(monster.transform, (Vector3)(feet - (Vector2)monster.transform.position));
            return fx;
        }

        // 터지기 직전: 사슬이 한 번 꽉 조였다가(살짝 줄었다 커짐) 터진다.
        private static IEnumerator Tighten(Transform t)
        {
            if (t == null) yield break;
            Vector3 baseScale = t.localScale;
            for (float k = 0f; k < 0.08f; k += Time.deltaTime)
            {
                if (t == null) yield break;
                float f = 1f - 0.12f * Mathf.Sin(k / 0.08f * Mathf.PI);
                t.localScale = new Vector3(baseScale.x * f, baseScale.y * (2f - f), 1f);
                yield return null;
            }
            if (t != null) t.localScale = baseScale;
        }

        private void Burst(Vector2 center, CameraFollow follow)
        {
            bool any = false;
            foreach (var m in Alive())
            {
                any = true;
                character.DealDamage(m, burstDamage, isSkill: true);
                StaggerBoss(m);
                var col = m.GetComponent<Collider2D>();
                Vector2 c = col != null ? (Vector2)col.bounds.center : (Vector2)m.transform.position + Vector2.up * 0.6f;
                if (burstFrames.Length > 0)
                {
                    var fx = FlipbookSpriteEffect.Create("ESealBurst", burstPath, c, 0.05f, loop: false, sortingOrder: 4);
                    fx.GetComponent<SpriteRenderer>().sharedMaterial = FxUtil.SpriteMaterial;
                    float bodyHeight = col != null ? col.bounds.size.y : 1.5f;
                    float bs = bodyHeight * burstHeightScale / Mathf.Max(0.01f, burstFrames[0].bounds.size.y);
                    fx.transform.localScale = new Vector3(bs, bs, 1f);
                }
                FxUtil.Burst(c, new FxUtil.BurstSpec
                {
                    count = 14, lifeMin = 0.25f, lifeMax = 0.5f, speedMin = 2.5f, speedMax = 6f,
                    sizeMin = 0.06f, sizeMax = 0.16f, sizeEnd = 0.3f, gravity = 0.6f, arcStart = 0f, arc = 360f, radius = 0.25f,
                    colorA = new Color(0.6f, 0.4f, 0.85f, 1f), colorB = new Color(0.9f, 0.6f, 1f, 1f), sortingOrder = 4,
                });
            }

            HitStop.Request(any ? burstHitStop : 0.03f, 0.1f);
            follow?.Shake(0.25f, any ? 0.18f : 0.1f);
            SfxPlayer.Play(SfxPlayer.MonsterHit);
            ShockwaveBurst.Play(this, center + Vector2.up * 0.1f, null, new ShockwaveBurst.Settings
            {
                rings = 2,
                interval = 0.07f,
                duration = 0.45f,
                maxSize = radius * 2.3f,
                squash = 0.3f,
                ringColor = new Color(0.75f, 0.45f, 1f, 0.85f),
                flashColor = new Color(0.7f, 0.4f, 1f, any ? 0.18f : 0f),
                flashDuration = 0.15f,
                sortingOrder = 4,
            });
        }

        private List<Monster> Alive()
        {
            var list = new List<Monster>();
            foreach (var m in bound.Keys) if (m != null && !m.IsDead) list.Add(m);
            return list;
        }

        private void ReleaseAll(float fade)
        {
            foreach (var pair in bound)
            {
                if (pair.Key != null) pair.Key.SetImmobilized(false);
                if (pair.Value != null)
                {
                    if (fade > 0f) pair.Value.Release(fade);
                    else Destroy(pair.Value.gameObject);
                }
            }
            bound.Clear();
        }

        private static void StaggerBoss(Monster monster)
        {
            if (monster == null) return;
            var bossAI = monster.GetComponent<BossAI>();
            if (bossAI != null) bossAI.ResetSuperArmorTimer();
        }

        // ---- 임시 동작(예전 앉는 동작 ESkill) ----

        private void BeginPose(Vector2 direction)
        {
            if (walkAnimator != null) walkAnimator.enabled = false;
            if (jumpAnimator != null) jumpAnimator.enabled = false;
            if (visualRenderer == null) return;
            SkillFrameNormalizer.Reset(visualRenderer.transform);
            visualRenderer.flipX = direction.x < 0f;
        }

        private void EndPose()
        {
            if (walkAnimator != null) walkAnimator.enabled = true;
            if (jumpAnimator != null) jumpAnimator.enabled = true;
        }

        private IEnumerator PlayPose(int from, int to, float frameDuration)
        {
            if (visualRenderer == null || seatingFrames == null || seatingFrames.Length == 0) yield break;

            int step = to >= from ? 1 : -1;
            for (int i = from; ; i += step)
            {
                visualRenderer.sprite = seatingFrames[i];
                yield return new WaitForSeconds(frameDuration);
                if (i == to) break;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector2 c = (Vector2)transform.position + new Vector2(0f, (reachAbove - reachBelow) * 0.5f);
            Gizmos.color = new Color(0.6f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(c, new Vector3(radius * 2f, reachAbove + reachBelow, 0f));
        }
    }
}
