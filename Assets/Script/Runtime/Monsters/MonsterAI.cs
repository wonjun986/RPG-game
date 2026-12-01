using System.Collections;
using UnityEngine;
using Aethoria.Characters;
using Aethoria.Combat;

namespace Aethoria.Monsters
{
    // 일반 몬스터용 간단한 AI. 보스처럼 콤보 패턴은 없고,
    // 플레이어를 향해 다가가다가 사거리에 들어오면 일정 주기로 단발 공격만 한다.
    // 공격 모션이 있으면 휘두르는 동안 멈춰 서고, 칼이 실제로 닿는 프레임에 맞춰 피해를 준다.
    // 공격 모션이 없는 몬스터(슬라임, 심해 정령 등)는 몸으로 부딪혀 바로 피해를 준다.
    [RequireComponent(typeof(Monster))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class MonsterAI : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 1.5f;
        [SerializeField] private float attackRange = 0.9f;
        [SerializeField] private float attackInterval = 1.2f;
        [SerializeField] private float gravityScale = 4f;
        [SerializeField, Range(0f, 1f)] private float hitTiming = 0.5f; // 모션 중 피해가 들어가는 시점(비율). 6프레임 중 4번째 베기 프레임
        [SerializeField] private float hitRangeTolerance = 0.3f; // 휘두르는 사이 플레이어가 살짝 물러나도 맞는 여유 거리
        // 플레이어가 이만큼 위에 있으면(점프로 넘어가는 중) 공격이 닿지 않는다.
        [SerializeField] private float jumpOverHeight = 2f;
        // 맞으면 플레이어 반대쪽으로 살짝 밀려나며 잠깐 멈춘다(피격 시트 없이 맞는 느낌을 주는 넉백·경직).
        // 보스는 각자 AI를 써서 여기에 해당하지 않는다(슈퍼아머 유지). 이미 휘두르기 시작한 공격은 끊지 않는다.
        [SerializeField] private float knockbackSpeed = 4.5f;
        [SerializeField] private float staggerDuration = 0.18f;

        private Monster monster;
        private Rigidbody2D body;
        private SpriteRenderer spriteRenderer;
        private Character target;
        private float attackCooldown;
        private MonsterAttackSpriteAnimator attackAnimator;
        private bool isAttacking;
        private float contactRange;
        private float knockbackWeight = 1f;
        private float staggerUntil;
        private float knockbackVelocity;

        private void Awake()
        {
            monster = GetComponent<Monster>();
            body = GetComponent<Rigidbody2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            body.gravityScale = gravityScale;
            body.freezeRotation = true;
            attackAnimator = GetComponent<MonsterAttackSpriteAnimator>();

            target = Object.FindFirstObjectByType<Character>();

            // attackRange는 기사(폭 0.6) 기준 중심 거리라, 콜로서스처럼 몸이 넓은 몬스터는 플레이어와 옆으로 맞닿아도
            // 두 콜라이더가 서로 밀어내 중심 거리가 그보다 멀어서 공격이 닿지 않았다. 넓어진 몸 반폭만큼 늘려 준다.
            var box = GetComponent<BoxCollider2D>();
            float extraHalfWidth = box != null ? Mathf.Max(0f, box.size.x * 0.5f - 0.3f) : 0f;
            contactRange = attackRange + extraHalfWidth;
            // 몸이 넓은(무거운) 몬스터는 덜 밀린다(콜로서스).
            knockbackWeight = 1f / (1f + extraHalfWidth * 3f);

            monster.OnDamaged += HandleDamaged;

            ownCollider = box;
            if (target != null)
            {
                foreach (var c in target.GetComponents<Collider2D>())
                {
                    if (!c.isTrigger) { playerCollider = c; break; }
                }
            }
        }

        // 몬스터마다 다른 움직임(빠른 늑대, 느린 게 등). AddComponent 직후에 부른다. 0 이하로 넘긴 값은 기본값을 그대로 둔다.
        // newContactRange: 공격을 시작하는 중심 거리. 머리·집게가 몸 앞으로 길게 뻗은 몬스터는 그림의 앞 끝에 맞춰 넓힌다
        // (기본 계산은 기사 기준이라, 늑대·멧돼지처럼 긴 몸은 그림이 닿아 보여도 공격하지 않았다).
        public void Configure(float newMoveSpeed, float newAttackInterval = 0f, float newHitTiming = 0f, float newContactRange = 0f)
        {
            if (newMoveSpeed > 0f) moveSpeed = newMoveSpeed;
            if (newAttackInterval > 0f) attackInterval = newAttackInterval;
            if (newHitTiming > 0f) hitTiming = Mathf.Clamp01(newHitTiming);
            if (newContactRange > 0f) contactRange = newContactRange;
        }

        // ---- 머리 위에 올라서지 못하게 ----
        // 플레이어가 몬스터 위로 떨어지면(발이 몬스터 윗면 근처) 둘 사이 충돌을 꺼서 그대로 통과해 바닥에 내려오게 하고,
        // 옆으로 완전히 벗어나면 다시 켠다. 예전에는 넓고 낮은 몬스터(멧돼지·게 등) 등에 올라타 버렸다.
        private Collider2D ownCollider;
        private Collider2D playerCollider;
        private bool ignoringPlayer;

        private void GuardAgainstStandingOn()
        {
            if (ownCollider == null || playerCollider == null) return;
            Bounds m = ownCollider.bounds, p = playerCollider.bounds;
            bool overlapX = p.max.x > m.min.x && p.min.x < m.max.x;
            if (!ignoringPlayer)
            {
                if (overlapX && p.min.y >= m.max.y - 0.25f)
                {
                    Physics2D.IgnoreCollision(ownCollider, playerCollider, true);
                    ignoringPlayer = true;
                }
            }
            else if (!overlapX)
            {
                Physics2D.IgnoreCollision(ownCollider, playerCollider, false);
                ignoringPlayer = false;
            }
        }

        private void OnDestroy()
        {
            if (monster != null) monster.OnDamaged -= HandleDamaged;
        }

        private void HandleDamaged(Monster _, float __)
        {
            if (monster.IsDead || monster.IsMinigameOpponent || monster.IsImmobilized) return;
            float dir = target != null ? Mathf.Sign(transform.position.x - target.transform.position.x) : (spriteRenderer.flipX ? 1f : -1f);
            if (dir == 0f) dir = 1f;
            knockbackVelocity = dir * knockbackSpeed * knockbackWeight;
            staggerUntil = Time.time + staggerDuration;
        }

        private void Update()
        {
            if (attackCooldown > 0f) attackCooldown -= Time.deltaTime;
        }

        private void FixedUpdate()
        {
            if (!monster.IsDead && !monster.IsMinigameOpponent) GuardAgainstStandingOn();

            if (monster.IsDead || monster.IsImmobilized || target == null || target.IsDead)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }

            // 경직 중: 걷기/새 공격을 멈추고, 밀려난 속도가 경직 끝까지 줄어들며 미끄러진다.
            if (Time.time < staggerUntil)
            {
                float k = (staggerUntil - Time.time) / staggerDuration;
                body.linearVelocity = new Vector2(knockbackVelocity * k, body.linearVelocity.y);
                return;
            }

            if (isAttacking)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }

