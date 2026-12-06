using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Save;
using Aethoria.Monsters;
using Aethoria.Bootstrap;
using Aethoria.Fx;

namespace Aethoria.Characters
{
    // S = 어둠의 주먹. 앞쪽 손에 어둠을 모았다가 내질러, 전방으로 거대한 어둠의 주먹을 날려 경로상의 몬스터를 모두 강타한다.
    // 주먹은 모션(SFistSpriteAnimator)이 내지르는 장에 맞춰 손끝에서 날아가고, 효과음·화면 흔들림도 그 순간에 난다.
    // 처음 맞힌 순간 짧은 히트스톱을 건다(관통하며 여러 마리를 맞혀도 한 번만).
    [RequireComponent(typeof(Character))]
    [RequireComponent(typeof(CharacterMovement2D))]
    [RequireComponent(typeof(SFistSpriteAnimator))]
    public class CharacterSkillS : MonoBehaviour, ISkillCooldownReset
    {
        [SerializeField] private float manaCost = 5f;
        [SerializeField] private float cooldown = 4f;
        [SerializeField] private float damageMultiplier = 1.0f;
        [SerializeField] private float travelDistance = 5f;
        [SerializeField] private float travelDuration = 0.3f;
        [SerializeField] private float hitRadius = 0.7f;
        [SerializeField] private string fistEffectPath = "Art/Effects/DarkFist";
        [SerializeField] private Vector2 launchOffset = new Vector2(1.0f, 0.85f); // 내지른 손끝(앞쪽, 높이)
        [SerializeField] private float hitStop = 0.05f;

        private Character character;
        private CharacterMovement2D movement;
        private SFistSpriteAnimator motion;

        private float cooldownRemaining;

        public float CooldownRemaining => cooldownRemaining;
        public float Cooldown => cooldown;
        public float ManaCost => manaCost;

        public void ResetCooldown() => cooldownRemaining = 0f;

        private void Awake()
        {
            character = GetComponent<Character>();
            movement = GetComponent<CharacterMovement2D>();
            motion = GetComponent<SFistSpriteAnimator>();
        }

        private void Update()
        {
            if (cooldownRemaining > 0f)
            {
                cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
            }

            if (movement.IsInputLocked) return;

            var keyboard = Keyboard.current;
            if (keyboard != null && KeyBindings.Pressed(GameAction.SkillS))
            {
                TryUseSkill();
            }
        }

        private void TryUseSkill()
        {
            if (character.IsCombatLocked) return;
            if (!SkillBook.Allows(this, "S")) return; // 아직 익히지 않은 스킬(SkillBook)
            if (!movement.IsGrounded) return; // 공중에서는 공격과 스킬을 쓸 수 없다
            if (cooldownRemaining > 0f) return;
            if (!character.TrySpendMana(manaCost)) return;

            cooldownRemaining = cooldown;
            Vector2 direction = movement.FacingDirection.x < 0f ? Vector2.left : Vector2.right;
            // 주먹은 내지르는 장(발사 순간)에 맞춰 날아간다.
            motion.Play(direction, () =>
            {
                SfxPlayer.Play(SfxPlayer.SkillS);
                var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
                follow?.Shake(0.1f, 0.05f);
                StartCoroutine(FistPunchRoutine(direction));
            });
        }

        // 캐릭터는 그 자리에 있고, 주먹만 날아가면서 맞은 몬스터를 전부(관통) 때린다.
        private IEnumerator FistPunchRoutine(Vector2 direction)
        {
            Vector2 start = (Vector2)transform.position + new Vector2(direction.x * launchOffset.x, launchOffset.y);
            Vector2 end = start + direction * travelDistance;

            var fist = FlipbookSpriteEffect.Create("DarkFist", fistEffectPath, start, travelDuration / 8f, loop: false);
            fist.GetComponent<SpriteRenderer>().flipX = direction.x < 0f;
            var alreadyHit = new HashSet<Monster>();
            landedAny = false;

            float elapsed = 0f;
            while (elapsed < travelDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / travelDuration);
                Vector2 position = Vector2.Lerp(start, end, t);
                fist.transform.position = position;

                DealDamage(position, alreadyHit);
                yield return null;
            }

            Destroy(fist.gameObject);
        }

        private void DealDamage(Vector2 point, HashSet<Monster> alreadyHit)
        {
            var hits = Physics2D.OverlapCircleAll(point, hitRadius);
            foreach (var hit in hits)
            {
                var monster = hit.GetComponent<Monster>();
                if (monster == null || monster.IsDead || !alreadyHit.Add(monster)) continue;

                character.DealDamage(monster, damageMultiplier, isSkill: true);
                if (!landedAny)
                {
                    // 첫 명중: 묵직하게 꽂히는 느낌(짧은 정지 + 흔들림). 관통하며 더 맞혀도 다시 멈추지 않는다.
                    landedAny = true;
                    HitStop.Request(hitStop, 0.15f);
                    var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
                    follow?.Shake(0.14f, 0.1f);
                }
            }
        }

        private bool landedAny;
    }
}
