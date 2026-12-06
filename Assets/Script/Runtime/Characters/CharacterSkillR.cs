using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Save;
using Aethoria.Bootstrap;
using Aethoria.Fx;
using Aethoria.Monsters;

namespace Aethoria.Characters
{
    // R = 사신 강림 (궁극기). 땅을 딛고 있을 때만 쓸 수 있다.
    // 네크로시아가 낫을 하늘로 치켜들면 땅의 그림자에서 거대한 사신의 환영이 솟아올라 네크로시아 뒤를 덮는다(두건~땅 약 5유닛).
    // 환영은 화면을 가로지르는 거대한 낫을 앞으로 휘둘렀다가 되돌려 베고(왕복 2번, 한 번마다 넓은 범위 전체를 벤다),
    // 마지막에 낫을 머리 위로 들어 네크로시아 앞 땅에 세로로 내리찍는다. 내리찍은 자리에서 큰 폭발과 에너지 기둥이 솟고
    // 양옆으로 충격파가 퍼진다. 환영은 그 뒤 연기처럼 흩어지며 사라진다.
    // 네크로시아는 낫을 든 채 무적으로 서 있고, 내리찍기가 끝나 환영이 흩어지는 동안에는 다시 움직일 수 있다.
    // 피해: 가로 왕복 베기 2번(넓은 범위) + 내리찍기(앞쪽 좁은 범위) + 내리찍기 충격파(그 둘레).
    // 앞 몬스터는 약 9배, 멀리 있는 몬스터는 가로 베기만 맞아 약 4.5~6배(skill-damage-balance 기준 R 7~11배 안).
    [RequireComponent(typeof(Character))]
    [RequireComponent(typeof(CharacterMovement2D))]
    public class CharacterSkillR : MonoBehaviour, ISkillCooldownReset
    {
        [SerializeField] private float manaCost = 100f;
        [SerializeField] private float cooldown = 35f;

        [Header("피해")]
        // 왕복 2번(정방향 + 되돌려 베기). 예전 3번 × 1.5배와 같은 총량(4.5배).
        [SerializeField] private int sweepCount = 2;
        [SerializeField] private float sweepMultiplier = 2.25f;
        // 가로 베기 범위: 사신 앞쪽 가운데(sweepCenterOffset)에서 좌우 sweepHalfWidth, 땅에서 위로 sweepHeight.
        [SerializeField] private float sweepCenterOffset = 3f;
        [SerializeField] private float sweepHalfWidth = 8.5f;
        [SerializeField] private float sweepHeight = 5f;
        // 내리찍기: 네크로시아 앞 chopDistance 자리에서 좌우 chopHalfWidth를 한 번 세게 친다.
        [SerializeField] private float chopDistance = 3f;
        [SerializeField] private float chopHalfWidth = 2.6f;
        [SerializeField] private float chopHeight = 7f;
        [SerializeField] private float chopMultiplier = 3f;
        // 내리찍은 자리에서 양옆으로 퍼지는 충격파: 좌우 shockHalfWidth 안을 shockHits번, 한 번에 shockMultiplier배.
        [SerializeField] private float shockHalfWidth = 7f;
        [SerializeField] private int shockHits = 3;
        [SerializeField] private float shockMultiplier = 0.5f;
        [SerializeField] private float shockHitInterval = 0.15f;

        [Header("연출: 네크로시아 모션(낫을 하늘로 치켜들기 → 유지 → 내리긋기)")]
        // 전용 모션이 없으면 예전 궁극기 준비 모션(UltReady, 낫을 꽂고 마지막 장을 유지)을 쓴다.
        [SerializeField] private string motionResourcesPath = "Art/Necrosia/RReaper";
        [SerializeField] private string fallbackMotionResourcesPath = "Art/Necrosia/UltReady";
        [SerializeField] private float motionFrameDuration = 0.07f;
        // 0부터 셈. holdFirst~holdLast(낫을 하늘로 든 채 어둠이 일렁이는 장)를 사신이 휘두르는 동안 되풀이하고,
        // 사신이 내리찍을 때 나머지 장(낫을 내리긋는 장 → 마무리)을 재생한다.
        [SerializeField] private int motionHoldFirstFrame = 4;
        [SerializeField] private int motionHoldLastFrame = 5;
        [SerializeField] private float motionHoldFrameDuration = 0.1f;
        // 전용 모션(10장, 424x405 칸)은 시트 전체에 같은 배율을 건다. 1장(대기 자세)이 대기 모션 1장과 같은 크기로 보이도록
        // 낫 끝~부츠 336px를 대기 모션의 1.79유닛에 맞춘 값(1.45 / 272px). 대체(UltReady)는 예전처럼 칸 키를 motionTargetHeight에 맞춘다.
        [SerializeField] private float motionBodyPixelHeight = 272f;
        [SerializeField] private float motionBodyTargetHeight = 1.45f;
        [SerializeField] private float motionTargetHeight = 1.7f;

