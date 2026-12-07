using UnityEngine;
using Aethoria.Data;

namespace Aethoria.Fx
{
    // 몬스터가 떨군 아이템/골드 연출. 보상 자체는 원래대로 쓰러진 순간 바로 들어가고(가방·골드), 이건 보이는 연출만 맡는다.
    //  - 아이템: 아이콘이 튀어 올랐다가 바닥에 통통 튀고, 등급 색 빛기둥이 선다. 잠시 뒤 플레이어 쪽으로 빨려 들어온다.
    //  - 골드: 동전 몇 개가 사방으로 튀었다가 곧바로 플레이어에게 빨려 들어온다.
    public class LootFx : MonoBehaviour
    {
        public static Transform Target;

        private const float Gravity = 18f;
        private const float MagnetDelayItem = 0.9f, MagnetDelayGold = 0.45f;
        private const float MagnetRange = 3.5f;   // 이 거리 안이면 기다리지 않고 바로 끌려온다
        private const int SortingOrder = 30;

        public static Color RarityColor(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Uncommon => new Color(0.4f, 1f, 0.45f),
            ItemRarity.Rare => new Color(0.35f, 0.65f, 1f),
            ItemRarity.Epic => new Color(0.8f, 0.45f, 1f),
            ItemRarity.Legendary => new Color(1f, 0.7f, 0.2f),
            _ => new Color(0.95f, 0.95f, 0.95f),
        };

        public static void SpawnItem(Vector2 from, float floorY, ItemData item, int count = 1)
        {
            if (item == null) return;
            var icon = item.LoadIcon();
            Color color = RarityColor(item.rarity);
            for (int i = 0; i < Mathf.Clamp(count, 1, 3); i++)
            {
                var sr = FxUtil.MakeSprite("LootItem", icon != null ? icon : FxUtil.GemSprite, from, icon != null ? Color.white : color, SortingOrder + 1);
                // 아이콘 크기가 제각각이라 가로세로 큰 쪽을 0.5유닛으로 맞춘다.
                float size = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
                float scale = size > 0f ? 0.5f / size : 1f;
                sr.transform.localScale = Vector3.one * scale;

                var pillar = FxUtil.MakeSprite("LootPillar", FxUtil.PillarSprite, from, new Color(color.r, color.g, color.b, 0.55f), SortingOrder, sr.transform);
                pillar.transform.localScale = new Vector3(0.9f, 2.6f, 1f) / scale;
                pillar.transform.localPosition = new Vector3(0f, -0.25f / scale, 0f);

                var loot = sr.gameObject.AddComponent<LootFx>();
                loot.Init(new Vector2(Random.Range(-2.2f, 2.2f), Random.Range(6f, 8f)), floorY, MagnetDelayItem, scale, pillar, color, (int)item.rarity >= (int)ItemRarity.Epic);
            }
        }

        // 장비 드랍(보스 확률 드랍 등) 전용 강조 연출(2026-12-02): 평소 드랍 연출에 더해 등급 색 빛 폭발·고리·화면 흔들림과
        // "★ 영웅 장비 획득!" 배너를 띄운다. 확률로 떨어지는 장비라 떨어진 순간이 확실히 눈에 띄게 한다.
        public static void SpawnRareDrop(Vector2 from, float floorY, ItemData item)
        {
            if (item == null) return;
            SpawnItem(from, floorY, item);
            Color color = RarityColor(item.rarity);
            SkyBeam.Spawn(new Vector2(from.x, floorY), color);
            FxUtil.Burst(from, new FxUtil.BurstSpec
            {
                count = 36, lifeMin = 0.5f, lifeMax = 1.1f, speedMin = 2.5f, speedMax = 7f,
                sizeMin = 0.1f, sizeMax = 0.28f, sizeEnd = 0.1f, gravity = 0.5f, drag = 2f, radius = 0.3f,
                colorA = Color.white, colorB = color, texture = FxUtil.Sparkle, sortingOrder = SortingOrder + 2,
            });
            FxUtil.Burst(from, new FxUtil.BurstSpec
            {
                count = 2, lifeMin = 0.5f, lifeMax = 0.7f, speedMin = 0f, speedMax = 0.05f,
                sizeMin = 1.6f, sizeMax = 2.2f, sizeEnd = 2.6f, radius = 0.01f,
                colorA = new Color(color.r, color.g, color.b, 0.9f), colorB = new Color(1f, 1f, 1f, 0.7f),
                texture = FxUtil.Ring, sortingOrder = SortingOrder + 2,
            });
            var follow = Camera.main != null ? Camera.main.GetComponent<Aethoria.Characters.CameraFollow>() : null;
            follow?.Shake(0.25f, 0.08f);
            Aethoria.Bootstrap.SfxPlayer.TryPlay(Aethoria.Bootstrap.SfxPlayer.ItemPickup, 1f);
            string hex = ColorUtility.ToHtmlStringRGB(color);
            Aethoria.UI.ChoicePopup.Toast($"<color=#{hex}>★ {ItemData.RarityLabel(item.rarity)} 장비 획득!</color>  {item.itemName}", color, 2.4f);
        }

