using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Save;
using Aethoria.Bootstrap;
using Aethoria.Fx;
using Aethoria.Monsters;

namespace Aethoria.Characters
{
    // Z = 기본 공격. 낫이 휘둘러지는 호의 안쪽(몸 앞부터 칼날 끝까지, 발밑부터 머리 위까지) 상자 안에 있는 몬스터를 때린다.
    //
    // 연속기(UseCombo) 3연타: 1타 파고들며 올려베기(AttackRise) → 2타 한 바퀴 회전 베기(AttackSpin) →
    // 3타 뛰어올라 내려찍기(AttackSmash, 마무리: 끊어 멈춤·큰 흔들림). 매 타마다 앞으로 조금 파고든다(CharacterMovement2D.LungeX).
    // 각 타가 거의 끝나 갈 때나 끝난 직후 잠깐(ComboWindow) 안에 누르면 다음 타로 이어지고, 늦으면 다시 1타부터.
    // 피해는 칼날이 닿는 프레임에 들어간다(누르는 순간이 아니라). UseCombo를 끄면 예전 한 동작 공격(Attack 8프레임)으로 돌아간다.
    [RequireComponent(typeof(Character))]
    [RequireComponent(typeof(CharacterMovement2D))]
    [RequireComponent(typeof(AttackSpriteAnimator))]
    public class CharacterAttack2D : MonoBehaviour
    {
        // 공격 시트(캔버스 키 364px → 1.5유닛, 발 기준점 x 264)에서 칼날 호가 몸 앞 약 1.1유닛, 발밑 0.1~1.3유닛 높이를 감싼다.
        // 손맛을 위해 칼날 끝보다 0.5유닛쯤 더 멀리까지 닿게 한다. 값은 발 기준점(바라보는 쪽이 +x)에서 잰 거리.
        // 연속기로 바꾸며 범위를 넓혔다: 낫을 머리 위에서 내려치고 X자로 크게 베는 그림이라 앞쪽 2.3유닛, 머리 위 1.9유닛까지,
        // 몸 바로 뒤(-0.2)에 붙은 적도 맞는다.
        [SerializeField] private float attackNear = -0.2f;
        [SerializeField] private float attackFar = 2.3f;
        [SerializeField] private float attackBottom = -0.1f;
        [SerializeField] private float attackTop = 1.9f;
        // 공격 모션(AttackSpriteAnimator, 0.35초) 길이와 맞춰 둔다. 모션이 끝나자마자 다음 공격이 나간다.
        [SerializeField] private float cooldown = 0.35f;
        // 기본 공격이 몬스터를 맞혔을 때만 찬다(허공에 휘두르면 0). 한 번 휘두를 때 여러 마리를 맞혀도 한 번만.
        [SerializeField] private float manaRestoreOnAttack = 7f;

        // ---- 연속기 ----
        public static bool UseCombo = true;
        // 튜토리얼: 공격을 배우기 전까지는 기본 공격이 나가지 않는다(대사를 넘기는 Z로 공격이 나가지 않게).
        public static bool AttackSealed;

        // 각 타: 그림 폴더, 선 자세 키(px, 정수리~부츠), 길이, 타격 시각, 피해 배율, 판정 상자(발 기준점에서 앞쪽 +x),
        // 앞으로 파고드는 거리와 시간(시작 시각~끝 시각).
        private struct ComboStep
        {
            public string Clip;
            public float StandPixels, Duration, HitTime, Damage;
            public float Near, Far, Bottom, Top;
            public float LungeDistance, LungeFrom, LungeTo;
            public bool Finisher;
            public ComboFx[] Effects;
        }

        // 한 타에 붙는 이펙트: 시작 후 Time초에 발 기준점에서 Offset(앞쪽 +x) 자리에 Height 키로 한 번 재생한다.
        private struct ComboFx
        {
            public string Path;
            public float Time, Height, FrameTime;
            public Vector2 Offset;
        }