        [Header("연출: 사신의 환영(솟음 8 / 가로 베기 8 / 내리찍기 8)")]
        [SerializeField] private string reaperRisePath = "Art/Effects/UltReaperRise";
        [SerializeField] private string reaperSweepPath = "Art/Effects/UltReaperSweep";
        [SerializeField] private string reaperChopPath = "Art/Effects/UltReaperChop";
        // 세 시트 모두 같은 칸(422x451)에 그림자 가운데를 칸 가운데, 땅을 아래 8px에 맞춰 잘랐다(솟음 시트는 0.8배로 줄여 맞춤).
        // 칸 키 전체가 이 높이(유닛)가 되게 그린다: 두건~땅 약 313px가 약 5유닛(네크로시아의 3.5배쯤).
        [SerializeField] private float reaperHeight = 7.2f;
        [SerializeField] private float reaperAnchorY = 8f / 451f;
        // 내리찍은 낫날이 사신 발밑 가운데보다 이만큼 앞(92px)에 박힌다. 낫날이 chopDistance 자리에 박히도록 사신을 세운다
        // (사신은 네크로시아보다 뒤에 그려서, 거대한 몸이 네크로시아 뒤를 덮는다).
        [SerializeField] private float chopBladeReach = 1.47f;
        [SerializeField] private float riseFrameDuration = 0.09f;
        [SerializeField] private int riseIdleFirstFrame = 6;     // 다 솟은 뒤 숨쉬듯 되풀이하는 장(0부터 셈)
        [SerializeField] private float sweepFrameDuration = 0.055f;
        [SerializeField] private int sweepImpactFrame = 4;      // 낫이 화면을 가로지르는 장
        [SerializeField] private float sweepGap = 0.08f;        // 왕복 베기를 마치고 내리찍기 전 잠깐 멈춤
        [SerializeField] private float backhandSpeedScale = 0.85f; // 되돌려 베기는 조금 더 빠르게(관성)
        [SerializeField] private float chopFrameDuration = 0.07f;
        [SerializeField] private int chopImpactFrame = 5;       // 낫 끝이 땅에 박히는 장
        [SerializeField] private float chopImpactHold = 0.35f;  // 박힌 장을 잠깐 붙잡아 무게를 준다
        [SerializeField] private float reaperFadeDuration = 0.6f;
        [SerializeField] private float reaperFadeRise = 0.8f;   // 흩어지며 위로 떠오르는 거리
        // 사신 그림이 없을 때: 지금 네크로시아 그림을 거대하게 키운 검보랏빛 그림자로 대신한다.
        [SerializeField] private Color phantomTint = new Color(0.35f, 0.15f, 0.55f, 0.6f);
        // 사신 몸 앞에 선 네크로시아가 같은 짙은 보라색 망토에 묻혀 안 보였다(플레이 화면 점검). 사신을 살짝 비치는 환영으로 그려
        // 뒤 배경이 비치게 하고 네크로시아 실루엣이 드러나게 한다.
        [SerializeField, Range(0f, 1f)] private float reaperAlpha = 0.88f;
        private const int ReaperSortingOrder = -1; // 배경/발판(-5 이하)보다 앞, 네크로시아(1)와 몬스터(0)보다 뒤

        [Header("연출: 베기 궤적")]
        [SerializeField] private string sweepSlashPath = "Art/Effects/UltSweepSlash";
        [SerializeField] private string chopSlashPath = "Art/Effects/UltChopSlash";
        [SerializeField] private string fallbackSlashPath = "Art/Effects/ASlash";
        [SerializeField] private float slashFrameDuration = 0.045f;
        // 가로 궤적(362x186 칸 6장, 오른쪽으로 휘는 초승달): 너무 늘이면 번져 보여서 베기 범위보다 조금 좁게 그린다.
        [SerializeField] private float sweepSlashWidth = 13.5f;
        [SerializeField] private float sweepSlashHeight = 3.4f;
        [SerializeField] private float sweepSlashY = 1.6f;        // 땅에서 궤적 가운데까지
        // 세로 궤적(724x362 칸 6장): 칸 키가 이 높이(유닛)가 되게, 땅에 박히는 빛(아래 왼쪽에서 410, 44px)을 땅에 둔다.
        [SerializeField] private float chopSlashCellHeight = 6f;
        private static readonly Vector2 ChopSlashGroundPixel = new Vector2(410f, 44f);
        // 대체 그림(A 궤적)을 세워 쓸 때의 길이·폭.
        [SerializeField] private float chopSlashLength = 7.5f;
        [SerializeField] private float chopSlashWidth = 2.4f;
        private const int SlashSortingOrder = 3; // 몬스터와 네크로시아 위

        [Header("연출: 내리찍기 영혼 폭발 / 땅 충격파")]
        // 영혼 폭발(443x443 칸 8장): 칸 가운데 아래(38px 위) 갈라진 땅이 박힌 자리. 칸 키가 soulBurstCellHeight 유닛.
        [SerializeField] private string soulBurstPath = "Art/Effects/UltChopBurst";
        [SerializeField] private float soulBurstCellHeight = 8.5f; // 거대한 사신 옆에서 작아 보이지 않게(점검 후 6.5 → 8.5)
        [SerializeField] private float soulBurstFrameDuration = 0.07f;
        [SerializeField] private int soulBurstPeakFrame = 3;      // 영혼 불기둥이 가장 크게 솟는 장(0부터)
        private static readonly Vector2 SoulBurstGroundPixel = new Vector2(221f, 38f);
        private const float SoulBurstCellPixels = 443f;
        // 땅 충격파(1024x221 칸 6장): 칸 가운데 아래(20px 위)가 박힌 자리. 칸 폭이 충격파 피해 범위(좌우 shockHalfWidth)와 같게.
        [SerializeField] private string chopWavePath = "Art/Effects/UltChopWave";
        [SerializeField] private float chopWaveWidth = 14f;
        [SerializeField] private float chopWaveFrameDuration = 0.08f;
        private static readonly Vector2 ChopWaveGroundPixel = new Vector2(512f, 20f);
        private const float ChopWaveCellPixels = 1024f;

