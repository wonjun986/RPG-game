using System.Collections.Generic;
using UnityEngine;
using Aethoria.Characters;
using Aethoria.Data;
using Aethoria.Monsters;
using Aethoria.Stages;

namespace Aethoria.Bootstrap
{
    // 2026-12-01 지역마다 하나씩 더한 일반 몹: 가시덩굴 늑대(어둠의 숲), 이끼뿔 멧돼지(광활한 평야),
    // 황금 사막 전갈(잊혀진 폐허), 산호 갑각 게(푸른 바다). 걷기·공격 8프레임씩(Art/Monsters/이름/Walk·Attack, 오른쪽을 봄).
    // 지역 몹 스폰 자리(xs)를 받아 원래 몹과 번갈아 세운다(짝수 번째 = 원래 몹, 홀수 번째 = 새 몹).
    // 그래서 방마다 손으로 정해 둔 자리에도 그대로 섞여 나오고, 한 마리만 서는 자리는 원래 몹이 선다.
    public static partial class GameBootstrap
    {
        private sealed class MobKind
        {
            public string Folder;           // Art/Monsters/ 아래 폴더
            public System.Func<MonsterData> Data;
            public Vector2 ColliderSize;
            public float MoveSpeed;
            public float AttackInterval;
            public float AttackDuration;    // 공격 8프레임 전체 길이
            public float HitTiming;         // 공격 모션 중 피해가 들어가는 시점(비율)
            public float ContactRange;      // 공격을 시작하는 중심 거리(그림의 앞 끝 + 플레이어 몸 절반)
            public float HealthBarWidth;
            public Color PlaceholderColor;
        }

        // 늑대: 작고 빠르고 자주 문다(덮쳐 무는 5번째 장). 멧돼지: 머리를 낮췄다 들이받는 6번째 장.
        // 전갈: 단단하고 꼬리 찌르기가 4번째 장. 게: 가장 단단하고 느리며 집게를 내려찍는 4~5번째 장.
        private static readonly MobKind ThornWolf = new MobKind
        {
            Folder = "Wolf", Data = ThornWolfData, ColliderSize = new Vector2(1.2f, 0.9f),
            MoveSpeed = 2.3f, AttackInterval = 1.0f, AttackDuration = 0.7f, HitTiming = 0.56f, HealthBarWidth = 1.2f, ContactRange = 1.6f,
            PlaceholderColor = new Color(0.35f, 0.1f, 0.15f),
        };

        private static readonly MobKind MossBoar = new MobKind
        {
            Folder = "Boar", Data = MossBoarData, ColliderSize = new Vector2(1.7f, 1.1f),
            MoveSpeed = 1.3f, AttackInterval = 1.6f, AttackDuration = 0.9f, HitTiming = 0.62f, HealthBarWidth = 1.3f, ContactRange = 1.8f,
            PlaceholderColor = new Color(0.4f, 0.3f, 0.2f),
        };

        private static readonly MobKind GoldenScorpion = new MobKind
        {
            Folder = "Scorpion", Data = GoldenScorpionData, ColliderSize = new Vector2(1.8f, 1.1f),
            MoveSpeed = 1.6f, AttackInterval = 1.4f, AttackDuration = 0.85f, HitTiming = 0.45f, HealthBarWidth = 1.4f, ContactRange = 1.9f,
            PlaceholderColor = new Color(0.8f, 0.65f, 0.25f),
        };

        private static readonly MobKind CoralCrab = new MobKind
        {
            Folder = "Crab", Data = CoralCrabData, ColliderSize = new Vector2(1.7f, 1.1f),
            MoveSpeed = 1.1f, AttackInterval = 1.7f, AttackDuration = 0.95f, HitTiming = 0.5f, HealthBarWidth = 1.4f, ContactRange = 1.75f,
            PlaceholderColor = new Color(0.2f, 0.45f, 0.45f),
        };

        // ---- 지역 몹 섞어 세우기 ----
        private static void SpawnForestMobs(Transform parent, int floorY, IEnumerable<float> xs)
        {
            SplitAlternate(xs, out var original, out var added);
            SpawnKnights(parent, floorY, original);
            SpawnMobKind(parent, ThornWolf, _ => floorY, added);
        }

        private static void SpawnPlainsMobs(Transform parent, int floorY, IEnumerable<float> xs)
        {
            SplitAlternate(xs, out var original, out var added);
            SpawnSlimes(parent, floorY, original);
            SpawnMobKind(parent, MossBoar, _ => floorY, added);
        }

        private static void SpawnRuinsMobs(Transform parent, System.Func<float, float> groundYAt, IEnumerable<float> xs)
        {
            SplitAlternate(xs, out var original, out var added);
            SpawnColossi(parent, groundYAt, original);
            SpawnMobKind(parent, GoldenScorpion, groundYAt, added);
        }