            float distance = target.transform.position.x - transform.position.x;

            if (Mathf.Abs(distance) <= contactRange)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                spriteRenderer.flipX = distance < 0f;
                TryAttack();
            }
            else
            {
                float direction = Mathf.Sign(distance);
                // 앞이 구멍(어둠의 숲 입구 방의 아래층 통로 등)이면 그 끝에서 멈춘다. 예전에는 쫓아오다 그대로 빠져 끝없이 떨어졌다.
                bool blocked = IsLedgeAhead(direction);
                body.linearVelocity = new Vector2(blocked ? 0f : direction * moveSpeed, body.linearVelocity.y);
                spriteRenderer.flipX = direction < 0f;
            }
        }

        private const float LedgeProbeDepth = 1.2f;
        private static readonly RaycastHit2D[] LedgeHits = new RaycastHit2D[8];

        // 몸 앞 끝 바로 아래에 밟을 땅(다른 몬스터·플레이어·트리거가 아닌 콜라이더)이 없으면 true. 공중에 떠 있을 때는 막지 않는다.
        private bool IsLedgeAhead(float direction)
        {
            var box = GetComponent<BoxCollider2D>();
            if (box == null || Mathf.Abs(body.linearVelocity.y) > 0.5f) return false;
            Bounds b = box.bounds;
            var origin = new Vector2(direction > 0f ? b.max.x + 0.15f : b.min.x - 0.15f, b.min.y + 0.1f);
            int count = Physics2D.RaycastNonAlloc(origin, Vector2.down, LedgeHits, LedgeProbeDepth);
            for (int i = 0; i < count; i++)
            {
                var c = LedgeHits[i].collider;
                if (c == null || c.isTrigger || c == box) continue;
                if (c.GetComponent<Monster>() != null || c.GetComponent<Character>() != null) continue;
                return false;
            }
            return true;
        }

        private void TryAttack()
        {
            if (attackCooldown > 0f) return;
            attackCooldown = attackInterval;

            if (attackAnimator == null || !attackAnimator.HasFrames)
            {
                if (TargetInReach(0f)) DealDamage();
                return;
            }

            StartCoroutine(AttackRoutine());
        }

        private IEnumerator AttackRoutine()
        {
            isAttacking = true;
            // 모션 길이는 몬스터마다 Configure로 정해 둔 값(기사 0.6초, 콜로서스 0.9초)을 그대로 쓴다.
            float attackDuration = attackAnimator.DefaultDuration;
            attackAnimator.Play(attackDuration);

            yield return new WaitForSeconds(attackDuration * hitTiming);
            if (!monster.IsDead && target != null && !target.IsDead && TargetInReach(hitRangeTolerance))
            {
                DealDamage();
            }

            yield return new WaitForSeconds(attackDuration * (1f - hitTiming));
            isAttacking = false;
        }

        private bool TargetInReach(float tolerance)
        {
            Vector2 offset = target.transform.position - transform.position;
            return Mathf.Abs(offset.x) <= contactRange + tolerance && offset.y <= jumpOverHeight;
        }

        private void DealDamage()
        {
            float damage = CombatMath.PhysicalDamage(monster.Attack, target.Stats.defense);
            target.TakeDamage(damage, transform.position);
        }
    }
}
