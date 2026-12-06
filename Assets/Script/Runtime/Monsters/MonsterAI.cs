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
    // 처음에는 제자리 근처를 느릿느릿 서성이다가, 네크로시아가 가까이 오거나 공격하면 머리 위에 "!"를 띄우고
    // 움찔 뛰어오른 뒤 쫓아온다. 아주 멀리 떨어진 채 한참 지나면 "?"를 띄우고 그 자리에서 다시 서성인다.
    // 한 마리가 알아채면 근처 동료들도 잠깐 뒤에 줄줄이 "!"를 띄우며 따라 알아챈다(동료 경보 — 한 다리만 건넌다).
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

        // ---- 발견 ----
        private const float NoticeRangeX = 7.5f;   // 이 가로 거리 안에 들어오면 알아챈다(화면 절반쯤)
        private const float NoticeRangeY = 3.2f;   // 위아래로 이보다 멀면(다른 층) 못 알아챈다
        private const float LoseRangeX = 15f;      // 쫓다가 이보다 멀어진 채
        private const float LoseDelay = 3f;        // 이만큼 지나면 놓친다
        private const float StartleDuration = 0.42f;
        private const float WanderRadius = 3f;        // 처음 자리에서 좌우로 이만큼까지 서성인다
        private const float WanderSpeedRatio = 0.5f;  // 쫓을 때 속도의 절반으로 느긋하게
        private bool alerted;
        private float startleUntil;
        private float lostTimer;
        private Vector2 home;
        private float wanderTargetX;
        private float wanderPauseUntil;
        private float wanderLastX, wanderStuckTime;
        private Aethoria.Fx.AlertMark mark;
        private float allyAlertAt = -1f;            // 동료 경보로 알아챌 시각(없으면 -1)
        private const float AllyAlertRangeX = 5.5f;
        private const float AllyAlertRangeY = 2.5f;

        private static readonly System.Collections.Generic.List<MonsterAI> All = new System.Collections.Generic.List<MonsterAI>();
        public bool IsAlerted => alerted;

        // ---- 돌진 같은 따로 붙인 패턴(MonsterChargeAttack)이 잠깐 몸을 넘겨받을 때 ----
        public bool ExternalControl { get; set; }
        public bool IsBusy => isAttacking || Time.time < staggerUntil || Time.time < startleUntil;
        public Character Target => target;
        public bool LedgeAhead(float direction) => IsLedgeAhead(direction);

        // ---- 맵 입구 안전지대(2026-12-06) ----
        // 문·포탈로 맵에 들어온 자리 바로 앞에 몬스터가 서 있다가 들어오자마자 맞는 일이 많았다. 맵을 지을 때
        // 들어온 자리를 받아 두고(SetEntryPoint), 그 프레임에 생긴 몬스터가 안전지대 안이면 바깥 땅으로 옮긴다.
        // 서성일 때도 안전지대로는 걸어 들어오지 않고, 들어온 직후 잠깐은 알아채지 않는다(쫓아온 뒤에는 막지 않는다).
        private const float EntrySafeX = 5.5f;
        private const float EntrySafeY = 3f;
        private const float EntryNoticeGrace = 1f;
        private static Vector2 entryPoint;
        private static int entryFrame = -100;
        private bool entryAware;
        private float noticeAllowedAt;

        public static void SetEntryPoint(Vector2 point)
        {
            entryPoint = point;
            entryFrame = Time.frameCount;
        }

        private bool InEntryZone(float x, float y) =>
            entryAware && Mathf.Abs(x - entryPoint.x) < EntrySafeX && Mathf.Abs(y - entryPoint.y) < EntrySafeY;

        private void Start()
        {
            if (Time.frameCount - entryFrame > 3 || monster.IsMinigameOpponent) return;
            entryAware = true;
            noticeAllowedAt = Time.time + EntryNoticeGrace;
            Vector2 p = transform.position;
            if (!InEntryZone(p.x, p.y)) return;
            float away = Mathf.Sign(p.x - entryPoint.x);
            if (away == 0f) away = 1f;
            for (int step = 0; step < 14; step++)
            {
                float dist = EntrySafeX + 0.5f + step * 0.75f;
                for (int side = 0; side < 2; side++)
                {
                    float x = entryPoint.x + (side == 0 ? away : -away) * dist;
                    if (!TryFindGround(x, p.y, out float groundY)) continue;
                    var spot = new Vector3(x, groundY + 0.02f, transform.position.z);
                    transform.position = spot;
                    body.position = spot;
                    home = spot;
                    wanderTargetX = x;
                    return;
                }
            }
        }

        private static readonly RaycastHit2D[] GroundHits = new RaycastHit2D[8];
        private static readonly Collider2D[] OverlapHits = new Collider2D[8];

        // x 자리에서 지금 높이(y) 근처의 밟을 땅을 찾고, 몸이 들어갈 자리가 비어 있으면 true.
        private bool TryFindGround(float x, float y, out float groundY)
        {
            groundY = y;
            var box = GetComponent<BoxCollider2D>();
            int count = Physics2D.RaycastNonAlloc(new Vector2(x, y + 1.5f), Vector2.down, GroundHits, 3f);
            bool found = false;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var c = GroundHits[i].collider;
                if (!IsSolid(c, box)) continue;
                float gy = GroundHits[i].point.y;
                if (Mathf.Abs(gy - y) > 1.2f || GroundHits[i].distance <= 0f) continue;
                if (Mathf.Abs(gy - y) < best) { best = Mathf.Abs(gy - y); groundY = gy; found = true; }
            }
            if (!found) return false;
            Vector2 size = box != null ? box.size : new Vector2(1f, 1f);
            int overlaps = Physics2D.OverlapBoxNonAlloc(new Vector2(x, groundY + size.y * 0.5f + 0.08f), size * 0.9f, 0f, OverlapHits);
            for (int i = 0; i < overlaps; i++)
                if (IsSolid(OverlapHits[i], box)) return false;
            return true;
        }

        private static bool IsSolid(Collider2D c, Collider2D self) =>
            c != null && c != self && !c.isTrigger && c.GetComponent<Monster>() == null && c.GetComponent<Character>() == null;

        // 서성이는 목적지가 안전지대 안이면 안전지대 끝으로 밀어낸다.
        private float KeepOutOfEntry(float x)
        {
            if (!InEntryZone(x, transform.position.y)) return x;
            float side = Mathf.Sign(transform.position.x - entryPoint.x);
            if (side == 0f) side = 1f;
            return entryPoint.x + side * EntrySafeX;
        }

        // pos 근처(가로 range 안)에 네크로시아를 쫓는 몬스터가 있으면 true(방치 연출이 전투 중엔 켜지지 않게).
        public static bool AnyAlertedNear(Vector2 pos, float range)
        {
            foreach (var ai in All)
            {
                if (ai == null || !ai.alerted || ai.monster == null || ai.monster.IsDead) continue;
                if (Mathf.Abs(ai.transform.position.x - pos.x) <= range) return true;
            }
            return false;
        }

        private void OnEnable() => All.Add(this);
        // AI를 꺼 두면(대사·연출 중 SetAIs 등) 하던 공격과 걸음도 그 자리에서 멈춘다. 예전엔 속도가 남아 계속 미끄러져 오고,
        // 휘두르던 공격 코루틴이 끝까지 돌아 대사 중에 맞았다.
        private void OnDisable()
        {
            All.Remove(this);
            StopAllCoroutines();
            isAttacking = false;
            if (attackAnimator != null) attackAnimator.Stop();
            if (body != null) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        }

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
            home = transform.position;
            wanderTargetX = home.x;
            wanderPauseUntil = Time.time + Random.Range(0.2f, 1.2f);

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
            if (mark != null) Destroy(mark.gameObject);
        }

        private void HandleDamaged(Monster _, float __)
        {
            // 알아채기 전에 맞으면 곧바로 알아챈다(움찔 뛰는 대신 맞아서 밀려나는 경직이 그 자리를 대신한다).
            if (!alerted && !monster.IsDead && !monster.IsMinigameOpponent) Alert(startle: false);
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

            if (ExternalControl) return;

            if (isAttacking)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }

            float distance = target.transform.position.x - transform.position.x;
            float height = target.transform.position.y - transform.position.y;

            if (!alerted)
            {
                if (Time.time < noticeAllowedAt) { Wander(); return; }
                if (Mathf.Abs(distance) <= NoticeRangeX && Mathf.Abs(height) <= NoticeRangeY) Alert(startle: true);
                else if (allyAlertAt > 0f && Time.time >= allyAlertAt) Alert(startle: true, fromAlly: true);
                else { Wander(); return; }
            }

            // 알아챈 직후: 잠깐 멈춰 플레이어 쪽을 본다(움찔 뛰는 동안).
            if (Time.time < startleUntil)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                spriteRenderer.flipX = distance < 0f;
                return;
            }

            // 너무 멀어진 채 한참 지나면 놓친다.
            if (Mathf.Abs(distance) > LoseRangeX)
            {
                lostTimer += Time.fixedDeltaTime;
                if (lostTimer >= LoseDelay) { LoseTrack(); return; }
            }
            else lostTimer = 0f;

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

        private void Alert(bool startle, bool fromAlly = false)
        {
            alerted = true;
            lostTimer = 0f;
            allyAlertAt = -1f;
            if (monster.IsMinigameOpponent) return;
            if (!fromAlly) WarnAllies();
            mark = Aethoria.Fx.AlertMark.Show(transform, true, mark);
            Aethoria.Fx.ProceduralAudio.PlayCue(Aethoria.Fx.Cue.Alert, 0.8f);
            if (!startle) return;
            startleUntil = Time.time + StartleDuration;
            // 땅에 서 있으면 깜짝 놀라 살짝 뛰어오른다.
            if (Mathf.Abs(body.linearVelocity.y) < 0.1f) body.linearVelocity = new Vector2(0f, 3.2f);
        }

        // 근처에서 아직 모르는 동료들에게 알린다. 가까운 동료부터 조금씩 늦게 알아챈다.
        private void WarnAllies()
        {
            Vector2 me = transform.position;
            foreach (var ai in All)
            {
                if (ai == null || ai == this || ai.alerted || ai.allyAlertAt > 0f) continue;
                if (ai.monster == null || ai.monster.IsDead || ai.monster.IsMinigameOpponent) continue;
                Vector2 d = (Vector2)ai.transform.position - me;
                if (Mathf.Abs(d.x) > AllyAlertRangeX || Mathf.Abs(d.y) > AllyAlertRangeY) continue;
                ai.allyAlertAt = Time.time + 0.18f + Mathf.Abs(d.x) * 0.06f + Random.Range(0f, 0.15f);
            }
        }

        private void LoseTrack()
        {
            alerted = false;
            lostTimer = 0f;
            home = transform.position;
            wanderTargetX = home.x;
            wanderPauseUntil = Time.time + 1.2f; // "?" 뜬 동안은 제자리에서 두리번
            mark = Aethoria.Fx.AlertMark.Show(transform, false, mark);
            Aethoria.Fx.ProceduralAudio.PlayCue(Aethoria.Fx.Cue.Lost, 0.6f);
        }

        // 알아채기 전: 처음 자리 근처를 천천히 왔다 갔다 하며 가끔 멈춰 선다.
        private void Wander()
        {
            if (Time.time < wanderPauseUntil)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }
            float dx = wanderTargetX - transform.position.x;
            if (Mathf.Abs(dx) < 0.1f)
            {
                wanderPauseUntil = Time.time + Random.Range(0.8f, 2.2f);
                // 다음 목적지는 지금 자리에서 너무 가깝지 않은 곳으로(제자리에서 꿈틀대기만 하지 않게).
                float next = home.x + Random.Range(-WanderRadius, WanderRadius);
                if (Mathf.Abs(next - transform.position.x) < 1f) next = home.x + (transform.position.x > home.x ? -1f : 1f) * Random.Range(1.2f, WanderRadius);
                wanderTargetX = KeepOutOfEntry(next);
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }
            float direction = Mathf.Sign(dx);
            if (IsLedgeAhead(direction))
            {
                // 낭떠러지면 돌아선다.
                wanderTargetX = transform.position.x - direction * 0.6f;
                wanderPauseUntil = Time.time + Random.Range(0.6f, 1.4f);
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }
            body.linearVelocity = new Vector2(direction * moveSpeed * WanderSpeedRatio, body.linearVelocity.y);
            spriteRenderer.flipX = direction < 0f;
            // 벽이나 다른 몬스터에 막혀 제자리걸음이면 포기하고 쉬었다가 다른 곳으로 간다.
            float x = transform.position.x;
            wanderStuckTime = Mathf.Abs(x - wanderLastX) < 0.004f ? wanderStuckTime + Time.fixedDeltaTime : 0f;
            wanderLastX = x;
            if (wanderStuckTime > 0.5f)
            {
                wanderStuckTime = 0f;
                wanderTargetX = x - direction * 0.6f;
                wanderPauseUntil = Time.time + Random.Range(0.8f, 1.6f);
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
            float damage = CombatMath.IncomingDamage(monster.Attack, target.Stats.defense);
            target.TakeDamage(damage, transform.position);
        }
    }
}