        [Header("연출: 내리찍기 폭발 대체(예전 궁극기 충격파·기둥 그림)")]
        [SerializeField] private string waveResourcesPath = "Art/Effects/UltWave";
        [SerializeField] private string pillarResourcesPath = "Art/Effects/UltPillar";
        [SerializeField] private float waveFrameDuration = 0.07f;
        [SerializeField] private float pillarFrameDuration = 0.06f;
        [SerializeField] private float pillarRiseDuration = 0.1f;
        [SerializeField] private float burstFadeDuration = 0.2f;
        [SerializeField] private float chopWaveScale = 1.8f;
        [SerializeField] private float chopPillarScale = 1.3f;
        [SerializeField] private float[] sideWaveDistances = { 4.5f };
        // 충격파(508x385 칸)·기둥(498x352 칸)의 땅 한가운데 픽셀(아래에서 잼)과 게임 속 크기.
        private static readonly Vector2 WaveAnchorPixel = new Vector2(292f, 64f);
        private static readonly Vector2 PillarAnchorPixel = new Vector2(251f, 30f);
        private const float BurstPixelsPerUnit = 60f;
        private const int BurstSortingOrder = 2;

        [Header("연출: 카메라 / 타격감")]
        [SerializeField] private float summonCameraSize = 5.5f;
        [SerializeField] private float zoomDuration = 0.6f;
        [SerializeField] private float cameraReturnSmoothTime = 0.35f;
        [SerializeField] private float riseShakeDuration = 0.3f;
        [SerializeField] private float riseShakeMagnitude = 0.18f;
        [SerializeField] private float sweepShakeDuration = 0.18f;
        [SerializeField] private float sweepShakeMagnitude = 0.22f;
        [SerializeField] private float sweepHitStop = 0.05f;
        [SerializeField] private float chopShakeDuration = 0.55f;
        [SerializeField] private float chopShakeMagnitude = 0.45f;
        [SerializeField] private float chopHitStop = 0.08f;

        private Character character;
        private CharacterMovement2D movement;
        private SpriteRenderer visualRenderer;
        private WalkSpriteAnimator walkAnimator;
        private JumpSpriteAnimator jumpAnimator;
        private Sprite[] motionFrames;
        private bool motionIsFallback;
        private Sprite[] riseFrames, sweepFrames, chopFrames;
        private Sprite[] sweepSlashFrames, chopSlashFrames;
        private bool sweepSlashIsFallback, chopSlashIsFallback;
        private Sprite[] waveFrames, pillarFrames;
        private Sprite[] soulBurstFrames, chopWaveFrames;

        private float cooldownRemaining;
        private bool isActive;
        private bool motionHolding;

        public float CooldownRemaining => cooldownRemaining;
        public float Cooldown => cooldown;
        public float ManaCost => manaCost;
        public void ResetCooldown() => cooldownRemaining = 0f;
        public bool IsActive => isActive;

        private void Awake()
        {
            character = GetComponent<Character>();
            movement = GetComponent<CharacterMovement2D>();
            var visual = transform.Find("Visual");
            visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : GetComponent<SpriteRenderer>();
            walkAnimator = GetComponent<WalkSpriteAnimator>();
            jumpAnimator = GetComponent<JumpSpriteAnimator>();

            motionFrames = LoadSorted(motionResourcesPath);
            if (motionFrames.Length == 0) { motionFrames = LoadSorted(fallbackMotionResourcesPath); motionIsFallback = true; }
            riseFrames = LoadSorted(reaperRisePath);
            sweepFrames = LoadSorted(reaperSweepPath);
            chopFrames = LoadSorted(reaperChopPath);
            var fallbackSlash = LoadSorted(fallbackSlashPath);
            sweepSlashFrames = LoadSorted(sweepSlashPath);
            if (sweepSlashFrames.Length == 0) { sweepSlashFrames = fallbackSlash; sweepSlashIsFallback = true; }
            chopSlashFrames = LoadSorted(chopSlashPath);
            if (chopSlashFrames.Length == 0) { chopSlashFrames = fallbackSlash; chopSlashIsFallback = true; }
            waveFrames = LoadSorted(waveResourcesPath);
            pillarFrames = LoadSorted(pillarResourcesPath);
            soulBurstFrames = LoadSorted(soulBurstPath);
            chopWaveFrames = LoadSorted(chopWavePath);
        }

        private static Sprite[] LoadSorted(string path)
        {
            var frames = Resources.LoadAll<Sprite>(path) ?? new Sprite[0];
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        private void Update()
        {
            if (cooldownRemaining > 0f) cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
            if (movement.IsInputLocked) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && KeyBindings.Pressed(GameAction.SkillR)) TryUseSkill();
        }

