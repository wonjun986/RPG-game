using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Combat;

namespace Aethoria.Monsters
{
    // 보스 몬스터의 이동/공격 AI. 체력·방어력 등은 기존 Monster/MonsterData가 그대로 담당하고,
    // 여기서는 "플레이어를 쫓아가다가 사거리에 들어오면 콤보 패턴을 시전한다"는 행동과
    // 경직/슈퍼아머 상태를 담당한다.
    // 근접 패턴 두 가지는 각각 3연타 콤보로 구성해, 적은 패턴 수로도 위협적으로 느껴지게 한다.
    // 플레이어가 멀리 떨어져 있으면 점프 내려찍기로 플레이어 자리까지 한 번에 날아오고,
    // 중거리에서는 검을 휘둘러 땅을 타고 미끄러지는 검기(BossSwordWave)를 날린다.
    [RequireComponent(typeof(Monster))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class BossAI : MonoBehaviour, IBossPhaseMarks
    {
        // 보스 체력바 눈금(IBossPhaseMarks).
        public float[] PhaseMarks => new[] { enrageHealthFraction, finaleHealthFraction };

        [Header("이동/감지")]
        [SerializeField] private float moveSpeed = 2.5f;
        [SerializeField] private float attackRange = 1.4f;
        [SerializeField] private float gravityScale = 4f;
        // 근접 콤보(돌진/휩쓸기)의 칼끝 판정: 공격 모션에서 검을 내지른 칼끝이 발 기준 앞쪽 약 3.2유닛까지 뻗으므로,
        // 몸 앞쪽에 칼끝까지 닿는 상자 판정을 원형 판정과 함께 건다(칼끝에 스쳐도 맞는다).
        [SerializeField] private float swordReach = 3.2f;
        [SerializeField] private float swordHitHeight = 2.6f;

        // 공격 모션(Boss_Knight_Attack 8프레임)에서 칼이 지나가는 프레임: 3번째(가로 베기), 4번째(찌르기), 7번째(내려 베기).
        // 콤보 판정은 이 프레임이 시작될 때 나간다.
        private static readonly int[] SlashFrames = { 2, 3, 6 };
        private const int AttackFrameCount = 8;

        [Header("패턴 A: 돌진 3연타 (근접, 한 번 벨 때마다 조금씩 전진)")]
        [SerializeField] private float dashComboDuration = 1.05f; // 공격 모션 한 번(세 번 베기) 길이
        [SerializeField] private float dashStepDistance = 0.4f;
        [SerializeField] private float dashHitRadius = 1f;
        [SerializeField] private float dashDamageMultiplier = 1f;

        [Header("패턴 B: 휩쓸기 3연타 (넓은 범위, 마지막 내려 베기가 더 강함)")]
        [SerializeField] private float sweepComboDuration = 1.2f;
        [SerializeField] private float sweepRadius = 2f;
        [SerializeField] private float sweepDamageMultiplier = 0.9f;
        [SerializeField] private float sweepFinisherMultiplier = 1.3f;

        [Header("패턴 C: 점프 내려찍기 (멀리 있으면 플레이어 자리로 날아와 넓은 충격파)")]
        [SerializeField] private float jumpMinRange = 4.5f; // 이보다 멀리 떨어져 있으면 점프로 날아온다
        [SerializeField] private float jumpMaxDistance = 16f; // 한 번 점프로 이동하는 최대 거리(사실상 맵 어디든)
        [SerializeField] private float jumpDuration = 1.4f; // 8프레임 모션 전체 길이
        [SerializeField] private float jumpSlamRadius = 2.2f;
        [SerializeField] private float jumpDamageMultiplier = 1.6f;
        [SerializeField] private float jumpCooldown = 5f;
        // 검을 땅에 꽂는 순간 양옆 바닥에서 어둠의 기둥(BossDarkPillar)이 바깥쪽으로 차례로 세 번 솟구친다.
        [SerializeField] private int darkPillarSteps = 3;
        [SerializeField] private float darkPillarFirstOffset = 1.5f; // 몸 가운데에서 첫 기둥까지
        [SerializeField] private float darkPillarSpacing = 1.8f;     // 기둥 사이 간격(그림 폭이 약 1.7이라 기둥 사이가 거의 비지 않는다)
        [SerializeField] private float darkPillarInterval = 0.25f;
        // 분노(2페이즈)하면 기둥이 세 번에서 멈추지 않고 맵 양 끝까지 파도처럼 이어진다. 거리가 길어서 조금 더 빨리 퍼진다.
        [SerializeField] private float enragedDarkPillarInterval = 0.15f;
        [SerializeField] private float darkPillarScale = 1f;
        [SerializeField] private float darkPillarDamageMultiplier = 1f;

        [Header("패턴 D: 검기 (중거리에서 땅을 타고 미끄러지는 칼날)")]
        [SerializeField] private float waveMaxRange = 10f;
        [SerializeField] private float waveCooldown = 4.5f;
        [SerializeField] private float waveSwingDuration = 0.8f; // 기본 공격 모션 한 번
        [SerializeField, Range(0f, 1f)] private float waveReleaseTiming = 0.55f;
        [SerializeField] private float waveSpeed = 9f;
        [SerializeField] private float waveTravelRange = 12f;
        [SerializeField] private float waveScale = 1.8f; // 맞는 범위도 그림 크기에 맞춰 함께 커진다
        [SerializeField] private float waveDamageMultiplier = 1.2f;
        [SerializeField] private float waveForward = 0.9f; // 몸 중심에서 검기가 솟는 곳까지 앞쪽 거리
        [SerializeField] private float aboveThreshold = 1.8f; // 플레이어 발이 바닥보다 이만큼 높으면 대각선 검기로 노린다
        [SerializeField] private float aimedWaveHeight = 1.2f; // 대각선 검기가 출발하는 높이(검을 휘두르는 가슴께)

        [Header("패턴 E: 마검 소환 (검을 치켜들면 몸 주위에 마검 다섯 자루가 떠올라 하나씩 날아온다)")]
        [SerializeField] private int summonSwordCount = 5;
        [SerializeField] private float summonCooldown = 11f;
        [SerializeField] private float summonFirstDelay = 7f;      // 전투 시작 뒤 첫 소환까지
        [SerializeField] private float summonMinRange = 2.5f;      // 이보다 가까우면 근접 콤보를 먼저 쓴다
        [SerializeField] private float summonRaiseDuration = 0.6f; // 검을 치켜드는 모션(SpecialRaise)
        [SerializeField] private float summonSpawnInterval = 0.12f;
        [SerializeField] private float summonHold = 0.45f;         // 다 떠오른 뒤 쏘기 시작할 때까지
        [SerializeField] private float summonFireInterval = 0.5f;
        [SerializeField] private float enragedSummonFireInterval = 0.35f;
        [SerializeField] private float summonArcRadius = 2.9f;     // 마검이 늘어서는 부채꼴 반지름(칼끝 자리)
        [SerializeField] private float summonArcCenterHeight = 1.4f; // 발 기준 부채꼴 중심 높이
        [SerializeField] private float summonSwordScale = 0.78f;   // 걷기 그림 속 알리아스의 검(약 1.86유닛)과 같은 길이(그림 2.41유닛 x 0.78)
        [SerializeField] private float summonDamageMultiplier = 0.8f;

        [Header("분노 (체력 절반 이하)")]
        [SerializeField, Range(0f, 1f)] private float enrageHealthFraction = 0.5f;
        [SerializeField] private float enrageWaveDamageMultiplier = 0.9f; // 공격마다 양옆으로 함께 날아가는 검기
        [SerializeField] private float plantDuration = 1.2f;      // 땅에 검을 꽂고 무릎 꿇기(Plant 8프레임)
        [SerializeField] private float finalePlantDuration = 1.2f; // 종막: 검을 치켜들었다 내리꽂기(FinalePlant 8프레임)
        [SerializeField] private float finaleIdleCycle = 1.6f;     // 종막: 꽂은 뒤 무릎 꿇은 대기 한 바퀴(FinalePlantIdle 8프레임, 느린 숨)
        [SerializeField] private float raiseDuration = 0.8f;      // 검을 하늘로 치켜들기(SpecialRaise 4프레임)
        [SerializeField] private float raiseHold = 0.6f;          // 치켜든 채로 검게 물드는 순간 잠깐 멈춤
        // 분노하면 몸이 어둡게 가라앉는다. 예전엔 거의 검정(0.2, 0.17, 0.24)이라 갑옷·망토 디테일이 뭉개졌는데,
        // 지금은 흑염 오라와 안광이 각성을 보여 주므로 그림이 살아 있을 만큼만 어둡게 둔다.
        [SerializeField] private Color enragedColor = new Color(0.5f, 0.42f, 0.58f);
        [SerializeField] private float enragedSpeedScale = 1.3f;   // 분노 후 이동 속도
        [SerializeField] private float enragedCooldownScale = 0.65f; // 분노 후 패턴 사이 간격/쿨타임
        // 눈에서 흩날리는 붉은 실크(Effects/AliasEyeSilk). 피벗이 실크 왼쪽 끝(CharacterArtPostprocessor)이라 그 끝을 눈에 붙인다.
        // 걷기 그림(전투 중 가장 오래 보이는 모습) 속 투구 눈 자리: 피벗 기준 앞으로 약 0.13, 위로 2.13(192px = 1칸).
        // 실크가 투구에 묻혀 보여 눈 자리보다 조금 위(2.3)에 붙인다.
        // 왼쪽을 볼 때 화면 오른쪽 눈(뒤쪽 눈)에서 실크가 시작되도록 앞쪽 눈보다 조금 뒤로 잡았다.
        // 안광(AliasEyeGlow)을 투구 눈 자리에 겹쳐 그리고 실크도 그 빛 한가운데서 뻗어 나오게 해서, 실크만 쓸 때(2.3)보다 눈에 가깝게 둔다.
        [SerializeField] private Vector2 eyeOffset = new Vector2(0.13f, 2.2f);
        [SerializeField] private float silkFrameDuration = 0.08f;

        [Header("분노 각성 이펙트")]
        // 검을 치켜드는 순간 발밑에서 솟구치는 검보라 불꽃 기둥(8프레임 한 번).
        [SerializeField] private float awakenBurstFrameDuration = 0.07f;
        // 분노한 뒤로 몸 뒤에서 계속 일렁이는 흑염 오라(6프레임 반복). 그림 속 빈 실루엣이 알리아스 몸을 감싸도록 가로로 조금 넓힌다.
        [SerializeField] private float auraFrameDuration = 0.1f;
        [SerializeField] private Vector2 auraScale = new Vector2(1.35f, 1f);
        [SerializeField] private Vector2 auraOffset = Vector2.zero;
        [SerializeField, Range(0f, 1f)] private float auraAlpha = 1f; // 먹물처럼 진한 그림자 불꽃이라 그대로 다 보이게
        [SerializeField] private float auraFadeIn = 0.45f;
        // 2페이즈 오오라(빛나는 보랏빛 불꽃 기둥 + 발밑 마법진, 8프레임씩 반복). 그림이 있으면 위의 흑염 오라 대신 쓴다.
        // 크기는 오오라가 나타나는 순간 알리아스 몸 키에 맞춘다(불꽃은 몸 키의 phase2AuraHeight배, 마법진 폭은 phase2CircleWidth배).
        [SerializeField] private float phase2AuraHeight = 1.3f;
        [SerializeField] private float phase2CircleWidth = 1.5f;
        [SerializeField, Range(0f, 1f)] private float phase2AuraAlpha = 0.8f; // 언릿 빛이라 블룸에 하얗게 번지지 않게 조금 낮춘다
        [SerializeField] private float phase2FrameDuration = 0.08f;
        // 투구 눈에서 타오르는 붉은 안광(4프레임 반복).
        [SerializeField] private float eyeGlowFrameDuration = 0.08f;
        [SerializeField] private float eyeGlowScale = 0.7f; // 원래 크기면 빛 무리가 투구 윗부분을 거의 덮는다

        [Header("종막: 검의 의식 (분노 후 체력 30% 이하에서 한 번)")]
        [SerializeField, Range(0f, 1f)] private float finaleHealthFraction = 0.3f;
        [SerializeField] private int finaleSwordCount = 4;
        [SerializeField] private float finaleSwordHpFraction = 0.05f; // 마검 하나의 체력 = 알리아스 최대 체력 x 이 비율
        [SerializeField] private float finaleTimeLimit = 15f;
        [SerializeField] private float finaleBossCircleScale = 1.8f;
        [SerializeField] private float finalePlatformCircleScale = 0.7f;
        [SerializeField] private float finaleStandDelay = 0.8f;       // 의식이 깨진 뒤 무릎 꿇은 채 잠깐 비틀거리는 시간

        [Header("피격")]
        // 맞아도 경직되지 않는다(경직 전용 모션이 없어 대기 모습으로 굳어 보였다). 대신 붉게 번쩍이기만 한다.
        [SerializeField] private bool staggerOnHit = false;
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.45f, 0.45f);
        [SerializeField] private float hitFlashDuration = 0.1f;

        [SerializeField] private float patternCooldown = 1.2f;

        [Header("경직 / 슈퍼아머")]
        [SerializeField] private float staggerFlinchDuration = 0.35f; // 스킬 시전 중 맞으면 경직되는 시간
        [SerializeField] private float superArmorInterval = 10f; // 피격 여부와 상관없이 이 주기마다 슈퍼아머 발동
        [SerializeField] private float superArmorDuration = 3f;
        [SerializeField] private Color superArmorColor = new Color(1f, 0.85f, 0.2f);

        private Monster monster;
        private Rigidbody2D body;
        private SpriteRenderer spriteRenderer;
        private MonsterAttackSpriteAnimator attackAnimator;
        private Character target;
        private Color normalColor;

        private bool isAttacking;
        private bool nextIsDash = true;

        // 필살기(릴리의 리듬 대결 미니게임에서 적 턴에 발동): 체력이 각 문턱(50%, 20%) 이하로 처음 내려간 뒤의 적 턴에 한 번씩 쓴다.
        // 검을 들어올리고(SpecialRaise) → 기운을 모으다가(SpecialCharge 반복) → 기본 공격 모션과 함께 검기(Effects/BossSwordWave)를 날린다.
        private static readonly float[] SpecialMoveHealthFractions = { 0.5f, 0.2f };
        public const string SpecialRaisePath = "Art/Monsters/BossKnight/SpecialRaise";
        public const string SpecialChargePath = "Art/Monsters/BossKnight/SpecialCharge";
        public const string SwordWavePath = "Art/Effects/BossSwordWave";
        // 지금까지 쓴 필살기 횟수(0부터). 두 번째 필살기는 더 어려운 채보로 나온다.
        public int SpecialMovesUsed { get; private set; }
        public bool ShouldUseSpecialMove => !monster.IsDead && SpecialMovesUsed < CrossedSpecialThresholds();

        // 한 방에 두 문턱을 함께 넘었으면 필살기는 한 번만 쓰고 지나간다(연달아 두 번 쓰지 않게).
        public void MarkSpecialMoveUsed() => SpecialMovesUsed = CrossedSpecialThresholds();

        private int CrossedSpecialThresholds()
        {
            int crossed = 0;
            foreach (float fraction in SpecialMoveHealthFractions)
            {
                if (monster.CurrentHp <= monster.MaxHp * fraction) crossed++;
            }
            return crossed;
        }
        // 보스방 등장 연출(BossIntroCutscene) 동안은 아무 행동도 하지 않고 제자리에서 대기 모션만 한다.
        private bool isHoldingForIntro;
        private bool isStaggered;
        private bool isSuperArmor;
        private float jumpCooldownTimer;
        private float waveCooldownTimer;
        private float summonCooldownTimer;
        private const string SummonChargeClip = "SummonCharge";
        private readonly List<AliasFlyingSword> summonedSwords = new List<AliasFlyingSword>();
        private Sprite[] summonSwordFrames;
        private Coroutine hitFlashRoutine;
        // 분노 전환: 체력이 절반 아래로 처음 떨어지면 하던 패턴을 마친 뒤 땅에 검을 꽂고 대사를 하고, 검을 치켜들며 분노한다.
        private bool enrageQueued;
        private bool enraged;
        private SpriteRenderer eyeSilk;
        private Sprite[] silkFrames;
        private float silkTimer;
        private int silkIndex;
        private SpriteRenderer eyeGlow;
        private Sprite[] glowFrames;
        private float glowTimer;
        private int glowIndex;
        private SpriteRenderer aura;
        private Sprite[] auraFrames;
        private float auraTimer, auraAge;
        private int auraIndex;
        private SpriteRenderer auraCircle;
        private Sprite[] circleFrames;
        private bool phase2Aura;                // 새 2페이즈 오오라를 쓰는 중
        private Vector2 auraLocalScale, circleLocalScale;
        public const string Phase2AuraPath = "Art/Effects/AliasPhase2Aura";
        public const string Phase2CirclePath = "Art/Effects/AliasPhase2Circle";
        private const string PlantClip = "Plant";
        private const string PlantHoldClip = "PlantHold";
        private const string RaiseClip = "Raise";
        public const string PlantPath = "Art/Monsters/BossKnight/Plant";
        // 종막 전용 검 꽂기(2026-12-03 새 8프레임): 검을 머리 위로 치켜들었다가 땅에 내리꽂고 보랏빛 불길 속에 무릎 꿇는다.
        private const string FinalePlantClip = "FinalePlant";
        private const string FinalePlantHoldClip = "FinalePlantHold";
        public const string FinalePlantPath = "Art/Monsters/BossKnight/FinalePlant";
        // 검을 꽂은 뒤 의식이 끝날 때까지 무릎 꿇은 채 보랏빛 불길이 일렁이는 대기(8프레임 반복).
        public const string FinalePlantIdlePath = "Art/Monsters/BossKnight/FinalePlantIdle";
        public const string EyeSilkPath = "Art/Effects/AliasEyeSilk";
        public const string EyeGlowPath = "Art/Effects/AliasEyeGlow";
        public const string AwakenBurstPath = "Art/Effects/AliasAwakenBurst";
        public const string DarkAuraPath = "Art/Effects/AliasDarkAura";
        // 검을 꽂은 채 하는 대사. 보스 대화창을 가진 등장 연출(BossIntroCutscene)이 채워 넣는다(없으면 대사 없이 넘어간다).
        public System.Func<IEnumerator> EnrageTalk { get; set; }
        // 분노(2페이즈)했거나 분노 전환을 기다리는 중인가. 관리자 모드가 2페이즈로 바로 넘길 때 쓴다.
        public bool IsPhaseTwo => enraged || enrageQueued;
        public event System.Action OnEnraged;
        // 종막(검의 의식) 직전 대사. 보스 대화창을 가진 등장 연출(BossIntroCutscene)이 채워 넣는다.
        public System.Func<IEnumerator> FinaleTalk { get; set; }
        // 종막 파훼에 실패했을 때 처형 직전 대사. 마찬가지로 BossIntroCutscene이 채워 넣는다.
        public System.Func<IEnumerator> ExecutionTalk { get; set; }
        private bool finaleQueued;
        private bool finaleUsed;
        private AliasSwordRitual ritual;
        private Coroutine patternRoutine;
        private Coroutine staggerRoutine;
        private Coroutine superArmorCycleRoutine;

        private void Awake()
        {
            monster = GetComponent<Monster>();
            body = GetComponent<Rigidbody2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            attackAnimator = GetComponent<MonsterAttackSpriteAnimator>();
            body.gravityScale = gravityScale;
            body.freezeRotation = true;
            normalColor = spriteRenderer.color;
            jumpCooldownTimer = jumpCooldown * 0.5f; // 보스전 시작하자마자 뛰어들지 않도록 약간 늦춘다
            if (attackAnimator != null)
            {
                var plant = LoadSorted(PlantPath);
                if (plant.Length > 0)
                {
                    attackAnimator.AddClip(PlantClip, plant);
                    attackAnimator.AddClip(PlantHoldClip, new[] { plant[plant.Length - 1] });
                }
                var finalePlant = LoadSorted(FinalePlantPath);
                if (finalePlant.Length > 0)
                {
                    attackAnimator.AddClip(FinalePlantClip, finalePlant);
                    var finaleIdle = LoadSorted(FinalePlantIdlePath);
                    attackAnimator.AddClip(FinalePlantHoldClip, finaleIdle.Length > 0 ? finaleIdle : new[] { finalePlant[finalePlant.Length - 1] });
                }
                attackAnimator.AddClip(RaiseClip, SpecialRaisePath);
                attackAnimator.AddClip(SummonChargeClip, SpecialChargePath);
            }
            waveCooldownTimer = waveCooldown * 0.5f;
            summonCooldownTimer = summonFirstDelay;
            summonSwordFrames = LoadSorted(AliasSwordRitual.SwordPath);

            target = Object.FindFirstObjectByType<Character>();
            monster.OnDamaged += HandleDamaged;
            monster.OnDied += HandleDied;

            if (staggerOnHit) superArmorCycleRoutine = StartCoroutine(SuperArmorCycleRoutine());
        }

        // 종막 의식을 보기 전까지는 어떤 한 방에도 쓰러지지 않는다(체력 1로 버틴다). 예전엔 맞은 뒤에야 버티기를 켜서
        // 체력 30% 위에서 한 번에 큰 피해를 받으면 분노·종막 없이 그대로 쓰러졌다. 의식이 끝나면(FinaleRoutine) 풀린다.
        private void Start()
        {
            if (monster != null && !monster.IsMinigameOpponent && !finaleUsed) monster.SurviveLethalHit = true;
        }

        // 플레이어의 W(악마의 손)처럼 연타로 경직을 노리는 스킬이 맞는 동안 계속 호출해서
        // 슈퍼아머 주기를 처음부터 다시 세게 만든다. 이미 슈퍼아머 상태였다면 즉시 풀어준다.
        // 이 스킬이 끝나고 호출이 멈추면, 그 시점부터 다시 정상적으로 10초 주기가 흐른다.
        public void ResetSuperArmorTimer()
        {
            if (monster.IsDead || !staggerOnHit) return;

            if (superArmorCycleRoutine != null) StopCoroutine(superArmorCycleRoutine);

            if (isSuperArmor)
            {
                isSuperArmor = false;
                spriteRenderer.color = normalColor;
            }

            superArmorCycleRoutine = StartCoroutine(SuperArmorCycleRoutine());
        }

        private void OnDestroy()
        {
            // 의식 도중 스테이지가 다시 지어지면(사망/포탈) 마검과 마법진, 제한 시간 표시를 함께 걷어 낸다.
            if (ritual != null) ritual.Abort();
            if (monster != null)
            {
                monster.OnDamaged -= HandleDamaged;
                monster.OnDied -= HandleDied;
            }
        }

        // 등장 연출이 시작될 때 호출한다. 슈퍼아머 주기도 전투가 시작될 때까지 멈춰 둔다(대화 중에 몸이 번쩍이지 않게).
        public void HoldForIntro()
        {
            isHoldingForIntro = true;
            if (superArmorCycleRoutine != null)
            {
                StopCoroutine(superArmorCycleRoutine);
                superArmorCycleRoutine = null;
            }
        }

        // 등장 대사가 끝나면 호출한다. 맵 반대편에 있는 플레이어에게 거리 제한 없이 점프 내려찍기로 뛰어든 뒤
        // 평소 AI로 돌아간다. 플레이어가 서 있던 자리에 내려찍지만 피해는 주지 않는다(연출에서 플레이어가 대시로 피한다).
        // onLanded는 착지하는 순간 호출된다.
        // landingY: 높은 곳(등장 연출의 언덕)에서 뛰어내릴 때 준다. 이때는 중력 대신 포물선을 그리며
        // 그 높이까지 내려온다.
        public void BeginFightWithJump(float duration, System.Action onLanded, float? landingY = null)
        {
            isHoldingForIntro = false;
            if (staggerOnHit && superArmorCycleRoutine == null) superArmorCycleRoutine = StartCoroutine(SuperArmorCycleRoutine());
            if (!CanJumpAttack)
            {
                onLanded?.Invoke();
                return;
            }
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            patternRoutine = StartCoroutine(RunJumpPattern(float.MaxValue, duration, onLanded, introJump: true, landingY: landingY));
        }

        private static Sprite[] LoadSorted(string path)
        {
            var loaded = Resources.LoadAll<Sprite>(path);
            System.Array.Sort(loaded, (a, b) => string.CompareOrdinal(a.name, b.name));
            return loaded;
        }

        private void Update()
        {
            UpdateEyeSilk();
            UpdateEyeGlow();
            UpdateAura();
            if (jumpCooldownTimer > 0f && !isAttacking) jumpCooldownTimer -= Time.deltaTime;
            if (waveCooldownTimer > 0f && !isAttacking) waveCooldownTimer -= Time.deltaTime;
            if (summonCooldownTimer > 0f && !isAttacking && !isHoldingForIntro) summonCooldownTimer -= Time.deltaTime;
        }

        private void FixedUpdate()
        {
            if (isHoldingForIntro || monster.IsMinigameOpponent || monster.IsDead || isStaggered || monster.IsImmobilized || target == null || target.IsDead)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }

            // 패턴이 이미 진행 중이면 사거리를 다시 확인하지 않는다. 즉, 한 번 시작된 공격은
            // 플레이어가 도중에 사거리 밖으로 나가도 끝까지(RunNextPattern이 끝날 때까지) 재생된다.
            // (맞아서 경직되는 것과는 별개 - 피격 중단은 HandleDamaged에서만 일어난다.)
            if (isAttacking)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }

