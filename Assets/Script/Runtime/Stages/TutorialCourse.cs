using System.Collections.Generic;
using UnityEngine;
using Aethoria.Characters;

namespace Aethoria.Stages
{
    // 튜토리얼 숲 코스에 놓는 장애물들. 조작을 "해 보자"고 시키는 대신, 길을 막는 것을 넘으며 자연스럽게 익히게 한다.
    //   쓰러진 통나무(높이 1.0) — 한 번 점프(최고 약 1.6)로 넘는다.
    //   거목 더미(높이 2.2) — 한 번 점프로는 못 오르고, 이단 점프(최고 약 3.2)로 넘는다.
    //   붉은 가시덤불(BloodThornWall, 높이 4.3) — 점프로는 못 넘고, 무적인 대시로만 뚫고 지나간다.
    // 통나무 그림은 숲 장치의 썩은 나뭇가지 그림을 눕혀 쓰고, 그림이 없으면 갈색 사각형을 그린다.
    public static class TutorialCourse
    {
        private const string LogArt = "Art/Props/ForestDevices/forest_rotten_branch";
        private static readonly Color LogFallback = new Color(0.28f, 0.19f, 0.15f);

        public readonly struct Obstacle
        {
            public readonly float Left, Right;
            public Obstacle(float left, float right) { Left = left; Right = right; }
        }

        public static Obstacle FallenLog(Transform root, float x, int floorY)
        {
            const float width = 2.6f, height = 1.0f;
            SolidBox(root, "FallenLog", x, floorY, width, height);
            LogPicture(root, "FallenLogArt", new Vector2(x, floorY - 0.12f), width + 0.5f, height + 0.25f, 0f, -4);
            return new Obstacle(x - width / 2f, x + width / 2f);
        }

        // 한 덩어리 충돌체로 만든다(아래 통나무만 따로 밟을 수 있으면 거기서 한 번 더 뛰어 이단 점프 없이 넘어 버린다).
        public static Obstacle LogPile(Transform root, float x, int floorY)
        {
            const float width = 2.4f, height = 2.2f;
            SolidBox(root, "LogPile", x, floorY, width, height);
            LogPicture(root, "LogPileBottom", new Vector2(x, floorY - 0.1f), width + 0.7f, 1.3f, 0f, -4);
            LogPicture(root, "LogPileTop", new Vector2(x + 0.15f, floorY + 0.95f), width + 0.4f, 1.3f, -4f, -3);
            return new Obstacle(x - width / 2f, x + width / 2f);
        }

        private static void SolidBox(Transform root, string name, float x, int floorY, float width, float height)
        {
            var go = new GameObject(name, typeof(BoxCollider2D));
            go.transform.SetParent(root);
            go.transform.position = new Vector3(x, floorY + height / 2f, 0f);
            go.GetComponent<BoxCollider2D>().size = new Vector2(width, height);
        }