        // 선 자세의 키를 대기 모션의 같은 키(약 1.53유닛)로 보이게 맞춘다.
        private const float StandTargetHeight = 1.53f;
        private static readonly ComboStep[] Steps =
        {
            // 1타 올려베기(6장 × 0.06초): 3번째 장에서 낫이 아래에서 위로 쓸어 올라간다. 머리 위까지 벤다.
            new ComboStep { Clip = "Art/Necrosia/AttackRise", StandPixels = 256f, Duration = 0.36f, HitTime = 0.12f, Damage = 1f,
                Near = -0.3f, Far = 2.2f, Bottom = -0.1f, Top = 2.6f, LungeDistance = 0.45f, LungeFrom = 0.03f, LungeTo = 0.15f,
                Effects = new[]
                {
                    // 아래 뒤에서 위 앞으로 쓸어 올리는 초승달(가장 밝은 3번째 장이 타격 순간에 오게).
                    new ComboFx { Path = "Art/Effects/ComboRiseSlash", Time = 0.07f, Height = 2.1f, FrameTime = 0.035f, Offset = new Vector2(0.95f, 1.15f) },
                } },
            // 2타 한 바퀴 회전 베기(6장 × 0.07초): 2~3번째 장에서 등을 돌리며 돌고, 4번째 장에서 앞을 가로로 벤다.
            // 몸 둘레를 도는 베기라 등 뒤에 붙은 적도 맞는다.
            new ComboStep { Clip = "Art/Necrosia/AttackSpin", StandPixels = 256f, Duration = 0.42f, HitTime = 0.21f, Damage = 1f,
                Near = -1.5f, Far = 2.2f, Bottom = -0.1f, Top = 1.8f, LungeDistance = 0.35f, LungeFrom = 0.05f, LungeTo = 0.25f,
                Effects = new[]
                {
                    // 허리 둘레의 납작한 고리(가장 밝은 5번째 장이 앞을 베는 순간에 오게). 그림 폭 약 3.6유닛.
                    new ComboFx { Path = "Art/Effects/ComboSpinRing", Time = 0.07f, Height = 1.62f, FrameTime = 0.035f, Offset = new Vector2(0.2f, 0.9f) },
                } },
            // 3타 뛰어올라 내려찍기(6장 × 0.08초): 4번째 장에서 내려긋고 5번째 장에서 앞쪽 바닥을 찍는다(마무리).
            new ComboStep { Clip = "Art/Necrosia/AttackSmash", StandPixels = 257f, Duration = 0.48f, HitTime = 0.32f, Damage = 1.5f,
                Near = -0.2f, Far = 2.6f, Bottom = -0.1f, Top = 2.4f, LungeDistance = 0.6f, LungeFrom = 0.06f, LungeTo = 0.3f,
                Finisher = true,
                Effects = new[]
                {
                    // 머리 위에서 앞쪽 바닥까지 내려긋는 궤적(아래 끝이 낫이 바닥을 찍는 자리) → 그 자리에서 바닥 충격.
                    new ComboFx { Path = "Art/Effects/ComboSmashSlash", Time = 0.2f, Height = 2.6f, FrameTime = 0.045f, Offset = new Vector2(1.05f, 0f) },
                    new ComboFx { Path = "Art/Effects/ComboImpact", Time = 0.31f, Height = 1.85f, FrameTime = 0.05f, Offset = new Vector2(1.05f, 0f) },
                } },
        };
        // 후딜: 동작의 이 비율이 지나면 제자리 묶임이 풀리고 다음 공격·이동으로 끊을 수 있다(남은 프레임은 건너뛴다).
        private const float RecoveryCancelAt = 0.8f;
        private const float ComboBufferFrom = 0.55f;  // 한 타 재생이 이만큼(비율) 지나면 다음 입력을 미리 받아 둔다
        private const float ComboWindow = 0.35f;      // 한 타가 끝난 뒤 이 시간 안에 누르면 다음 타로 이어진다
        private const float FinisherHitStop = 0.07f;
        private const float FinisherRecovery = 0.15f; // 3타 뒤 후딜(동작이 끝난 뒤 다음 공격까지)

