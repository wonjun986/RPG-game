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

        private static SfxPlayer instance;
        private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        private AudioSource source;

        public static void Play(string resourcePath, float volume = 1f)
        {
            if (!cache.TryGetValue(resourcePath, out var clip))
            {
                clip = Resources.Load<AudioClip>(resourcePath);
                if (clip == null) Debug.LogWarning($"Aethoria: 효과음을 찾을 수 없음 ({resourcePath})");
                cache[resourcePath] = clip;
            }
            if (clip == null) return;
            GetInstance().source.PlayOneShot(clip, volume * Aethoria.Save.GameSettings.SfxVolume);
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
            GetInstance().source.PlayOneShot(clip, volume * Aethoria.Save.GameSettings.SfxVolume);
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
