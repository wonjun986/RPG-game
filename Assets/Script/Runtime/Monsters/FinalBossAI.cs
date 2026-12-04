using System.Collections;
using UnityEngine;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Combat;
using Aethoria.UI;

namespace Aethoria.Monsters
{
    // 절망의 언덕의 최종보스 루나벨. 걷지 않고 언덕 끝에 서서 플레이어 쪽을 바라본다.
    // 플레이어가 중거리에 있으면 주기적으로 손을 뻗어(Attack 8프레임) 피의 손(BloodHandProjectile)을 날리고,
    // 몸에 닿아 있으면 접촉 피해를 준다. 등장 대사(LunabelIntroCutscene) 동안은 아무것도 하지 않는다.
    // 1페이즈 체력을 다 깎으면 그 자리에서 변신(Phase2 9프레임)해 체력을 모두 채우고 2페이즈로 싸운다.
    // 그 밖의 패턴: 피의 기둥 추격(플레이어 발밑에 기둥이 세 번 연달아 솟는다), 피의 소용돌이(가까이 붙으면 혈류를 흡수해
    // 몸 주위로 소용돌이를 터뜨리고 맞힌 만큼 회복), 2페이즈 전용 피의 회오리(땅을 타고 플레이어 쪽으로 밀려오는 회오리),
    // 2페이즈 전용 피의 레이저(예고선이 따라오다 고정된 뒤 손끝에서 레이저를 쏜다).
    // 걸어 다니지 않는 대신, 플레이어가 멀리 떨어지면 붉은 차원문으로 빨려 들어가 플레이어 근처의 차원문에서 다시 나타난다.
    [RequireComponent(typeof(Monster))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class FinalBossAI : MonoBehaviour
    {
        [SerializeField] private float gravityScale = 4f;
        [SerializeField] private float contactRange = 1.0f; // 몸통(폭 1.3)에 실제로 닿을 만큼만(예전 1.6은 떨어져 있어도 맞았다)
        [SerializeField] private float contactInterval = 1f;
        [SerializeField] private float contactDamageMultiplier = 1f;
        [SerializeField] private float transformHold = 0.4f;      // 변신을 마친 모습으로 잠깐 멈춰 있는 시간

        [Header("피의 손")]
        [SerializeField] private float castRange = 10f;
        [SerializeField] private float castCooldown = 4f;
        [SerializeField] private float castAnimDuration = 1.0f; // 손 뻗기 8프레임 전체 길이
        [SerializeField, Range(0f, 1f)] private float castFireTiming = 4f / 8f; // 5번째 프레임(손끝에서 마법이 터짐)
        // 루나벨이 쏘는 공격은 모두 피격 무적 없이 닿아 있는 동안 짧은 간격으로 계속 맞는 연타다.
        // 한 번의 피해는 예전 한 방 피해를 연타 수로 나눈 만큼(총 피해는 비슷하게).
        [SerializeField] private float handDamageMultiplier = 0.5f;   // 몸을 꿰뚫고 지나가며 handHitInterval마다(대략 3타)
        [SerializeField] private float handHitInterval = 0.08f;
        [SerializeField] private float handSpeed = 8f;
        [SerializeField] private float handTravelRange = 14f;
        [SerializeField] private float handHitRadius = 0.5f;
        [SerializeField] private float handMuzzleForward = 1.0f; // 몸 중심에서 뻗은 손끝까지 앞쪽 거리
        [SerializeField] private float handMuzzleHeight = 0.8f;  // 피의 손 그림 아래쪽이 놓이는 높이

        [Header("필살기 (2페이즈)")]
        [SerializeField] private float specialRaiseDuration = 1.0f;  // 하늘로 손 뻗기(Special 8프레임 한 번)
        [SerializeField] private float specialChargeDuration = 1.6f; // 구체 모으기(Charge 8프레임 반복)
        [SerializeField] private float specialChargeCycle = 0.8f;
        [SerializeField] private float specialThrowDuration = 0.8f;  // 던지기(Throw 8프레임)
        [SerializeField, Range(0f, 1f)] private float specialReleaseTiming = 5f / 8f; // 6번째 프레임(두 팔을 아래로 내리꽂음)에서 놓는다
        [SerializeField] private float specialOrbScale = 0.32f;      // 예전 핏빛 구체(BloodOrb) 배율 — 새 구체 그림이 없을 때만
        [SerializeField] private float specialGiantOrbScale = 0.4f;  // 진홍빛 에너지 구체(LunabelGiantOrb) 배율: 구슬 지름 약 0.9유닛
        [SerializeField] private float specialOrbFlightTime = 0.25f;
        [SerializeField] private float specialLandForward = 2.2f;    // 구체가 떨어지는 곳(몸 앞쪽 거리)
        [SerializeField] private int specialBurstCount = 6;          // 앞으로 번져 가는 폭발 수
        [SerializeField] private float specialBurstSpacing = 1.4f;
        [SerializeField] private float specialBurstInterval = 0.12f;
        [SerializeField] private float specialBurstWidth = 1.0f;
        [SerializeField] private float specialBurstHeight = 2.2f;
        [SerializeField] private float specialDamageMultiplier = 0.5f; // 기둥 하나가 솟는 동안 specialHitInterval마다
        [SerializeField] private float specialHitInterval = 0.08f;
        [SerializeField] private float specialBurstHitTime = 0.36f;    // 기둥 하나가 맞히는 시간(솟는 6프레임)

        [Header("2페이즈 개막: 공중에서 거대한 구체 → 플레이어를 빨아들임 → 맵 가운데 거대한 핏기둥")]
        [SerializeField] private float openingAirHeight = 2.8f;      // 맵 가운데 이만큼 위 공중으로 순간이동한다(머리 위 구체까지 화면에 들어오는 높이)
        [SerializeField] private float openingOrbScale = 1.4f;       // 다 모았을 때 거대한 에너지 구체(LunabelGiantOrb, 배율 1에서 구슬 지름 2.2) 배율
        [SerializeField] private float openingOrbFrameTime = 0.08f;  // 에너지 구체 6프레임이 도는 빠르기
        // 2페이즈 전투 중에도 간간히 개막 패턴(공중으로 올라가 거대한 구체 → 플레이어를 빨아들임 → 거대한 핏기둥)을 다시 쓴다.
        // 이때는 광기 어린 웃음 대사 없이 구체만 모은다.
        [SerializeField] private float giantOrbCooldown = 26f;
        [SerializeField] private float giantOrbFirstDelay = 20f;     // 변신 개막이 끝난 뒤 처음 다시 쓰기까지
        [SerializeField] private float openingChargeDuration = 3f;   // 구체를 모으는 동안 플레이어가 가운데로 빨려 든다
        [SerializeField] private float openingOrbDropTime = 0.45f;   // 구체가 바로 아래 맵 가운데 바닥으로 내리꽂힌다(던지는 손을 떠나자마자 빠르게)
        // 바닥에 닿으면 핵폭발 직전처럼 눈부신 빛이 화면을 덮었다가, 터지는 순간부터 걷힌다.
        [SerializeField] private float openingFlashRise = 0.45f;
        [SerializeField] private float openingFlashHold = 0.25f;
        [SerializeField] private float openingFlashRelease = 0.6f;
        [SerializeField] private float openingFlashSwell = 1.3f;     // 빛이 덮이는 동안 구체가 이 배율까지 부푼다
        [SerializeField] private float openingExplosionShake = 0.9f;
        // 거대 기둥 그림(320x548 칸, 약 2.28유닛 키)을 이만큼 키운다 — 키 약 11.4유닛으로 넓힌 화면(카메라 5.8)을 위아래로 꽉 채운다.
        // 원본보다 너무 크게 늘리면 흐릿해지므로(예전 9배는 화면에서 3배 넘게 늘어나 뭉개졌다) 2배 안쪽으로 둔 값.
        [SerializeField] private float openingPillarScale = 5f;
        [SerializeField] private float openingPillarHitWidth = 5.5f;   // 기둥 몸통과 감아 도는 핏줄기까지의 폭
        [SerializeField] private float pillarShockwaveSize = 12f;    // 기둥이 터질 때 퍼지는 충격파 고리 지름(모래룡 포효 11과 비슷하게)
        [SerializeField] private float pillarShockwaveLift = 1.2f;   // 충격파 중심을 바닥에서 이만큼 올린다(기둥 아래쪽 폭발 자리)
        [SerializeField] private float openingTornadoTime = 2f;     // 다 솟은 뒤 일렁이는 시간(그동안 계속 할퀸다)
        [SerializeField] private float openingHitInterval = 0.125f;  // 기둥 안에 있으면 이 간격으로 연타
        [SerializeField] private float openingDamageMultiplier = 0.35f; // 연타 한 번의 피해(초당 8번 들어가므로 작게)
        // 빨아들이는 힘(가로 속도). 걷기(4)보다 빨라 걸어서는 못 빠져나가고, 대시(1.5초마다 3칸, 대시 중엔 끌리지 않음)를
        // 쉬지 않고 써야 1.5초에 약 1칸씩 겨우 빠져나간다: 3 + (4 - 5.5) x 1.3 ≈ 1.05.
        [SerializeField] private float pullStartSpeed = 2f;
        [SerializeField] private float pullMaxSpeed = 5.5f;
        [SerializeField] private float pullRampTime = 1.5f;
        [SerializeField] private float openingCameraSize = 5.8f;     // 공중의 루나벨과 플레이어가 한 화면에 들어오게 넓힌다(기본 4)
        // 공중에서 변신을 마친 순간의 핏빛 충격파(모래룡 포효와 같은 연출).
        [SerializeField] private float awakeningShockwaveSize = 13f; // 고리 지름(유닛) — 넓힌 화면을 가로지를 만큼
        [SerializeField] private float awakeningShakeDuration = 1.4f;
        [SerializeField] private float awakeningShakeMagnitude = 0.5f;

        [Header("피의 기둥 추격")]
        [SerializeField] private float chaseRange = 12f;
        [SerializeField] private float chaseCooldown = 7f;
        [SerializeField] private float chaseFirstDelay = 3f;
        [SerializeField] private int chaseCount = 3;              // 플레이어 발밑에 연달아 솟는 기둥 수
        [SerializeField] private float chaseInterval = 0.55f;     // 기둥 사이 간격(매번 그때 플레이어 자리를 다시 노린다)
        [SerializeField] private float chaseWarnTime = 0.5f;      // 바닥이 핏빛으로 일렁이는 예고 시간
        [SerializeField] private float chaseHitWidth = 1.0f;
        [SerializeField] private float chaseHitHeight = 2.4f;
        [SerializeField] private float chaseDamageMultiplier = 0.35f; // 기둥이 솟는 프레임마다 한 번씩(4타)

        [Header("피의 소용돌이 (근접)")]
        [SerializeField] private float vortexTriggerRange = 3f;   // 플레이어가 이만큼 붙어 있으면 쓴다
        [SerializeField] private float vortexCooldown = 6f;
        [SerializeField] private float vortexAbsorbDuration = 1.5f; // 혈류 흡수(Absorb 12프레임)
        [SerializeField, Range(0f, 1f)] private float vortexReleaseTiming = 7f / 12f; // 8번째 프레임(모은 피가 터짐)에서 소용돌이가 솟는다
        [SerializeField] private float vortexHeight = 3.4f;        // 양옆으로 날아가는 소용돌이 키
        [SerializeField] private float vortexHitWidth = 1.2f;
        [SerializeField] private float vortexSpeed = 5f;
        [SerializeField] private float vortexLifetime = 2.6f;
        [SerializeField] private float vortexHitInterval = 0.15f;
        [SerializeField] private float vortexDamageMultiplier = 0.36f;
        [SerializeField] private float vortexSpawnOffset = 0.8f;   // 몸 양옆 이만큼에서 솟아 바깥으로 날아간다

        [Header("피의 폭풍 (2페이즈, 혈류 흡수 대신)")]
        // 2페이즈에서는 1페이즈 모습으로 그려진 혈류 흡수를 쓰지 않는다. 대신 다른 공격과 상관없이 주기적으로
        // 맵 아무 곳에서나(플레이어 바로 위는 빼고) 피의 회오리가 솟아 무작위 방향으로 밀려간다.
        [SerializeField] private float bloodStormInterval = 3f;
        [SerializeField] private float bloodStormIntervalJitter = 0.6f;
        [SerializeField] private float bloodStormPlayerClearance = 2.2f;
        [SerializeField] private float bloodStormSpeed = 2.2f;
        [SerializeField] private float bloodStormLifetime = 3.5f;
        [SerializeField] private float bloodStormHitInterval = 0.15f;
        [SerializeField] private float bloodStormDamageMultiplier = 0.3f;

        [Header("차원문 순간이동")]
        [SerializeField] private float teleportFarRange = 6.5f;   // 플레이어가 이보다 멀면 차원문을 타고 다가간다
        [SerializeField] private float teleportCooldown = 7f;
        [SerializeField] private float teleportFirstDelay = 4f;
        [SerializeField] private float teleportEnterDuration = 0.4f;    // 붉은 소용돌이로 가라앉는 8프레임(나올 때는 거꾸로), 약 20fps
        [SerializeField] private float teleportCollapseDuration = 0.16f; // 차원문이 오그라들어 사라지는 4프레임(열릴 때는 거꾸로)
        [SerializeField] private float teleportGap = 0.08f;              // 사라진 뒤 다시 열리기까지
        [SerializeField] private float teleportNearDistance = 3.2f;     // 플레이어 옆 이만큼 떨어진 곳에 나타난다
        // 빨려 든 마지막 장(차원문만 남은 그림)에서 차원문 한가운데는 발 기준점보다 이만큼 앞/위에 있다(182px = 1칸).
        // 1페이즈 차원문은 발밑에 깔린 소용돌이라, 마지막 장의 소용돌이 가운데(발 기준점보다 앞 49px·위 14px, 198px = 1칸)에
        // 세로로 선 붕괴 그림을 납작하게 눌러(세로 portalEffectSquash배) 바닥에 깔린 타원처럼 그린다.
        [SerializeField] private Vector2 portalCenterOffset = new Vector2(49f / 198f, 14f / 198f);
        [SerializeField] private float portalEffectScale = 0.51f;       // 붕괴 그림의 소용돌이 폭이 발밑 소용돌이 폭(약 1.2유닛)과 맞도록
        [SerializeField] private float portalEffectSquash = 0.3f;
        // 2페이즈 순간이동(PortalEnter 8프레임 → 붕괴하는 붉은 소용돌이 4프레임). 소용돌이 크기는 그림을 자를 때 맞춰 두어 배율은 1이다.
        [SerializeField] private float teleportEnterDurationPhaseTwo = 0.4f;
        // 빨려 든 마지막 장의 소용돌이 한가운데(바라보는 쪽 기준 앞/위). 그림을 뒤집어 틀기 때문에 원화 기준과 좌우가 반대다.
        [SerializeField] private Vector2 portalCenterOffsetPhaseTwo = new Vector2(0.13f, 1.98f);
        [SerializeField] private float portalEffectScalePhaseTwo = 1f;
        // 새 2페이즈 순간이동 그림은 소용돌이와 마지막 핏방울 폭발까지 그려져 있어서, 따로 붙이던 붕괴 소용돌이 효과는 끈다.
        [SerializeField] private bool portalCollapsePhaseTwo = false;
        [SerializeField] private float blinkClipDuration = 0.24f;  // 낫 패턴의 짧은 순간이동에서 순간이동 그림을 트는 시간(들어갈 때/나올 때 각각)
        // 차원문 그림을 지금 대기 모습 키에 맞추는 배율. 루나벨 시트를 모두 같은 키로 환산해 두어서(CharacterArtPostprocessor)
        // 지금은 둘 다 1이다. 나중에 2페이즈만 크게 그리고 싶으면 여기서 맞춘다.
        [SerializeField] private float portalClipScalePhaseOne = 1f;
        [SerializeField] private float portalClipScalePhaseTwo = 1f;

        [Header("피의 회오리 (2페이즈)")]
        [SerializeField] private float tornadoCooldown = 9f;
        [SerializeField] private float tornadoSpeed = 3.5f;
        [SerializeField] private float tornadoLifetime = 4f;
        [SerializeField] private float tornadoHeight = 3.6f;
        [SerializeField] private float tornadoHitWidth = 1.2f;
        [SerializeField] private float tornadoHitInterval = 0.15f;
        [SerializeField] private float tornadoDamageMultiplier = 0.3f;

        [Header("피의 레이저 (2페이즈)")]
        // 손을 끌어당겨 피의 구슬을 모으는 동안(공격 1~4프레임을 붙잡음) 플레이어 쪽으로 붉은 예고선이 따라오다가, 쏘기 직전에 방향이 고정된다.
        // 팔을 뻗으면(5·6프레임 반복) 그 방향으로 땅이나 맵 끝까지 레이저가 뻗고, 닿아 있는 동안 무적 없이 연타로 맞는다.
        // 예고선이 고정된 뒤 줄기 밖으로 비켜서거나 대시 무적으로 버틴다.
        [SerializeField] private float laserRange = 11f;           // 플레이어가 이 안에 있으면 쓴다
        [SerializeField] private float laserCooldown = 11f;
        [SerializeField] private float laserFirstDelay = 6f;       // 변신 뒤 처음 쓰기까지
        [SerializeField] private float laserChargeTime = 1.1f;     // 구슬을 모으며 예고선을 보여 주는 시간
        [SerializeField] private float laserAimLock = 0.3f;        // 쏘기 이만큼 전부터는 예고선이 더 따라오지 않는다
        [SerializeField] private float laserWindupAnim = 0.45f;    // 공격 1~4프레임(손을 끌어당김)
        [SerializeField] private float laserDuration = 1.1f;       // 레이저가 뻗어 있는 시간
        [SerializeField] private float laserFireCycle = 0.16f;     // 팔을 뻗은 5·6프레임이 번갈아 도는 빠르기
        [SerializeField] private float laserFrameTime = 0.06f;     // 레이저 그림 프레임 빠르기
        [SerializeField] private float laserFadeFrameTime = 0.07f; // 흩어지는 4프레임
        [SerializeField] private float laserRecoverAnim = 0.3f;    // 공격 7·8프레임(팔을 거둠)
        [SerializeField] private float laserHitInterval = 0.1f;
        [SerializeField] private float laserDamageMultiplier = 0.25f;
        [SerializeField] private float laserHitHalfWidth = 0.35f;  // 줄기 가운데에서 이만큼(+몸 반폭) 안이면 맞는다
        // 공격 그림에서 손끝 자리(바라보는 쪽 기준 앞/위, 발 기준점에서). 모을 때는 끌어당긴 손(4프레임), 쏠 때는 뻗은 손(5프레임).
        [SerializeField] private Vector2 laserChargeHand = new Vector2(0.17f, 2.6f);
        [SerializeField] private Vector2 laserFireHand = new Vector2(0.75f, 2.56f);
        [SerializeField] private float laserAimHeight = 0.75f;     // 플레이어 발밑에서 이만큼 위(몸 가운데)를 노린다

        [Header("혈월의 낫 (2페이즈)")]
        // 플레이어 등 뒤 공중으로 차원문을 타고 넘어가, 거대한 핏빛 낫을 치켜들었다가(예고: 몸이 번쩍이고 앞쪽 바닥이 붉게 물든다)
        // 앞쪽을 크게 쓸어 버린다. 한 방이 크고 넉백이 있다. 차원문이 등 뒤에 열리는 걸 보고 돌아서서 거리를 벌리거나 대시 무적으로 넘긴다.
        [SerializeField] private float scytheCooldown = 7f;
        [SerializeField] private float scytheFirstDelay = 6f;      // 변신 뒤 처음 쓰기까지
        [SerializeField, Range(0f, 1f)] private float scytheEnrageHealthFraction = 0.5f; // 2페이즈 체력이 이 아래면 3연속 베기
        [SerializeField] private int scytheEnragedExtraSlashes = 2;   // 첫 베기 뒤 좌우로 넘어가며 더 베는 횟수
        [SerializeField] private float scytheEnragedWindup = 0.45f;   // 넘어간 뒤 다시 베기까지(범위 예고 시간)
        [SerializeField] private float scytheImpactTime = 0.12f;     // 휘두르기 시작부터 궤적이 바닥을 긁는 순간까지(큰 흔들림)
        [SerializeField] private float scytheImpactShake = 0.26f;
        [SerializeField] private float scytheHitShake = 0.38f;       // 플레이어가 맞았을 때 한 번 더
        [SerializeField] private float scytheHitStop = 0.07f;        // 맞았을 때 화면이 멈추는 실제 시간
        [SerializeField] private float offScreenChaseDelay = 0.25f; // 화면 밖으로 벗어난 채 이만큼 지나면 쿨타임 없이 따라간다
        [SerializeField] private int scytheMaxChases = 0;         // 치켜드는 동안 범위 밖으로 빠져나가면 다시 등 뒤로 따라붙는 횟수(피하기 어려워 꺼 둠)
        [SerializeField] private float scytheChaseGrace = 0.12f;   // 치켜들기 시작하고 이 시간이 지나야 빠져나간 것으로 본다
        [SerializeField] private float scytheRange = 10f;          // 플레이어가 이 안에 있으면 쓴다
        [SerializeField] private float scytheBehindDistance = 1.8f; // 플레이어 등 뒤 이만큼 떨어진 곳에 나타난다
        [SerializeField] private float scytheAirHeight = 1.2f;     // 바닥에서 이만큼 떠서 휘두른다
        [SerializeField] private float scytheWindup = 0.7f;        // 낫을 치켜들고 멈춰 있는 예고 시간(모션 1~4프레임 포함)
        [SerializeField] private float scytheWindupAnim = 0.45f;
        [SerializeField] private float scytheSwingAnim = 0.5f;     // 쓸어내기~거두기(모션 5~8프레임)
        [SerializeField] private float scytheHitTime = 0.22f;      // 휘두르기 시작부터 이 시간 동안 맞을 수 있다(한 번만 맞는다)
        [SerializeField] private float scytheReach = 5.6f;         // 앞쪽으로 닿는 거리(연속 베기를 피하기 어려워 7에서 줄임)
        [SerializeField] private float scytheHitHeight = 3.4f;     // 바닥부터 이 높이까지 맞는다
        [SerializeField] private float scytheDamageMultiplier = 1.6f;
        [SerializeField] private float scytheSlashScale = 1.16f;   // 낫 궤적 그림 배율(폭 약 5.4유닛 — 앞쪽 판정 5.6유닛에 맞춤)
        [SerializeField] private Vector2 scytheSlashOffset = new Vector2(2.72f, 0f);   // 궤적 아래 가운데(앞/바닥 위)
        [SerializeField] private float scytheDescendTime = 0.35f;  // 휘두른 뒤 바닥으로 내려오는 시간

        [Header("피의 가시 난사")]
        [SerializeField] private float thornRange = 9f;            // 플레이어가 이 안에 있으면 쓴다(가시가 뻗어 나가는 거리도 이만큼)
        [SerializeField] private float thornCooldown = 8f;
        [SerializeField] private float thornFirstDelay = 5f;
        [SerializeField] private int thornVolleys = 3;              // 손을 뻗을 때마다 한 줄씩, 연달아 몇 줄
        [SerializeField] private float thornVolleyInterval = 0.2f;  // 한 줄을 쏜 뒤 다음 손짓까지 쉬는 시간
        [SerializeField] private float thornStartForward = 1.0f;    // 몸 앞 이만큼에서 첫 가시가 솟는다
        [SerializeField] private float thornSpacing = 0.9f;
        [SerializeField] private float thornStepInterval = 0.035f;  // 가시가 앞으로 번져 나가는 빠르기
        [SerializeField] private Vector2 thornScaleRange = new Vector2(0.45f, 0.7f); // 가시 그림(키 약 2.9) 배율, 무작위
        // 가장 큰 가시(thornScaleRange.y) 기준 맞는 범위. 작은 가시는 크기에 비례해 줄어든다.
        [SerializeField] private float thornHitWidth = 0.8f;
        [SerializeField] private float thornHitHeight = 1.6f;
        [SerializeField] private float thornHitInterval = 0.1f;
        [SerializeField] private float thornDamageMultiplier = 0.3f;

        private Monster monster;
        private Rigidbody2D body;
        private SpriteRenderer spriteRenderer;
        private MonsterAttackSpriteAnimator attackAnimator;
        private Character target;
        private float contactTimer;
        private bool isTransforming;
        private Coroutine castRoutine;
        private const string PhaseTwoClip = "Phase2";
        private const string AbsorbClip = "Absorb";
        private const string PortalEnterClip = "PortalEnter";
        private const string PortalExitClip = "PortalExit";
        public const string PortalEnterPath = "Art/Monsters/FinalBoss/Phase1/PortalEnter";
        public const string PortalCollapsePath = "Art/Effects/LunabelPortalCollapse";
        // 2페이즈 순간이동: 붉은 소용돌이에 잠식되며 빨려 들고(8프레임, 1페이즈처럼 대기와 반대쪽을 봐서 뒤집어 튼다) → 소용돌이가 닫힌다(4프레임).
        private const string PortalEnterClipPhaseTwo = "PortalEnter2";
        private const string PortalExitClipPhaseTwo = "PortalExit2";
        public const string PortalEnterPhaseTwoPath = "Art/Monsters/FinalBoss/Phase2/PortalEnter";
        public const string PortalCollapsePhaseTwoPath = "Art/Effects/LunabelPortalCollapsePhase2";
        private float teleportTimer;
        private bool isTeleporting;
        private float chaseTimer;
        private float vortexTimer;
        private float tornadoTimer;
        private float giantOrbTimer;
        private float bloodStormTimer;
        public const string GiantOrbPath = "Art/Effects/LunabelGiantOrb";
        // 에너지 구체 그림(배율 1)에서 가운데 구슬 반지름. 구슬 아래끝이 머리 위에 오도록 띄울 때 쓴다.
        private const float GiantOrbCoreRadius = 1.1f;
        private float thornTimer;
        private float laserTimer;
        private float scytheTimer;
        private float offScreenTime;
        // 혈월의 낫: 낫을 불러내 치켜드는 모션(1~4) → 쓸어내고 거두는 모션(5~8), 앞쪽을 가르는 핏빛 초승달 궤적.
        // 새 그림이 없으면 2페이즈 기본 공격 모션과 보랏빛 참격(붉게 물들여)으로 대신한다.
        public const string ScytheSweepPath = "Art/Monsters/FinalBoss/Phase2/ScytheSweep";
        public const string ScytheSlashPath = "Art/Effects/LunabelScytheSlash";
        private const string ScytheSlashFallbackPath = "Art/Effects/VoidSlash";
        private const string ScytheWindupClip = "ScytheWindup";
        private const string ScytheSwingClip = "ScytheSwing";
        // 피의 레이저: 모으는 구슬(6) → 손끝 섬광(4)·줄기(4, 길이에 맞춰 이어 붙임)·맞은 자리(4) 반복 → 흩어지는 줄기(4).
        public const string LaserChargePath = "Art/Effects/LunabelLaserCharge";
        public const string LaserMuzzlePath = "Art/Effects/LunabelLaserMuzzle";
        public const string LaserBeamPath = "Art/Effects/LunabelLaserBeam";
        public const string LaserImpactPath = "Art/Effects/LunabelLaserImpact";
        public const string LaserFadePath = "Art/Effects/LunabelLaserFade";
        private const string LaserWindupClip = "LaserWindup";
        private const string LaserFireClip = "LaserFire";
        private const string LaserRecoverClip = "LaserRecover";
        // 피의 결정체 분출(4프레임): 바닥이 갈라지며 핏빛 결정 가시가 솟는다. 첫 조우 연출과 피의 가시 난사가 쓴다.
        public const string BloodThornPath = "Art/Effects/BloodThorn";
        public const float ThornFrameDuration = 0.05f;
        // 가시 그림(724x690)에서 바닥 균열 줄(가장 넓게 퍼진 줄)이 맨 아래로부터 이만큼 위에 있다.
        private const float ThornGroundLinePx = 37f;
        private const float ThornHold = 0.25f;
        private const float ThornFade = 0.2f;
        private readonly System.Collections.Generic.List<GameObject> patternEffects = new System.Collections.Generic.List<GameObject>();
        private const string SpecialClip = "Special";
        private const string ChargeClip = "Charge";
        private const string ThrowClip = "Throw";
        private GameObject specialOrb;

        // 2페이즈: 1페이즈 체력을 다 깎으면 루나벨이 변신한다(Phase2 9프레임). 필드에서는 그 자리에서 바로,
        // 릴리의 리듬 대결(미니게임)에서는 그다음 적 턴에 변신한다(RhythmBattleUI).
        // 1페이즈 동안은 쓰러질 피해를 받아도 체력 1로 버티고(SurviveLethalHit), 그렇게 체력이 바닥나면 변신한다.
        // 변신하면 체력을 모두 채우고, 그 뒤로는 공중에 뜬 2페이즈 대기 모션(Phase2Idle 5프레임)으로 서 있다. 한 번 변신하면
        // 흡혈로 체력이 다시 차도 2페이즈가 유지되고, 필드에서도 피의 손을 더 자주 날린다.
        private const float PhaseTwoHealthThreshold = 1f;
        public const string PhaseTwoPath = "Art/Monsters/FinalBoss/Phase2/Transform";
        public const string PhaseTwoIdlePath = "Art/Monsters/FinalBoss/Phase2/Idle";
        public const string IdlePath = "Art/Monsters/FinalBoss/Phase1/Idle";
        // 첫 조우 연출(LunabelIntroCutscene) 동안 의자에 앉아 있는 모습(4프레임 반복).
        public const string SeatedPath = "Art/Monsters/FinalBoss/Phase1/Seated";
        // 2페이즈 기본 공격(붉은 마법을 두른 손을 앞으로 뻗는 8프레임). 변신하면 필드/리듬전투 모두 이 모션으로 피의 손을 날린다.
        public const string PhaseTwoAttackPath = "Art/Monsters/FinalBoss/Phase2/Attack";
        // 1페이즈 혈류 흡수(8프레임). 흡수해 체력을 채우면 피가 들끓는 상태(BloodCharged)가 되고, 그 뒤로 루나벨의
        // 노드를 일정 개수(BloodMisses가 문턱에 닿을 때까지) 놓치면 피의 회오리(Lubel_Skill1 → Effects/LunabelBloodVortex)가 터진다.
        public const string AbsorbPath = "Art/Monsters/FinalBoss/Phase1/Absorb";
        public const string BloodVortexPath = "Art/Effects/LunabelBloodVortex";
        public bool BloodCharged { get; set; }
        // 변신 직전 대사. 대화창을 가진 등장 연출(LunabelIntroCutscene)이 채워 넣는다(없으면 대사 없이 변신한다).
        private const string PhaseOneBgmPath = "Audio/Bgm/lunabel_boss";   // 결전장에 들어서면 GameBootstrap이 튼다
        private const string PhaseTwoBgmPath = "Audio/Bgm/lunabel_phase2";

        public System.Func<IEnumerator> PhaseTwoTalk { get; set; }
        // 변신 직후의 개막 패턴이 터지고 나서, 공중에서 내려오기 전에 바로 이어지는 첫 응시(LunabelGazeCurse).
        public System.Func<IEnumerator> OpeningGaze { get; set; }
        // 2페이즈 개막에서 피를 모으는 동안 화면 가운데에 띄우는 광기 어린 웃음(저절로 사라진다). 이게 끝나야 구체를 던진다.
        public System.Func<IEnumerator> ChargeLaugh { get; set; }
        public int BloodMisses { get; set; }
        public const string HitPath = "Art/Monsters/FinalBoss/Phase1/Hit";
        [SerializeField] private float phaseTwoCooldownScale = 0.6f;
        [SerializeField] private float bleedRatioPerSecond = 0.01f;  // 2페이즈 출혈: 초당 최대 체력의 이 비율만큼 깎인다
        [SerializeField] private float bleedDuration = 4f;
        public bool PhaseTwoStarted { get; private set; }
        public bool IsTransforming => isTransforming;
        // 공격이나 순간이동 도중이면 true. 응시 패턴(LunabelGazeCurse)은 이게 끝나기를 기다렸다가 온다.
        public bool IsBusy => isCasting || isTransforming || isTeleporting;

        // 변신 연출이 끝나는 순간 리듬전투가 부른다: 체력을 모두 채우고 대기 모습을 변신한 모습으로 바꾼다.
        public void EnterPhaseTwo(Sprite[] phaseTwoIdleFrames)
        {
            PhaseTwoStarted = true;
            giantOrbTimer = giantOrbFirstDelay;
            bloodStormTimer = bloodStormInterval;
            laserTimer = laserFirstDelay;
            scytheTimer = scytheFirstDelay;
            monster.SurviveLethalHit = false;
            monster.Heal(monster.MaxHp);
            var walk = GetComponent<MonsterWalkSpriteAnimator>();
            if (walk != null && phaseTwoIdleFrames != null && phaseTwoIdleFrames.Length > 0)
                walk.OverrideFrames(phaseTwoIdleFrames, phaseTwoIdleFrames);
            BloodCharged = false;
            BloodMisses = 0;
            if (attackAnimator != null && Resources.LoadAll<Sprite>(PhaseTwoAttackPath).Length > 0)
                attackAnimator.Configure(PhaseTwoAttackPath);
        }
        // 변신 전에는 한 방에 쓰러질 피해를 받아도 체력 1로 버티고, 그렇게 체력이 바닥난 다음 적 턴에 곧바로 변신한다.
        public bool ShouldStartPhaseTwo => !PhaseTwoStarted && !monster.IsDead
            && monster.CurrentHp <= PhaseTwoHealthThreshold;

        // 2페이즈 필살기: 2페이즈 체력이 각 문턱(60%, 25%) 이하로 처음 내려가면 한 번씩 쓴다(리듬 대결에서는 그다음 적 턴에).
        // 하늘로 손을 뻗고(Special 8프레임 한 번) → 핏빛 구체를 모으다가(Charge 8프레임 반복) → 구체(Effects/BloodOrb)를 던진다.
        // 필드에서는 구체가 앞쪽 땅에 떨어져 터지고, 피의 기둥(BloodPillarRise)이 앞으로 줄지어 솟구친다(SpecialRoutine).
        private static readonly float[] SpecialMoveHealthFractions = { 0.6f, 0.25f };
        public const string SpecialPath = "Art/Monsters/FinalBoss/Phase2/Special";
        public const string SpecialChargePath = "Art/Monsters/FinalBoss/Phase2/Charge";
        public const string BloodOrbPath = "Art/Effects/BloodOrb";
        // 새 구체 이펙트: 모으기 8단계(점점 커지는 구체) → 다 모으면 유지 고리(LunabelGiantOrb) → 날아가며 꼬리 → 떨어진 자리에서 터짐.
        public const string OrbChargePath = "Art/Effects/LunabelOrbCharge";
        public const string OrbTrailPath = "Art/Effects/LunabelOrbTrail";
        public const string OrbBurstPath = "Art/Effects/LunabelOrbBurst";
        // 노드를 다 못 치면: 구체 던지기(Throw 5프레임) → 플레이어 발밑에서 피의 기둥이 솟구쳐(BloodPillarRise) 회오리친다(BloodPillarTornado).
        public const string ThrowPath = "Art/Monsters/FinalBoss/Phase2/Throw";
        public const string BloodPillarRisePath = "Art/Effects/BloodPillarRise";
        public const string BloodPillarTornadoPath = "Art/Effects/BloodPillarTornado";
        // 거대한 구체가 터질 때의 기둥: 솟구치는 폭발(8장) → 다 솟아 일렁이는 기둥(8장). 프레임마다 바닥 가운데를 같은 자리에 맞춰 잘랐다.
        public const string GiantPillarRisePath = "Art/Effects/LunabelGiantPillarRise";
        public const string GiantPillarLoopPath = "Art/Effects/LunabelGiantPillarLoop";
        // 지금까지 쓴 필살기 횟수(0부터). 두 번째 필살기는 더 어려운 채보로 나온다.
        public int SpecialMovesUsed { get; private set; }
        public bool ShouldUseSpecialMove => PhaseTwoStarted && !monster.IsDead && SpecialMovesUsed < CrossedSpecialThresholds();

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

        private bool isHoldingForIntro;
        private bool isCasting;
        private float castTimer;

        private void Awake()
        {
            monster = GetComponent<Monster>();
            monster.OnBlockedHit += HandleBlockedHit;
            monster.SurviveLethalHit = true;
            // 쓰러지는 순간 맵에 남은 피의 회오리/가시 같은 패턴 이펙트를 걷어 낸다(패배 연출 중에 맞지 않게).
            monster.OnDied += _ =>
            {
                foreach (var effect in patternEffects) if (effect != null) Destroy(effect);
                patternEffects.Clear();
                if (!DefeatSoundPlayed) SfxPlayer.TryPlay(SfxPlayer.LunabelDefeat);
                if (target != null) target.ClearBleed(); // 이기고 나서 출혈로 쓰러지지 않게
            };
            body = GetComponent<Rigidbody2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            attackAnimator = GetComponent<MonsterAttackSpriteAnimator>();
            body.gravityScale = gravityScale;
            body.freezeRotation = true;
            castTimer = castCooldown * 0.5f; // 마주치자마자 바로 쏘지 않도록 조금 늦춘다
            chaseTimer = chaseFirstDelay;
            tornadoTimer = tornadoCooldown * 0.4f;
            teleportTimer = teleportFirstDelay;
            thornTimer = thornFirstDelay;

            target = Object.FindFirstObjectByType<Character>();
            if (target != null) target.OnDamaged += HandleTargetDamaged;
            if (attackAnimator != null)
            {
                attackAnimator.AddClip(PhaseTwoClip, PhaseTwoPath);
                attackAnimator.AddClip(SpecialClip, SpecialPath);
                attackAnimator.AddClip(ChargeClip, SpecialChargePath);
                attackAnimator.AddClip(ThrowClip, ThrowPath);
                attackAnimator.AddClip(AbsorbClip, AbsorbPath);
                var enter = LoadSorted(PortalEnterPath);
                attackAnimator.AddClip(PortalEnterClip, enter);
                var exit = (Sprite[])enter.Clone();
                System.Array.Reverse(exit);
                attackAnimator.AddClip(PortalExitClip, exit);
                var enterTwo = LoadSorted(PortalEnterPhaseTwoPath);
                if (enterTwo.Length > 0)
                {
                    attackAnimator.AddClip(PortalEnterClipPhaseTwo, enterTwo);
                    var exitTwo = (Sprite[])enterTwo.Clone();
                    System.Array.Reverse(exitTwo);
                    attackAnimator.AddClip(PortalExitClipPhaseTwo, exitTwo);
                }
                // 피의 레이저는 2페이즈 기본 공격(8프레임)을 끌어당김(1~4) / 뻗음(5·6) / 거둠(7·8)으로 나눠 쓴다.
                var phaseTwoAttack = LoadSorted(PhaseTwoAttackPath);
                if (phaseTwoAttack.Length == 8)
                {
                    attackAnimator.AddClip(LaserWindupClip, Slice(phaseTwoAttack, 0, 4));
                    attackAnimator.AddClip(LaserFireClip, Slice(phaseTwoAttack, 4, 2));
                    attackAnimator.AddClip(LaserRecoverClip, Slice(phaseTwoAttack, 6, 2));
                }
                // 혈월의 낫: 전용 모션(앞 절반 치켜들기 / 뒤 절반 휘두르기)이 없으면 기본 공격 모션으로 대신한다.
                var scythe = LoadSorted(ScytheSweepPath);
                if (scythe.Length < 2) scythe = phaseTwoAttack;
                if (scythe.Length >= 2)
                {
                    int half = scythe.Length / 2;
                    attackAnimator.AddClip(ScytheWindupClip, Slice(scythe, 0, half));
                    attackAnimator.AddClip(ScytheSwingClip, Slice(scythe, half, scythe.Length - half));
                }
            }
        }

        // 등장 대사가 흐르는 동안 공격/접촉 전투를 멈춘다. 대사가 끝나면 EndIntro로 풀어 준다.
        public void HoldForIntro() => isHoldingForIntro = true;
        public void EndIntro() => isHoldingForIntro = false;

        // 2페이즈에서 공중에 떠 오래 머무는 구간(변신·개막 구체, 거대한 구체 패턴) 동안은 무적이다(2026-12-03).
        // 이때 점프 공격·스킬로 마음껏 때릴 수 있어 2페이즈가 너무 쉬웠다. 맞으면 핏빛 막이 튕겨 낸다.
        private bool AirborneInvulnerable => !monster.IsDead && !monster.IsMinigameOpponent && (isTransforming || inGiantOrb);
        private float lastBlockFxAt = -1f;

        private void HandleBlockedHit(Monster _)
        {
            if (Time.time - lastBlockFxAt < 0.12f) return;
            lastBlockFxAt = Time.time;
            Vector3 center = spriteRenderer != null ? spriteRenderer.bounds.center : transform.position;
            Aethoria.Fx.FxUtil.Burst(center, new Aethoria.Fx.FxUtil.BurstSpec
            {
                count = 1, lifeMin = 0.3f, lifeMax = 0.35f, speedMin = 0f, speedMax = 0.05f,
                sizeMin = 2.2f, sizeMax = 2.4f, sizeEnd = 3f, radius = 0.01f,
                colorA = new Color(1f, 0.3f, 0.35f, 0.7f), colorB = new Color(1f, 0.45f, 0.4f, 0.6f),
                texture = Aethoria.Fx.FxUtil.Ring, sortingOrder = 45,
            });
            Aethoria.Fx.FxUtil.Burst(center, new Aethoria.Fx.FxUtil.BurstSpec
            {
                count = 8, lifeMin = 0.2f, lifeMax = 0.4f, speedMin = 2f, speedMax = 5f,
                sizeMin = 0.08f, sizeMax = 0.18f, sizeEnd = 0.05f, drag = 3f, radius = 0.6f,
                colorA = new Color(1f, 0.6f, 0.55f, 1f), colorB = new Color(0.9f, 0.15f, 0.2f, 1f),
                texture = Aethoria.Fx.FxUtil.Sparkle, sortingOrder = 46,
            });
        }

        private void Update()
        {
            if (monster.Invulnerable != AirborneInvulnerable) monster.Invulnerable = AirborneInvulnerable;
            if (monster.IsMinigameOpponent || monster.IsDead || target == null || target.IsDead) return;

            Vector2 offset = target.transform.position - transform.position;
            if (!isCasting && !isTransforming) spriteRenderer.flipX = offset.x < 0f;
            else if (trackFacing) spriteRenderer.flipX = offset.x < 0f; // 각성·개막 구체 연출 중에도 플레이어 쪽을 본다
            if (isHoldingForIntro || isTransforming || isTeleporting) return;

            if (ShouldStartPhaseTwo)
            {
                StartCoroutine(TransformRoutine());
                return;
            }

            if (castTimer > 0f && !isCasting) castTimer -= Time.deltaTime;
            if (contactTimer > 0f) contactTimer -= Time.deltaTime;
            if (!isCasting)
            {
                if (chaseTimer > 0f) chaseTimer -= Time.deltaTime;
                if (vortexTimer > 0f) vortexTimer -= Time.deltaTime;
                if (tornadoTimer > 0f) tornadoTimer -= Time.deltaTime;
                if (teleportTimer > 0f) teleportTimer -= Time.deltaTime;
                if (thornTimer > 0f) thornTimer -= Time.deltaTime;
                if (giantOrbTimer > 0f) giantOrbTimer -= Time.deltaTime;
                if (laserTimer > 0f) laserTimer -= Time.deltaTime;
                if (scytheTimer > 0f) scytheTimer -= Time.deltaTime;
            }
            UpdateBloodStorm();

            if (contactTimer <= 0f && Mathf.Abs(offset.x) <= contactRange && offset.y <= 2f && offset.y >= -0.5f)
            {
                contactTimer = contactInterval;
                target.TakeDamage(CombatMath.IncomingDamage(monster.Attack * contactDamageMultiplier, target.Stats.defense), transform.position);
            }

            if (!isCasting && ShouldUseSpecialMove && attackAnimator != null)
            {
                castRoutine = StartCoroutine(SpecialRoutine());
                return;
            }

            if (isCasting || monster.IsImmobilized || attackAnimator == null || !attackAnimator.HasFrames) return;
            float distance = Mathf.Abs(offset.x);

            // 플레이어가 화면 밖으로 멀어져 루나벨이 화면에서 벗어나면 쿨타임과 상관없이 곧바로 따라간다.
            // 2페이즈는 등 뒤로 넘어가 낫을 휘두르고(혈월의 낫), 1페이즈는 차원문을 타고 플레이어 옆으로 넘어간다.
            if (IsOffScreen()) offScreenTime += Time.deltaTime; else offScreenTime = 0f;
            if (offScreenTime >= offScreenChaseDelay)
            {
                offScreenTime = 0f;
                castRoutine = null;
                if (PhaseTwoStarted && attackAnimator.HasClip(ScytheSwingClip) && attackAnimator.HasClip(PortalEnterClipPhaseTwo))
                    castRoutine = StartCoroutine(ScytheSweepRoutine());
                else if (attackAnimator.HasClip(PortalEnterClip))
                    castRoutine = StartCoroutine(TeleportRoutine());
                if (castRoutine != null) return;
            }

            if (PhaseTwoStarted && giantOrbTimer <= 0f && attackAnimator.HasClip(SpecialClip))
            {
                castRoutine = StartCoroutine(GiantOrbRoutine());
                return;
            }
            // 혈류 흡수는 1페이즈 모습으로 그려져 있어 1페이즈에서만 쓴다(2페이즈는 피의 폭풍이 대신한다).
            if (!PhaseTwoStarted && distance <= vortexTriggerRange && vortexTimer <= 0f && attackAnimator.HasClip(AbsorbClip))
            {
                castRoutine = StartCoroutine(VortexRoutine());
                return;
            }
            if (distance >= teleportFarRange && teleportTimer <= 0f && attackAnimator.HasClip(PortalEnterClip))
            {
                castRoutine = StartCoroutine(TeleportRoutine());
                return;
            }
            if (PhaseTwoStarted && tornadoTimer <= 0f && distance <= castRange)
            {
                castRoutine = StartCoroutine(TornadoRoutine());
                return;
            }
            if (PhaseTwoStarted && scytheTimer <= 0f && distance <= scytheRange && attackAnimator.HasClip(ScytheSwingClip)
                && attackAnimator.HasClip(PortalEnterClipPhaseTwo))
            {
                castRoutine = StartCoroutine(ScytheSweepRoutine());
                return;
            }
            if (PhaseTwoStarted && laserTimer <= 0f && distance <= laserRange && attackAnimator.HasClip(LaserFireClip))
            {
                castRoutine = StartCoroutine(LaserRoutine());
                return;
            }
            if (thornTimer <= 0f && distance <= thornRange)
            {
                castRoutine = StartCoroutine(ThornBarrageRoutine());
                return;
            }
            if (chaseTimer <= 0f && distance <= chaseRange)
            {
                castRoutine = StartCoroutine(PillarChaseRoutine());
                return;
            }
            if (castTimer <= 0f && distance <= castRange)
            {
                castRoutine = StartCoroutine(CastRoutine());
            }
        }

        // 패턴이 연달아 붙지 않게, 하나를 쓰고 나면 피의 손도 잠깐 쉰다.
        private void EndPattern()
        {
            castTimer = Mathf.Max(castTimer, 1.2f);
            isCasting = false;
            castRoutine = null;
        }

        private float Cooldown(float baseCooldown) => baseCooldown * (PhaseTwoStarted ? phaseTwoCooldownScale + 0.2f : 1f);

        // 피의 기둥 추격: 손을 뻗어(기본 공격 모션) 땅에 피를 흘려 보내면, 플레이어 발밑이 핏빛으로 일렁인 뒤 기둥이 솟는다.
        // 매번 그 순간 플레이어 자리를 다시 노려 chaseCount번 연달아 솟으니, 멈춰 있지 말고 계속 움직여야 피할 수 있다.
        private IEnumerator PillarChaseRoutine()
        {
            isCasting = true;
            chaseTimer = Cooldown(chaseCooldown);
            attackAnimator.Play(castAnimDuration);
            yield return new WaitForSeconds(castAnimDuration * castFireTiming);

            float groundY = GroundY();
            for (int i = 0; i < chaseCount && !monster.IsDead && target != null && !target.IsDead; i++)
            {
                StartCoroutine(ChasePillar(new Vector2(target.transform.position.x, groundY)));
                yield return new WaitForSeconds(chaseInterval);
            }
            EndPattern();
        }

        private IEnumerator ChasePillar(Vector2 bottomCenter)
        {
            var frames = LoadSorted(BloodPillarRisePath);
            if (frames.Length == 0) yield break;
            var go = new GameObject("LunabelChasePillar");
            go.transform.position = bottomCenter;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 3;
            patternEffects.Add(go);

            // 예고: 기둥 첫 장(바닥에 핏물이 번지는 그림)을 흐리게 떨며 보여 준다.
            renderer.sprite = frames[0];
            for (float t = 0f; t < chaseWarnTime; t += Time.deltaTime)
            {
                if (go == null) yield break;
                renderer.color = new Color(1f, 1f, 1f, 0.35f + 0.25f * Mathf.Sin(t * 30f));
                yield return null;
            }
            renderer.color = Color.white;
            SfxPlayer.TryPlay(SfxPlayer.LunabelBloodPillar, 0.7f);

            for (int i = 0; i < frames.Length; i++)
            {
                if (go == null) yield break;
                renderer.sprite = frames[i];
                // 기둥이 솟기 시작하는 세 번째 장부터 끝까지, 장마다 한 번씩 무적 없이 연타로 맞는다.
                if (i >= 2 && !monster.IsDead) HitPlayerInBox(bottomCenter, chaseHitWidth, chaseHitHeight, chaseDamageMultiplier, hitReaction: false);
                yield return new WaitForSeconds(0.06f);
            }
            yield return FadeAndDestroy(go, renderer, 0.25f);
        }

        // 피의 소용돌이: 가까이 붙은 플레이어를 떼어 낸다. 혈류를 흡수하는 모션(Absorb) 끝에 몸 양옆에서 피의 소용돌이가 하나씩
        // 솟아 좌우 바깥으로 날아간다. 지나가는 자리를 계속 할퀴니 대시로 뚫거나 이단 점프로 넘는다.
        private IEnumerator VortexRoutine()
        {
            isCasting = true;
            vortexTimer = Cooldown(vortexCooldown);
            attackAnimator.PlayClip(AbsorbClip, vortexAbsorbDuration);
            // 위험 예고: 양옆으로 밀려 나갈 소용돌이의 길(몸 양쪽 날아가는 거리만큼)에 붉은 상자와 "!".
            foreach (float side in new[] { -1f, 1f })
            {
                float from = transform.position.x + side * vortexSpawnOffset;
                WarnLane(from, from + side * vortexSpeed * vortexLifetime, vortexHeight, vortexAbsorbDuration * vortexReleaseTiming);
            }
            yield return new WaitForSeconds(vortexAbsorbDuration * vortexReleaseTiming);
            if (monster.IsDead) { EndPattern(); yield break; }

            float groundY = GroundY();
            SfxPlayer.TryPlay(SfxPlayer.LunabelVortex);
            foreach (float side in new[] { -1f, 1f })
            {
                SandWhirlwind.Spawn(new Vector2(transform.position.x + side * vortexSpawnOffset, groundY), side, monster.Attack,
                    vortexDamageMultiplier, vortexSpeed, vortexLifetime, vortexHitInterval, vortexHitWidth, vortexHeight, vortexHeight,
                    BloodVortexPath, hitReaction: false);
            }
            yield return new WaitForSeconds(vortexAbsorbDuration * (1f - vortexReleaseTiming) + 0.3f);
            EndPattern();
        }

        // 2페이즈 피의 회오리: 손끝의 구체를 땅에 쏘아(2페이즈 기본 공격 모션) 핏빛 회오리를 일으키면, 회오리가 땅을 타고
        // 플레이어 쪽으로 밀려오며 지나가는 자리를 계속 할퀸다. 키가 낮지 않아 대시로 뚫거나 점프 두 번으로 넘어야 한다.
        private IEnumerator TornadoRoutine()
        {
            isCasting = true;
            tornadoTimer = tornadoCooldown;
            float facing = spriteRenderer.flipX ? -1f : 1f;
            attackAnimator.Play(castAnimDuration);
            {
                float from = transform.position.x + facing * handMuzzleForward * 1.5f;
                WarnLane(from, from + facing * tornadoSpeed * tornadoLifetime, tornadoHeight, castAnimDuration * castFireTiming);
            }
            yield return new WaitForSeconds(castAnimDuration * castFireTiming);
            if (!monster.IsDead)
            {
                Vector2 at = new Vector2(transform.position.x + facing * handMuzzleForward * 1.5f, GroundY());
                SfxPlayer.TryPlay(SfxPlayer.LunabelTornado);
                SandWhirlwind.Spawn(at, facing, monster.Attack, tornadoDamageMultiplier, tornadoSpeed, tornadoLifetime,
                    tornadoHitInterval, tornadoHitWidth, tornadoHeight, tornadoHeight, BloodPillarTornadoPath, hitReaction: false);
            }
            yield return new WaitForSeconds(castAnimDuration * (1f - castFireTiming));
            EndPattern();
        }

        // 피의 가시 난사: 손을 앞으로 뻗을 때마다(기본 공격 모션) 몸 앞에서부터 핏빛 결정 가시가 땅을 타고 한 줄로 빠르게
        // 뻗어 나간다. thornVolleys번 연달아 쏘고, 줄마다 가시 자리가 조금씩 어긋나며 크기도 제각각이다.
        // 솟은 가시에 닿아 있으면 무적 없이 연타로 맞는다. 줄 사이 틈에 이단 점프로 넘거나 대시 무적으로 뚫는다.
        private IEnumerator ThornBarrageRoutine()
        {
            isCasting = true;
            thornTimer = Cooldown(thornCooldown);
            var frames = LoadSorted(BloodThornPath);
            if (frames.Length == 0) { EndPattern(); yield break; }

            Rect bounds = GameBootstrap.CurrentMapBounds;
            for (int volley = 0; volley < thornVolleys && !monster.IsDead; volley++)
            {
                float facing = spriteRenderer.flipX ? -1f : 1f;
                attackAnimator.Play(castAnimDuration);
                // 위험 예고: 가시가 땅을 타고 뻗어 나갈 줄에 붉은 띠와 "!".
                {
                    float from = transform.position.x + facing * thornStartForward;
                    float to = Mathf.Clamp(transform.position.x + facing * thornRange, bounds.xMin + 0.3f, bounds.xMax - 0.3f);
                    Aethoria.Fx.DangerFx.GroundZone(new Vector2((from + to) * 0.5f, GroundY()), Mathf.Abs(to - from) + 0.8f, castAnimDuration * castFireTiming);
                }
                yield return new WaitForSeconds(castAnimDuration * castFireTiming);
                if (monster.IsDead) break;

                float groundY = GroundY();
                float x = transform.position.x + facing * (thornStartForward + (volley % 2) * thornSpacing * 0.5f);
                float end = transform.position.x + facing * thornRange;
                // 한 줄을 다 쏘는 동안 다음 손짓을 기다리지 않고, 가시는 따로 뻗어 나간다.
                StartCoroutine(ThornLine(frames, x, end, facing, groundY, bounds));
                SfxPlayer.TryPlay(SfxPlayer.LunabelThorn);
                if (volley < thornVolleys - 1) yield return new WaitForSeconds(thornVolleyInterval);
            }
            yield return new WaitForSeconds(castAnimDuration * (1f - castFireTiming));
            EndPattern();
        }

        private IEnumerator ThornLine(Sprite[] frames, float x, float end, float facing, float groundY, Rect bounds)
        {
            while ((end - x) * facing >= 0f && !monster.IsDead)
            {
                if (x < bounds.xMin + 0.3f || x > bounds.xMax - 0.3f) yield break;
                float jitter = Random.Range(-0.2f, 0.2f);
                float scale = Random.Range(thornScaleRange.x, thornScaleRange.y);
                StartCoroutine(BloodThorn(frames, new Vector2(x + jitter, groundY), scale, facing, dealsDamage: true));
                x += facing * thornSpacing;
                yield return new WaitForSeconds(thornStepInterval);
            }
        }

        // 핏빛 결정 가시 하나: 바닥이 갈라지며 솟고(4프레임) 잠깐 머물렀다 흐려진다. dealsDamage면 두 번째 장부터
        // 흐려지기 전까지 가시 안에 있으면 thornHitInterval마다 무적 없이 맞는다. 첫 조우 연출도 피해 없이 이걸 빌려 쓴다.
        public IEnumerator BloodThorn(Sprite[] frames, Vector2 bottomCenter, float scale, float facing, bool dealsDamage,
            Transform parent = null, int sortingOrder = 3)
        {
            var go = new GameObject("LunabelBloodThorn");
            if (parent != null) go.transform.SetParent(parent, true);
            // 그림 맨 아래가 아니라 바닥 균열(비스듬히 본 타원)의 가운데가 바닥 줄에 오도록 그만큼 내려서 그린다.
            float sink = ThornGroundLinePx / frames[0].pixelsPerUnit * scale;
            go.transform.position = bottomCenter + Vector2.down * sink;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            renderer.flipX = facing < 0f;
            if (dealsDamage) patternEffects.Add(go);

            float riseTime = frames.Length * ThornFrameDuration;
            float nextHit = ThornFrameDuration; // 두 번째 장(가시가 막 솟음)부터
            for (float t = 0f; t < riseTime + ThornHold; t += Time.deltaTime)
            {
                if (go == null) yield break;
                renderer.sprite = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(t / ThornFrameDuration))];
                if (dealsDamage && t >= nextHit && !monster.IsDead)
                {
                    nextHit += thornHitInterval;
                    float growth = Mathf.Clamp01((t + ThornFrameDuration) / riseTime);
                    HitPlayerInBox(bottomCenter, thornHitWidth * scale / thornScaleRange.y, thornHitHeight * growth * scale / thornScaleRange.y,
                        thornDamageMultiplier, hitReaction: false);
                }
                yield return null;
            }
            for (float t = 0f; t < ThornFade; t += Time.deltaTime)
            {
                if (go == null) yield break;
                renderer.color = new Color(1f, 1f, 1f, 1f - t / ThornFade);
                yield return null;
            }
            patternEffects.Remove(go);
            if (go != null) Destroy(go);
        }

