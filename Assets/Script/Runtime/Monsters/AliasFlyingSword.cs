using System.Collections;
using UnityEngine;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Combat;

namespace Aethoria.Monsters
{
    // 알리아스 패턴 "마검 소환"(2026-12-07)의 떠오른 마검 한 자루.
    // 알리아스 가슴께에서 솟아 자기 자리(부채꼴)로 떠오른 뒤 칼끝을 바깥으로 향한 채 둥실거리다가,
    // Fire를 받으면 네크로시아 쪽으로 칼끝을 돌리고(추적) → 방향을 굳히고 붉은 경고선을 띄운 뒤 → 그 방향으로 쏘아진다.
    // 땅에 닿으면 꽂혀서 잠깐 남았다가 사라지고, 맵 밖으로 나가면 지워진다. 네크로시아는 한 번만 맞는다.
    // 그림은 종막 의식의 마검(Art/Effects/AliasRitualSword)을 작게 줄여 쓴다. 칼끝이 아래, 기준점이 칼끝 근처(아래 12%)라
    // 이 오브젝트의 위치가 곧 칼끝이다.
    public class AliasFlyingSword : MonoBehaviour
    {
        private const float AppearTime = 0.3f;
        private const float BobAmplitude = 0.08f;
        private const float BobSpeed = 3.2f;
        private const float TrackTime = 0.35f;     // 칼끝이 네크로시아를 따라 도는 시간
        private const float LockTime = 0.3f;       // 방향을 굳히고 경고선을 띄워 두는 시간
        private const float PullBack = 0.25f;      // 쏘기 직전 살짝 뒤로 당기는 거리
        private const float Speed = 17f;
        private const float HitRadius = 0.35f;
        private const float StuckTime = 0.45f;
        private const float TrailInterval = 0.025f;
        private const float TrailFade = 0.16f;
        private const float WarnWidth = 0.4f;
        private const float WarnMaxLength = 20f;

        private SpriteRenderer spriteRenderer;
        private Vector2 anchor;
        private float groundY;
        private float attack;
        private float damageMultiplier;
        private bool firing;
        private bool hitPlayer;
        private float bobPhase;
        private float fullScale;

        public bool Firing => firing;

        public static AliasFlyingSword Spawn(Sprite sprite, Vector2 from, Vector2 anchor, Vector2 outward, float scale,
            float groundY, float attack, float damageMultiplier, float bobPhase, Transform parent)
        {
            var go = new GameObject("AliasFlyingSword");
            go.transform.SetParent(parent, false); // 스테이지와 함께 지워지게
            go.transform.position = from;
            go.transform.rotation = RotationFor(outward);
            go.transform.localScale = Vector3.zero;
            var sword = go.AddComponent<AliasFlyingSword>();
            sword.spriteRenderer = go.AddComponent<SpriteRenderer>();
            sword.spriteRenderer.sprite = sprite;
            sword.spriteRenderer.sortingOrder = 5;
            sword.anchor = anchor;
            sword.groundY = groundY;
            sword.attack = attack;
            sword.damageMultiplier = damageMultiplier;
            sword.bobPhase = bobPhase;
            sword.fullScale = scale;
            sword.StartCoroutine(sword.Appear(from, scale));
            return sword;
        }

        // 그림은 칼끝이 아래(-Y)를 본다. 칼끝이 direction을 보게 돌린다.
        private static Quaternion RotationFor(Vector2 direction)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f;
            return Quaternion.Euler(0f, 0f, angle);
        }

        private Vector2 TipDirection => -(Vector2)transform.up;

        private IEnumerator Appear(Vector2 from, float scale)
        {
            for (float t = 0f; t < AppearTime; t += Time.deltaTime)
            {
                float k = t / AppearTime;
                float ease = 1f - (1f - k) * (1f - k);
                transform.position = Vector2.Lerp(from, anchor, ease);
                transform.localScale = Vector3.one * (scale * ease);
                spriteRenderer.color = new Color(1f, 1f, 1f, k);
                yield return null;
            }
            transform.position = anchor;
            transform.localScale = Vector3.one * scale;
            spriteRenderer.color = Color.white;
            // 둥실거린다(Fire를 받을 때까지).
            for (float t = 0f; !firing; t += Time.deltaTime)
            {
                transform.position = anchor + Vector2.up * (Mathf.Sin((t + bobPhase) * BobSpeed) * BobAmplitude);
                yield return null;
            }
        }

        public void Fire(Character target)
        {
            if (firing) return;
            firing = true;
            StopAllCoroutines();
            StartCoroutine(FireRoutine(target));
        }

        private IEnumerator FireRoutine(Character target)
        {
            transform.localScale = Vector3.one * fullScale; // 다 떠오르기 전에 쏘아도 제 크기로
            spriteRenderer.color = Color.white;

            // 1) 칼끝이 네크로시아를 따라 돈다.
            Quaternion startRotation = transform.rotation;
            for (float t = 0f; t < TrackTime; t += Time.deltaTime)
            {
                if (target != null && !target.IsDead)
                    transform.rotation = Quaternion.Slerp(startRotation, RotationFor(AimAt(target)), Mathf.SmoothStep(0f, 1f, t / TrackTime));
                yield return null;
            }

            // 2) 방향을 굳히고, 날아갈 길에 붉은 경고선 + 살짝 뒤로 당긴다.
            Vector2 direction = target != null && !target.IsDead ? AimAt(target) : TipDirection;
            transform.rotation = RotationFor(direction);
            Vector2 start = transform.position;
            float length = PathLength(start, direction);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Aethoria.Fx.DangerFx.Area(start + direction * (length * 0.5f), new Vector2(length, WarnWidth), LockTime, angle, 6);
            for (float t = 0f; t < LockTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / LockTime);
                transform.position = start - direction * (PullBack * k);
                yield return null;
            }

