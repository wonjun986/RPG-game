using System.Collections;
using UnityEngine;
using Aethoria.Fx;

namespace Aethoria.Monsters
{
    // 황금 브레스 보강 이펙트(2026-12-06): 구슬을 모을 때 입가의 금빛 소용돌이, 쏘는 동안 입의 섬광과 착탄점의 폭발,
    // 빔이 쓸고 지나간 땅에 남는 그을음. 빔 그림(SandDragonBeam)은 착탄 폭발이 칸 끝에서 잘려 있어서 그 위를 착탄 폭발이 덮는다.
    internal static class SandDragonBeamFx
    {
        private const string GatherPath = "Art/Effects/SandBeamGather";   // 8장: 점점 조여 드는 소용돌이
        private const string MuzzlePath = "Art/Effects/SandBeamMuzzle";   // 8장: 커짐(0~2) → 맥동(3~5) → 줄어듦(6~7)
        private const string ImpactPath = "Art/Effects/SandBeamImpact";   // 8장: 번쩍(0) → 솟음(1~3) → 불기둥(3~5) → 흩어짐(6~7)
        private const string ScorchPath = "Art/Effects/SandBeamScorch";   // 6장: 불붙은 땅 → 식어 가는 그을음

        private static Sprite[] gather, muzzle, impact, scorch;

        public static Sprite[] Gather => Load(ref gather, GatherPath);
        public static Sprite[] Muzzle => Load(ref muzzle, MuzzlePath);
        public static Sprite[] Impact => Load(ref impact, ImpactPath);
        public static Sprite[] Scorch => Load(ref scorch, ScorchPath);

        private static Sprite[] Load(ref Sprite[] cache, string path)
        {
            if (cache != null && cache.Length > 0 && cache[0] != null) return cache;
            cache = Resources.LoadAll<Sprite>(path);
            System.Array.Sort(cache, (a, b) => string.CompareOrdinal(a.name, b.name));
            return cache;
        }

        public static SpriteRenderer Make(string name, Sprite[] frames, Vector2 position, int order)
        {
            if (frames.Length == 0) return null;
            return FxUtil.MakeSprite(name, frames[0], position, Color.white, order);
        }

        // 처음부터 loopStart 전까지는 한 번씩, 그 뒤로는 loopStart~loopEnd를 되풀이한다.
        public static Sprite Looping(Sprite[] frames, float t, float interval, int loopStart, int loopEnd)
        {
            int step = Mathf.Max(0, (int)(t / interval));
            loopEnd = Mathf.Min(loopEnd, frames.Length - 1);
            loopStart = Mathf.Clamp(loopStart, 0, loopEnd);
            if (step < loopStart) return frames[step];
            return frames[loopStart + (step - loopStart) % (loopEnd - loopStart + 1)];
        }

        // 빔이 지나간 땅의 그을음 한 조각. 모래룡과 상관없이 혼자 타오르다 식어서 사라진다.
        public static void SpawnScorch(Vector2 groundPoint, int order)
        {
            var frames = Scorch;
            if (frames.Length == 0) return;
            var renderer = FxUtil.MakeSprite("SandBeamScorch", frames[0], groundPoint, Color.white, order);
            renderer.flipX = Random.value < 0.5f;
            renderer.gameObject.AddComponent<ScorchMark>().Begin(frames);
        }

        private class ScorchMark : MonoBehaviour
        {
            private Sprite[] frames;

            public void Begin(Sprite[] sprites)
            {
                frames = sprites;
                StartCoroutine(Run());
            }

            private IEnumerator Run()
            {
                var renderer = GetComponent<SpriteRenderer>();
                // 한동안 불꽃이 일렁이다가(0·1장을 번갈아) 한 장씩 식어 간다.
                for (float t = 0f; t < 0.7f; t += Time.deltaTime)
                {
                    renderer.sprite = frames[Mathf.Min((int)(t / 0.09f) % 2, frames.Length - 1)];
                    yield return null;
                }
                for (int i = 1; i < frames.Length; i++)
                {
                    renderer.sprite = frames[i];
                    yield return new WaitForSeconds(0.32f);
                }
                for (float f = 0f; f < 0.5f; f += Time.deltaTime)
                {
                    renderer.color = new Color(1f, 1f, 1f, 1f - f / 0.5f);
                    yield return null;
                }
                Destroy(gameObject);
            }
        }
    }
}