        private void TryUseSkill()
        {
            if (character.IsCombatLocked) return;
            if (!SkillBook.Allows(this, "R")) return;
            if (!movement.IsGrounded) return; // 등 뒤 땅에서 사신이 솟는 연출이라 땅에서만 쓴다
            if (isActive || cooldownRemaining > 0f) return;
            if (!character.TrySpendMana(manaCost)) return;

            cooldownRemaining = cooldown;
            SfxPlayer.Play(SfxPlayer.SkillR);
            StartCoroutine(UltimateRoutine());
        }

        private IEnumerator UltimateRoutine()
        {
            isActive = true;
            movement.SetInputLocked(true);
            character.SetInvincible(true);

            float facing = movement.FacingDirection.x < 0f ? -1f : 1f;
            Vector3 feet = visualRenderer != null ? visualRenderer.transform.position : transform.position;
            float reaperX = feet.x + facing * (chopDistance - chopBladeReach);
            Vector3 reaperGround = new Vector3(reaperX, LowestGroundY(reaperX, feet.y), 0f);

            var cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            Transform view = new GameObject("UltView").transform;
            view.position = new Vector3(feet.x + facing * sweepCenterOffset * 0.6f, transform.position.y, 0f);
            if (cameraFollow != null)
            {
                cameraFollow.SetTarget(view, cameraReturnSmoothTime);
                cameraFollow.ZoomTo(summonCameraSize, zoomDuration);
            }

            // 1) 낫을 하늘로 치켜든다. 들어 올린 장에 닿으면 그 자세를 되풀이하며 사신이 솟는다.
            motionHolding = true;
            var motion = StartCoroutine(PlayMotion(facing));
            yield return WaitMotionReachHold();

            var reaper = new Reaper(this, reaperGround, facing);
            if (cameraFollow != null) cameraFollow.Shake(riseShakeDuration, riseShakeMagnitude);
            yield return reaper.Rise();

            // 2) 가로 왕복 베기: 앞으로 휘두르고(정방향) → 되돌려 벤다(시트를 거꾸로). 같은 동작을 그대로 되풀이하지 않는다.
            float sweepCenterX = feet.x + facing * sweepCenterOffset;
            for (int i = 0; i < sweepCount; i++)
            {
                bool backhand = i % 2 == 1;
                yield return reaper.Sweep(() =>
                {
                    var ground = new Vector3(sweepCenterX, reaperGround.y, 0f);
                    StartCoroutine(PlaySweepSlash(ground, facing, backhand));
                    bool any = DamageArea(ground, sweepHalfWidth, sweepHeight, sweepMultiplier);
                    if (cameraFollow != null) cameraFollow.Shake(sweepShakeDuration, sweepShakeMagnitude);
                    if (any) HitStop.Request(sweepHitStop, 0.1f);
                }, backhand);
                // 정방향 끝 자세(마지막 장)에서 바로 되돌려 베므로 그 사이엔 쉬지 않는다.
                if (!backhand && i + 1 < sweepCount) continue;
                yield return reaper.Idle(sweepGap);
            }

            // 3) 머리 위로 들어 네크로시아 앞 땅에 내리찍는다. 네크로시아도 낫을 내리긋는다.
            float chopX = feet.x + facing * chopDistance;
            Vector3 chopGround = new Vector3(chopX, LowestGroundY(chopX, feet.y), 0f);
            yield return reaper.Chop(() =>
            {
                motionHolding = false;
                StartCoroutine(PlayChopSlash(chopGround, facing));
                StartCoroutine(PlayChopBurst(chopGround, facing));
                bool any = DamageArea(chopGround, chopHalfWidth, chopHeight, chopMultiplier);
                StartCoroutine(ShockTicks(chopGround));
                ChopShockwave(chopGround);
                if (cameraFollow != null) cameraFollow.Shake(chopShakeDuration, chopShakeMagnitude);
                HitStop.Request(any ? chopHitStop : 0.04f, 0.1f);
                SfxPlayer.Play(SfxPlayer.SandDragonRoar, 0.6f);
            }, chopImpactHold);
            motionHolding = false;
            yield return motion;

            // 4) 다시 움직일 수 있다. 사신은 연기처럼 흩어지며 사라지고, 화면은 원래대로 돌아간다.
            if (visualRenderer != null) SkillFrameNormalizer.Reset(visualRenderer.transform);
            if (walkAnimator != null) walkAnimator.enabled = true;
            if (jumpAnimator != null) jumpAnimator.enabled = true;
            character.SetInvincible(false);
            movement.SetInputLocked(false);
            isActive = false;

            if (cameraFollow != null)
            {
                cameraFollow.SetTarget(transform, cameraReturnSmoothTime);
                StartCoroutine(ResetCameraSmoothing(cameraFollow));
            }
            Destroy(view.gameObject);
            yield return reaper.Vanish();
            if (cameraFollow != null) cameraFollow.ResetZoom(zoomDuration);
        }

        // 발판 위에서 써도 사신과 내리찍기는 맨 아래 땅에 닿는다.
        private float LowestGroundY(float x, float fromY)
        {
            float lowest = float.PositiveInfinity;
            foreach (var hit in Physics2D.RaycastAll(new Vector2(x, fromY + 0.1f), Vector2.down, 100f))
            {
                if (hit.collider.isTrigger || hit.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<Monster>() != null) continue;
                if (hit.point.y < lowest) lowest = hit.point.y;
            }
            return float.IsPositiveInfinity(lowest) ? GameBootstrap.CurrentMapBounds.yMin : lowest;
        }