        // 피의 레이저(2페이즈): 손을 끌어당겨 피의 구슬을 모으는 동안 예고선이 플레이어를 따라오다가 쏘기 직전에 고정되고,
        // 팔을 뻗으면 그 방향으로 땅이나 맵 끝까지 레이저가 뻗는다. 줄기에 닿아 있으면 laserHitInterval마다 무적 없이 맞는다.
        private IEnumerator LaserRoutine()
        {
            isCasting = true;
            laserTimer = Cooldown(laserCooldown);
            var chargeFrames = LoadSorted(LaserChargePath);
            var muzzleFrames = LoadSorted(LaserMuzzlePath);
            var beamFrames = LoadSorted(LaserBeamPath);
            var impactFrames = LoadSorted(LaserImpactPath);
            var fadeFrames = LoadSorted(LaserFadePath);
            if (beamFrames.Length == 0) { EndPattern(); yield break; }

            float facing = spriteRenderer.flipX ? -1f : 1f;
            var root = new GameObject("LunabelLaser");
            patternEffects.Add(root);

            // 모으기: 끌어당긴 손에 구슬이 커지고, 뻗을 손끝에서 플레이어 쪽으로 가는 가는 예고선이 깜빡인다.
            attackAnimator.PlayClipAndHold(LaserWindupClip, laserWindupAnim);
            SfxPlayer.TryPlay(SfxPlayer.LunabelLaserCharge);
            var orb = NewLaserPart(root, "Charge", 6, false);
            var warning = NewLaserPart(root, "Warning", 4, true);
            warning.sprite = beamFrames[0];
            Vector2 origin = LaserHand(laserFireHand, facing);
            Vector2 direction = LaserAim(origin, facing);
            for (float t = 0f; t < laserChargeTime; t += Time.deltaTime)
            {
                if (root == null || monster.IsDead) { CleanupLaser(root); EndPattern(); yield break; }
                if (chargeFrames.Length > 0)
                {
                    orb.sprite = chargeFrames[Mathf.Min(chargeFrames.Length - 1, Mathf.FloorToInt(t / laserChargeTime * chargeFrames.Length))];
                    orb.transform.position = LaserHand(laserChargeHand, facing);
                }
                if (t < laserChargeTime - laserAimLock) direction = LaserAim(origin, facing);
                // 고정되면 예고선이 더 진하고 빠르게 깜빡인다.
                bool locked = t >= laserChargeTime - laserAimLock;
                float blink = 0.5f + 0.5f * Mathf.Sin(t * (locked ? 40f : 18f));
                warning.color = new Color(1f, 0.25f, 0.3f, (locked ? 0.55f : 0.3f) + 0.25f * blink);
                PlaceLaserPart(warning, origin, direction, LaserLength(origin, direction), 0.18f);
                yield return null;
            }

            // 발사: 팔을 뻗은 두 장을 번갈아 보여 주는 동안 섬광·줄기·맞은 자리를 그린다.
            Destroy(orb.gameObject);
            Destroy(warning.gameObject);
            attackAnimator.PlayClipLoop(LaserFireClip, laserFireCycle);
            SfxPlayer.TryPlay(SfxPlayer.LunabelLaserFire);
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (follow != null) follow.Shake(laserDuration, 0.06f);
            var beam = NewLaserPart(root, "Beam", 5, true);
            var muzzle = NewLaserPart(root, "Muzzle", 6, false);
            var impact = NewLaserPart(root, "Impact", 6, false);
            float length = LaserLength(origin, direction);
            Vector2 end = origin + direction * length;
            float nextHit = 0f;
            for (float t = 0f; t < laserDuration; t += Time.deltaTime)
            {
                if (root == null || monster.IsDead) { CleanupLaser(root); EndPattern(); yield break; }
                int frame = Mathf.FloorToInt(t / laserFrameTime);
                beam.sprite = beamFrames[frame % beamFrames.Length];
                PlaceLaserPart(beam, origin, direction, length, 1f);
                if (muzzleFrames.Length > 0) { muzzle.sprite = muzzleFrames[frame % muzzleFrames.Length]; PlaceLaserPart(muzzle, origin, direction, 0f, 1f); }
                if (impactFrames.Length > 0) { impact.sprite = impactFrames[frame % impactFrames.Length]; PlaceLaserPart(impact, end, direction, 0f, 1f); }
                if (t >= nextHit)
                {
                    nextHit += laserHitInterval;
                    if (LaserTouchesPlayer(origin, end))
                        target.TakeDamage(CombatMath.IncomingDamage(monster.Attack * laserDamageMultiplier, target.Stats.defense), end, hitReaction: false);
                }
                yield return null;
            }

            // 소멸: 팔을 거두는 동안 줄기가 흩어지고 섬광·맞은 자리는 빠르게 사라진다.
            attackAnimator.PlayClip(LaserRecoverClip, laserRecoverAnim);
            Destroy(muzzle.gameObject);
            Destroy(impact.gameObject);
            for (int i = 0; i < fadeFrames.Length; i++)
            {
                if (root == null) break;
                beam.sprite = fadeFrames[i];
                PlaceLaserPart(beam, origin, direction, length, 1f);
                yield return new WaitForSeconds(laserFadeFrameTime);
            }
            CleanupLaser(root);
            EndPattern();
        }

