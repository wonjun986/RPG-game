namespace Aethoria.Data
{
    // 게임에 등장하는 아이템 목록. 새 아이템은 여기에 항목만 추가하면 된다.
    // 능력치 기준: 캐릭터 기본 공격력 15(레벨당 +0.5), 치명타 확률 기본 10%, 치명타 피해 기본 150%.
    // 공격력 1이 기본 데미지 0.7에 해당한다(DamageCalculation.md: (공격력 - 방어력) x 0.7 + 5).
    //
    // 밸런스 기준(아이템 점수). 중반(공격력 ~30, 치명타 ~25%/180%, 피해의 6할이 스킬)의 DPS 기여도로 환산:
    //   공격력 1 = 5점, 치명타 확률 1% = 1.2점, 스킬 피해 1% = 1점, 치명타 피해 1% = 0.4점 (기본+추가 옵션 합).
    // 목표 점수: 일반 8 / 고급 13 / 희귀 19 / 영웅 26 / 전설 34에 부위 배율을 곱한다
    //   (무기 x2.5, 상의·하의·목걸이 x1, 신발·반지 x0.85).
    // 방어력(2026-12-02 추가)은 점수와 별도로 방어구에만 붙는다: 상의·하의 일반 2 / 고급 4 / 희귀 7 / 영웅 10 / 전설 14,
    //   신발은 1 / 3 / 5 / 7 / 10. 받는 피해 = 원래 피해 x 100 / (100 + 방어력 x 2.5)(CombatMath.DefenseFactor).
    // 같은 등급이면 보스 드랍이 상점품보다 약하지 않게 두고, 상점가는 대략 점수 x 25~50골드(무기는 주력 성장이라 싸게).
    public static class ItemDatabase
    {
        public static readonly ItemData DevilNecklace = new ItemData
        {
            id = "devil_necklace",
            itemName = "악마의 목걸이",
            iconPath = "UI/Items/DevilNecklace",
            category = ItemCategory.Necklace,
            rarity = ItemRarity.Epic,
            flavorText = "어둠의 기운이 서린 목걸이.",
            description = "알리아스가 목에 걸고 있던 목걸이.\n걸고 있으면 귓가에 낮은 속삭임이 들려온다.",
            baseStats = new ItemStats { skillDamage = 12f, critDamage = 20f },
            bonusStats = new ItemStats { critChance = 5f },
            setId = "abyss_lord",
        };

        // 기본 지급 무기. 새 캐릭터의 가방에 항상 들어 있다(GameBootstrap에서 자동 지급, 장착은 플레이어가 직접).
        public static readonly ItemData ReaperScythe = new ItemData
        {
            id = "reaper_scythe",
            itemName = "사신의 낫",
            iconPath = "UI/Items/DevilScythe",
            category = ItemCategory.Weapon,
            rarity = ItemRarity.Common,
            flavorText = "네크로시아의 기본 무기.",
            description = "부러졌다가 긴 잠 속에서 다시 이어진 사신의 낫.\n예전의 빛은 아직 돌아오지 않았다.",
            baseStats = new ItemStats { attack = 3f },
        };

        // 노아의 상점 - 무기 탭.
        public static readonly ItemData WornScythe = new ItemData
        {
            id = "worn_scythe",
            iconPath = "UI/Items/WornScythe",
            itemName = "낡은 낫",
            category = ItemCategory.Weapon,
            rarity = ItemRarity.Common,
            flavorText = "오래 써서 날이 무딘 낫.",
            description = "노아의 상점 구석에 굴러다니던 낫.\n날은 무뎌도 기술을 실어 휘두르기엔 손에 잘 붙는다.",
            baseStats = new ItemStats { attack = 2f, skillDamage = 5f },
            forSale = true,
            shopPrice = 0,
        };

        public static readonly ItemData SteelScythe = new ItemData
        {
            id = "steel_scythe",
            iconPath = "UI/Items/SteelScythe",
            itemName = "강철 낫",
            category = ItemCategory.Weapon,
            rarity = ItemRarity.Uncommon,
            flavorText = "단단한 강철로 벼린 낫.",
            description = "마을 대장간에서 강철을 두드려 만든 낫.\n쉽게 이가 빠지지 않는다.",
            baseStats = new ItemStats { attack = 5f, critChance = 4f, critDamage = 5f },
            forSale = true,
            shopPrice = 800,
        };

        public static readonly ItemData SharpScythe = new ItemData
        {
            id = "sharp_scythe",
            iconPath = "UI/Items/SharpScythe",
            itemName = "예리한 낫",
            category = ItemCategory.Weapon,
            rarity = ItemRarity.Rare,
            flavorText = "날카롭게 벼려져 베기가 좋은 낫.",
            description = "숙련된 장인이 날을 몇 번이고 다시 세운 낫.\n스치기만 해도 깊게 베인다.",
            baseStats = new ItemStats { attack = 6f, critChance = 6f, critDamage = 15f },
            bonusStats = new ItemStats { attack = 1f },
            forSale = true,
            shopPrice = 2500,
        };

        // 노아의 상점 - 장비 탭.
        public static readonly ItemData VoidCrystalArmor = new ItemData
        {
            id = "void_crystal_armor",
            itemName = "공허의 자색 크리스털 갑주",
            iconPath = "UI/Items/VoidCrystalArmor",
            category = ItemCategory.Top,
            rarity = ItemRarity.Rare,
            flavorText = "공허의 결정이 박힌 갑주.",
            description = "자색 크리스털이 박힌 찢어진 망토 갑주.\n결정이 빛날 때마다 사슬에 힘이 실린다.",
            baseStats = new ItemStats { defense = 7f, critChance = 4f, skillDamage = 10f },
            bonusStats = new ItemStats { critDamage = 10f },
            setId = "void_gothic",
            forSale = true,
            shopPrice = 2200,
        };

        public static readonly ItemData GothicArmorSkirt = new ItemData
        {
            id = "gothic_armor_skirt",
            itemName = "보라빛 고딕 갑주 치마",
            iconPath = "UI/Items/GothicArmorSkirt",
            category = ItemCategory.Bottom,
            rarity = ItemRarity.Rare,
            flavorText = "보라빛 천과 가시 장식의 갑주 치마.",
            description = "겹겹이 찢긴 보라빛 천 사이로 가시 장식이 매달린 치마.\n움직일 때마다 사슬이 낮게 울린다.",
            baseStats = new ItemStats { defense = 7f, skillDamage = 8f, critDamage = 20f },
            bonusStats = new ItemStats { critChance = 3f },
            setId = "void_gothic",
            forSale = true,
            shopPrice = 2200,
        };

        // ---- 신발/반지 (노아의 상점) ----
        public static readonly ItemData LeatherBoots = new ItemData
        {
            id = "leather_boots",
            itemName = "낡은 가죽 장화",
            iconPath = "UI/Items/LeatherBoots",
            category = ItemCategory.Shoes,
            rarity = ItemRarity.Common,
            flavorText = "발에 잘 맞는 평범한 가죽 장화.",
            description = "노아가 창고에서 꺼내 온 가죽 장화.\n오래 걸어도 발이 아프지 않다.",
            baseStats = new ItemStats { defense = 1f, attack = 1f, critChance = 2f },
            forSale = true,
            shopPrice = 500,
        };

        public static readonly ItemData ShadowStepBoots = new ItemData
        {
            id = "shadow_step_boots",
            itemName = "그림자 걸음 부츠",
            iconPath = "UI/Items/ShadowStepBoots",
            category = ItemCategory.Shoes,
            rarity = ItemRarity.Rare,
            flavorText = "발소리가 그림자에 삼켜지는 부츠.",
            description = "보랏빛 가죽에 가시 장식을 두른 부츠.\n신으면 걸음마다 그림자가 발끝을 따라붙는다.",
            baseStats = new ItemStats { defense = 5f, critChance = 6f, critDamage = 15f },
            bonusStats = new ItemStats { skillDamage = 3f },
            setId = "void_gothic",
            forSale = true,
            shopPrice = 2000,
        };

        public static readonly ItemData SilverRing = new ItemData
        {
            id = "silver_ring",
            itemName = "은빛 반지",
            iconPath = "UI/Items/SilverRing",
            category = ItemCategory.Ring,
            rarity = ItemRarity.Uncommon,
            flavorText = "달빛을 머금은 은반지.",
            description = "마을 장인이 은을 두드려 만든 반지.\n끼고 있으면 손끝이 조금 더 날카로워진다.",
            baseStats = new ItemStats { critDamage = 15f },
            bonusStats = new ItemStats { critChance = 4f },
            forSale = true,
            shopPrice = 900,
        };

        public static readonly ItemData BloodOathRing = new ItemData
        {
            id = "blood_oath_ring",
            itemName = "핏빛 서약의 반지",
            iconPath = "UI/Items/BloodOathRing",
            category = ItemCategory.Ring,
            rarity = ItemRarity.Rare,
            flavorText = "붉은 보석이 맥박처럼 깜빡이는 반지.",
            description = "피로 맺은 서약이 새겨졌다는 반지.\n기술을 쓸 때마다 보석이 뜨겁게 달아오른다.",
            baseStats = new ItemStats { skillDamage = 10f, critChance = 5f },
            forSale = true,
            shopPrice = 2000,
        };

        // ---- 보스 전용 드랍 (GameBootstrap.HandleMonsterDiedForDrops) ----
        public static readonly ItemData SlimeKingRing = new ItemData
        {
            id = "slime_king_ring",
            itemName = "슬라임 왕의 반지",
            iconPath = "UI/Items/SlimeKingRing",
            category = ItemCategory.Ring,
            rarity = ItemRarity.Rare,
            flavorText = "말랑한 젤리 속에 왕관 보석이 박힌 반지.",
            description = "평야의 왕 슬라임킹의 몸속에서 나온 반지.\n손가락에 끼면 묘하게 끈적하지만 힘이 솟는다.",
            baseStats = new ItemStats { attack = 2f, critChance = 5f },
        };

        public static readonly ItemData GoldenScaleBoots = new ItemData
        {
            id = "golden_scale_boots",
            itemName = "황금 비늘 장화",
            iconPath = "UI/Items/GoldenScaleBoots",
            category = ItemCategory.Shoes,
            rarity = ItemRarity.Epic,
            flavorText = "수호룡의 비늘로 감싼 장화.",
            description = "고대의 황금룡이 쓰러지며 남긴 비늘로 지은 장화.\n발을 디딜 때마다 모래가 금빛으로 흩날린다.",
            baseStats = new ItemStats { defense = 7f, attack = 2f, critDamage = 20f },
            bonusStats = new ItemStats { critChance = 3f },
            setId = "abyss_lord",
        };

        public static readonly ItemData AbyssQueenRing = new ItemData
        {
            id = "abyss_queen_ring",
            itemName = "심해 여왕의 반지",
            iconPath = "UI/Items/AbyssQueenRing",
            category = ItemCategory.Ring,
            rarity = ItemRarity.Epic,
            flavorText = "깊은 바다의 빛이 갇힌 반지.",
            description = "물의 여왕 아쿠아가 끼고 있던 반지.\n귀에 대면 아득한 파도 소리가 들린다.",
            baseStats = new ItemStats { skillDamage = 12f, critChance = 4f },
            bonusStats = new ItemStats { critDamage = 15f },
            setId = "abyss_lord",
        };

        public static readonly ItemData CrimsonMoonScythe = new ItemData
        {
            id = "crimson_moon_scythe",
            itemName = "진홍의 달 낫",
            iconPath = "UI/Items/CrimsonMoonScythe",
            category = ItemCategory.Weapon,
            rarity = ItemRarity.Legendary,
            flavorText = "붉은 달의 마지막 빛을 벼려 낸 낫.",
            description = "루나벨이 쓰러진 자리에 남은 핏빛 결정으로 다시 벼린 낫.\n네크로시아의 손에 쥐어지자 비로소 붉은빛이 잦아들었다.",
            baseStats = new ItemStats { attack = 12f, critChance = 10f, critDamage = 30f },
            bonusStats = new ItemStats { skillDamage = 10f },
            setId = "crimson_moon",
        };

        // ==== 2026-12-01 추가 장비. 세트마다 얻는 곳을 한 지역(또는 상점)으로 묶었다. ====
        // 아이콘 그림은 아직 없어서(iconPath 자리에 그림을 넣으면 바로 뜬다) 그 전까지는 이름이 글자로 대신 보인다.

        // ---- 떠돌이 사냥꾼 세트 (초반 메인 퀘스트 보상: 슬라임 퇴치 → 장화, 슬라임킹 → 조끼, 숲 기사 토벌 → 바지, 고급) ----
        public static readonly ItemData HunterVest = new ItemData
        {
            id = "hunter_vest",
            itemName = "사냥꾼의 가죽 조끼",
            iconPath = "UI/Items/HunterVest",
            category = ItemCategory.Top,
            rarity = ItemRarity.Uncommon,
            flavorText = "주머니가 잔뜩 달린 질긴 가죽 조끼.",
            description = "평야를 떠도는 사냥꾼들이 즐겨 입는 조끼.\n화살촉과 덫이 들어가던 주머니에 이제는 포션이 들어간다.",
            baseStats = new ItemStats { defense = 4f, attack = 1f, critChance = 3f, skillDamage = 4f },
            setId = "wanderer_hunter",
        };

        public static readonly ItemData HunterPants = new ItemData
        {
            id = "hunter_pants",
            itemName = "사냥꾼의 덧댄 바지",
            iconPath = "UI/Items/HunterPants",
            category = ItemCategory.Bottom,
            rarity = ItemRarity.Uncommon,
            flavorText = "무릎에 가죽을 덧댄 튼튼한 바지.",
            description = "덤불을 헤치고 다녀도 쉽게 찢어지지 않는 바지.\n무릎을 꿇고 사냥감을 노리기 좋게 만들어졌다.",
            baseStats = new ItemStats { defense = 4f, attack = 1f, skillDamage = 4f, critDamage = 10f },
            setId = "wanderer_hunter",
        };

        public static readonly ItemData HunterBoots = new ItemData
        {
            id = "hunter_boots",
            itemName = "사냥꾼의 소리 없는 장화",
            iconPath = "UI/Items/HunterBoots",
            category = ItemCategory.Shoes,
            rarity = ItemRarity.Uncommon,
            flavorText = "밑창에 털을 대어 발소리를 죽인 장화.",
            description = "사냥감에게 들키지 않으려고 밑창에 토끼털을 댄 장화.\n조용히 다가가 한 번에 베기 좋다.",
            baseStats = new ItemStats { defense = 3f, critChance = 4f, critDamage = 15f },
            setId = "wanderer_hunter",
        };

        // ---- 숲의 기사단 세트 (알리아스 드랍, 희귀) ----
        public static readonly ItemData KnightCuirass = new ItemData
        {
            id = "knight_cuirass",
            itemName = "기사단의 검은 흉갑",
            iconPath = "UI/Items/KnightCuirass",
            category = ItemCategory.Top,
            rarity = ItemRarity.Rare,
            flavorText = "붉은 문장이 새겨진 검은 강철 흉갑.",
            description = "숲의 기사단이 입던 흉갑.\n붉은 기운이 빠져나간 지금은 그저 묵직하고 든든할 뿐이다.",
            baseStats = new ItemStats { defense = 7f, attack = 2f, critDamage = 15f },
            bonusStats = new ItemStats { critChance = 3f },
            setId = "forest_knight",
        };

        public static readonly ItemData KnightGreaves = new ItemData
        {
            id = "knight_greaves",
            itemName = "기사단의 강철 각반",
            iconPath = "UI/Items/KnightGreaves",
            category = ItemCategory.Bottom,
            rarity = ItemRarity.Rare,
            flavorText = "무릎까지 감싸는 기사단의 강철 각반.",
            description = "숲길을 행군하던 기사들이 차던 각반.\n이끼가 끼어 있지만 이음새는 아직도 단단하다.",
            baseStats = new ItemStats { defense = 7f, attack = 2f, critChance = 4f },
            bonusStats = new ItemStats { skillDamage = 4f },
            setId = "forest_knight",
        };

        public static readonly ItemData KnightSabatons = new ItemData
        {
            id = "knight_sabatons",
            itemName = "기사단의 철장화",
            iconPath = "UI/Items/KnightSabatons",
            category = ItemCategory.Shoes,
            rarity = ItemRarity.Rare,
            flavorText = "뾰족한 강철 코가 달린 기사의 장화.",
            description = "한 걸음마다 땅이 울리는 무거운 철장화.\n발을 구르며 베면 칼끝에 체중이 실린다.",
            baseStats = new ItemStats { defense = 5f, attack = 1f, critDamage = 15f },
            bonusStats = new ItemStats { critChance = 4f },
            setId = "forest_knight",
        };

        // ---- 지역 파편 교환 장신구(2026-12-03, 릴리 교환) ----
        // 어둠의 숲 파편 → 숲의 기사단 세트 반지.
        public static readonly ItemData KnightSignetRing = new ItemData
        {
            id = "knight_signet_ring",
            itemName = "기사단의 인장 반지",
            iconPath = "UI/Items/KnightSignetRing",
            category = ItemCategory.Ring,
            rarity = ItemRarity.Rare,
            flavorText = "가시 문양이 새겨진 검은 강철 반지.",
            description = "숲의 기사단 단원임을 증명하던 인장 반지.\n끼면 검을 쥔 손에 묵직한 결의가 실린다.",
            baseStats = new ItemStats { attack = 2f, critDamage = 12f },
            bonusStats = new ItemStats { critChance = 3f },
            setId = "forest_knight",
        };

        // 광활한 평야 파편 → 떠돌이 사냥꾼 세트 목걸이.
        public static readonly ItemData HunterFangNecklace = new ItemData
        {
            id = "hunter_fang_necklace",
            itemName = "사냥꾼의 송곳니 목걸이",
            iconPath = "UI/Items/HunterFangNecklace",
            category = ItemCategory.Necklace,
            rarity = ItemRarity.Rare,
            flavorText = "커다란 짐승의 송곳니를 엮은 목걸이.",
            description = "평야의 사냥꾼들이 첫 대물을 잡으면 걸던 목걸이.\n목에 걸면 사냥감의 숨소리가 또렷하게 들린다.",
            baseStats = new ItemStats { critChance = 5f, skillDamage = 6f },
            bonusStats = new ItemStats { critDamage = 12f },
            setId = "wanderer_hunter",
        };

        // ---- 사막의 왕조 세트 (고대의 황금룡 드랍 + 목걸이는 릴리 교환, 영웅) ----
        public static readonly ItemData DynastyScythe = new ItemData
        {
            id = "dynasty_scythe",
            itemName = "왕조의 황금 낫",
            iconPath = "UI/Items/DynastyScythe",
            category = ItemCategory.Weapon,
            rarity = ItemRarity.Epic,
            flavorText = "태양 문장이 새겨진 의식용 황금 낫.",
            description = "폐허가 왕국이던 시절, 사신을 섬기던 사제들이 들던 낫.\n오랜 세월 모래에 묻혀 있었는데도 날에 녹 하나 슬지 않았다.",
            baseStats = new ItemStats { attack = 8f, critChance = 6f, critDamage = 20f },
            bonusStats = new ItemStats { skillDamage = 10f },
            setId = "desert_dynasty",
        };

        public static readonly ItemData DynastySilkSkirt = new ItemData
        {
            id = "dynasty_silk_skirt",
            itemName = "왕조의 금사 비단 치마",
            iconPath = "UI/Items/DynastySilkSkirt",
            category = ItemCategory.Bottom,
            rarity = ItemRarity.Epic,
            flavorText = "금실로 태양 무늬를 수놓은 비단 치마.",
            description = "왕조의 사제들이 의식 때 두르던 치마.\n바람도 없는데 끝자락이 모래처럼 사르르 흘러내린다.",
            baseStats = new ItemStats { defense = 10f, skillDamage = 12f, critDamage = 20f },
            bonusStats = new ItemStats { critChance = 5f },
            setId = "desert_dynasty",
        };

        public static readonly ItemData SunCrestNecklace = new ItemData
        {
            id = "sun_crest_necklace",
            itemName = "태양 문장 목걸이",
            iconPath = "UI/Items/SunCrestNecklace",
            category = ItemCategory.Necklace,
            rarity = ItemRarity.Epic,
            flavorText = "황금 원반에 태양이 새겨진 목걸이.",
            description = "폐허 입구 돌무더기 아래에서 나온 왕조의 문장.\n햇빛 아래에서는 손으로 쥐기 어려울 만큼 뜨거워진다.",
            baseStats = new ItemStats { attack = 3f, critChance = 5f },
            bonusStats = new ItemStats { skillDamage = 5f },
            setId = "desert_dynasty",
        };

        // ---- 심해의 조류 세트 (아쿠아 드랍 + 장신구는 릴리 교환, 영웅, 4부위) ----
        public static readonly ItemData CoralScaleArmor = new ItemData
        {
            id = "coral_scale_armor",
            itemName = "산호 비늘 갑주",
            iconPath = "UI/Items/CoralScaleArmor",
            category = ItemCategory.Top,
            rarity = ItemRarity.Epic,
            flavorText = "붉은 산호와 푸른 비늘을 엮은 갑주.",
            description = "심연의 정령이 지키던 갑주.\n물속에서처럼 몸이 가볍게 느껴진다.",
            baseStats = new ItemStats { defense = 10f, attack = 3f, skillDamage = 6f },
            bonusStats = new ItemStats { critChance = 4f },
            setId = "deep_tide",
        };

        public static readonly ItemData TideSkirt = new ItemData
        {
            id = "tide_skirt",
            itemName = "물결 조류의 치마",
            iconPath = "UI/Items/TideSkirt",
            category = ItemCategory.Bottom,
            rarity = ItemRarity.Epic,
            flavorText = "끝자락이 파도처럼 일렁이는 치마.",
            description = "바다 비밀의 장소에 가라앉아 있던 치마.\n물에서 건졌는데도 늘 촉촉하게 젖어 있다.",
            baseStats = new ItemStats { defense = 10f, critChance = 6f, skillDamage = 10f },
            bonusStats = new ItemStats { critDamage = 22f },
            setId = "deep_tide",
        };

        public static readonly ItemData BlackPearlNecklace = new ItemData
        {
            id = "black_pearl_necklace",
            itemName = "흑진주 목걸이",
            iconPath = "UI/Items/BlackPearlNecklace",
            category = ItemCategory.Necklace,
            rarity = ItemRarity.Epic,
            flavorText = "깊은 바다의 어둠을 머금은 흑진주.",
            description = "빛이 닿지 않는 바닥에서만 자란다는 흑진주.\n들여다보면 진주 속에서 작은 물고기 떼가 헤엄친다.",
            baseStats = new ItemStats { skillDamage = 10f, critDamage = 20f },
            bonusStats = new ItemStats { critChance = 6f },
            setId = "deep_tide",
        };

        public static readonly ItemData WaveEchoRing = new ItemData
        {
            id = "wave_echo_ring",
            itemName = "파도 소리 반지",
            iconPath = "UI/Items/WaveEchoRing",
            category = ItemCategory.Ring,
            rarity = ItemRarity.Epic,
            flavorText = "소라 껍데기를 깎아 만든 반지.",
            description = "귀에 대면 파도 소리가 들리는 반지.\n싸울 때면 그 소리가 점점 거세진다.",
            baseStats = new ItemStats { attack = 2f, critDamage = 15f },
            bonusStats = new ItemStats { critChance = 5f },
            setId = "deep_tide",
        };

        // ---- 진홍의 달 세트 (루나벨 + 진홍의 달 낫, 전설) ----
        public static readonly ItemData CrimsonMoonDress = new ItemData
        {
            id = "crimson_moon_dress",
            itemName = "진홍 달빛 드레스",
            iconPath = "UI/Items/CrimsonMoonDress",
            category = ItemCategory.Top,
            rarity = ItemRarity.Legendary,
            flavorText = "붉은 달빛을 실로 자아 지은 드레스.",
            description = "루나벨이 남긴 붉은 달빛이 천이 되어 내려앉았다.\n네크로시아가 입자 핏빛이 가라앉고 은은한 진홍만 남았다.",
            baseStats = new ItemStats { defense = 14f, attack = 4f, skillDamage = 8f },
            bonusStats = new ItemStats { critChance = 5f },
            setId = "crimson_moon",
        };

        public static readonly ItemData BloodMoonPendant = new ItemData
        {
            id = "blood_moon_pendant",
            itemName = "붉은 달 펜던트",
            iconPath = "UI/Items/BloodMoonPendant",
            category = ItemCategory.Necklace,
            rarity = ItemRarity.Legendary,
            flavorText = "작은 붉은 달이 갇힌 펜던트.",
            description = "절망의 언덕 하늘에 떠 있던 붉은 달의 조각.\n이제는 주인을 해치지 않고 조용히 맥박만 뛴다.",
            baseStats = new ItemStats { critChance = 8f, critDamage = 30f },
            bonusStats = new ItemStats { skillDamage = 12f },
            setId = "crimson_moon",
        };

        // 엘리의 장비 강화 재료. 몬스터가 가끔 떨어뜨리고, 보스는 여러 개를 준다(GameBootstrap.HandleMonsterDiedForDrops).
        // 아이콘(2026-12-08): 보랏빛 광맥이 박힌 거친 광석 덩어리(어둠의 숲 파편과 모양이 겹치지 않게 깎은 보석이 아닌 원석).
        public static readonly ItemData EnhanceStone = new ItemData
        {
            id = "enhance_stone",
            itemName = "강화석",
            iconPath = "UI/Items/EnhanceStone",
            category = ItemCategory.Materials,
            rarity = ItemRarity.Uncommon,
            flavorText = "장비를 단련하는 데 쓰는 보랏빛 광석.",
            description = "어둠의 기운이 응축된 광석.\n대장장이 엘리에게 가져가면 장비를 강화해 준다.",
        };

        // 지역 파편(2026-12-03). 사냥터 보물상자에서만 나오고, 지역마다 종류가 다르다. 엔스룸의 릴리에게 모아 가면
        // 그 지역의 장신구로 바꿔 준다(AccessoryExchange). 상자를 연 기록에서 개수를 다시 계산하므로 잃어버릴 일은 없다.
        // (예전의 하나뿐이던 "장신구 파편"(accessory_fragment)은 불러올 때 지역 파편으로 다시 계산되어 사라진다.)
        public static readonly ItemData ForestFragment = MakeFragment("forest_fragment", "어둠의 숲 파편", "Fragment_Forest",
            "보랏빛 어둠이 맺힌 보석 조각.", "어둠의 숲 상자에서 나온 조각.\n릴리에게 모아 가면 기사단의 인장 반지로 되살려 준다.");
        public static readonly ItemData PlainsFragment = MakeFragment("plains_fragment", "광활한 평야 파편", "Fragment_Plains",
            "풀 내음이 배어 있는 초록 보석 조각.", "광활한 평야 상자에서 나온 조각.\n릴리에게 모아 가면 사냥꾼의 송곳니 목걸이로 되살려 준다.");
        public static readonly ItemData RuinsFragment = MakeFragment("ruins_fragment", "잊혀진 폐허 파편", "Fragment_Ruins",
            "햇빛을 머금은 황금빛 보석 조각.", "잊혀진 폐허 상자에서 나온 조각.\n릴리에게 모아 가면 태양 문장 목걸이로 되살려 준다.");
        public static readonly ItemData SeaFragment = MakeFragment("sea_fragment", "푸른 바다 파편", "Fragment_Sea",
            "물결처럼 일렁이는 푸른 보석 조각.", "푸른 바다 상자에서 나온 조각.\n릴리에게 모아 가면 흑진주 목걸이나 파도 소리 반지로 되살려 준다.");

        private static ItemData MakeFragment(string id, string name, string icon, string flavor, string description) => new ItemData
        {
            id = id,
            itemName = name,
            iconPath = "UI/Items/" + icon,
            category = ItemCategory.Materials,
            rarity = ItemRarity.Rare,
            flavorText = flavor,
            description = description,
        };

        // 수정구(crystal_orb)는 쓰는 곳이 없어 2026-11-30에 뺐다. 예전 세이브에 남은 수정구는 목록에 없어 가방에 보이지 않는다.

        // 회복 소모품. 필드에서 F로 마시면 체력을 회복한다(CharacterPotionUse).
        // 새 캐릭터는 몇 개 들고 시작하고(GameBootstrap), 노아의 상점 기타 탭에서도 산다.
        public static readonly ItemData Potion = new ItemData
        {
            id = "potion",
            itemName = "회복 포션",
            iconPath = "UI/Items/Potion",
            category = ItemCategory.Misc,
            rarity = ItemRarity.Common,
            flavorText = "보랏빛 약물이 찰랑이는 회복 포션.",
            description = "{Potion} 키로 마시면 체력을 40 회복한다.",
            healAmount = 40f,
            forSale = true,
            shopPrice = 50,
        };

        private static readonly ItemData[] All =
        {
            DevilNecklace, ReaperScythe, WornScythe, SteelScythe, SharpScythe, VoidCrystalArmor, GothicArmorSkirt,
            EnhanceStone, Potion, ForestFragment, PlainsFragment, RuinsFragment, SeaFragment,
            LeatherBoots, ShadowStepBoots, SilverRing, BloodOathRing,
            SlimeKingRing, GoldenScaleBoots, AbyssQueenRing, CrimsonMoonScythe,
            HunterVest, HunterPants, HunterBoots,
            KnightCuirass, KnightGreaves, KnightSabatons, KnightSignetRing, HunterFangNecklace,
            DynastyScythe, DynastySilkSkirt, SunCrestNecklace,
            CoralScaleArmor, TideSkirt, BlackPearlNecklace, WaveEchoRing,
            CrimsonMoonDress, BloodMoonPendant,
        };

        public static System.Collections.Generic.IReadOnlyList<ItemData> AllItems => All;

        public static ItemData Find(string id)
        {
            foreach (var item in All)
            {
                if (item.id == id) return item;
            }
            return null;
        }
    }
}