        public static void SpawnGold(Vector2 from, float floorY, int amount)
        {
            if (amount <= 0) return;
            int coins = Mathf.Clamp(amount / 5, 2, 8);
            for (int i = 0; i < coins; i++)
            {
                var sr = FxUtil.MakeSprite("LootGold", FxUtil.CoinSprite, from, Color.white, SortingOrder + 1);
                var loot = sr.gameObject.AddComponent<LootFx>();
                loot.Init(new Vector2(Random.Range(-2.6f, 2.6f), Random.Range(4.5f, 7f)), floorY, MagnetDelayGold + Random.Range(0f, 0.2f), 1f, null, new Color(1f, 0.85f, 0.3f), false);
            }
        }

        private Vector2 velocity;
        private float floorY;
        private float magnetDelay;
        private float age;
        private float baseScale;
        private SpriteRenderer pillar;
        private Color color;
        private bool fancy;
        private bool magnet;
        private float magnetSpeed;
        private int bounces;
        private float sparkleTimer;

        // 확률 장비 드롭의 큰 빛기둥(2026-12-08). 아이콘에 붙은 작은 기둥은 아이템이 금방 빨려 들어오며 같이 사라져서,
        // 떨어진 자리 바닥에 따로 화면 위까지 솟는 등급 색 기둥을 세운다: 가늘게 솟아 → 굵어졌다가 → 일렁이며 버티고 → 가늘어지며 사라진다.
        private class SkyBeam : MonoBehaviour
        {
            private const float Height = 12f;
            private const float Width = 1.1f;
            private const float RiseTime = 0.18f, HoldTime = 1.1f, FadeTime = 0.5f;

            private SpriteRenderer outer, core;
            private Color color;
            private float age;

            public static void Spawn(Vector2 floorPoint, Color color)
            {
                var go = new GameObject("RareDropSkyBeam");
                go.transform.position = floorPoint;
                var beam = go.AddComponent<SkyBeam>();
                beam.color = color;
                beam.outer = FxUtil.MakeSprite("Outer", FxUtil.PillarSprite, floorPoint, color, SortingOrder - 1, go.transform);
                beam.core = FxUtil.MakeSprite("Core", FxUtil.PillarSprite, floorPoint, Color.white, SortingOrder - 1, go.transform);
                beam.Apply(0f);
            }

            private void Update()
            {
                age += Time.deltaTime;
                if (age >= RiseTime + HoldTime + FadeTime) { Destroy(gameObject); return; }
                Apply(age);
            }