        // ---- 공중 공격: 공중제비를 돌며 낫으로 몸 둘레를 원형으로 베는 회전 베기(JumpAttack 8프레임) ----
        // 1번 준비 → 2~7번 한 바퀴 회전(보랏빛 원형 베기 고리) → 8번 마무리. 점프 한 번에 한 번만 쓸 수 있고,
        // 쓰는 순간 살짝 떠올라 체공감을 준다. 땅에 닿으면 그 자리에서 끝난다.
        private const string AirClip = "Art/Necrosia/JumpAttack";
        // 캔버스(346px, 회전 중심이 캔버스 한가운데)를 이 키로 맞추면 대기 모션과 얼굴·몸 크기가 같다(특징점 매칭으로 잼).
        private const float AirCanvasPixels = 346f;
        private const float AirCanvasHeight = 1.76f;
        private const float AirDuration = 0.48f;          // 8프레임 × 0.06초
        private static readonly float[] AirHitTimes = { 0.12f, 0.24f, 0.36f }; // 고리가 보이는 3·5·7번째 프레임
        private const float AirDamage = 0.6f;
        private const float AirLift = 3f;                 // 쓰는 순간 최소 상승 속도
        // 2026-11-30 사거리 확장: 몸의 회전 고리(반지름 약 0.8유닛) 바깥을 큰 낫 궤적(ASlash) 세 개가 한 바퀴 휘감는다.
        // 판정은 그 궤적 바깥 끝까지(예전 1.15).
        private const float AirRadius = 1.4f;
        private const string AirSlashPath = "Art/Effects/ASlash";
        private const float AirSlashRadius = 1.0f;        // 회전 중심에서 궤적 가운데까지
        private const float AirSlashWidth = 2.0f;         // 궤적 한 개의 가로 길이(원의 1/3쯤을 덮는다)
        private const float AirSlashFrameTime = 0.035f;
        // 타격마다 궤적이 놓이는 각도(오른쪽을 볼 때, 0° = 앞, 90° = 위). 앞으로 도는 공중제비 방향으로 위 → 앞 아래 → 뒤 아래.
        private static readonly float[] AirSlashAngles = { 90f, -30f, 210f };
        private const float AirCenterHeight = 0.75f;      // 발 기준점에서 회전 중심까지(CharacterArtPostprocessor의 JumpAttack 기준점과 맞춤)

        private bool airAttackUsed;

        private Character character;
        private CharacterMovement2D movement;
        private AttackSpriteAnimator attackAnimator;

        private float cooldownRemaining;
        private int comboStep;            // 다음에 나갈 타(0 = 1타)
        private float comboTimer;         // 한 타가 끝난 뒤 남은 연결 시간
        private float stepElapsed;
        private float stepDuration;
        private bool bufferedNext;
        private Coroutine hitRoutine;
        private Coroutine lungeRoutine;
        private readonly System.Collections.Generic.List<Coroutine> fxRoutines = new System.Collections.Generic.List<Coroutine>();

        public float CooldownRemaining => cooldownRemaining;
        public float Cooldown => cooldown;

        private void Awake()
        {
            character = GetComponent<Character>();
            movement = GetComponent<CharacterMovement2D>();
            attackAnimator = GetComponent<AttackSpriteAnimator>();
        }

        private bool ComboReady
        {
            get
            {
                if (!UseCombo) return false;
                foreach (var step in Steps) if (!attackAnimator.HasClip(step.Clip)) return false;
                return true;
            }
        }

        private void Update()
        {
            if (cooldownRemaining > 0f)
            {
                cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
            }

            if (ComboReady) UpdateComboTimers();

            if (movement.IsInputLocked || character.IsCombatLocked) return;

            if (movement.IsGrounded && airAttackUsed)
            {
                // 착지하면 공중 공격의 남은 쿨타임을 풀어서 바로 지상 공격으로 이어 갈 수 있게 한다.
                airAttackUsed = false;
                if (cooldownRemaining > 0f && stepDuration <= 0f) cooldownRemaining = 0f;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && !AttackSealed && KeyBindings.Pressed(GameAction.Attack))
            {
                if (!movement.IsGrounded) TryAirAttack();
                else if (ComboReady) OnComboPressed();
                else TryPerformBasicAttack();
            }

            // 한 타 끝에 미리 눌러 둔 입력은 그 타가 끝나는 순간 바로 다음 타로 잇는다.
            if (ComboReady && bufferedNext && cooldownRemaining <= 0f)
            {
                bufferedNext = false;
                StartComboStep();
            }
        }

