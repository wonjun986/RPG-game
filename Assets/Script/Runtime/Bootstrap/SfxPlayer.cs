using System.Collections.Generic;
using UnityEngine;

namespace Aethoria.Bootstrap
{
    // 효과음(Resources/Audio/Sfx). 한 AudioSource로 PlayOneShot해서 여러 소리가 겹쳐도 서로 끊지 않는다.
    // 위치와 상관없이 같은 크기로 들린다(2D). 볼륨은 BgmPlayer처럼 AudioListener(전체 볼륨)를 따른다.
    public class SfxPlayer : MonoBehaviour
    {
        public const string NecrosiaZAttack = "Audio/Sfx/necrosia_z_attack";
        public const string NecrosiaDeath = "Audio/Sfx/necrosia_death";
        public const string AliasAttack = "Audio/Sfx/alias_attack";
        public const string AliasFinaleStart = "Audio/Sfx/alias_finale_start";
        public const string SandDragonRoar = "Audio/Sfx/sand_dragon_roar";

        // 아직 파일이 없는 효과음들. Assets/Resources/Audio/Sfx/에 같은 이름(.wav/.ogg)으로 넣으면 바로 나온다.
        // 파일이 없는 동안은 경로마다 경고를 한 번만 남기고 조용히 넘어간다.
        public const string NecrosiaJump = "Audio/Sfx/necrosia_jump";
        public const string NecrosiaDoubleJump = "Audio/Sfx/necrosia_double_jump"; // 없으면 점프 소리
        public const string NecrosiaDash = "Audio/Sfx/necrosia_dash";
        public const string NecrosiaHurt = "Audio/Sfx/necrosia_hurt";
        public const string SkillA = "Audio/Sfx/skill_a";   // 낫 일섬
        public const string SkillS = "Audio/Sfx/skill_s";   // 어둠의 주먹
        public const string SkillD = "Audio/Sfx/skill_d";   // 낫 부메랑
        public const string SkillW = "Audio/Sfx/skill_w";   // 악마의 손
        public const string SkillE = "Audio/Sfx/skill_e";   // 사슬 폭풍
        public const string SkillR = "Audio/Sfx/skill_r";   // 사신 강림
        public const string MonsterHit = "Audio/Sfx/monster_hit";
        public const string LevelUp = "Audio/Sfx/level_up";
        public const string PotionDrink = "Audio/Sfx/potion_drink";
        public const string ItemPickup = "Audio/Sfx/item_pickup";
        public const string QuestComplete = "Audio/Sfx/quest_complete";
        public const string PortalEnter = "Audio/Sfx/portal_enter";
        public const string RhythmHit = "Audio/Sfx/rhythm_hit";
        public const string RhythmMiss = "Audio/Sfx/rhythm_miss";
        public const string StoryImpact = "Audio/Sfx/story_impact";   // 도입 스토리 "낫이 꺾였다" 번쩍임
        public const string PigeonFlap = "Audio/Sfx/pigeon_flap";     // 엔스룸 비둘기가 날아오를 때
        public const string NpcGreet = "Audio/Sfx/npc_greet";         // 마을 NPC가 인사 모션을 할 때
        public const string FountainLoop = "Audio/Sfx/fountain_loop"; // 엔스룸 분수 물소리(반복, 가까울수록 크게)