        private SpriteRenderer NewLaserPart(GameObject root, string name, int sortingOrder, bool tiled)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            if (tiled)
            {
                // 줄기 그림(약 13.6유닛)을 레이저 길이에 맞춰 잘라 그리거나 이어 붙인다.
                renderer.drawMode = SpriteDrawMode.Tiled;
                renderer.tileMode = SpriteTileMode.Continuous;
            }
            return renderer;
        }

        // 레이저 조각을 at에 놓고 direction 쪽으로 돌린다. 그림은 오른쪽을 보고 있어서, 왼쪽으로 쏠 때는 위아래를 뒤집어
        // 거울에 비친 모양이 되게 한다. length > 0이면 이어 붙이는 줄기의 길이, thickness는 굵기 배율(예고선은 가늘게).
        private static void PlaceLaserPart(SpriteRenderer renderer, Vector2 at, Vector2 direction, float length, float thickness)
        {
            renderer.transform.position = at;
            renderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            renderer.transform.localScale = new Vector3(1f, direction.x < 0f ? -thickness : thickness, 1f);
            if (length > 0f && renderer.sprite != null) renderer.size = new Vector2(length, renderer.sprite.bounds.size.y);
        }

        private Vector2 LaserHand(Vector2 offset, float facing) => (Vector2)transform.position + new Vector2(offset.x * facing, offset.y);

        // 플레이어 몸 가운데를 노리되, 뒤나 위쪽으로는 꺾이지 않게 앞쪽 아래 방향으로 묶는다.
        private Vector2 LaserAim(Vector2 origin, float facing)
        {
            Vector2 aimAt = target != null ? (Vector2)target.transform.position + Vector2.up * laserAimHeight : origin + new Vector2(facing, -0.3f);
            Vector2 direction = (aimAt - origin).normalized;
            if (direction.x * facing < 0.25f) direction.x = facing * 0.25f;
            if (direction.y > 0.2f) direction.y = 0.2f;
            return direction.normalized;
        }

        // 손끝에서 땅(루나벨 발밑 높이)이나 맵 끝, 최대 사거리 중 가장 가까운 곳까지의 길이.
        private float LaserLength(Vector2 origin, Vector2 direction)
        {
            float length = laserRange + 4f;
            if (direction.y < -0.01f) length = Mathf.Min(length, (origin.y - GroundY()) / -direction.y);
            Rect bounds = GameBootstrap.CurrentMapBounds;
            if (Mathf.Abs(direction.x) > 0.01f)
            {
                float edge = direction.x > 0f ? bounds.xMax : bounds.xMin;
                length = Mathf.Min(length, (edge - origin.x) / direction.x);
            }
            return Mathf.Max(0.5f, length);
        }

        // 플레이어 몸(발밑에서 1.5유닛 키)의 네 점 중 하나라도 줄기 가운데 선에서 가까우면 닿은 것으로 본다.
        private bool LaserTouchesPlayer(Vector2 start, Vector2 end)
        {
            if (target == null || target.IsDead) return false;
            Vector2 feet = target.transform.position;
            Vector2 segment = end - start;
            float lengthSq = Mathf.Max(0.0001f, segment.sqrMagnitude);
            float reach = laserHitHalfWidth + 0.25f;
            foreach (float height in new[] { 0.2f, 0.6f, 1.0f, 1.4f })
            {
                Vector2 point = feet + Vector2.up * height;
                float along = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSq);
                if ((start + segment * along - point).sqrMagnitude <= reach * reach) return true;
            }
            return false;
        }

        private void CleanupLaser(GameObject root)
        {
            patternEffects.Remove(root);
            if (root != null) Destroy(root);
        }

        // 혈월의 낫(2페이즈): 플레이어 등 뒤 공중으로 차원문을 타고 넘어가 거대한 낫을 치켜들고(예고), 앞쪽을 크게 쓸어 버린 뒤 내려온다.
        private IEnumerator ScytheSweepRoutine()
        {
            isCasting = true;
            scytheTimer = Cooldown(scytheCooldown);
            float floorPosY = transform.position.y;
            float groundY = GroundY();

            Rect bounds = GameBootstrap.CurrentMapBounds;
            isTeleporting = true;
            yield return PortalHopTo(new Vector3(ScytheBehindX(bounds), floorPosY + scytheAirHeight, transform.position.z), keepAirborne: true);
            isTeleporting = false;
            if (monster.IsDead) { EndPattern(); yield break; }

            // 예고: 낫을 치켜들고 멈춘 동안 휘두를 앞쪽 범위에 붉은 상자와 "!". 그 사이 플레이어가 범위 밖으로 빠져나가면
            // 곧바로 붉은 안개로 흩어져 다시 등 뒤에 나타나 처음부터 치켜든다(scytheMaxChases번까지). 휘두르는 순간을 대시로 넘겨야 한다.
            float facing = 1f;
            int chases = 0;
            while (true)
            {
                FacePlayer();
                facing = spriteRenderer.flipX ? -1f : 1f;
                attackAnimator.PlayClipAndHold(ScytheWindupClip, scytheWindupAnim);
                var warning = Aethoria.Fx.DangerFx.Area(new Vector2(transform.position.x + facing * scytheReach * 0.5f, groundY + scytheHitHeight * 0.5f),
                    new Vector2(scytheReach, scytheHitHeight), scytheWindup);
                bool escaped = false;
                for (float t = 0f; t < scytheWindup; t += Time.deltaTime)
                {
                    if (monster.IsDead) break;
                    if (chases < scytheMaxChases && t >= scytheChaseGrace && !PlayerInScytheRange(facing)) { escaped = true; break; }
                    yield return null;
                }
                if (monster.IsDead) { if (warning != null) Destroy(warning); EndPattern(); yield break; }
                if (!escaped) break;

                if (warning != null) Destroy(warning);
                chases++;
                isTeleporting = true;
                yield return BlinkTo(ScytheBehindX(bounds), floorPosY + scytheAirHeight);
                isTeleporting = false;
                if (monster.IsDead) { EndPattern(); yield break; }
            }

            yield return ScytheSwing(facing, groundY);

            // 2페이즈 체력이 절반 아래면 강화: 플레이어 좌우로 번갈아 순간이동하며 두 번 더 벤다(모두 세 번).
            // 순간이동한 뒤 짧게 치켜드는 동안 범위 예고가 뜬다.
            if (ScytheEnraged)
            {
                float side = target != null && transform.position.x < target.transform.position.x ? -1f : 1f;
                for (int i = 0; i < scytheEnragedExtraSlashes && !monster.IsDead && target != null && !target.IsDead; i++)
                {
                    side = -side; // 방금 있던 쪽의 반대편으로 넘어간다
                    float x = Mathf.Clamp(target.transform.position.x + side * scytheBehindDistance, bounds.xMin + 1f, bounds.xMax - 1f);
                    isTeleporting = true;
                    yield return BlinkTo(x, floorPosY + scytheAirHeight);
                    isTeleporting = false;
                    if (monster.IsDead) break;

                    FacePlayer();
                    facing = spriteRenderer.flipX ? -1f : 1f;
                    attackAnimator.PlayClipAndHold(ScytheWindupClip, scytheEnragedWindup * 0.6f);
                    Aethoria.Fx.DangerFx.Area(new Vector2(transform.position.x + facing * scytheReach * 0.5f, groundY + scytheHitHeight * 0.5f),
                        new Vector2(scytheReach, scytheHitHeight), scytheEnragedWindup);
                    yield return new WaitForSeconds(scytheEnragedWindup);
                    if (monster.IsDead) break;
                    yield return ScytheSwing(facing, groundY, finisher: i == scytheEnragedExtraSlashes - 1);
                }
            }

            // 공중에서 천천히 내려와 다시 바닥에 선다.
            float startY = transform.position.y;
            for (float t = 0f; t < scytheDescendTime && !monster.IsDead; t += Time.deltaTime)
            {
                float k = t / scytheDescendTime;
                transform.position = new Vector3(transform.position.x, Mathf.Lerp(startY, floorPosY, k * k), transform.position.z);
                yield return null;
            }
            transform.position = new Vector3(transform.position.x, floorPosY, transform.position.z);
            body.bodyType = RigidbodyType2D.Dynamic;
            EndPattern();
        }

        private bool ScytheEnraged => PhaseTwoStarted && monster.CurrentHp <= monster.MaxHp * scytheEnrageHealthFraction;

        // 쓸어내기 한 번: 궤적이 앞쪽을 가르고, 휘두르는 짧은 동안 앞쪽 상자 안에 있으면 한 번 크게 맞는다(넉백 있음).
        // 타격감: 휘두르기 시작에 짧게 떨리고(바람 가르는 느낌) → 궤적이 바닥을 긁는 순간 크게 흔들리고 →
        // 플레이어가 맞으면 아주 잠깐 화면이 멈췄다가(히트스톱) 한 번 더 세게 흔들린다. finisher(3연속의 마지막)는 더 세다.
        private IEnumerator ScytheSwing(float facing, float groundY, bool finisher = false)
        {
            attackAnimator.PlayClip(ScytheSwingClip, scytheSwingAnim);
            SpawnScytheSlash(facing, groundY);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing);
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            float power = finisher ? 1.4f : 1f;
            if (follow != null) follow.Shake(0.12f, 0.07f * power);
            Vector2 boxBottom = new Vector2(transform.position.x + facing * scytheReach * 0.5f, groundY);
            bool impacted = false, hit = false;
            for (float t = 0f; t < scytheHitTime; t += Time.deltaTime)
            {
                if (monster.IsDead) break;
                if (!impacted && t >= scytheImpactTime)
                {
                    impacted = true;
                    SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, finisher ? 1f : 0.8f);
                    if (follow != null) follow.Shake(0.4f, scytheImpactShake * power);
                }
                if (!hit && HitPlayerInBox(boxBottom, scytheReach, scytheHitHeight, scytheDamageMultiplier, hitReaction: true))
                {
                    hit = true;
                    Aethoria.Fx.HitStop.Request(scytheHitStop * power, 0.15f);
                    if (follow != null) follow.Shake(0.35f, scytheHitShake * power);
                }
                yield return null;
            }
            if (!impacted && !monster.IsDead && follow != null) follow.Shake(0.4f, scytheImpactShake * power);
            yield return new WaitForSeconds(Mathf.Max(0f, scytheSwingAnim - scytheHitTime));
        }

        // 루나벨 몸이 카메라 화면 가로 범위 밖에 있으면 true(몸 반폭 정도 걸쳐 있어도 밖으로 본다).
        private bool IsOffScreen()
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return false;
            float halfView = cam.orthographicSize * cam.aspect;
            return Mathf.Abs(transform.position.x - cam.transform.position.x) > halfView + 0.3f;
        }

        // 플레이어가 바라보는 반대쪽(등 뒤)의 x. 맵 끝에 막히면 앞쪽.
        private float ScytheBehindX(Rect bounds)
        {
            var movement = target.GetComponent<CharacterMovement2D>();
            float back = movement != null && movement.FacingDirection.x < 0f ? 1f : -1f;
            float x = target.transform.position.x + back * scytheBehindDistance;
            if (x < bounds.xMin + 1f || x > bounds.xMax - 1f) x = target.transform.position.x - back * scytheBehindDistance;
            return Mathf.Clamp(x, bounds.xMin + 1f, bounds.xMax - 1f);
        }

        // 휘두를 앞쪽 상자(몸 뒤 0.3칸 ~ 앞 scytheReach) 안에 플레이어 발이 있는지.
        private bool PlayerInScytheRange(float facing)
        {
            if (target == null || target.IsDead) return true;
            float dx = (target.transform.position.x - transform.position.x) * facing;
            return dx >= -0.3f && dx <= scytheReach;
        }

        // 짧은 순간이동: 몸이 붉은 소용돌이로 흩어졌다가(모션 없이 소용돌이만) 목적지에서 다시 나타난다. 공중에 떠 있는 채로 옮긴다.
        private IEnumerator BlinkTo(float x, float y)
        {
            var bodyCollider = GetComponent<Collider2D>();
            // 2페이즈: 순간이동 그림(피 소용돌이로 흩어짐)을 빠르게 틀고, 목적지에서 거꾸로 틀어 나타난다.
            if (UsePhaseTwoPortal)
            {
                if (bodyCollider != null) bodyCollider.enabled = false;
                yield return PlayPortalClip(PortalEnterClip, blinkClipDuration);
                SetVisible(false);
                transform.position = new Vector3(x, y, transform.position.z);
                FacePlayer();
                yield return new WaitForSeconds(teleportGap);
                SetVisible(true);
                yield return PlayPortalClip(PortalExitClip, blinkClipDuration);
                if (bodyCollider != null) bodyCollider.enabled = true;
                yield break;
            }
            SetVisible(false);
            if (bodyCollider != null) bodyCollider.enabled = false;
            StartCoroutine(PlayPortalCollapse(PortalCenter(), reverse: false));
            yield return new WaitForSeconds(teleportCollapseDuration);
            transform.position = new Vector3(x, y, transform.position.z);
            FacePlayer();
            StartCoroutine(PlayPortalCollapse(PortalCenter(), reverse: true));
            yield return new WaitForSeconds(teleportCollapseDuration);
            SetVisible(true);
            if (bodyCollider != null) bodyCollider.enabled = true;
        }

        // 앞쪽을 가르는 핏빛 낫 궤적(한 번 재생). 그림이 없으면 보랏빛 참격을 붉게 물들여 키워 쓴다.
        private void SpawnScytheSlash(float facing, float groundY)
        {
            bool custom = Resources.LoadAll<Sprite>(ScytheSlashPath).Length > 0;
            var at = new Vector2(transform.position.x + facing * scytheSlashOffset.x, groundY + scytheSlashOffset.y);
            var fx = FlipbookSpriteEffect.Create("LunabelScytheSlash", custom ? ScytheSlashPath : ScytheSlashFallbackPath, at,
                scytheSwingAnim / 8f, loop: false, sortingOrder: 6);
            var renderer = fx.GetComponent<SpriteRenderer>();
            renderer.flipX = facing < 0f;
            if (!custom) renderer.color = new Color(1f, 0.25f, 0.3f);
            fx.transform.localScale = Vector3.one * (custom ? scytheSlashScale : 3f);
            patternEffects.Add(fx.gameObject);
        }

        // 바닥을 따라 fromX~toX(맵 안쪽으로 자름), 높이 height 상자에 범위 예고를 띄운다.
        private void WarnLane(float fromX, float toX, float height, float duration)
        {
            Rect arena = GameBootstrap.CurrentMapBounds;
            fromX = Mathf.Clamp(fromX, arena.xMin, arena.xMax);
            toX = Mathf.Clamp(toX, arena.xMin, arena.xMax);
            if (Mathf.Abs(toX - fromX) < 0.2f) return;
            Aethoria.Fx.DangerFx.Area(new Vector2((fromX + toX) * 0.5f, GroundY() + height * 0.5f), new Vector2(Mathf.Abs(toX - fromX), height), duration);
        }

        private static Sprite[] Slice(Sprite[] frames, int start, int count)
        {
            var slice = new Sprite[count];
            System.Array.Copy(frames, start, slice, 0, count);
            return slice;
        }

        // 첫 조우 연출 마지막: 의자에서 일어난 루나벨이 차원문을 타고 플레이어 바로 앞(거리 distance)으로 넘어온다.
        public IEnumerator IntroTeleportInFrontOf(Transform player, float distance)
        {
            Rect bounds = GameBootstrap.CurrentMapBounds;
            float side = transform.position.x >= player.position.x ? 1f : -1f;
            float x = Mathf.Clamp(player.position.x + side * distance, bounds.xMin + 1.5f, bounds.xMax - 1.5f);
            // 순간이동하는 동안 Update가 바라보는 방향을 바꾸지 않게 시전 중으로 둔다.
            isCasting = true;
            isTeleporting = true;
            yield return PortalHopTo(new Vector3(x, transform.position.y, transform.position.z), keepAirborne: false);
            isTeleporting = false;
            isCasting = false;
            spriteRenderer.flipX = player.position.x < transform.position.x;
        }

        // 차원문 순간이동: 손을 뻗어 연 붉은 차원문에 빨려 들고(PortalEnter 6프레임) → 남은 차원문이 오그라들어 사라진다(붕괴 4프레임).
        // 잠깐 뒤 플레이어 옆(앞이나 뒤, 맵 안쪽)에 차원문이 거꾸로 열리고 → 그 안에서 걸어 나온다(PortalEnter를 거꾸로).
        // 사라져 있는 동안은 몸통 판정과 체력바를 끄고 맞지 않는다.
        private IEnumerator TeleportRoutine()
        {
            isCasting = true;
            isTeleporting = true;
            teleportTimer = Cooldown(teleportCooldown);
            var bodyCollider = GetComponent<Collider2D>();
            float clipScale = PhaseTwoStarted ? portalClipScalePhaseTwo : portalClipScalePhaseOne;
            SetHealthBarVisible(false);
            transform.localScale = new Vector3(clipScale, clipScale, 1f);

            FacePlayer();
            yield return PlayPortalClip(PortalEnterClip);

            // 사라진다: 몸은 숨기고 그 자리 차원문이 오그라든다.
            SetVisible(false);
            if (bodyCollider != null) bodyCollider.enabled = false;
            body.bodyType = RigidbodyType2D.Kinematic;
            body.linearVelocity = Vector2.zero;
            StartCoroutine(PlayPortalCollapse(PortalCenter(), reverse: false));
            yield return new WaitForSeconds(teleportCollapseDuration + teleportGap);

            // 플레이어 옆 맵 안쪽으로 옮기고, 그곳 차원문이 열린다.
            if (target != null && !monster.IsDead)
            {
                transform.position = new Vector3(PickTeleportX(), transform.position.y, transform.position.z);
                // 도착한 자리에서 플레이어 쪽을 보고 차원문을 연다(나오기 직전에 한 번 더 확인한다).
                FacePlayer();
            }
            StartCoroutine(PlayPortalCollapse(PortalCenter(), reverse: true));
            yield return new WaitForSeconds(teleportCollapseDuration);

            // 차원문 안에서 걸어 나온다. 차원문이 열리는 사이 플레이어가 반대편으로 옮겨 갔으면 그쪽을 보고 나온다.
            SetVisible(true);
            SetHealthBarVisible(false);
            FacePlayer();
            yield return PlayPortalClip(PortalExitClip);
            transform.localScale = Vector3.one;
            SetHealthBarVisible(true);

            if (bodyCollider != null) bodyCollider.enabled = true;
            body.bodyType = RigidbodyType2D.Dynamic;
            isTeleporting = false;
            EndPattern();
        }

        // 플레이어 앞/뒤 중 맵 안에 들어가는 쪽, 둘 다 되면 무작위. 맵 끝에 몰려 있으면 들어가는 만큼만 붙는다.
        private float PickTeleportX()
        {
            Rect bounds = GameBootstrap.CurrentMapBounds;
            float minX = bounds.xMin + 1.5f, maxX = bounds.xMax - 1.5f;
            float px = target.transform.position.x;
            float side = Random.value < 0.5f ? -1f : 1f;
            float x = px + side * teleportNearDistance;
            if (x < minX || x > maxX) x = px - side * teleportNearDistance;
            return Mathf.Clamp(x, minX, maxX);
        }

        // 차원문 그림(PortalEnter)은 다른 모션과 달리 루나벨이 왼쪽을 보고 그려져 있어서, 그대로 틀면 순간이동하는 순간
        // 몸이 홱 돌아섰다. 차원문 모션을 트는 동안만 좌우를 뒤집어 대기 때와 같은 방향을 보게 하고, 끝나면 되돌린다.
        // 2페이즈에서는 2페이즈 전용 그림으로 바꿔 튼다. 1·2페이즈 차원문 그림 모두 대기와 반대쪽을 보고 그려져 있어서
        // 트는 동안만 좌우를 뒤집는다.
        private IEnumerator PlayPortalClip(string clipName, float durationOverride = -1f)
        {
            bool phaseTwo = UsePhaseTwoPortal;
            string clip = !phaseTwo ? clipName : clipName == PortalExitClip ? PortalExitClipPhaseTwo : PortalEnterClipPhaseTwo;
            float duration = durationOverride > 0f ? durationOverride : phaseTwo ? teleportEnterDurationPhaseTwo : teleportEnterDuration;
            bool facingLeft = spriteRenderer.flipX;
            spriteRenderer.flipX = !facingLeft;
            attackAnimator.PlayClip(clip, duration);
            SfxPlayer.TryPlay(SfxPlayer.LunabelTeleport, 0.8f);
            yield return new WaitForSeconds(duration);
            spriteRenderer.flipX = facingLeft;
        }

        // 순간이동은 들어갈 때와 나올 때 모두 그 순간 플레이어가 있는 쪽을 본다.
        private void FacePlayer()
        {
            if (target != null) spriteRenderer.flipX = target.transform.position.x < transform.position.x;
        }

        private bool UsePhaseTwoPortal => PhaseTwoStarted && attackAnimator != null && attackAnimator.HasClip(PortalEnterClipPhaseTwo);

        private Vector2 PortalCenter()
        {
            float facing = spriteRenderer.flipX ? -1f : 1f;
            Vector2 offset = UsePhaseTwoPortal ? portalCenterOffsetPhaseTwo : portalCenterOffset;
            return (Vector2)transform.position + new Vector2(facing * offset.x, offset.y) * transform.localScale.y;
        }

        private void SetVisible(bool visible)
        {
            spriteRenderer.enabled = visible;
            SetHealthBarVisible(visible);
        }

        private void SetHealthBarVisible(bool visible)
        {
            foreach (Transform child in transform)
            {
                if (child.name.StartsWith("HealthBar")) child.gameObject.SetActive(visible);
            }
        }

        // 붕괴하는 차원문(4프레임, 점점 오그라든다). reverse면 거꾸로 — 빛점에서 차원문이 활짝 열린다.
        private IEnumerator PlayPortalCollapse(Vector2 center, bool reverse)
        {
            bool phaseTwo = UsePhaseTwoPortal;
            if (phaseTwo && !portalCollapsePhaseTwo) yield break;
            var frames = LoadSorted(phaseTwo ? PortalCollapsePhaseTwoPath : PortalCollapsePath);
            if (frames.Length == 0) yield break;
            if (reverse) System.Array.Reverse(frames);
            var go = new GameObject("LunabelPortal");
            go.transform.position = center;
            float size = (phaseTwo ? portalEffectScalePhaseTwo : portalEffectScale) * transform.localScale.y;
            // 2페이즈 소용돌이는 화면에 그려진 빨려 든 마지막 장과 같은 쪽으로 뒤집는다(차원문 그림은 바라보는 방향과
            // 반대로 뒤집어 틀므로 !flipX). 소용돌이 모양이 그대로 이어진다.
            bool flip = phaseTwo && !spriteRenderer.flipX;
            go.transform.localScale = new Vector3(size, phaseTwo ? size : size * portalEffectSquash, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = spriteRenderer.sortingOrder + 1;
            renderer.flipX = flip;
            patternEffects.Add(go);
            float frameTime = teleportCollapseDuration / frames.Length;
            foreach (var frame in frames)
            {
                if (go == null) yield break;
                renderer.sprite = frame;
                yield return new WaitForSeconds(frameTime);
            }
            patternEffects.Remove(go);
            if (go != null) Destroy(go);
        }

        // 바닥(bottomCenter)부터 위로 width x height 상자 안에 플레이어가 있으면 피해를 준다. 맞혔으면 true.
        // hitReaction이 false면 맞아도 넉백/피격 무적이 없다(짧은 간격으로 연타하는 공격용).
        private bool HitPlayerInBox(Vector2 bottomCenter, float width, float height, float damageMultiplier, bool hitReaction = true)
        {
            if (target == null || target.IsDead) return false;
            Vector2 feet = target.transform.position;
            if (Mathf.Abs(feet.x - bottomCenter.x) > width * 0.5f) return false;
            if (feet.y > bottomCenter.y + height || feet.y + 1.5f < bottomCenter.y) return false;
            target.TakeDamage(CombatMath.IncomingDamage(monster.Attack * damageMultiplier, target.Stats.defense), bottomCenter, hitReaction);
            return true;
        }

        private IEnumerator FadeAndDestroy(GameObject go, SpriteRenderer renderer, float duration)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (go == null) yield break;
                renderer.color = new Color(1f, 1f, 1f, 1f - t / duration);
                yield return null;
            }
            patternEffects.Remove(go);
            if (go != null) Destroy(go);
        }

        private void LateUpdate()
        {
            UpdateOpeningFocus();
        }

        private void FixedUpdate()
        {
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        }

        // 필드 변신: 시전 중이던 피의 손을 끊고, 변신 전 대사 → 차원문을 타고 맵 가운데 위 공중으로 올라가 →
        // 공중에서 변신 모션을 한 번 재생한 뒤 2페이즈로 들어가고, 그 자리에서 곧바로 거대한 구체를 모아 던진다.
        // 변신하는 동안에도 1페이즈의 SurviveLethalHit가 켜져 있어 체력 1 아래로는 떨어지지 않는다.
        private IEnumerator TransformRoutine()
        {
            isTransforming = true;
            SfxPlayer.TryPlay(SfxPlayer.LunabelTransform);
            if (castRoutine != null) StopCoroutine(castRoutine);
            castRoutine = null;
            isCasting = false;
            if (specialOrb != null) Destroy(specialOrb);
            if (attackAnimator != null) attackAnimator.Stop();

            // 변신 전 대사: 조작을 잠깐 막고 대사를 주고받은 뒤 변신한다.
            var playerMovement = target != null ? target.GetComponent<CharacterMovement2D>() : null;
            if (PhaseTwoTalk != null)
            {
                if (playerMovement != null) playerMovement.SetCutsceneLocked(true);
                yield return PhaseTwoTalk();
            }

            // 차원문을 타고 맵 가운데 위 공중으로 올라간다. 카메라를 넓혀 공중의 루나벨과 플레이어가 한 화면에 들어오게 하고
            // (개막 패턴이 끝나면 되돌린다), 그 자리에서 변신한다.
            float groundY = GroundY();
            float floorPosY = transform.position.y;
            float centerX = GameBootstrap.CurrentMapBounds.center.x;
            bool airborne = attackAnimator != null && target != null;
            if (airborne)
            {
                yield return PortalHopTo(new Vector3(centerX, floorPosY + openingAirHeight, transform.position.z), keepAirborne: true);
                BeginOpeningCamera();
            }

            // 각성하는 순간 2페이즈 곡으로 바꾼다(곡 파일이 없으면 1페이즈 곡을 끊지 않고 그대로 둔다).
            BgmPlayer.Play(PhaseTwoBgmPath, 0f, restartIfPlaying: false, fallbackPath: PhaseOneBgmPath);

            Sprite[] transformFrames = LoadSorted(PhaseTwoPath);
            if (attackAnimator != null && attackAnimator.HasClip(PhaseTwoClip) && transformFrames.Length >= 2)
            {
                yield return PlayTransformSequence(transformFrames, airborne);
                yield return new WaitForSeconds(transformHold);
            }
            RestoreTransformPose();

            // 2페이즈 대기 모션이 없으면 변신 마지막 프레임(뿔과 날개가 돋은 모습)으로 서 있는다.
            Sprite[] phaseTwoIdle = LoadSorted(PhaseTwoIdlePath);
            if (phaseTwoIdle.Length == 0 && transformFrames.Length > 0) phaseTwoIdle = new[] { transformFrames[transformFrames.Length - 1] };
            if (attackAnimator != null) attackAnimator.Stop();
            EnterPhaseTwo(phaseTwoIdle);
            if (playerMovement != null) playerMovement.SetCutsceneLocked(false);

            // 변신하자마자 공중에서 거대한 구체를 모아 맵 가운데로 던져 거대한 핏기둥을 터뜨린다(조작은 풀려 있어 피할 수 있다).
            if (airborne) yield return PhaseTwoOpeningRoutine(groundY, floorPosY, centerX);
            castTimer = castCooldown * phaseTwoCooldownScale * 0.5f;
            trackFacing = false;
            isTransforming = false;
        }

        // 변신 18장(웅크림 6 → 각성 6 → 펼침 6). 이웃한 두 장을 겹쳐 그려(크로스페이드) 끊기지 않게 넘기고,
        // 장면마다 빠르기를 다르게 한다: 웅크림은 천천히, 뿔·날개가 돋는 각성은 조금 더 천천히, 펼침은 빠르게.
        // 웅크려 들면 핏빛 고치가 몸을 감싸 돌고(1페이즈 후광이 사라지는 순간을 가린다), 날개가 활짝 펼쳐지는 순간
        // 각성 폭발이 터지며 핏빛 충격파와 화면 흔들림이 온다.
        private const float TransformCurlStep = 0.2f;      // 웅크림 한 장
        private const float TransformSwapStep = 0.3f;      // 시트가 바뀌는 사이(고치가 감싼 채)
        private const float TransformAwakenStep = 0.24f;   // 각성 한 장
        private const float TransformRiseStep = 0.16f;     // 펼침 한 장
        public const string TransformCocoonPath = "Art/Effects/LunabelTransformCocoon";
        public const string TransformBurstPath = "Art/Effects/LunabelTransformBurst";

        // 각성(변신)과 2페이즈 개막(구체 모으기·던지기·응시) 동안 켜 둔다: 시전 중이어도 플레이어 쪽으로 얼굴을 돌린다.
        // 차원문을 타는 동안(PlayPortalClip이 그림 방향을 잠깐 뒤집는다)에는 끈다.
        private bool trackFacing;

        // 변신 그림(18장)은 각성 뒤 모습이 2페이즈 시트들(필살기·모으기·대기)보다 얼굴·몸통이 약 1.13배 크게 그려졌고,
        // 발이 바닥에 붙어 있어(다른 2페이즈 그림은 약 0.27유닛 떠 있다) 모으기로 넘어갈 때 몸이 줄며 위로 튀었다(2026-12-05).
        // 고치가 몸을 감싼 동안(각성 장면) 몰래 0.88배로 줄이며 띄워 두고, 변신이 끝나 2페이즈 그림으로 바꿀 때 되돌린다.
        private const float TransformEndScale = 0.88f;
        private const float TransformEndLift = 0.25f;
        private float transformLift;

        private void SetTransformPose(float k, bool airborne)
        {
            float scale = Mathf.Lerp(1f, TransformEndScale, k);
            transform.localScale = new Vector3(scale, scale, 1f);
            float lift = airborne ? TransformEndLift * k : 0f;
            transform.position += Vector3.up * (lift - transformLift);
            transformLift = lift;
        }

        private void RestoreTransformPose()
        {
            if (transformLift == 0f && transform.localScale == Vector3.one) return;
            transform.position -= Vector3.up * transformLift;
            transformLift = 0f;
            transform.localScale = Vector3.one;
        }

        private IEnumerator PlayTransformSequence(Sprite[] frames, bool airborne)
        {
            // 변신(각성) 내내 플레이어가 있는 쪽을 바라본다(겹쳐 그리는 다음 장도 같은 방향으로).
            trackFacing = true;
            FacePlayer();
            int last = frames.Length - 1;
            // 장 사이 간격(17칸): 0~4 웅크림, 5 시트 교체, 6~10 각성, 11 시트 교체, 12~16 펼침. 장 수가 다르면 고르게 나눈다.
            var steps = new float[last];
            for (int i = 0; i < last; i++)
            {
                if (frames.Length != 18) { steps[i] = 3f / last; continue; }
                steps[i] = i < 5 ? TransformCurlStep : i == 5 || i == 11 ? TransformSwapStep : i < 11 ? TransformAwakenStep : TransformRiseStep;
            }
            float total = 0f;
            foreach (float s in steps) total += s;

            // 걷기/대기 애니메이터가 끼어들지 않게 변신 클립을 틀어 두고, 그림은 매 프레임 직접 고른다(애니메이터보다 늦게 돌아 덮어쓴다).
            attackAnimator.PlayClip(PhaseTwoClip, total + 0.5f);
            var blendGO = new GameObject("TransformBlend");
            blendGO.transform.SetParent(spriteRenderer.transform, false);
            var blend = blendGO.AddComponent<SpriteRenderer>();
            blend.sharedMaterial = spriteRenderer.sharedMaterial;
            blend.sortingOrder = spriteRenderer.sortingOrder + 1;
            blend.flipX = spriteRenderer.flipX;

            FlipbookSpriteEffect cocoon = null;
            SpriteRenderer cocoonRenderer = null;
            float cocoonAlpha = 0f;
            bool burst = false;
            float elapsed = 0f;
            while (elapsed < total && !monster.IsDead)
            {
                // 지난 시간 → 몇 번째 장 사이인지
                float acc = 0f; int index = 0; float frac = 0f;
                for (int i = 0; i < last; i++)
                {
                    if (elapsed < acc + steps[i]) { index = i; frac = (elapsed - acc) / steps[i]; break; }
                    acc += steps[i];
                    index = i; frac = 1f;
                }
                float position = index + frac;
                if (frames.Length == 18) SetTransformPose(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 11f, position)), airborne);
                FacePlayer();
                blend.flipX = spriteRenderer.flipX;
                spriteRenderer.sprite = frames[index];
                blend.sprite = frames[Mathf.Min(last, index + 1)];
                blend.color = new Color(1f, 1f, 1f, frac);

                // 핏빛 고치: 웅크리기 시작하면 감싸 돌고, 일어서기 시작하면 걷힌다.
                bool wantCocoon = position >= 3.2f && position < 12.6f;
                if (wantCocoon && cocoon == null)
                {
                    cocoon = FlipbookSpriteEffect.Create("LunabelTransformCocoon", TransformCocoonPath,
                        (Vector2)transform.position + Vector2.up * 1.1f, 0.07f, loop: true, sortingOrder: spriteRenderer.sortingOrder + 2);
                    cocoonRenderer = cocoon != null ? cocoon.GetComponent<SpriteRenderer>() : null;
                    patternEffects.Add(cocoon != null ? cocoon.gameObject : null);
                }
                cocoonAlpha = Mathf.MoveTowards(cocoonAlpha, wantCocoon ? 0.9f : 0f, Time.deltaTime * (wantCocoon ? 2.5f : 3f));
                if (cocoonRenderer != null)
                {
                    cocoonRenderer.color = new Color(1f, 1f, 1f, cocoonAlpha);
                    cocoon.transform.position = (Vector2)transform.position + Vector2.up * 1.1f;
                }

                // 날개가 활짝 펼쳐지는 순간: 각성 폭발 + 핏빛 충격파 + 화면 흔들림.
                if (!burst && position >= 14.4f)
                {
                    burst = true;
                    var fx = FlipbookSpriteEffect.Create("LunabelTransformBurst", TransformBurstPath,
                        (Vector2)transform.position + Vector2.up * 1.5f, 0.06f, loop: false, sortingOrder: spriteRenderer.sortingOrder + 3);
                    if (fx != null) patternEffects.Add(fx.gameObject);
                    if (airborne) AwakeningShockwave();
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            spriteRenderer.sprite = frames[last];
            Destroy(blendGO);
            if (cocoon != null) Destroy(cocoon.gameObject);
            if (!burst && airborne) AwakeningShockwave();
        }

        // 2페이즈 전투 중 간간히 다시 쓰는 개막 패턴: 차원문을 타고 맵 가운데 위 공중으로 올라가 → 거대한 에너지 구체를 모으며
        // 플레이어를 빨아들이고 → 내리꽂아 거대한 핏기둥 → 차원문을 타고 내려온다. 변신 직후와 달리 웃음 대사는 없다.
        private bool inGiantOrb;
        // 바닥 높이. 거대한 구체 패턴 중에는 루나벨이 공중에 떠 있어 GroundY()가 바닥을 가리키지 않으므로, 처음 자리에서 재 둔다.
        private float groundLevel;

        private void Start()
        {
            groundLevel = GroundY();
        }

        private IEnumerator GiantOrbRoutine()
        {
            isCasting = true;
            inGiantOrb = true;
            giantOrbTimer = giantOrbCooldown;
            float groundY = GroundY();
            float floorPosY = transform.position.y;
            float centerX = GameBootstrap.CurrentMapBounds.center.x;

            yield return PortalHopTo(new Vector3(centerX, floorPosY + openingAirHeight, transform.position.z), keepAirborne: true);
            if (!monster.IsDead)
            {
                BeginOpeningCamera();
                yield return PhaseTwoOpeningRoutine(groundY, floorPosY, centerX, laugh: false);
            }
            inGiantOrb = false;
            EndPattern();
        }

        // 피의 폭풍(2페이즈): 다른 공격과 상관없이 bloodStormInterval(±jitter)마다 맵 안 아무 곳에서나 피의 회오리가 솟아
        // 무작위 방향으로 밀려간다. 플레이어 바로 위에서는 솟지 않아 솟는 동안(맞지 않는 0.4초) 보고 피할 수 있다.
        // 변신 중이나 거대한 구체 패턴 중에는 쉰다(빨아들이는 힘과 겹치면 피할 길이 없다).
        private void UpdateBloodStorm()
        {
            if (!PhaseTwoStarted || isTransforming || inGiantOrb) return;
            bloodStormTimer -= Time.deltaTime;
            if (bloodStormTimer > 0f) return;
            bloodStormTimer = bloodStormInterval + Random.Range(-bloodStormIntervalJitter, bloodStormIntervalJitter);

            Rect bounds = GameBootstrap.CurrentMapBounds;
            float minX = bounds.xMin + 1f, maxX = bounds.xMax - 1f;
            if (maxX <= minX) return;
            float playerX = target.transform.position.x;
            float x = Random.Range(minX, maxX);
            for (int i = 0; i < 6 && Mathf.Abs(x - playerX) < bloodStormPlayerClearance; i++) x = Random.Range(minX, maxX);
            if (Mathf.Abs(x - playerX) < bloodStormPlayerClearance) return;

            float direction = Random.value < 0.5f ? -1f : 1f;
            var whirl = SandWhirlwind.Spawn(new Vector2(x, groundLevel), direction, monster.Attack, bloodStormDamageMultiplier,
                bloodStormSpeed, bloodStormLifetime, bloodStormHitInterval, vortexHitWidth, vortexHeight, vortexHeight,
                BloodVortexPath, hitReaction: false);
            // 루나벨이 쓰러지면 남은 회오리도 함께 걷히도록 패턴 이펙트로 묶어 둔다.
            patternEffects.RemoveAll(e => e == null);
            if (whirl != null) patternEffects.Add(whirl.gameObject);
        }

        private void AwakeningShockwave()
        {
            var cam = Camera.main;
            var cameraFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            if (cameraFollow != null) cameraFollow.Shake(awakeningShakeDuration, awakeningShakeMagnitude);
            ShockwaveBurst.Play(this, spriteRenderer.bounds.center, transform.parent, new ShockwaveBurst.Settings
            {
                rings = 5,
                interval = 0.13f,
                duration = 0.8f,
                maxSize = awakeningShockwaveSize,
                squash = 0.85f,
                ringColor = new Color(1f, 0.25f, 0.3f, 0.9f),
                flashColor = new Color(1f, 0.2f, 0.25f, 0.4f),
                flashDuration = 0.4f,
                sortingOrder = 55,
            });
        }

        // 2페이즈 개막(TransformRoutine이 공중으로 올라가 변신한 직후 부른다): 하늘로 손을 뻗고(Special) 머리 위로 거대한
        // 핏빛 에너지 구체를 모은다(Charge). 모으는 동안 플레이어를 맵 가운데로 점점 세게 빨아들인다(대시를 계속 써야 겨우 빠져나간다).
        // 다 모으면 구체를 바로 아래로 내리꽂고(Throw), 맵 가운데 바닥이 들끓은 뒤 화면을 메우는 거대한 피의 기둥이 솟아
        // 회오리친다 — 기둥 안에 있으면 0.125초마다 연타로 맞는다. 기둥이 걷히면 다시 차원문을 타고 플레이어 근처 땅으로 내려온다.
        // groundY/floorPosY는 올라가기 전 땅 높이(발판 아래 바닥)와 발 위치, centerX는 맵 가운데.
        // laugh: 변신 직후 첫 개막에서만 광기 어린 웃음 대사를 띄운다(전투 중 다시 쓸 때는 대사 없이).
        private IEnumerator PhaseTwoOpeningRoutine(float groundY, float floorPosY, float centerX, bool laugh = true)
        {
            if (monster.IsDead) { EndOpeningCamera(); yield break; }

            // 손 뻗기·모으기·던지기·응시 내내 플레이어가 있는 쪽을 바라본다(구체는 늘 맵 가운데로 떨어진다).
            trackFacing = true;
            FacePlayer();
            pullActive = true;
            StartCoroutine(PullPlayerRoutine(centerX));

            attackAnimator.PlayClip(SpecialClip, specialRaiseDuration);
            yield return new WaitForSeconds(specialRaiseDuration);

            attackAnimator.PlayClipLoop(ChargeClip, specialChargeCycle);
            SfxPlayer.TryPlay(SfxPlayer.LunabelOrbCharge);
            // 피를 모으기 시작하면 화면 가운데에 광기 어린 웃음이 떠오른다. 웃음이 사라질 때까지 구체를 키운 뒤 던진다.
            bool laughDone = !laugh || ChargeLaugh == null;
            if (!laughDone) StartCoroutine(RunThen(ChargeLaugh(), () => laughDone = true));
            // 머리 위에서 진홍빛 에너지 구체(6프레임 반복)가 점점 커진다. 그림이 없으면 예전 핏빛 구체 한 장을 쓴다.
            var orbFrames = LoadSorted(GiantOrbPath);
            bool animatedOrb = orbFrames.Length > 0;
            if (!animatedOrb)
            {
                var fallback = Resources.Load<Sprite>(BloodOrbPath + "/orb_1");
                if (fallback != null) orbFrames = new[] { fallback };
            }
            SpriteRenderer orbRenderer = null;
            if (orbFrames.Length > 0)
            {
                specialOrb = new GameObject("LunabelGiantOrb");
                orbRenderer = specialOrb.AddComponent<SpriteRenderer>();
                orbRenderer.sprite = orbFrames[0];
                orbRenderer.sortingOrder = spriteRenderer.sortingOrder + 1;
            }
            var cam = Camera.main;
            var cameraFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            if (cameraFollow != null) cameraFollow.Shake(openingChargeDuration, 0.08f);
            float orbAge = 0f;
            for (float t = 0f; t < openingChargeDuration || !laughDone; t += Time.deltaTime)
            {
                if (monster.IsDead) { StopOpeningPull(); EndOpeningCamera(); yield break; }
                orbAge += Time.deltaTime;
                if (specialOrb != null)
                {
                    float grow = Mathf.SmoothStep(0.15f, 1f, Mathf.Min(1f, t / openingChargeDuration));
                    float pulse = 1f + 0.08f * Mathf.Sin(t * 16f);
                    float scale = openingOrbScale * grow * pulse;
                    specialOrb.transform.localScale = Vector3.one * scale;
                    orbRenderer.sprite = orbFrames[(int)(orbAge / openingOrbFrameTime) % orbFrames.Length];
                    Bounds bounds = spriteRenderer.bounds;
                    // 새 구체는 가운데가 기준점이라 구슬 아래끝이 머리 위에 닿게 반지름만큼 띄운다(예전 구체는 아래 가운데 기준).
                    float lift = animatedOrb ? GiantOrbCoreRadius * scale : 0f;
                    specialOrb.transform.position = new Vector2(bounds.center.x, bounds.max.y + lift);
                }
                yield return null;
            }

            // 던진 자세 그대로 공중에 멈춰 서서 구체가 터지는 모습을 내려다본다.
            attackAnimator.PlayClipAndHold(ThrowClip, specialThrowDuration);
            yield return new WaitForSeconds(specialThrowDuration * specialReleaseTiming);
            SfxPlayer.TryPlay(SfxPlayer.LunabelOrbThrow);

            Vector2 center = new Vector2(centerX, groundY);
            if (specialOrb != null)
            {
                // 새 구체는 가운데가 기준점이라 아래끝이 바닥에 닿도록 반지름만큼 위에 멈춘다.
                Vector2 landing = center + Vector2.up * (animatedOrb ? GiantOrbCoreRadius * openingOrbScale : 0f);
                yield return DropGiantOrb(orbRenderer, orbFrames, orbAge, landing);
                if (monster.IsDead) { StopOpeningPull(); EndOpeningCamera(); yield break; }
            }

            var flash = CreateOpeningFlash();
            yield return CoverWithFlash(flash, orbRenderer, orbFrames, orbAge);
            if (specialOrb != null) Destroy(specialOrb);
            specialOrb = null;
            if (monster.IsDead) { StopOpeningPull(); EndOpeningCamera(); yield break; }

            // 터진다: 빛이 걷히며 핏빛 충격파가 퍼지고 맵 가운데에서 거대한 기둥이 솟는다(화면 흔들림은 기둥이 건다).
            if (flash != null) StartCoroutine(FadeAndDestroy(flash.gameObject, flash, openingFlashRelease));
            ShockwaveBurst.Play(this, center, transform.parent, new ShockwaveBurst.Settings
            {
                rings = 5,
                interval = 0.09f,
                duration = 0.7f,
                maxSize = 16f,
                squash = 0.7f,
                ringColor = new Color(1f, 0.25f, 0.3f, 0.9f),
                sortingOrder = 55,
            });
            yield return GiantBloodPillar(center);
            StopOpeningPull();
            // laugh는 변신 직후의 개막일 때만 켜져 있다(전투 중 반복할 때는 응시가 끼어들지 않는다).
            if (laugh && OpeningGaze != null && !monster.IsDead && target != null && !target.IsDead) yield return OpeningGaze();
            attackAnimator.Stop();
            if (monster.IsDead || target == null) { EndOpeningCamera(); yield break; }

            trackFacing = false;
            yield return PortalHopTo(new Vector3(PickTeleportX(), floorPosY, transform.position.z), keepAirborne: false);
            EndOpeningCamera();
        }

        // 모을 때와 같은 모습(6프레임 반복, 맥동) 그대로 빠르게 가속하며 곧장 내리꽂힌다.
        private IEnumerator DropGiantOrb(SpriteRenderer orbRenderer, Sprite[] orbFrames, float orbAge, Vector2 landing)
        {
            Vector2 from = specialOrb.transform.position;
            for (float t = 0f; t < openingOrbDropTime; t += Time.deltaTime)
            {
                if (monster.IsDead || specialOrb == null) yield break;

                float progress = t / openingOrbDropTime;
                float pulse = 1f + 0.08f * Mathf.Sin(t * 16f);
                orbRenderer.sprite = orbFrames[(int)((orbAge + t) / openingOrbFrameTime) % orbFrames.Length];
                specialOrb.transform.position = Vector2.Lerp(from, landing, progress * progress); // 처음부터 속도가 붙은 채 가속
                specialOrb.transform.localScale = Vector3.one * (openingOrbScale * pulse);
                yield return null;
            }
            specialOrb.transform.position = landing;
        }

        // 카메라 앞을 통째로 덮는 눈부신 빛. 구체보다 앞에 그려서 빛이 다 차면 구체도 보이지 않는다.
        private SpriteRenderer CreateOpeningFlash()
        {
            var cam = Camera.main;
            if (cam == null) return null;

            var go = new GameObject("LunabelOpeningFlash");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 1f);
            Vector2 pixel = UISprites.WhitePixel.bounds.size;
            go.transform.localScale = new Vector3(60f / pixel.x, 60f / pixel.y, 1f);
            var flash = go.AddComponent<SpriteRenderer>();
            flash.sprite = UISprites.WhitePixel;
            flash.color = new Color(1f, 0.97f, 0.92f, 0f);
            flash.sortingOrder = 60;
            patternEffects.Add(go);
            return flash;
        }

        // 구체가 부풀어 오르는 동안 빛이 점점 빠르게 차올라 화면을 덮고, 잠깐 그대로 멈춘다.
        private IEnumerator CoverWithFlash(SpriteRenderer flash, SpriteRenderer orbRenderer, Sprite[] orbFrames, float orbAge)
        {
            float total = openingFlashRise + openingFlashHold;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                if (monster.IsDead) yield break;

                float rise = Mathf.Clamp01(t / openingFlashRise);
                if (flash != null)
                {
                    var color = flash.color;
                    color.a = rise * rise;
                    flash.color = color;
                }
                if (specialOrb != null)
                {
                    float pulse = 1f + 0.12f * rise * Mathf.Sin(t * 40f);
                    specialOrb.transform.localScale = Vector3.one * (openingOrbScale * Mathf.Lerp(1f, openingFlashSwell, rise) * pulse);
                    orbRenderer.sprite = orbFrames[(int)((orbAge + t) / openingOrbFrameTime) % orbFrames.Length];
                }
                yield return null;
            }
        }

        private static IEnumerator RunThen(IEnumerator routine, System.Action done)
        {
            yield return routine;
            done();
        }

        private Transform openingFocus;
        private CameraFollow openingCamera;

        private void BeginOpeningCamera()
        {
            var cam = Camera.main;
            openingCamera = cam != null ? cam.GetComponent<CameraFollow>() : null;
            if (openingCamera == null || target == null) return;
            openingFocus = new GameObject("LunabelOpeningFocus").transform;
            UpdateOpeningFocus();
            openingCamera.SetTarget(openingFocus, 0.5f);
            openingCamera.ZoomTo(openingCameraSize, 0.8f);
        }

        // 두 사람 사이 가로 한가운데, 높이는 플레이어 발(바닥 기준을 그대로 두어야 카메라가 땅 밑을 비추지 않는다).
        private void UpdateOpeningFocus()
        {
            if (openingFocus == null || target == null) return;
            openingFocus.position = new Vector3((target.transform.position.x + transform.position.x) * 0.5f, target.transform.position.y, 0f);
        }

        private void EndOpeningCamera()
        {
            trackFacing = false;
            if (openingCamera != null)
            {
                if (target != null) openingCamera.SetTarget(target.transform, 0.5f);
                openingCamera.ResetZoom(0.8f);
                StartCoroutine(ResetCameraSmoothTimeLater(openingCamera));
            }
            if (openingFocus != null) Destroy(openingFocus.gameObject);
            openingFocus = null;
            openingCamera = null;
        }

        private static IEnumerator ResetCameraSmoothTimeLater(CameraFollow cameraFollow)
        {
            yield return new WaitForSeconds(1f);
            if (cameraFollow != null) cameraFollow.ResetSmoothTime();
        }

        // 차원문을 타고 destination(발 위치)으로 옮긴다: 빨려 듦 → 차원문이 오그라듦 → 도착지에 차원문이 열림 → 걸어 나옴.
        // keepAirborne이면 도착한 뒤에도 중력 없이 그 자리(공중)에 떠 있다.
        private IEnumerator PortalHopTo(Vector3 destination, bool keepAirborne)
        {
            var bodyCollider = GetComponent<Collider2D>();
            SetHealthBarVisible(false);
            FacePlayer();
            if (attackAnimator.HasClip(PortalEnterClip)) yield return PlayPortalClip(PortalEnterClip);

            SetVisible(false);
            if (bodyCollider != null) bodyCollider.enabled = false;
            body.bodyType = RigidbodyType2D.Kinematic;
            body.linearVelocity = Vector2.zero;
            StartCoroutine(PlayPortalCollapse(PortalCenter(), reverse: false));
            yield return new WaitForSeconds(teleportCollapseDuration + teleportGap);

            transform.position = destination;
            FacePlayer();
            StartCoroutine(PlayPortalCollapse(PortalCenter(), reverse: true));
            yield return new WaitForSeconds(teleportCollapseDuration);

            SetVisible(true);
            SetHealthBarVisible(false);
            FacePlayer();
            if (attackAnimator.HasClip(PortalExitClip)) yield return PlayPortalClip(PortalExitClip);
            SetHealthBarVisible(true);
            if (bodyCollider != null) bodyCollider.enabled = true;
            if (!keepAirborne) body.bodyType = RigidbodyType2D.Dynamic;
        }

        private bool pullActive;

        // 맵 가운데(centerX)로 플레이어를 끌어당긴다. 처음엔 약하다가 pullRampTime 동안 pullMaxSpeed까지 세진다.
        private IEnumerator PullPlayerRoutine(float centerX)
        {
            var movement = target != null ? target.GetComponent<CharacterMovement2D>() : null;
            if (movement == null) yield break;
            for (float t = 0f; pullActive && !monster.IsDead && !target.IsDead; t += Time.deltaTime)
            {
                float strength = Mathf.Lerp(pullStartSpeed, pullMaxSpeed, t / pullRampTime);
                float dx = centerX - target.transform.position.x;
                movement.ExternalPullX = Mathf.Abs(dx) < 0.15f ? 0f : Mathf.Sign(dx) * strength;
                yield return null;
            }
            movement.ExternalPullX = 0f;
        }

        private void StopOpeningPull()
        {
            pullActive = false;
            var movement = target != null ? target.GetComponent<CharacterMovement2D>() : null;
            if (movement != null) movement.ExternalPullX = 0f;
        }

        private IEnumerator GiantBloodPillar(Vector2 bottomCenter)
        {
            var rise = LoadSorted(GiantPillarRisePath);
            var tornado = LoadSorted(GiantPillarLoopPath);
            if (rise.Length == 0) yield break;
            var loop = tornado.Length > 0 ? tornado : new[] { rise[rise.Length - 1] };

            // 솟구치기 4장 → 일렁이는 회오리 4장(반복).
            const float riseFrameTime = 0.09f, loopFrameTime = 0.08f;
            float riseTime = rise.Length * riseFrameTime;
            float total = riseTime + openingTornadoTime;
            var cam = Camera.main;
            var cameraFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            if (cameraFollow != null) cameraFollow.Shake(total, openingExplosionShake);

            // 기둥이 터지는 순간 모래룡 포효처럼 핏빛 충격파 고리가 연달아 퍼지고 화면이 붉게 번쩍인다.
            ShockwaveBurst.Play(this, bottomCenter + Vector2.up * pillarShockwaveLift, transform.parent, new ShockwaveBurst.Settings
            {
                rings = 4,
                interval = 0.14f,
                duration = 0.75f,
                maxSize = pillarShockwaveSize,
                squash = 0.8f,
                ringColor = new Color(1f, 0.25f, 0.3f, 0.9f),
                flashColor = new Color(1f, 0.2f, 0.25f, 0.45f),
                flashDuration = 0.35f,
                sortingOrder = 55,
            });

            var go = new GameObject("LunabelGiantPillar");
            go.transform.position = bottomCenter;
            go.transform.localScale = new Vector3(openingPillarScale, openingPillarScale, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 5;
            patternEffects.Add(go);
            float hitHeight = rise[rise.Length - 1].bounds.size.y * openingPillarScale;
            renderer.sprite = rise[0];

            // 솟구치는 동안과 회오리치는 동안 내내, 기둥 안에 있으면 openingHitInterval마다 연타(넉백/피격 무적 없이)로 맞는다.
            float nextHit = 0.18f; // 세 번째 장(기둥이 높이 솟음)부터 맞는다
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                if (go == null) yield break;
                renderer.sprite = t < riseTime ? rise[Mathf.Min(rise.Length - 1, Mathf.FloorToInt(t / riseFrameTime))]
                    : loop[Mathf.FloorToInt((t - riseTime) / loopFrameTime) % loop.Length];
                while (t >= nextHit)
                {
                    HitPlayerInBox(bottomCenter, openingPillarHitWidth, hitHeight, openingDamageMultiplier, hitReaction: false);
                    nextHit += openingHitInterval;
                }
                yield return null;
            }
            yield return FadeAndDestroy(go, renderer, 0.4f);
        }

        private static Sprite[] LoadSorted(string path)
        {
            var loaded = Resources.LoadAll<Sprite>(path);
            System.Array.Sort(loaded, (a, b) => string.CompareOrdinal(a.name, b.name));
            return loaded;
        }

        private IEnumerator CastRoutine()
        {
            isCasting = true;
            castTimer = castCooldown * (PhaseTwoStarted ? phaseTwoCooldownScale : 1f);

            float facing = spriteRenderer.flipX ? -1f : 1f;
            attackAnimator.Play(castAnimDuration);
            // 위험 예고: 피의 손이 날아갈 높이의 길(사거리만큼)에 붉은 상자와 "!".
            {
                Rect arena = GameBootstrap.CurrentMapBounds;
                float from = transform.position.x + facing * handMuzzleForward;
                float to = Mathf.Clamp(from + facing * handTravelRange, arena.xMin, arena.xMax);
                Aethoria.Fx.DangerFx.Area(new Vector2((from + to) * 0.5f, transform.position.y + handMuzzleHeight + 0.4f),
                    new Vector2(Mathf.Abs(to - from), handHitRadius * 2f + 0.4f), castAnimDuration * castFireTiming);
            }

            yield return new WaitForSeconds(castAnimDuration * castFireTiming);
            if (!monster.IsDead)
            {
                Vector2 muzzle = (Vector2)transform.position + new Vector2(facing * handMuzzleForward, handMuzzleHeight);
                SfxPlayer.TryPlay(SfxPlayer.LunabelBloodHand);
                BloodHandProjectile.Launch(muzzle, new Vector2(facing, 0f), monster.Attack * handDamageMultiplier,
                    handSpeed, handTravelRange, handHitRadius, handHitInterval);
            }

            yield return new WaitForSeconds(castAnimDuration * (1f - castFireTiming));
            isCasting = false;
        }

        // 필드 필살기: 손을 하늘로 뻗어 핏빛 구체를 모은 뒤 앞쪽 땅으로 던진다. 구체가 땅에 닿으면 그 자리부터 앞으로
        // 피의 기둥이 차례로 솟구치고, 솟는 기둥 안에 있으면 무적 없이 연타로 맞는다. 대시 무적으로 뚫거나
        // 루나벨 뒤쪽으로 돌아가면 피할 수 있다. 시전 중에는 경직되지 않는다.
        private IEnumerator SpecialRoutine()
        {
            isCasting = true;
            MarkSpecialMoveUsed();
            float facing = spriteRenderer.flipX ? -1f : 1f;

            attackAnimator.PlayClip(SpecialClip, specialRaiseDuration);
            // 위험 예고: 구체가 떨어져 기둥이 줄지어 솟을 땅 전체에 붉은 띠와 "!"(구체를 놓는 순간까지).
            {
                float landX = transform.position.x + facing * specialLandForward;
                float lastX = landX + facing * specialBurstSpacing * (specialBurstCount - 1);
                float until = specialRaiseDuration + specialChargeDuration + specialThrowDuration * specialReleaseTiming + specialOrbFlightTime;
                WarnLane(landX - facing * specialBurstWidth * 0.5f, lastX + facing * specialBurstWidth * 0.5f, specialBurstHeight, until);
            }
            yield return new WaitForSeconds(specialRaiseDuration);
            SfxPlayer.TryPlay(SfxPlayer.LunabelOrbCharge);

            // 머리 위로 든 두 손 사이에서 진홍빛 에너지 구체(개막과 같은 6프레임 반복)가 점점 커진다.
            attackAnimator.PlayClipLoop(ChargeClip, specialChargeCycle);
            var orbFrames = LoadSorted(GiantOrbPath);
            bool animatedOrb = orbFrames.Length > 0;
            if (!animatedOrb)
            {
                var fallback = Resources.Load<Sprite>(BloodOrbPath + "/orb_1");
                if (fallback != null) orbFrames = new[] { fallback };
            }
            float orbScale = animatedOrb ? specialGiantOrbScale : specialOrbScale;
            SpriteRenderer orbRenderer = null;
            if (orbFrames.Length > 0)
            {
                specialOrb = new GameObject("LunabelSpecialOrb");
                orbRenderer = specialOrb.AddComponent<SpriteRenderer>();
                orbRenderer.sprite = orbFrames[0];
                orbRenderer.sortingOrder = spriteRenderer.sortingOrder + 1;
            }
            var chargeFrames = LoadSorted(OrbChargePath);
            float orbAge = 0f;
            for (float t = 0f; t < specialChargeDuration; t += Time.deltaTime)
            {
                if (monster.IsDead) { EndSpecial(); yield break; }
                orbAge += Time.deltaTime;
                if (specialOrb != null)
                {
                    float progress = t / specialChargeDuration;
                    float pulse = 1f + 0.06f * Mathf.Sin(t * 18f);
                    if (chargeFrames.Length > 0 && progress < 0.85f)
                    {
                        // 모으기 8단계: 그림 자체가 씨앗에서 큰 구체로 자라난다(마지막 15%는 유지 고리로 넘어가 맥동).
                        int index = Mathf.Min(chargeFrames.Length - 1, Mathf.FloorToInt(progress / 0.85f * chargeFrames.Length));
                        orbRenderer.sprite = chargeFrames[index];
                        specialOrb.transform.localScale = Vector3.one * (orbScale * pulse);
                    }
                    else
                    {
                        float grow = chargeFrames.Length > 0 ? 1f : Mathf.SmoothStep(0.15f, 1f, progress);
                        specialOrb.transform.localScale = Vector3.one * (orbScale * grow * pulse);
                        orbRenderer.sprite = orbFrames[(int)(orbAge / openingOrbFrameTime) % orbFrames.Length];
                    }
                    specialOrb.transform.position = OrbHoldPosition(orbFrames[0], animatedOrb, orbScale);
                }
                yield return null;
            }

            attackAnimator.PlayClip(ThrowClip, specialThrowDuration);
            yield return new WaitForSeconds(specialThrowDuration * specialReleaseTiming);
            if (monster.IsDead) { EndSpecial(); yield break; }
            SfxPlayer.TryPlay(SfxPlayer.LunabelOrbThrow);

            // 앞으로 뻗은 손에서 앞쪽 땅으로 구체가 내리꽂힌다.
            float groundY = GroundY();
            Vector2 landing = new Vector2(transform.position.x + facing * specialLandForward, groundY);
            if (specialOrb != null)
            {
                Vector2 from = specialOrb.transform.position;
                // 날아가는 방향 뒤로 늘어지는 꼬리(오른쪽 끝이 구체에 붙은 그림을 날아가는 방향으로 돌린다).
                var trail = FlipbookSpriteEffect.Create("LunabelOrbTrail", OrbTrailPath, from, 0.05f, loop: true, sortingOrder: orbRenderer.sortingOrder - 1);
                trail.transform.SetParent(specialOrb.transform, true);
                trail.transform.localPosition = Vector3.zero;
                trail.transform.localScale = Vector3.one * 1.6f;
                Vector2 dir = landing - from;
                trail.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                for (float t = 0f; t < specialOrbFlightTime; t += Time.deltaTime)
                {
                    orbAge += Time.deltaTime;
                    if (orbRenderer != null) orbRenderer.sprite = orbFrames[(int)(orbAge / openingOrbFrameTime) % orbFrames.Length];
                    float k = t / specialOrbFlightTime;
                    specialOrb.transform.position = Vector2.Lerp(from, landing, k * k); // 처음엔 느리게, 내리꽂힐수록 빠르게
                    yield return null;
                }
                Destroy(specialOrb);
                specialOrb = null;
                // 떨어진 자리에서 핏빛 구체가 터진다(8단계 섬광 → 파편 → 흩어지는 붉은 안개).
                var burstFx = FlipbookSpriteEffect.Create("LunabelOrbBurst", OrbBurstPath, landing + Vector2.up * 0.6f, 0.055f, loop: false, sortingOrder: 4);
                burstFx.transform.localScale = Vector3.one * 0.9f;
                SfxPlayer.TryPlay(SfxPlayer.LunabelOrbBurst);
                var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
                if (follow != null) follow.Shake(0.25f, 0.12f);
            }

            // 떨어진 자리부터 앞으로 피의 기둥이 번져 간다. 기둥마다 솟는 동안 그 안에 있으면 무적 없이 연타로 맞는다.
            for (int i = 0; i < specialBurstCount; i++)
            {
                if (monster.IsDead) break;
                Vector2 burst = new Vector2(landing.x + facing * specialBurstSpacing * i, groundY);
                var pillar = FlipbookSpriteEffect.Create("LunabelSpecialBurst", BloodPillarRisePath, burst, 0.06f, loop: false, sortingOrder: 3);
                pillar.GetComponent<SpriteRenderer>().flipX = facing < 0f;
                StartCoroutine(SpecialBurstHits(burst));
                yield return new WaitForSeconds(specialBurstInterval);
            }

            castTimer = castCooldown * phaseTwoCooldownScale;
            EndSpecial();
        }

        private IEnumerator SpecialBurstHits(Vector2 burst)
        {
            for (float t = 0f; t < specialBurstHitTime && !monster.IsDead; t += specialHitInterval)
            {
                HitPlayerInBox(burst, specialBurstWidth, specialBurstHeight, specialDamageMultiplier, hitReaction: false);
                yield return new WaitForSeconds(specialHitInterval);
            }
        }

        private void EndSpecial()
        {
            if (specialOrb != null) Destroy(specialOrb);
            specialOrb = null;
            attackAnimator.Stop();
            isCasting = false;
            castRoutine = null;
        }

        // 기 모으기 그림(Charge)에서 머리 위로 든 두 손이 맞닿은 곳은 그림 위끝에서 키의 약 15% 아래, 가로 가운데다.
        // 새 에너지 구체는 가운데가 기준점이라 구슬 한가운데를 거기에 맞춘다(예전 구체는 아래 가운데 기준이라 반만큼 내렸다 —
        // 그러면 구슬이 손보다 한참 아래 머리 쪽에 걸려 어색했다).
        private Vector2 OrbHoldPosition(Sprite orbSprite, bool centerPivot, float scale)
        {
            Bounds bounds = spriteRenderer.bounds;
            float handsY = bounds.max.y - bounds.size.y * 0.15f;
            if (centerPivot) return new Vector2(bounds.center.x, handsY);
            float orbHalf = orbSprite.bounds.size.y * scale * 0.5f;
            return new Vector2(bounds.center.x, handsY - orbHalf);
        }

        private float GroundY()
        {
            var collider = GetComponent<Collider2D>();
            return collider != null ? collider.bounds.min.y : transform.position.y;
        }

        // 2페이즈의 공격은 맞을 때마다 출혈을 건다. 이 맵에서 플레이어를 때리는 건 루나벨의 공격뿐이라
        // 공격마다(투사체/기둥/회오리 등) 따로 걸지 않고 플레이어 피격 이벤트 한 곳에서 건다.
        private void HandleTargetDamaged(Character character, float damage)
        {
            if (PhaseTwoStarted && !monster.IsDead) character.ApplyBleed(bleedRatioPerSecond, bleedDuration);
        }

        // 체력 1에서 결착 연출(LunabelDeathCutscene)이 시작될 때: 아직 쓰러지지 않았지만, 맵에 남은 패턴 이펙트와
        // 출혈을 걷어 내 연출 도중에 네크로시아가 맞지 않게 한다(쓰러질 때 OnDied가 하는 정리와 같다).
        // 결착 연출이 붉은 일섬 순간에 쓰러지는 소리를 먼저 냈으면 true(실제로 쓰러질 때 다시 내지 않는다).
        public bool DefeatSoundPlayed { get; set; }

        public void ClearForFinale()
        {
            StopAllCoroutines();
            foreach (var effect in patternEffects) if (effect != null) Destroy(effect);
            patternEffects.Clear();
            if (specialOrb != null) Destroy(specialOrb);
            if (pullActive) StopOpeningPull();
            if (openingFocus != null) EndOpeningCamera();
            if (target != null) target.ClearBleed();
        }

        private void OnDestroy()
        {
            if (monster != null) monster.OnBlockedHit -= HandleBlockedHit;
            if (target != null)
            {
                target.OnDamaged -= HandleTargetDamaged;
                target.ClearBleed();
            }
            if (specialOrb != null) Destroy(specialOrb);
            foreach (var effect in patternEffects) if (effect != null) Destroy(effect);
            if (pullActive) StopOpeningPull();
            if (openingFocus != null) EndOpeningCamera();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, contactRange);
            Gizmos.color = new Color(0.8f, 0.1f, 0.2f);
            Gizmos.DrawWireSphere(transform.position, castRange);
        }
    }
}
