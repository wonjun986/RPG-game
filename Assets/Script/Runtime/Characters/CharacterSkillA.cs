using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Save;
using Aethoria.Monsters;
using Aethoria.Bootstrap;
using Aethoria.Fx;

namespace Aethoria.Characters
{
    // A = 낫 일섬. 자루 끝을 잡고 낫을 뒤에서 앞으로 크게 휘둘러, 몸 앞쪽 일자 범위(뒤쪽 조금 포함)를 벤다.
    // 타격감: 낫이 앞으로 넘어오는 장(ASkillSpriteAnimator의 타격 장)에 맞춰 판정·참격 이펙트·효과음이 한꺼번에 나고,
    // 맞혔으면 짧은 히트스톱과 화면 흔들림을 건다(헛치면 흔들림만 아주 약하게).
    // 최대 3충전(charge) 방식: 충전이 남아있는 한 연달아 재시전할 수 있고,
    // 최대치보다 모자랄 때만 충전 하나당 cooldown 시간을 들여 서서히 회복한다.
    [RequireComponent(typeof(Character))]
    [RequireComponent(typeof(CharacterMovement2D))]
    [RequireComponent(typeof(ASkillSpriteAnimator))]
    public class CharacterSkillA : MonoBehaviour, ISkillCooldownReset
    {
        [SerializeField] private float manaCost = 0f;
        [SerializeField] private int maxCharges = 3;
        [SerializeField] private float rechargeCooldown = 2f;
        // 충전과 별개로, 한 번 쓴 뒤 다시 쓰기까지 최소 간격(충전이 남아 있어도 연타로 겹쳐 쓰지 못하게).
        [SerializeField] private float useInterval = 0.5f;
        // 기본 공격 한 타(1.0, 마무리 1.5)보다 확실히 세게(2026-12-04: 0.9는 기본 공격보다 약했다). 3충전 연속 = 약 5.4배.
        [SerializeField] private float damageMultiplier = 1.8f;
        [SerializeField] private float reachForward = 3.9f;     // 몸 앞으로 닿는 거리 = 참격 그림 앞 끝(가장 크게 퍼진 장 기준)
        [SerializeField] private float reachBack = 0.6f;        // 뒤에서 앞으로 휘두르므로 등 뒤도 살짝 벤다
        [SerializeField] private float hitHeight = 2.2f;
        [SerializeField] private float hitStop = 0.06f;
        // 낫 일섬 전용 베기 궤적(뒤에서 앞으로 휘는 가로 초승달 6장). 판정 상자 폭(뒤 reachBack ~ 앞 reachForward)에 맞춰 늘린다.
        [SerializeField] private string slashEffectPath = "Art/Effects/ASlash";
        [SerializeField] private float slashEffectY = 0.95f;        // 발밑에서 궤적 가운데까지
        [SerializeField] private float slashEffectOverhang = 0.3f;  // 판정 폭보다 이만큼 길게(손맛)
        [SerializeField] private float slashFrameTime = 0.04f;
        // 전용 그림이 없을 때: 차원 참격 그림을 눕혀 늘려 쓴다.
        private const string FallbackSlashPath = "Art/Effects/VoidSlash";
        [SerializeField] private float slashEffectHeight = 2.6f;
        [SerializeField] private float slashEffectStretch = 1.6f;
        private Sprite slashFirstFrame;

        private Character character;
        private CharacterMovement2D movement;
        private ASkillSpriteAnimator skillAnimator;

        private int currentCharges;
        private float rechargeTimer;
        private float nextUseTime;

        public int CurrentCharges => currentCharges;
        public int MaxCharges => maxCharges;
        public float RechargeRemaining => rechargeTimer;
        public float RechargeCooldown => rechargeCooldown;
        public float ManaCost => manaCost;

        public void ResetCooldown()
        {
            currentCharges = maxCharges;
            rechargeTimer = 0f;
            nextUseTime = 0f;
        }

        private void Awake()
        {
            character = GetComponent<Character>();
            movement = GetComponent<CharacterMovement2D>();
            skillAnimator = GetComponent<ASkillSpriteAnimator>();

            currentCharges = maxCharges;
        }

        private void Update()
        {
            if (currentCharges < maxCharges)
            {
                rechargeTimer -= Time.deltaTime;
                if (rechargeTimer <= 0f)
                {
                    currentCharges++;
                    rechargeTimer = currentCharges < maxCharges ? rechargeCooldown : 0f;
                }
            }

            if (movement.IsInputLocked) return;

            var keyboard = Keyboard.current;
            if (keyboard != null && KeyBindings.Pressed(GameAction.SkillA))
            {
                TryUseSkill();
            }
        }

