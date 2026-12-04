using System.Collections.Generic;

namespace Aethoria.Data
{
    // 사냥터 곳곳에 숨겨 둔 보물상자 목록과 연 기록. 상자마다 한 번만 열리고, 연 기록은 세이브에 남는다.
    // 지역마다 일반 방 곳곳(비밀방·퍼즐방·정예·전멸방 보상)과 숨겨진 포탈 너머 비밀의 장소 한 곳에 있다.
    // 상자를 맵에 놓는 건 GameBootstrap(Exploration)이 맡고, 여기는 보상과 연 기록만 갖는다 —
    // 그래서 월드맵이 맵을 짓지 않고도 지역별 "보물 n/m"을 보여 줄 수 있다.
    public static class TreasureChests
    {
        public const string Forest = "forest";
        public const string Plains = "plains";
        public const string Ruins = "ruins";
        public const string Sea = "sea";

        public sealed class Entry
        {
            public string Id;
            public string Region;
            public int Gold;
            public int EnhanceStones;
            public bool Secret; // 비밀의 장소 상자(보상이 크다)
            public int Fragments; // 지역 파편 수(2026-12-03부터 지역마다 종류가 다르다 — FragmentOf(Region))
        }

        // 보상은 지역이 깊을수록 크게. 비밀의 장소 상자는 일반 상자의 약 2.5배.
        // 지역 파편: 일반 1 / 정예·전멸방 2 / 비밀 3개. 지역마다 합계(숲 5, 평야·폐허·바다 9)가 그 지역 장신구 교환 비용 합과 같다(AccessoryExchange).
        // 예전에 넣어 둔 지역 세트 장비는 각 지역 보스가 확률로 떨어뜨린다(GameBootstrap.TryDropBossEquipment).
        private static readonly Entry[] All =
        {
            new Entry { Id = "forest_1", Region = Forest, Fragments = 1, Gold = 300, EnhanceStones = 1 },
            new Entry { Id = "forest_2", Region = Forest, Fragments = 1, Gold = 300 },
            new Entry { Id = "forest_secret", Region = Forest, Fragments = 3, Gold = 800, EnhanceStones = 3, Secret = true },
            new Entry { Id = "plains_1", Region = Plains, Fragments = 1, Gold = 400 },
            new Entry { Id = "plains_2", Region = Plains, Fragments = 1, Gold = 400, EnhanceStones = 1 },
            new Entry { Id = "plains_3", Region = Plains, Fragments = 2, Gold = 600, EnhanceStones = 2 },      // 정예(거대 독 슬라임)
            new Entry { Id = "plains_4", Region = Plains, Fragments = 2, Gold = 500 },            // 전멸방
            new Entry { Id = "plains_secret", Region = Plains, Fragments = 3, Gold = 1000, EnhanceStones = 3, Secret = true },
            new Entry { Id = "ruins_1", Region = Ruins, Fragments = 1, Gold = 700, EnhanceStones = 2 },
            new Entry { Id = "ruins_2", Region = Ruins, Fragments = 1, Gold = 700 },
            new Entry { Id = "ruins_3", Region = Ruins, Fragments = 2, Gold = 1000, EnhanceStones = 3 },       // 정예(고대 수호 거상)
            new Entry { Id = "ruins_4", Region = Ruins, Fragments = 2, Gold = 900 },             // 전멸방
            new Entry { Id = "ruins_secret", Region = Ruins, Fragments = 3, Gold = 1500, EnhanceStones = 4, Secret = true },
            new Entry { Id = "sea_1", Region = Sea, Fragments = 1, Gold = 1000, EnhanceStones = 2 },
            new Entry { Id = "sea_2", Region = Sea, Fragments = 1, Gold = 1000 },
            new Entry { Id = "sea_3", Region = Sea, Fragments = 2, Gold = 1400, EnhanceStones = 3 },          // 정예(심연의 정령)
            new Entry { Id = "sea_4", Region = Sea, Fragments = 2, Gold = 1200 },               // 전멸방
            new Entry { Id = "sea_secret", Region = Sea, Fragments = 3, Gold = 2000, EnhanceStones = 5, Secret = true },
        };

        private static readonly HashSet<string> opened = new();

        public static Entry Find(string id)
        {
            foreach (var entry in All)
            {
                if (entry.Id == id) return entry;
            }
            return null;
        }

        public static bool IsOpened(string id) => opened.Contains(id);
        public static int OpenedTotal => opened.Count;
        public static int TotalChests => All.Length;

        public static void MarkOpened(string id)
        {
            if (Find(id) != null) opened.Add(id);
        }

        public static int Total(string region)
        {
            int n = 0;
            foreach (var entry in All) if (entry.Region == region) n++;
            return n;
        }

        public static int OpenedCount(string region)
        {
            int n = 0;
            foreach (var entry in All) if (entry.Region == region && opened.Contains(entry.Id)) n++;
            return n;
        }

        public static string RegionName(string region) => region switch
        {
            Forest => "어둠의 숲",
            Plains => "광활한 평야",
            Ruins => "잊혀진 폐허",
            Sea => "푸른 바다",
            _ => region,
        };

        // 새 게임이면 null → 아무것도 연 적 없음.
        public static void Restore(List<string> saved)
        {
            opened.Clear();
            if (saved == null) return;
            foreach (var id in saved)
            {
                if (Find(id) != null) opened.Add(id);
            }
        }

        public static List<string> ToSave() => new List<string>(opened);

        public static readonly string[] Regions = { Forest, Plains, Ruins, Sea };

        // 지역마다 상자에서 나오는 파편 종류.
        public static ItemData FragmentOf(string region) => region switch
        {
            Forest => ItemDatabase.ForestFragment,
            Plains => ItemDatabase.PlainsFragment,
            Ruins => ItemDatabase.RuinsFragment,
            Sea => ItemDatabase.SeaFragment,
            _ => null,
        };

        // 지금까지 연 상자에서 나온 파편 합계 / 전체 합계(region이 null이면 모든 지역).
        public static int OpenedFragmentsIn(string region)
        {
            int n = 0;
            foreach (var entry in All) if ((region == null || entry.Region == region) && opened.Contains(entry.Id)) n += entry.Fragments;
            return n;
        }
        public static int TotalFragmentsIn(string region)
        {
            int n = 0;
            foreach (var entry in All) if (region == null || entry.Region == region) n += entry.Fragments;
            return n;
        }
        public static int OpenedFragments => OpenedFragmentsIn(null);
        public static int TotalFragments => TotalFragmentsIn(null);
    }
}
