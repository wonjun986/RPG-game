using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Characters;
using Aethoria.Monsters;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 보스방 등장 연출. 보스 기사는 맵 오른쪽 끝 높은 바위 언덕 위에서 대기 모션으로 서 있다(2026-12-07).
    // 방에 들어오면 조작을 막고, 카메라는 네크로시아를 조금 당겨 비춘 채 네크로시아가 방 안쪽으로 걸어 들어온다.
    // 어디선가 검이 날아와 네크로시아 코앞에 비스듬히 꽂히고, 네크로시아는 뒤로 훌쩍 물러나 피한다.
    // 그다음 카메라가 언덕 위 알리아스를 클로즈업하며 보스 이름 자막이 뜨고(자막은 이때 띄운다, BossHealthUI.ShowTitleCard),
    // 보스 대화창(UI/BossKnight_Talk)으로 대사를 [Z]/Enter로 넘기다가,
    // 마지막 대사가 끝나면 카메라가 플레이어에게 돌아오고 보스가 언덕에서 뛰어내려 네크로시아 머리 위로 날아든다
    // (언덕은 무너져 사라지고, 꽂혀 있던 검은 착지하는 순간 보랏빛으로 흩어져 주인에게 돌아간다).
    // 떨어져 내리기 직전 네크로시아가 대시로 보스 밑을 빠져나가 피하고, 보스가 빈 자리를 내려찍는 순간
    // 땅이 울리며 조작이 풀리고 곧바로 실시간 전투가 시작된다(BossAI.BeginFightWithJump, 내려찍기 피해 없음).
    // 이 연출을 이미 본 세이브(두 번째 만남부터)는 Esc를 누르면 남은 대사를 건너뛰고 바로 점프로 넘어간다.
    public class BossIntroCutscene : MonoBehaviour
    {
        private const string TalkFrame = "UI/Talk/BossKnight_Talk";
        private const string SpeakerName = "알리아스";
        // 대화창 그림(2172x724) 속 위치(픽셀로 잰 값). 이름판 안쪽은 x 640~920, y 414~468이고 대사 칸 왼쪽 위에 겹쳐 있다.
        // 어두운 대사 칸 안쪽은 x 585~1940, y 446~640인데, 글자는 이름판 아래(y 468~)부터 쓰고
        // 테두리에 붙지 않게 안쪽으로 조금 띄운다(x 615~1740, y ~625). 오른쪽 끝의 십자 문양(x 1770~)은 피한다.
        private const float TalkTextLeft = 615f / 2172f;
        private const float TalkTextRight = 1740f / 2172f;
        private const float TalkTextBottom = 1f - 625f / 724f;
        private const float NamePlateX0 = 640f, NamePlateY0 = 414f, NamePlateX1 = 920f, NamePlateY1 = 468f;
        private const string NextHint = "   <color=#9B7FC4>[Z]</color>";

        // 보스 기사 대화창(UI/BossKnight_Talk)에 대사 한 줄을 띄운다. 사망 연출(BossDeathCutscene)도 같이 쓴다.
        public static void ShowBossLine(NpcDialogueUI dialogueUI, string line)
        {
            dialogueUI?.Show(TalkFrame, line + NextHint, TalkTextLeft, SpeakerName,
                NamePlateX0, NamePlateY0, NamePlateX1, NamePlateY1, null, TalkTextBottom, TalkTextRight);
        }

        public static bool AdvanceKeyPressed() => AdvancePressed();

        private const float CameraPanSmoothTime = 0.6f;
        private const float DelayBeforeTalk = 1.3f;
        private const float DelayBeforeJump = 0.6f;
        // 맵을 거의 끝에서 끝까지 뛰어오는 거리라 평소 점프(1.4초)보다 길게 체공한다.
        private const float IntroJumpDuration = 1.9f;
        // 보스가 공중에 머무는 시간 중 이만큼 지났을 때 대시로 피한다(착지 직전에 빠져나가야 아슬아슬해 보인다).
        private const float DodgeAtAirFraction = 0.6f;
        private const float DodgeDashDistance = 4.5f;
        private const float DodgeDashDuration = 0.25f;
        private const float LandingShakeDuration = 0.35f;
        private const float LandingShakeMagnitude = 0.25f;

        // 검이 꽂히고 뒤로 물러난 직후 네크로시아가 외치는 말(카메라가 아직 네크로시아를 비출 때).
        private const string NecrosiaShout = "...검? 누구냐!";

        // 클로즈업 뒤 주고받는 대사. true면 네크로시아, false면 알리아스.
        private static readonly (bool necrosia, string text)[] Lines =
        {
            (false, "...거기까지다. 그 검 너머로는 한 걸음도 들이지 않는다."),
            (true, "기사인가. 숲 곳곳에 쓰러져 있던 녀석들과 같은 갑옷이군."),
            (false, "숲의 기사들을 쓰러뜨린 것이 너인가. 그 낫에서 죽음의 냄새가 나는구나."),
            (true, "죽음은 본래 내 것이다. 길을 비켜라."),
            (false, "나는 숲의 기사단장 알리아스. 이 숲의 끝은 내가 지킨다. 지나가고 싶다면, 내 검을 넘어서라."),
            (true, "...좋다. 그 검째로 베어 주지."),
            (false, "자, 와라!"),
        };

        private const string NecrosiaNextHint = "   <color=#B98CE8>[Z]</color>";

        // 체력이 절반 아래로 떨어져 땅에 검을 꽂은 알리아스의 대사(BossAI.EnrageRoutine이 이 대사가 끝나길 기다렸다가 검을 치켜든다).
        private static readonly string[] EnrageLines =
        {
            "...크윽. 이 내가, 무릎을 꿇다니.",
            "좋다, 사신이여. 기사단장의 이름을 걸고... 지금부터는 전력이다!",
        };

        // 체력이 30% 아래로 떨어져 종막 의식(BossAI.FinaleRoutine)을 시작하기 직전, 검을 꽂기 전에 하는 대사.
        private static readonly string[] FinaleLines =
        {
            "...아직이다. 기사단장의 검은 이대로 꺾이지 않는다.",
            "숲에 잠든 기사들의 검이여, 내 부름에 응하라!",
            "사신이여, 이 검들을 모두 꺾지 못한다면... 이 숲이 너의 무덤이 될 것이다.",
        };

        // 종막 파훼에 실패했을 때 처형 직전 대사.
        private static readonly string[] ExecutionLines =
        {
            "...시간이 다 되었다. 남은 검들이 의식을 완성했다.",
            "검 하나 꺾지 못하는 낫으로는 이 숲 너머의 어둠을 벨 수 없다.",
            "잘 가라, 사신이여. 기사단장의 검이 너를 심판한다.",
        };

        private BossAI boss;
        private Character player;
        private CharacterMovement2D playerMovement;
        private NpcDialogueUI dialogueUI;
        private CameraFollow cameraFollow;
        private bool finished;
        // 등장 연출을 이미 한 번 본 세이브면 Esc로 대사를 건너뛰고 곧바로 보스가 뛰어든다.
        private bool skippable;
        private System.Action onShown;
        private GameObject hill;         // 알리아스가 서 있는 높은 바위(없으면 예전처럼 바닥에서 시작)
        private float groundY;
        private GameObject thrownSword;  // 아래로 던져 꽂은 검

        private const string SkipHint = "   <color=#9B7FC4>[Esc] 스킵</color>";

        // ---- 검 던지기 ----
        private const float ThrowMotionSeconds = 0.7f;   // 공격 모션(검을 휘둘러 내던짐)
        private const float ThrowReleaseFraction = 0.45f; // 모션 중 검이 손을 떠나는 시점
        private const float ThrowFlightSeconds = 0.45f;
        // 슬로모션(2026-12-08): 검이 손을 떠나 날아오는 게 보이는 순간부터, 네크로시아가 뒤로 뛰어 피해 착지할 때까지
        // 시간이 느려진다(꽂힘도 느린 채로 보인다). 무릎 꿇고 미끄러지는 동안 제 속도로 돌아온다.
        private const float ThrowSlowScale = 0.3f;
        private const float ThrowSlowRecover = 0.2f;     // 제 속도로 돌아오는 데 걸리는 실제 시간
        private const float ThrowSlowMaxReal = 3.5f;     // 무슨 일이 있어도 이 실제 시간 안에는 풀린다
        private const float SwordFallSfxLead = 0.28f;    // alias_sword_fall은 바람 소리 0.28초(실제 시간) 뒤에 꽂히는 소리가 난다
        private bool throwSlowActive;
        private bool backstepLanded;
        // 2026-12-08: 검이 네크로시아가 서 있는 자리를 정확히 노리고 날아온다. 그래서 조금 일찍(비행의 60%쯤) 뒤로 뛰어,
        // 꽂히는 순간에는 이미 1.6칸쯤 물러나 있다(방금 서 있던 자리에 검이 박힌다).
        private const float BackstepAt = 0.27f;
        private const float BackstepSeconds = 0.28f;
        private const float BackstepSpeed = 6.5f;
        private const float SwordLandAhead = 0f;       // 네크로시아 발밑을 노린다(예전 1.2: 코앞에 꽂혀 멀어 보였다)
        private const float SwordScale = 0.85f;
        private const float AfterThrowPause = 0.7f;

        // ---- 카메라 ----
        private const float PlayerViewZoom = 0.75f;      // 걸어 들어오는 동안 네크로시아를 조금 당겨 비춘다(기본 크기 대비)
        private const float WalkInDistance = 5.5f;       // 입구에서 이만큼 걸어 들어온다
        private const float WalkInMaxSeconds = 2.5f;
        private const float BossCloseUpZoom = 0.5f;      // 알리아스 클로즈업
        private const float CloseUpZoomSeconds = 1.1f;
        private const float CloseUpPanSmoothTime = 0.45f;
        private const float CloseUpCenterAbove = 1.1f;   // 알리아스 발끝에서 이만큼 위를 화면 가운데로

        private System.Action showTitle;  // 보스 이름 자막(레터박스)을 띄운다. 클로즈업하는 순간에 부른다
        private bool titleShown;

        public void Initialize(BossAI bossAI, Character targetPlayer, NpcDialogueUI dialogue, bool skippable = false, System.Action onShown = null,
            GameObject hill = null, float groundY = 0f, System.Action showTitle = null)
        {
            this.showTitle = showTitle != null ? () => { if (titleShown) return; titleShown = true; showTitle(); } : (System.Action)null;
            this.hill = hill;
            this.groundY = groundY;
            boss = bossAI;
            player = targetPlayer;
            playerMovement = player != null ? player.GetComponent<CharacterMovement2D>() : null;
            dialogueUI = dialogue;
            this.skippable = skippable;
            this.onShown = onShown;
            boss.HoldForIntro();
            boss.EnrageTalk = PlayEnrageLines;
            boss.FinaleTalk = () => PlayLines(FinaleLines);
            boss.ExecutionTalk = () => PlayLines(ExecutionLines);
        }

        private IEnumerator PlayEnrageLines() => PlayLines(EnrageLines);

        private IEnumerator PlayLines(string[] lines)
        {
            foreach (var line in lines)
            {
                ShowBossLine(dialogueUI, line);
                // 대사가 바뀐 그 프레임의 입력으로 바로 다음 대사가 넘어가지 않게 한 프레임 쉰다.
                yield return null;
                while (!AdvancePressed()) yield return null;
            }
            dialogueUI?.Hide();
        }

        private void Start()
        {
            var cam = Camera.main;
            cameraFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            if (playerMovement != null)
            {
                playerMovement.SetCutsceneLocked(true);
                playerMovement.Face(Vector2.right);
            }

            // 등장 연출을 만난 것으로 기록한다 — 다음 만남부터 스킵할 수 있다.
            onShown?.Invoke();

            bool skipped = false;
            if (hill != null)
            {
                // 1) 카메라는 네크로시아를 조금 당겨 비춘 채, 네크로시아가 방 안쪽으로 걸어 들어온다.
                if (cameraFollow != null && player != null)
                {
                    cameraFollow.SetTarget(player.transform, CameraPanSmoothTime);
                    cameraFollow.ZoomTo(cameraFollow.BaseOrthoSize * PlayerViewZoom, 0.8f);
                }
                yield return WalkIn(() => skipped = skipped || SkipPressed());

                // 2) 어디선가 검이 날아와 코앞에 꽂히고, 네크로시아는 뒤로 물러나 피한다(카메라는 계속 네크로시아).
                if (!skipped)
                {
                    yield return ThrowSword();
                    // 뒤로 물러나 착지 자세를 마칠 때까지 기다린다.
                    while (backstepping && !skipped)
                    {
                        skipped = SkipPressed();
                        yield return null;
                    }
                    for (float t = 0f; t < AfterThrowPause && !skipped; t += Time.deltaTime)
                    {
                        skipped = SkipPressed();
                        yield return null;
                    }
                    // "누구냐!"
                    if (!skipped) yield return WaitLine(true, NecrosiaShout, () => skipped = true);
                    dialogueUI?.Hide();
                }

                // 3) 카메라가 언덕 위 알리아스를 클로즈업하고, 보스 이름이 뜬다.
                if (cameraFollow != null)
                {
                    float size = cameraFollow.BaseOrthoSize * BossCloseUpZoom;
                    cameraFollow.SetTarget(boss.transform, CloseUpPanSmoothTime);
                    cameraFollow.ZoomTo(size, CloseUpZoomSeconds);
                    // 확대하면 카메라가 바닥 쪽으로 내려가므로(CameraFollow.DesiredY) 그만큼 되올려 알리아스가 가운데 오게 한다.
                    float center = boss.transform.position.y + CloseUpCenterAbove;
                    cameraFollow.OverrideViewY(center - (size - cameraFollow.BaseOrthoSize) * 0.6f);
                }
                for (float t = 0f; t < CloseUpZoomSeconds * 0.8f && !skipped; t += Time.deltaTime)
                {
                    skipped = SkipPressed();
                    yield return null;
                }
                showTitle?.Invoke();
                yield return null;
            }
            else
            {
                if (cameraFollow != null) cameraFollow.SetTarget(boss.transform, CameraPanSmoothTime);
                showTitle?.Invoke();
                for (float t = 0f; t < DelayBeforeTalk && !skipped; t += Time.deltaTime)
                {
                    skipped = SkipPressed();
                    yield return null;
                }
            }

            // 보스 이름 자막(BossTitleCard)이 다 끝난 뒤에 대사를 시작한다.
            while (!skipped && Aethoria.UI.BossTitleCard.IsShowing)
            {
                skipped = SkipPressed();
                yield return null;
            }

            for (int i = 0; i < Lines.Length && !skipped; i++)
                yield return WaitLine(Lines[i].necrosia, Lines[i].text, () => skipped = true);

            dialogueUI?.Hide();
            // 스킵해서 자막이 아직 떠 있지 않으면 여기서라도 띄운다(이름은 한 번은 보여 준다).
            if (skipped && hill != null && !titleShown) showTitle?.Invoke();
            RestoreCamera();

            yield return new WaitForSeconds(DelayBeforeJump);

            boss.BeginFightWithJump(IntroJumpDuration, OnBossLanded, hill != null ? groundY : (float?)null);

            // 보스가 네크로시아 머리 위로 떨어져 내리는 순간, 네크로시아가 대시로 보스 밑을 빠져나가 내려찍기를 피한다.
            float airStart = IntroJumpDuration * BossAI.JumpTakeoffFraction;
            float airTime = IntroJumpDuration * (BossAI.JumpImpactFraction - BossAI.JumpTakeoffFraction);
            yield return new WaitForSeconds(airStart);
            // 박차고 뛰어오른 언덕은 무너져 사라진다(남겨 두면 위로 올라가 보스를 피할 수 있다).
            if (hill != null) StartCoroutine(CrumbleHill(hill));
            yield return new WaitForSeconds(airTime * DodgeAtAirFraction);
            var dash = player != null ? player.GetComponent<CharacterSkillDash>() : null;
            if (dash != null)
            {
                playerMovement?.Face(Vector2.right);
                dash.PlayCutsceneDash(DodgeDashDistance, DodgeDashDuration);
            }

            // 점프가 도중에 끊겨 착지 콜백이 안 오더라도 조작이 영영 잠기지 않게 한다.
            yield return new WaitForSeconds(IntroJumpDuration + 0.5f);
            Finish();
        }

        // 보스가 네크로시아가 서 있던 자리에 내려찍는 순간 땅이 울리고, 곧바로 전투가 시작된다.
        private void OnBossLanded()
        {
            if (cameraFollow != null) cameraFollow.Shake(LandingShakeDuration, LandingShakeMagnitude);
            ReclaimSword();
            Finish();
        }

        // ---------------------------------------------------------------- 검 던지기 · 언덕

        private IEnumerator ThrowSword()
        {
            var frames = Resources.LoadAll<Sprite>(AliasSwordRitual.SwordPath);
            if (frames == null || frames.Length == 0 || player == null) yield break;
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));

            float dir = Mathf.Sign(player.transform.position.x - boss.transform.position.x); // 보스가 던지는 쪽
            var anim = boss.GetComponent<MonsterAttackSpriteAnimator>();
            if (anim != null && anim.HasFrames) anim.Play(ThrowMotionSeconds);
            yield return new WaitForSeconds(ThrowMotionSeconds * ThrowReleaseFraction);

            Vector2 from = (Vector2)boss.transform.position + new Vector2(dir * 0.7f, 1.4f);
            float floor = hill != null ? groundY : player.transform.position.y;
            Vector2 landing = new Vector2(player.transform.position.x - dir * SwordLandAhead, floor); // 네크로시아가 서 있는 자리
            Vector2 flight = landing - from;
            // 그림은 칼끝이 아래(기준점이 칼끝 쪽)라, 칼끝이 날아가는 쪽을 향하도록 돌린다.
            float flightAngle = Mathf.Atan2(flight.y, flight.x) * Mathf.Rad2Deg + 90f;

            thrownSword = new GameObject("AliasThrownSword");
            thrownSword.transform.position = from;
            thrownSword.transform.rotation = Quaternion.Euler(0f, 0f, flightAngle);
            thrownSword.transform.localScale = new Vector3(SwordScale, SwordScale, 1f);
            var renderer = thrownSword.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            renderer.sortingOrder = 3;
            float trail = 0f;
            bool steppedBack = false;
            bool fallSfx = false;
            backstepLanded = false;
            StartCoroutine(ThrowSlowMotion());
            for (float t = 0f; t < ThrowFlightSeconds; t += Time.deltaTime)
            {
                if (thrownSword == null) yield break;
                // 꽂히는 소리가 꽂히는 순간에 맞게 미리 튼다. 남은 비행 시간을 지금 배속으로 나눠 실제 시간으로 잰다.
                float realLeft = (ThrowFlightSeconds - t) / Mathf.Max(0.01f, Time.timeScale);
                if (!fallSfx && realLeft <= SwordFallSfxLead)
                {
                    fallSfx = true;
                    Aethoria.Bootstrap.SfxPlayer.TryPlay(Aethoria.Bootstrap.SfxPlayer.AliasSwordFall, 0.85f);
                }
                if (!steppedBack && t >= BackstepAt)
                {
                    steppedBack = true;
                    StartCoroutine(Backstep(dir));
                }
                float k = t / ThrowFlightSeconds;
                thrownSword.transform.position = Vector2.Lerp(from, landing, k);
                trail -= Time.deltaTime;
                if (trail <= 0f)
                {
                    trail = 0.03f;
                    Aethoria.Fx.FxUtil.Burst(thrownSword.transform.position, new Aethoria.Fx.FxUtil.BurstSpec
                    {
                        count = 2, lifeMin = 0.2f, lifeMax = 0.35f, speedMin = 0.1f, speedMax = 0.5f,
                        sizeMin = 0.25f, sizeMax = 0.4f, sizeEnd = 0.2f, arcStart = 0f, arc = 360f, radius = 0.1f,
                        colorA = new Color(0.72f, 0.45f, 1f, 0.8f), colorB = new Color(0.35f, 0.15f, 0.6f, 0.7f), sortingOrder = 2,
                    });
                }
                yield return null;
            }
            if (thrownSword == null) yield break;

            // 꽂힘: 날아온 쪽으로 살짝 기운 채 땅에 박힌다.
            thrownSword.transform.position = landing;
            float lean = Mathf.DeltaAngle(0f, flightAngle);
            thrownSword.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sign(lean) * Mathf.Clamp(Mathf.Abs(lean), 35f, 55f));
            if (cameraFollow != null) cameraFollow.Shake(0.25f, 0.18f);
            ShockwaveBurst.Play(this, landing, null, new ShockwaveBurst.Settings
            {
                rings = 2, interval = 0.08f, duration = 0.45f, maxSize = 2.6f, squash = 0.35f,
                ringColor = new Color(0.75f, 0.45f, 1f, 0.85f), flashColor = new Color(0f, 0f, 0f, 0f), sortingOrder = 4,
            });
            Aethoria.Fx.FxUtil.Burst(landing, new Aethoria.Fx.FxUtil.BurstSpec
            {
                count = 14, lifeMin = 0.4f, lifeMax = 0.8f, speedMin = 1f, speedMax = 3f,
                sizeMin = 0.3f, sizeMax = 0.55f, sizeEnd = 1.6f, gravity = 0.3f, drag = 2f, arcStart = 20f, arc = 140f, radius = 0.2f,
                colorA = new Color(0.4f, 0.36f, 0.32f, 0.6f), colorB = new Color(0.55f, 0.5f, 0.45f, 0.5f), sortingOrder = 4,
            });
        }

        private IEnumerator ThrowSlowMotion()
        {
            SetThrowSlow(ThrowSlowScale);
            float start = Time.unscaledTime;
            while (!backstepLanded && Time.unscaledTime - start < ThrowSlowMaxReal) yield return null;
            for (float t = 0f; t < ThrowSlowRecover; t += Time.unscaledDeltaTime)
            {
                float k = t / ThrowSlowRecover;
                SetThrowSlow(Mathf.Lerp(ThrowSlowScale, 1f, k * k));
                yield return null;
            }
            SetThrowSlow(1f);
        }

        // 일시정지(timeScale 0) 중에는 건드리지 않는다. 1이 되면 슬로모션이 끝난 것으로 본다.
        private void SetThrowSlow(float scale)
        {
            if (Time.timeScale <= 0f) return;
            Time.timeScale = scale;
            throwSlowActive = scale < 1f;
        }

        private IEnumerator WalkIn(System.Action pollSkip)
        {
            if (playerMovement == null) yield break;
            float startX = player.transform.position.x;
            playerMovement.SetCutsceneWalk(1f);
            for (float t = 0f; t < WalkInMaxSeconds; t += Time.deltaTime)
            {
                pollSkip();
                if (player == null || player.transform.position.x - startX >= WalkInDistance) break;
                yield return null;
            }
            playerMovement.SetCutsceneWalk(0f);
            playerMovement.Face(Vector2.right);
            yield return new WaitForSeconds(0.25f);
        }

        // 평소 전투 카메라로 돌린다: 네크로시아를 따라가고, 기본 크기·높이로.
        private void RestoreCamera()
        {
            if (cameraFollow == null) return;
            cameraFollow.ClearViewOverride();
            cameraFollow.ResetZoom(0.6f);
            if (player != null) cameraFollow.SetTarget(player.transform, CameraPanSmoothTime);
        }

        // 대사 한 줄을 띄우고 [Z]/Enter를 기다린다. Esc(스킵 가능할 때)면 onSkip.
        private IEnumerator WaitLine(bool necrosia, string text, System.Action onSkip)
        {
            if (necrosia) dialogueUI?.ShowNecrosia(text + (skippable ? SkipHint : NecrosiaNextHint));
            else ShowBossLine(dialogueUI, skippable ? text + SkipHint : text);
            // 대사가 바뀐 그 프레임의 입력으로 바로 다음 대사가 넘어가지 않게 한 프레임 쉰다.
            yield return null;
            while (!AdvancePressed())
            {
                if (SkipPressed()) { onSkip(); yield break; }
                yield return null;
            }
        }

        // ---- 뒤로 물러나기: 루나벨 결착에서 쓴 "뒤로 날아가 착지" 모션(Art/Necrosia/Landing 4장) ----
        //   1장 다리를 모으며 뒤로 뛰어오름 → 2장 한쪽 무릎을 꿇고 낫을 땅에 박은 채 미끄러짐 → 3장 버팀 → 4장 일어섬.
        private const float BackstepDistance = 2.2f;
        private const float BackstepAirSeconds = 0.36f;
        private const float BackstepHop = 0.9f;
        private const float BackstepSlide = 0.4f;
        private const float LandBodyPixelHeight = 516f;  // 착지 시트 선 자세(4번째 장) 머리장식~부츠
        private const float LandBodyTargetHeight = 1.45f;

        private bool backstepping;
        private bool posing;
        private float savedGravity = -1f;

        private void RestoreGravity()
        {
            if (savedGravity < 0f || player == null) return;
            var body = player.GetComponent<Rigidbody2D>();
            if (body != null) body.gravityScale = savedGravity;
            savedGravity = -1f;
        }
        private SpriteRenderer playerVisual;

        // 날아오는 검을 보고 네크로시아가 알리아스를 바라본 채 뒤로 훌쩍 뛰어 물러난다.
        private IEnumerator Backstep(float throwDir)
        {
            if (player == null) yield break;
            backstepping = true;
            var frames = Resources.LoadAll<Sprite>("Art/Necrosia/Landing");
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            bool land = frames.Length >= 4;
            var visualT = player.transform.Find("Visual");
            playerVisual = visualT != null ? visualT.GetComponent<SpriteRenderer>() : null;
            var body = player.GetComponent<Rigidbody2D>();
            float facing = -throwDir; // 알리아스 쪽
            playerMovement?.Face(new Vector2(facing, 0f));

            float startX = player.transform.position.x;
            float groundY = player.transform.position.y;
            float toX = startX + throwDir * BackstepDistance;
            savedGravity = body != null ? body.gravityScale : 1f;
            if (body != null) { body.gravityScale = 0f; body.linearVelocity = Vector2.zero; }

            if (land) HoldPose(frames[0], facing);
            Aethoria.Bootstrap.SfxPlayer.TryPlay(Aethoria.Bootstrap.SfxPlayer.NecrosiaJump, 0.7f);
            Dust(new Vector2(startX, groundY), throwDir);
            for (float t = 0f; t < BackstepAirSeconds; t += Time.deltaTime)
            {
                float k = t / BackstepAirSeconds;
                SetPlayer(Mathf.Lerp(startX, toX, 1f - (1f - k) * (1f - k)), groundY + Mathf.Sin(k * Mathf.PI) * BackstepHop, body);
                yield return null;
            }
            SetPlayer(toX, groundY, body);
            RestoreGravity();
            backstepLanded = true; // 피해 착지했다: 슬로모션이 풀리기 시작한다

            // 한쪽 무릎을 꿇고 낫을 박은 채 조금 더 미끄러지며 버틴다.
            if (land) HoldPose(frames[1], facing);
            Aethoria.Bootstrap.SfxPlayer.TryPlay(Aethoria.Bootstrap.SfxPlayer.NecrosiaJump, 0.4f);
            if (cameraFollow != null) cameraFollow.Shake(0.15f, 0.1f);
            float slideTo = toX + throwDir * BackstepSlide;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                float k = 1f - (1f - t / 0.25f) * (1f - t / 0.25f);
                SetPlayer(Mathf.Lerp(toX, slideTo, k), groundY, body);
                if (Random.value < 0.35f) Dust(new Vector2(player.transform.position.x, groundY), throwDir);
                if (land && t > 0.14f && playerVisual != null && playerVisual.sprite == frames[1]) HoldPose(frames[2], facing);
                yield return null;
            }
            SetPlayer(slideTo, groundY, body);
            yield return new WaitForSeconds(0.18f);
            if (land) HoldPose(frames[3], facing);
            yield return new WaitForSeconds(0.22f);
            ReleasePose();
            playerMovement?.Face(new Vector2(facing, 0f));
            backstepping = false;
        }

        private void SetPlayer(float x, float y, Rigidbody2D body)
        {
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
                body.position = new Vector2(x, y);
            }
            player.transform.position = new Vector3(x, y, player.transform.position.z);
        }

        // 걷기·점프 그림을 잠시 끄고 한 장을 붙잡아 둔다(착지 시트 몸 키에 맞춰 크기를 맞춘다).
        private void HoldPose(Sprite frame, float facing)
        {
            if (playerVisual == null || frame == null) return;
            var walk = player.GetComponent<WalkSpriteAnimator>();
            var jump = player.GetComponent<JumpSpriteAnimator>();
            if (walk != null) walk.enabled = false;
            if (jump != null) jump.enabled = false;
            playerVisual.sprite = frame;
            playerVisual.flipX = facing < 0f;
            SkillFrameNormalizer.ApplyBody(playerVisual.transform, frame, LandBodyPixelHeight, LandBodyTargetHeight);
            posing = true;
        }

        private void ReleasePose()
        {
            if (!posing || player == null) return;
            posing = false;
            if (playerVisual != null) SkillFrameNormalizer.Reset(playerVisual.transform);
            var walk = player.GetComponent<WalkSpriteAnimator>();
            var jump = player.GetComponent<JumpSpriteAnimator>();
            if (walk != null) walk.enabled = true;
            if (jump != null) jump.enabled = true;
        }

        private void Dust(Vector2 at, float dir)
        {
            Aethoria.Fx.FxUtil.Burst(at, new Aethoria.Fx.FxUtil.BurstSpec
            {
                count = 5, lifeMin = 0.35f, lifeMax = 0.6f, speedMin = 0.5f, speedMax = 1.6f,
                sizeMin = 0.25f, sizeMax = 0.45f, sizeEnd = 1.6f, gravity = -0.05f, drag = 2f,
                arcStart = dir < 0f ? 100f : 20f, arc = 60f, radius = 0.15f,
                colorA = new Color(0.45f, 0.4f, 0.38f, 0.5f), colorB = new Color(0.6f, 0.55f, 0.5f, 0.4f), sortingOrder = 4,
            });
        }

        // 보스가 착지하면 꽂혀 있던 검은 보랏빛으로 흩어져 사라진다(주인의 손으로 돌아간 것처럼).
        private void ReclaimSword()
        {
            if (thrownSword == null) return;
            Aethoria.Fx.FxUtil.Burst(thrownSword.transform.position + Vector3.up * 0.9f, new Aethoria.Fx.FxUtil.BurstSpec
            {
                count = 22, lifeMin = 0.4f, lifeMax = 0.8f, speedMin = 0.6f, speedMax = 2.4f,
                sizeMin = 0.2f, sizeMax = 0.45f, sizeEnd = 0.2f, gravity = -0.2f, drag = 1.5f, arcStart = 0f, arc = 360f, radius = 0.6f,
                colorA = new Color(0.72f, 0.45f, 1f, 0.9f), colorB = new Color(0.4f, 0.2f, 0.7f, 0.8f), sortingOrder = 4,
            });
            Destroy(thrownSword);
            thrownSword = null;
        }

        // 박차고 뛰어오른 바위가 흔들리다 부서져 내려앉으며 사라진다. 밟는 판은 곧바로 없앤다.
        private IEnumerator CrumbleHill(GameObject rock)
        {
            foreach (var c in rock.GetComponents<Collider2D>()) c.enabled = false;
            var effector = rock.GetComponent<PlatformEffector2D>();
            if (effector != null) effector.enabled = false;
            var renderer = rock.GetComponent<SpriteRenderer>();
            Vector3 origin = rock.transform.position;
            Vector3 top = renderer != null ? new Vector3(origin.x, renderer.bounds.max.y - 0.5f, 0f) : origin;
            Aethoria.Fx.FxUtil.Burst(top, new Aethoria.Fx.FxUtil.BurstSpec
            {
                count = 18, lifeMin = 0.5f, lifeMax = 1f, speedMin = 0.8f, speedMax = 2.5f,
                sizeMin = 0.3f, sizeMax = 0.6f, sizeEnd = 1.5f, gravity = 0.4f, drag = 1.5f, arcStart = 0f, arc = 180f, radius = 0.8f,
                colorA = new Color(0.35f, 0.25f, 0.45f, 0.7f), colorB = new Color(0.5f, 0.45f, 0.55f, 0.6f), sortingOrder = 2,
            });

            for (float t = 0f; t < 0.35f && rock != null; t += Time.deltaTime)
            {
                rock.transform.position = origin + (Vector3)(Random.insideUnitCircle * 0.06f);
                yield return null;
            }
            float fall = 0f;
            for (float t = 0f; t < 1.1f && rock != null; t += Time.deltaTime)
            {
                fall += 9f * t * Time.deltaTime;
                rock.transform.position = origin + new Vector3(0f, -fall, 0f);
                if (renderer != null) renderer.color = new Color(1f, 1f, 1f, 1f - t / 1.1f);
                if (Random.value < 0.25f)
                    Aethoria.Fx.FxUtil.Burst(rock.transform.position + new Vector3(Random.Range(-1f, 1f), 0.3f, 0f), new Aethoria.Fx.FxUtil.BurstSpec
                    {
                        count = 2, lifeMin = 0.4f, lifeMax = 0.7f, speedMin = 0.2f, speedMax = 0.8f,
                        sizeMin = 0.15f, sizeMax = 0.3f, sizeEnd = 0.6f, gravity = 0.6f, arcStart = 200f, arc = 140f, radius = 0.3f,
                        colorA = new Color(0.4f, 0.3f, 0.5f, 0.7f), colorB = new Color(0.25f, 0.2f, 0.3f, 0.6f), sortingOrder = 2,
                    });
                yield return null;
            }
            if (rock != null) Destroy(rock);
        }

        private bool SkipPressed()
        {
            var keyboard = Keyboard.current;
            return skippable && keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        }

        private static bool AdvancePressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            return NpcDialogueUI.AdvancePressed(keyboard, allowEnter: true); // 타이핑 마저 보여 주기/다음 장은 대화창이 먼저 쓴다
        }

        // 착지 직후(또는 연출이 중간에 끊겼을 때) 조작과 카메라를 원래대로 돌려준다. 두 번 불려도 안전하다.
        private void Finish()
        {
            if (finished) return;
            finished = true;
            RestoreGravity();
            ReleasePose();

            if (playerMovement != null)
            {
                playerMovement.SetCutsceneWalk(0f);
                playerMovement.LungeX = 0f;
                playerMovement.SetCutsceneLocked(false);
            }
            if (cameraFollow != null)
            {
                RestoreCamera();
                cameraFollow.ResetSmoothTime();
            }
        }

        // 연출 도중 스테이지가 다시 지어지면(포탈/사망 등) 보스와 함께 지워지므로, 막아 둔 것들을 풀고 나간다.
        private void OnDestroy()
        {
            if (thrownSword != null) Destroy(thrownSword);
            if (throwSlowActive && Time.timeScale > 0f) Time.timeScale = 1f; // 슬로모션 도중 지워져도 시간이 느린 채로 남지 않게
            RestoreGravity();
            ReleasePose();
            if (finished) return;
            dialogueUI?.Hide();
            Finish();
        }
    }
}
