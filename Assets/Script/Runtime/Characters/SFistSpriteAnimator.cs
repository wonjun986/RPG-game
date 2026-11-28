namespace Aethoria.Characters
{
    // S스킬(어둠의 주먹) 모션. Resources/Art/Necrosia/SFist 6장(낫은 뒤쪽 손에 들고 앞쪽 손으로 내지른다):
    // 1~2 주먹에 어둠을 모으며 당김 → 3 내질러 어둠이 터져 나감(발사, 주먹이 날아간다) → 4 뻗은 자세 유지 →
    // 5~6 남은 어둠이 흩어지며 거두고 대기 자세로(방향키·점프로 끊을 수 있다).
    public class SFistSpriteAnimator : SkillMotionSpriteAnimator
    {
        protected override void Configure()
        {
            resourcesPath = "Art/Necrosia/SFist";
            frameDurations = new[] { 0.07f, 0.09f, 0.05f, 0.08f, 0.06f, 0.07f };
            impactFrame = 2;
            recoveryFrom = 4;
            // 6번째 장(대기 자세)의 머리 장식~부츠 키(원본 px).
            bodyPixelHeight = 275f;
            bodyTargetHeight = 1.45f;
            ghostOnImpact = false;
        }
    }
}