        // ---- 네크로시아 모션 ----

        private int motionIndex = -1;

        // 0~holdLast를 한 번 재생하고, motionHolding이 꺼질 때까지 holdFirst~holdLast를 되풀이한 뒤 나머지 장을 재생한다.
        // 예전 준비 모션(대체)은 끝까지 재생하고 마지막 장(낫을 꽂은 자세)을 유지한다.
        private IEnumerator PlayMotion(float facing)
        {
            motionIndex = -1;
            if (motionFrames.Length == 0 || visualRenderer == null) yield break;
            if (walkAnimator != null) walkAnimator.enabled = false;
            if (jumpAnimator != null) jumpAnimator.enabled = false;
            visualRenderer.flipX = facing < 0f;

            int last = motionFrames.Length - 1;
            int holdFirst = motionIsFallback ? last : Mathf.Clamp(motionHoldFirstFrame, 0, last);
            int holdLast = motionIsFallback ? last : Mathf.Clamp(motionHoldLastFrame, holdFirst, last);

            for (int i = 0; i <= holdLast; i++) yield return ShowMotionFrame(i, motionFrameDuration);
            int index = holdFirst;
            while (motionHolding)
            {
                yield return ShowMotionFrame(index, motionHoldFrameDuration);
                index = index >= holdLast ? holdFirst : index + 1;
            }
            for (int i = holdLast + 1; i <= last; i++) yield return ShowMotionFrame(i, motionFrameDuration);
        }

        private IEnumerator ShowMotionFrame(int index, float duration)
        {
            motionIndex = index;
            visualRenderer.sprite = motionFrames[index];
            if (motionIsFallback) SkillFrameNormalizer.Apply(visualRenderer.transform, motionFrames[index], motionTargetHeight);
            else SkillFrameNormalizer.ApplyBody(visualRenderer.transform, motionFrames[index], motionBodyPixelHeight, motionBodyTargetHeight);
            yield return new WaitForSeconds(duration);
        }

        private IEnumerator WaitMotionReachHold()
        {
            if (motionFrames.Length == 0 || visualRenderer == null) yield break;
            int holdFirst = motionIsFallback ? motionFrames.Length - 1 : Mathf.Clamp(motionHoldFirstFrame, 0, motionFrames.Length - 1);
            while (motionIndex < holdFirst) yield return null;
        }

        // ---- 사신의 환영 ----

        // 솟기·가로 베기·내리찍기·흩어지기를 맡는다. 그림이 없는 단계는 네크로시아 그림을 키운 그림자를 흔들어 대신한다.
        private class Reaper
        {
            private readonly CharacterSkillR owner;
            private readonly SpriteRenderer renderer;
            private readonly Transform root;
            private readonly Vector3 ground;
            private readonly float facing;
            private readonly bool phantom;

            public Reaper(CharacterSkillR owner, Vector3 ground, float facing)
            {
                this.owner = owner;
                this.ground = ground;
                this.facing = facing;
                renderer = owner.CreateAnchoredRenderer("UltReaper", ground, ReaperSortingOrder);
                root = renderer.transform.parent;
                renderer.flipX = facing < 0f;
                phantom = owner.riseFrames.Length == 0;
                if (phantom)
                {
                    renderer.sprite = owner.visualRenderer != null ? owner.visualRenderer.sprite : null;
                    renderer.color = owner.phantomTint;
                }
                else renderer.color = new Color(1f, 1f, 1f, owner.reaperAlpha);
            }

            private void Show(Sprite[] frames, int index)
            {
                if (renderer == null || frames.Length == 0) return;
                var frame = frames[Mathf.Clamp(index, 0, frames.Length - 1)];
                float ppu = frame.rect.height / Mathf.Max(0.01f, owner.reaperHeight);
                SetAnchoredFrame(renderer, frame, new Vector2(frame.rect.width * 0.5f, frame.rect.height * owner.reaperAnchorY), ppu);
            }

            // 그림자 대체: 스프라이트 바닥 가운데를 땅에 두고 reaperHeight 키로 키운다.
            private void ShowPhantom(float heightFraction, float tiltDegrees)
            {
                if (renderer == null || renderer.sprite == null) return;
                var s = renderer.sprite;
                float ppu = s.rect.height / Mathf.Max(0.01f, owner.reaperHeight * 0.85f);
                SetAnchoredFrame(renderer, s, new Vector2(s.rect.width * 0.5f, 0f), ppu);
                root.localScale = new Vector3(1f, Mathf.Max(0.01f, heightFraction), 1f);
                root.rotation = Quaternion.Euler(0f, 0f, tiltDegrees * facing);
            }

