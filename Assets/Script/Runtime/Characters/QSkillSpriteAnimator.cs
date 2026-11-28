namespace Aethoria.Characters
{
    // Q스킬(차원 참격) 모션. Resources/Art/Necrosia/QSkill 8장:
    // 1 대기 → 2~3 낫을 머리 위로 치켜듦 → 4 대각선으로 내려베어 허공을 찢음(타격: 균열이 열린다) → 5 내려벤 자세 →
    // 6 앞쪽 손을 뻗어 균열을 부림(참격이 쏟아지기 시작) → 7 손을 뻗은 채 유지 → 8 대기 자세로(7부터 방향키·점프로 끊는다).
    public class QSkillSpriteAnimator : SkillMotionSpriteAnimator
    {
        // 타격 장(4)에서 손을 뻗는 장(6)까지: 4번째·5번째 장 길이의 합.
        public const float ImpactToCommand = 0.05f + 0.07f;

        protected override void Configure()
        {
            resourcesPath = "Art/Necrosia/QSkill";
            frameDurations = new[] { 0.05f, 0.09f, 0.08f, 0.05f, 0.07f, 0.08f, 0.14f, 0.07f };
            impactFrame = 3;
            recoveryFrom = 6;
            // 1번째 장(대기 자세)의 머리 장식~부츠 키(원본 px).
            bodyPixelHeight = 264f;
            bodyTargetHeight = 1.45f;
            ghostOnImpact = true;
        }
    }
}
