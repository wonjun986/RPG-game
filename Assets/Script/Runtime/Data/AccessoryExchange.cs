using System.Collections.Generic;
using Aethoria.Characters;

namespace Aethoria.Data
{
    // 릴리의 장신구 교환(2026-12-02, 2026-12-03 지역 파편으로 나눔). 사냥터 보물상자에서 모은 지역 파편으로
    // 그 지역의 장신구를 받는다. 어둠의 숲 파편은 숲 장신구에만, 바다 파편은 바다 장신구에만 쓸 수 있다.
    // 지역마다 비용 합계가 그 지역 상자 파편 합계(TreasureChests.TotalFragmentsIn)와 같아서, 그 지역 상자를 전부 찾아야
    // 그 지역 장신구를 다 받을 수 있다.
    //
    // 받은 장신구는 id로 기록한다(Claimed, 세이브에 저장). 파편 개수는 늘 "그 지역에서 연 상자 파편 - 그 지역에서 받은
    // 장신구 비용"으로 다시 맞춘다(Reconcile). 그래서 예전 세이브(하나뿐이던 장신구 파편)도 불러오면 지역 파편으로 바뀐다.
    public static class AccessoryExchange
    {
        public struct Offer
        {
            public ItemData Item;
            public string Region;
            public int Cost;
        }

        public static readonly Offer[] Offers =
        {
            new Offer { Item = ItemDatabase.KnightSignetRing, Region = TreasureChests.Forest, Cost = 5 },
            new Offer { Item = ItemDatabase.HunterFangNecklace, Region = TreasureChests.Plains, Cost = 9 },
            new Offer { Item = ItemDatabase.SunCrestNecklace, Region = TreasureChests.Ruins, Cost = 9 },
            new Offer { Item = ItemDatabase.BlackPearlNecklace, Region = TreasureChests.Sea, Cost = 5 },
            new Offer { Item = ItemDatabase.WaveEchoRing, Region = TreasureChests.Sea, Cost = 4 },
        };

        // 예전(2026-12-02)의 하나뿐이던 파편. 목록(ItemDatabase)에서는 뺐고, 가방에 남아 있으면 Reconcile이 치운다.
        private static readonly ItemData LegacyFragment = new ItemData { id = "accessory_fragment" };

        private static readonly HashSet<string> claimed = new();

        public static List<string> ToSave() => new List<string>(claimed);

        // claimedSaved가 false인 예전 세이브: 이미 가지고 있는 교환 장신구를 받은 것으로 본다.
        public static void Restore(List<string> saved, bool claimedSaved, Inventory inventory)
        {
            claimed.Clear();
            if (claimedSaved && saved != null)
            {
                foreach (var id in saved) claimed.Add(id);
                return;
            }
            if (inventory == null) return;
            foreach (var offer in Offers)
                if (inventory.GetCount(offer.Item.id) > 0) claimed.Add(offer.Item.id);
        }

        public static int SpentIn(string region)
        {
            int n = 0;
            foreach (var offer in Offers) if (offer.Region == region && claimed.Contains(offer.Item.id)) n += offer.Cost;
            return n;
        }

        // 가방의 지역 파편 개수를 "그 지역에서 연 상자 파편 - 그 지역에서 쓴 파편"으로 맞춘다. 불러오기 직후에 부른다.
        public static void Reconcile(Inventory inventory)
        {
            if (inventory == null) return;
            int legacy = inventory.GetCount(LegacyFragment.id);
            if (legacy > 0) inventory.TryRemoveItem(LegacyFragment, legacy);
            foreach (var region in TreasureChests.Regions)
            {
                var fragment = TreasureChests.FragmentOf(region);
                int target = TreasureChests.OpenedFragmentsIn(region) - SpentIn(region);
                if (target < 0) target = 0;
                int have = inventory.GetCount(fragment.id);
                if (have < target) inventory.AddItem(fragment, target - have);
                else if (have > target) inventory.TryRemoveItem(fragment, have - target);
            }
        }

        public static ItemData FragmentOf(Offer offer) => TreasureChests.FragmentOf(offer.Region);

        public static int Have(Inventory inventory, Offer offer)
            => inventory != null ? inventory.GetCount(FragmentOf(offer).id) : 0;

        public static bool Owns(Inventory inventory, Offer offer)
            => claimed.Contains(offer.Item.id) || (inventory != null && inventory.GetCount(offer.Item.id) > 0);

        public static bool CanExchange(Inventory inventory, Offer offer)
            => inventory != null && !Owns(inventory, offer) && Have(inventory, offer) >= offer.Cost;

        public static bool TryExchange(Inventory inventory, Offer offer)
        {
            if (!CanExchange(inventory, offer)) return false;
            if (!inventory.TryRemoveItem(FragmentOf(offer), offer.Cost)) return false;
            claimed.Add(offer.Item.id);
            inventory.AddItem(offer.Item);
            return true;
        }
    }
}