            public IEnumerator Rise()
            {
                if (phantom)
                {
                    float duration = owner.riseFrameDuration * 6f;
                    for (float t = 0f; t < duration; t += Time.deltaTime)
                    {
                        ShowPhantom(Mathf.SmoothStep(0f, 1f, t / duration), 0f);
                        renderer.color = new Color(owner.phantomTint.r, owner.phantomTint.g, owner.phantomTint.b, owner.phantomTint.a * t / duration);
                        yield return null;
                    }
                    renderer.color = owner.phantomTint;
                    ShowPhantom(1f, 0f);
                    yield break;
                }
                int idleFirst = Mathf.Clamp(owner.riseIdleFirstFrame, 0, owner.riseFrames.Length - 1);
                for (int i = 0; i < idleFirst; i++)
                {
                    Show(owner.riseFrames, i);
                    yield return new WaitForSeconds(owner.riseFrameDuration);
                }
                yield return Idle(owner.riseFrameDuration * 2f);
            }

            // 다 솟은 자세(rise 시트 뒤쪽 장)를 seconds 동안 되풀이한다.
            public IEnumerator Idle(float seconds)
            {
                if (phantom)
                {
                    ShowPhantom(1f, 0f);
                    yield return new WaitForSeconds(seconds);
                    yield break;
                }
                int first = Mathf.Clamp(owner.riseIdleFirstFrame, 0, owner.riseFrames.Length - 1);
                int count = owner.riseFrames.Length - first;
                int i = 0;
                for (float t = 0f; t < seconds; t += owner.riseFrameDuration, i++)
                {
                    Show(owner.riseFrames, first + i % count);
                    yield return new WaitForSeconds(Mathf.Min(owner.riseFrameDuration, seconds - t));
                }
            }

            // backhand: 같은 시트를 거꾸로 재생해, 앞으로 휘두른 낫을 반대 방향으로 되돌려 벤다(왕복 베기).
            // 거꾸로 틀면 마지막 장(대기에 가까운 자세)에서 시작해 낫이 앞 아래 → 가운데(같은 impact 장) → 뒤 위로 지나간다.
            public IEnumerator Sweep(System.Action onImpact, bool backhand)
            {
                if (phantom || owner.sweepFrames.Length == 0)
                {
                    // 뒤로 젖혔다가 앞으로 크게 기울며 벤다(되돌려 벨 때는 반대로).
                    float sign = backhand ? -1f : 1f;
                    yield return Tilt(0f, 14f * sign, owner.sweepFrameDuration * 3f);
                    onImpact();
                    yield return Tilt(-22f * sign, -22f * sign, owner.sweepFrameDuration);
                    yield return Tilt(-22f * sign, 0f, owner.sweepFrameDuration * 3f);
                    yield break;
                }
                int count = owner.sweepFrames.Length;
                int impact = Mathf.Clamp(owner.sweepImpactFrame, 0, count - 1);
                float frameDuration = backhand ? owner.sweepFrameDuration * owner.backhandSpeedScale : owner.sweepFrameDuration;
                for (int step = 0; step < count; step++)
                {
                    int i = backhand ? count - 1 - step : step;
                    Show(owner.sweepFrames, i);
                    if (i == impact) onImpact();
                    yield return new WaitForSeconds(frameDuration);
                }
            }

            public IEnumerator Chop(System.Action onImpact, float impactHold)
            {
                if (phantom || owner.chopFrames.Length == 0)
                {
                    yield return Tilt(0f, 20f, owner.chopFrameDuration * 4f);
                    yield return Tilt(20f, -30f, owner.chopFrameDuration);
                    onImpact();
                    yield return new WaitForSeconds(impactHold);
                    yield break;
                }
                int impact = Mathf.Clamp(owner.chopImpactFrame, 0, owner.chopFrames.Length - 1);
                for (int i = 0; i < owner.chopFrames.Length; i++)
                {
                    Show(owner.chopFrames, i);
                    if (i == impact)
                    {
                        onImpact();
                        yield return new WaitForSeconds(impactHold);
                        continue;
                    }
                    yield return new WaitForSeconds(owner.chopFrameDuration);
                }
            }

            private IEnumerator Tilt(float from, float to, float duration)
            {
                for (float t = 0f; t < duration; t += Time.deltaTime)
                {
                    ShowPhantom(1f, Mathf.Lerp(from, to, t / duration));
                    yield return null;
                }
                ShowPhantom(1f, to);
            }

            // 위로 떠오르며 흐려져 사라진다.
            public IEnumerator Vanish()
            {
                if (renderer == null) yield break;
                Color start = renderer.color;
                Vector3 basePosition = root.position;
                Quaternion baseRotation = root.rotation;
                for (float t = 0f; t < owner.reaperFadeDuration && renderer != null; t += Time.deltaTime)
                {
                    float k = t / owner.reaperFadeDuration;
                    renderer.color = new Color(start.r, start.g, start.b, start.a * (1f - k));
                    root.position = basePosition + Vector3.up * (owner.reaperFadeRise * k);
                    root.rotation = Quaternion.Slerp(baseRotation, Quaternion.identity, k);
                    yield return null;
                }
                if (root != null) Object.Destroy(root.gameObject);
            }
        }

        // ---- 베기 궤적 ----

