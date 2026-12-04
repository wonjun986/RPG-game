using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Characters;
using Aethoria.Quests;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 마을에 서 있는 노아. 제자리에서 깜빡이는 대기 애니메이션을 반복하다가, 플레이어가 가까이 오면
    // 머리 위에 "[Z] 대화하기" 프롬프트를 띄운다. 새 게임에서 처음 말을 걸면 스토리 대사(FirstMeetingLines)가 먼저 나온다.
    // Z를 누르면 인사말이 뜨고, 이어서 상점/퀘스트를
    // 고르는 선택창이 나온다(1=상점, 2=퀘스트, 3=일일 의뢰, 4=저장). 상점은 구매 화면(ShopUI)을 연다.
    // 저장은 슬롯 5칸짜리 저장 화면(SaveScreenUI)을 연다.
    // 퀘스트는 QuestManager 상태에 따라 의뢰(Z 수락 / X 거절), 진행 상황 안내, 완료 보고(보상 지급)로 갈린다.
    // 일일 의뢰는 DailyQuestManager를 똑같은 방식으로 따르되, 매일 자정이 지나면 새 의뢰로 바뀐다.
    // 받을(또는 보고할) 퀘스트가 메인/일일 중 하나라도 있으면 머리 위에 노란 "!"(보고 가능하면 "?")를 띄운다.
    [RequireComponent(typeof(SpriteRenderer))]
    public class NoaNpc : MonoBehaviour
    {
        private enum TalkState { None, Story, Greeting, Choice, QuestOffer, DailyQuestOffer, Response }

        // 새 게임에서 처음 말을 걸면 상점 대화 전에 나오는 스토리 대사(노아 ↔ 네크로시아). [Z]로 넘기고, 다 보면 곧바로
        // 상점/퀘스트 선택창으로 이어진다. 도중에 멀어지면 끊기고, 다음에 말을 걸면 처음부터 다시 나온다.
        // 메인 퀘스트의 의뢰/보고 스토리 대사(QuestData.offerStory/completeStory)도 같은 방식(Story 상태)으로 보여 준다.
        private static readonly QuestStoryLine[] FirstMeetingLines =
        {
            new QuestStoryLine(false, "어머, 어둠의 숲 쪽에서 오셨어요? 그 숲은 몇 년째 아무도 드나들지 않았는데..."),
            new QuestStoryLine(true, "...여긴 어디지?"),
            new QuestStoryLine(false, "숲 어귀의 작은 마을이에요. 저는 여기서 잡화점을 하는 노아라고 해요. 많이 지쳐 보이시네요."),
            new QuestStoryLine(true, "붉은 달... 루나벨에 대해 아는 게 있나."),
            new QuestStoryLine(false, "...절망의 언덕의 피의 여왕 말이죠. 그 붉은 달이 뜬 뒤로 몬스터들이 날뛰기 시작했어요. 다들 언덕 쪽은 쳐다보지도 않아요."),
            new QuestStoryLine(false, "설마 그 언덕에 가시려고요? 지금 그 몸으로는 무리예요. 가까운 평야의 몬스터부터 상대하면서 힘을 되찾는 게 좋겠어요."),
            new QuestStoryLine(true, "...그래. 지금의 낫으로는 그 여자에게 닿지 못한다."),
            new QuestStoryLine(false, "그럼 제가 도울게요! 필요한 물건은 상점에서, 해야 할 일은 퀘스트로 알려 드릴게요. 대신 꼭 살아서 돌아오셔야 해요."),
        };
        private const string StoryNextHint = "   <color=#F2D94E>[Z]</color>";
        private const string StoryPlayerNextHint = "   <color=#B98CE8>[Z]</color>";

        private bool firstMeetingPending;
        private System.Action onFirstMeetingDone;
        private QuestStoryLine[] storyLines;
        private System.Action onStoryDone;
        private int storyIndex;

        [SerializeField] private string resourcesPath = "Art/NPC/Noa/Idle";
        // 숨쉬기(Breath 8장, 2026-11-29 새 대기): 처음부터 루프로 그린 그림을 1→8로 돌고,
        // 한 바퀴가 끝날 때 가끔 깜빡임+윙크(Idle 8장)를 한 번 넣는다(NpcIdleAnimation).
        [SerializeField] private string breathResourcesPath = "Art/NPC/Noa/Breath";
        // 습관 동작/인사(각 8장, NpcIdleAnimation). 숨쉬기 1번에 크기·발 위치를 맞춰 잘라 둔 그림.
        [SerializeField] private string habitResourcesPath = "Art/NPC/Noa/Habit";
        [SerializeField] private string greetResourcesPath = "Art/NPC/Noa/Greet";
        [SerializeField] private float breathPeriod = 3f;      // 숨쉬기 8장 루프 한 바퀴(초)
        [SerializeField] private float frameInterval = 0.12f;  // 윙크 한 장 시간
        [SerializeField] private float blinkInterval = 4f;     // 윙크 사이 평균 간격(초). 매번 0.7~1.4배로 흔든다
        [SerializeField] private float interactRadius = 2f;
        [SerializeField] private float promptHeight = 2f;
        [SerializeField] private string promptLabel = "[Z] 대화하기";

        [Header("대사")]
        [SerializeField] private float greetingDuration = 2.5f;
        [SerializeField] private float responseDuration = 2.5f;
        [SerializeField] private string greetingLine = "어서 오세요! 마음에 드는 물건이 있으면 편히 둘러보세요.";
        [SerializeField] private string choicePrompt = "무엇을 도와드릴까요?\n[1] 상점   [2] 퀘스트   [3] 일일 의뢰   [4] 저장";
        [SerializeField] private string questAcceptLine = "고마워요! 끝나면 꼭 저한테 알려주세요.";
        [SerializeField] private string questDeclineLine = "그래요, 마음이 바뀌면 다시 말 걸어주세요.";
        [SerializeField] private string noQuestLine = "지금은 부탁드릴 일이 없어요. 늘 고마워요!";
        [SerializeField] private string noDailyQuestLine = "오늘 치 의뢰는 이미 끝내셨어요. 내일 다시 와주세요!";
        [SerializeField] private float markerHeight = 2.5f;

        private SpriteRenderer spriteRenderer;
        private NpcIdleAnimation idleAnimation;
        private Transform player;
        private CharacterMovement2D playerMovement;
        private NpcDialogueUI dialogueUI;
        private TextMesh promptText;
        private TextMesh questMarker;
        private QuestManager quests;
        private DailyQuestManager dailyQuests;
        private SaveScreenUI saveScreen;
        private InventoryUI inventoryUI;
        private ShopUI shopUI;

        private bool inRange;
        private TalkState state;
        private float stateTimer;

        public void Initialize(Transform playerTransform, NpcDialogueUI dialogue, QuestManager questManager, DailyQuestManager dailyQuestManager, SaveScreenUI saveScreenUI, InventoryUI inventory, ShopUI shop)
        {
            saveScreen = saveScreenUI;
            inventoryUI = inventory;
            shopUI = shop;
            player = playerTransform;
            playerMovement = playerTransform != null ? playerTransform.GetComponent<CharacterMovement2D>() : null;
            dialogueUI = dialogue;
            quests = questManager;
            dailyQuests = dailyQuestManager;
            if (quests != null) quests.OnChanged += RefreshQuestMarker;
            if (dailyQuests != null) dailyQuests.OnChanged += RefreshQuestMarker;
            RefreshQuestMarker();
        }

        // 다음에 말을 걸 때 상점 대화 전에 첫 만남 스토리 대사를 먼저 보여준다. 다 보면 done을 부른다(기록/저장은 부른 쪽 몫).
        public void SetFirstMeeting(System.Action done)
        {
            firstMeetingPending = true;
            onFirstMeetingDone = done;
        }

        private void OnDestroy()
        {
            if (quests != null) quests.OnChanged -= RefreshQuestMarker;
            if (dailyQuests != null) dailyQuests.OnChanged -= RefreshQuestMarker;
        }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            // 플레이어(0)와 같은 순서면 겹칠 때 앞뒤가 번갈아 깜빡여서, 늘 네크로시아 뒤(건물 -5보다는 앞)에 그린다.
            spriteRenderer.sortingOrder = -1;

            idleAnimation = new NpcIdleAnimation(spriteRenderer, resourcesPath, breathResourcesPath, habitResourcesPath, greetResourcesPath)
            {
                BreathPeriod = breathPeriod,
                BlinkFrameTime = frameInterval,
                BlinkInterval = blinkInterval,
            };

            CreatePrompt();
            CreateQuestMarker();
        }

        private void CreateQuestMarker()
        {
            var go = new GameObject("QuestMarker");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, markerHeight, 0f);

            questMarker = go.AddComponent<TextMesh>();
            questMarker.characterSize = 0.12f;
            questMarker.fontSize = 60;
            questMarker.fontStyle = FontStyle.Bold;
            questMarker.alignment = TextAlignment.Center;
            questMarker.anchor = TextAnchor.MiddleCenter;
            questMarker.color = new Color(1f, 0.85f, 0.2f);
            QuestMarkerArt.Apply(questMarker); // 그림(! ?)이 있으면 글자 대신 그림으로

            go.GetComponent<MeshRenderer>().sortingOrder = 50;
            go.SetActive(false);
        }

        private void RefreshQuestMarker()
        {
            if (questMarker == null) return;

            var status = quests != null ? quests.Status : QuestStatus.AllDone;
            var dailyStatus = dailyQuests != null ? dailyQuests.Status : DailyQuestStatus.Claimed;

            // 메인 퀘스트는 노아가 의뢰/보고받는 차례일 때만 표시한다(이리아 차례면 이리아 머리 위에 뜬다).
            bool mainBusiness = quests != null && quests.HasBusinessWith(QuestData.Noa);
            bool readyToTurnIn = (mainBusiness && status == QuestStatus.ReadyToTurnIn) || dailyStatus == DailyQuestStatus.ReadyToTurnIn;
            bool available = (mainBusiness && status == QuestStatus.Available) || dailyStatus == DailyQuestStatus.Available;

            questMarker.text = readyToTurnIn ? "?" : "!";
            questMarker.gameObject.SetActive(readyToTurnIn || available);
        }

        private void CreatePrompt()
        {
            var go = new GameObject("TalkPrompt");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, promptHeight, 0f);

            promptText = go.AddComponent<TextMesh>();
            promptText.text = promptLabel;
            promptText.characterSize = 0.08f;
            promptText.fontSize = 42;
            promptText.alignment = TextAlignment.Center;
            promptText.anchor = TextAnchor.MiddleCenter;
            promptText.color = Color.white;
            InteractPromptStyle.Apply(promptText); // 공통 말풍선 · 금빛 키 · 톡 튀어나오기

            go.GetComponent<MeshRenderer>().sortingOrder = 50;
            go.SetActive(false);
        }

        private void OnDisable()
        {
            if (state == TalkState.None) return;
            dialogueUI?.Hide();
            if (playerMovement != null) playerMovement.SetInputLocked(false);
        }

        private void Update()
        {
            idleAnimation?.Tick(Time.deltaTime);
            UpdateProximity();
            UpdateInteraction();
        }

        private bool greetNear;

        private void UpdateProximity()
        {
            if (player == null) return;

            float sqrDist = ((Vector2)player.position - (Vector2)transform.position).sqrMagnitude;
            bool near = sqrDist <= interactRadius * interactRadius;
            // 인사 동작은 엔딩 연출 중에도 한다(말을 거는 것만 막는다).
            if (near != greetNear)
            {
                greetNear = near;
                if (near) idleAnimation?.RequestGreet();
            }
            bool nowInRange = near && !Aethoria.Bootstrap.GameBootstrap.NpcInteractionBlocked; // 엔딩 연출 중에는 말을 걸 수 없다

            if (nowInRange == inRange) return;

            inRange = nowInRange;
            if (promptText != null) promptText.gameObject.SetActive(inRange && state == TalkState.None);
        }

        // Z/숫자 입력은 한 프레임에 한 번만 소비한다. 대화 단계 전환은 전부 이 함수 하나에서만
        // 일어나서, 같은 프레임의 같은 입력이 "열기"와 "닫기"에 동시에 걸리는 일이 없다.
        private void UpdateInteraction()
        {
            // 저장 화면/인벤토리/상점 창이 떠 있는 동안의 Z는 그쪽 몫이다(다시 말을 거는 것으로 처리하지 않는다).
            if (saveScreen != null && saveScreen.IsOpen) return;
            if (inventoryUI != null && inventoryUI.IsOpen) return;
            if (shopUI != null && shopUI.IsOpen) return;

            if (state != TalkState.None && !inRange)
            {
                EndTalk();
                return;
            }

            var keyboard = Keyboard.current;
            bool zPressed = NpcDialogueUI.AdvancePressed(keyboard); // 타이핑 중이거나 남은 장이 있으면 대화창이 먼저 쓴다

            switch (state)
            {
                case TalkState.None:
                    if (inRange && zPressed)
                    {
                        if (firstMeetingPending) EnterFirstMeeting();
                        // 메인 퀘스트 의뢰/보고 차례면 인사말/선택창을 건너뛰고 곧바로 그 이야기로 들어간다.
                        else if (quests != null && quests.HasBusinessWith(QuestData.Noa)) BeginTalk(HandleQuestChoice);
                        else EnterGreeting();
                    }
                    break;

                case TalkState.Story:
                    if (zPressed)
                    {
                        storyIndex++;
                        if (storyIndex < storyLines.Length)
                        {
                            ShowStoryLine();
                        }
                        else
                        {
                            var done = onStoryDone;
                            onStoryDone = null;
                            done?.Invoke();
                        }
                    }
                    break;

                case TalkState.Greeting:
                    if (dialogueUI == null || !dialogueUI.IsBusy) stateTimer += Time.deltaTime; // 타이핑·남은 장을 다 볼 때까지는 저절로 닫지 않는다
                    if (zPressed || stateTimer >= greetingDuration) EnterChoice();
                    break;

                case TalkState.Choice:
                    if (zPressed)
                    {
                        EndTalk();
                        break;
                    }
                    if (keyboard != null && keyboard.digit1Key.wasPressedThisFrame)
                    {
                        EndTalk();
                        if (shopUI != null) shopUI.Show();
                    }
                    else if (keyboard != null && keyboard.digit2Key.wasPressedThisFrame)
                    {
                        HandleQuestChoice();
                    }
                    else if (keyboard != null && keyboard.digit3Key.wasPressedThisFrame)
                    {
                        HandleDailyQuestChoice();
                    }
                    else if (keyboard != null && keyboard.digit4Key.wasPressedThisFrame)
                    {
                        EndTalk();
                        if (saveScreen != null) saveScreen.Open();
                    }
                    break;

                case TalkState.QuestOffer:
                    if (zPressed)
                    {
                        quests.Accept();
                        EnterResponse(questAcceptLine);
                    }
                    else if (keyboard != null && keyboard.xKey.wasPressedThisFrame)
                    {
                        EnterResponse(questDeclineLine);
                    }
                    break;

                case TalkState.DailyQuestOffer:
                    if (zPressed)
                    {
                        dailyQuests.Accept();
                        EnterResponse(questAcceptLine);
                    }
                    else if (keyboard != null && keyboard.xKey.wasPressedThisFrame)
                    {
                        EnterResponse(questDeclineLine);
                    }
                    break;

                case TalkState.Response:
                    if (dialogueUI == null || !dialogueUI.IsBusy) stateTimer += Time.deltaTime; // 타이핑·남은 장을 다 볼 때까지는 저절로 닫지 않는다
                    if (zPressed || stateTimer >= responseDuration) EndTalk();
                    break;
            }
        }

        private void EnterFirstMeeting()
        {
            BeginTalk(() => PlayStory(FirstMeetingLines, () =>
            {
                firstMeetingPending = false;
                var done = onFirstMeetingDone;
                onFirstMeetingDone = null;
                done?.Invoke();
                EnterChoice();
            }));
        }

        // 대화를 시작한다(조작 잠금, 프롬프트 숨김). 첫 화면은 next가 정한다.
        private void BeginTalk(System.Action next)
        {
            if (promptText != null) promptText.gameObject.SetActive(false);
            if (playerMovement != null) playerMovement.SetInputLocked(true);
            next();
        }

        // 노아 ↔ 네크로시아 대사를 [Z]로 한 줄씩 넘기고, 다 보면 done을 부른다. 대사가 없으면 바로 done.
        private void PlayStory(QuestStoryLine[] lines, System.Action done)
        {
            if (lines == null || lines.Length == 0)
            {
                done();
                return;
            }
            state = TalkState.Story;
            storyLines = lines;
            storyIndex = 0;
            onStoryDone = done;
            ShowStoryLine();
        }

        private void ShowStoryLine()
        {
            var line = storyLines[storyIndex];
            if (line.isNecrosia) dialogueUI?.ShowNecrosia(line.text + StoryPlayerNextHint);
            else dialogueUI?.Show("UI/Talk/Noa_Talk", line.text + StoryNextHint);
        }

        private void EnterGreeting()
        {
            BeginTalk(() =>
            {
                state = TalkState.Greeting;
                stateTimer = 0f;
                dialogueUI?.Show("UI/Talk/Noa_Talk", VillageMood.Line("noa", greetingLine));
            });
        }

        private void EnterChoice()
        {
            state = TalkState.Choice;
            stateTimer = 0f;
            dialogueUI?.Show("UI/Talk/Noa_Talk", choicePrompt);
        }

        private void HandleQuestChoice()
        {
            var quest = quests != null ? quests.Current : null;
            var status = quests != null ? quests.Status : QuestStatus.AllDone;

            switch (status)
            {
                case QuestStatus.Available when quest.giverNpc == QuestData.Noa:
                    PlayStory(quest.offerStory, () =>
                    {
                        state = TalkState.QuestOffer;
                        stateTimer = 0f;
                        dialogueUI?.Show("UI/Talk/Noa_Talk",
                            $"{quest.offerLine}\n<color=#F2D94E>보상: 경험치 {quest.expReward}{quest.ItemRewardSuffix}</color>\n[Z] 수락   [X] 거절");
                    });
                    break;

                case QuestStatus.Available:
                    // 다른 NPC가 의뢰하는 차례(6장은 이리아가 맡긴다).
                    EnterResponse($"{quest.giverNpc} 님이 기다리고 계실 거예요. ({quest.location})");
                    break;

                case QuestStatus.InProgress when quest.type == QuestType.Talk:
                    EnterResponse($"{quest.targetNpc} 님을 꼭 만나 보세요. ({quest.location})");
                    break;

                case QuestStatus.InProgress:
                    EnterResponse($"{quest.title}, 잘 부탁드려요! ({quest.targetMonsterName} {quests.Progress}/{quest.requiredCount})");
                    break;

                case QuestStatus.ReadyToTurnIn when quest.turnInNpc == QuestData.Noa:
                    PlayStory(quest.completeStory, () =>
                    {
                        var finished = quests.TurnIn();
                        EnterResponse($"{finished.completeLine}\n<color=#F2D94E>경험치 +{finished.expReward}{finished.ItemRewardSuffix}</color>");
                    });
                    break;

                case QuestStatus.ReadyToTurnIn:
                    EnterResponse($"{quest.turnInNpc} 님께 먼저 알려 드리세요. ({quest.location})");
                    break;

                default:
                    EnterResponse(noQuestLine);
                    break;
            }
        }

        private void HandleDailyQuestChoice()
        {
            dailyQuests?.EnsureFreshToday();

            var quest = dailyQuests != null ? dailyQuests.Current : null;
            var status = dailyQuests != null ? dailyQuests.Status : DailyQuestStatus.Claimed;

            switch (status)
            {
                case DailyQuestStatus.Available:
                    state = TalkState.DailyQuestOffer;
                    stateTimer = 0f;
                    dialogueUI?.Show("UI/Talk/Noa_Talk",
                        $"[오늘의 의뢰] {quest.offerLine}\n<color=#F2D94E>보상: 경험치 {quest.expReward}, 골드 {quest.goldReward}</color>\n[Z] 수락   [X] 거절");
                    break;

                case DailyQuestStatus.InProgress:
                    EnterResponse($"{quest.title}, 오늘 안에 부탁드려요! ({quest.targetMonsterName} {dailyQuests.Progress}/{quest.requiredCount})");
                    break;

                case DailyQuestStatus.ReadyToTurnIn:
                    var finished = dailyQuests.TurnIn();
                    EnterResponse($"{finished.completeLine}\n<color=#F2D94E>경험치 +{finished.expReward}, 골드 +{finished.goldReward}</color>");
                    break;

                default:
                    EnterResponse(noDailyQuestLine);
                    break;
            }
        }

        private void EnterResponse(string line)
        {
            state = TalkState.Response;
            stateTimer = 0f;
            dialogueUI?.Show("UI/Talk/Noa_Talk", line);
        }

        private void EndTalk()
        {
            state = TalkState.None;
            dialogueUI?.Hide();
            if (playerMovement != null) playerMovement.SetInputLocked(false);
            if (promptText != null) promptText.gameObject.SetActive(inRange);
        }
    }
}
