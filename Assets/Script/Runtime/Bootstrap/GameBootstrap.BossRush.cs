using UnityEngine;
using Aethoria.UI;

namespace Aethoria.Bootstrap
{
    // 보스 러시(도전 모드): 엔딩을 본 뒤 마을의 이시스에게서 시작한다([3] 보스 러시).
    // 기록(타임어택) 도전이라 보스를 쓰러뜨려도 경험치·골드·아이템 보상을 주지 않는다(StageManager, HandleMonsterDiedForDrops).
    // 보스 슬라임 → 알리아스 → 황금 모래룡 → 아쿠아 → 루나벨을 쉬지 않고 이어서 상대하고, 걸린 시간을 잰다.
    //  - 각 보스 맵은 평소 보스 맵을 그대로 짓는다(등장 연출은 이미 본 것이라 Esc로 건너뛸 수 있다). 언덕은 결전장 입구에서 시작한다.
    //  - 보스를 쓰러뜨리면 원래 열리던 포탈·마을 귀환·엔딩 대신 다음 보스로 넘어간다(TryAdvanceBossRush).
    //    사이사이에 최대 체력의 30%와 마나를 모두 채워 준다.
    //  - 쓰러지면 도전 실패. 재도전을 고르면 첫 보스부터 다시, 마을로를 고르면 그만둔다.
    //  - 다른 맵으로 나가면(뒤쪽 포탈 등) 도전은 그대로 끝난다.
    //  - 최고 기록은 이 컴퓨터에 남긴다(PlayerPrefs, 세이브 슬롯과 무관).
    public static partial class GameBootstrap
    {
        private static readonly (int Stage, string Name)[] BossRushOrder =
        {
            (PlainsStage3, "보스 슬라임"),
            (BossStage, "알리아스"),
            (RuinsStage3, "황금 모래룡"),
            (SeaArenaStage, "아쿠아"),
            (HillStage, "루나벨"),
        };

        private const float BossRushHealRatio = 0.3f;
        private const string BossRushBestKey = "Aethoria.BossRush.BestSeconds";

        private static bool bossRushActive;
        private static int bossRushIndex;
        private static bool bossRushBuilding; // 보스 러시가 맵을 짓는 중(다른 맵으로 나간 것과 구분)

        public static bool BossRushUnlocked => endingSeen;
        public static bool BossRushActive => bossRushActive;

        private static float BossRushBest => PlayerPrefs.GetFloat(BossRushBestKey, 0f);

        // 이시스의 [3] 보스 러시.
        public static void StartBossRush()
        {
            if (!BossRushUnlocked || player == null || ScreenFade.Busy) return;
            ScreenFade.Run(() =>
            {
                player.ClearMaxHpPenalty();
                player.Heal(player.MaxHp);
                player.RestoreMana(player.MaxMana);
                bossRushActive = true;
                bossRushIndex = 0;
                EnterBossRushStage();
                BossRushUI.StartTimer(BossRushBest);
            }, 0.5f, 0.3f, 0.5f);
        }

        private static void EnterBossRushStage()
        {
            var entry = BossRushOrder[bossRushIndex];
            currentStage = entry.Stage;
            if (currentStage == HillStage)
            {
                hillEscapeCleared = true;
                hillStartAtArena = true;
            }
            bossRushBuilding = true;
            BuildStage(enteringForward: true);
            bossRushBuilding = false;
            BossRushUI.ShowBanner($"보스 러시  {bossRushIndex + 1} / {BossRushOrder.Length}", entry.Name);
        }

        // 맵을 지을 때마다 부른다: 보스 러시가 지은 맵이 아니면(다른 맵으로 나갔으면) 도전을 끝낸다.
        private static void CheckBossRushLeft()
        {
            if (!bossRushActive || bossRushBuilding) return;
            bossRushActive = false;
            BossRushUI.StopTimer();
        }

        // 보스를 쓰러뜨린 뒤 원래는 포탈·마을 귀환·엔딩으로 이어지는 자리에서 부른다.
        // 보스 러시 중이면 다음 보스(또는 완주)로 넘어가고 true를 돌려준다.
        private static bool TryAdvanceBossRush()
        {
            if (!bossRushActive) return false;
            bossRushIndex++;
            if (bossRushIndex >= BossRushOrder.Length)
            {
                CompleteBossRush();
                return true;
            }

            player.Heal(player.MaxHp * BossRushHealRatio);
            player.RestoreMana(player.MaxMana);
            BossRushUI.ShowBanner("격파!", "다음 상대가 기다린다...", 1.2f);
            RunFade(EnterBossRushStage, 1.4f);
            return true;
        }

        private static void CompleteBossRush()
        {
            bossRushActive = false;
            float time = BossRushUI.StopTimer();
            float best = BossRushBest;
            bool record = best <= 0f || time < best;
            if (record)
            {
                PlayerPrefs.SetFloat(BossRushBestKey, time);
                PlayerPrefs.Save();
            }
            string sub = record
                ? $"기록 {BossRushUI.Format(time)}  ·  최고 기록 갱신!"
                : $"기록 {BossRushUI.Format(time)}  ·  최고 {BossRushUI.Format(best)}";
            BossRushUI.ShowBanner("보스 러시 완주", sub, 4f);
            RunFade(() => ReturnToVillage(spawnAtNoa: true), 2.5f);
        }

        // 화면 전환이 이미 돌고 있으면(ScreenFade는 겹친 전환을 무시한다) 넘어가는 일을 잃지 않게 바로 한다.
        private static void RunFade(System.Action midpoint, float outTime)
        {
            if (ScreenFade.Busy) midpoint();
            else ScreenFade.Run(midpoint, outTime, 0.4f, 0.5f);
        }

        // 쓰러졌을 때(DeathReturnUI의 재도전): 보스 러시 중이면 첫 보스부터 다시 한다. 다시 했으면 true.
        private static bool TryRestartBossRush()
        {
            if (!bossRushActive) return false;
            player.ClearMaxHpPenalty();
            player.Heal(player.MaxHp);
            player.RestoreMana(player.MaxMana);
            bossRushIndex = 0;
            EnterBossRushStage();
            BossRushUI.StartTimer(BossRushBest);
            return true;
        }
    }
}
