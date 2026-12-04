using UnityEngine;

namespace Aethoria.Fx
{
    // 몬스터 머리 위에 잠깐 뜨는 "!"(네크로시아를 알아챔) / "?"(놓침) 표시.
    // 톡 튀어나오듯 커졌다가 제 크기로 돌아오고, 머리를 따라다니며 살짝 들썩이다 위로 떠오르며 사라진다.
    // 그림 없이 TextMesh 글자에 어두운 테두리(네 방향으로 밀어 겹친 글자)를 둘러 그린다.
    public class AlertMark : MonoBehaviour
    {
        private const float Life = 0.95f;
        private const float PopTime = 0.16f;
        private const int SortingOrder = 60; // 몬스터·이펙트 위, 데미지 숫자(100) 아래

        private static readonly Color AlertColor = new Color(1f, 0.82f, 0.2f);
        private static readonly Color LostColor = new Color(0.78f, 0.86f, 1f);
        private static readonly Color OutlineColor = new Color(0.12f, 0.05f, 0.08f);

        private Transform target;
        private SpriteRenderer targetRenderer;
        private Collider2D targetCollider;
        private float age;
        private float lastTop;
        private TextMesh[] layers;
        private Color[] baseColors;
        private Vector3 baseScale;

        // previous: 같은 몬스터에 이미 떠 있던 표시(있으면 지우고 새로 띄운다).
        public static AlertMark Show(Transform target, bool alert, AlertMark previous = null)
        {
            if (previous != null) Destroy(previous.gameObject);
            if (target == null) return null;

            var go = new GameObject(alert ? "AlertMark" : "LostMark");
            var mark = go.AddComponent<AlertMark>();
            mark.Build(target, alert ? "!" : "?", alert ? AlertColor : LostColor, alert ? 1f : 0.85f);
            return mark;
        }

        private void Build(Transform owner, string glyph, Color color, float size)
        {
            target = owner;
            targetRenderer = owner.GetComponent<SpriteRenderer>();
            foreach (var c in owner.GetComponents<Collider2D>()) if (!c.isTrigger) { targetCollider = c; break; }
            // 몬스터 밑에 두지 않는다: 몬스터 그림은 방향에 따라 크기·뒤집힘이 바뀌어 글자가 같이 찌그러진다.
            // 대신 매 프레임 머리 위로 따라간다(몬스터가 죽어 사라지면 같이 지운다).
            var offsets = new[] { new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(0f, 1f), Vector2.zero };
            layers = new TextMesh[offsets.Length];
            baseColors = new Color[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                bool face = i == offsets.Length - 1;
                var child = new GameObject(face ? "Face" : "Outline");
                child.transform.SetParent(transform, false);
                child.transform.localPosition = (Vector3)(offsets[i] * 0.03f) + new Vector3(0f, 0f, face ? -0.01f : 0f);
                var text = child.AddComponent<TextMesh>();
                text.text = glyph;
                text.fontSize = 64;
                text.characterSize = 0.07f * size;
                text.fontStyle = FontStyle.Bold;
                text.anchor = TextAnchor.LowerCenter;
                text.alignment = TextAlignment.Center;
                text.color = face ? color : OutlineColor;
                child.GetComponent<MeshRenderer>().sortingOrder = SortingOrder + (face ? 1 : 0);
                layers[i] = text;
                baseColors[i] = text.color;
            }
            baseScale = Vector3.one;
            lastTop = HeadTop();
            Place(0f);
        }

        private float HeadTop()
        {
            // 그림 칸은 위아래 여백이 몬스터마다 달라서, 몸 충돌체 윗면을 먼저 쓴다.
            if (targetCollider != null && targetCollider.enabled) return targetCollider.bounds.max.y + 0.15f;
            if (targetRenderer != null && targetRenderer.sprite != null) return targetRenderer.bounds.max.y;
            return target != null ? target.position.y + 1.5f : lastTop;
        }

        private void LateUpdate()
        {
            if (target == null) { Destroy(gameObject); return; }
            age += Time.deltaTime;
            if (age >= Life) { Destroy(gameObject); return; }

            // 공격 모션 중에는 그림 칸이 커져서 머리 위치가 튈 수 있어, 위치는 천천히 따라간다.
            lastTop = Mathf.Lerp(lastTop, HeadTop(), 1f - Mathf.Exp(-Time.deltaTime * 10f));
            Place(age);

            // 톡: 0 → 1.35배 → 1배. 끝 0.3초 동안 옅어진다.
            float scale = age < PopTime
                ? Mathf.Lerp(0.2f, 1.35f, age / PopTime)
                : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((age - PopTime) / 0.12f));
            transform.localScale = baseScale * scale;
            float alpha = Mathf.Clamp01((Life - age) / 0.3f);
            for (int i = 0; i < layers.Length; i++)
            {
                var c = baseColors[i];
                c.a *= alpha;
                layers[i].color = c;
            }
        }

        private void Place(float t)
        {
            float bob = Mathf.Sin(t * 14f) * 0.04f * Mathf.Clamp01(1f - t * 2f);
            float rise = Mathf.Max(0f, t - 0.6f) * 0.8f;
            float x = target != null ? target.position.x : transform.position.x;
            transform.position = new Vector3(x, lastTop + 0.12f + bob + rise, 0f);
        }
    }
}