            // 3) 쏘아진다.
            SfxPlayer.TryPlay(SfxPlayer.AliasSwordFall, 0.6f);
            Rect map = GameBootstrap.CurrentMapBounds;
            float trailTimer = 0f;
            while (true)
            {
                Vector2 pos = (Vector2)transform.position + direction * (Speed * Time.deltaTime);
                if (pos.y <= groundY)
                {
                    // 땅에 닿은 지점에서 멈춘다(지나친 만큼 되돌린다).
                    float back = direction.y < -0.01f ? (groundY - pos.y) / -direction.y : 0f;
                    transform.position = pos - direction * back;
                    CheckHit();
                    yield return Stick();
                    yield break;
                }
                transform.position = pos;
                CheckHit();
                if (pos.x < map.xMin - 3f || pos.x > map.xMax + 3f || pos.y > map.yMax + 3f)
                {
                    Destroy(gameObject);
                    yield break;
                }
                trailTimer -= Time.deltaTime;
                if (trailTimer <= 0f)
                {
                    trailTimer = TrailInterval;
                    SpawnTrail();
                }
                yield return null;
            }
        }

        // 네크로시아 몸 가운데(발 위 0.75)를 노린다.
        private Vector2 AimAt(Character target)
        {
            Vector2 to = (Vector2)target.transform.position + Vector2.up * 0.75f - (Vector2)transform.position;
            return to.sqrMagnitude > 0.001f ? to.normalized : Vector2.down;
        }

        // 경고선 길이: 땅에 닿는 곳까지(위로 쏘면 맵 끝까지).
        private float PathLength(Vector2 start, Vector2 direction)
        {
            float length = WarnMaxLength;
            if (direction.y < -0.01f) length = Mathf.Min(length, (start.y - groundY) / -direction.y);
            Rect map = GameBootstrap.CurrentMapBounds;
            if (direction.x > 0.01f) length = Mathf.Min(length, (map.xMax - start.x) / direction.x);
            else if (direction.x < -0.01f) length = Mathf.Min(length, (start.x - map.xMin) / -direction.x);
            return Mathf.Max(0.5f, length);
        }

        private void CheckHit()
        {
            if (hitPlayer) return;
            foreach (var hit in Physics2D.OverlapCircleAll(transform.position, HitRadius))
            {
                var character = hit.GetComponent<Character>();
                if (character == null || character.IsDead) continue;
                hitPlayer = true;
                float damage = CombatMath.Finish(CombatMath.IncomingBase(attack, character.Stats.defense) * damageMultiplier);
                character.TakeDamage(damage, transform.position);
                return;
            }
        }

        // 땅에 꽂혀 보랏빛 고리를 한 번 퍼뜨리고, 잠깐 남았다가 흐려지며 사라진다.
        private IEnumerator Stick()
        {
            ShockwaveBurst.Play(this, transform.position, null, new ShockwaveBurst.Settings
            {
                rings = 1, interval = 0f, duration = 0.35f, maxSize = 1.6f, squash = 0.35f,
                ringColor = new Color(0.75f, 0.45f, 1f, 0.8f), flashColor = new Color(0f, 0f, 0f, 0f), sortingOrder = 4,
            });
            yield return new WaitForSeconds(StuckTime);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                spriteRenderer.color = new Color(1f, 1f, 1f, 1f - t / 0.3f);
                yield return null;
            }
            Destroy(gameObject);
        }

        // 날아가는 동안 보랏빛 잔상을 남긴다.
        private void SpawnTrail()
        {
            var go = new GameObject("AliasFlyingSwordTrail");
            go.transform.SetParent(transform.parent, false);
            go.transform.SetPositionAndRotation(transform.position, transform.rotation);
            go.transform.localScale = transform.localScale;
            var trail = go.AddComponent<SpriteRenderer>();
            trail.sprite = spriteRenderer.sprite;
            trail.sortingOrder = spriteRenderer.sortingOrder - 1;
            trail.color = new Color(0.7f, 0.4f, 1f, 0.45f);
            go.AddComponent<TrailFader>().Init(trail, TrailFade);
        }

        // 떠 있던 마검을 거둔다(알리아스가 쓰러지거나 패턴이 끊겼을 때).
        public void Dismiss()
        {
            if (this == null) return;
            StopAllCoroutines();
            StartCoroutine(DismissRoutine());
        }

        private IEnumerator DismissRoutine()
        {
            Color from = spriteRenderer.color;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                spriteRenderer.color = new Color(from.r, from.g, from.b, from.a * (1f - t / 0.25f));
                yield return null;
            }
            Destroy(gameObject);
        }

        private class TrailFader : MonoBehaviour
        {
            private SpriteRenderer target;
            private float duration;
            private float startAlpha;
            private float age;

            public void Init(SpriteRenderer renderer, float fade)
            {
                target = renderer;
                duration = fade;
                startAlpha = renderer.color.a;
            }

            private void Update()
            {
                age += Time.deltaTime;
                var c = target.color;
                c.a = startAlpha * (1f - age / duration);
                target.color = c;
                if (age >= duration) Destroy(gameObject);
            }
        }
    }
}