        private static void LogPicture(Transform root, string name, Vector2 bottom, float width, float height, float angle, int order)
        {
            var sr = RoomArt.Sized(root, name, LogArt, bottom, width, height, Color.white, order);
            if (sr == null) sr = RoomArt.Rect(root, name, bottom + Vector2.up * height * 0.45f, new Vector2(width * 0.92f, height * 0.8f), LogFallback, order);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        // 가시 한 가닥: 아래가 넓고 위로 뾰족한 흰 삼각형(피벗 아래 가운데, 폭 0.25 x 높이 1유닛). 색은 쓰는 쪽에서 입힌다.
        private static Sprite spike;

        public static Sprite SpikeSprite
        {
            get
            {
                if (spike != null) return spike;
                const int w = 16, h = 64;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < h; y++)
                {
                    float half = (1f - y / (float)(h - 1)) * (w / 2f);
                    for (int x = 0; x < w; x++)
                    {
                        float d = Mathf.Abs(x + 0.5f - w / 2f);
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(half - d + 0.5f)));
                    }
                }
                t.Apply();
                spike = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), h);
                return spike;
            }
        }
    }

    // 붉은 달의 가시나무: 플레이어가 다가오면 땅을 뚫고 거대한 가시나무가 솟아오른다(Erupt — Art/Props/TutorialThornTree 8장,
    // 2026-12-06. 그림이 없으면 예전처럼 코드로 그린 붉은 가시 다발). 충돌체가 아니라 영역으로만 판정해서,
    // 대시(무적) 중에는 그대로 뚫고 지나가고, 대시가 아닐 때 닿으면 들어온 쪽으로 밀려나며 조금 아프다.
    // 튜토리얼이라 이 가시로는 쓰러지지 않는다(체력 1은 남긴다).
    public class BloodThornWall : MonoBehaviour
    {
        public const float Width = 1.1f;
        public const float Height = 4.3f;
        private const float GrowDuration = 0.56f;           // 솟는 8장(장당 0.07초). 다 솟은 뒤부터 막는다
        private const string TreePath = "Art/Props/TutorialThornTree";
        private const float TreeFrameTime = 0.07f;
        private const float BlockFromGrow = 0.3f;
        private const float TreeIdleFrameTime = 0.35f;     // 다 자란 뒤 마지막 두 장을 천천히 번갈아(숨 쉬듯)
        private const float HitDamage = 6f;
        private const float HitGap = 0.6f;

        private static readonly Color ThornDark = new Color(0.42f, 0.02f, 0.07f);
        private static readonly Color ThornBright = new Color(0.86f, 0.12f, 0.18f);

        private Character player;
        private Collider2D playerCollider;
        private Rigidbody2D playerBody;
        private CharacterSkillDash dash;
        private Vector2 center;
        private readonly List<Transform> spikes = new List<Transform>();
        private readonly List<Vector2> spikeSizes = new List<Vector2>();
        private SpriteRenderer glow;
        private SpriteRenderer tree;
        private Sprite[] treeFrames;
        private float dashFlash = -10f;   // 대시로 뚫고 지나간 순간(나무가 붉게 번쩍인다)
        private bool erupted;
        private float eruptTime;
        private float lastHit = -10f;

        public float Left => center.x - Width / 2f;
        public float Right => center.x + Width / 2f;

        // 대시 없이 부딪혀 밀려났을 때(처음 한 번만 혼잣말을 하는 데 쓴다).
        public event System.Action Blocked;

        public static BloodThornWall Spawn(Transform root, float x, int floorY, Character target)
        {
            var go = new GameObject("BloodThornWall");
            go.transform.SetParent(root);
            go.transform.position = new Vector3(x, floorY, 0f);
            var wall = go.AddComponent<BloodThornWall>();
            wall.Build(target, new Vector2(x, floorY + Height / 2f));
            return wall;
        }

        private void Build(Character target, Vector2 worldCenter)
        {
            player = target;
            playerCollider = target.GetComponent<Collider2D>();
            playerBody = target.GetComponent<Rigidbody2D>();
            dash = target.GetComponent<CharacterSkillDash>();
            center = worldCenter;

            glow = RoomArt.Dot(transform, "ThornGlow", center, 3.4f, new Color(0.9f, 0.05f, 0.1f, 0f), -4);
            glow.transform.localScale = new Vector3(2.4f, Height * 1.1f, 1f);

            treeFrames = Resources.LoadAll<Sprite>(TreePath);
            System.Array.Sort(treeFrames, (a, b) => string.CompareOrdinal(a.name, b.name));
            if (treeFrames.Length > 0)
            {
                var treeGO = new GameObject("ThornTree", typeof(SpriteRenderer));
                treeGO.transform.SetParent(transform);
                treeGO.transform.position = new Vector3(center.x, center.y - Height / 2f, 0f);
                tree = treeGO.GetComponent<SpriteRenderer>();
                tree.sprite = treeFrames[0];
                tree.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(tree.sprite.texture);
                tree.sortingOrder = 3;
                tree.enabled = false;   // 솟기 전엔 땅속에
                return;
            }

            // 같은 모양이 매번 나오도록 씨앗을 고정한다. 아래쪽은 위를 향하고, 위로 갈수록 옆으로 뻗은 가시가 섞인다.
            var rng = new System.Random(7);
            const int count = 22;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                float bx = ((float)rng.NextDouble() - 0.5f) * Width;
                float by = u * Height * 0.82f;
                float len = Mathf.Lerp(1.5f, 0.8f, u) * (0.75f + 0.5f * (float)rng.NextDouble());
                float spread = Mathf.Lerp(25f, 70f, u);
                float angle = ((float)rng.NextDouble() * 2f - 1f) * spread;

                var go = new GameObject("Thorn", typeof(SpriteRenderer));
                go.transform.SetParent(transform);
                go.transform.position = new Vector3(center.x + bx, center.y - Height / 2f + by, 0f);
                go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = TutorialCourse.SpikeSprite;
                sr.color = rng.NextDouble() < 0.3 ? ThornBright : ThornDark;
                sr.sortingOrder = 3;
                var size = new Vector2(1.1f + len * 0.6f, len);
                go.transform.localScale = new Vector3(size.x, 0f, 1f);
                spikes.Add(go.transform);
                spikeSizes.Add(size);
            }
        }

        public void Erupt()
        {
            if (erupted) return;
            erupted = true;
            eruptTime = Time.time;
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (follow != null) follow.Shake(0.35f, 0.12f);
            for (int i = 0; i < 5; i++)
                PuffFx.Spawn(transform, new Vector3(center.x + (i - 2) * 0.3f, center.y - Height / 2f + 0.1f, 0f), 0.3f, 1.4f,
                    new Color(0.85f, 0.1f, 0.12f, 0.6f), 0.6f, 1.2f, 4);
        }

        private void Update()
        {
            if (!erupted) return;

            float grow = Mathf.Clamp01((Time.time - eruptTime) / GrowDuration);
            // 끝에서 살짝 넘쳤다가 돌아오는 솟구침(EaseOutBack).
            float c = 1.7f;
            float eased = 1f + (c + 1f) * Mathf.Pow(grow - 1f, 3f) + c * Mathf.Pow(grow - 1f, 2f);
            for (int i = 0; i < spikes.Count; i++)
            {
                float sway = 1f + 0.04f * Mathf.Sin(Time.time * 3f + i);
                spikes[i].localScale = new Vector3(spikeSizes[i].x, spikeSizes[i].y * eased * sway, 1f);
            }
            // 가시나무 그림이 있으면 뒤의 붉은 빛무리는 아주 옅게만(진하면 딱딱한 타원으로 보인다). 대시로 뚫릴 때만 잠깐 달아오른다.
            float glowBase = tree != null ? 0.06f : 0.22f;
            glow.color = new Color(0.9f, 0.05f, 0.1f, grow * (glowBase + glowBase * 0.35f * Mathf.Sin(Time.time * 4f)));
            if (tree != null) AnimateTree(Time.time - eruptTime);

            // 가시나무는 솟기 시작하자마자(세 번째 장쯤, 이미 키를 넘는다) 막는다. 다 솟을 때까지 기다리면 그 틈에 지나가 버렸다.
            if (grow < BlockFromGrow || player == null || player.IsDead || playerCollider == null) return;

            var b = playerCollider.bounds;
            bool overlapping = b.max.x > Left + 0.1f && b.min.x < Right - 0.1f && b.min.y < center.y + Height / 2f;
            if (!overlapping) return;
            if (dash != null && dash.IsDashing)
            {
                // 대시로 뚫고 지나가는 중: 나무가 붉게 번쩍이고 가시 사이로 붉은 기운이 튄다(한 번만).
                if (Time.time - dashFlash > 0.5f)
                {
                    dashFlash = Time.time;
                    PuffFx.Spawn(transform, new Vector3(center.x, b.center.y, 0f), 0.25f, 1.3f, new Color(1f, 0.2f, 0.2f, 0.7f), 0.4f, 0.9f, 5);
                }
                return;
            }

            // 들어온 쪽(가운데보다 어느 쪽에 있나)으로 밀어낸다. 대시가 가운데를 넘긴 채 끝났다면 건너간 것으로 쳐 준다.
            bool fromLeft = b.center.x < center.x;
            float pivotOffset = player.transform.position.x - b.center.x;
            float targetCenter = fromLeft ? Left - b.extents.x - 0.08f : Right + b.extents.x + 0.08f;
            var p = player.transform.position;
            p.x = targetCenter + pivotOffset;
            player.transform.position = p;
            if (playerBody != null)
            {
                playerBody.position = p;
                playerBody.linearVelocity = new Vector2(0f, playerBody.linearVelocity.y);
            }

            if (Time.time - lastHit < HitGap) return;
            lastHit = Time.time;
            float damage = Mathf.Min(HitDamage, player.CurrentHp - 1f);
            if (damage > 0f) player.TakeDamage(damage, center);
            PuffFx.Spawn(transform, new Vector3(fromLeft ? Left : Right, b.center.y, 0f), 0.2f, 1.1f, new Color(1f, 0.15f, 0.15f, 0.7f), 0.35f, 0.6f, 5);
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (follow != null) follow.Shake(0.15f, 0.08f);
            Blocked?.Invoke();
        }

        // 솟는 8장을 한 번 재생한 뒤 마지막 두 장을 천천히 번갈아 숨 쉬게 한다. 대시로 뚫리면 잠깐 붉게 달아오른다.
        private void AnimateTree(float age)
        {
            tree.enabled = true;
            int count = treeFrames.Length;
            int frame = (int)(age / TreeFrameTime);
            if (frame >= count) frame = count - 2 + (int)((age - count * TreeFrameTime) / TreeIdleFrameTime) % 2;
            tree.sprite = treeFrames[Mathf.Clamp(frame, 0, count - 1)];
            float flash = Mathf.Clamp01(1f - (Time.time - dashFlash) / 0.35f);
            tree.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.45f), flash);
            if (flash > 0f) glow.color = new Color(0.95f, 0.1f, 0.12f, Mathf.Max(glow.color.a, 0.3f * flash));
        }
    }

    // 튜토리얼 끝의 복선: 붉은 기운에 물든 기사의 검은 그림자가 숲 저편을 천천히 지나가다 사라진다(2장 '숲의 기사들').
    // 몬스터가 아니라 그림만 있는 연출이다. 기사 걷기 그림(오른쪽을 본다)을 검게 칠하고 눈에 붉은 빛을 단다.
    public class KnightSilhouette : MonoBehaviour
    {
        private const string WalkPath = "Art/Monsters/Knight/Walk";
        private const float FrameRate = 12f; // 8장 걷기(2026-11-30 새 기사 그림)
        private const float WalkSpeed = 0.9f;
        private const float FadeIn = 0.6f;
        private const float FadeOut = 0.9f;
        private const float MaxAlpha = 0.88f;

        private SpriteRenderer body;
        private SpriteRenderer eye;
        private Sprite[] frames;
        private float born;
        private float life;

        public static KnightSilhouette Spawn(Transform root, Vector3 feet, float lifeSeconds)
        {
            var go = new GameObject("KnightSilhouette", typeof(SpriteRenderer));
            go.transform.SetParent(root);
            go.transform.position = feet;
            var s = go.AddComponent<KnightSilhouette>();
            s.body = go.GetComponent<SpriteRenderer>();
            s.body.sortingOrder = -6;
            s.frames = Resources.LoadAll<Sprite>(WalkPath);
            System.Array.Sort(s.frames, (a, b) => FrameNumber(a.name).CompareTo(FrameNumber(b.name)));
            if (s.frames.Length > 0) s.body.sprite = s.frames[0];
            else
            {
                // 그림이 없으면 사람 키만 한 검은 기둥으로 대신한다.
                s.body.sprite = RoomArt.Square;
                go.transform.localScale = new Vector3(0.6f, 1.6f, 1f);
            }
            s.eye = RoomArt.Dot(go.transform, "Eye", feet + new Vector3(0.08f, 1.5f, 0f), 0.28f, new Color(1f, 0.15f, 0.15f, 0f), -5);
            s.born = Time.time;
            s.life = lifeSeconds;
            s.SetAlpha(0f);
            return s;
        }

        private static int FrameNumber(string name)
        {
            int i = name.LastIndexOf('_');
            return i >= 0 && int.TryParse(name.Substring(i + 1), out int n) ? n : 0;
        }

        private void SetAlpha(float a)
        {
            body.color = new Color(0.07f, 0.02f, 0.05f, a);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
            if (eye != null) eye.color = new Color(1f, 0.15f, 0.15f, a / MaxAlpha * pulse);
        }

        private void Update()
        {
            float age = Time.time - born;
            if (age >= life)
            {
                Destroy(gameObject);
                return;
            }
            transform.position += Vector3.right * (WalkSpeed * Time.deltaTime);
            if (frames != null && frames.Length > 0) body.sprite = frames[Mathf.FloorToInt(age * FrameRate) % frames.Length];
            float a = Mathf.Min(Mathf.Clamp01(age / FadeIn), Mathf.Clamp01((life - age) / FadeOut)) * MaxAlpha;
            SetAlpha(a);
        }
    }
}
