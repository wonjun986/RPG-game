namespace Aethoria.Characters
{
    // E스킬(사슬 결계) 네크로시아 모션. Resources/Art/Necrosia/ESeal 12장(두 부츠 가운데 기준):
    //  1 대기 → 2~3 낫을 두 손으로 치켜듦 → 4 머리 위 가장 높이 → 5~6 내리꽂으며 웅크림 →
    //  7 낫을 바닥에 꽂음(결계가 펼쳐진다) → 8 꽂은 채 앞쪽 손을 펼쳐 마력을 퍼뜨림 → 9 마력이 맥동 →
    //  10 낫을 뽑으며 일어섬 → 11~12 대기 자세로(방향키·점프로 끊을 수 있다).
    // 그림이 없으면 CharacterSkillE가 예전 앉는 동작(ESkill)을 대신 쓴다.
    public class ESealSpriteAnimator : SkillMotionSpriteAnimator
    {
        public const string Path = "Art/Necrosia/ESeal";
        public const int PlantFrame = 6;

        protected override void Configure()
        {
            resourcesPath = Path;
            //                       1     2     3     4     5     6     7(꽂음) 8     9     10    11    12
            frameDurations = new[] { 0.04f, 0.05f, 0.05f, 0.08f, 0.04f, 0.04f, 0.12f, 0.08f, 0.08f, 0.06f, 0.05f, 0.05f };
            impactFrame = PlantFrame;
            recoveryFrom = 9;
            bodyPixelHeight = 257f; // 1번째 장 기준, 대기 모션과 나란히 놓고 머리·부츠 높이를 맞춘 값
            bodyTargetHeight = 1.45f;
            ghostOnImpact = false;
            crossfade = 0.03f;
        }
    }
}
