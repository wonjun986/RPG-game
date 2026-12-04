using System.Collections.Generic;
using UnityEngine;
using Aethoria.Fx;

namespace Aethoria.Stages
{
    // 어둠의 숲·광활한 평야 바닥에 앉아 있는 작은 새 떼. 다가가면 짹짹거리며 반대쪽 위로 날아오른다.
    // 엔스룸 비둘기 그림과 움직임(EnsroomPigeon)을 그대로 쓰되, 맵에 맞게 작게 줄이고 색을 입힌다
    // (밤 숲은 까마귀처럼 검게, 낮 평야는 참새처럼 갈색으로).
    // 방 크기·지형을 몰라도 되게, 플레이어 화면 바로 바깥의 땅을 아래로 쏘아 찾아서 그때그때 내려앉힌다.
    // StageRoot에 붙여 두어 방을 옮기면 같이 사라진다.
    public class FieldBirds : MonoBehaviour
    {
        private const string PigeonFolder = "Backgrounds/Parallax/Ensroom/Props/Pigeon";
        private const int MaxFlocks = 2;          // 한 번에 있는 무리 수
        private const int FlocksPerRoom = 4;      // 한 방에서 내려앉는 무리 수(다 쓰면 더 안 온다)
        private const float SpawnInterval = 1.4f;
        private const float BirdHeight = 0.6f;    // 비둘기 칸 높이 0.72~0.8보다 작게
        private const int SortingOrder = -4;      // 그림자와 같은 층: 발판·바닥 위, 캐릭터 아래

        private static Sprite[] frames;

        private Transform player;
        private Color tint;
        private int budget = FlocksPerRoom;
        private float nextSpawnTime;
        private readonly List<List<GameObject>> flocks = new List<List<GameObject>>();
        private readonly List<float> usedX = new List<float>();
        private static readonly RaycastHit2D[] Hits = new RaycastHit2D[12];

        public static void Attach(Transform stageRoot, Transform playerTransform, AmbientPreset preset)
        {
            if (stageRoot == null || playerTransform == null) return;
            if (preset != AmbientPreset.Forest && preset != AmbientPreset.Plains) return;
            if (!LoadFrames()) return;
            var birds = new GameObject("FieldBirds").AddComponent<FieldBirds>();
            birds.transform.SetParent(stageRoot, false);
            birds.player = playerTransform;
            birds.tint = preset == AmbientPreset.Forest
                ? new Color(0.3f, 0.29f, 0.36f)   // 밤 숲의 까마귀
                : new Color(0.98f, 0.82f, 0.62f); // 평야의 참새
            // 방에 들어오자마자 화면에 이미 앉아 있는 무리가 보이도록 처음 한 번은 바로 찾는다.
            birds.nextSpawnTime = Time.time + 0.3f;
        }

        private static bool LoadFrames()
        {
            if (frames != null && frames.Length >= 8) return true;
            frames = Resources.LoadAll<Sprite>(PigeonFolder);
            if (frames == null || frames.Length < 8) return false;
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return true;
        }

        private void Update()
        {
            if (player == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            float halfWidth = cam.orthographicSize * cam.aspect;

            // 멀리 떨어진 무리는 치운다.
            for (int i = flocks.Count - 1; i >= 0; i--)
            {
                var flock = flocks[i];
                flock.RemoveAll(b => b == null);
                bool far = flock.Count == 0 || Mathf.Abs(flock[0].transform.position.x - player.position.x) > halfWidth * 2f + 8f;
                if (!far) continue;
                foreach (var b in flock) if (b != null) Destroy(b);
                flocks.RemoveAt(i);
            }

            if (budget <= 0 || flocks.Count >= MaxFlocks || Time.time < nextSpawnTime) return;
            nextSpawnTime = Time.time + SpawnInterval;

            // 처음엔 화면 안쪽(가까이 오기 전) 땅도 고르고, 그다음부터는 화면 바로 바깥에서 내려앉는다.
            bool firstLook = budget == FlocksPerRoom;
            float side = Random.value < 0.5f ? -1f : 1f;
            float distance = firstLook ? Random.Range(4.5f, halfWidth - 0.5f) : Random.Range(halfWidth + 1f, halfWidth + 5f);
            float x = player.position.x + side * distance;
            foreach (float used in usedX) if (Mathf.Abs(used - x) < 3f) return;
            if (!FindGround(x, cam.transform.position.y, cam.orthographicSize, out float groundY)) return;

            budget--;
            usedX.Add(x);
            SpawnFlock(x, groundY);
        }

        // 화면 위쪽에서 아래로 쏘아 처음 만나는 밟을 수 있는 땅(움직이지 않는, 트리거가 아닌, 위를 향한 면)을 찾는다.
        private bool FindGround(float x, float camY, float orthoSize, out float groundY)
        {
            groundY = 0f;
            var origin = new Vector2(x, camY + orthoSize);
            int count = Physics2D.RaycastNonAlloc(origin, Vector2.down, Hits, orthoSize * 2.2f);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                var c = hit.collider;
                if (c == null || c.isTrigger) continue;
                if (hit.distance < 0.05f) continue;           // 벽 속에서 시작한 경우
                if (hit.normal.y < 0.7f) continue;            // 경사가 너무 가파르거나 옆면
                var rb = c.attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) continue; // 플레이어·몬스터
                if (hit.distance < best) { best = hit.distance; groundY = hit.point.y; found = true; }
            }
            if (!found) return false;
            // 땅 바로 위가 막혀 있으면(낮은 천장·벽 속) 앉히지 않는다.
            int blockers = Physics2D.OverlapPoint(new Vector2(x, groundY + 0.35f), new ContactFilter2D { useTriggers = false }, Overlaps);
            for (int i = 0; i < blockers; i++)
            {
                var rb = Overlaps[i].attachedRigidbody;
                if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return false;
            }
            return true;
        }

        private static readonly Collider2D[] Overlaps = new Collider2D[8];

        private void SpawnFlock(float x, float groundY)
        {
            var flock = new List<GameObject>();
            int count = Random.Range(2, 5);
            float cursor = x - (count - 1) * 0.25f;
            for (int i = 0; i < count; i++)
            {
                float bx = cursor + Random.Range(-0.1f, 0.1f);
                cursor += Random.Range(0.35f, 0.6f);
                // 무리 안에서도 땅 높이가 다를 수 있어 한 마리씩 다시 찾는다(못 찾으면 무리 높이).
                var cam = Camera.main;
                float y = groundY;
                if (cam != null && FindGround(bx, groundY + 1.5f - cam.orthographicSize, cam.orthographicSize, out float own)
                    && Mathf.Abs(own - groundY) < 0.6f) y = own;

                var go = new GameObject("FieldBird", typeof(SpriteRenderer));
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(bx, y - 0.02f, 0f);
                float scale = BirdHeight * Random.Range(0.88f, 1.05f) / frames[0].bounds.size.y;
                go.transform.localScale = new Vector3(scale, scale, 1f);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sortingOrder = SortingOrder;
                sr.color = tint;
                var bird = go.AddComponent<EnsroomPigeon>();
                bird.ScareRadius = Random.Range(2.2f, 3f);   // 들판 새는 조금 더 겁이 많다
                bird.FlySpeed = Random.Range(3.4f, 4.4f);
                bird.ReturnDelay = Random.Range(9f, 14f);
                bird.OnTakeOff += HandleTakeOff;
                bird.Initialize(frames, player);
                flock.Add(go);
            }
            flocks.Add(flock);
        }

        private static void HandleTakeOff()
        {
            ProceduralAudio.PlayCue(Cue.Chirp, 0.7f);
        }
    }
}
