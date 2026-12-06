using UnityEngine;
using Aethoria.Quests;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // "찾아가 말을 거는" 메인 퀘스트(QuestType.Talk)를 받아 주는 NPC 쪽 장면(2026-12-06, 엘리·이시스).
    // 말을 걸면 목표 달성 → 보고 스토리 대사(completeStory)를 [Z]로 넘기고 → 마지막에 보상 한 장 → 끝.
    // NPC마다 대화창 그림이 달라서, NPC 대사를 띄우는 방법(showNpc)은 받아 쓴다. 머리 위 "!/?" 표시도 여기서 만든다.
    public class NpcQuestTalk
    {
        private const string NpcNextHint = "   <color=#F2D94E>[Z]</color>";
        private const string PlayerNextHint = "   <color=#B98CE8>[Z]</color>";

        private readonly string npc;
        private readonly QuestManager quests;
        private readonly NpcDialogueUI dialogue;
        private readonly System.Action<string> showNpc;
        private QuestStoryLine[] lines;
        private int index;
        private bool rewardShown;
        private System.Action onDone;
        private TextMesh marker;

        public bool Active { get; private set; }
        public bool HasBusiness => quests != null && quests.HasBusinessWith(npc);

        public NpcQuestTalk(string npcName, QuestManager questManager, NpcDialogueUI dialogueUI, System.Action<string> showNpcLine)
        {
            npc = npcName;
            quests = questManager;
            dialogue = dialogueUI;
            showNpc = showNpcLine;
        }

        // 머리 위 퀘스트 표시(노아·이리아와 같은 모양). 찾아와야 할 차례면 "!", 보고할 차례면 "?".
        public void CreateMarker(Transform npcTransform, float height)
        {
            float parentScale = npcTransform.localScale.x;
            float inv = parentScale > 0f ? 1f / parentScale : 1f;
            var go = new GameObject("QuestMarker");
            go.transform.SetParent(npcTransform, false);
            go.transform.localPosition = new Vector3(0f, height * inv, 0f);
            go.transform.localScale = new Vector3(inv, inv, 1f);
            marker = go.AddComponent<TextMesh>();
            marker.characterSize = 0.12f;
            marker.fontSize = 60;
            marker.fontStyle = FontStyle.Bold;
            marker.alignment = TextAlignment.Center;
            marker.anchor = TextAnchor.MiddleCenter;
            marker.color = new Color(1f, 0.85f, 0.2f);
            go.GetComponent<MeshRenderer>().sortingOrder = 50;
            QuestMarkerArt.Apply(marker); // 그림(! ?)이 있으면 글자 대신 그림으로
            go.SetActive(false);
            if (quests != null) quests.OnChanged += RefreshMarker;
            RefreshMarker();
        }

        public void Dispose()
        {
            if (quests != null) quests.OnChanged -= RefreshMarker;
        }

        public void RefreshMarker()
        {
            if (marker == null) return;
            bool business = HasBusiness;
            marker.text = business && quests.Status == QuestStatus.ReadyToTurnIn ? "?" : "!";
            marker.gameObject.SetActive(business);
        }

        // 퀘스트 장면을 시작한다. 이 NPC 차례가 아니면 바로 done을 부른다.
        public void Begin(System.Action done)
        {
            onDone = done;
            if (quests == null) { Finish(); return; }
            quests.CompleteTalk(npc);
            var quest = quests.Current;
            if (quest == null || quests.Status != QuestStatus.ReadyToTurnIn || quest.turnInNpc != npc) { Finish(); return; }
            Active = true;
            lines = quest.completeStory;
            index = -1;
            rewardShown = false;
            Advance();
        }

        // [Z]를 눌렀을 때 부른다.
        public void Advance()
        {
            if (!Active) return;
            if (rewardShown) { Finish(); return; }
            index++;
            if (lines != null && index < lines.Length)
            {
                var line = lines[index];
                if (line.isNecrosia) dialogue?.ShowNecrosia(line.text + PlayerNextHint);
                else showNpc(line.text + NpcNextHint);
                return;
            }
            var finished = quests.TurnIn();
            if (finished == null) { Finish(); return; }
            rewardShown = true;
            showNpc($"{finished.completeLine}\n<color=#F2D94E>경험치 +{finished.expReward}{finished.ItemRewardSuffix}</color>{NpcNextHint}");
        }

        // 멀어져서 대화가 끊길 때. 아직 보고하지 않았으면 다음에 말을 걸 때 처음부터 다시 나온다.
        public void Cancel()
        {
            Active = false;
            onDone = null;
        }

        private void Finish()
        {
            Active = false;
            var done = onDone;
            onDone = null;
            done?.Invoke();
        }
    }
}
