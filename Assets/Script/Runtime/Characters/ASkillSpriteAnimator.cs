using UnityEngine;

namespace Aethoria.Characters
{
    // A스킬(낫 일섬) 모션. Resources/Art/Necrosia/ASkill 8장(자루 끝을 잡고 크게 휘두르는 일자 베기):
    // 1~2 준비(낫을 뒤로 당김) → 3 날이 앞으로 넘어오는 순간(타격, 낫이 뒤에 있던 자세의 잔상) →
    // 4~5 크게 뻗은 자세 유지 → 6~8 거두고 대기 자세로(방향키·점프로 끊을 수 있다).
    public class ASkillSpriteAnimator : SkillMotionSpriteAnimator
    {
        protected override void Configure()
        {
            resourcesPath = "Art/Necrosia/ASkill";
            frameDurations = new[] { 0.08f, 0.1f, 0.035f, 0.045f, 0.075f, 0.05f, 0.04f, 0.055f };
            impactFrame = 2;
            recoveryFrom = 5;
            // 1번째 장(서서 낫을 뒤로 뻗은 자세)의 머리 장식~부츠 키(원본 px).
            bodyPixelHeight = 303f;
            bodyTargetHeight = 1.45f;
            ghostOnImpact = true;
        }
    }
}
