using System.Collections;
using UnityEngine;

namespace Aethoria.Characters
{
    // W스킬(움켜쥐고 내리꽂기)의 거대한 악마의 손. 바닥의 균열에서 솟아 움켜쥐고, 들어 올렸다가 내리꽂는다.
    // 그림 Resources/Art/Effects/DemonGrab 8장(발밑 = 균열이 바닥에 닿는 자리, 모든 장의 바닥 높이가 같음):
    //   0 바닥에 보랏빛 균열 → 1 손톱이 튀어나옴 → 2 활짝 편 손이 솟음 → 3 손가락을 오므려 움켜쥠 →
    //   4 쥔 주먹을 끌어올림 → 5 가장 높이 든 주먹 → 6 주먹을 내리침 → 7 바닥에 꽂힌 주먹(파편)
    // 어떤 장을 언제 보일지는 CharacterSkillW가 정한다(Show). 그림이 없으면 예전 W의 옆으로 뻗는 손(DemonHand)을
    // 위로 세워 임시로 쓴다(장 번호는 그 그림 장 수에 맞춰 비례로 고른다).
    public class DemonGrabHand : MonoBehaviour
    {
        public const string Path = "Art/Effects/DemonGrab";
        private const string FallbackPath = "Art/Effects/DemonHand";
        public const int DesignedFrames = 8;

        // 장마다 쥔 자리(원본 434x432 칸 px, 균열 가운데 기준, 앞쪽 +x·위 +y). 3 = 오므린 손가락 고리 가운데, 4~7 = 주먹 가운데.
        // 잡힌 몬스터의 몸 가운데를 여기에 맞춘다.
        private static readonly Vector2[] GripPixels =
        {
            new Vector2(0f, 0f), new Vector2(0f, 40f), new Vector2(10f, 180f), new Vector2(71f, 249f),
            new Vector2(30f, 279f), new Vector2(19f, 343f), new Vector2(1f, 141f), new Vector2(5f, 67f),
        };
        private const float CanvasPixels = 432f;

        // 균열 자리에서 designedIndex 장의 쥔 자리까지(월드). height는 Create에 준 손 키.
        public static Vector2 GripOffset(int designedIndex, float sign, float height)
        {
            var p = GripPixels[Mathf.Clamp(designedIndex, 0, GripPixels.Length - 1)];
            float px = height / CanvasPixels;
            return new Vector2(sign * p.x * px, p.y * px);
        }

        private SpriteRenderer sr;
        private Sprite[] frames;
        private bool fallback;
        private float alpha = 1f;

        // ground: 균열이 바닥에 닿는 자리(월드). height: 손 그림 한 장(캔버스)의 키(유닛).
        public static DemonGrabHand Create(Vector2 ground, float sign, float height, int sortingOrder)
        {
            var go = new GameObject("DemonGrabHand");
            go.transform.position = ground;
            var hand = go.AddComponent<DemonGrabHand>();
            hand.Setup(sign, height, sortingOrder);
            return hand;
        }

        private void Setup(float sign, float height, int sortingOrder)
        {
            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null); // 보랏빛 마력이라 조명과 상관없이 밝게

            frames = LoadSorted(Path);
            if (frames.Length == 0)
            {
                frames = LoadSorted(FallbackPath);
                fallback = frames.Length > 0;
            }
            if (frames.Length == 0) return;

            if (fallback)
            {
                // 옆으로 뻗는 손(포탈이 왼쪽 끝)을 위로 세운다: 포탈이 바닥, 손끝이 하늘.
                float s = height / Mathf.Max(0.01f, frames[0].bounds.size.x);
                transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                transform.localScale = new Vector3(s, sign * s, 1f);
            }
            else
            {
                float s = height / Mathf.Max(0.01f, frames[0].bounds.size.y);
                transform.localScale = new Vector3(sign * s, s, 1f);
            }
            Show(0);
        }

        // 설계상 장 번호(0~7)를 보인다.
        public void Show(int designedIndex)
        {
            if (sr == null || frames == null || frames.Length == 0) return;
            int i = designedIndex;
            if (frames.Length != DesignedFrames)
                i = Mathf.RoundToInt(designedIndex * (frames.Length - 1) / (float)(DesignedFrames - 1));
            var next = frames[Mathf.Clamp(i, 0, frames.Length - 1)];
            if (sr.sprite != null && sr.sprite != next) SpawnCrossfade(sr.sprite);
            sr.sprite = next;
        }

        // 앞 장을 위에 겹쳐 빠르게 옅어지게 한다(장 수가 적어 솟고·쥐고·내리치는 사이가 툭툭 끊겨 보이지 않게).
        private const float CrossfadeTime = 0.05f;

        private void SpawnCrossfade(Sprite previous)
        {
            var go = new GameObject("DemonGrabCrossfade");
            go.transform.SetParent(transform, false);
            var o = go.AddComponent<SpriteRenderer>();
            o.sprite = previous;
            o.sharedMaterial = sr.sharedMaterial;
            o.sortingLayerID = sr.sortingLayerID;
            o.sortingOrder = sr.sortingOrder + 1;
            go.AddComponent<Fader>().Init(o, CrossfadeTime, 0.7f * alpha);
        }

        private class Fader : MonoBehaviour
        {
            private SpriteRenderer r;
            private float duration, t, start;

            public void Init(SpriteRenderer renderer, float time, float startAlpha)
            {
                r = renderer;
                duration = time;
                start = startAlpha;
                r.color = new Color(1f, 1f, 1f, start);
            }

            private void Update()
            {
                t += Time.unscaledDeltaTime; // 히트스톱 중에도 옅어지게
                if (r != null) r.color = new Color(1f, 1f, 1f, start * (1f - t / duration));
                if (t >= duration) Destroy(gameObject);
            }
        }

        // 꽂힌 주먹이 균열 속으로 가라앉듯 옅어지며 사라진다.
        public void Vanish(float delay, float fade)
        {
            StartCoroutine(VanishRoutine(delay, fade));
        }

        private IEnumerator VanishRoutine(float delay, float fade)
        {
            yield return new WaitForSeconds(delay);
            Vector3 start = transform.position;
            for (float t = 0f; t < fade; t += Time.deltaTime)
            {
                float k = t / fade;
                alpha = 1f - k;
                if (sr != null) sr.color = new Color(1f, 1f, 1f, alpha);
                transform.position = start + Vector3.down * (0.35f * k);
                yield return null;
            }
            Destroy(gameObject);
        }

        private static Sprite[] LoadSorted(string path)
        {
            var loaded = Resources.LoadAll<Sprite>(path);
            if (loaded == null) return new Sprite[0];
            System.Array.Sort(loaded, (a, b) => string.CompareOrdinal(a.name, b.name));
            return loaded;
        }
    }
}