        // ---- 보스 효과음(2026-11-30 자리만 만듦). 모두 TryPlay라 파일이 없으면 조용히 넘어간다. ----
        // 슬라임킹
        public const string SlimeCannonCharge = "Audio/Sfx/slime_cannon_charge"; // 물대포를 머금는 순간
        public const string SlimeCannonFire = "Audio/Sfx/slime_cannon_fire";     // 물대포 발사
        // 아쿠아
        public const string AquaDrillCharge = "Audio/Sfx/aqua_drill_charge";     // 드릴로 변하며 돌진 준비
        public const string AquaDrillDash = "Audio/Sfx/aqua_drill_dash";         // 드릴 돌진(가로·대각선마다)
        public const string AquaSuction = "Audio/Sfx/aqua_suction";             // 물의 소용돌이 흡입 시작
        public const string AquaTrap = "Audio/Sfx/aqua_trap";                   // 물 감옥에 가둠
        public const string AquaTrapBurst = "Audio/Sfx/aqua_trap_burst";         // 물 감옥이 터지며 튕겨 냄
        public const string AquaLance = "Audio/Sfx/aqua_lance";                 // 물의 창 일제 발사
        public const string AquaLightning = "Audio/Sfx/aqua_lightning";         // 푸른 번개 낙뢰
        public const string AquaPhaseTwo = "Audio/Sfx/aqua_phase2";             // 2페이즈 진입
        public const string AquaDefeat = "Audio/Sfx/aqua_defeat";               // 쓰러짐
        // 루나벨
        public const string LunabelBloodHand = "Audio/Sfx/lunabel_blood_hand";   // 피의 손 발사
        public const string LunabelBloodPillar = "Audio/Sfx/lunabel_blood_pillar"; // 추격하는 피의 기둥이 솟음
        public const string LunabelVortex = "Audio/Sfx/lunabel_vortex";         // 피의 소용돌이(양옆)
        public const string LunabelTornado = "Audio/Sfx/lunabel_tornado";       // 2페이즈 피의 회오리
        public const string LunabelThorn = "Audio/Sfx/lunabel_thorn";           // 피의 가시 난사(줄마다)
        public const string LunabelLaserCharge = "Audio/Sfx/lunabel_laser_charge"; // 피의 광선 모으기
        public const string LunabelLaserFire = "Audio/Sfx/lunabel_laser_fire";   // 피의 광선 발사
        public const string LunabelScytheSwing = "Audio/Sfx/lunabel_scythe_swing"; // 진홍 낫 휘두르기
        public const string LunabelScytheImpact = "Audio/Sfx/lunabel_scythe_impact"; // 낫이 땅을 찍는 순간
        public const string HillTremor = "Audio/Sfx/hill_tremor";   // 절망의 언덕 추격 중 땅울림(합성한 낮은 굉음 + 돌 부스러기 소리)
        public const string LunabelTeleport = "Audio/Sfx/lunabel_teleport";     // 차원문 순간이동
        public const string LunabelTransform = "Audio/Sfx/lunabel_transform";   // 2페이즈 변신
        public const string LunabelOrbCharge = "Audio/Sfx/lunabel_orb_charge";   // 거대 구체 모으기
        public const string LunabelOrbThrow = "Audio/Sfx/lunabel_orb_throw";     // 거대 구체 던지기
        public const string LunabelOrbBurst = "Audio/Sfx/lunabel_orb_burst";     // 거대 구체 폭발
        public const string LunabelDefeat = "Audio/Sfx/lunabel_defeat";         // 쓰러짐

