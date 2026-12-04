using UnityEngine;

namespace Aethoria.Combat
{
    // 데미지 계산식(DamageCalculation.md). 비율식 기반:
    //   최종 = 기본 데미지 x 스킬 배수 x 리듬 판정 배수 x 크리티컬 배수 + 랜덤(-1~+1)
    // 기본 데미지만 여기서 구하고, 배수들은 부르는 쪽(Character.DealDamage, RhythmBattleUI)이 곱한 뒤 Finish로 마무리한다.
    // 약점(속성) 배수는 아직 속성 시스템이 없어 적용하지 않는다(항상 x1.0).
    public static class CombatMath
    {
        public static float RollVariance(float min = 0.9f, float max = 1.1f)
        {
            return Random.Range(min, max);
        }

        // 1단계 기본 데미지 = (공격력 - 방어력) x 0.7 + 5, 반올림.
        // 공격력이 방어력 이하(음수)면 5로 친다.
        public static float BaseDamage(float attackerAttack, float defenderDefense)
        {
            return Mathf.Round(Mathf.Max(0f, attackerAttack - defenderDefense) * 0.7f + 5f);
        }

        // ── 몬스터 → 플레이어 (2026-12-02) ──
        // 방어력을 공격력에서 빼던 방식은 방어력이 조금만 올라도 고정값 5만 남아 보스가 약해지고, 반대로 방어력이
        // 쓸모없어지는 문제가 있었다. 플레이어가 받는 피해는 공격력으로 원래 피해를 만든 뒤 방어력 비율로 줄인다.
        //   원래 피해 = 공격력 x 0.7 + 5,  받는 피해 = 원래 피해 x DefenseFactor(방어력)
        // DefenseFactor = 100 / (100 + 방어력 x 2.5): 방어력 20이면 67%, 40이면 50%, 80이면 33%만 받는다(0이 되지 않는다).
        public const float DefenseWeight = 2.5f;
        public static float DefenseFactor(float defense) => 100f / (100f + Mathf.Max(0f, defense) * DefenseWeight);

        public static float IncomingBase(float attackerAttack, float defenderDefense)
        {
            return Mathf.Max(1f, (Mathf.Max(0f, attackerAttack) * 0.7f + 5f) * DefenseFactor(defenderDefense));
        }

        public static float IncomingDamage(float attackerAttack, float defenderDefense)
        {
            return Finish(IncomingBase(attackerAttack, defenderDefense));
        }

        // 배수를 다 곱한 데미지에 랜덤(-1~+1)을 더하고 반올림한다. 최소 1.
        public static float Finish(float damage)
        {
            return Mathf.Max(1f, Mathf.Round(damage + Random.Range(-1, 2)));
        }

        // 배수 없는(x1.0) 일반 타격 한 번. 몬스터 공격은 리듬 판정과 무관하게 항상 GOOD(x1.0)이다.
        public static float PhysicalDamage(float attackerAttack, float defenderDefense)
        {
            return Finish(BaseDamage(attackerAttack, defenderDefense));
        }

        // 마법 공격 피해 = (마력 - 방어력 x 0.5) x 랜덤(0.9~1.1)
        public static float MagicalDamage(float attackerMagic, float defenderDefense)
        {
            return Mathf.Max(1f, attackerMagic - defenderDefense * 0.5f) * RollVariance();
        }
    }
}