        private void TryUseSkill()
        {
            if (character.IsCombatLocked) return;
            if (!SkillBook.Allows(this, "A")) return; // 아직 익히지 않은 스킬(SkillBook)
            if (!movement.IsGrounded) return; // 공중에서는 공격과 스킬을 쓸 수 없다
            if (currentCharges <= 0) return;
            if (Time.time < nextUseTime) return; // 자체 쿨타임(useInterval)
            if (!character.TrySpendMana(manaCost)) return;

            if (currentCharges == maxCharges) rechargeTimer = rechargeCooldown;
            currentCharges--;
            nextUseTime = Time.time + useInterval;

            float facing = movement.FacingDirection.x < 0f ? -1f : 1f;
            // 휘두르는 소리는 가장 큰 순간이 앞에서 약 0.2초 뒤라, 휘두르기 시작할 때 틀어 타격 장과 맞춘다.
            SfxPlayer.Play(SfxPlayer.SkillA);
            // 판정은 모션의 타격 장(낫이 앞으로 넘어오는 순간)에 맞춘다.
            skillAnimator.Play(movement.FacingDirection, () => Impact(facing));
        }

        private void Impact(float facing)
        {
            SpawnSlashEffect(facing);

            Rect box = HitBox(facing);
            var hits = Physics2D.OverlapBoxAll(box.center, box.size, 0f);
            int landed = 0;
            foreach (var hit in hits)
            {
                var monster = hit.GetComponent<Monster>();
                if (monster == null || monster.IsDead) continue;
                character.DealDamage(monster, damageMultiplier, isSkill: true);
                landed++;
            }

            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (landed > 0)
            {
                // 묵직한 한 방: 아주 짧게 멈췄다가, 여러 마리를 베면 조금 더 세게 흔든다.
                HitStop.Request(hitStop, 0.15f);
                follow?.Shake(0.16f, Mathf.Min(0.16f, 0.09f + 0.02f * landed));
            }
            else
            {
                follow?.Shake(0.08f, 0.035f);
            }
        }

        // 뒤에서 앞으로 크게 휘두른 참격: 몸 앞쪽으로 길게 뻗은 초승달(차원 참격 그림을 옆으로 늘려 쓴다).
        private void SpawnSlashEffect(float facing)
        {
            if (slashFirstFrame == null)
            {
                var frames = Resources.LoadAll<Sprite>(slashEffectPath);
                if (frames != null && frames.Length > 0) slashFirstFrame = frames[0];
            }
            if (slashFirstFrame != null)
            {
                float width = reachForward + reachBack + slashEffectOverhang;
                Vector2 center = (Vector2)transform.position + new Vector2(facing * (reachForward - reachBack) * 0.5f, slashEffectY);
                var slash = FlipbookSpriteEffect.Create("ASkillSlash", slashEffectPath, center, slashFrameTime, loop: false,
                    sortingOrder: FxUtil.OrderOf(this, 2));
                var slashRenderer = slash.GetComponent<SpriteRenderer>();
                slashRenderer.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(slashRenderer.sprite != null ? slashRenderer.sprite.texture : null); // 빛 궤적이라 조명과 상관없이 밝게
                float ws = width / Mathf.Max(0.01f, slashFirstFrame.bounds.size.x);
                slash.transform.localScale = new Vector3(ws * facing, ws, 1f);
                return;
            }

            // 그림 가운데를 판정 앞쪽 절반 자리에 둬서 그림 앞 끝과 판정 끝(reachForward)이 맞게 한다.
            Vector2 at = (Vector2)transform.position + new Vector2(facing * reachForward * 0.5f, 0.85f);
            var fx = FlipbookSpriteEffect.Create("ASkillSlash", FallbackSlashPath, at, 0.035f, loop: false,
                sortingOrder: FxUtil.OrderOf(this, 2));
            if (fx == null) return;
            var sr = fx.GetComponent<SpriteRenderer>();
            float h = sr != null && sr.sprite != null ? sr.sprite.bounds.size.y : 1f;
            float s = h > 0f ? slashEffectHeight / h : 1f;
            fx.transform.localScale = new Vector3(s * slashEffectStretch * facing, s * 0.85f, 1f);
        }

        // 몸 가운데 높이를 기준으로 앞쪽 reachForward, 뒤쪽 reachBack까지 이어진 상자.
        private Rect HitBox(float facing)
        {
            float bottom = transform.position.y - 0.2f;
            float front = transform.position.x + facing * reachForward;
            float back = transform.position.x - facing * reachBack;
            return Rect.MinMaxRect(Mathf.Min(front, back), bottom, Mathf.Max(front, back), bottom + hitHeight);
        }

        private void OnDrawGizmosSelected()
        {
            float facing = movement != null && movement.FacingDirection.x < 0f ? -1f : 1f;
            Rect box = HitBox(facing);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