        private static void SpawnSeaMobs(Transform parent, int floorY, IEnumerable<float> xs)
        {
            SplitAlternate(xs, out var original, out var added);
            SpawnSeaSpirits(parent, floorY, original);
            SpawnMobKind(parent, CoralCrab, _ => floorY, added);
        }

        private static void SplitAlternate(IEnumerable<float> xs, out List<float> even, out List<float> odd)
        {
            even = new List<float>();
            odd = new List<float>();
            int i = 0;
            foreach (var x in xs) (i++ % 2 == 0 ? even : odd).Add(x);
        }

        private static void SpawnMobKind(Transform parent, MobKind kind, System.Func<float, float> groundYAt, IEnumerable<float> xs)
        {
            var data = kind.Data();
            foreach (var x in xs)
            {
                var go = new GameObject(kind.Folder);
                go.transform.position = new Vector3(x, groundYAt(x), 0f);
                go.transform.SetParent(parent);
                go.AddComponent<SpriteRenderer>();
                go.AddComponent<CharacterPlaceholderVisual>().Configure(kind.PlaceholderColor, 32, 24);

                var collider = go.AddComponent<BoxCollider2D>();
                collider.size = kind.ColliderSize;
                collider.offset = new Vector2(0f, kind.ColliderSize.y * 0.5f);

                go.AddComponent<Rigidbody2D>();
                go.AddComponent<MonsterWalkSpriteAnimator>().Configure($"Art/Monsters/{kind.Folder}/Walk");
                go.AddComponent<MonsterAttackSpriteAnimator>().Configure($"Art/Monsters/{kind.Folder}/Attack", kind.AttackDuration);
                go.AddComponent<Monster>().AssignData(data);
                go.AddComponent<MonsterAI>().Configure(kind.MoveSpeed, kind.AttackInterval, kind.HitTiming, kind.ContactRange);
                if (kind == MossBoar) go.AddComponent<MonsterChargeAttack>(); // 멧돼지: 떨어져 있으면 가끔 돌진(2026-12-06)
                go.AddComponent<MonsterHealthBar>().Configure(newWidth: kind.HealthBarWidth, newVerticalOffset: 0.15f);
            }
        }

        // 릴리의 리듬 대결 상대로 만들 때(CreateMinigameOpponent).
        private static MonsterData ConfigureMinigameMob(GameObject go, MobKind kind)
        {
            go.AddComponent<MonsterWalkSpriteAnimator>().Configure($"Art/Monsters/{kind.Folder}/Walk");
            go.AddComponent<MonsterAttackSpriteAnimator>().Configure($"Art/Monsters/{kind.Folder}/Attack", kind.AttackDuration);
            return kind.Data();
        }

        // ---- 능력치 (같은 지역 원래 몹과 비슷한 수준, GameBootstrap.Spawning의 기준과 같은 계산) ----
        // 멧돼지: 평야라 슬라임보다 조금 질기고 아프다(들이받기 약 7).
        private static MonsterData MossBoarData()
        {
            var data = ScriptableObject.CreateInstance<MonsterData>();
            data.monsterName = "이끼뿔 멧돼지";
            data.level = 2;
            data.maxHp = 65f;
            data.attack = 4f;
            data.defense = 2f;
            data.expReward = 15;
            data.goldReward = 11;
            return data;
        }

        // 늑대: 기사보다 체력은 낮지만 빠르고 자주 문다(한 번 약 9).
        private static MonsterData ThornWolfData()
        {
            var data = ScriptableObject.CreateInstance<MonsterData>();
            data.monsterName = "가시덩굴 늑대";
            data.level = 2;
            data.maxHp = 50f;
            data.attack = 6f;
            data.defense = 2f;
            data.expReward = 22;
            data.goldReward = 16;
            return data;
        }

        // 전갈: 콜로서스보다 덜 질기지만 꼬리 한 방이 조금 더 아프다(약 11).
        private static MonsterData GoldenScorpionData()
        {
            var data = ScriptableObject.CreateInstance<MonsterData>();
            data.monsterName = "황금 사막 전갈";
            data.level = 4;
            data.maxHp = 95f;
            data.attack = 9f;
            data.defense = 6f;
            data.expReward = 38;
            data.goldReward = 28;
            return data;
        }

        // 게: 심해 정령보다 단단하고 질기지만 느리다(집게 한 방 약 11).
        private static MonsterData CoralCrabData()
        {
            var data = ScriptableObject.CreateInstance<MonsterData>();
            data.monsterName = "산호 갑각 게";
            data.level = 5;
            data.maxHp = 160f;
            data.attack = 9f;
            data.defense = 9f;
            data.expReward = 50;
            data.goldReward = 35;
            return data;
        }
    }
}
