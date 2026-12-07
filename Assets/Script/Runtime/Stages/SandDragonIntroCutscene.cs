using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Monsters;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 고대의 황금룡 등장 연출(마지막 폐허 맵). 모래룡은 처음엔 땅속에 숨어 있어 아무것도 보이지 않는다.
    // 네크로시아가 일정 거리까지 걸어오면: 조작을 막고 땅이 울린다 → 카메라가 빈 땅을 클로즈업 → 모래가 터지며
    // 모래룡이 땅 밑에서 솟아오른다(지하 분출 8프레임, Emerge) → 포효(포효 6프레임, Roar — 입을 크게 벌리는 순간
    // 화면이 크게 흔들리고 입에서 모래빛 충격파 고리가 연달아 퍼지며 화면이 번쩍인다 + 포효 효과음) →
    // 카메라가 네크로시아를 클로즈업 → 네크로시아 대사 → 모래룡이 땅을 내려찍어 출구(뒤쪽 포탈) 밑에서 꼬리를 솟구쳐 출구를
    // 부순다(카메라가 출구로 넘어가 보여 줌) → 다시 네크로시아 클로즈업 → 대사 → 화면이 원래대로 돌아오며 그 자리에서 전투 시작.
    // 이 연출을 이미 본 세이브(두 번째 만남부터)는 Esc로 건너뛰면 모래룡이 바로 나타나고(출구는 부서진 채로) 곧장 전투가 열린다.
    public class SandDragonIntroCutscene : MonoBehaviour
    {
        // 모래룡과 이만큼 가까워지면 연출이 시작된다.
        public const float TriggerDistance = 10f;
        // 보스 맵에 들어와서는 폐허 곡이 이어지다가, 모래룡이 땅을 뚫고 솟아오르는 순간 보스 곡으로 바뀐다
        // (Sound/Game Bgm/3_보스/고대의 황금룡 (잊혀진 폐허)/Map_Bgm.mp4, 3분 58초).
        public const string BossBgmPath = "Audio/Bgm/sand_dragon_boss";

        private const float RumbleDuration = 1.0f;
        private const float RumbleMagnitude = 0.06f;
        private const float CameraPanSmoothTime = 0.5f;
        // 모래룡을 두 배로 키운 뒤로는 솟아오르는 모습(키 약 7유닛)이 다 들어오도록, 기본 화면(4)보다 살짝 넓게 잡는다.
        // 카메라는 바닥 높이를 화면에서 그대로 두므로 넓히면 위쪽이 더 보인다.
        private const float DragonCloseUpSize = 5.2f;
        private const float PlayerCloseUpSize = 2.2f;
        private const float ZoomDuration = 0.7f;

        // 땅 밑에서 솟아오르기(Emerge 8프레임). 모래가 터지는 동안 땅도 같이 흔들린다.
        private const string EmergePath = "Art/Monsters/SandDragon/Emerge";
        private const float EmergeDuration = 1.6f;
        private const float EmergeShakeMagnitude = 0.12f;

        // 포효(Roar 8프레임). 입을 크게 벌리는 5번째 프레임쯤(RoarImpactTiming)에 충격파가 터진다.
        // 전투 중 포효(SandDragonAI.RoarRoutine)도 같은 그림을 쓰고, 입을 벌리는 순간 BattleRoarImpact로 효과만 받아 띄운다.
        private const string RoarPath = SandDragonAI.RoarPath;
        private const float BattleRoarShakeDuration = 1.0f;
        private const float BattleRoarShakeMagnitude = 0.3f;
        private const float RoarDuration = 1.3f;
        private const float RoarImpactTiming = 0.5f;
        private const float RoarHold = 1.4f;             // 충격 뒤 흔들림이 가라앉을 때까지
        private const float RoarShakeDuration = 1.6f;
        private const float RoarShakeMagnitude = 0.55f;   // 땅울림(0.06)의 약 9배 — 화면이 크게 요동친다
        private const float RoarZoomPunch = 0.82f;        // 충격 순간 클로즈업을 이 비율까지 확 당겼다가 되돌린다
        private const int ShockwaveRings = 4;
        private const float ShockwaveInterval = 0.14f;
        private const float ShockwaveDuration = 0.75f;
        private const float ShockwaveMaxSize = 11f;       // 고리 지름(유닛)
        private static readonly Color ShockwaveColor = new Color(1f, 0.86f, 0.55f, 0.85f);
        private const float FlashAlpha = 0.45f;
        private const float FlashDuration = 0.35f;


        private static readonly string[] NecrosiaLines =
        {
            "...땅 밑에서 깨어난 건가. 폐허의 오래된 기록을 지켜 온 수호룡.",
            "미안하지만 비켜 줘야겠다. 그 문 너머의 기록, 내가 확인해야 하니까.",
        };

        // 대사가 끝나면 모래룡이 땅을 내려찍어, 네크로시아가 들어온 출구(뒤쪽 포탈) 밑에서 꼬리를 솟구쳐 출구를 부순다.
        // 카메라가 출구로 넘어가 부서지는 모습을 보여 주고, 네크로시아에게 돌아와 한마디 한 뒤 전투가 열린다.
        private const float ExitWarnTime = 0.9f;           // 출구 밑 모래가 들썩이는 시간(그 사이 카메라가 출구로 넘어간다)
        private const float ExitCameraSmoothTime = 0.3f;
        private const float ExitBreakHold = 1.3f;          // 부서진 뒤 잠깐 보여 주는 시간
        private const float ExitShatterDuration = 0.35f;
        private const float ExitShakeDuration = 0.6f;
        private const float ExitShakeMagnitude = 0.3f;

        private static readonly string[] AfterExitLines =
        {
            "...퇴로를 끊었나.",
            "상관없다. 어차피 물러설 생각은 없었으니까.",
        };

        private Portal exitPortal;
        private bool exitBroken;

        // 보스 맵의 뒤쪽 포탈(유일한 출구). 모래룡을 만든 뒤에 생기므로 GameBootstrap이 따로 알려 준다.
        public void SetExitPortal(Portal portal) => exitPortal = portal;
        private const string PlayerNextHint = "   <color=#B98CE8>[Z]</color>";
        private const string PlayerSkipHint = "   <color=#B98CE8>[Esc] 스킵</color>";

        private SandDragonAI dragon;
        private Monster dragonMonster;
        private SpriteRenderer dragonRenderer;
        private MonsterAttackSpriteAnimator dragonAttack;
        private Character player;
        private CharacterMovement2D playerMovement;
        private NpcDialogueUI dialogueUI;
        private CameraFollow cameraFollow;
        private System.Action onReveal;
        private System.Action onShown;
        private bool skippable;
        private bool started;
        public bool Started => started;   // 진입로 땅울림(ApproachTremor)이 멈출 때를 안다
        private bool revealed;
        private bool finished;

        private Vector3 restPosition;

        public void Initialize(SandDragonAI dragonAI, Character targetPlayer, NpcDialogueUI dialogue,
            bool skippable, System.Action onShown, System.Action onReveal)
        {
            dragon = dragonAI;
            dragonMonster = dragonAI.GetComponent<Monster>();
            dragonRenderer = dragonAI.GetComponent<SpriteRenderer>();
            dragonAttack = dragonAI.GetComponent<MonsterAttackSpriteAnimator>();
            player = targetPlayer;
            playerMovement = player != null ? player.GetComponent<CharacterMovement2D>() : null;
            dialogueUI = dialogue;
            this.skippable = skippable;
            this.onShown = onShown;
            this.onReveal = onReveal;

            if (dragonAttack != null)
            {
                dragonAttack.AddClip("Emerge", EmergePath);
                dragonAttack.AddClip("Roar", RoarPath);
            }

            dragon.OnRoarImpact += BattleRoarImpact;
            dragon.HoldForIntro(true);
            restPosition = dragon.transform.position;
            SetDragonVisible(false);
        }

        private void Start()
        {
            var cam = Camera.main;
            cameraFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            StartCoroutine(HideHealthBarOnceBuilt());
            StartCoroutine(AutoApproach());
        }

        // 2026-12-07: 알리아스처럼 보스 맵에 들어오면 조작을 막고 네크로시아가 알아서 황금룡 쪽으로 걸어간다
        // (진입로 땅울림·모래 흘러내림을 보며 걸어감). 연출 시작 거리(TriggerDistance)에 닿으면 Update가 연출을 연다.
        // 연출을 본 적 있으면 Esc로 걷기까지 건너뛸 수 있다.
        private const float ApproachMaxSeconds = 12f; // 무언가에 막혀도 조작이 영영 잠기지 않게

        // 걸어가는 동안 흘러가는 혼잣말(2026-12-08). 진입로가 길어서 걸음을 멈추지 않고 걸어간 거리 비율마다 한 줄씩 띄운다.
        // 아직 황금룡을 못 봤으니 "무언가"로만 말한다(정체는 솟아오른 뒤의 대사에서 알아챈다).
        private static readonly (float at, string line)[] ApproachLines =
        {
            (0.05f, "폐허의 가장 깊은 곳... 여기라면 그 기록이 남아 있겠지."),
            (0.4f, "...천장에서 모래가 흘러내린다. 땅이 울리고 있어."),
            (0.75f, "발밑 깊은 곳에서 무언가가 숨 쉬고 있다. ...조심해야겠군."),
        };
        private const float ApproachLineSeconds = 2.6f; // 다음 줄이 오기 전이라도 이만큼 지나면 내린다

        private IEnumerator AutoApproach()
        {
            yield return null; // 맵 배치·플레이어 위치가 자리 잡은 뒤에 시작
            if (started || player == null || playerMovement == null || dragon == null) yield break;

            playerMovement.SetCutsceneLocked(true);
            float walkLength = Mathf.Max(0.01f, Mathf.Abs(dragon.transform.position.x - player.transform.position.x) - TriggerDistance);
            int nextLine = 0;
            float lineHideAt = -1f;
            for (float t = 0f; t < ApproachMaxSeconds && !started; t += Time.deltaTime)
            {
                if (player == null || player.IsDead) break;
                if (SkipPressed())
                {
                    skipped = true;
                    break;
                }
                playerMovement.SetCutsceneWalk(dragon.transform.position.x >= player.transform.position.x ? 1f : -1f);

                float left = Mathf.Abs(dragon.transform.position.x - player.transform.position.x) - TriggerDistance;
                float progress = 1f - left / walkLength;
                if (dialogueUI != null && nextLine < ApproachLines.Length && progress >= ApproachLines[nextLine].at)
                {
                    dialogueUI.ShowNecrosia(ApproachLines[nextLine].line + (skippable ? PlayerSkipHint : ""));
                    lineHideAt = t + ApproachLineSeconds;
                    nextLine++;
                }
                if (lineHideAt > 0f && t >= lineHideAt)
                {
                    dialogueUI?.Hide();
                    lineHideAt = -1f;
                }
                yield return null;
            }
            playerMovement.SetCutsceneWalk(0f);
            if (lineHideAt > 0f) dialogueUI?.Hide(); // 땅울림 연출이 시작되면 혼잣말은 내린다
            if (started) yield break; // 연출(Run)이 이어받았다(Run이 조작 잠금을 유지한다)

            if (skipped && player != null && !player.IsDead)
            {
                started = true;
                StartCoroutine(Run()); // skipped라 곧장 SkipToBattle로 넘어간다
            }
            else playerMovement.SetCutsceneLocked(false);
        }

        // 머리 위 체력바(MonsterHealthBar)는 Start에서 만들어져 Initialize 때는 아직 없다. 한 프레임 뒤에 다시 숨긴다.
        private IEnumerator HideHealthBarOnceBuilt()
        {
            yield return null;
            if (!revealed) SetDragonVisible(dragonRenderer != null && dragonRenderer.enabled, showHealthBar: false);
        }

        private void Update()
        {
            if (started || player == null || dragon == null || player.IsDead) return;
            if (Mathf.Abs(dragon.transform.position.x - player.transform.position.x) > TriggerDistance) return;
            started = true;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            if (playerMovement != null)
            {
                playerMovement.SetCutsceneLocked(true);
                playerMovement.Face(Vector2.right);
            }
            onShown?.Invoke();

            // 1) 땅이 울린다(아직 아무것도 없다).
            if (cameraFollow != null) cameraFollow.Shake(RumbleDuration, RumbleMagnitude);
            yield return Wait(RumbleDuration * 0.6f);
            if (skipped) { yield return SkipToBattle(); yield break; }

            // 2) 빈 땅 클로즈업 → 모래가 터지며 모래룡이 솟아오른다.
            if (cameraFollow != null)
            {
                cameraFollow.SetTarget(dragon.transform, CameraPanSmoothTime);
                cameraFollow.ZoomTo(DragonCloseUpSize, ZoomDuration);
            }
            yield return Wait(ZoomDuration + 0.2f);
            if (skipped) { yield return SkipToBattle(); yield break; }

            SetDragonVisible(true, showHealthBar: false);
            BgmPlayer.Play(BossBgmPath, 0f, restartIfPlaying: false);
            if (dragonAttack != null) dragonAttack.PlayClip("Emerge", EmergeDuration);
            if (cameraFollow != null) cameraFollow.Shake(EmergeDuration, EmergeShakeMagnitude);
            yield return Wait(EmergeDuration);
            if (skipped) { yield return SkipToBattle(); yield break; }

            // 3) 포효: 입을 크게 벌리는 순간 충격파.
            if (dragonAttack != null) dragonAttack.PlayClip("Roar", RoarDuration);
            SfxPlayer.Play(SfxPlayer.SandDragonRoar);
            yield return Wait(RoarDuration * RoarImpactTiming);
            if (skipped) { yield return SkipToBattle(); yield break; }
            RoarImpact();
            yield return Wait(RoarHold);
            Reveal();
            if (skipped) { yield return SkipToBattle(); yield break; }

            // 이름 자막(BossTitleCard)은 모래룡을 비춘 채로 다 보여 준 뒤에 네크로시아에게 넘어간다
            // (예전에는 자막이 네크로시아 클로즈업 위에 떠서 어색했다).
            while (Aethoria.UI.BossTitleCard.IsShowing && !skipped)
            {
                if (SkipPressed()) skipped = true;
                yield return null;
            }
            if (skipped) { yield return SkipToBattle(); yield break; }

            // 4) 네크로시아 클로즈업 → 대사.
            if (cameraFollow != null && player != null)
            {
                cameraFollow.SetTarget(player.transform, CameraPanSmoothTime);
                cameraFollow.ZoomTo(PlayerCloseUpSize, ZoomDuration);
            }
            yield return Wait(ZoomDuration + 0.2f);
            if (skipped) { yield return SkipToBattle(); yield break; }

            // 모래룡 이름 자막(BossTitleCard)이 다 끝난 뒤에 대사를 시작한다.
            while (Aethoria.UI.BossTitleCard.IsShowing && !skipped) yield return null;
            if (skipped) { yield return SkipToBattle(); yield break; }
            yield return Monologue(NecrosiaLines);
            if (skipped) { yield return SkipToBattle(); yield break; }

            // 5) 모래룡이 꼬리로 출구를 부순다 → 다시 네크로시아 클로즈업 → 대사.
            if (exitPortal != null && dragon != null)
            {
                yield return SmashExit();
                if (skipped) { yield return SkipToBattle(); yield break; }

                if (cameraFollow != null && player != null)
                {
                    cameraFollow.SetTarget(player.transform, CameraPanSmoothTime);
                    cameraFollow.ZoomTo(PlayerCloseUpSize, ZoomDuration);
                }
                yield return Wait(ZoomDuration + 0.2f);
                if (skipped) { yield return SkipToBattle(); yield break; }

                yield return Monologue(AfterExitLines);
                if (skipped) { yield return SkipToBattle(); yield break; }
            }

            // 6) 화면을 되돌리고 전투.
            if (cameraFollow != null)
            {
                cameraFollow.SetTarget(player.transform, 0.12f);
                cameraFollow.ResetZoom(0.35f);
            }
            yield return DashIntoBattle();
        }

        private bool skipped;

        private IEnumerator Monologue(string[] lines)
        {
            foreach (var line in lines)
            {
                dialogueUI?.ShowNecrosia(line + (skippable ? PlayerSkipHint : "") + PlayerNextHint);
                yield return null; // 대사가 바뀐 그 프레임의 입력으로 바로 넘어가지 않게
                while (!AdvancePressed())
                {
                    if (SkipPressed()) { skipped = true; break; }
                    yield return null;
                }
                if (skipped) break;
            }
            dialogueUI?.Hide();
        }

        // 화면을 넓혀 모래룡을 비춘 채 땅을 내려찍게 하고, 앞발이 닿는 순간 카메라를 출구로 넘긴다.
        // 출구 밑 모래가 들썩이다 꼬리가 솟는 순간 출구가 부서진다.
        private IEnumerator SmashExit()
        {
            if (cameraFollow != null)
            {
                cameraFollow.SetTarget(dragon.transform, CameraPanSmoothTime);
                cameraFollow.ResetZoom(ZoomDuration);
            }
            yield return Wait(ZoomDuration);
            if (skipped) yield break;

            Vector2 exitGround = new Vector2(ExitVisualX(), dragon.transform.position.y);
            float facing = exitGround.x < dragon.transform.position.x ? -1f : 1f;
            yield return Wait(dragon.PlayCutsceneSlam(facing));
            if (skipped) yield break;

            if (cameraFollow != null)
            {
                cameraFollow.Shake(0.4f, 0.15f);
                cameraFollow.SetTarget(exitPortal.transform, ExitCameraSmoothTime);
            }
            dragon.PlayCutsceneTail(exitGround, facing, ExitWarnTime, () => BreakExit(instant: false));
            while (!exitBroken && !skipped)
            {
                if (SkipPressed()) skipped = true;
                yield return null;
            }
            if (skipped) yield break;
            yield return Wait(ExitBreakHold);
        }

        // 포탈 그림(테두리/소용돌이)은 콜라이더보다 맵 안쪽으로 물려 그려지므로, 그림 가운데에 꼬리를 세운다.
        private float ExitVisualX()
        {
            var renderers = exitPortal.GetComponentsInChildren<SpriteRenderer>();
            if (renderers.Length == 0) return exitPortal.transform.position.x;
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds.center.x;
        }

        // 출구를 부순다: 더는 밟아도 넘어가지 않게 판정을 끄고, 모래빛 충격파와 함께 오그라들며 사라진다.
        // instant면(건너뛰기) 효과 없이 바로 없앤다. 두 번 불려도 안전하다.
        private void BreakExit(bool instant)
        {
            if (exitBroken || exitPortal == null) { exitBroken = true; return; }
            exitBroken = true;
            foreach (var c in exitPortal.GetComponentsInChildren<Collider2D>()) c.enabled = false;
            var portalGO = exitPortal.gameObject;
            if (instant)
            {
                Destroy(portalGO);
                return;
            }

            var renderers = portalGO.GetComponentsInChildren<SpriteRenderer>();
            Vector3 center = portalGO.transform.position;
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                center = bounds.center;
            }
            if (cameraFollow != null) cameraFollow.Shake(ExitShakeDuration, ExitShakeMagnitude);
            ShockwaveBurst.Play(this, center, portalGO.transform.parent, new ShockwaveBurst.Settings
            {
                rings = 3,
                interval = 0.1f,
                duration = 0.6f,
                maxSize = 6f,
                squash = 0.8f,
                ringColor = ShockwaveColor,
                flashColor = new Color(1f, 0.9f, 0.65f, 0.3f),
                flashDuration = 0.25f,
                sortingOrder = 55,
            });
            StartCoroutine(ShatterPortal(portalGO, renderers));
        }

        private IEnumerator ShatterPortal(GameObject portalGO, SpriteRenderer[] renderers)
        {
            Vector3 startScale = portalGO.transform.localScale;
            var startColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) startColors[i] = renderers[i].color;
            for (float t = 0f; t < ExitShatterDuration && portalGO != null; t += Time.deltaTime)
            {
                float k = t / ExitShatterDuration;
                // 옆으로 살짝 부풀었다가 위아래로 찌그러지며 오그라든다.
                portalGO.transform.localScale = new Vector3(startScale.x * (1f + 0.25f * Mathf.Sin(k * Mathf.PI)) * (1f - k * 0.6f),
                    startScale.y * (1f - k), startScale.z);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    Color c = startColors[i];
                    renderers[i].color = new Color(c.r, c.g, c.b, c.a * (1f - k));
                }
                yield return null;
            }
            if (portalGO != null) Destroy(portalGO);
        }

        private IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds && !skipped; t += Time.deltaTime)
            {
                if (SkipPressed()) skipped = true;
                yield return null;
            }
        }

        private IEnumerator DashIntoBattle()
        {
            if (player == null || dragon == null) { FinishAndBegin(); yield break; }

            // 2026-12-05: 대사 뒤 황금룡을 향해 대시하던 것을 뺐다 — 그 자리에서 황금룡을 바라본 채 전투를 연다.
            if (playerMovement != null) playerMovement.Face(Vector2.right);
            yield return new WaitForSeconds(0.15f);
            FinishAndBegin();
        }

        // 건너뛰기: 남은 연출을 정리하고 모래룡을 제자리에 드러낸 뒤 바로 전투를 연다.
        private IEnumerator SkipToBattle()
        {
            dialogueUI?.Hide();
            if (dragonAttack != null) dragonAttack.Stop();
            Reveal();
            BreakExit(instant: true); // 건너뛰어도 출구는 부서진 채로 전투가 열린다
            if (cameraFollow != null && player != null)
            {
                cameraFollow.SetTarget(player.transform, 0.12f);
                cameraFollow.ResetZoom(0.25f);
            }
            yield return DashIntoBattle();
        }

        private void Reveal()
        {
            if (revealed) return;
            revealed = true;
            // 솟아오르기 전에 건너뛰었어도 모래룡이 나타나는 순간 보스 곡으로 바꾼다(이미 나오고 있으면 그대로 둔다).
            BgmPlayer.Play(BossBgmPath, 0f, restartIfPlaying: false);
            SetDragonVisible(true, showHealthBar: true);
            onReveal?.Invoke();
        }

        private void FinishAndBegin()
        {
            Finish();
            if (dragon != null) dragon.HoldForIntro(false);
        }

        // ---- 보이기/가리기 ----

        private void SetDragonVisible(bool visible, bool showHealthBar = false)
        {
            if (dragonRenderer != null) dragonRenderer.enabled = visible;
            foreach (Transform child in dragon.transform)
            {
                if (child.name.StartsWith("HealthBar")) child.gameObject.SetActive(visible && showHealthBar);
            }
        }

        // 포효 충격: 화면을 크게 흔들고, 클로즈업을 확 당겼다 되돌리고, 화면을 모래빛으로 번쩍이고,
        // 입에서 충격파 고리를 연달아 퍼뜨린다.
        private void RoarImpact()
        {
            if (cameraFollow != null)
            {
                cameraFollow.Shake(RoarShakeDuration, RoarShakeMagnitude);
                StartCoroutine(ZoomPunch());
            }
            Shockwaves();
        }

        // 전투 중 포효: 클로즈업은 하지 않고, 화면을 흔들고 번쩍이고 충격파 고리만 띄운다.
        private void BattleRoarImpact()
        {
            if (cameraFollow != null) cameraFollow.Shake(BattleRoarShakeDuration, BattleRoarShakeMagnitude);
            Shockwaves();
        }

        private IEnumerator ZoomPunch()
        {
            cameraFollow.ZoomTo(DragonCloseUpSize * RoarZoomPunch, 0.06f);
            yield return new WaitForSeconds(0.12f);
            cameraFollow.ZoomTo(DragonCloseUpSize, 0.5f);
        }

        // 모래룡 입 위치(원화가 오른쪽을 보므로, 뒤집혀 있으면 왼쪽). 입은 피벗에서 약 1.3유닛 옆, 5.3유닛 위에 있다(포효 5번째 프레임).
        private Vector3 MouthPosition()
        {
            float facing = dragonRenderer != null && dragonRenderer.flipX ? -1f : 1f;
            return dragon.transform.position + new Vector3(facing * 1.3f, 5.3f, 0f);
        }

        // 입에서 모래빛 충격파 고리를 연달아 퍼뜨리고 화면을 모래빛으로 번쩍인다(ShockwaveBurst).
        private void Shockwaves()
        {
            ShockwaveBurst.Play(this, MouthPosition(), dragon.transform.parent, new ShockwaveBurst.Settings
            {
                rings = ShockwaveRings,
                interval = ShockwaveInterval,
                duration = ShockwaveDuration,
                maxSize = ShockwaveMaxSize,
                squash = 0.8f,
                ringColor = ShockwaveColor,
                flashColor = new Color(1f, 0.9f, 0.65f, FlashAlpha),
                flashDuration = FlashDuration,
                sortingOrder = 55,
            });
        }

        // ---- 입력 ----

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

        // 조작과 카메라를 원래대로 돌려준다. 두 번 불려도 안전하다.
        private void Finish()
        {
            if (finished) return;
            finished = true;
            if (playerMovement != null) playerMovement.SetCutsceneLocked(false);
            if (cameraFollow != null)
            {
                if (player != null) cameraFollow.SetTarget(player.transform, CameraPanSmoothTime);
                cameraFollow.ResetSmoothTime();
                cameraFollow.ResetZoom(0.3f);
            }
        }

        // 연출 도중 스테이지가 다시 지어지면(포탈/사망 등) 막아 둔 것들을 풀고 나간다.
        private void OnDestroy()
        {
            if (!started || finished) return;
            dialogueUI?.Hide();
            Finish();
        }
    }
}