            if (enrageQueued && !enraged)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                patternRoutine = StartCoroutine(EnrageRoutine());
                return;
            }

            if (finaleQueued && enraged)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                patternRoutine = StartCoroutine(FinaleRoutine());
                return;
            }

            float distance = target.transform.position.x - transform.position.x;
            // 플레이어가 높은 발판 위(칼이 닿지 않는 곳)에 있으면, 근접 거리여도 대각선 검기로 노린다.
            if (PlayerIsAbove() && waveCooldownTimer <= 0f && attackAnimator != null && attackAnimator.HasFrames)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                patternRoutine = StartCoroutine(RunSwordWavePattern());
            }
            else if (Mathf.Abs(distance) <= attackRange)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                patternRoutine = StartCoroutine(RunNextPattern());
            }
            else if (Mathf.Abs(distance) >= summonMinRange && summonCooldownTimer <= 0f && CanSummonSwords)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                patternRoutine = StartCoroutine(RunSwordSummonPattern());
            }
            else if (Mathf.Abs(distance) >= jumpMinRange && jumpCooldownTimer <= 0f && CanJumpAttack)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                patternRoutine = StartCoroutine(RunJumpPattern(jumpMaxDistance, jumpDuration, null));
            }
            else if (Mathf.Abs(distance) <= waveMaxRange && waveCooldownTimer <= 0f && attackAnimator != null && attackAnimator.HasFrames)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                patternRoutine = StartCoroutine(RunSwordWavePattern());
            }
            else
            {
                float direction = Mathf.Sign(distance);
                body.linearVelocity = new Vector2(direction * moveSpeed, body.linearVelocity.y);
                spriteRenderer.flipX = direction < 0f;
            }
        }

        // 맞으면 경직한다 (패턴 시전 중이었다면 그 패턴도 즉시 끊긴다).
        // W처럼 짧은 간격으로 계속 맞으면, 매 타격마다 경직이 새로 갱신되어 계속 경직 상태로 유지된다.
        // 슈퍼아머 상태일 때는 경직 없이 데미지만 받는다.
        private void HandleDamaged(Monster hitMonster, float damage)
        {
            if (monster.IsDead) return;
            if (!enraged && !enrageQueued && !monster.IsMinigameOpponent && monster.CurrentHp <= monster.MaxHp * enrageHealthFraction)
            {
                enrageQueued = true;
                monster.SurviveLethalHit = true; // 분노 전환 전에 쓰러지지 않게
            }
            // 분노한 뒤(또는 분노를 기다리는 중에) 체력이 30% 아래로 처음 떨어지면 종막 의식을 한 번 예약한다.
            if ((enraged || enrageQueued) && !finaleUsed && !finaleQueued && !monster.IsMinigameOpponent
                && monster.CurrentHp <= monster.MaxHp * finaleHealthFraction)
            {
                finaleQueued = true;
                monster.SurviveLethalHit = true; // 의식을 보기 전에 쓰러지지 않게
            }
            if (!staggerOnHit)
            {
                if (hitFlashRoutine != null) StopCoroutine(hitFlashRoutine);
                hitFlashRoutine = StartCoroutine(HitFlashRoutine());
                return;
            }
            if (isSuperArmor) return;

            if (isAttacking)
            {
                InterruptPattern();
            }
            else
            {
                RefreshStagger();
            }
        }

        private IEnumerator HitFlashRoutine()
        {
            spriteRenderer.color = hitFlashColor;
            yield return new WaitForSeconds(hitFlashDuration);
            spriteRenderer.color = normalColor;
            hitFlashRoutine = null;
        }

        private void InterruptPattern()
        {
            if (patternRoutine != null)
            {
                StopCoroutine(patternRoutine);
                patternRoutine = null;
            }
            isAttacking = false;
            if (attackAnimator != null) attackAnimator.Stop();
            DismissSummonedSwords();
            RefreshStagger();
        }

        private void RefreshStagger()
        {
            if (staggerRoutine != null) StopCoroutine(staggerRoutine);
            staggerRoutine = StartCoroutine(StaggerRoutine());
        }

        private IEnumerator StaggerRoutine()
        {
            isStaggered = true;
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);

            yield return new WaitForSeconds(staggerFlinchDuration);

            isStaggered = false;
            staggerRoutine = null;
        }

        // 맞았는지 여부와 상관없이, 일정 주기(superArmorInterval)마다 계속 슈퍼아머를 부여한다.
        private IEnumerator SuperArmorCycleRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(superArmorInterval);

                isSuperArmor = true;
                isStaggered = false; // 경직 중이었다면 즉시 풀고 슈퍼아머로 전환
                spriteRenderer.color = superArmorColor;

                yield return new WaitForSeconds(superArmorDuration);

                isSuperArmor = false;
                spriteRenderer.color = normalColor;
            }
        }

        // 두 패턴을 번갈아 시전한다. 둘 다 공격 모션 한 번(가로 베기 → 찌르기 → 내려 베기)에 맞춘 3연타다.
        private IEnumerator RunNextPattern()
        {
            isAttacking = true;
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);

            bool useDash = nextIsDash;
            nextIsDash = !nextIsDash;

            float patternDuration = useDash ? dashComboDuration : sweepComboDuration;
            // 위험 예고: 첫 베기까지 칼이 닿을 범위에 붉은 상자와 "!". 돌진 콤보는 앞으로 나아가는 거리까지, 휩쓸기는 몸 양옆.
            {
                float warn = Mathf.Max(0.3f, SlashTime(0, patternDuration));
                float dir = FacingToTarget().x;
                var bodyCollider = GetComponent<Collider2D>();
                float baseY = bodyCollider != null ? bodyCollider.bounds.min.y : transform.position.y;
                if (useDash)
                {
                    float reach = dashStepDistance * SlashFrames.Length + swordReach;
                    Aethoria.Fx.DangerFx.Area(new Vector2(transform.position.x + dir * reach * 0.5f, baseY + swordHitHeight * 0.5f),
                        new Vector2(reach, swordHitHeight), warn);
                }
                else
                {
                    float half = Mathf.Max(sweepRadius, swordReach);
                    Aethoria.Fx.DangerFx.Area(new Vector2(transform.position.x, baseY + swordHitHeight * 0.5f), new Vector2(half * 2f, swordHitHeight), warn);
                }
            }
            if (attackAnimator != null) attackAnimator.Play(patternDuration);
            SfxPlayer.Play(SfxPlayer.AliasAttack);

            yield return useDash ? DashComboRoutine(patternDuration) : SweepComboRoutine(patternDuration);
            yield return new WaitForSeconds(patternCooldown);

            isAttacking = false;
            patternRoutine = null;
        }

        // 공격 모션의 i번째 베기 프레임이 시작될 때까지 기다린다. elapsed는 모션 시작부터 지금까지 기다린 시간.
        private static IEnumerator WaitForSlash(int slashIndex, float duration, float elapsed)
        {
            float slashTime = duration * SlashFrames[slashIndex] / AttackFrameCount;
            if (slashTime > elapsed) yield return new WaitForSeconds(slashTime - elapsed);
        }

        private static float SlashTime(int slashIndex, float duration) => duration * SlashFrames[slashIndex] / AttackFrameCount;

        private IEnumerator DashComboRoutine(float duration)
        {
            float elapsed = 0f;
            for (int i = 0; i < SlashFrames.Length; i++)
            {
                yield return WaitForSlash(i, duration, elapsed);
                elapsed = SlashTime(i, duration);
                if (monster.IsDead) yield break;

                Vector2 direction = FacingToTarget();
                spriteRenderer.flipX = direction.x < 0f;
                body.position += direction * dashStepDistance;

                DealDamageAt((Vector2)transform.position + direction * 0.6f, dashHitRadius, dashDamageMultiplier, direction.x);
                if (i == SlashFrames.Length - 1) FireEnragedWaves();
            }
            yield return new WaitForSeconds(duration - elapsed);
        }

        private IEnumerator SweepComboRoutine(float duration)
        {
            float elapsed = 0f;
            for (int i = 0; i < SlashFrames.Length; i++)
            {
                yield return WaitForSlash(i, duration, elapsed);
                elapsed = SlashTime(i, duration);
                if (monster.IsDead) yield break;

                bool isFinisher = i == SlashFrames.Length - 1;
                float multiplier = isFinisher ? sweepFinisherMultiplier : sweepDamageMultiplier;
                // 칼끝 판정은 그림이 보고 있는 쪽으로 건다(휩쓸기는 도중에 돌아서지 않는다).
                DealDamageAt(transform.position, sweepRadius, multiplier, spriteRenderer.flipX ? -1f : 1f);
                if (isFinisher) FireEnragedWaves();
            }
            yield return new WaitForSeconds(duration - elapsed);
        }

        // 검기: 플레이어 쪽을 보고 검을 크게 한 번 휘두르면(기본 공격 모션) 앞쪽 바닥에서 보랏빛 칼날이 솟아 땅을 타고 날아간다.
        private IEnumerator RunSwordWavePattern()
        {
            isAttacking = true;
            waveCooldownTimer = waveCooldown;
            Vector2 direction = FacingToTarget();
            spriteRenderer.flipX = direction.x < 0f;
            attackAnimator.Play(waveSwingDuration);
            SfxPlayer.Play(SfxPlayer.AliasAttack);
            // 위험 예고: 검기가 솟을 때까지 검기가 땅을 타고 날아갈 길 전체에 붉은 상자와 "!".
            if (!PlayerIsAbove())
            {
                var zoneCollider = GetComponent<Collider2D>();
                float zoneY = zoneCollider != null ? zoneCollider.bounds.min.y : transform.position.y;
                Rect arena = GameBootstrap.CurrentMapBounds;
                float from = transform.position.x + direction.x * waveForward;
                float to = Mathf.Clamp(from + direction.x * waveTravelRange, arena.xMin, arena.xMax);
                Aethoria.Fx.DangerFx.Area(new Vector2((from + to) * 0.5f, zoneY + 0.8f), new Vector2(Mathf.Abs(to - from), 1.6f), waveSwingDuration * waveReleaseTiming);
            }

            yield return new WaitForSeconds(waveSwingDuration * waveReleaseTiming);
            if (monster.IsDead) yield break;
            var bodyCollider = GetComponent<Collider2D>();
            float groundY = bodyCollider != null ? bodyCollider.bounds.min.y : transform.position.y;
            if (PlayerIsAbove()) LaunchAimedWave(waveDamageMultiplier);
            else BossSwordWave.Launch(new Vector2(transform.position.x + direction.x * waveForward, groundY), direction.x,
                monster.Attack * waveDamageMultiplier, waveSpeed, waveTravelRange, waveScale);
            // 분노 중이면 등 뒤로도 한 줄기 더 날린다(앞쪽은 이미 날아가고 있다).
            if (IsEnraged) LaunchWave(-direction.x, enrageWaveDamageMultiplier);

            yield return new WaitForSeconds(waveSwingDuration * (1f - waveReleaseTiming));
            yield return new WaitForSeconds(patternCooldown);
            isAttacking = false;
            patternRoutine = null;
        }

        private bool CanSummonSwords => attackAnimator != null && attackAnimator.HasClip(RaiseClip)
            && summonSwordFrames != null && summonSwordFrames.Length > 0;

        // 마검 소환(2026-12-07): 검을 높이 치켜들면(SpecialRaise → 치켜든 채 기를 모으는 SpecialCharge 반복)
        // 몸 주위 부채꼴 자리에 마검이 하나씩 떠올라 칼끝을 바깥으로 향한다. 잠깐 뒤 한 자루씩 칼끝을 네크로시아에게 돌려
        // 붉은 경고선을 띄우고 쏘아 보낸다(AliasFlyingSword). 분노하면 더 빠른 간격으로 날아온다.
        private IEnumerator RunSwordSummonPattern()
        {
            isAttacking = true;
            summonCooldownTimer = summonCooldown;
            Vector2 facing = FacingToTarget();
            spriteRenderer.flipX = facing.x < 0f;

            attackAnimator.PlayClipAndHold(RaiseClip, summonRaiseDuration);
            yield return new WaitForSeconds(summonRaiseDuration);
            if (monster.IsDead) yield break;
            if (attackAnimator.HasClip(SummonChargeClip)) attackAnimator.PlayClipLoop(SummonChargeClip, 0.6f);

            var swordFrames = summonSwordFrames;
            var bodyCollider = GetComponent<Collider2D>();
            float groundY = bodyCollider != null ? bodyCollider.bounds.min.y : transform.position.y;
            Vector2 arcCenter = new Vector2(transform.position.x, groundY + summonArcCenterHeight);
            Vector2 chest = new Vector2(transform.position.x, groundY + 1.4f);
            SfxPlayer.TryPlay(SfxPlayer.AliasMagicCircle, 0.8f);

            // 부채꼴: 왼쪽 아래(160°)부터 오른쪽 아래(20°)까지 머리 위를 감싸듯 늘어선다.
            summonedSwords.Clear();
            for (int i = 0; i < summonSwordCount; i++)
            {
                float t = summonSwordCount > 1 ? i / (float)(summonSwordCount - 1) : 0.5f;
                float angle = Mathf.Lerp(160f, 20f, t) * Mathf.Deg2Rad;
                var outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var sword = AliasFlyingSword.Spawn(swordFrames[i % swordFrames.Length], chest, arcCenter + outward * summonArcRadius,
                    outward, summonSwordScale, groundY, monster.Attack, summonDamageMultiplier, i * 0.7f, transform.parent);
                summonedSwords.Add(sword);
                yield return new WaitForSeconds(summonSpawnInterval);
                if (monster.IsDead) yield break;
            }
            yield return new WaitForSeconds(summonHold);

            // 네크로시아와 가까운 쪽 끝부터 차례로 쏜다(부채꼴을 따라 쓸어 오는 느낌).
            bool fromRight = target != null && target.transform.position.x > transform.position.x;
            float interval = IsEnraged ? enragedSummonFireInterval : summonFireInterval;
            for (int n = 0; n < summonedSwords.Count; n++)
            {
                if (monster.IsDead) yield break;
                var sword = summonedSwords[fromRight ? summonedSwords.Count - 1 - n : n];
                if (sword != null) sword.Fire(target);
                yield return new WaitForSeconds(interval);
            }
            summonedSwords.Clear();

            attackAnimator.Stop();
            yield return new WaitForSeconds(patternCooldown);
            isAttacking = false;
            patternRoutine = null;
        }

        // 아직 쏘지 않고 떠 있는 마검을 거둔다(쓰러지거나 패턴이 끊겼을 때).
        private void DismissSummonedSwords()
        {
            foreach (var sword in summonedSwords)
            {
                if (sword != null && !sword.Firing) sword.Dismiss();
            }
            summonedSwords.Clear();
        }

        // 분노한 뒤로는 모든 공격의 결정타(콤보 마지막 타/점프 착지/검기)에 양옆으로 검기가 함께 날아간다.
        private bool IsEnraged => enraged && !monster.IsDead;

        // 분노 전환: 플레이어 조작을 잠깐 막고 → 땅에 검을 꽂고 무릎 꿇은 채(Plant) 대사 → 검을 하늘로 치켜드는 순간(SpecialRaise)
        // 온몸이 검게 물들고 눈에서 붉은 실크가 흩날리며 화면이 흔들린다 → 빨라진 패턴으로 다시 싸운다.
        private IEnumerator EnrageRoutine()
        {
            isAttacking = true;
            var playerMovement = target != null ? target.GetComponent<CharacterMovement2D>() : null;
            if (playerMovement != null) playerMovement.SetCutsceneLocked(true);
            spriteRenderer.flipX = FacingToTarget().x < 0f;

            if (attackAnimator.HasClip(PlantClip))
            {
                attackAnimator.PlayClip(PlantClip, plantDuration);
                yield return new WaitForSeconds(plantDuration);
                attackAnimator.PlayClipLoop(PlantHoldClip, 1f);
            }

            if (EnrageTalk != null) yield return EnrageTalk();
            else yield return new WaitForSeconds(0.8f);

            if (attackAnimator.HasClip(RaiseClip))
            {
                attackAnimator.PlayClip(RaiseClip, raiseDuration);
                yield return new WaitForSeconds(raiseDuration * 0.75f);
            }

            // 검을 치켜든 순간: 발밑에서 검보라 불꽃 기둥이 솟구치고, 하얗게 번쩍였다가 어둡게 가라앉으며
            // 몸 뒤로 흑염 오라가 피어오르고, 눈에 붉은 안광이 타오르며 실크가 흩날린다.
            enraged = true;
            enrageQueued = false;
            normalColor = enragedColor;
            SfxPlayer.TryPlay(SfxPlayer.AliasAwaken);
            SpawnAwakenBurst();
            ShowAura();
            ShowEyeSilk();
            ShowEyeGlow();
            var cam = Camera.main;
            var cameraFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            if (cameraFollow != null) cameraFollow.Shake(0.5f, 0.35f);
            for (float t = 0f; t < raiseHold; t += Time.deltaTime)
            {
                spriteRenderer.color = Color.Lerp(Color.white, enragedColor, t / (raiseHold * 0.6f));
                yield return null;
            }
            spriteRenderer.color = enragedColor;
            attackAnimator.Stop();

            moveSpeed *= enragedSpeedScale;
            patternCooldown *= enragedCooldownScale;
            jumpCooldown *= enragedCooldownScale;
            waveCooldown *= enragedCooldownScale;
            summonCooldown *= enragedCooldownScale;
            summonCooldownTimer = Mathf.Max(summonCooldownTimer, 3f);
            jumpCooldownTimer = 0.6f;
            waveCooldownTimer = 0.3f;
            // 종막 의식을 아직 보지 않았으면 의식이 끝날 때까지는 계속 버틴다.
            monster.SurviveLethalHit = !finaleUsed;
            if (playerMovement != null) playerMovement.SetCutsceneLocked(false);
            OnEnraged?.Invoke();

            isAttacking = false;
            patternRoutine = null;
        }

        // 종막: 검의 의식. 조작을 막고 대사 → 땅에 검을 꽂고 무릎 꿇기(Plant) → 발밑에 마법진이 열리고 발판마다 마검이 떨어진다
        // (AliasSwordRitual). 마검이 다 꽂히면 조작이 풀리고 제한 시간 안에 모두 부숴야 한다. 그동안 알리아스는 무릎 꿇은 채
        // 피해를 받지 않는다. 다 부수면 의식이 깨지고 알리아스가 일어나 다시 싸운다(이제 쓰러질 수 있다).
        // 실패하면 의식이 네크로시아를 처형한다(발판 붕괴 → 사슬 구속 → 무차별 참격 → 즉사).
        private IEnumerator FinaleRoutine()
        {
            isAttacking = true;
            finaleQueued = false;
            finaleUsed = true;
            monster.Invulnerable = true;
            var playerMovement = target != null ? target.GetComponent<CharacterMovement2D>() : null;
            if (playerMovement != null) playerMovement.SetCutsceneLocked(true);
            spriteRenderer.flipX = FacingToTarget().x < 0f;
            // 의식 내내 제자리에 박혀 있다: 네크로시아가 몸으로 밀어도 밀리지 않게 가로 위치를 고정한다(중력은 그대로).
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            body.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;

            if (FinaleTalk != null) yield return FinaleTalk();
            else yield return new WaitForSeconds(0.6f);

            // 검을 치켜들어 내리꽂는 순간부터 종막 개시 효과음이 울린다.
            SfxPlayer.Play(SfxPlayer.AliasFinaleStart);
            if (attackAnimator.HasClip(FinalePlantClip))
            {
                attackAnimator.PlayClip(FinalePlantClip, finalePlantDuration);
                yield return new WaitForSeconds(finalePlantDuration);
                attackAnimator.PlayClipLoop(FinalePlantHoldClip, finaleIdleCycle);
            }
            else if (attackAnimator.HasClip(PlantClip))
            {
                attackAnimator.PlayClip(PlantClip, plantDuration);
                yield return new WaitForSeconds(plantDuration);
                attackAnimator.PlayClipLoop(PlantHoldClip, 1f);
            }

            var bodyCollider = GetComponent<Collider2D>();
            float groundY = bodyCollider != null ? bodyCollider.bounds.min.y : transform.position.y;
            ritual = AliasSwordRitual.Begin(new Vector2(transform.position.x, groundY), groundY, target, new AliasSwordRitual.Settings
            {
                swordCount = finaleSwordCount,
                swordHp = Mathf.Max(1f, monster.MaxHp * finaleSwordHpFraction),
                timeLimit = finaleTimeLimit,
                bossCircleScale = finaleBossCircleScale,
                platformCircleScale = finalePlatformCircleScale,
                swordFallHeight = 7f,
                swordFallTime = 0.35f,
                swordDropInterval = 0.3f,
                executionSlashes = 16,
                executionDuration = 1.8f,
                executionSlashDamage = 0.04f,
            });
            ritual.ExecutionTalk = ExecutionTalk;
            ritual.OnSwordsLanded += () => { if (playerMovement != null) playerMovement.SetCutsceneLocked(false); };
            yield return ritual.Run();
            bool succeeded = ritual != null && ritual.Succeeded;
            ritual = null;
            // 의식이 어떻게 끝났든 조작은 돌려준다(처형으로 쓰러졌다면 사망 연출이 넘겨받는다).
            if (playerMovement != null) playerMovement.SetCutsceneLocked(false);

            if (succeeded && !monster.IsDead)
            {
                // 의식이 깨진 충격에 잠깐 무릎 꿇은 채 버티다가 일어선다.
                yield return new WaitForSeconds(finaleStandDelay);
            }
            attackAnimator.Stop();
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            monster.Invulnerable = false;
            monster.SurviveLethalHit = false;
            jumpCooldownTimer = Mathf.Max(jumpCooldownTimer, 1f);
            waveCooldownTimer = Mathf.Max(waveCooldownTimer, 1f);
            yield return new WaitForSeconds(patternCooldown);
            isAttacking = false;
            patternRoutine = null;
        }

        // 쓰러지면 눈의 붉은 실크를 걷어 낸다(처치 연출 동안 남아 있지 않게).
        private void HandleDied(Monster deadMonster)
        {
            DismissSummonedSwords();
            if (eyeSilk != null) Destroy(eyeSilk.gameObject);
            eyeSilk = null;
            if (eyeGlow != null) Destroy(eyeGlow.gameObject);
            eyeGlow = null;
            if (aura != null) Destroy(aura.gameObject);
            aura = null;
            if (auraCircle != null) Destroy(auraCircle.gameObject);
            auraCircle = null;
        }

        // ---- 각성 폭발 / 흑염 오라 / 안광 ----

        // 발밑(보스 기준점)에서 한 번 솟구쳤다 흩어진다. 보스 뒤에 그려서 몸 둘레와 머리 위로 불길이 비친다.
        // 보스를 따라가지 않고 각성한 자리에 남는다.
        private void SpawnAwakenBurst()
        {
            FlipbookSpriteEffect.Create("AliasAwakenBurst", AwakenBurstPath, transform.position,
                awakenBurstFrameDuration, false, spriteRenderer.sortingOrder - 1);
        }

        private void ShowAura()
        {
            auraFrames = LoadSorted(Phase2AuraPath);
            phase2Aura = auraFrames.Length > 0;
            if (!phase2Aura) auraFrames = LoadSorted(DarkAuraPath);
            if (auraFrames.Length == 0) return;
            var go = new GameObject(phase2Aura ? "Phase2Aura" : "DarkAura");
            go.transform.SetParent(transform, false);
            aura = go.AddComponent<SpriteRenderer>();
            aura.sprite = auraFrames[0];
            aura.sortingOrder = spriteRenderer.sortingOrder - 1;
            aura.color = new Color(1f, 1f, 1f, 0f);
            auraAge = 0f;

            if (phase2Aura)
            {
                // 빛 그림이라 조명과 상관없이 밝게 그린다. 크기는 지금 몸 키(월드)에 맞춰 부모 배율을 나눠 둔다.
                aura.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(aura.sprite != null ? aura.sprite.texture : null);
                float bodyHeight = spriteRenderer.bounds.size.y;
                float parentScale = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));
                float s = bodyHeight * phase2AuraHeight / Mathf.Max(0.01f, auraFrames[0].bounds.size.y) / parentScale;
                auraLocalScale = new Vector2(s, s);

                circleFrames = LoadSorted(Phase2CirclePath);
                if (circleFrames.Length > 0)
                {
                    var circleGO = new GameObject("Phase2Circle");
                    circleGO.transform.SetParent(transform, false);
                    auraCircle = circleGO.AddComponent<SpriteRenderer>();
                    auraCircle.sprite = circleFrames[0];
                    auraCircle.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(auraCircle.sprite != null ? auraCircle.sprite.texture : null);
                    auraCircle.sortingOrder = spriteRenderer.sortingOrder - 2;
                    auraCircle.color = new Color(1f, 1f, 1f, 0f);
                    float c = bodyHeight * phase2CircleWidth / Mathf.Max(0.01f, circleFrames[0].bounds.size.x) / parentScale;
                    circleLocalScale = new Vector2(c, c);
                }
            }
            UpdateAura();
        }

        // 몸 뒤에서 일렁인다. 처음엔 서서히 피어오르고, 그 뒤로는 숨 쉬듯 조금씩 밝기가 오르내린다.
        private void UpdateAura()
        {
            if (aura == null) return;
            aura.enabled = spriteRenderer.enabled && !monster.IsDead;
            float front = spriteRenderer.flipX ? -1f : 1f;
            Vector2 scale = phase2Aura ? auraLocalScale : auraScale;
            aura.transform.localPosition = new Vector3(front * auraOffset.x, auraOffset.y, 0f);
            aura.transform.localScale = new Vector3(front * scale.x, scale.y, 1f);

            auraAge += Time.deltaTime;
            float fade = auraFadeIn > 0f ? Mathf.Clamp01(auraAge / auraFadeIn) : 1f;
            float breathe = 0.92f + 0.08f * Mathf.Sin(Time.time * 3.2f);
            aura.color = new Color(1f, 1f, 1f, (phase2Aura ? phase2AuraAlpha : auraAlpha) * fade * breathe);
            if (auraCircle != null)
            {
                // 발밑 마법진: 몸을 따라다니며 발 기준점에 깔린다. 불꽃과 엇갈려 숨 쉬듯 밝기가 오르내린다.
                auraCircle.enabled = aura.enabled;
                auraCircle.transform.localPosition = Vector3.zero;
                auraCircle.transform.localScale = new Vector3(front * circleLocalScale.x, circleLocalScale.y, 1f);
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.4f + 1.3f);
                auraCircle.color = new Color(1f, 1f, 1f, phase2AuraAlpha * fade * pulse);
            }

            auraTimer += Time.deltaTime;
            float frameTime = phase2Aura ? phase2FrameDuration : auraFrameDuration;
            if (auraTimer < frameTime) return;
            auraTimer -= frameTime;
            auraIndex = (auraIndex + 1) % auraFrames.Length;
            aura.sprite = auraFrames[auraIndex];
            if (auraCircle != null && circleFrames.Length > 0) auraCircle.sprite = circleFrames[auraIndex % circleFrames.Length];
        }

        private void ShowEyeGlow()
        {
            glowFrames = LoadSorted(EyeGlowPath);
            if (glowFrames.Length == 0) return;
            var go = new GameObject("EyeGlow");
            go.transform.SetParent(transform, false);
            eyeGlow = go.AddComponent<SpriteRenderer>();
            eyeGlow.sprite = glowFrames[0];
            eyeGlow.sortingOrder = spriteRenderer.sortingOrder + 2; // 실크(+1) 위
            UpdateEyeGlow();
        }

        // 안광은 기준점이 빛 한가운데라 실크 시작점과 같은 자리에 붙인다. 불꽃 꼬리가 실크처럼 등 뒤로 기울게 뒤집는다.
        // 자세가 크게 바뀌는 그림(종막 검 꽂기·무릎 대기, 검 치켜들기·기 모으기)마다 투구 눈(빛나는 바이저 한가운데)이 있는
        // 원화 픽셀 자리(왼쪽 위 기준, 2026-12-08 측정). 여기 있는 그림이 보이는 동안은 안광·실크를 그 자리에 붙이고,
        // 없는 그림(걷기·대기·공격 등)에서는 예전처럼 eyeOffset을 쓴다. 원화는 오른쪽을 보고 있다.
        private static readonly Dictionary<string, Vector2> EyePixels = new Dictionary<string, Vector2>
        {
            { "finale_plant_1", new Vector2(228, 212) }, { "finale_plant_2", new Vector2(212, 212) },
            { "finale_plant_3", new Vector2(181, 224) }, { "finale_plant_4", new Vector2(186, 226) },
            { "finale_plant_5", new Vector2(226, 313) }, { "finale_plant_6", new Vector2(227, 310) },
            { "finale_plant_7", new Vector2(225, 316) }, { "finale_plant_8", new Vector2(220, 318) },
            { "finale_idle_1", new Vector2(223, 311) }, { "finale_idle_2", new Vector2(225, 311) },
            { "finale_idle_3", new Vector2(224, 297) }, { "finale_idle_4", new Vector2(222, 296) },
            { "finale_idle_5", new Vector2(223, 297) }, { "finale_idle_6", new Vector2(223, 298) },
            { "finale_idle_7", new Vector2(222, 311) }, { "finale_idle_8", new Vector2(222, 311) },
            { "raise_1", new Vector2(377, 437) }, { "raise_2", new Vector2(375, 477) },
            { "raise_3", new Vector2(360, 465) }, { "raise_4", new Vector2(362, 470) },
            { "charge_1", new Vector2(350, 467) }, { "charge_2", new Vector2(350, 465) },
            { "charge_3", new Vector2(350, 460) }, { "charge_4", new Vector2(340, 460) },
            { "charge_5", new Vector2(352, 460) },
        };

        // 잰 자리는 바이저 빛의 한가운데라 실제 눈보다 조금 높게 보였다(2026-12-08). 그만큼 내린다(유닛).
        private const float MeasuredEyeDrop = 0.1f;

        // 지금 보이는 그림 기준 눈 자리(오른쪽을 볼 때의 로컬 좌표). 그림의 기준점·픽셀 배율로 원화 픽셀을 유닛으로 바꾼다.
        private Vector2 CurrentEyeOffset()
        {
            var sprite = spriteRenderer.sprite;
            if (sprite == null || !EyePixels.TryGetValue(sprite.name, out var px)) return eyeOffset;
            float ppu = sprite.pixelsPerUnit;
            return new Vector2((px.x - sprite.pivot.x) / ppu, (sprite.rect.height - px.y - sprite.pivot.y) / ppu - MeasuredEyeDrop);
        }

        private void UpdateEyeGlow()
        {
            if (eyeGlow == null) return;
            eyeGlow.enabled = spriteRenderer.enabled && !monster.IsDead;
            float front = spriteRenderer.flipX ? -1f : 1f;
            float pulse = eyeGlowScale * (1f + Mathf.Sin(Time.time * 9f) * 0.06f);
            eyeGlow.transform.localScale = new Vector3(-front * pulse, pulse, 1f);
            float bob = Mathf.Sin(Time.time * 6f) * 0.03f; // 실크와 같은 일렁임
            Vector2 eye = CurrentEyeOffset();
            eyeGlow.transform.localPosition = new Vector3(front * eye.x, eye.y + bob, 0f);

            glowTimer += Time.deltaTime;
            if (glowTimer < eyeGlowFrameDuration) return;
            glowTimer -= eyeGlowFrameDuration;
            glowIndex = (glowIndex + 1) % glowFrames.Length;
            eyeGlow.sprite = glowFrames[glowIndex];
        }

        private void ShowEyeSilk()
        {
            silkFrames = LoadSorted(EyeSilkPath);
            if (silkFrames.Length == 0) return;
            var go = new GameObject("EyeSilk");
            go.transform.SetParent(transform, false);
            eyeSilk = go.AddComponent<SpriteRenderer>();
            eyeSilk.sprite = silkFrames[0];
            eyeSilk.sortingOrder = spriteRenderer.sortingOrder + 1;
            UpdateEyeSilk();
        }

        // 실크(기준점 = 왼쪽 끝 밝은 시작점, CharacterArtPostprocessor)는 눈에서 등 뒤로 흩날린다: 오른쪽을 보면 눈 자리에서 왼쪽으로, 왼쪽을 보면 뒤집어서 오른쪽으로.
        // 걷기/공격 모션마다 머리 높이가 조금씩 달라도 크게 어긋나지 않게 대기 모습 기준 눈 자리에 붙이고 살짝 일렁이게 한다.
        private void UpdateEyeSilk()
        {
            if (eyeSilk == null) return;
            bool facingLeft = spriteRenderer.flipX;
            eyeSilk.enabled = spriteRenderer.enabled && !monster.IsDead;
            // 실크는 왼쪽 끝(피벗)에서 오른쪽으로 그려져 있다. 왼쪽을 볼 때는 그대로 두면 등 뒤(오른쪽)로 흩날리고,
            // 오른쪽을 볼 때는 피벗을 축으로 뒤집어 왼쪽(등 뒤)으로 흩날리게 한다(flipX는 그림 가운데 기준이라 배율을 쓴다).
            float front = facingLeft ? -1f : 1f;
            eyeSilk.transform.localScale = new Vector3(-front, 1f, 1f);
            float bob = Mathf.Sin(Time.time * 6f) * 0.03f;
            Vector2 eye = CurrentEyeOffset();
            eyeSilk.transform.localPosition = new Vector3(front * eye.x, eye.y + bob, 0f);

            silkTimer += Time.deltaTime;
            if (silkTimer < silkFrameDuration) return;
            silkTimer -= silkFrameDuration;
            silkIndex = (silkIndex + 1) % silkFrames.Length;
            eyeSilk.sprite = silkFrames[silkIndex];
        }

        private void FireEnragedWaves()
        {
            if (!IsEnraged) return;
            LaunchWave(-1f, enrageWaveDamageMultiplier);
            LaunchWave(1f, enrageWaveDamageMultiplier);
            // 높은 발판 위로 피해 있으면 그쪽으로도 한 줄기.
            if (PlayerIsAbove()) LaunchAimedWave(enrageWaveDamageMultiplier);
        }

        // 플레이어가 보스 칼이 닿지 않는 높이(발판 위)에 있는가.
        private bool PlayerIsAbove()
        {
            if (target == null || target.IsDead) return false;
            var bodyCollider = GetComponent<Collider2D>();
            float groundY = bodyCollider != null ? bodyCollider.bounds.min.y : transform.position.y;
            return target.transform.position.y - groundY >= aboveThreshold;
        }

        // 대각선 검기: 검을 휘두른 높이(가슴께)에서 플레이어 몸 가운데를 향해 곧게 날린다.
        private void LaunchAimedWave(float damageMultiplier)
        {
            Vector2 origin = (Vector2)transform.position + new Vector2(FacingToTarget().x * waveForward, aimedWaveHeight);
            Vector2 aim = (Vector2)target.transform.position + Vector2.up * 0.75f - origin;
            BossSwordWave.LaunchAimed(origin, aim, monster.Attack * damageMultiplier, waveSpeed, waveTravelRange, waveScale * 0.85f);
        }

        private void LaunchWave(float direction, float damageMultiplier)
        {
            var bodyCollider = GetComponent<Collider2D>();
            float groundY = bodyCollider != null ? bodyCollider.bounds.min.y : transform.position.y;
            BossSwordWave.Launch(new Vector2(transform.position.x + direction * waveForward, groundY), direction,
                monster.Attack * damageMultiplier, waveSpeed, waveTravelRange, waveScale);
        }

        private bool CanJumpAttack => attackAnimator != null && attackAnimator.HasClip(JumpAttackClip);

        public const string JumpAttackClip = "JumpAttack";

        // 점프 공격 8프레임 기준 타이밍: 1 도약 → 2~4 공중(이 동안 착지 지점까지 이동) → 5 내려 베며 착지
        // → 6 검을 땅에 꽂는 충격(이때 피해) → 7~8 꽂은 채 자세 회복.
        public const float JumpTakeoffFraction = 1f / 8f;
        public const float JumpImpactFraction = 5f / 8f;

        // introJump면 플레이어가 서 있던 자리로 날아들되 피해는 주지 않고, 착지하자마자 전투가 시작된다.
        // (등장 연출이 공중에 있는 동안 플레이어를 대시로 보스 밑을 빠져나가게 해서 피하는 장면을 만든다.)
        private IEnumerator RunJumpPattern(float maxDistance, float duration, System.Action onLanded, bool introJump = false, float? landingY = null)
        {
            isAttacking = true;
            jumpCooldownTimer = jumpCooldown;

            Vector2 direction = FacingToTarget();
            spriteRenderer.flipX = direction.x < 0f;

            // 도약하는 순간의 플레이어 위치로 착지 지점을 정한다(공중에서 따라가지 않음 → 피할 여지가 있다).
            float startX = body.position.x;
            float targetX = target != null ? target.transform.position.x : startX;
            float landingX = Mathf.Clamp(targetX, startX - maxDistance, startX + maxDistance);
            Rect bounds = GameBootstrap.CurrentMapBounds;
            landingX = Mathf.Clamp(landingX, bounds.xMin + 1f, bounds.xMax - 1f);

            attackAnimator.PlayClip(JumpAttackClip, duration);
            if (!introJump)
            {
                // 위험 예고: 내려찍을 바닥 범위를 착지 순간까지 붉게 표시한다.
                var landCollider = GetComponent<Collider2D>();
                float landY = landCollider != null ? landCollider.bounds.min.y : transform.position.y;
                Aethoria.Fx.DangerFx.GroundZone(new Vector2(landingX, landY), jumpSlamRadius * 2f, duration * JumpImpactFraction);            }

            yield return new WaitForSeconds(duration * JumpTakeoffFraction);

            float airTime = duration * (JumpImpactFraction - JumpTakeoffFraction);
            float elapsed = 0f;
            float startY = body.position.y;
            float savedGravity = body.gravityScale;
            if (landingY.HasValue)
            {
                body.gravityScale = 0f;
                body.linearVelocity = Vector2.zero;
            }
            while (elapsed < airTime)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(elapsed / airTime);
                float y = body.position.y;
                if (landingY.HasValue)
                {
                    // 살짝 솟았다가 착지 높이로 내리꽂힌다(직선보다 위로 휘는 포물선).
                    y = Mathf.Lerp(startY, landingY.Value, t * t) + Mathf.Sin(t * Mathf.PI) * 1.6f;
                    body.linearVelocity = Vector2.zero;
                }
                body.position = new Vector2(Mathf.Lerp(startX, landingX, t), y);
            }
            if (landingY.HasValue)
            {
                body.position = new Vector2(landingX, landingY.Value);
                body.gravityScale = savedGravity;
            }

            if (monster.IsDead) yield break;

            if (introJump)
            {
                // 착지 모션(7~8프레임)과 패턴 쿨다운을 기다리지 않고, 닿자마자 전투를 시작한다.
                attackAnimator.Stop();
                isAttacking = false;
                patternRoutine = null;
                onLanded?.Invoke();
                yield break;
            }

            DealDamageAt(transform.position, jumpSlamRadius, jumpDamageMultiplier);
            StartCoroutine(DarkPillarRoutine());

            yield return new WaitForSeconds(duration * (1f - JumpImpactFraction));
            yield return new WaitForSeconds(patternCooldown);

            isAttacking = false;
            patternRoutine = null;
        }

        // 꽂은 자리 양옆으로 기둥이 한 쌍씩 바깥쪽으로 퍼져 나간다. 맵 밖으로 나가는 기둥은 세우지 않는다.
        // 분노 중이면 양쪽 모두 맵 끝에 닿을 때까지 계속 퍼진다.
        private IEnumerator DarkPillarRoutine()
        {
            var bodyCollider = GetComponent<Collider2D>();
            float groundY = bodyCollider != null ? bodyCollider.bounds.min.y : transform.position.y;
            float centerX = transform.position.x;
            Rect bounds = GameBootstrap.CurrentMapBounds;
            bool toEdges = IsEnraged;
            float interval = toEdges ? enragedDarkPillarInterval : darkPillarInterval;
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            for (int step = 0; toEdges || step < darkPillarSteps; step++)
            {
                if (monster.IsDead) yield break;
                float offset = darkPillarFirstOffset + step * darkPillarSpacing;
                bool anyInside = false;
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = centerX + side * offset;
                    if (x < bounds.xMin || x > bounds.xMax) continue;
                    anyInside = true;
                    BossDarkPillar.Erupt(new Vector2(x, groundY), monster.Attack * darkPillarDamageMultiplier, darkPillarScale);
                }
                // 양쪽 다 맵 밖으로 나갔으면 끝(맵 크기를 알 수 없는 경우를 대비해 넉넉한 상한도 둔다).
                if (!anyInside || step >= 60) yield break;
                SfxPlayer.TryPlay(SfxPlayer.AliasDarkPillar, 0.7f);
                if (follow != null) follow.Shake(0.15f, 0.12f);
                yield return new WaitForSeconds(interval);
            }
        }

        private Vector2 FacingToTarget()
        {
            if (target == null) return spriteRenderer.flipX ? Vector2.left : Vector2.right;
            float dx = target.transform.position.x - transform.position.x;
            return dx < 0f ? Vector2.left : Vector2.right;
        }

        // swordDirection이 0이 아니면(1 오른쪽, -1 왼쪽) 그쪽으로 칼끝까지 닿는 상자 판정도 함께 건다. 둘 다 맞아도 한 번만 피해를 준다.
        private void DealDamageAt(Vector2 origin, float radius, float multiplier, float swordDirection = 0f)
        {
            var hits = new List<Collider2D>(Physics2D.OverlapCircleAll(origin, radius));
            if (swordDirection != 0f) hits.AddRange(Physics2D.OverlapBoxAll(SwordBoxCenter(swordDirection), new Vector2(swordReach, swordHitHeight), 0f));

            var damaged = new HashSet<Character>();
            foreach (var hit in hits)
            {
                var character = hit.GetComponent<Character>();
                if (character == null || character.IsDead || !damaged.Add(character)) continue;

                float damage = CombatMath.Finish(CombatMath.IncomingBase(monster.Attack, character.Stats.defense) * multiplier);
                character.TakeDamage(damage, origin);
            }
        }

        private Vector2 SwordBoxCenter(float direction) =>
            (Vector2)transform.position + new Vector2(Mathf.Sign(direction) * swordReach * 0.5f, swordHitHeight * 0.5f);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, attackRange);
            Gizmos.color = new Color(1f, 0.5f, 0f);
            Gizmos.DrawWireSphere(transform.position, sweepRadius);
            Gizmos.DrawWireCube(SwordBoxCenter(spriteRenderer != null && spriteRenderer.flipX ? -1f : 1f), new Vector3(swordReach, swordHitHeight, 0f));
            Gizmos.color = new Color(0.6f, 0.2f, 1f);
            Gizmos.DrawWireSphere(transform.position, jumpMinRange);
        }
    }
}
