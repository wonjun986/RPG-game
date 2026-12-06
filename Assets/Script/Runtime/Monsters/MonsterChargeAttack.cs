using System.Collections;
using UnityEngine;
using Aethoria.Characters;
using Aethoria.Combat;

namespace Aethoria.Monsters
{
    // 멧돼지 돌진(2026-12-06). 네크로시아를 알아챈 뒤 조금 떨어진 같은 층에 있으면, 가끔 일반 공격 대신 돌진한다.
    //   예비 동작 — 멈춰 서서 앞발로 땅을 긁는다(공격 2·3번째 장을 번갈아, 뒷발에 흙먼지, 몸이 조금 뒤로 물러남).
    //   돌진 — 바라보는 쪽으로 빠르게 내달린다(공격 4번째 장: 속도선이 그려진 장). 낭떠러지·벽이면 멈춘다.
    //   부딪치면 세게 들이받고(5·6번째 장, 일반 공격보다 아프다) 멈춘다. 빗나가면 미끄러지며 멈춰 서서 잠깐 숨을 고른다(7·8번째 장).
    // 돌진 전용 그림이 없어 기존 공격 8장을 나눠 쓴다. 돌진하는 동안은 MonsterAI가 몸을 넘겨준다(ExternalControl).
    // 대시 무적 중이면 Character.TakeDamage가 알아서 막는다.
    [RequireComponent(typeof(MonsterAI))]
    public class MonsterChargeAttack : MonoBehaviour
    {
        private const string WindClip = "charge_wind";
        private const string DashClip = "charge_dash";
        private const string HitClip = "charge_hit";
        private const string SkidClip = "charge_skid";

        private float minRange = 3.2f;          // 이보다 가까우면 그냥 일반 공격
        private float maxRange = 8.5f;          // 이보다 멀면 돌진하지 않는다
        private float windUp = 0.7f;
        private float speed = 9f;
        private float maxDistance = 8f;
        private float maxTime = 1.0f;
        private float damageMultiplier = 1.5f;
        private float cooldownMin = 4.5f, cooldownMax = 7f;
        private float recover = 0.7f;           // 빗나가고 숨을 고르는 시간(이 틈에 때리라는 뜻)

        private MonsterAI ai;
        private Monster monster;
        private Rigidbody2D body;
        private SpriteRenderer spriteRenderer;
        private BoxCollider2D box;
        private MonsterAttackSpriteAnimator attackAnimator;
        private float nextChargeAt;
        private Coroutine routine;

        public bool IsCharging => routine != null;

        private void Awake()
        {
            ai = GetComponent<MonsterAI>();
            monster = GetComponent<Monster>();
            body = GetComponent<Rigidbody2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            box = GetComponent<BoxCollider2D>();
            attackAnimator = GetComponent<MonsterAttackSpriteAnimator>();
            nextChargeAt = Time.time + Random.Range(1.5f, 3f); // 알아채자마자 곧장 돌진하지는 않는다
        }

        private void Start()
        {
            // 공격 8장: 1 노려봄 · 2 머리 낮춤 · 3 앞발 긁기(흙먼지) · 4 돌진(속도선) · 5·6 들이받아 쳐올림 · 7·8 미끄러져 멈춤.
            var f = attackAnimator != null ? attackAnimator.Frames : null;
            if (f == null || f.Length < 8) { enabled = false; return; }
            attackAnimator.AddClip(WindClip, new[] { f[1], f[2] });
            attackAnimator.AddClip(DashClip, new[] { f[3] });
            attackAnimator.AddClip(HitClip, new[] { f[4], f[5], f[6] });
            attackAnimator.AddClip(SkidClip, new[] { f[6], f[7] });
        }

        private void OnDisable() => Abort();

        private void FixedUpdate()
        {
            if (routine != null || Time.time < nextChargeAt) return;
            if (!ai.enabled || !ai.IsAlerted || ai.IsBusy || monster.IsDead || monster.IsImmobilized || monster.IsMinigameOpponent) return;
            var target = ai.Target;
            if (target == null || target.IsDead) return;
            Vector2 d = target.transform.position - transform.position;
            if (Mathf.Abs(d.x) < minRange || Mathf.Abs(d.x) > maxRange || Mathf.Abs(d.y) > 1f) return;
            if (Mathf.Abs(body.linearVelocity.y) > 0.1f) return; // 땅에 서 있을 때만
            routine = StartCoroutine(Charge(Mathf.Sign(d.x), target));
        }

