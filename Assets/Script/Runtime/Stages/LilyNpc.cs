using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Data;
using Aethoria.Monsters;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 엔스룸 마을 분수 광장의 릴리. 여행자들에게 들은 이야기를 적어 두는 엔스룸의 이야기꾼이라 몬스터 도감을 갖고 있다.
    // 대기 애니메이션(6프레임, 눈 깜빡임)을 반복하다가 플레이어가 가까이 오면 머리 위에 "[Z] 대화하기"를 띄운다.
    // Z를 누르면 선택지가 뜬다: [1] 도감 보기(BestiaryUI), [2] 이야기하기(말을 걸 때마다 다음 대사),
    // [3] 리듬 대결(미니게임), [4] 장신구 교환(보물상자의 장신구 파편 → 지역 장신구, AccessoryExchange), Z = 닫기(엘리와 같은 방식).
    // 리듬 대결: 도감에 기록된(한 번이라도 쓰러뜨린) 몬스터 중 하나를 ← →로 골라 리듬 전투(RhythmBattleUI.BeginMinigame)로 겨룬다.
    // 이기면 그 몬스터의 골드 보상을 릴리가 준다. 지거나 도망쳐도 잃는 것은 없다(체력도 대결 전으로 돌아온다).
    // 대사는 전용 대화 프레임(UI/Lily_Talk)에 쓰고, 그림이 없으면 기본 대사 칸에 이름을 첫 줄로 붙여 쓴다.
    [RequireComponent(typeof(SpriteRenderer))]
    public class LilyNpc : MonoBehaviour
    {
        private const string TalkFrame = "UI/Talk/Lily_Talk";
        private const string SpeakerName = "릴리";
        private const string PlainNameTag = "<b><color=#E8B98C>릴리</color></b>\n";
        // Lily_Talk(2172x724): 이름판 안쪽 x 690~828, y 300~348. 어두운 대사 칸은 x 815~2040, y 363~546이라
        // 글자는 테두리에 붙지 않게 칸 안쪽 x 840~1940, y 372~540에만 쓴다(이름판 높이까지 올라가면 위 테두리 장식에 겹친다).
        private const float TalkTextLeft = 840f / 2172f;
        private const float TalkTextRight = 1940f / 2172f;
        private const float TalkTextBottom = 1f - 540f / 724f;
        private const float TalkTextTop = 1f - 372f / 724f;
        private const float NamePlateX0 = 690f, NamePlateY0 = 300f, NamePlateX1 = 828f, NamePlateY1 = 348f;

        // 다른 마을 NPC(엘리/이시스, 약 1.8유닛)와 비슷한 키. 이리아처럼 실제 스프라이트 높이로 배율을 계산해서
        // 임포트 PPU가 바뀌어도 크기가 흔들리지 않게 한다.
        private const float TargetHeight = 1.8f;

        // 2026-11-29 새 대기: 처음부터 루프로 그린 숨쉬기 8장(Breath)을 돌다가, 한 바퀴가 끝날 때 가끔 깜빡이고(Idle 8장),
        // 가끔 머리카락을 귀 뒤로 넘기고(Habit), 다가오면 치맛자락을 잡고 인사한다(Greet). 모두 NpcIdleAnimation.
        [SerializeField] private string resourcesPath = "Art/NPC/Lily/Idle";
        [SerializeField] private string breathResourcesPath = "Art/NPC/Lily/Breath";
        [SerializeField] private string habitResourcesPath = "Art/NPC/Lily/Habit";
        [SerializeField] private string greetResourcesPath = "Art/NPC/Lily/Greet";
        [SerializeField] private float frameInterval = 0.1f;   // 깜빡임 한 장
        [SerializeField] private float breathPeriod = 2.8f;    // 숨쉬기 8장 한 바퀴
        [SerializeField] private float blinkInterval = 4.5f;
        [SerializeField] private float interactRadius = 2f;
        [SerializeField] private float promptHeight = 2.1f;
        [SerializeField] private float talkDuration = 4f;
        [SerializeField] private string[] lines =
        {
            "어머, 처음 보는 얼굴이네. 엔스룸에 온 걸 환영해! 나는 릴리. 이 분수 광장이 내 단골 자리야.",
            "여행자들한테 들은 몬스터 이야기를 도감에 모으고 있어. 네가 싸운 녀석들 얘기도 들려주면, 도감에 예쁘게 적어 둘게!",
            "검은 옷에 커다란 낫이라니... 후후, 소문의 사신님이구나? 생각보다 훨씬 예쁘장한걸.",
            "이 분수 물은 천상에서 흘러내려 온대. 소원을 빌면 이리아 님이 몰래 들어 주신다나 봐.",
            "붉은 달이 뜬 뒤로 다들 밤에 창문을 꼭 닫고 자. 나? 나는 달 구경하는 게 좋아서... 쉿, 비밀이야.",
            "바다 쪽 사람들이 그러는데, 물속 폐허에서 노랫소리가 들린대. 낭만적이지 않아? 조금 무섭기도 하고.",
            "처음 마을의 엘리랑은 편지를 주고받는 사이야. 이번에 새로 만든 머리 장식도 엘리 솜씨라구.",
            "이 마을은 겉보기엔 평화롭지만... 밤이 되면 가끔 언덕 쪽 하늘이 붉게 물들어. 너도 봤니?",
            "싸우러 가는 길이면 무리하지 마. 다치고 돌아오면 내가 붕대 감아 줄 테니까. 아, 그렇다고 일부러 다치진 말고!",
            "언젠가 붉은 달이 사라지면, 이 광장에서 축제를 열 거야. 그때는 꼭 와서 같이 춤춰 줘. 약속!",
        };

        private SpriteRenderer spriteRenderer;
        private NpcIdleAnimation idleAnimation;
        private Transform player;
        private CharacterMovement2D playerMovement;
        private NpcDialogueUI dialogueUI;
        private BestiaryUI bestiaryUI;
        private TextMesh promptText;
        private bool hasTalkFrame;
        private Character playerCharacter;
        private RhythmBattleUI rhythmBattleUI;

        private enum TalkState { None, Choice, Line, SelectOpponent, Battle, Exchange }

        private const string ChoiceLine = "무슨 이야기 할까?   [1] 도감 보기   [2] 이야기하기   [3] 리듬 대결   [4] 장신구 교환   [Z] 닫기";
        // 대결이 끝난 그 프레임의 Z(마지막 노드)로 결과 대사가 바로 닫히지 않게, 결과 대사는 잠깐 동안 Z를 받지 않는다.
        private const float LineInputDelay = 0.3f;

        // 리듬 대결로 고를 수 있는 상대(GameBootstrap.MinigameOpponents의 번호)와 지금 고른 칸.
        private readonly System.Collections.Generic.List<int> opponentChoices = new System.Collections.Generic.List<int>();
        private int opponentCursor;
        private int exchangeCursor;

        private bool inRange;
        private TalkState state;
        private float talkTimer;
        private int nextLine;

        private bool talking => state != TalkState.None;

        public void Initialize(Transform playerTransform, NpcDialogueUI dialogue, BestiaryUI bestiary)
        {
            player = playerTransform;
            playerMovement = playerTransform != null ? playerTransform.GetComponent<CharacterMovement2D>() : null;
            playerCharacter = playerTransform != null ? playerTransform.GetComponent<Character>() : null;
            dialogueUI = dialogue;
            bestiaryUI = bestiary;
        }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            // 플레이어(0)와 같은 순서면 겹칠 때 앞뒤가 번갈아 깜빡여서, 늘 네크로시아 뒤(건물 -5보다는 앞)에 그린다.
            spriteRenderer.sortingOrder = -1;
            hasTalkFrame = Resources.Load<Texture2D>(TalkFrame) != null;

            idleAnimation = new NpcIdleAnimation(spriteRenderer, resourcesPath, breathResourcesPath, habitResourcesPath, greetResourcesPath)
            {
                BreathPeriod = breathPeriod,
                BlinkFrameTime = frameInterval,
                BlinkInterval = blinkInterval,
            };
            // 배율은 지금 보이는 첫 그림(숨쉬기 1번) 높이로 계산한다 — 모든 릴리 모션이 같은 캔버스 기준이라 하나로 충분하다.
            if (spriteRenderer.sprite != null)
            {
                float nativeHeight = spriteRenderer.sprite.bounds.size.y;
                if (nativeHeight > 0f)
                {
                    float scale = TargetHeight / nativeHeight;
                    transform.localScale = new Vector3(scale, scale, 1f);
                }
            }

            CreatePrompt();
        }

        private void Start()
        {
            rhythmBattleUI = Object.FindFirstObjectByType<RhythmBattleUI>();
        }

        // 루트를 TargetHeight에 맞춰 줄였으니, 자식 프롬프트는 부모 배율의 역수로 되돌려 다른 NPC와 같은 크기/높이로 보이게 한다.
        private void CreatePrompt()
        {
            float parentScale = transform.localScale.x;
            float inv = parentScale > 0f ? 1f / parentScale : 1f;

            var go = new GameObject("TalkPrompt");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, promptHeight * inv, 0f);
            go.transform.localScale = new Vector3(inv, inv, 1f);

            promptText = go.AddComponent<TextMesh>();
            promptText.text = "[Z] 대화하기";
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
            if (!talking) return;
            dialogueUI?.Hide();
            if (playerMovement != null) playerMovement.SetInputLocked(false);
        }

        private void Update()
        {
            AdvanceIdleFrame();
            UpdateProximity();
            UpdateInteraction();
        }

        private void AdvanceIdleFrame()
        {
            idleAnimation?.Tick(Time.deltaTime);
        }

        private bool greetNear;

        private void UpdateProximity()
        {
            if (player == null) return;

            bool near = ((Vector2)player.position - (Vector2)transform.position).sqrMagnitude <= interactRadius * interactRadius;
            // 인사 동작은 엔딩 연출 중에도 한다(말을 거는 것만 막는다).
            if (near != greetNear)
            {
                greetNear = near;
                if (near) idleAnimation?.RequestGreet();
            }
            bool nowInRange = near && !Aethoria.Bootstrap.GameBootstrap.NpcInteractionBlocked; // 엔딩 연출 중에는 말을 걸 수 없다
            if (nowInRange == inRange) return;

            inRange = nowInRange;
            if (promptText != null) promptText.gameObject.SetActive(inRange && !talking);
        }

        // 입력은 한 프레임에 한 번만 소비한다(다른 마을 NPC와 같은 방식).
        private void UpdateInteraction()
        {
            // 도감이나 리듬 대결 화면이 떠 있는 동안의 입력은 그쪽 몫이다.
            if (bestiaryUI != null && bestiaryUI.IsOpen) return;
            if (state == TalkState.Battle || (rhythmBattleUI != null && rhythmBattleUI.IsOpen)) return;

            if (talking && !inRange)
            {
                EndTalk();
                return;
            }

            var keyboard = Keyboard.current;
            bool zPressed = NpcDialogueUI.AdvancePressed(keyboard); // 타이핑 중이거나 남은 장이 있으면 대화창이 먼저 쓴다

            switch (state)
            {
                case TalkState.None:
                    if (inRange && zPressed) BeginTalk();
                    break;

                case TalkState.Choice:
                    if (zPressed)
                    {
                        EndTalk();
                    }
                    else if (keyboard != null && keyboard.digit1Key.wasPressedThisFrame)
                    {
                        EndTalk();
                        if (bestiaryUI != null) bestiaryUI.Show();
                    }
                    else if (keyboard != null && keyboard.digit2Key.wasPressedThisFrame)
                    {
                        ShowNextLine();
                    }
                    else if (keyboard != null && keyboard.digit3Key.wasPressedThisFrame)
                    {
                        OpenOpponentSelect();
                    }
                    else if (keyboard != null && keyboard.digit4Key.wasPressedThisFrame)
                    {
                        OpenExchange();
                    }
                    break;

                case TalkState.Exchange:
                    if (keyboard == null) break;
                    if (keyboard.leftArrowKey.wasPressedThisFrame)
                    {
                        exchangeCursor = (exchangeCursor - 1 + AccessoryExchange.Offers.Length) % AccessoryExchange.Offers.Length;
                        ShowExchange(instant: true);
                    }
                    else if (keyboard.rightArrowKey.wasPressedThisFrame)
                    {
                        exchangeCursor = (exchangeCursor + 1) % AccessoryExchange.Offers.Length;
                        ShowExchange(instant: true);
                    }
                    else if (zPressed || keyboard.enterKey.wasPressedThisFrame)
                    {
                        ConfirmExchange();
                    }
                    else if (keyboard.xKey.wasPressedThisFrame)
                    {
                        EndTalk();
                    }
                    break;

                case TalkState.Line:
                    if (dialogueUI == null || !dialogueUI.IsBusy) talkTimer += Time.deltaTime; // 타이핑·남은 장을 다 볼 때까지는 저절로 닫지 않는다
                    if ((zPressed && talkTimer >= LineInputDelay) || talkTimer >= talkDuration) EndTalk();
                    break;

                case TalkState.SelectOpponent:
                    if (keyboard == null) break;
                    if (keyboard.leftArrowKey.wasPressedThisFrame)
                    {
                        opponentCursor = (opponentCursor - 1 + opponentChoices.Count) % opponentChoices.Count;
                        ShowOpponentSelect();
                    }
                    else if (keyboard.rightArrowKey.wasPressedThisFrame)
                    {
                        opponentCursor = (opponentCursor + 1) % opponentChoices.Count;
                        ShowOpponentSelect();
                    }
                    else if (zPressed || keyboard.enterKey.wasPressedThisFrame)
                    {
                        StartMinigame(opponentChoices[opponentCursor]);
                    }
                    else if (keyboard.xKey.wasPressedThisFrame)
                    {
                        EndTalk();
                    }
                    break;
            }
        }

        // ---- 장신구 교환 ----

        private Inventory PlayerInventory => playerCharacter != null ? playerCharacter.GetComponent<Inventory>() : null;

        private void OpenExchange()
        {
            state = TalkState.Exchange;
            exchangeCursor = Mathf.Clamp(exchangeCursor, 0, AccessoryExchange.Offers.Length - 1);
            ShowExchange();
        }

        // 처음 열 때만 대사를 타이핑하고, [←][→]로 고를 때는 같은 대사를 다시 치지 않고 고른 장신구 줄만 바로 바꾼다.
        private void ShowExchange(bool instant = false)
        {
            var inventory = PlayerInventory;
            var offer = AccessoryExchange.Offers[exchangeCursor];
            int have = AccessoryExchange.Have(inventory, offer);
            string fragmentName = AccessoryExchange.FragmentOf(offer).itemName;
            string status = AccessoryExchange.Owns(inventory, offer) ? "<color=#9A90A8>이미 받음</color>"
                : have >= offer.Cost ? $"<color=#9FE8A0>{fragmentName} {offer.Cost}개</color>"
                : $"<color=#E89A9A>{fragmentName} {offer.Cost}개</color>";
            string intro = instant ? $"{fragmentName} 보유 {have}개"
                : $"지역마다 상자에서 나오는 파편이 달라. 그 지역 파편을 모아 오면 내가 예쁘게 이어 붙여 줄게! (보유 {have}개)";
            ShowLily(intro + "\n"
                + $"◀  {offer.Item.itemName}  ·  {status}  ▶   [←][→] 고르기   [Z] 교환   [X] 그만두기");
            if (instant) dialogueUI?.ShowWithoutTyping();
        }

        private void ConfirmExchange()
        {
            var inventory = PlayerInventory;
            var offer = AccessoryExchange.Offers[exchangeCursor];
            if (AccessoryExchange.Owns(inventory, offer))
            {
                ShowResultLine($"{offer.Item.itemName}은(는) 벌써 너한테 있잖아. 다른 걸 골라 봐!");
                return;
            }
            if (!AccessoryExchange.TryExchange(inventory, offer))
            {
                int have = AccessoryExchange.Have(inventory, offer);
                string regionName = TreasureChests.RegionName(offer.Region);
                ShowResultLine($"{AccessoryExchange.FragmentOf(offer).itemName}이 {offer.Cost - have}개 모자라. {regionName} 구석구석, 비밀의 장소까지 상자를 찾아봐!");
                return;
            }
            GameBootstrap.SaveGame();
            ShowResultLine($"짜잔! {offer.Item.itemName}, 다 됐어. 반짝반짝하지? 소중히 해 줘!");
        }

        // ---- 리듬 대결 ----

        private void OpenOpponentSelect()
        {
            opponentChoices.Clear();
            var opponents = GameBootstrap.MinigameOpponents;
            for (int i = 0; i < opponents.Length; i++)
            {
                if (Bestiary.AdminUnlockAll || Bestiary.Kills(opponents[i].name) > 0) opponentChoices.Add(i);
            }

            if (opponentChoices.Count == 0 || rhythmBattleUI == null)
            {
                ShowResultLine("아직 겨룰 상대가 없네. 밖에서 몬스터를 쓰러뜨리면 도감에 적어 둘게. 그 녀석들이랑 리듬 대결을 할 수 있어!");
                return;
            }

            state = TalkState.SelectOpponent;
            opponentCursor = Mathf.Clamp(opponentCursor, 0, opponentChoices.Count - 1);
            ShowOpponentSelect();
        }

        private void ShowOpponentSelect()
        {
            string name = GameBootstrap.MinigameOpponents[opponentChoices[opponentCursor]].name;
            ShowLily($"누구랑 리듬 대결 해 볼래? 이기면 상금을 줄게!\n◀  {name}  ▶   [←][→] 고르기   [Z] 시작   [X] 그만두기");
        }

        private void StartMinigame(int opponentIndex)
        {
            var opponent = GameBootstrap.CreateMinigameOpponent(opponentIndex);
            int reward = opponent.Data != null ? opponent.Data.goldReward : 0;
            string name = GameBootstrap.MinigameOpponents[opponentIndex].name;

            state = TalkState.Battle;
            dialogueUI?.Hide();
            if (!rhythmBattleUI.BeginMinigame(opponent, playerCharacter, won => FinishMinigame(won, name, reward)))
            {
                Destroy(opponent.gameObject);
                ShowResultLine("음... 지금은 대결할 수 없을 것 같아. 조금 있다가 다시 와 줘!");
            }
        }

        private void FinishMinigame(bool won, string opponentName, int reward)
        {
            // 대결 창이 닫히면서 조작 잠금이 풀리므로, 결과 대사를 보는 동안 다시 잠근다.
            if (playerMovement != null) playerMovement.SetInputLocked(true);
            if (won)
            {
                if (playerCharacter != null) playerCharacter.AddGold(reward);
                ShowResultLine($"우와, {opponentName}의 리듬을 완벽하게 읽었네! 약속한 상금 {reward:N0}골드야. 또 놀러 와!");
            }
            else
            {
                ShowResultLine("아깝다~ 조금만 더 하면 됐는데! 다음엔 꼭 이길 수 있을 거야. 다시 도전해 볼래?");
            }
        }

        private void ShowResultLine(string line)
        {
            state = TalkState.Line;
            talkTimer = 0f;
            ShowLily(line);
        }

        private void BeginTalk()
        {
            state = TalkState.Choice;
            if (promptText != null) promptText.gameObject.SetActive(false);
            if (playerMovement != null) playerMovement.SetInputLocked(true);
            ShowLily(VillageMood.WithChoice("lily", ChoiceLine));
        }

        private void ShowNextLine()
        {
            if (lines == null || lines.Length == 0)
            {
                EndTalk();
                return;
            }

            state = TalkState.Line;
            talkTimer = 0f;
            ShowLily(lines[nextLine]);
            nextLine = (nextLine + 1) % lines.Length;
        }

        private void ShowLily(string line)
        {
            if (hasTalkFrame)
                dialogueUI?.Show(TalkFrame, line, TalkTextLeft, SpeakerName, NamePlateX0, NamePlateY0, NamePlateX1, NamePlateY1,
                    null, TalkTextBottom, TalkTextRight, namedTextTop: TalkTextTop);
            else dialogueUI?.Show(TalkFrame, PlainNameTag + line);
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
