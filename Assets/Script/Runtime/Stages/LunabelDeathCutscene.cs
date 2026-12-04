using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Monsters;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 루나벨(최종보스) 처치 연출. 2페이즈 체력이 0이 되는 순간 루나벨을 네크로시아 바로 앞으로 옮기고 패배 모션의 첫 프레임으로
    // 바꿔 둔다(전투가 열린 자리는 언덕 왼쪽이라 원래 자리에 두면 화면에 안 보이고, 2페이즈 모습이 먼저 비치는 것도 막는다).
    // 그다음:
    //   1) 패배 모션(Art/Monsters/FinalBoss/Phase1/Defeat, 고딕 엘프의 몰락과 소멸 12프레임)을 7번째(무릎 꿇고 바닥을 짚음)까지 재생하고,
    //      (2026-11-30: 파일을 defeat_01~12로 바꿔 순서대로 정렬되게 했다 — 예전 이름은 1,10,11,12,2…로 섞여 재생됐다.
    //       프레임마다 몸이 닿는 맨 아래를 칸 바닥선에 맞춰 다시 잘라, 쓰러진 모습이 공중에 떠 보이지 않는다.)
    //   2) 그 모습으로 네크로시아와 마지막 대화를 나눈 뒤([Z]/Enter로 넘김) 나머지 프레임으로 완전히 쓰러지고,
    //   3) 서서히 사라지고,
    //   4) onFinished(마을 노아 앞으로 돌아가기)를 부른다.
    // 보상(경험치/골드/드랍/퀘스트)은 쓰러진 순간 Monster.OnDied/AnyDied로 이미 처리된다.
    // 2026-12-04: 1) 앞에 둘이 맞붙다가 붉은 일섬으로 끝내는 결착 연출(LunabelDeathCutscene.Duel.cs)이 먼저 나온다.
    // 2026-12-04(2): 결착이 있으면 2페이즈 체력이 0이 아니라 1이 되는 순간 시작한다(그동안 쓰러질 피해를 받아도 1로 버틴다).
    //   레이저 → 대시 회피 → 연속 점프 공격 → 루나벨 반격 → 낫 합 → 붉은 일섬, 그리고 붉은 일섬이 베는 순간 실제로 쓰러진다(Monster.Kill → 보상).
    [RequireComponent(typeof(Monster))]
    public partial class LunabelDeathCutscene : MonoBehaviour
    {
        public const string DefeatPath = "Art/Monsters/FinalBoss/Phase1/Defeat";
        private const float DelayAfterBattle = 0.4f;
        public const float DefeatFrameInterval = 0.13f; // 12프레임이라 예전(8프레임 x 0.16)보다 조금 빠르게
        public const float HoldAfterFall = 0.6f;
        // 마지막 대화 동안 멈춰 있는 프레임(7번째, 무릎 꿇고 바닥을 짚은 모습). 대사가 끝나면 나머지 프레임으로 완전히 쓰러진다.
        public const int DefeatHoldFrame = 7;
        public static int DefeatHoldIndex(int frameCount) => Mathf.Clamp(DefeatHoldFrame - 1, 0, Mathf.Max(0, frameCount - 1));
        public const float FadeOutDuration = 1.5f;
        private const float DelayBeforeReturn = 0.8f;
        private const float RewardBeat = 1.8f; // 드랍이 튀어 올랐다가 빨려 들어오는 시간(LootFx 자석 0.9초 + 날아오는 시간)
        // 네크로시아 앞 이만큼(유닛) 떨어진 자리에 루나벨을 세운다. 맵 끝에 걸리면 반대쪽에 세운다.
        private const float StandDistance = 2.2f;
        private const float MapEdgeMargin = 1f;
        private const string LunabelNextHint = "   <color=#E07A8A>[Z]</color>";
        private const string PlayerNextHint = "   <color=#B98CE8>[Z]</color>";

        public readonly struct Line
        {
            public readonly bool IsNecrosia;
            public readonly string Text;
            public Line(bool isNecrosia, string text) { IsNecrosia = isNecrosia; Text = text; }
        }

        // 타이틀 EXTRAS의 "루나벨 처치 장면"(LunabelDefeatReplayUI)도 같은 대사를 쓴다.
        public static readonly Line[] LastWords =
        {
            new Line(false, "...하, 하하... 이 내가... 무릎을 꿇다니."),
            new Line(true, "그날 꺾였던 낫, 이번에는 끝까지 꺾이지 않았다."),
            new Line(false, "네 낫... 아무리 피를 빨아들여도 끝까지 무뎌지지 않더라. 그날 밤의 너와는... 전혀 달라."),
            new Line(true, "빼앗긴 힘도, 이름도, 영광도. 이제 다시 내 것이다."),
            new Line(false, "후후... 축하해, 사신. 하지만 기억해 둬... 붉은 달은... 언젠가 다시... 떠오를 거야..."),
            new Line(true, "그때도 베어 주지. 몇 번이고."),
        };

        private Monster monster;
        private FinalBossAI bossAI;
        private Character player;
        private CharacterMovement2D playerMovement;
        private NpcDialogueUI dialogueUI;
        private System.Action onFinished;
        private SpriteRenderer spriteRenderer;
        private Sprite[] defeatFrames;
        private bool running;
        private bool finished;

        public void Initialize(Character targetPlayer, NpcDialogueUI dialogue, System.Action finishedCallback)
        {
            player = targetPlayer;
            playerMovement = player != null ? player.GetComponent<CharacterMovement2D>() : null;
            dialogueUI = dialogue;
            onFinished = finishedCallback;

            monster = GetComponent<Monster>();
            monster.DestroyOnDeath = false;
            monster.OnDied += HandleDied;
            monster.OnDamaged += HandleDamaged;
            bossAI = GetComponent<FinalBossAI>();
        }

        // 결착이 있는 판에서는 2페이즈 동안 쓰러질 피해를 받아도 체력 1로 버틴다(변신하는 순간 EnterPhaseTwo가 꺼 두므로 다시 켠다).
        private void Update()
        {
            if (running || monster == null || bossAI == null || !bossAI.PhaseTwoStarted) return;
            monster.SurviveLethalHit = CanDuel;
        }

        // 2페이즈 체력이 1이 되면 결착을 시작한다.
        private void HandleDamaged(Monster _, float __)
        {
            if (running || monster.IsDead || bossAI == null || !bossAI.PhaseTwoStarted || bossAI.IsTransforming) return;
            if (!CanDuel || monster.CurrentHp > 1f) return;
            running = true;
            bossAI.ClearForFinale();
            var gaze = GetComponent<LunabelGazeCurse>();
            if (gaze != null) gaze.Finished = true;
            Object.FindFirstObjectByType<BossHealthUI>()?.BlinkOutAndHide();
            // 마지막 일격의 슬로모션은 지금 바로 건다(이 타격의 히트스톱은 timeScale이 1이 아니면 걸리지 않는다).
            if (Time.timeScale > 0f) Time.timeScale = EntrySlowScale;
            entryFromLastHit = true;
            Freeze();
            if (lunaIdleFrames.Length > 0) spriteRenderer.sprite = lunaIdleFrames[0];
            StartCoroutine(Run());
        }

        // 루나벨이 다 사라진 뒤에 실제로 쓰러뜨린다. 보상·처치 기록과 드랍·레벨업 연출이 여기서 나가서,
        // 붉은 일섬이나 마지막 대화 위에 아이템 빛기둥·레벨업 슬로우가 겹치지 않는다. 방금 쓰러뜨렸으면 true.
        private bool KillForReal()
        {
            if (monster == null || monster.IsDead) return false;
            monster.SurviveLethalHit = false;
            monster.Kill();
            return true;
        }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            defeatFrames = Resources.LoadAll<Sprite>(DefeatPath);
            System.Array.Sort(defeatFrames, (a, b) => string.CompareOrdinal(a.name, b.name));
            LoadDuelFrames();
        }

        private void HandleDied(Monster _)
        {
            if (running) return;
            running = true;
            Freeze();
            // 결착 연출이 있으면 자리는 결착이 정한다(2페이즈 모습 그대로 맞붙는다).
            if (CanDuel)
            {
                if (lunaIdleFrames.Length > 0) spriteRenderer.sprite = lunaIdleFrames[0];
            }
            else PlaceInFrontOfPlayer();
            StartCoroutine(Run());
        }

        // 쓰러진 루나벨이 더 공격하거나(피의 손) 부딪히지 않게 멈춰 세우고, 대기 모션 대신 패배 모션 첫 프레임을 띄운다.
        private void Freeze()
        {
            var bossAI = GetComponent<FinalBossAI>();
            if (bossAI != null)
            {
                bossAI.StopAllCoroutines();
                bossAI.enabled = false;
            }
            var attackAnimator = GetComponent<MonsterAttackSpriteAnimator>();
            if (attackAnimator != null) attackAnimator.Stop();
            var walkAnimator = GetComponent<MonsterWalkSpriteAnimator>();
            if (walkAnimator != null) walkAnimator.enabled = false;
            var body = GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
                body.bodyType = RigidbodyType2D.Kinematic;
            }
            foreach (var col in GetComponents<Collider2D>()) col.enabled = false;
            // 순간이동 도중에 쓰러졌으면 숨겨진 몸과 차원문용 크기를 되돌린다.
            transform.localScale = Vector3.one;
            spriteRenderer.enabled = true;
            spriteRenderer.color = Color.white;
            if (defeatFrames.Length > 0) spriteRenderer.sprite = defeatFrames[0];
            HideHealthBar();
        }

        // 네크로시아가 바라보는 쪽 바로 앞(같은 바닥 높이)으로 옮기고, 서로 마주 보게 한다.
        private void PlaceInFrontOfPlayer()
        {
            if (player == null) return;
            var bounds = GameBootstrap.CurrentMapBounds;
            float side = playerMovement != null && playerMovement.FacingDirection.x < 0f ? -1f : 1f;
            float x = player.transform.position.x + side * StandDistance;
            if (x < bounds.xMin + MapEdgeMargin || x > bounds.xMax - MapEdgeMargin)
            {
                side = -side;
                x = player.transform.position.x + side * StandDistance;
            }
            // 2페이즈 루나벨은 공중(낫 휘두르기·순간이동)에서 쓰러질 수 있어서, 높이는 지금 자리가 아니라 결전장 바닥에 맞춘다.
            transform.position = new Vector3(x, bounds.yMin, transform.position.z);

            // 패배 프레임은 오른쪽을 보게 잘라 두었다. 네크로시아가 왼쪽에 있으면 뒤집어 네크로시아 쪽을 보게 한다.
            spriteRenderer.flipX = side > 0f;
            if (playerMovement != null) playerMovement.Face(new Vector2(side, 0f));
        }

        private IEnumerator Run()
        {
            if (playerMovement != null) playerMovement.SetCutsceneLocked(true);
            if (CanDuel)
            {
                if (entryFromLastHit) yield return FinaleEntry();
                yield return RunDuelSkippable();
            }
            else yield return new WaitForSeconds(DelayAfterBattle);

            // 1) 무릎이 꺾여 바닥을 짚은 모습(DefeatHoldFrame)까지 재생하고 거기서 멈춘다.
            int hold = DefeatHoldIndex(defeatFrames.Length);
            for (int i = 1; i <= hold; i++)
            {
                spriteRenderer.sprite = defeatFrames[i];
                yield return new WaitForSeconds(DefeatFrameInterval);
            }
            yield return new WaitForSeconds(HoldAfterFall);

            // 2) 쓰러진 채 마지막 대화.
            for (int i = 0; i < LastWords.Length; i++)
            {
                var line = LastWords[i];
                if (line.IsNecrosia) dialogueUI?.ShowNecrosia(line.Text + PlayerNextHint);
                else dialogueUI?.ShowLunabel(line.Text + LunabelNextHint);
                yield return null;
                while (!AdvancePressed()) yield return null;
            }
            dialogueUI?.Hide();

            // 대사가 끝나면 남은 프레임으로 완전히 바닥에 쓰러진다(후광과 눈 장식이 흐려진다).
            for (int i = hold + 1; i < defeatFrames.Length; i++)
            {
                spriteRenderer.sprite = defeatFrames[i];
                yield return new WaitForSeconds(DefeatFrameInterval);
            }
            yield return new WaitForSeconds(HoldAfterFall);

            // 3) 핏빛 안개처럼 서서히 사라진다.
            for (float t = 0f; t < FadeOutDuration; t += Time.deltaTime)
            {
                spriteRenderer.color = new Color(1f, 1f, 1f, 1f - t / FadeOutDuration);
                yield return null;
            }
            spriteRenderer.color = new Color(1f, 1f, 1f, 0f);

            // 사라진 자리에서 보상이 튀어나와 네크로시아에게 빨려 들어오는 걸 보고 나서 엔딩으로 간다.
            if (KillForReal()) yield return new WaitForSeconds(RewardBeat);
            yield return new WaitForSeconds(DelayBeforeReturn);

            // 4) 마을로 돌아간다. 스테이지가 통째로 다시 지어지며 이 오브젝트도 함께 지워진다.
            Finish();
            onFinished?.Invoke();
        }

        private static bool AdvancePressed()
        {
            var keyboard = Keyboard.current;
            return NpcDialogueUI.AdvancePressed(keyboard, allowEnter: true); // 타이핑 마저 보여 주기/다음 장은 대화창이 먼저 쓴다
        }

        private void HideHealthBar()
        {
            var bar = GetComponent<MonsterHealthBar>();
            if (bar != null) bar.enabled = false;
            foreach (Transform child in transform)
            {
                if (child.name.StartsWith("HealthBar")) child.gameObject.SetActive(false);
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            if (playerMovement != null) playerMovement.SetCutsceneLocked(false);
            BgmPlayer.FadeTo(1f, 0.3f);
            if (entryFromLastHit && Time.timeScale > 0f && Time.timeScale < 1f) Time.timeScale = 1f;
        }

        // 연출 도중 스테이지가 다시 지어지면 루나벨과 함께 지워지므로, 막아 둔 것들을 풀고 나간다.
        private void OnDestroy()
        {
            if (monster != null)
            {
                monster.OnDied -= HandleDied;
                monster.OnDamaged -= HandleDamaged;
            }
            if (!running || finished) return;
            dialogueUI?.Hide();
            CleanupDuel();
            Finish();
        }
    }
}