        // ---- 공중 공격 ----
        private void TryAirAttack()
        {
            if (airAttackUsed || cooldownRemaining > 0f || !attackAnimator.HasClip(AirClip)) return;
            airAttackUsed = true;
            bufferedNext = false;
            Vector2 facing = movement.FacingDirection;
            if (hitRoutine != null) StopCoroutine(hitRoutine);

            movement.LiftAtLeast(AirLift);
            attackAnimator.PlayAerialClip(AirClip, facing, AirDuration, AirCanvasPixels, AirCanvasHeight);
            SfxPlayer.Play(SfxPlayer.NecrosiaZAttack);
            cooldownRemaining = AirDuration;
            stepDuration = 0f;
            airManaGiven = false;
            hitRoutine = StartCoroutine(AirHits(facing.x < 0f ? -1f : 1f));
        }

        private IEnumerator AirHits(float side)
        {
            float elapsed = 0f;
            for (int i = 0; i < AirHitTimes.Length; i++)
            {
                float t = AirHitTimes[i];
                yield return new WaitForSeconds(t - elapsed);
                elapsed = t;
                if (movement.IsGrounded) break; // 착지하면 남은 타격도 끝(모션과 같이)
                if (t > AirHitTimes[0]) SfxPlayer.Play(SfxPlayer.NecrosiaZAttack);
                Vector2 center = (Vector2)transform.position + Vector2.up * AirCenterHeight;
                SpawnAirSlash(center, AirSlashAngles[i % AirSlashAngles.Length], side);
                HitCircle(center, AirRadius, AirDamage);
            }
            hitRoutine = null;
        }

        // 원 둘레의 angle 자리에 낫 궤적을 하나 띄운다. 궤적 그림은 위로 볼록한 초승달이라, 볼록한 쪽이 바깥을 보게
        // (angle - 90°)만큼 돌린다. 왼쪽을 보면 좌우를 뒤집는다. 벤 자리에 남는다(캐릭터를 따라다니지 않는다).
        private Sprite airSlashFirstFrame;

        private void SpawnAirSlash(Vector2 center, float angle, float side)
        {
            if (airSlashFirstFrame == null)
            {
                var frames = Resources.LoadAll<Sprite>(AirSlashPath);
                if (frames == null || frames.Length == 0) return;
                airSlashFirstFrame = frames[0];
            }
            float a = side < 0f ? 180f - angle : angle;
            float rad = a * Mathf.Deg2Rad;
            Vector2 at = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * AirSlashRadius;
            var fx = FlipbookSpriteEffect.Create("AirSlash", AirSlashPath, at, AirSlashFrameTime, loop: false, sortingOrder: FxUtil.OrderOf(this, 2));
            if (fx == null) return;
            var sr = fx.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            float s = AirSlashWidth / Mathf.Max(0.01f, airSlashFirstFrame.bounds.size.x);
            fx.transform.localScale = new Vector3(s * side, s, 1f);
            fx.transform.rotation = Quaternion.Euler(0f, 0f, a - 90f);
        }

        // 공중 공격은 세 번 베지만 마나는 처음 맞힌 한 번만 찬다.
        private bool airManaGiven;

        private void HitCircle(Vector2 center, float radius, float multiplier)
        {
            foreach (var hit in Physics2D.OverlapCircleAll(center, radius))
            {
                var monster = hit.GetComponent<Monster>();
                if (monster == null || monster.IsDead) continue;
                character.DealDamage(monster, multiplier, isSkill: false);
                if (!airManaGiven)
                {
                    airManaGiven = true;
                    character.RestoreMana(manaRestoreOnAttack);
                }
            }
        }

        // ---- 예전 한 동작 공격 ----
        private void TryPerformBasicAttack()
        {
            if (cooldownRemaining > 0f) return;
            if (!movement.IsGrounded) return; // 공중에서는 공격과 스킬을 쓸 수 없다

            cooldownRemaining = cooldown;
            PerformBasicAttack();
        }

