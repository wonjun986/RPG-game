using System.Collections.Generic;
using UnityEngine;
using Aethoria.Bootstrap;
using Aethoria.Data;
using Aethoria.Fx;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 진행도에 따라 바뀌는 마을(2026-12-03). 보스를 쓰러뜨릴수록 마을(본 마을·엔스룸)이 조금씩 들뜬다.
    //   0단계: 아무 보스도 못 잡음 → 평소 그대로.
    //   1단계: 우두머리 1~2마리 → NPC 첫 마디와 입장 알림만 바뀐다.
    //   2단계: 우두머리 3~4마리 → 〃
    //   3단계: 루나벨을 쓰러뜨림(엔딩) → 축제: 하늘로 떠오르는 등불 + 가끔 터지는 불꽃놀이.
    //   (2026-12-03: 광장 축하 깃발 줄은 어색해서 모든 단계에서 뺐다.)
    // NPC(노아·엘리·릴리)의 첫 마디도 단계마다 바뀌고, 단계가 오른 뒤 처음 마을에 들어오면 한 번 알림이 뜬다.
    // 보스 처치 여부는 도감 처치 기록(Bestiary.Kills)으로 판단하므로 따로 저장할 것이 없다.
    public static class VillageMood
    {
        public struct Boss
        {
            public string Key;   // 도감 이름
            public Color Color;  // 깃발 색
        }

        public static readonly Boss[] Bosses =
        {
            new Boss { Key = "슬라임킹", Color = new Color(0.45f, 0.85f, 0.4f) },
            new Boss { Key = "알리아스", Color = new Color(0.75f, 0.18f, 0.22f) },
            new Boss { Key = "고대의 황금룡", Color = new Color(1f, 0.78f, 0.25f) },
            new Boss { Key = "아쿠아", Color = new Color(0.3f, 0.65f, 1f) },
            new Boss { Key = "루나벨", Color = new Color(0.85f, 0.15f, 0.45f) },
        };

        public static bool IsDefeated(Boss boss) => Bestiary.Kills(boss.Key) > 0
            || (boss.Key == "루나벨" && GameBootstrap.EndingSeen);

        public static bool LunabelDown => IsDefeated(Bosses[Bosses.Length - 1]);

        public static int DefeatedCount
        {
            get { int n = 0; foreach (var b in Bosses) if (IsDefeated(b)) n++; return n; }
        }

        public static int Stage
        {
            get
            {
                if (LunabelDown) return 3;
                int n = DefeatedCount;
                return n >= 3 ? 2 : n >= 1 ? 1 : 0;
            }
        }

        public static List<Color> DefeatedColors()
        {
            var list = new List<Color>();
            foreach (var b in Bosses) if (IsDefeated(b)) list.Add(b.Color);
            return list;
        }

        // NPC 첫 마디. 0단계(또는 대사가 없는 NPC)는 fallback을 그대로 돌려준다(null이면 null).
        public static string Line(string npc, string fallback)
        {
            int stage = Stage;
            if (stage == 0) return fallback;
            string line = (npc, stage) switch
            {
                ("noa", 1) => "어서 오세요! 사냥터 우두머리를 쓰러뜨렸다는 소문, 벌써 마을에 쫙 퍼졌어요.",
                ("noa", 2) => "어서 오세요, 영웅님! 요즘 손님들이 다들 네크로시아 님 이야기뿐이에요.",
                ("noa", 3) => "어서 오세요! 붉은 달이 걷힌 뒤로 가게도 마을도 활기가 넘쳐요. 다 네크로시아 님 덕분이에요.",
                ("elly", 1) => "우두머리를 잡았다며? 그 낫, 이가 좀 나갔겠는데.",
                ("elly", 2) => "요즘 대장간이 바빠. 다들 네 무용담을 듣고 무기를 손보러 오거든.",
                ("elly", 3) => "축제 덕분에 망치질에도 흥이 나네. 기념으로 아주 잘 벼려 줄게.",
                ("lily", 1) => "우두머리를 쓰러뜨렸다며? 도감에 크게 적어 뒀어!",
                ("lily", 2) => "도감이 벌써 이만큼 찼어! 네 덕분에 페이지가 모자랄 지경이야.",
                ("lily", 3) => "붉은 달이 사라졌어! 오늘따라 꽃잎도 더 많이 날리는 것 같지 않아?",
                _ => null,
            };
            return line ?? fallback;
        }

        // 고르는 줄(선택지) 위에 진행도 대사를 한 줄 얹는다. 0단계면 선택지만.
        public static string WithChoice(string npc, string choiceLine)
        {
            string line = Line(npc, null);
            return line == null ? choiceLine : line + "\n" + choiceLine;
        }

        // 단계가 오른 뒤 처음 마을에 들어왔을 때 한 번만 알린다(WorldFlags에 남아 세이브된다).
        public static void AnnounceOnEnter()
        {
            int stage = Stage;
            if (stage == 0 || WorldFlags.Has(FlagFor(stage))) return;
            for (int s = 1; s <= stage; s++) WorldFlags.Set(FlagFor(s));
            string text = stage switch
            {
                1 => "우두머리를 쓰러뜨린 소식에 마을이 들떠 있다!",
                2 => "네크로시아의 이름이 마을에 널리 퍼졌다!",
                _ => "붉은 달이 걷혔다! 마을 하늘에 축제 등불이 떠오른다.",
            };
            ChoicePopup.Toast(text, new Color(1f, 0.88f, 0.55f), 3.2f);
        }

        private static string FlagFor(int stage) => "village_mood_" + stage;
    }

    // 마을 축하 장식: 깃발 줄(garland)과 축제(등불·불꽃놀이). VillageMood.Stage에 맞춰 GameBootstrap이 세운다.
    public class VillageCelebration : MonoBehaviour
    {
        public struct Span
        {
            public float X0, Y0, X1, Y1; // 줄을 거는 두 점(월드 좌표)
            public float Sag;            // 가운데가 처지는 깊이
        }

        private const float FlagSpacing = 0.5f;
        private const float FlagWidth = 0.3f;
        private const float FlagHeight = 0.36f;

        private static Sprite whiteSprite, flagSprite;

        private readonly List<Transform> flags = new();
        private readonly List<float> flagSeeds = new();
        private readonly List<Lantern> lanterns = new();
        private bool festival;
        private float fireworkTimer = 2f;
        private float mapXMin, mapXMax, floorY;
        private int sortingOrder;

        private class Lantern
        {
            public Transform Root;
            public SpriteRenderer Glow, Core;
            public float Speed, Sway, Seed, TopY;
        }

        // spans: 예전 깃발 줄 자리(지금은 쓰지 않는다). night: 밤 마을이면 등불을 더 많이 띄운다.
        public static VillageCelebration Spawn(Transform parent, Span[] spans, float mapXMin, float mapXMax, float floorY, int sortingOrder, bool night)
        {
            int stage = VillageMood.Stage;
            // 깃발 줄은 걸지 않는다(어색해서 뺐다). 장식은 엔딩 뒤 축제(등불·불꽃놀이)만.
            if (stage < 3) return null;
            var go = new GameObject("VillageCelebration");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<VillageCelebration>();
            c.mapXMin = mapXMin;
            c.mapXMax = mapXMax;
            c.floorY = floorY;
            c.sortingOrder = sortingOrder;


            c.festival = stage >= 3;
            if (c.festival) c.BuildLanterns(night ? 12 : 8);
            return c;
        }

        private static Sprite WhiteSprite()
        {
            if (whiteSprite != null) return whiteSprite;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var white = new Color32(255, 255, 255, 255);
            tex.SetPixels32(new[] { white, white, white, white });
            tex.Apply();
            whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
            return whiteSprite;
        }

        // 아래로 뾰족한 삼각 깃발(위 가운데 피벗). 가장자리에 옅은 테두리를 넣어 천 느낌을 낸다.
        private static Sprite FlagSprite()
        {
            if (flagSprite != null) return flagSprite;
            const int w = 40, h = 48;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fromTop = (h - 1 - y) / (float)(h - 1);          // 0 = 위, 1 = 아래 끝
                float half = (1f - fromTop) * (w / 2f - 1f);            // 그 높이에서 깃발의 반폭
                float dx = Mathf.Abs(x + 0.5f - w / 2f);
                float edge = half - dx;
                float a = Mathf.Clamp01(edge);
                if (fromTop > 0.98f) a = 0f;
                float shade = edge < 2.5f || fromTop < 0.08f ? 0.78f : 1f; // 테두리·윗단은 조금 어둡게
                byte v = (byte)(255 * shade);
                px[y * w + x] = new Color32(v, v, v, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            flagSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), h / FlagHeight);
            return flagSprite;
        }

        private static Vector3 PointOn(Span s, float t)
        {
            float x = Mathf.Lerp(s.X0, s.X1, t);
            float y = Mathf.Lerp(s.Y0, s.Y1, t) - s.Sag * 4f * t * (1f - t);
            return new Vector3(x, y, 0f);
        }

        private void BuildGarland(Span span, List<Color> colors, float dim, ref int colorIndex)
        {
            float length = Mathf.Abs(span.X1 - span.X0);
            int ropeSegments = Mathf.Max(8, Mathf.CeilToInt(length * 2f));
            var ropeColor = new Color(0.32f * dim, 0.24f * dim, 0.2f * dim, 0.95f);
            for (int i = 0; i < ropeSegments; i++)
            {
                Vector3 a = PointOn(span, i / (float)ropeSegments), b = PointOn(span, (i + 1) / (float)ropeSegments);
                var seg = FxUtil.MakeSprite("Rope", WhiteSprite(), (a + b) * 0.5f, ropeColor, sortingOrder, transform);
                Vector3 d = b - a;
                seg.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                seg.transform.localScale = new Vector3(d.magnitude + 0.02f, 0.035f, 1f);
            }

            int flagCount = Mathf.Max(2, Mathf.FloorToInt(length / FlagSpacing));
            for (int i = 1; i < flagCount; i++)
            {
                Color c = colors.Count > 0 ? colors[colorIndex++ % colors.Count] : Color.white;
                c = new Color(c.r * dim, c.g * dim, c.b * dim, 1f);
                var flag = FxUtil.MakeSprite("Flag", FlagSprite(), PointOn(span, i / (float)flagCount), c, sortingOrder, transform);
                flags.Add(flag.transform);
                flagSeeds.Add(Random.Range(0f, 10f));
            }
        }

        private void BuildLanterns(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var root = new GameObject("SkyLantern").transform;
                root.SetParent(transform, false);
                var lantern = new Lantern
                {
                    Root = root,
                    Glow = FxUtil.MakeSprite("Glow", FxUtil.SoftCircleSprite, Vector3.zero, new Color(1f, 0.6f, 0.25f, 0.35f), -11, root),
                    Core = FxUtil.MakeSprite("Core", FxUtil.SoftCircleSprite, Vector3.zero, new Color(1f, 0.85f, 0.55f, 0.9f), -11, root),
                    Speed = Random.Range(0.25f, 0.5f),
                    Sway = Random.Range(0.15f, 0.35f),
                    Seed = Random.Range(0f, 10f),
                };
                lantern.Glow.transform.localScale = Vector3.one * 0.9f;
                lantern.Core.transform.localScale = Vector3.one * 0.22f;
                ResetLantern(lantern, Random.Range(0f, 1f));
                lanterns.Add(lantern);
            }
        }

        private void ResetLantern(Lantern l, float heightFraction)
        {
            var cam = Camera.main;
            float top = cam != null ? cam.transform.position.y + cam.orthographicSize + 1f : floorY + 10f;
            l.TopY = top;
            float x = Random.Range(mapXMin, mapXMax);
            float y = Mathf.Lerp(floorY + 1.5f, top, heightFraction);
            l.Root.position = new Vector3(x, y, 0f);
        }

        private void Update()
        {
            float t = Time.time;
            for (int i = 0; i < flags.Count; i++)
            {
                if (flags[i] == null) continue;
                float s = flagSeeds[i];
                flags[i].localRotation = Quaternion.Euler(0f, 0f, 7f * Mathf.Sin(t * 1.7f + s) + 3f * Mathf.Sin(t * 3.1f + s * 2f));
            }

            if (!festival) return;
            float dt = Time.deltaTime;
            foreach (var l in lanterns)
            {
                if (l.Root == null) continue;
                var p = l.Root.position;
                p.y += l.Speed * dt;
                p.x += Mathf.Sin(t * 0.6f + l.Seed) * l.Sway * dt;
                l.Root.position = p;
                float flicker = 0.85f + 0.15f * Mathf.Sin(t * 7f + l.Seed * 3f);
                l.Glow.color = new Color(1f, 0.6f, 0.25f, 0.35f * flicker);
                if (p.y > l.TopY) ResetLantern(l, 0f);
            }

            fireworkTimer -= dt;
            if (fireworkTimer <= 0f)
            {
                fireworkTimer = Random.Range(2.2f, 4.5f);
                LaunchFirework();
            }
        }

        private static readonly Color[] FireworkColors =
        {
            new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.6f), new Color(0.5f, 0.8f, 1f), new Color(0.7f, 1f, 0.6f), new Color(0.85f, 0.6f, 1f),
        };

        private void LaunchFirework()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float halfW = cam.orthographicSize * cam.aspect;
            float x = cam.transform.position.x + Random.Range(-halfW * 0.8f, halfW * 0.8f);
            float y = cam.transform.position.y + cam.orthographicSize - Random.Range(1.2f, 2.6f);
            Color a = FireworkColors[Random.Range(0, FireworkColors.Length)];
            Color b = FireworkColors[Random.Range(0, FireworkColors.Length)];
            FxUtil.Burst(new Vector3(x, y, 0f), new FxUtil.BurstSpec
            {
                count = Random.Range(36, 56), lifeMin = 0.9f, lifeMax = 1.6f, speedMin = 1.8f, speedMax = 3.6f,
                sizeMin = 0.08f, sizeMax = 0.16f, sizeEnd = 0.2f, gravity = 0.25f, drag = 1.4f, radius = 0.05f,
                colorA = a, colorB = b, texture = FxUtil.Sparkle, sortingOrder = -11,
            });
            FxUtil.Burst(new Vector3(x, y, 0f), new FxUtil.BurstSpec
            {
                count = 1, lifeMin = 0.35f, lifeMax = 0.4f, speedMin = 0f, speedMax = 0.01f,
                sizeMin = 1.6f, sizeMax = 2f, sizeEnd = 0.5f, radius = 0.01f,
                colorA = new Color(a.r, a.g, a.b, 0.45f), colorB = new Color(b.r, b.g, b.b, 0.35f),
                texture = FxUtil.SoftCircle, sortingOrder = -12,
            });
        }
    }
}
