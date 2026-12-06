using UnityEngine;

namespace Aethoria.Fx
{
    // 물가(바다 맵, 바닥 재질 Wet)에서 캐릭터·몬스터 모습이 발밑 젖은 바닥에 거꾸로 흐릿하게 비친다.
    // 같은 그림을 바닥선 기준으로 뒤집어 그리고, 푸르게 물들여 옅게 하고, 가로로 살짝 일렁이게 한다.
    // 공중에 뜨면 바닥에서 멀어질수록 옅어진다. 바닥은 매 프레임 아래로 쏘아 찾는다(움직이지 않는 충돌체만).
    // 물가가 아닌 맵에서는 아무것도 그리지 않는다(방을 옮겨 재질이 바뀌면 알아서 켜지고 꺼진다).
    public class WaterReflection : MonoBehaviour
    {
        private const float MaxAlpha = 0.3f;
        private const float FadeHeight = 2.2f;   // 바닥에서 이만큼 뜨면 다 사라진다
        private const int SortingOrder = -4;     // 그림자와 같은 층: 바닥·발판 위, 캐릭터 아래
        private static readonly Color Tint = new Color(0.62f, 0.85f, 1f);
        private static readonly RaycastHit2D[] Hits = new RaycastHit2D[8];

        private SpriteRenderer source;
        private Collider2D body;
        private SpriteRenderer mirror;
        private float seed;

        // target: 몸 그림 렌더러(플레이어는 Visual 자식, 몬스터는 자기 자신). bodyCollider: 발 위치를 잴 충돌체.
        public static WaterReflection Attach(GameObject owner, SpriteRenderer target, Collider2D bodyCollider)
        {
            if (owner == null || target == null) return null;
            var r = owner.GetComponent<WaterReflection>();
            if (r == null) r = owner.AddComponent<WaterReflection>();
            r.source = target;
            r.body = bodyCollider;
            return r;
        }

        private void Awake() => seed = Random.value * 10f;

        private void OnDestroy()
        {
            if (mirror != null) Destroy(mirror.gameObject);
        }

        private void LateUpdate()
        {
            bool wet = PlayerMotionFx.CurrentSurface == Surface.Wet;
            if (!wet || source == null || !source.enabled || source.sprite == null || !FindGround(out float groundY))
            {
                if (mirror != null) mirror.enabled = false;
                return;
            }
            if (mirror == null)
            {
                // 주인 밑에 두지 않는다(주인 크기·뒤집힘과 따로 놀아야 해서). 주인이 사라지면 OnDestroy에서 같이 지운다.
                var go = new GameObject("WaterReflection");
                mirror = go.AddComponent<SpriteRenderer>();
                mirror.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(mirror.sprite != null ? mirror.sprite.texture : null);
            }

            float feetY = body != null ? body.bounds.min.y : source.bounds.min.y;
            float height = Mathf.Max(0f, feetY - groundY);
            float fade = 1f - Mathf.Clamp01(height / FadeHeight);
            if (fade <= 0.01f) { mirror.enabled = false; return; }

            mirror.enabled = true;
            mirror.sprite = source.sprite;
            mirror.flipX = source.flipX;
            mirror.flipY = source.flipY;
            mirror.sortingLayerID = source.sortingLayerID;
            mirror.sortingOrder = SortingOrder;

            // 바닥선을 거울로 삼아 위치와 세로 크기를 뒤집는다(피벗이 어디든 정확히 대칭이 된다).
            Transform s = source.transform;
            Vector3 scale = s.lossyScale;
            float wave = 1f + Mathf.Sin((Time.time + seed) * 2.6f) * 0.025f;  // 물결에 가로로 살짝 늘었다 줄었다
            float sway = Mathf.Sin((Time.time + seed) * 1.7f) * 0.02f;
            mirror.transform.position = new Vector3(s.position.x + sway, groundY - (s.position.y - groundY) * 0.55f, s.position.z);
            mirror.transform.rotation = Quaternion.Inverse(s.rotation);
            // 젖은 바닥에 비친 모습은 세로로 눌려 보여서 절반쯤으로 줄인다(떠 있는 발판 밑으로 길게 늘어지지도 않는다).
            mirror.transform.localScale = new Vector3(scale.x * wave, -scale.y * 0.55f, scale.z);

            var c = Tint;
            c.a = MaxAlpha * fade * source.color.a;
            mirror.color = c;
        }

        private bool FindGround(out float groundY)
        {
            groundY = 0f;
            Vector2 feet = body != null
                ? new Vector2(body.bounds.center.x, body.bounds.min.y)
                : new Vector2(source.bounds.center.x, source.bounds.min.y);
            int count = Physics2D.RaycastNonAlloc(feet + Vector2.up * 0.1f, Vector2.down, Hits, FadeHeight + 0.5f);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var c = Hits[i].collider;
                if (c == null || c.isTrigger || c == body) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; groundY = Hits[i].point.y; found = true; }
            }
            return found;
        }
    }
}