            private void Apply(float t)
            {
                Vector2 native = FxUtil.PillarSprite.bounds.size;
                float rise = Mathf.Clamp01(t / RiseTime);
                float fade = Mathf.Clamp01((t - RiseTime - HoldTime) / FadeTime);
                float width = Width * Mathf.Lerp(0.25f, 1f, rise * rise) * (1f - fade * 0.85f) * (1f + Mathf.Sin(t * 14f) * 0.05f);
                float height = Height * (1f - (1f - rise) * (1f - rise));
                float alpha = (1f - fade) * (0.75f + Mathf.Sin(t * 9f) * 0.1f);
                outer.transform.localScale = new Vector3(width / native.x, height / native.y, 1f);
                core.transform.localScale = new Vector3(width * 0.35f / native.x, height / native.y, 1f);
                outer.color = new Color(color.r, color.g, color.b, 0.6f * alpha);
                core.color = new Color(1f, 1f, 1f, 0.55f * alpha);
            }
        }

        private void Init(Vector2 v, float floor, float delay, float scale, SpriteRenderer pillarRenderer, Color c, bool sparkle)
        {
            velocity = v;
            floorY = floor + 0.15f;
            magnetDelay = delay;
            baseScale = scale;
            pillar = pillarRenderer;
            color = c;
            fancy = sparkle;
        }

        private void Update()
        {
            age += Time.deltaTime;
            Vector3 p = transform.position;

            if (!magnet && Target != null && (age >= magnetDelay || (age > 0.25f && Vector2.Distance(p, Target.position) < MagnetRange)) && bounces > 0)
            {
                magnet = true;
                magnetSpeed = 2f;
            }

            if (magnet && Target != null)
            {
                Vector3 goal = Target.position + new Vector3(0f, 0.6f, 0f);
                magnetSpeed += 30f * Time.deltaTime;
                transform.position = Vector3.MoveTowards(p, goal, magnetSpeed * Time.deltaTime);
                transform.localScale = Vector3.one * baseScale * Mathf.Clamp(Vector3.Distance(transform.position, goal), 0.4f, 1f);
                if (pillar != null)
                {
                    var c = pillar.color;
                    c.a = Mathf.MoveTowards(c.a, 0f, Time.deltaTime * 3f);
                    pillar.color = c;
                }
                if (Vector3.Distance(transform.position, goal) < 0.15f)
                {
                    FxUtil.Burst(goal, new FxUtil.BurstSpec
                    {
                        count = 6, lifeMin = 0.2f, lifeMax = 0.35f, speedMin = 1f, speedMax = 2f,
                        sizeMin = 0.08f, sizeMax = 0.14f, sizeEnd = 0.2f, drag = 3f,
                        colorA = color, colorB = Color.white, texture = FxUtil.Sparkle, sortingOrder = SortingOrder + 2,
                    });
                    Destroy(gameObject);
                }
                return;
            }

            if (bounces < 3 || p.y > floorY)
            {
                velocity.y -= Gravity * Time.deltaTime;
                p += (Vector3)(velocity * Time.deltaTime);
                if (p.y <= floorY && velocity.y < 0f)
                {
                    p.y = floorY;
                    bounces++;
                    velocity = new Vector2(velocity.x * 0.5f, -velocity.y * 0.42f);
                    if (bounces >= 3 || velocity.y < 0.8f) { velocity = Vector2.zero; bounces = 3; }
                }
                transform.position = p;
            }
            else
            {
                // 바닥에 떨어져 기다리는 동안 살짝 둥실거린다
                transform.position = new Vector3(p.x, floorY + Mathf.Sin(age * 4f) * 0.05f, p.z);
            }

            if (fancy)
            {
                sparkleTimer -= Time.deltaTime;
                if (sparkleTimer <= 0f)
                {
                    sparkleTimer = 0.12f;
                    FxUtil.Burst(transform.position, new FxUtil.BurstSpec
                    {
                        count = 1, lifeMin = 0.4f, lifeMax = 0.6f, speedMin = 0.2f, speedMax = 0.6f, radius = 0.25f,
                        sizeMin = 0.1f, sizeMax = 0.18f, sizeEnd = 0.1f, gravity = -0.1f,
                        colorA = color, colorB = Color.white, texture = FxUtil.Sparkle, sortingOrder = SortingOrder + 2,
                    });
                }
            }

            if (age > 6f) Destroy(gameObject); // 플레이어가 없어도 오래 남지 않게
        }
    }
}