        private IEnumerator Charge(float dir, Character target)
        {
            ai.ExternalControl = true;
            spriteRenderer.flipX = dir < 0f;

            // ---- 예비 동작: 앞발로 땅을 긁으며 뒤로 살짝 물러난다 ----
            attackAnimator.PlayClipLoop(WindClip, 0.3f);
            Vector2 feet = new Vector2(transform.position.x - dir * (box != null ? box.size.x * 0.45f : 0.7f), transform.position.y + 0.1f);
            Aethoria.Fx.FxUtil.Burst(feet, Dust(10, dir));
            for (float t = 0f; t < windUp; t += Time.fixedDeltaTime)
            {
                if (ShouldAbort()) { Abort(); yield break; }
                body.linearVelocity = new Vector2(-dir * 0.6f, body.linearVelocity.y);
                if (t > windUp * 0.5f && t - Time.fixedDeltaTime <= windUp * 0.5f) Aethoria.Fx.FxUtil.Burst(feet, Dust(8, dir));
                yield return new WaitForFixedUpdate();
            }

            // ---- 돌진 ----
            attackAnimator.PlayClipLoop(DashClip, 0.2f);
            float startX = transform.position.x;
            float lastX = startX;
            float stuck = 0f;
            float dustTimer = 0f;
            bool hit = false;
            for (float t = 0f; t < maxTime; t += Time.fixedDeltaTime)
            {
                if (ShouldAbort()) { Abort(); yield break; }
                if (ai.LedgeAhead(dir)) break;
                body.linearVelocity = new Vector2(dir * speed, body.linearVelocity.y);
                dustTimer -= Time.fixedDeltaTime;
                if (dustTimer <= 0f)
                {
                    dustTimer = 0.08f;
                    Aethoria.Fx.FxUtil.Burst(new Vector2(transform.position.x - dir * 0.6f, transform.position.y + 0.1f), Dust(3, dir));
                }
                if (!target.IsDead && Touching(target))
                {
                    float damage = CombatMath.IncomingDamage(monster.Attack * damageMultiplier, target.Stats.defense);
                    target.TakeDamage(damage, transform.position);
                    hit = true;
                    break;
                }
                float x = transform.position.x;
                if (Mathf.Abs(x - startX) >= maxDistance) break;
                stuck = Mathf.Abs(x - lastX) < 0.01f ? stuck + Time.fixedDeltaTime : 0f; // 벽에 막힘
                lastX = x;
                if (stuck > 0.08f) break;
                yield return new WaitForFixedUpdate();
            }

            // ---- 마무리: 맞혔으면 쳐올리고, 빗나갔으면 미끄러지며 멈춰 숨을 고른다 ----
            if (hit)
            {
                var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
                if (follow != null) follow.Shake(0.18f, 0.12f);
                attackAnimator.PlayClip(HitClip, 0.45f);
                for (float t = 0f; t < 0.45f; t += Time.fixedDeltaTime)
                {
                    if (ShouldAbort()) { Abort(); yield break; }
                    body.linearVelocity = new Vector2(dir * speed * 0.15f * (1f - t / 0.45f), body.linearVelocity.y);
                    yield return new WaitForFixedUpdate();
                }
            }
            else
            {
                attackAnimator.PlayClipAndHold(SkidClip, 0.4f);
                for (float t = 0f; t < recover; t += Time.fixedDeltaTime)
                {
                    if (ShouldAbort()) { Abort(); yield break; }
                    float k = Mathf.Clamp01(1f - t / 0.3f);
                    body.linearVelocity = new Vector2(dir * speed * 0.45f * k, body.linearVelocity.y);
                    if (t < 0.3f && Random.value < 0.35f)
                        Aethoria.Fx.FxUtil.Burst(new Vector2(transform.position.x + dir * 0.4f, transform.position.y + 0.1f), Dust(2, -dir));
                    yield return new WaitForFixedUpdate();
                }
            }
            Finish();
        }

        private bool ShouldAbort() => monster.IsDead || monster.IsImmobilized || !ai.enabled;

        private bool Touching(Character target)
        {
            Vector2 d = target.transform.position - transform.position;
            float reach = (box != null ? box.size.x * 0.5f : 0.8f) + 0.45f;
            return Mathf.Abs(d.x) <= reach && d.y > -0.8f && d.y < 1.4f;
        }

        private void Finish()
        {
            routine = null;
            nextChargeAt = Time.time + Random.Range(cooldownMin, cooldownMax);
            if (attackAnimator != null) attackAnimator.Stop();
            if (body != null) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            if (ai != null) ai.ExternalControl = false;
        }

        private void Abort()
        {
            if (routine != null) StopCoroutine(routine);
            if (routine == null && (ai == null || !ai.ExternalControl)) return;
            Finish();
        }

        private Aethoria.Fx.FxUtil.BurstSpec Dust(int count, float dir) => new Aethoria.Fx.FxUtil.BurstSpec
        {
            count = count, lifeMin = 0.35f, lifeMax = 0.7f, speedMin = 0.8f, speedMax = 2.2f,
            sizeMin = 0.25f, sizeMax = 0.5f, sizeEnd = 1.8f, gravity = -0.05f, drag = 2f,
            arcStart = dir > 0f ? 120f : 0f, arc = 60f, radius = 0.15f,
            colorA = new Color(0.55f, 0.45f, 0.32f, 0.55f), colorB = new Color(0.7f, 0.62f, 0.48f, 0.45f),
            sortingOrder = spriteRenderer.sortingOrder + 1,
        };
    }
}