        private void PerformBasicAttack()
        {
            attackAnimator.Play(movement.FacingDirection);
            SfxPlayer.Play(SfxPlayer.NecrosiaZAttack);
            HitBox(movement.FacingDirection, 1f);
        }

        // ---- 연속기 ----
        private void UpdateComboTimers()
        {
            if (stepDuration > 0f) stepElapsed += Time.deltaTime;
            if (cooldownRemaining <= 0f && comboStep != 0 && !bufferedNext)
            {
                comboTimer -= Time.deltaTime;
                if (comboTimer <= 0f) comboStep = 0; // 늦었다 — 다음은 다시 1타부터
            }
        }

        private void OnComboPressed()
        {
            if (cooldownRemaining > 0f)
            {
                // 한 타 후반에 누르면 이어지게 받아 둔다(마무리 타 도중의 입력은 버린다).
                if (comboStep != 0 && stepDuration > 0f && stepElapsed >= stepDuration * ComboBufferFrom) bufferedNext = true;
                return;
            }
            StartComboStep();
        }

        private void StartComboStep()
        {
            if (!movement.IsGrounded) return; // 공중에서는 공격과 스킬을 쓸 수 없다
            Vector2 facing = movement.FacingDirection;
            var step = Steps[comboStep];
            // 마무리(3타)는 웅크렸다 뛰어오르는 준비 동작이라 휘두르는 소리를 내려찍는 순간(StepHit)에 한 번만 낸다.
            if (!step.Finisher) SfxPlayer.Play(SfxPlayer.NecrosiaZAttack);
            if (hitRoutine != null) StopCoroutine(hitRoutine);

            // 마무리(3타)는 끝자락을 끊지 못하고 끝까지 내려찍은 뒤, 잠깐(FinisherRecovery) 다음 공격이 나가지 않는다.
            float root = step.Finisher ? step.Duration : step.Duration * RecoveryCancelAt;
            attackAnimator.PlayClip(step.Clip, facing, step.Duration, step.StandPixels, StandTargetHeight, root);
            stepDuration = step.Duration;
            cooldownRemaining = step.Finisher ? step.Duration + FinisherRecovery : step.Duration * RecoveryCancelAt;
            hitRoutine = StartCoroutine(StepHit(step, facing));
            StartLunge(step, facing);
            if (step.Effects != null)
                foreach (var fx in step.Effects) fxRoutines.Add(StartCoroutine(PlayComboFx(fx, facing)));

            comboStep = (comboStep + 1) % Steps.Length;
            comboTimer = ComboWindow;
            stepElapsed = 0f;
        }

        // 대시 등으로 공격을 끊을 때: 아직 안 들어간 타격과 미리 받아 둔 다음 입력을 버리고, 바로 다시 공격할 수 있게 한다.
        // 연속기 단계는 그대로 둬서 대시 직후 Z를 누르면 이어지던 타로 나간다(연결 시간 안이라면).
        public void CancelAttack()
        {
            if (hitRoutine != null) { StopCoroutine(hitRoutine); hitRoutine = null; }
            StopLunge();
            StopComboFx();
            bufferedNext = false;
            cooldownRemaining = 0f;
            stepDuration = 0f;
        }

        private IEnumerator StepHit(ComboStep step, Vector2 facing)
        {
            yield return new WaitForSeconds(step.HitTime);
            bool landed = HitBox(facing, step.Damage, step.Near, step.Far, step.Bottom, step.Top);
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (step.Finisher)
            {
                // 마무리: 바닥을 찍는 순간 화면이 울리고, 맞았으면 짧게 끊어 멈춘다.
                SfxPlayer.Play(SfxPlayer.NecrosiaZAttack);
                follow?.Shake(0.18f, landed ? 0.16f : 0.09f);
                if (landed) HitStop.Request(FinisherHitStop, 0.15f);
            }
            else if (landed)
            {
                follow?.Shake(0.07f, 0.04f);
            }
            hitRoutine = null;
        }