        // ---- 2026-12-05 기존 효과음을 섞어 만든 보스 패턴·방 장치 소리 ----
        // 모래룡
        public const string SandDragonSlam = "Audio/Sfx/sand_dragon_slam";             // 대지 강타
        public const string SandDragonTail = "Audio/Sfx/sand_dragon_tail";             // 꼬리 대지 폭발(땅울림 0.45초 뒤 솟구침)
        public const string SandDragonBeamCharge = "Audio/Sfx/sand_dragon_beam_charge"; // 금빛 구슬 모으기
        public const string SandDragonBeam = "Audio/Sfx/sand_dragon_beam";             // 황금 브레스 발사
        public const string SandWhirlwind = "Audio/Sfx/sand_whirlwind";                // 모래 회오리가 솟음
        public const string SandDragonDefeat = "Audio/Sfx/sand_dragon_defeat";         // 모래로 허물어짐
        // 알리아스
        public const string AliasAwaken = "Audio/Sfx/alias_awaken";             // 분노 각성
        public const string AliasDarkPillar = "Audio/Sfx/alias_dark_pillar";    // 어둠 기둥 한 걸음
        public const string AliasMagicCircle = "Audio/Sfx/alias_magic_circle";  // 검의 의식 마법진
        public const string AliasSwordFall = "Audio/Sfx/alias_sword_fall";      // 마검이 떨어져 꽂힘
        public const string AliasSwordBreak = "Audio/Sfx/alias_sword_break";    // 마검을 부숨
        public const string AliasChainBind = "Audio/Sfx/alias_chain_bind";      // 처형 사슬
        public const string AliasRitualSlash = "Audio/Sfx/alias_ritual_slash";  // 처형 참격
        public const string AliasDefeat = "Audio/Sfx/alias_defeat";             // 쓰러짐
        // 슬라임킹
        public const string SlimeDefeat = "Audio/Sfx/slime_defeat";
        // 방 장치
        public const string ChestOpen = "Audio/Sfx/chest_open";
        public const string BellRing = "Audio/Sfx/bell_ring";      // 평야 돌 종
        public const string ShellChime = "Audio/Sfx/shell_chime";  // 바다 빛나는 조개
        public const string GateClose = "Audio/Sfx/gate_close";    // 전멸방 문이 닫힘
        public const string GateOpen = "Audio/Sfx/gate_open";      // 전멸방 문이 열림

        private static SfxPlayer instance;
        private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        private AudioSource source;

        // 보스 효과음이 배경음에 묻히지 않게(2026-12-07): 파일은 이미 최대 음량 근처라 조금만 키우고,
        // 나머지는 소리가 나는 동안 배경음을 잠깐 낮춰서(덕킹) 들리게 한다.
        private const float BossGain = 1.35f;
        private const float BossBgmDuck = 0.5f;
        private static readonly string[] BossPrefixes =
        {
            "Audio/Sfx/slime_", "Audio/Sfx/aqua_", "Audio/Sfx/lunabel_", "Audio/Sfx/sand_dragon",
            "Audio/Sfx/sand_whirlwind", "Audio/Sfx/alias_",
        }; // hill_tremor는 추격 내내 되풀이되는 땅울림이라 넣지 않는다(배경음이 계속 눌려 버린다).

        private static bool IsBossSfx(string resourcePath)
        {
            foreach (var prefix in BossPrefixes)
            {
                if (resourcePath.StartsWith(prefix, System.StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void PlayClip(string resourcePath, AudioClip clip, float volume)
        {
            if (IsBossSfx(resourcePath))
            {
                volume *= BossGain;
                BgmPlayer.DuckForSfx(BossBgmDuck, Mathf.Min(clip.length, 2.5f));
            }
            GetInstance().source.PlayOneShot(clip, volume * Aethoria.Save.GameSettings.SfxVolume);
        }

        public static void Play(string resourcePath, float volume = 1f)
        {
            if (!cache.TryGetValue(resourcePath, out var clip))
            {
                clip = Resources.Load<AudioClip>(resourcePath);
                if (clip == null) Debug.LogWarning($"Aethoria: 효과음을 찾을 수 없음 ({resourcePath})");
                cache[resourcePath] = clip;
            }
            if (clip == null) return;
            PlayClip(resourcePath, clip, volume);
        }

        // 파일이 있으면 틀고 true, 없으면 경고 없이 false(코드 합성 소리로 대신할 때 쓴다).
        public static bool TryPlay(string resourcePath, float volume = 1f)
        {
            if (!cache.TryGetValue(resourcePath, out var clip))
            {
                clip = Resources.Load<AudioClip>(resourcePath);
                cache[resourcePath] = clip;
            }
            if (clip == null) return false;
            PlayClip(resourcePath, clip, volume);
            return true;
        }

        private static SfxPlayer GetInstance()
        {
            if (instance != null) return instance;
            var go = new GameObject("SfxPlayer");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SfxPlayer>();
            instance.source = go.AddComponent<AudioSource>();
            instance.source.playOnAwake = false;
            instance.source.spatialBlend = 0f;
            return instance;
        }
    }
}
