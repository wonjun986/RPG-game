using System.Collections;
using UnityEngine;

namespace Aethoria.Characters
{
    // 앞부분(intro)을 한 번 재생한 뒤 뒷부분(loopFrom~끝)을 반복하다가, Release()하면 옅어지며 사라지는 범용 이펙트.
    // 따라갈 대상(follow)을 주면 매 프레임 그 발밑(+offset)에 붙는다. E 사슬 결계의 바닥 문양·사슬 속박이 쓴다.
    public class IntroLoopEffect : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Sprite[] frames;
        private int loopFrom;
        private float frameTime;
        private float alpha = 1f;
        private Transform follow;
        private Vector3 followOffset;
        private bool releasing;

        public bool HasFrames => frames != null && frames.Length > 0;
        public SpriteRenderer Renderer => sr;

        // 그림이 없으면 null.
        public static IntroLoopEffect Create(string name, Sprite[] frames, Vector2 position, int loopFrom, float frameTime, int sortingOrder)
        {
            if (frames == null || frames.Length == 0) return null;
            var go = new GameObject(name);
            go.transform.position = position;
            var fx = go.AddComponent<IntroLoopEffect>();
            fx.sr = go.AddComponent<SpriteRenderer>();
            fx.sr.sortingOrder = sortingOrder;
            fx.sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(fx.sr.sprite != null ? fx.sr.sprite.texture : null); // 마력 빛이라 조명과 상관없이 밝게
            fx.frames = frames;
            fx.loopFrom = Mathf.Clamp(loopFrom, 0, frames.Length - 1);
            fx.frameTime = Mathf.Max(0.01f, frameTime);
            fx.sr.sprite = frames[0];
            fx.StartCoroutine(fx.Play());
            return fx;
        }

        public void Follow(Transform target, Vector3 offset)
        {
            follow = target;
            followOffset = offset;
            LateUpdate();
        }

        public void SetAlpha(float a)
        {
            alpha = a;
            if (sr != null && !releasing) sr.color = new Color(1f, 1f, 1f, alpha);
        }

        private void LateUpdate()
        {
            if (follow != null) transform.position = follow.position + followOffset;
        }

        private IEnumerator Play()
        {
            int i = 0;
            while (true)
            {
                sr.sprite = frames[i];
                yield return new WaitForSeconds(frameTime);
                i++;
                if (i >= frames.Length) i = loopFrom;
            }
        }

        public void Release(float fade)
        {
            if (releasing) return;
            releasing = true;
            StartCoroutine(FadeOut(fade));
        }

        private IEnumerator FadeOut(float fade)
        {
            float start = alpha;
            for (float t = 0f; t < fade; t += Time.deltaTime)
            {
                if (sr != null) sr.color = new Color(1f, 1f, 1f, start * (1f - t / fade));
                yield return null;
            }
            Destroy(gameObject);
        }

        public static Sprite[] LoadSorted(string path)
        {
            var loaded = Resources.LoadAll<Sprite>(path);
            if (loaded == null) return new Sprite[0];
            System.Array.Sort(loaded, (a, b) => string.CompareOrdinal(a.name, b.name));
            return loaded;
        }
    }
}
