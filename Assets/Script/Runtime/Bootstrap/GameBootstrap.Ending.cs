using UnityEngine;
using Aethoria.Characters;
using Aethoria.UI;

namespace Aethoria.Bootstrap
{
    // 엔딩 연출(EndingDirector)이 쓰는 GameBootstrap 쪽 입구. 장면 짓기·마무리처럼 GameBootstrap 안쪽 상태를 만지는 일만 여기 둔다.
    public static partial class GameBootstrap
    {
        // 엔딩 연출이 장면을 옮겨 다니는 중인지. 이 동안에는 맵을 지어도 맵 곡으로 바꾸지 않는다(엔딩 곡을 이어 튼다).
        private static bool endingSceneActive;

        // 엔딩 연출 중에는 NPC 대화 안내가 뜨지 않고 Z로 말을 걸 수도 없다(Z는 연출 자막 넘기기 몫).
        public static bool NpcInteractionBlocked => endingSceneActive;

        internal static Character EndingPlayer => player;
        internal static EndingCreditsUI EndingUI => endingCreditsUI;
        internal static float EndingVillageNoaStopX => NoaX + 1.7f;   // 노아 오른쪽, 대화 안내가 뜰 만큼 가까이
        internal static float EndingVillageEllyX => EllyX;
        internal static float EndingSanctuaryIriaX => SanctuaryIriaX;

        private static void StartEnding()
        {
            endingSceneActive = true;
            var movement = player.GetComponent<CharacterMovement2D>();
            if (movement != null) movement.SetCutsceneLocked(true);
            new GameObject("EndingDirector").AddComponent<EndingDirector>();
        }

        // 엔딩 장면 2: 마을 오른쪽 끝(던전에서 걸어 돌아온 자리).
        internal static void EndingBuildVillage()
        {
            SceneLighting.Instance?.ResetAmbient();
            player.ClearMaxHpPenalty();
            player.Heal(player.MaxHp);
            player.RestoreMana(player.MaxMana);
            currentStage = VillageStage;
            BuildStage(enteringForward: false, VillageSpawn.Edge);
        }

        // 엔딩 장면 3: 이리아의 성소(입구 쪽에서 시작).
        internal static void EndingBuildSanctuary()
        {
            SceneLighting.Instance?.ResetAmbient();
            currentStage = SanctuaryStage;
            BuildStage(enteringForward: true);
        }

        // 엔딩이 끝났거나 건너뛰었을 때: 엔딩을 본 것으로 저장하고 마을의 노아 앞으로 돌아간다.
        internal static void EndingFinish()
        {
            endingSceneActive = false;
            endingSeen = true;
            SceneLighting.Instance?.ResetAmbient();
            var movement = player != null ? player.GetComponent<CharacterMovement2D>() : null;
            if (movement != null)
            {
                movement.SetCutsceneWalk(0f);
                movement.SetCutsceneLocked(false);
            }
            ReturnToVillage(spawnAtNoa: true);
            SaveGame();
        }
    }
}
