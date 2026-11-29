using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Characters;
using Aethoria.Monsters;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 새 게임 튜토리얼(어둠의 숲). 도입 스토리(StoryIntroUI)가 끝나면 네크로시아가 숲에서 눈을 뜨고, 오른쪽으로 숲을 빠져나가며
    // 길을 막는 것들을 넘는 동안 조작을 익힌다. 안내(TutorialUI 위쪽 띠)는 장애물 앞에 다가갔을 때만 뜬다.
    //   쓰러진 통나무 → 점프, 거목 더미 → 이단 점프, 솟아오르는 붉은 가시덤불 → 대시(무적)로 뚫기.
    // 그 너머에서 전투: 숲의 정령 한 마리(기본 공격으로 잡힌다) → 세 마리가 둘러싼다(스킬로만 쓰러진다, TutorialSkillFinish).
    // 몰리는 순간 각성 연출(슬로모션·줌·보랏빛 충격파)과 함께 첫 스킬(A 낫 일섬)이 깨어나고, 마지막 일격은 느리게 보여 준다.
    // 다 잡으면 붉은 달빛이 짙어지며 붉은 기운에 물든 기사의 그림자가 숲 저편을 지나가고(2장 복선), 출구 포탈이 열린다(onCleared).
    // 조작을 멈추는 독백(대화창, [Z]/Enter로 넘김)은 깨어날 때·각성·마지막에만 쓰고, 나머지는 머리 위 혼잣말로 흘려보낸다.
    public class ForestTutorial : MonoBehaviour
    {
        private const string PlayerNextHint = "   <color=#B98CE8>[Z]</color>";

        // 코스 배치(월드 x). 맵은 x -16 ~ 16, 네크로시아는 -14에서 깨어나고 출구 포탈은 오른쪽 끝(14.5)에 열린다.
        private const float LogX = -8.5f;
        private const float PileX = -2.5f;
        private const float ThornX = 3f;
        private const float GuideLead = 4f;        // 장애물 왼쪽 끝 이만큼 앞에서 안내를 띄운다
        private const float WalkGoalDistance = 2f;

        // 둘러싼 정령들 앞에서 각성이 일어나는 때: 누구든 체력 절반 아래 / 내 체력 70% 아래 / 이만큼 버텼을 때.
        private const float AwakenAfterSeconds = 7f;
        private const float AwakenPlayerHpFraction = 0.7f;

        private const float AwakenSlowScale = 0.2f;
        private const float FinalBlowSlowScale = 0.25f;
        private const float AwakenZoom = 2.9f;
        private const float FinalBlowZoom = 3.3f;

        // 깨어날 때: 쓰러진 채 눈을 뜨고(LyingLines) → 낫을 짚고 일어선 뒤(기상 모션, Art/Necrosia/WakeUp 8장) → 나머지 독백(WakeLines).
        private static readonly string[] LyingLines =
        {
            "......",
            "...여긴... 숲인가.",
        };

        private static readonly string[] WakeLines =
        {
            "몸이 무겁다. 대체 얼마나 잠들어 있었던 거지.",
            "우선 몸부터 다시 움직여 봐야겠군.",
        };

        private const string WakeUpPath = "Art/Necrosia/WakeUp";
        // 기상 모션 장마다 머무는 시간(초): 1 쓰러짐 · 2 눈뜸 · 3 상체 · 4 앉기 · 5 무릎 꿇고 낫 짚기 · 6 일어섬 · 7 거의 섬 · 8 선 자세
        private static readonly float[] WakeUpTimes = { 0.2f, 0.2f, 0.32f, 0.32f, 0.45f, 0.26f, 0.22f, 0.3f };
        private Sprite[] wakeUpFrames;
        private WalkSpriteAnimator walkAnimator;

        // 정령들에게 몰렸을 때: 첫 스킬(A)이 깨어난다.
        private static readonly string[] AwakenLines =
        {
            "...이 감각. 낫이 손 안에서 돌고 싶어 한다.",
            "몸이 기억하고 있다 — 낫 일섬.",
        };

        private static readonly string[] ClearLines =
        {
            "낫은 돌아왔다. 하지만 나머지 기술은... 아직 흐릿하군.",
        };

        private static readonly string[] OmenLines =
        {
            "...방금 그 그림자. 붉은 기운이 섞여 있었다.",
            "루나벨... 이번에는 내가 이긴다. 잃어버린 모든 것을 되찾겠다.",
        };

        private Character player;
        private CharacterMovement2D movement;
        private SkillBook skillBook;
        private NpcDialogueUI dialogueUI;
        private TutorialUI tutorialUI;
        private StoryIntroUI storyUI;
        private Transform root;
        private int floorY;
        private float mapXMin, mapXMax;
        private System.Func<float, bool, Monster> spawnMonster;
        private System.Action onCleared;

        private TutorialCourse.Obstacle log;
        private TutorialCourse.Obstacle pile;
        private BloodThornWall thorns;
        private bool thornBarkShown;
        private bool slowMotion;

        // monsterSpawner(x, skillFinishOnly): 그 자리에 숲의 정령을 세운다. skillFinishOnly면 스킬로만 쓰러진다.
        public void Initialize(Character targetPlayer, NpcDialogueUI dialogue, TutorialUI tutorial, StoryIntroUI story,
            Transform stageRoot, int floor, float xMin, float xMax, System.Func<float, bool, Monster> monsterSpawner, System.Action cleared)
        {
            player = targetPlayer;
            movement = player.GetComponent<CharacterMovement2D>();
            skillBook = player.GetComponent<SkillBook>();
            dialogueUI = dialogue;
            tutorialUI = tutorial;
            storyUI = story;
            root = stageRoot;
            floorY = floor;
            mapXMin = xMin;
            mapXMax = xMax;
            spawnMonster = monsterSpawner;
            onCleared = cleared;

            log = TutorialCourse.FallenLog(root, LogX, floorY);
            pile = TutorialCourse.LogPile(root, PileX, floorY);
            thorns = BloodThornWall.Spawn(root, ThornX, floorY, player);
            thorns.Blocked += HandleThornBlocked;

            // 스토리가 끝나기 전부터 눈을 감은 채로 둔다(스토리 창이 닫히는 순간 숲이 그대로 보이지 않게).
            tutorialUI.SetEyesClosed(true);
            // 쓰러진 자세로 눕혀 둔다(기상 모션 1번). 그림이 없으면 예전처럼 선 채로 깨어난다.
            wakeUpFrames = Resources.LoadAll<Sprite>(WakeUpPath);
            if (wakeUpFrames != null && wakeUpFrames.Length >= 8)
            {
                System.Array.Sort(wakeUpFrames, (a, b) => string.CompareOrdinal(a.name, b.name));
                walkAnimator = player.GetComponent<WalkSpriteAnimator>();
                if (walkAnimator != null) walkAnimator.OverrideFrame = wakeUpFrames[0];
            }
            if (movement != null)
            {
                movement.SetCutsceneLocked(true);
                movement.Face(Vector2.right);
            }
        }

        private void Start()
        {
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            if (slowMotion) Time.timeScale = 1f;
            if (thorns != null) thorns.Blocked -= HandleThornBlocked;
            // 독백 도중 숲이 지워지면(관리자 이동 등) 묶인 조작을 풀어 준다.
            if (movement != null) movement.SetCutsceneLocked(false);
            if (walkAnimator != null) walkAnimator.OverrideFrame = null;
            var follow = FindCameraFollow();
            if (follow != null) follow.ResetZoom(0.01f);
            // 튜토리얼 도중 쓰러지거나 타이틀로 나가 숲이 지워지면 안내/눈꺼풀/대사창/말풍선/붉은빛이 남지 않게 정리한다.
            if (tutorialUI != null)
            {
                tutorialUI.HideGuide();
                tutorialUI.SetGuideHidden(false);
                tutorialUI.SetEyesClosed(false);
                tutorialUI.HideBark();
                tutorialUI.SetTint(Color.clear);
            }
            if (dialogueUI != null) dialogueUI.Hide();
        }

        private void HandleThornBlocked()
        {
            if (thornBarkShown) return;
            thornBarkShown = true;
            Bark("크윽... 그냥은 못 지나가겠군.");
        }

        private IEnumerator Run()
        {
            while (storyUI != null && storyUI.IsOpen) yield return null;

            bool lying = walkAnimator != null && walkAnimator.OverrideFrame != null;
            yield return tutorialUI.OpenEyes();
            if (lying)
            {
                walkAnimator.OverrideFrame = wakeUpFrames[1]; // 쓰러진 채 눈을 뜬다
                yield return Monologue(LyingLines);
                yield return StandUp();
                yield return Monologue(WakeLines);
            }
            else
            {
                yield return Monologue(LyingLines);
                yield return Monologue(WakeLines);
            }

            // ---- 걷기 ----
            tutorialUI.ShowGuide("← → 키로 걸어 보자");
            yield return WaitWalked(WalkGoalDistance);
            yield return tutorialUI.CompleteGuide();
            Bark("...루나벨. 그 붉은 달만큼은 잊을 리가 없다.", 3.2f);

            // ---- 점프: 쓰러진 통나무 ----
            yield return WaitUntilPast(log.Left - GuideLead);
            tutorialUI.ShowGuide("↑ 키로 점프 — 쓰러진 통나무를 넘자");
            yield return WaitUntilPast(log.Right + 0.2f);
            yield return tutorialUI.CompleteGuide();
            Bark("감각이 조금씩 돌아온다.");

            // ---- 이단 점프: 거목 더미 ----
            yield return WaitUntilPast(pile.Left - GuideLead);
            tutorialUI.ShowGuide("점프 중에 ↑ 를 한 번 더 — 이단 점프로 거목을 넘자!");
            yield return WaitUntilPast(pile.Right + 0.2f);
            yield return tutorialUI.CompleteGuide();

            // ---- 대시: 솟아오르는 붉은 가시덤불 ----
            yield return WaitUntilPast(thorns.Left - GuideLead);
            thorns.Erupt();
            Bark("...붉은 가시? 이 숲에 이런 건 없었다.");
            tutorialUI.ShowGuide("Shift 대시 — 대시 중에는 무적! 가시덤불을 뚫고 지나가자");
            yield return WaitUntilPast(thorns.Right + 0.3f);
            yield return tutorialUI.CompleteGuide();
            while (!movement.IsGrounded) yield return null;

            // ---- 전투 1: 정령 한 마리 ----
            Bark("...기척이다.");
            yield return new WaitForSeconds(0.6f);
            var first = SpawnSpirit(ArenaX(player.transform.position.x + 4.5f), skillFinishOnly: false);
            tutorialUI.ShowGuide("Z 키로 숲의 정령을 공격하자");
            yield return WaitAllDead(new List<Monster> { first }, finalBlow: false);
            yield return tutorialUI.CompleteGuide();
            Bark("아직 낫이 무겁군.");
            yield return new WaitForSeconds(1f);

            // ---- 전투 2: 둘러싼 정령들 → 각성 ----
            float px = player.transform.position.x;
            var wave = new List<Monster>
            {
                SpawnSpirit(ArenaX(px - 3.2f), skillFinishOnly: true),
                SpawnSpirit(ArenaX(px + 3f), skillFinishOnly: true),
                SpawnSpirit(ArenaX(px + 5f), skillFinishOnly: true),
            };
            Bark("...하나가 아니었나.");
            tutorialUI.ShowGuide("정령들에게 둘러싸였다! 점프와 대시로 피하며 공격하자");
            float waveStart = Time.time;
            while (!AwakenReady(wave, waveStart)) yield return null;
            tutorialUI.HideGuide();

            yield return Awakening(wave);
            tutorialUI.ShowGuide("A 키 — 낫 일섬으로 정령들을 베어 버리자! (바라보는 쪽으로 길게 벤다)");
            yield return WaitAllDead(wave, finalBlow: true);
            yield return tutorialUI.CompleteGuide();

            // ---- 마무리: 붉은 그림자 ----
            yield return Monologue(ClearLines);
            yield return ShadowOmen();
            onCleared?.Invoke();
            tutorialUI.ShowGuide("→ 오른쪽 끝 포탈로 숲을 빠져나가자");
        }

        // ---------------------------------------------------------------- 진행 조건

        // 기상 모션 2→8장을 재생하고 대기로 돌아간다.
        private IEnumerator StandUp()
        {
            for (int i = 1; i < 8; i++)
            {
                walkAnimator.OverrideFrame = wakeUpFrames[i];
                yield return new WaitForSeconds(WakeUpTimes[i]);
            }
            walkAnimator.OverrideFrame = null;
        }

        private IEnumerator WaitWalked(float distance)
        {
            float walked = 0f;
            float lastX = player.transform.position.x;
            while (walked < distance)
            {
                float x = player.transform.position.x;
                walked += Mathf.Abs(x - lastX);
                lastX = x;
                yield return null;
            }
        }

        private IEnumerator WaitUntilPast(float x)
        {
            while (player.transform.position.x < x) yield return null;
        }

        private static bool AllDead(List<Monster> monsters)
        {
            foreach (var m in monsters)
                if (m != null && !m.IsDead) return false;
            return true;
        }

        private bool AwakenReady(List<Monster> wave, float startTime)
        {
            if (Time.time - startTime >= AwakenAfterSeconds) return true;
            if (player.CurrentHp <= player.MaxHp * AwakenPlayerHpFraction) return true;
            foreach (var m in wave)
                if (m != null && !m.IsDead && m.CurrentHp <= m.MaxHp * TutorialSkillFinish.HintHealthFraction) return true;
            return false;
        }

        // finalBlow면 마지막 한 마리가 쓰러지는 순간을 느리게, 가까이 보여 준다.
        private IEnumerator WaitAllDead(List<Monster> monsters, bool finalBlow)
        {
            while (!AllDead(monsters)) yield return null;
            if (!finalBlow) yield break;

            var follow = FindCameraFollow();
            yield return null; // 처치 히트스톱이 먼저 끝나게 한 프레임 쉰다
            if (!Mathf.Approximately(Time.timeScale, 1f)) yield return new WaitForSecondsRealtime(0.08f);
            BeginSlowMotion(FinalBlowSlowScale);
            if (follow != null) follow.ZoomTo(FinalBlowZoom, 0.1f);
            yield return new WaitForSecondsRealtime(0.6f);
            EndSlowMotion(FinalBlowSlowScale);
            if (follow != null) follow.ResetZoom(0.5f);
            yield return new WaitForSeconds(0.5f);
        }

        // ---------------------------------------------------------------- 연출

        private Monster SpawnSpirit(float x, bool skillFinishOnly)
        {
            var monster = spawnMonster(x, skillFinishOnly);
            if (monster != null) StartCoroutine(RiseIn(monster));
            return monster;
        }

        // 땅에서 보랏빛 연기와 함께 솟아난다. 나타나는 동안은 덤비지 않는다.
        private IEnumerator RiseIn(Monster monster)
        {
            var ai = monster.GetComponent<MonsterAI>();
            if (ai != null) ai.enabled = false;
            Vector3 feet = monster.transform.position;
            for (int i = 0; i < 4; i++)
                PuffFx.Spawn(root, feet + new Vector3((i - 1.5f) * 0.3f, 0.1f, 0f), 0.3f, 1.3f, new Color(0.6f, 0.35f, 0.95f, 0.6f), 0.6f, 1.4f, 4);
            yield return new WaitForSeconds(0.55f);
            if (ai != null && monster != null && !monster.IsDead) ai.enabled = true;
        }

        private IEnumerator Awakening(List<Monster> wave)
        {
            SetAIs(wave, false);
            SetInputLocked(true);
            var follow = FindCameraFollow();
            Vector3 center = player.transform.position + Vector3.up * 0.9f;

            BeginSlowMotion(AwakenSlowScale);
            // 카메라 줌은 게임 시간으로 움직여서, 느려진 만큼 짧게 준다.
            if (follow != null)
            {
                follow.ZoomTo(AwakenZoom, 0.12f);
                follow.Shake(0.15f, 0.12f);
            }
            ShockwaveBurst.Play(this, center, root, new ShockwaveBurst.Settings
            {
                rings = 3,
                interval = 0.12f,
                duration = 0.7f,
                maxSize = 9f,
                squash = 0.55f,
                ringColor = new Color(0.68f, 0.38f, 1f, 0.85f),
                flashColor = new Color(0.7f, 0.45f, 1f, 0.45f),
                flashDuration = 0.4f,
                sortingOrder = 6,
            });
            yield return new WaitForSecondsRealtime(0.8f);
            EndSlowMotion(AwakenSlowScale);

            yield return Monologue(AwakenLines);
            skillBook?.Learn("A");
            Bark("...가자.", 1.6f);
            if (follow != null) follow.ResetZoom(0.4f);
            SetAIs(wave, true);
        }

        private IEnumerator ShadowOmen()
        {
            SetInputLocked(true);
            var follow = FindCameraFollow();
            StartCoroutine(tutorialUI.FadeTint(new Color(0.55f, 0.02f, 0.06f, 0.24f), 1.2f));
            if (follow != null) follow.Shake(1.2f, 0.04f);
            yield return new WaitForSeconds(0.8f);

            // 숲 저편(플레이어 앞쪽, 화면 안)에서 오른쪽으로 걸어가다 사라진다.
            float x = Mathf.Clamp(player.transform.position.x + 3.5f, mapXMin + 2f, mapXMax - 5f);
            KnightSilhouette.Spawn(root, new Vector3(x, floorY, 0f), 3f);
            yield return new WaitForSeconds(3f);

            yield return Monologue(OmenLines);
            StartCoroutine(tutorialUI.FadeTint(Color.clear, 1.6f));
        }

        private void BeginSlowMotion(float scale)
        {
            if (!Mathf.Approximately(Time.timeScale, 1f)) return;
            Time.timeScale = scale;
            slowMotion = true;
        }

        // 그사이 다른 창이 시간을 가져갔으면(일시정지 등) 그쪽에 맡긴다.
        private void EndSlowMotion(float scale)
        {
            if (slowMotion && Mathf.Approximately(Time.timeScale, scale)) Time.timeScale = 1f;
            slowMotion = false;
        }

        private static void SetAIs(List<Monster> monsters, bool enabled)
        {
            foreach (var m in monsters)
            {
                if (m == null || m.IsDead) continue;
                var ai = m.GetComponent<MonsterAI>();
                if (ai != null) ai.enabled = enabled;
            }
        }

        // 정령은 가시덤불 오른쪽 전투 구역 안에만 세운다.
        private float ArenaX(float x) => Mathf.Clamp(x, thorns.Right + 1.2f, mapXMax - 1.5f);

        private static CameraFollow FindCameraFollow() => Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;

        private void Bark(string line, float duration = 2.8f) => tutorialUI.ShowBark(player.transform, line, duration);

        private IEnumerator Monologue(string[] lines)
        {
            SetInputLocked(true);
            tutorialUI.HideBark();
            for (int i = 0; i < lines.Length; i++)
            {
                dialogueUI.ShowNecrosia(lines[i] + PlayerNextHint);
                // 대사가 바뀐 그 프레임의 입력으로 바로 다음 대사가 넘어가지 않게 한 프레임 쉰다.
                yield return null;
                while (!AdvancePressed()) yield return null;
            }
            dialogueUI.Hide();
            SetInputLocked(false);
        }

        private void SetInputLocked(bool locked)
        {
            if (movement != null) movement.SetCutsceneLocked(locked);
        }

        private static bool AdvancePressed()
        {
            var keyboard = Keyboard.current;
            return NpcDialogueUI.AdvancePressed(keyboard, allowEnter: true); // 타이핑 마저 보여 주기/다음 장은 대화창이 먼저 쓴다
        }
    }
}