        // 앞으로 파고들기: LungeFrom~LungeTo 동안 LungeDistance만큼 미끄러지듯 나간다(벽·몬스터 몸에는 막힌다).
        private void StartLunge(ComboStep step, Vector2 facing)
        {
            StopLunge();
            if (step.LungeDistance <= 0f || step.LungeTo <= step.LungeFrom) return;
            lungeRoutine = StartCoroutine(LungeRoutine(step, facing.x < 0f ? -1f : 1f));
        }

        private IEnumerator LungeRoutine(ComboStep step, float side)
        {
            yield return new WaitForSeconds(step.LungeFrom);
            movement.LungeX = side * step.LungeDistance / (step.LungeTo - step.LungeFrom);
            yield return new WaitForSeconds(step.LungeTo - step.LungeFrom);
            movement.LungeX = 0f;
            lungeRoutine = null;
        }

        private void StopLunge()
        {
            if (lungeRoutine != null) { StopCoroutine(lungeRoutine); lungeRoutine = null; }
            if (movement != null) movement.LungeX = 0f;
        }

        private void OnDisable()
        {
            StopLunge();
            StopComboFx();
        }

        // 아직 나오지 않은 이펙트만 취소한다(이미 재생 중인 것은 끝까지 보여 준다).
        private void StopComboFx()
        {
            foreach (var r in fxRoutines) if (r != null) StopCoroutine(r);
            fxRoutines.Clear();
        }

        // 이펙트는 벤 자리에 남는다(캐릭터를 따라다니지 않는다). 빛 그림이라 조명과 상관없이 밝게(언릿) 그린다.
        private IEnumerator PlayComboFx(ComboFx fx, Vector2 facing)
        {
            yield return new WaitForSeconds(fx.Time);
            float side = facing.x < 0f ? -1f : 1f;
            Vector2 at = (Vector2)transform.position + new Vector2(side * fx.Offset.x, fx.Offset.y);
            var effect = FlipbookSpriteEffect.Create("ComboFx", fx.Path, at, fx.FrameTime, loop: false, sortingOrder: FxUtil.OrderOf(this, 2));
            if (effect == null) yield break;
            var sr = effect.GetComponent<SpriteRenderer>(); // 첫 장은 Create 안에서 바로 들어간다
            if (sr == null || sr.sprite == null) yield break;
            sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            float s = fx.Height / Mathf.Max(0.01f, sr.sprite.bounds.size.y);
            effect.transform.localScale = new Vector3(s * side, s, 1f);
        }

        private void HitBox(Vector2 facing, float multiplier) =>
            HitBox(facing, multiplier, attackNear, attackFar, attackBottom, attackTop);

        // 발 기준점에서 바라보는 쪽으로 near~far, 위로 bottom~top 상자 안의 몬스터를 친다. 맞은 게 있으면 true.
        private bool HitBox(Vector2 facing, float multiplier, float near, float far, float bottom, float top)
        {
            float side = facing.x < 0f ? -1f : 1f;
            var center = (Vector2)transform.position + new Vector2(side * (near + far) / 2f, (bottom + top) / 2f);
            var size = new Vector2(far - near, top - bottom);
            bool landed = false;
            foreach (var hit in Physics2D.OverlapBoxAll(center, size, 0f))
            {
                var monster = hit.GetComponent<Monster>();
                if (monster == null || monster.IsDead) continue;
                character.DealDamage(monster, multiplier, isSkill: false);
                landed = true;
            }
            if (landed) character.RestoreMana(manaRestoreOnAttack);
            return landed;
        }

        private void OnDrawGizmosSelected()
        {
            var facingSource = movement != null ? movement : GetComponent<CharacterMovement2D>();
            if (facingSource == null) return;

            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(AttackBoxCenter(facingSource.FacingDirection), AttackBoxSize);
        }

        private Vector2 AttackBoxSize => new Vector2(attackFar - attackNear, attackTop - attackBottom);

        private Vector2 AttackBoxCenter(Vector2 facing)
        {
            float side = facing.x < 0f ? -1f : 1f;
            return (Vector2)transform.position + new Vector2(side * (attackNear + attackFar) / 2f, (attackBottom + attackTop) / 2f);
        }
    }
}
