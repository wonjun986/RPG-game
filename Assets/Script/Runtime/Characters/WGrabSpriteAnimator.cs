namespace Aethoria.Characters
{
    // W스킬(악마의 손: 움켜쥐고 내리꽂기) 네크로시아 모션. Resources/Art/Necrosia/WGrab 14장(274x323 칸, 두 부츠 가운데 기준):
    //  1 대기 → 2~3 앞쪽 손에 어둠을 모아 치켜듦 → 4~5 웅크려 내려가며 손을 내림 → 6 손바닥으로 바닥을 내려침(소환) →
    //  7 일어서며 → 8 손을 갈퀴처럼 펴서 앞으로 뻗음 → 9 주먹을 꽉 쥠(움켜쥠) → 10 어깨까지 끌어올림 →
    //  11 머리 위로 든 채 멈칫(가장 높이) → 12 아래로 잡아 내림 → 13 낮게 내리꽂음(꽂힘) → 14 대기 자세로 돌아옴.
    // 악마의 손 이펙트와 잡힌 몬스터는 CharacterSkillW가 이 장 길이(TimeBetween)에 맞춰 움직인다.
    public class WGrabSpriteAnimator : SkillMotionSpriteAnimator
    {
        public const string Path = "Art/Necrosia/WGrab";
        public const int SummonFrame = 5;  // 바닥을 내려치는 장
        public const int GrabFrame = 8;    // 주먹을 쥐는 장
        public const int LiftFrame = 9;    // 끌어올리기 시작
        public const int PeakFrame = 10;   // 가장 높이 든 장
        public const int SlamFrame = 11;   // 잡아 내리기 시작
        public const int ImpactFrame = 12; // 내리꽂힌 장

        protected override void Configure()
        {
            resourcesPath = Path;
            //                       1     2     3     4     5     6(소환) 7     8     9(쥠)  10    11(멈칫) 12    13(꽂힘) 14
            frameDurations = new[] { 0.04f, 0.04f, 0.05f, 0.04f, 0.04f, 0.08f, 0.05f, 0.06f, 0.07f, 0.08f, 0.16f, 0.06f, 0.12f, 0.08f };
            impactFrame = SummonFrame;
            recoveryFrom = 13;
            // 1번째 장(대기 자세)의 머리 장식~부츠 키(원본 px). 대기 모션과 나란히 놓고 머리·부츠 높이가 같아지게 맞췄다.
            bodyPixelHeight = 253f;
            bodyTargetHeight = 1.45f;
            ghostOnImpact = false;
            // 장 수가 넉넉해져서 섞기는 아주 짧게만(장이 바뀌는 순간의 툭 끊김만 지운다).
            crossfade = 0.03f;
        }
    }
}
