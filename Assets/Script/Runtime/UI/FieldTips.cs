using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Aethoria.Characters;
using Aethoria.Data;
using Aethoria.Quests;
using Aethoria.Save;

namespace Aethoria.UI
{
    // 상황 안내(2026-12-05). 튜토리얼 숲을 나오자마자 여러 장짜리 안내창을 띄우던 것을 없애고,
    // 그 일이 처음 필요해지는 순간에 하나씩 알려 준다: 네크로시아의 짧은 혼잣말(머리 위) + 화면 위쪽 안내 띠.
    // 안내 띠는 그 동작을 해내면(예: 장비창 열기) "완료!"로 바뀌며 내려가고, 아니면 잠시 뒤 저절로 내려간다.
    // 한 번 본 안내는 세이브(WorldFlags)에 남아 다시 나오지 않는다. 컷신·대화 중에는 기다렸다가 띄운다.
    public class FieldTips : MonoBehaviour
    {
        private const string FlagPrefix = "tip_";
        private const string VersionFlag = "tip_v1";   // 이 안내가 생긴 뒤 시작한 캐릭터인가

        public const string VillageArrive = "village";
        private const string QuestTracker = "quest";
        private const string LevelUp = "levelup";
        private const string Potion = "potion";
        private const string Equipment = "equip";

        private static readonly string[] AllTips = { VillageArrive, QuestTracker, LevelUp, Potion, Equipment };

        private class Tip
        {
            public string id;
            public string bark;
            public System.Func<string> guide;
            public System.Func<bool> done;      // 해냈으면 true(없으면 시간이 지나면 내려간다)
            public float duration;
        }

        private static FieldTips instance;

        private Character player;
        private CharacterMovement2D movement;
        private TutorialUI tutorialUI;
        private QuestManager questManager;
        private readonly Queue<Tip> queue = new();
        private bool showing;

        // 새 게임이면 안내를 켜고, 이 안내가 생기기 전의 세이브(예전 안내창을 이미 본 캐릭터)는 전부 본 것으로 둔다.
        public static void Attach(GameObject host, Character player, TutorialUI tutorialUI, QuestManager questManager, bool newGame)
        {
            if (newGame) WorldFlags.Set(VersionFlag);
            else if (!WorldFlags.Has(VersionFlag))
            {
                WorldFlags.Set(VersionFlag);
                foreach (var id in AllTips) WorldFlags.Set(FlagPrefix + id);
            }

            instance = host.AddComponent<FieldTips>();
            instance.player = player;
            instance.movement = player.GetComponent<CharacterMovement2D>();
            instance.tutorialUI = tutorialUI;
            instance.questManager = questManager;
            instance.Subscribe();
        }

        private void Subscribe()
        {
            if (questManager != null) questManager.OnChanged += OnQuestChanged;
            player.OnLevelUp += OnLevelUp;
            player.OnDamaged += OnDamaged;
            var inventory = player.GetComponent<Inventory>();
            if (inventory != null) inventory.OnItemAdded += OnItemAdded;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (questManager != null) questManager.OnChanged -= OnQuestChanged;
            if (player != null)
            {
                player.OnLevelUp -= OnLevelUp;
                player.OnDamaged -= OnDamaged;
                var inventory = player.GetComponent<Inventory>();
                if (inventory != null) inventory.OnItemAdded -= OnItemAdded;
            }
        }

        // ---------------------------------------------------------------- 계기

        // 튜토리얼 숲을 나와 마을에 처음 들어왔을 때.
        public static void OnVillageArrived()
        {
            if (instance == null) return;
            instance.Enqueue(new Tip
            {
                id = VillageArrive,
                bark = "...사람 사는 마을이군. 일단 저 광장으로 가 보자.",
                guide = () => "광장의 노아에게 다가가 [Z]로 말을 걸어 보자",
                done = () => NpcDialogueUI.AnyOpen,
                duration = 40f,
            });
        }

        private void OnQuestChanged()
        {
            if (questManager == null || questManager.Status != QuestStatus.InProgress) return;
            Enqueue(new Tip
            {
                id = QuestTracker,
                bark = "맡은 일은 잊지 말아야지.",
                guide = () => "받은 의뢰와 진행 상황은 오른쪽 위에 표시된다",
                duration = 5f,
            });
        }

        private void OnLevelUp(Character _)
        {
            Enqueue(new Tip
            {
                id = LevelUp,
                bark = "...힘이 조금 돌아왔다.",
                guide = () => "레벨이 오르면 연습장 앞 이시스에게 새 기술을 배울 수 있다",
                duration = 6f,
            });
        }

        private void OnDamaged(Character c, float _)
        {
            if (c.IsDead || c.CurrentHp > c.MaxHp * 0.5f) return;
            var inventory = c.GetComponent<Inventory>();
            if (inventory == null || inventory.GetCount(ItemDatabase.Potion.id) <= 0) return;
            Enqueue(new Tip
            {
                id = Potion,
                bark = "...상처가 깊다.",
                guide = () => $"[{KeyBindings.Label(GameAction.Potion)}] 회복 포션으로 체력을 되찾자",
                done = () => KeyBindings.Pressed(GameAction.Potion),
                duration = 7f,
            });
        }

        private void OnItemAdded(ItemData item, int _)
        {
            if (item == null || item.category > ItemCategory.Ring) return;   // 장비만
            if (item.id == ItemDatabase.ReaperScythe.id && player.Level <= 1) return; // 처음부터 들고 있는 낫은 빼고
            Enqueue(new Tip
            {
                id = Equipment,
                bark = "쓸 만한 물건이다.",
                guide = () => $"[{KeyBindings.Label(GameAction.Inventory)}] 장비창에서 새 장비를 착용해 보자",
                done = () => KeyBindings.Pressed(GameAction.Inventory),
                duration = 8f,
            });
        }

        // ---------------------------------------------------------------- 보여 주기

        private void Enqueue(Tip tip)
        {
            if (WorldFlags.Has(FlagPrefix + tip.id)) return;
            foreach (var queued in queue) if (queued.id == tip.id) return;
            queue.Enqueue(tip);
            if (!showing) StartCoroutine(Run());
        }

        private bool CanShow =>
            Time.timeScale > 0f && !Bootstrap.GameBootstrap.InTutorialForest && !tutorialUI.IsOpen && !tutorialUI.GuideActive
            && (movement == null || !movement.IsInputLocked) && !NpcDialogueUI.AnyOpen && !player.IsDead;

        private IEnumerator Run()
        {
            showing = true;
            while (queue.Count > 0)
            {
                while (!CanShow) yield return null;
                yield return new WaitForSeconds(0.6f);   // 일이 벌어진 바로 그 순간보다 한 박자 뒤에
                if (!CanShow) continue;
                var tip = queue.Dequeue();
                if (WorldFlags.Has(FlagPrefix + tip.id)) continue;
                WorldFlags.Set(FlagPrefix + tip.id);

                if (!string.IsNullOrEmpty(tip.bark)) tutorialUI.ShowBark(player.transform, tip.bark, 3f);
                yield return new WaitForSeconds(0.5f);
                tutorialUI.ShowGuide(tip.guide());
                bool completed = false;
                for (float t = 0f; t < tip.duration; t += Time.unscaledDeltaTime)
                {
                    if (tip.done != null && tip.done()) { completed = true; break; }
                    if (player == null || player.IsDead) break;
                    yield return null;
                }
                if (completed) yield return tutorialUI.CompleteGuide();
                else tutorialUI.HideGuide();
                yield return new WaitForSeconds(1.5f);
            }
            showing = false;
        }
    }
}