        // 가로 궤적: 베기 범위 폭에 맞춰 늘여 그린다. 되돌려 벨 때는 좌우를 뒤집어 궤적이 뒤쪽으로 그어지게 한다.
        private IEnumerator PlaySweepSlash(Vector3 ground, float facing, bool backhand)
        {
            if (sweepSlashFrames.Length == 0) yield break;
            var renderer = CreateAnchoredRenderer("UltSweepSlash", ground + Vector3.up * sweepSlashY, SlashSortingOrder);
            renderer.flipX = (facing < 0f) != backhand;
            float width = sweepSlashIsFallback ? sweepHalfWidth * 2f : sweepSlashWidth;
            float height = sweepSlashIsFallback ? 2.1f : sweepSlashHeight;
            foreach (var frame in sweepSlashFrames)
            {
                if (renderer == null) yield break;
                SetStretchedFrame(renderer, frame, width, height, 0f);
                yield return new WaitForSeconds(slashFrameDuration);
            }
            yield return FadeAndDestroy(renderer, burstFadeDuration * 0.5f);
        }

        // 세로 궤적: 땅에서 위로 chopSlashLength만큼 선다. 대체 그림(가로 궤적)은 90도 돌려 세운다.
        private IEnumerator PlayChopSlash(Vector3 ground, float facing)
        {
            if (chopSlashFrames.Length == 0) yield break;
            var origin = chopSlashIsFallback ? ground + Vector3.up * (chopSlashLength * 0.5f) : ground;
            var renderer = CreateAnchoredRenderer("UltChopSlash", origin, SlashSortingOrder);
            renderer.flipX = facing < 0f;
            foreach (var frame in chopSlashFrames)
            {
                if (renderer == null) yield break;
                if (chopSlashIsFallback) SetStretchedFrame(renderer, frame, chopSlashLength, chopSlashWidth, 90f);
                else SetAnchoredFrame(renderer, frame, ChopSlashGroundPixel, frame.rect.height / Mathf.Max(0.01f, chopSlashCellHeight));
                yield return new WaitForSeconds(slashFrameDuration);
            }
            yield return FadeAndDestroy(renderer, burstFadeDuration);
        }

        // ---- 내리찍기 폭발 ----

        // 전용 그림이 있으면: 박힌 자리에서 영혼 폭발이 솟고(가장 큰 장에서 한 번 더 흔들림), 땅 충격파가 양옆으로 퍼진다.
        // 없으면 예전 궁극기 충격파·기둥 그림을 쓴다.
        private IEnumerator PlayChopBurst(Vector3 ground, float facing)
        {
            if (soulBurstFrames.Length > 0 || chopWaveFrames.Length > 0)
            {
                var cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
                int peak = Mathf.Clamp(soulBurstPeakFrame, 0, Mathf.Max(0, soulBurstFrames.Length - 1));
                StartCoroutine(PlayAnchoredFrames(soulBurstFrames, "UltChopBurst", SoulBurstGroundPixel,
                    SoulBurstCellPixels / Mathf.Max(0.01f, soulBurstCellHeight), soulBurstFrameDuration, ground, facing,
                    i => { if (i == peak && cameraFollow != null) cameraFollow.Shake(sweepShakeDuration, sweepShakeMagnitude); }));
                StartCoroutine(PlayAnchoredFrames(chopWaveFrames, "UltChopWave", ChopWaveGroundPixel,
                    ChopWaveCellPixels / Mathf.Max(0.01f, chopWaveWidth), chopWaveFrameDuration, ground, facing, null));
                yield break;
            }
            StartCoroutine(PlayBurst(pillarFrames, PillarAnchorPixel, pillarFrameDuration, true, ground, facing, chopPillarScale));
            StartCoroutine(PlayBurst(waveFrames, WaveAnchorPixel, waveFrameDuration, false, ground, facing, chopWaveScale));
            Rect bounds = GameBootstrap.CurrentMapBounds;
            foreach (float distance in sideWaveDistances)
            {
                yield return new WaitForSeconds(0.15f);
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = ground.x + side * distance;
                    if (x < bounds.xMin - 1f || x > bounds.xMax + 1f) continue;
                    StartCoroutine(PlayBurst(waveFrames, WaveAnchorPixel, waveFrameDuration, false, new Vector3(x, ground.y, 0f), side, 1f));
                }
            }
        }

        // 땅 위 한 점(ground)에 anchorPixel을 두고 frames를 차례로 튼 뒤 흐려지며 사라진다. onFrame은 장마다 불린다.
        private IEnumerator PlayAnchoredFrames(Sprite[] frames, string name, Vector2 anchorPixel, float pixelsPerUnit,
            float frameDuration, Vector3 ground, float facing, System.Action<int> onFrame)
        {
            if (frames.Length == 0) yield break;
            var renderer = CreateAnchoredRenderer(name, ground, BurstSortingOrder);
            renderer.flipX = facing < 0f;
            for (int i = 0; i < frames.Length; i++)
            {
                if (renderer == null) yield break;
                SetAnchoredFrame(renderer, frames[i], anchorPixel, pixelsPerUnit);
                onFrame?.Invoke(i);
                yield return new WaitForSeconds(frameDuration);
            }
            yield return FadeAndDestroy(renderer, burstFadeDuration);
        }

        private IEnumerator ShockTicks(Vector3 ground)
        {
            for (int i = 0; i < shockHits; i++)
            {
                yield return new WaitForSeconds(shockHitInterval);
                DamageArea(ground, shockHalfWidth, chopHeight * 0.6f, shockMultiplier);
            }
        }

