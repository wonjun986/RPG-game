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
    // W = 악마의 손(움켜쥐고 내리꽂기). 네크로시아가 손바닥으로 바닥을 내려치면, 앞쪽에서 가장 가까운 적의 발밑이 갈라지며
    // 거대한 악마의 손이 솟아 그 적을 움켜쥐고, 높이 들어 올렸다가 바닥에 내리꽂는다. 꽂힌 자리에서 충격파가 터져 주변 적도 맞는다.
    //  - 일반 몬스터: 실제로 들려 올라갔다가 내리꽂히고, 꽂힌 뒤 잠깐 일어나지 못한다.
    //  - 보스: 너무 커서 들어 올리지 못하고, 그 자리에서 움켜쥐어 묶었다가 짓누른다(경직).
    //  - 앞에 적이 없으면 앞쪽 바닥에서 솟아 허공을 쥐고 내리친다(충격파는 그대로).
    // 시간표(시전부터, 초): 0.21 소환(바닥 내려치기) → 0.40 움켜쥠 → 0.47~0.55 들어 올림 → 0.71 내리기 → 0.77 꽂힘.
    // 네크로시아 모션(WGrabSpriteAnimator 14장)의 장 길이가 기준이고, 손·잡힌 몬스터가 그 장 길이를 따라간다.
    // 피해(기본 공격 1타 = 1배): 움켜쥠 0.6배 + 내리꽂기 2.2배 ≈ 2.8배(단일 대상), 충격파에 휘말린 다른 적 1.0배.
    [RequireComponent(typeof(Character))]
    [RequireComponent(typeof(CharacterMovement2D))]
    public class CharacterSkillW : MonoBehaviour, ISkillCooldownReset
    {
        [SerializeField] private float manaCost = 20f;
        [SerializeField] private float cooldown = 10f;

        [Header("피해")]
        [SerializeField] private float grabDamage = 0.6f;
        [SerializeField] private float slamDamage = 2.2f;
        [SerializeField] private float splashDamage = 1.0f;
        [SerializeField] private float splashRadius = 1.8f;

        [Header("대상 찾기")]
        [SerializeField] private float searchRange = 5.5f;   // 앞쪽 이 거리 안의 가장 가까운 적
        [SerializeField] private float searchHeight = 2.5f;  // 위아래로 이만큼 벗어난 적은 고르지 않는다
        [SerializeField] private float fallbackDistance = 2.6f;
        [SerializeField] private float grabRadius = 1.3f;    // 움켜쥐는 순간 손 둘레 이 안에 있으면 잡힌다(그새 비켜났으면 놓친다)

        [Header("시간표 (소환 기준, 초)")]
        // 새 모션(WGrab)이 있으면 아래 값 대신 모션의 장 길이를 쓴다. 예전 W 모션(임시)일 때만 쓰인다.
        [SerializeField] private float emergeDuration = 0.22f;  // 균열 → 움켜쥠
        [SerializeField] private float squeezeDuration = 0.08f; // 쥐고 잠깐 조인다
        [SerializeField] private float liftDuration = 0.22f;
        [SerializeField] private float holdDuration = 0.08f;    // 가장 높이 든 채 멈칫
        [SerializeField] private float slamDuration = 0.08f;
        [SerializeField] private float pinnedAfterSlam = 0.5f;  // 꽂힌 일반 몬스터가 못 움직이는 시간

        [Header("모양")]
        // 손 그림 한 장(434x432 칸)의 키. 주먹 폭이 약 1.5유닛, 가장 높이 든 주먹이 발밑에서 약 2.7유닛.
        [SerializeField] private float handHeight = 3.4f;
        [SerializeField] private float grabHitStop = 0.04f;
        [SerializeField] private float slamHitStop = 0.09f;
        // 예전 W 모션(임시) 재생 중 소환까지의 시간(3번째 장).
        [SerializeField] private float fallbackSummonDelay = 0.16f;

        private Character character;
        private CharacterMovement2D movement;
        private WGrabSpriteAnimator grabMotion;
        private WSkillSpriteAnimator fallbackMotion; // 새 모션 그림이 들어오기 전까지 쓰는 예전 W 시전 모션

        private float cooldownRemaining;
        private bool isBusy;

        // 들어 올린 몬스터(스킬이 끊겨도 물리를 되돌려 주려고 기억해 둔다).
        private Monster held;
        private Rigidbody2D heldBody;
        private bool heldWasSimulated;
        private readonly List<Monster> pinned = new List<Monster>();

        public float CooldownRemaining => cooldownRemaining;
        public float Cooldown => cooldown;
        public float ManaCost => manaCost;

        public void ResetCooldown() => cooldownRemaining = 0f;

        private void Awake()
        {
            character = GetComponent<Character>();
            movement = GetComponent<CharacterMovement2D>();
            grabMotion = GetComponent<WGrabSpriteAnimator>() ?? gameObject.AddComponent<WGrabSpriteAnimator>();
            if (!grabMotion.HasFrames)
                fallbackMotion = GetComponent<WSkillSpriteAnimator>() ?? gameObject.AddComponent<WSkillSpriteAnimator>();
        }

        private void OnDisable()
        {
            ReleaseHeld();
            foreach (var m in pinned) if (m != null) m.SetImmobilized(false);
            pinned.Clear();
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
            if (keyboard != null && KeyBindings.Pressed(GameAction.SkillW))
            {
                TryUseSkill();
            }
        }

        private void TryUseSkill()
        {
            if (character.IsCombatLocked) return;
            if (!SkillBook.Allows(this, "W")) return; // 아직 익히지 않은 스킬(SkillBook)
            if (!movement.IsGrounded) return; // 공중에서는 공격과 스킬을 쓸 수 없다
            if (isBusy || cooldownRemaining > 0f) return;
            if (!character.TrySpendMana(manaCost)) return;

            cooldownRemaining = cooldown;
            SfxPlayer.Play(SfxPlayer.SkillW);
            StartCoroutine(CastRoutine());
        }

        private IEnumerator CastRoutine()
        {
            isBusy = true;
            movement.SetInputLocked(true);

            Vector2 facing = movement.FacingDirection.x < 0f ? Vector2.left : Vector2.right;
            float sign = facing.x;

            // 바닥을 내려치는 장(소환)까지 기다린다.
            bool summoned = false;
            if (grabMotion.HasFrames)
            {
                grabMotion.Play(facing, () => summoned = true);
                while (!summoned) yield return null;
            }
            else
            {
                if (fallbackMotion != null) fallbackMotion.Play(facing);
                yield return new WaitForSeconds(fallbackSummonDelay);
            }

            var target = FindTarget(sign);
            Vector2 targetFeet = target != null ? FeetOf(target)
                : (Vector2)transform.position + new Vector2(sign * fallbackDistance, 0f);
            // 손가락 고리(움켜쥐는 장)가 대상 바로 위에 오도록 균열 자리를 옮긴다.
            Vector2 ground = new Vector2(targetFeet.x - DemonGrabHand.GripOffset(3, sign, handHeight).x, targetFeet.y);
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            follow?.Shake(0.08f, 0.04f);

            var hand = DemonGrabHand.Create(ground, sign, handHeight, sortingOrder: 3);
            // 새 모션이 있으면 손·잡힌 몬스터를 모션의 장 길이에 맞춘다(쥐는 장에 쥐고, 내리꽂는 장에 꽂힌다).
            bool synced = grabMotion.HasFrames;
            float emerge = synced ? grabMotion.TimeBetween(WGrabSpriteAnimator.SummonFrame, WGrabSpriteAnimator.GrabFrame) : emergeDuration;
            float squeeze = synced ? grabMotion.TimeBetween(WGrabSpriteAnimator.GrabFrame, WGrabSpriteAnimator.LiftFrame) : squeezeDuration;
            float lift = synced ? grabMotion.TimeBetween(WGrabSpriteAnimator.LiftFrame, WGrabSpriteAnimator.PeakFrame) : liftDuration * 0.5f;
            float peak = synced ? grabMotion.TimeBetween(WGrabSpriteAnimator.PeakFrame, WGrabSpriteAnimator.SlamFrame) : liftDuration * 0.5f + holdDuration;
            float slam = synced ? grabMotion.TimeBetween(WGrabSpriteAnimator.SlamFrame, WGrabSpriteAnimator.ImpactFrame) : slamDuration;
            yield return HandFrames(hand, 0, 2, emerge);

            // ---- 움켜쥠: 손가락 고리 안으로 낚아챈다 ----
            if (hand != null) hand.Show(3);
            Monster grabbed = TryGrab(targetFeet, target);
            bool isBoss = grabbed != null && IsBoss(grabbed);
            if (grabbed != null)
            {
                character.DealDamage(grabbed, grabDamage, isSkill: true);
                if (grabbed.IsDead) grabbed = null;
                else
                {
                    grabbed.SetImmobilized(true);
                    if (!isBoss) Hold(grabbed);
                    StaggerBoss(grabbed);
                }
                HitStop.Request(grabHitStop, 0.1f);
                follow?.Shake(0.08f, 0.06f);
            }
            yield return FollowGrip(ground, sign, 3, squeeze);

            // ---- 들어 올림: 주먹을 끌어올렸다가 가장 높이 든 채 멈칫 ----
            if (hand != null) hand.Show(4);
            yield return FollowGrip(ground, sign, 4, lift);
            if (hand != null) hand.Show(5);
            StaggerBoss(grabbed);
            yield return FollowGrip(ground, sign, 5, peak);

            // ---- 내리꽂기 ----
            if (hand != null) hand.Show(6);
            yield return FollowGrip(ground, sign, 6, slam);
            if (hand != null) hand.Show(7);
            Vector2 slamPoint = new Vector2(ground.x + DemonGrabHand.GripOffset(7, sign, handHeight).x, ground.y);
            PlaceHeldOnGround(slamPoint);
            ReleaseHeld();
            Slam(slamPoint, grabbed, isBoss, follow);
            // 꽂히는 순간 조작을 돌려준다(남은 장은 거두는 동작이라 방향키·점프로 끊을 수 있다).
            if (fallbackMotion != null) fallbackMotion.Release();
            movement.SetInputLocked(false);
            isBusy = false;

            if (hand != null) hand.Vanish(0.22f, 0.25f);
        }

        private static IEnumerator HandFrames(DemonGrabHand hand, int from, int to, float duration)
        {
            int count = to - from + 1;
            for (int i = 0; i < count; i++)
            {
                if (hand != null) hand.Show(from + i);
                yield return new WaitForSeconds(duration / count);
            }
        }

        // 꽂힌 자리에서 충격파: 잡힌 적은 크게, 둘레의 다른 적은 충격파만큼.
        private void Slam(Vector2 ground, Monster grabbed, bool isBoss, CameraFollow follow)
        {
            if (grabbed != null && !grabbed.IsDead)
            {
                character.DealDamage(grabbed, slamDamage, isSkill: true);
                StaggerBoss(grabbed);
            }

            var seen = new HashSet<Monster>();
            if (grabbed != null) seen.Add(grabbed);
            foreach (var hit in Physics2D.OverlapCircleAll(ground + Vector2.up * 0.4f, splashRadius))
            {
                var monster = hit.GetComponent<Monster>();
                if (monster == null || monster.IsDead || !seen.Add(monster)) continue;
                character.DealDamage(monster, splashDamage, isSkill: true);
                StaggerBoss(monster);
            }

            if (grabbed != null)
            {
                if (isBoss) grabbed.SetImmobilized(false);
                else if (!grabbed.IsDead) StartCoroutine(PinRoutine(grabbed));
                else grabbed.SetImmobilized(false);
            }

            HitStop.Request(slamHitStop, 0.1f);
            follow?.Shake(0.22f, grabbed != null ? 0.2f : 0.12f);
            SfxPlayer.Play(SfxPlayer.MonsterHit);
            ShockwaveBurst.Play(this, ground + Vector2.up * 0.1f, null, new ShockwaveBurst.Settings
            {
                rings = 2,
                interval = 0.08f,
                duration = 0.4f,
                maxSize = splashRadius * 2.4f,
                squash = 0.3f,
                ringColor = new Color(0.78f, 0.45f, 1f, 0.9f),
                flashColor = new Color(0.7f, 0.4f, 1f, grabbed != null ? 0.18f : 0f),
                flashDuration = 0.15f,
                sortingOrder = 4,
            });
            FxUtil.Burst(ground + Vector2.up * 0.2f, new FxUtil.BurstSpec
            {
                // 바닥 파편과 보랏빛 불티가 위쪽 부채꼴로 튄다.
                count = 16,
                lifeMin = 0.3f,
                lifeMax = 0.55f,
                speedMin = 2f,
                speedMax = 5.5f,
                sizeMin = 0.08f,
                sizeMax = 0.2f,
                sizeEnd = 0.4f,
                gravity = 1.5f,
                arcStart = 20f,
                arc = 140f,
                radius = 0.3f,
                colorA = new Color(0.55f, 0.4f, 0.65f, 1f),
                colorB = new Color(0.85f, 0.55f, 1f, 1f),
                sortingOrder = 4,
            });
        }

        private IEnumerator PinRoutine(Monster monster)
        {
            pinned.Add(monster);
            yield return new WaitForSeconds(pinnedAfterSlam);
            if (monster != null) monster.SetImmobilized(false);
            pinned.Remove(monster);
        }

        // ---- 대상 ----

        private Monster FindTarget(float sign)
        {
            Vector2 self = transform.position;
            Monster closest = null;
            float best = float.MaxValue;
            foreach (var hit in Physics2D.OverlapCircleAll(self, searchRange))
            {
                var monster = hit.GetComponent<Monster>();
                if (monster == null || monster.IsDead || monster.Invulnerable) continue;
                Vector2 feet = FeetOf(monster);
                float forward = (feet.x - self.x) * sign;
                if (forward < -0.2f || Mathf.Abs(feet.y - self.y) > searchHeight) continue;
                float dist = Mathf.Abs(feet.x - self.x);
                if (dist < best)
                {
                    best = dist;
                    closest = monster;
                }
            }
            return closest;
        }

        // 손이 쥐는 순간: 처음 고른 적이 아직 손 위에 있으면 그 적, 아니면 손 둘레에서 가장 가까운 적.
        private Monster TryGrab(Vector2 ground, Monster preferred)
        {
            if (preferred != null && !preferred.IsDead && Mathf.Abs(FeetOf(preferred).x - ground.x) <= grabRadius)
                return preferred;

            Monster closest = null;
            float best = float.MaxValue;
            foreach (var hit in Physics2D.OverlapCircleAll(ground + Vector2.up * 0.6f, grabRadius))
            {
                var monster = hit.GetComponent<Monster>();
                if (monster == null || monster.IsDead || monster.Invulnerable) continue;
                float dist = Mathf.Abs(FeetOf(monster).x - ground.x);
                if (dist < best)
                {
                    best = dist;
                    closest = monster;
                }
            }
            return closest;
        }

        private static Vector2 FeetOf(Monster monster)
        {
            var col = monster.GetComponent<Collider2D>();
            return col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : (Vector2)monster.transform.position;
        }

        private static bool IsBoss(Monster monster)
        {
            return monster.GetComponent<BossAI>() != null || monster.GetComponent<BossSlimeAI>() != null
                || monster.GetComponent<SandDragonAI>() != null || monster.GetComponent<AquaAI>() != null
                || monster.GetComponent<FinalBossAI>() != null || monster.GetComponent<Rigidbody2D>() == null;
        }

        private static void StaggerBoss(Monster monster)
        {
            if (monster == null) return;
            var bossAI = monster.GetComponent<BossAI>();
            if (bossAI != null) bossAI.ResetSuperArmorTimer();
        }

        // ---- 들어 올린 몬스터 ----

        // 오브젝트 위치에서 몸 가운데·발까지(물리를 끄면 콜라이더 경계가 갱신되지 않아 잡는 순간 재 둔다).
        private Vector2 heldCenterOffset;
        private float heldFeetOffset;
        private Vector3 heldOrigin;
        private const float GripFollowRate = 45f; // 쥔 자리로 따라붙는 빠르기(장이 바뀔 때 툭 끊기지 않게)

        private void Hold(Monster monster)
        {
            held = monster;
            heldBody = monster.GetComponent<Rigidbody2D>();
            heldWasSimulated = heldBody != null && heldBody.simulated;
            Vector2 pos = monster.transform.position;
            heldOrigin = monster.transform.position;
            var col = monster.GetComponent<Collider2D>();
            heldCenterOffset = col != null ? (Vector2)col.bounds.center - pos : Vector2.up * 0.5f;
            heldFeetOffset = FeetOf(monster).y - pos.y;
            if (heldBody != null)
            {
                heldBody.linearVelocity = Vector2.zero;
                heldBody.simulated = false; // 손에 쥔 동안 중력·밀림이 끼어들지 않게
            }
        }

        // duration 동안 잡힌 몬스터의 몸 가운데를 지금 장의 쥔 자리로 빠르게 끌어당긴다(잡힌 게 없으면 그냥 기다린다).
        private IEnumerator FollowGrip(Vector2 ground, float sign, int frame, float duration)
        {
            Vector2 grip = ground + DemonGrabHand.GripOffset(frame, sign, handHeight);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (held != null)
                {
                    if (held.IsDead) ReleaseHeld();
                    else
                    {
                        Vector2 want = grip - heldCenterOffset;
                        Vector2 now = held.transform.position;
                        Vector2 next = Vector2.Lerp(now, want, 1f - Mathf.Exp(-GripFollowRate * Time.deltaTime));
                        held.transform.position = new Vector3(next.x, next.y, held.transform.position.z);
                    }
                }
                yield return null;
            }
        }

        // 내리꽂힌 몬스터를 발이 바닥에 닿게 내려놓는다.
        private void PlaceHeldOnGround(Vector2 slamPoint)
        {
            if (held == null || held.IsDead) return;
            // 스스로 움직이지 않는 고정 몸(수련장 허수아비 등)은 칠 때마다 조금씩 끌려오지 않게 원래 자리로 돌려놓는다.
            if (heldBody != null && heldBody.bodyType == RigidbodyType2D.Kinematic)
            {
                held.transform.position = heldOrigin;
                return;
            }
            held.transform.position = new Vector3(slamPoint.x - heldCenterOffset.x, slamPoint.y - heldFeetOffset, held.transform.position.z);
        }

        private void ReleaseHeld()
        {
            if (held == null) return;
            if (heldBody != null)
            {
                heldBody.simulated = heldWasSimulated;
                heldBody.linearVelocity = Vector2.zero;
            }
            held = null;
            heldBody = null;
        }
    }
}