        private IEnumerator PlayBurst(Sprite[] frames, Vector2 anchor, float frameDuration, bool rise, Vector3 position, float facing, float scale)
        {
            if (frames.Length == 0) yield break;
            float pixelsPerUnit = BurstPixelsPerUnit / Mathf.Max(0.01f, scale);
            var renderer = CreateAnchoredRenderer("UltBurst", position, BurstSortingOrder);
            renderer.flipX = facing < 0f;
            var root = renderer.transform.parent;
            float riseTime = 0f;
            foreach (var frame in frames)
            {
                if (renderer == null) yield break;
                SetAnchoredFrame(renderer, frame, anchor, pixelsPerUnit);
                for (float t = 0f; t < frameDuration; t += Time.deltaTime)
                {
                    if (rise && root != null)
                    {
                        riseTime += Time.deltaTime;
                        root.localScale = new Vector3(1f, Mathf.Clamp01(riseTime / pillarRiseDuration), 1f);
                    }
                    yield return null;
                }
            }
            yield return FadeAndDestroy(renderer, burstFadeDuration);
        }

        private void ChopShockwave(Vector3 ground)
        {
            ShockwaveBurst.Play(this, ground + Vector3.up * 0.4f, null, new ShockwaveBurst.Settings
            {
                rings = 3,
                interval = 0.12f,
                duration = 0.6f,
                maxSize = 13f,
                squash = 0.35f,
                ringColor = new Color(0.8f, 0.5f, 1f, 0.85f),
                flashColor = new Color(0.75f, 0.45f, 1f, 0.28f), // 화면 전체 번쩍임은 점검 후 약하게(0.45 → 0.28)
                flashDuration = 0.3f,
                sortingOrder = 55,
            });
        }

        // ---- 그리기 도우미 ----

        private SpriteRenderer CreateAnchoredRenderer(string name, Vector3 position, int sortingOrder)
        {
            var root = new GameObject(name).transform;
            root.position = position;
            var art = new GameObject("Art").transform;
            art.SetParent(root, false);
            var renderer = art.gameObject.AddComponent<SpriteRenderer>();
            if (visualRenderer != null) renderer.sortingLayerID = visualRenderer.sortingLayerID;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        // 임포트 PPU/기준점과 상관없이 pixelsPerUnit 크기로 그리고, anchorPixel(아래 왼쪽에서 잰 픽셀)이 부모 위치에 오게 한다.
        private static void SetAnchoredFrame(SpriteRenderer renderer, Sprite frame, Vector2 anchorPixel, float pixelsPerUnit)
        {
            renderer.sprite = frame;
            float scale = frame.pixelsPerUnit / pixelsPerUnit;
            renderer.transform.localScale = new Vector3(scale, scale, 1f);
            Vector2 offsetPixels = frame.pivot - anchorPixel;
            if (renderer.flipX) offsetPixels.x = -offsetPixels.x;
            renderer.transform.localPosition = offsetPixels / pixelsPerUnit;
        }

        // 그림 한가운데를 부모 위치에 두고 width x height(유닛)로 늘여 그린다. degrees만큼 돌린다.
        private static void SetStretchedFrame(SpriteRenderer renderer, Sprite frame, float width, float height, float degrees)
        {
            renderer.sprite = frame;
            Vector2 sizeUnits = frame.rect.size / frame.pixelsPerUnit;
            var scale = new Vector3(width / Mathf.Max(0.01f, sizeUnits.x), height / Mathf.Max(0.01f, sizeUnits.y), 1f);
            renderer.transform.localScale = scale;
            renderer.transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            Vector2 offset = (frame.pivot - frame.rect.size * 0.5f) / frame.pixelsPerUnit;
            if (renderer.flipX) offset.x = -offset.x;
            if (renderer.flipY) offset.y = -offset.y;
            offset = new Vector2(offset.x * scale.x, offset.y * scale.y);
            renderer.transform.localPosition = Quaternion.Euler(0f, 0f, degrees) * offset;
        }

        private IEnumerator FadeAndDestroy(SpriteRenderer renderer, float fadeDuration)
        {
            for (float t = 0f; t < fadeDuration && renderer != null; t += Time.deltaTime)
            {
                renderer.color = new Color(1f, 1f, 1f, 1f - t / fadeDuration);
                yield return null;
            }
            if (renderer != null) Destroy(renderer.transform.parent.gameObject);
        }

        private IEnumerator ResetCameraSmoothing(CameraFollow cameraFollow)
        {
            yield return new WaitForSeconds(cameraReturnSmoothTime * 2f);
            if (cameraFollow != null) cameraFollow.ResetSmoothTime();
        }

        // 땅(ground) 좌우 halfWidth, 위로 height 안에 몸이 걸친 몬스터를 한 번씩 친다. 하나라도 맞으면 true.
        private bool DamageArea(Vector3 ground, float halfWidth, float height, float multiplier)
        {
            Vector2 center = new Vector2(ground.x, ground.y + height / 2f - 0.5f);
            Vector2 size = new Vector2(halfWidth * 2f, height + 1f);
            var hit = new HashSet<Monster>();
            foreach (var col in Physics2D.OverlapBoxAll(center, size, 0f))
            {
                var monster = col.GetComponentInParent<Monster>();
                if (monster == null || monster.IsDead || !hit.Add(monster)) continue;
                character.DealDamage(monster, multiplier, isSkill: true);
            }
            return hit.Count > 0;
        }
    }
}
