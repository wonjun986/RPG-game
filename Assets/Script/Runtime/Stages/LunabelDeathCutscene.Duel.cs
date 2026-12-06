using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Fx;
using Aethoria.Monsters;

namespace Aethoria.Stages
{
    // 루나벨 결착 연출(2026-12-04). 2페이즈 체력이 1이 되면 루나벨은 쓰러지지 않고, 둘이 마지막으로 맞붙는다.
    //   0) 붉은 번쩍임 속에 둘이 결전장 가운데에서 마주 선다. 짧은 대사.
    //   0-1) 레이저 → 네크로시아 대시 회피, 0-2) 연속 점프 공격 → 루나벨 반격(LunabelDeathCutscene.Opening.cs).
    //   1) 첫 격돌: 서로 돌진해 낫과 낫이 부딪히고 불꽃이 튀며 양쪽으로 밀려난다.
    //   2) 두 번째 격돌: 더 빠르게, 맞닿은 채 세 번 연달아 부딪힌다.
    //   3) 칼날 맞대기: 붙은 채 불꽃을 쏟으며 버티다가 크게 튕겨 나간다.
    //   4) 대치: 배경이 어두워지고 루나벨이 낫을 치켜든다. 네크로시아의 눈이 화면 가득 보랏빛으로 번쩍인다.
    //   5) 붉은 일섬: 루나벨이 달려드는 순간 화면이 하얗게 번쩍이고, 네크로시아는 이미 루나벨 너머에서 낫을 거두고 있다.
    //      붉은 베기 선이 남은 채 시간이 멈춘 듯한 정적 → 선이 터지며 루나벨이 베인다(보스 처치 연출 BossKillFx가 이 순간 나온다).
    // 그 뒤는 원래대로 패배 모션 → 마지막 대화 → 소멸 → 엔딩. Esc를 누르면 결착을 건너뛰고 바로 패배 모션으로 간다.
    // 새 그림 없이 있는 모션(대시·기본 공격·A 낫 일섬·눈 번쩍임 / 루나벨 2페이즈 대기·낫 휘두르기)과 효과로 짠다.
    public partial class LunabelDeathCutscene
    {
        private const float DuelHalfGap = 2.5f;      // 처음 마주 설 때 가운데에서 각자까지
        private const float DuelFarHalfGap = 3.5f;   // 칼날 맞대기 뒤 튕겨 나간 거리
        private const float DuelMeetHalf = 0.55f;    // 부딪힐 때 가운데에서 각자까지
        private const float DuelEdgeRoom = 4.6f;     // 가운데가 맵 끝에서 이만큼은 떨어져야 다 들어간다
        private const float SparkHeight = 1.05f;     // 낫이 부딪히는 높이(발밑 기준)
        private const float PassBeyond = 2.6f;       // 일섬 뒤 네크로시아가 서는 자리(루나벨 너머)
        private const int DarkenOrder = -3;          // 배경(-10 언저리) 위, 캐릭터(0~1) 아래
        private const int FxOrder = 45;
        private const float AfterDuelBgmLevel = 0.5f; // 붉은 일섬 뒤 마지막 대화 동안의 음악 크기(배율)

        private static readonly Color SparkWhite = new Color(1f, 0.96f, 0.85f, 1f);
        private static readonly Color SparkRed = new Color(1f, 0.25f, 0.3f, 1f);
        private static readonly Color SparkViolet = new Color(0.75f, 0.45f, 1f, 1f);
        private static readonly Color SlashRed = new Color(1f, 0.12f, 0.18f, 1f);

        // 마주 섰을 때: 여왕은 무너지지 않고, 오히려 이 싸움을 즐긴다.
        public static readonly Line[] DuelLines =
        {
            new Line(false, "...훌륭하구나, 사신. 이토록 피가 끓는 밤은 실로 오랜만이야."),
            new Line(true, "끝까지 받아 주지."),
        };

        // 칼날 맞대기로 튕겨 나간 뒤, 마지막 대치 직전: 결착을 제안한다.
        public static readonly Line[] ResolveLines =
        {
            new Line(false, "다음 한 합으로 결착을 내자. 붉은 달의 여왕답게, 단 한 번에."),
            new Line(true, "바라던 바다. 그 한 합에, 모든 것을 걸지."),
        };

        // 결착 중 만든 것들(건너뛰거나 도중에 지워질 때 한꺼번에 정리한다).
        private Sprite[] lunaIdleFrames;
        private Sprite[] lunaWindupFrames;
        private Sprite[] lunaSwingFrames;
        private Sprite[] necroAttackFrames;
        private Sprite[] necroASkillFrames;
        private Sprite[] eyeFlashFrames;
        // 결착 전용 그림(2026-12-04): 발도 참격 8장, 눈 클로즈업 가로 컷 4장, 붉은 일섬 선 6장. 없으면 위의 기존 모션으로 대신한다.
        private Sprite[] iaiFrames;
        private Sprite[] eyeCutFrames;
        // 루나벨 눈 클로즈업 4장(2026-12-05): 칼날 맞대기에서 화면을 위(루나벨)·아래(네크로시아)로 나눈 컷에 쓴다.
        private Sprite[] lunaEyeCutFrames;
        private Sprite[] redFlashFrames;
        // 루나벨 돌진 잔상(진홍 궤적 6장: 생김 → 늘어남 → 가득 → 흩어짐 → 옅어짐 → 잔불). 머리(오른쪽 끝)가 피벗이다.
        private Sprite[] dashTrailFrames;
        private SpriteRenderer activeTrail;
        private const float TrailHeightAboveFeet = 1.1f;  // 가슴께
        private const float TrailThickness = 1.0f;        // 화면에서 보일 궤적 굵기(유닛)
        // 발도 참격 시트에서 선 자세(7번째 장)의 왕관~부츠 키(원본 px). A 낫 일섬과 같은 키(1.45)로 보이게 맞춘다.
        private const float IaiBodyPixelHeight = 292f;
        private const float IaiBodyTargetHeight = 1.45f;
        private Coroutine lunaAnimRoutine;
        private Coroutine lunaMoveRoutine;
        private Coroutine duelRoutine;
        private GameObject duelCanvas;
        private RectTransform letterTop, letterBottom;
        private Image screenFlash;
        private GameObject skipHint;
        private SpriteRenderer darken;
        private GameObject camTarget;
        private CameraFollow follow;
        private Rigidbody2D playerBody;
        private SpriteRenderer playerVisual;
        private bool posing;
        private bool duelCameraTaken;
        private bool splitEyesShown;   // 칼날 맞대기에서 두 사람의 눈을 이미 비췄으면 대치에서 눈 컷을 다시 띄우지 않는다
        private readonly System.Collections.Generic.List<GameObject> duelObjects = new();
        private static Sprite whiteSprite;

        // 루나벨 시트마다 그려진 몸 크기가 달라서, 엔딩 연출 동안은 그 시트를 띄울 때 이만큼 키워 2페이즈 대기와 같은 덩치로 맞춘다
        // (2026-12-06 머리끝~부츠 밑창으로 잼: 대기·휘청·피격·공격 약 2.5유닛, 낫 휘두르기 약 2.4유닛, 1페이즈 패배 약 1.85유닛).
        // 예전엔 낫 휘두르기를 0.8배로 줄여 대기와 번갈아 나올 때마다 몸이 줄었다 늘었다 했고, 마지막 패배 모션에서 확 작아졌다.
        // 발밑 피벗 기준이라 발 자리는 그대로다.
        private const float DuelScytheScale = 1.04f;
        private const float DefeatScale = 1.35f;
        private readonly System.Collections.Generic.Dictionary<Sprite, float> lunaArtScale = new();

        private void RegisterArtScale(Sprite[] frames, float scale)
        {
            if (frames == null) return;
            foreach (var frame in frames) if (frame != null) lunaArtScale[frame] = scale;
        }

        private void LateUpdate()
        {
            if (!running || lunaArtScale.Count == 0 || spriteRenderer == null) return;
            float scale = spriteRenderer.sprite != null && lunaArtScale.TryGetValue(spriteRenderer.sprite, out var s) ? s : 1f;
            if (!Mathf.Approximately(transform.localScale.x, scale)) transform.localScale = Vector3.one * scale;
        }

        // 보스 러시(타임어택)에서는 결착 없이 바로 쓰러진다.
        private bool CanDuel => !GameBootstrap.BossRushActive && player != null && lunaIdleFrames != null && lunaIdleFrames.Length > 0
            && lunaSwingFrames != null && lunaSwingFrames.Length > 0;

        private void LoadDuelFrames()
        {
            lunaIdleFrames = LoadSorted(FinalBossAI.PhaseTwoIdlePath);
            var sweep = LoadSorted(FinalBossAI.ScytheSweepPath);
            int half = sweep.Length / 2;
            lunaWindupFrames = Slice(sweep, 0, half);
            lunaSwingFrames = Slice(sweep, half, sweep.Length - half);
            RegisterArtScale(sweep, DuelScytheScale);
            necroAttackFrames = LoadSorted("Art/Necrosia/Attack");
            necroASkillFrames = LoadSorted("Art/Necrosia/ASkill");
            eyeFlashFrames = LoadSorted("Art/Necrosia/EyeFlash");
            iaiFrames = LoadSorted("Art/Necrosia/IaiSlash");
            eyeCutFrames = LoadSorted("Art/Necrosia/EyeCutIn");
            lunaEyeCutFrames = LoadSorted("Art/Effects/LunabelDuelEyeCutIn");
            redFlashFrames = LoadSorted("Art/Effects/RedFlashSlash");
            dashTrailFrames = LoadSorted("Art/Effects/LunabelDashTrail");
            LoadOpeningFrames();
            RegisterArtScale(defeatFrames, DefeatScale);
        }

        private static Sprite[] LoadSorted(string path)
        {
            var frames = Resources.LoadAll<Sprite>(path) ?? new Sprite[0];
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        private static Sprite[] Slice(Sprite[] frames, int start, int count)
        {
            count = Mathf.Clamp(count, 0, Mathf.Max(0, frames.Length - start));
            var result = new Sprite[count];
            System.Array.Copy(frames, start, result, 0, count);
            return result;
        }

        // 결착을 돌리고, Esc를 누르면 끊고 정리한 뒤 원래 처치 연출의 시작 상태(네크로시아 앞, 패배 첫 프레임)로 맞춘다.
        private IEnumerator RunDuelSkippable()
        {
            bool done = false;
            duelRoutine = StartCoroutine(DuelThen(() => done = true));
            while (!done)
            {
                var keyboard = Keyboard.current;
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                {
                    if (duelRoutine != null) StopCoroutine(duelRoutine);
                    dialogueUI?.Hide();
                    CleanupDuel();
                    BgmPlayer.FadeTo(AfterDuelBgmLevel, 0.5f);
                    if (Time.timeScale > 0f) Time.timeScale = 1f;
                    spriteRenderer.color = Color.white;
                    if (defeatFrames.Length > 0) spriteRenderer.sprite = defeatFrames[0];
                    PlaceInFrontOfPlayer();
                    yield return new WaitForSeconds(DelayAfterBattle);
                    yield break;
                }
                yield return null;
            }
        }

        private IEnumerator DuelThen(System.Action onDone)
        {
            yield return Duel();
            onDone();
        }

        private IEnumerator Duel()
        {
            playerBody = player.GetComponent<Rigidbody2D>();
            var visualT = player.transform.Find("Visual");
            playerVisual = visualT != null ? visualT.GetComponent<SpriteRenderer>() : null;
            follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;

            // 공중에서 끝냈으면 내려올 때까지 잠깐 기다린다.
            for (float t = 0f; t < 1.2f && playerMovement != null && !playerMovement.IsGrounded; t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(0.25f);

            // ---- 0) 마주 서기 ----
            var bounds = GameBootstrap.CurrentMapBounds;
            float groundY = bounds.yMin;
            float px = player.transform.position.x;
            float side = (bounds.xMax - px) >= (px - bounds.xMin) ? 1f : -1f; // 루나벨은 넓은 쪽에 선다
            float center = Mathf.Clamp(px + side * DuelHalfGap, bounds.xMin + DuelEdgeRoom, bounds.xMax - DuelEdgeRoom);

            BuildDuelOverlay();
            SfxPlayer.TryPlay(SfxPlayer.LunabelTeleport, 0.8f);
            yield return FlashScreen(new Color(1f, 0.2f, 0.25f, 0.85f), 0.08f, 0f, 0.45f, () =>
            {
                SetPlayerX(center - side * DuelHalfGap, groundY);
                transform.position = new Vector3(center + side * DuelHalfGap, groundY, transform.position.z);
                FaceLuna(-side);
                playerMovement?.Face(new Vector2(side, 0f));
                PlayLunaLoop(lunaIdleFrames, 0.7f);
                Burst(transform.position + Vector3.up * 1f, 26, SparkRed, new Color(0.5f, 0f, 0.1f, 1f), 1.5f, 5f, 0.7f, -0.6f);
            });

            camTarget = new GameObject("DuelCameraTarget");
            camTarget.transform.position = new Vector3(center, groundY, 0f);
            if (follow != null)
            {
                follow.SetTarget(camTarget.transform, 0.45f);
                if (follow.BaseOrthoSize > 0f) follow.ZoomTo(follow.BaseOrthoSize * 0.88f, 0.8f);
                duelCameraTaken = true;
            }
            yield return new WaitForSeconds(0.5f);

            yield return ShowLines(DuelLines);
            yield return Letterbox(true, 0.3f);
            yield return new WaitForSeconds(0.25f);

            // ---- 0-1) 레이저 → 대시 회피, 0-2) 연속 점프 공격 → 반격 ----
            yield return LaserDodge(side, groundY);
            yield return JumpAssault(center, side, groundY);
            yield return new WaitForSeconds(0.3f);

            // ---- 1) 첫 격돌 ----
            yield return Clash(center, side, groundY, dashTime: 0.17f, hits: 1, knockTo: DuelHalfGap);
            yield return new WaitForSeconds(0.4f);

            // ---- 2) 두 번째 격돌: 맞닿은 채 세 번 ----
            yield return Clash(center, side, groundY, dashTime: 0.12f, hits: 3, knockTo: DuelHalfGap);
            yield return new WaitForSeconds(0.25f);

            // ---- 3) 칼날 맞대기 ----
            yield return BladeLock(center, side, groundY);

            // ---- 4) 결착 제안 → 대치 ----
            // 대화창이 아래 검은 띠에 가리지 않게 띠를 잠깐 걷었다가 다시 친다.
            yield return Letterbox(false, 0.2f);
            yield return ShowLines(ResolveLines);
            yield return Letterbox(true, 0.25f);
            yield return Standoff(side);

            // ---- 5) 붉은 일섬 ----
            yield return RedFlash(center, side, groundY);

            CleanupDuel(keepLetterbox: false);
        }

        private IEnumerator ShowLines(Line[] lines)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.IsNecrosia) dialogueUI?.ShowNecrosia(line.Text + PlayerNextHint);
                else dialogueUI?.ShowLunabel(line.Text + LunabelNextHint);
                yield return null;
                while (!AdvancePressed()) yield return null;
            }
            dialogueUI?.Hide();
        }

        // 서로 가운데로 돌진해 부딪힌다. hits번 연달아 부딪히고 양쪽으로 knockTo까지 밀려난다.
        private IEnumerator Clash(float center, float side, float groundY, float dashTime, int hits, float knockTo)
        {
            float lunaFrom = transform.position.x;
            float playerFrom = player.transform.position.x;
            float lunaTo = center + side * DuelMeetHalf;
            float playerTo = center - side * DuelMeetHalf;

            playerMovement?.Face(new Vector2(side, 0f));
            var dash = player.GetComponent<CharacterSkillDash>();
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaDash, 0.8f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing, 0.7f);
            if (dash != null) dash.PlayCutsceneDash(Mathf.Abs(playerTo - playerFrom), dashTime);
            else StartCoroutine(SlidePlayer(playerFrom, playerTo, groundY, dashTime));
            PlayLunaOnce(lunaWindupFrames, dashTime, hold: true);
            MoveLuna(lunaFrom, lunaTo, groundY, dashTime, easeOut: false);
            yield return new WaitForSeconds(dashTime);
            SetPlayerX(playerTo, groundY);

            var attack = player.GetComponent<AttackSpriteAnimator>();
            float[] heights = { 0f, 0.35f, -0.25f };
            // 맞닿은 채 여러 번 부딪힐 때는 접점이 밀고 밀리며 옮겨 가고(+는 루나벨 쪽), 루나벨은 내려치기·올려치기를 번갈아 쓴다(2026-12-05).
            float[] drift = { 0f, -0.3f, 0.22f };
            for (int h = 0; h < hits; h++)
            {
                float contact = center;
                if (hits > 1)
                {
                    contact = center + side * drift[h % drift.Length];
                    if (h > 0)
                    {
                        const float shuffle = 0.07f;
                        StartCoroutine(SlidePlayer(player.transform.position.x, contact - side * DuelMeetHalf, groundY, shuffle));
                        MoveLuna(transform.position.x, contact + side * DuelMeetHalf, groundY, shuffle, easeOut: true);
                        yield return new WaitForSeconds(shuffle);
                    }
                }
                attack?.Play(new Vector2(side, 0f));
                bool upswing = h % 2 == 1 && lunaWindupFrames.Length > 0;
                PlayLunaOnce(upswing ? lunaWindupFrames : lunaSwingFrames, upswing ? 0.12f : 0.2f, hold: true);
                Spark(new Vector3(contact, groundY + SparkHeight + heights[h % heights.Length], 0f), strong: h == hits - 1);
                if (hits > 1)
                {
                    if (playerVisual != null) Afterimage(playerVisual, new Color(0.7f, 0.45f, 1f, 0.35f));
                    Afterimage(spriteRenderer, new Color(1f, 0.35f, 0.4f, 0.35f));
                }
                yield return new WaitForSeconds(h == hits - 1 ? 0.12f : 0.1f);
            }

            // 양쪽으로 밀려나며 발밑에 흙먼지.
            Dust(new Vector3(playerTo, groundY, 0f), -side);
            Dust(new Vector3(lunaTo, groundY, 0f), side);
            PlayLunaLoop(lunaIdleFrames, 0.7f);
            StartCoroutine(SlidePlayer(playerTo, center - side * knockTo, groundY, 0.3f));
            MoveLuna(lunaTo, center + side * knockTo, groundY, 0.3f, easeOut: true);
            yield return new WaitForSeconds(0.3f);
        }

        // 붙은 채 칼날을 맞대고 불꽃을 쏟으며 버티다가 크게 튕겨 나간다.
        private IEnumerator BladeLock(float center, float side, float groundY)
        {
            float lunaFrom = transform.position.x;
            float playerFrom = player.transform.position.x;
            float lunaTo = center + side * DuelMeetHalf;
            float playerTo = center - side * DuelMeetHalf;
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaDash, 0.8f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing, 0.8f);
            StartCoroutine(SlidePlayer(playerFrom, playerTo, groundY, 0.1f));
            MoveLuna(lunaFrom, lunaTo, groundY, 0.1f, easeOut: false);
            PlayLunaOnce(lunaWindupFrames, 0.1f, hold: true);
            yield return new WaitForSeconds(0.1f);

            Spark(new Vector3(center, groundY + SparkHeight, 0f), strong: true);
            // 루나벨은 휘두르는 도중 자세로, 네크로시아는 낫을 앞으로 뻗은 공격 자세로 멈춰 밀고 당긴다.
            StopLunaAnim();
            if (lunaSwingFrames.Length > 1) spriteRenderer.sprite = lunaSwingFrames[1];
            if (necroAttackFrames.Length > 3) HoldPlayerPose(necroAttackFrames[3], 364f, 1.5f, side);
            follow?.Shake(1.2f, 0.06f);
            SetDarken(0.25f);

            // 눈 컷 그림이 있으면 힘겨루기를 조금 늘이고, 그동안 화면 위아래로 두 사람의 눈을 마주 비춘다.
            bool split = duelCanvas != null && lunaEyeCutFrames != null && lunaEyeCutFrames.Length >= 4
                && eyeCutFrames != null && eyeCutFrames.Length >= 4;
            float lockTime = split ? 1.6f : 1.2f;
            if (split) { splitEyesShown = true; StartCoroutine(SplitEyeCutIn(lockTime)); }
            float nextSpark = 0f;
            float nextGrind = 0f;
            // 버티는 힘에 두 사람 발밑 바닥이 갈라져 나간다(2026-12-05).
            var cracks = new System.Collections.Generic.List<(SpriteRenderer sr, Vector3 origin, float angle, float length)>();
            foreach (float footX in new[] { player.transform.position.x, transform.position.x })
            {
                float outward = footX < center ? -1f : 1f;
                for (int i = 0; i < 3; i++)
                {
                    var sr = FxUtil.MakeSprite("DuelCrack", whiteSprite, Vector3.zero, new Color(0.1f, 0.02f, 0.03f, 0.9f), DarkenOrder + 1);
                    sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
                    duelObjects.Add(sr.gameObject);
                    float angle = outward > 0f ? Random.Range(-4f, 14f) : 180f - Random.Range(-4f, 14f);
                    cracks.Add((sr, new Vector3(footX, groundY + 0.02f + i * 0.015f, 0f), angle, Random.Range(0.6f, 1.3f)));
                }
            }
            for (float t = 0f; t < lockTime; t += Time.deltaTime)
            {
                float grow = Mathf.SmoothStep(0f, 1f, t / lockTime);
                foreach (var c in cracks)
                {
                    if (c.sr == null) continue;
                    float len = c.length * grow;
                    float rad = c.angle * Mathf.Deg2Rad;
                    c.sr.transform.position = c.origin + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * (len * 0.5f);
                    c.sr.transform.rotation = Quaternion.Euler(0f, 0f, c.angle);
                    c.sr.transform.localScale = new Vector3(len, 0.035f * (1f - 0.5f * grow) + 0.015f, 1f);
                }
                // 쇳소리: 칼날이 긁히는 소리를 짧게 잇달아 낸다.
                if (t >= nextGrind)
                {
                    nextGrind = t + 0.13f;
                    SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, 0.16f + 0.08f * grow);
                }
                // 힘겨루기: 접점이 조금씩 오락가락한다(끝으로 갈수록 네크로시아 쪽으로 밀려 온다).
                float push = Mathf.Sin(t * 13f) * 0.06f + Mathf.Sin(t * 5.3f) * 0.08f - side * 0.18f * (t / lockTime);
                float contact = center + push;
                SetPlayerX(contact - side * DuelMeetHalf, groundY);
                transform.position = new Vector3(contact + side * DuelMeetHalf, groundY, transform.position.z);
                if (t >= nextSpark)
                {
                    nextSpark = t + 0.07f;
                    SmallSpark(new Vector3(contact, groundY + SparkHeight + Random.Range(-0.12f, 0.12f), 0f));
                }
                screenFlash.color = new Color(1f, 0.15f, 0.25f, 0.06f + 0.05f * Mathf.Abs(Mathf.Sin(t * 9f)));
                yield return null;
            }
            screenFlash.color = Color.clear;

            // 크게 튕겨 나간다.
            float meet = transform.position.x - side * DuelMeetHalf;
            ReleasePlayerPose();
            Spark(new Vector3(meet, groundY + SparkHeight, 0f), strong: true);
            Ring(new Vector3(meet, groundY + SparkHeight, 0f), 4.5f, new Color(1f, 0.9f, 0.85f, 0.9f));
            follow?.Shake(0.35f, 0.3f);
            // 튕겨 나는 충격에 갈라진 바닥 조각이 튀어 오르고, 균열은 천천히 옅어진다.
            Debris(new Vector3(meet, groundY, 0f));
            Debris(new Vector3(player.transform.position.x, groundY, 0f));
            Debris(new Vector3(transform.position.x, groundY, 0f));
            foreach (var c in cracks) if (c.sr != null) StartCoroutine(FadeSprite(c.sr, 1f, 1.6f, scaleUp: false));
            Dust(new Vector3(player.transform.position.x, groundY, 0f), -side);
            Dust(new Vector3(transform.position.x, groundY, 0f), side);
            PlayLunaLoop(lunaIdleFrames, 0.7f);
            StartCoroutine(SlidePlayer(player.transform.position.x, center - side * DuelFarHalfGap, groundY, 0.45f));
            MoveLuna(transform.position.x, center + side * DuelFarHalfGap, groundY, 0.45f, easeOut: true);
            yield return new WaitForSeconds(0.55f);
        }

        // 대치: 배경이 어두워지고, 루나벨이 낫을 치켜든 채 붉은 기운을 피워 올린다. 네크로시아의 눈이 화면 가득 번쩍인다.
        private IEnumerator Standoff(float side)
        {
            // 대치에 들어서면 음악이 잦아들어 정적만 남는다(붉은 일섬 뒤에 다시 들어온다).
            BgmPlayer.FadeTo(0f, 1.2f);
            SetDarken(0.6f, 0.8f);
            PlayLunaOnce(lunaWindupFrames, 0.5f, hold: true);
            // 네크로시아는 낫을 등 뒤로 돌린 채 낮게 웅크린다(발도 참격 1번째 장).
            if (iaiFrames.Length >= 8) HoldIai(0, side);
            if (follow != null && follow.BaseOrthoSize > 0f) follow.ZoomTo(follow.BaseOrthoSize * 0.82f, 1.4f);
            // 정적 속 분위기(2026-12-05): 루나벨 쪽에서 네크로시아 쪽으로 바람이 한 줄기 불어 재와 핏빛 꽃잎이 흘러가고,
            // 두 사람 발밑에서 먼지가 인다. 바람은 처음과 끝 무렵 두 번 분다.
            float wind = -side;
            ProceduralAudio.PlayCue(Cue.Gust, 0.9f);
            Dust(new Vector3(transform.position.x, transform.position.y, 0f), wind);
            Dust(new Vector3(player.transform.position.x, player.transform.position.y, 0f), wind);
            bool secondGust = false;
            for (float t = 0f; t < 1.3f; t += 0.16f)
            {
                Burst(transform.position + new Vector3(0f, 0.6f, 0f), 4, SparkRed, new Color(0.6f, 0f, 0.1f, 1f), 0.4f, 1.4f, 0.5f, -1.4f);
                Burst(player.transform.position + new Vector3(0f, 0.6f, 0f), 3, SparkViolet, new Color(0.35f, 0.1f, 0.6f, 1f), 0.3f, 1.1f, 0.4f, -1.2f);
                WindAsh(wind);
                if (!secondGust && t >= 0.9f)
                {
                    secondGust = true;
                    ProceduralAudio.PlayCue(Cue.Gust, 0.6f);
                }
                yield return new WaitForSeconds(0.16f);
            }
            if (!splitEyesShown) yield return EyeCutIn();
            else yield return new WaitForSeconds(0.35f); // 눈 컷 대신 정적을 조금 더 둔다
            yield return new WaitForSeconds(0.15f);
        }

        // 화면 가운데 띠에 네크로시아의 눈을 크게 비추고, 눈이 보랏빛으로 번쩍이는 장(EyeFlash)을 돌린다.
        private IEnumerator EyeCutIn()
        {
            if (eyeCutFrames != null && eyeCutFrames.Length > 0 && duelCanvas != null)
            {
                yield return WideEyeCutIn();
                yield break;
            }
            if (eyeFlashFrames == null || eyeFlashFrames.Length == 0 || duelCanvas == null) yield break;
            var band = new GameObject("EyeBand", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            var bandRect = (RectTransform)band.transform;
            bandRect.SetParent(duelCanvas.transform, false);
            bandRect.anchorMin = new Vector2(0f, 0.5f);
            bandRect.anchorMax = new Vector2(1f, 0.5f);
            bandRect.sizeDelta = new Vector2(0f, 0f);
            var bandImage = band.GetComponent<Image>();
            bandImage.color = Color.black;

            var eye = new GameObject("Eye", typeof(RectTransform), typeof(Image));
            var eyeRect = (RectTransform)eye.transform;
            eyeRect.SetParent(bandRect, false);
            var eyeImage = eye.GetComponent<Image>();
            var first = eyeFlashFrames[0];
            float width = 760f;
            float aspect = first.rect.height / Mathf.Max(1f, first.rect.width);
            eyeRect.sizeDelta = new Vector2(width, width * aspect);
            eyeRect.pivot = new Vector2(0.5f, 0.58f); // 눈높이
            eyeRect.anchoredPosition = Vector2.zero;
            eyeImage.sprite = first;

            SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.45f);
            const float bandHeight = 210f;
            for (float t = 0f; t < 0.1f; t += Time.deltaTime)
            {
                bandRect.sizeDelta = new Vector2(0f, bandHeight * (t / 0.1f));
                yield return null;
            }
            bandRect.sizeDelta = new Vector2(0f, bandHeight);
            float frameTime = 0.055f;
            for (int i = 0; i < eyeFlashFrames.Length; i++)
            {
                eyeImage.sprite = eyeFlashFrames[i];
                eyeRect.anchoredPosition = new Vector2(Random.Range(-3f, 3f), Random.Range(-2f, 2f)) * (i / (float)eyeFlashFrames.Length);
                yield return new WaitForSeconds(frameTime);
            }
            yield return new WaitForSeconds(0.3f);
            for (float t = 0f; t < 0.08f; t += Time.deltaTime)
            {
                bandRect.sizeDelta = new Vector2(0f, bandHeight * (1f - t / 0.08f));
                yield return null;
            }
            Destroy(band);
        }

        // 칼날 맞대기의 나눈 컷: 위 띠는 오른쪽에서 루나벨의 눈이, 아래 띠는 왼쪽에서 네크로시아의 눈이 밀려 들어와
        // 함께 크게 뜨고, 끝에 둘 다 빛이 터진다(붉은빛/보랏빛). total 동안 보이고 걷힌다.
        private IEnumerator SplitEyeCutIn(float total)
        {
            const float bandHeight = 250f, gap = 8f, slide = 0.14f;
            var top = MakeEyeBand("LunaEyeBand", lunaEyeCutFrames[0], bandHeight, gap, upper: true, out var topEye);
            var bottom = MakeEyeBand("NecroEyeBand", eyeCutFrames[0], bandHeight, gap, upper: false, out var bottomEye);
            float width = 1920f * 1.1f;
            for (float t = 0f; t < slide; t += Time.deltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / slide, 3f);
                top.anchoredPosition = new Vector2(width * (1f - k), gap);
                bottom.anchoredPosition = new Vector2(-width * (1f - k), -gap);
                yield return null;
            }
            top.anchoredPosition = new Vector2(0f, gap);
            bottom.anchoredPosition = new Vector2(0f, -gap);
            // 장 넘김: 0 → 1 → 2 → (마지막에) 3.
            float[] at = { 0f, 0.28f, 0.42f, total - slide - 0.45f };
            int shown = 0;
            float hold = total - slide;
            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                int index = 0;
                for (int i = 0; i < at.Length; i++) if (t >= at[i]) index = i;
                if (index != shown)
                {
                    shown = index;
                    topEye.sprite = lunaEyeCutFrames[index];
                    bottomEye.sprite = eyeCutFrames[index];
                    if (index == 3)
                    {
                        SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.45f);
                        follow?.Shake(0.25f, 0.08f);
                    }
                }
                if (shown == 3)
                {
                    topEye.rectTransform.anchoredPosition = new Vector2(Random.Range(-4f, 4f), Random.Range(-2f, 2f));
                    bottomEye.rectTransform.anchoredPosition = new Vector2(Random.Range(-4f, 4f), Random.Range(-2f, 2f));
                }
                yield return null;
            }
            for (float t = 0f; t < 0.08f; t += Time.deltaTime)
            {
                float h = bandHeight * (1f - t / 0.08f);
                top.sizeDelta = new Vector2(0f, h);
                bottom.sizeDelta = new Vector2(0f, h);
                yield return null;
            }
            Destroy(top.gameObject);
            Destroy(bottom.gameObject);
        }

        private RectTransform MakeEyeBand(string name, Sprite first, float height, float gap, bool upper, out Image eyeImage)
        {
            var band = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            var rect = (RectTransform)band.transform;
            rect.SetParent(duelCanvas.transform, false);
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0.5f, upper ? 0f : 1f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(upper ? 4000f : -4000f, upper ? gap : -gap);
            band.GetComponent<Image>().color = Color.black;
            var eye = new GameObject("Eye", typeof(RectTransform), typeof(Image));
            var eyeRect = (RectTransform)eye.transform;
            eyeRect.SetParent(rect, false);
            // 루나벨 컷(523x161)은 세로가 넉넉해 화면 폭에 맞추면 띠보다 훨씬 커진다 — 눈이 잘리지 않게 폭만 꽉 채우고
            // 눈높이를 띠 가운데에 둔다. 눈은 그림 위에서 약 65%(아래에서 35%) 자리, 네크로시아 컷은 가운데.
            float width = upper ? 1920f * 1.02f : 1920f * 1.1f;
            eyeRect.sizeDelta = new Vector2(width, width * first.rect.height / Mathf.Max(1f, first.rect.width));
            eyeRect.pivot = new Vector2(0.5f, upper ? 0.35f : 0.5f);
            eyeRect.anchoredPosition = Vector2.zero;
            eyeImage = eye.GetComponent<Image>();
            eyeImage.sprite = first;
            return rect;
        }

        // 눈 클로즈업 가로 컷(눈썹~눈 아래 4장: 감음 → 반쯤 뜸 → 뜸 → 보랏빛 폭발). 화면 폭보다 조금 넓게 띄워 눈만 꽉 차게 한다.
        private IEnumerator WideEyeCutIn()
        {
            var band = new GameObject("EyeBand", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            var bandRect = (RectTransform)band.transform;
            bandRect.SetParent(duelCanvas.transform, false);
            bandRect.anchorMin = new Vector2(0f, 0.5f);
            bandRect.anchorMax = new Vector2(1f, 0.5f);
            bandRect.sizeDelta = Vector2.zero;
            band.GetComponent<Image>().color = Color.black;

            var eye = new GameObject("Eye", typeof(RectTransform), typeof(Image));
            var eyeRect = (RectTransform)eye.transform;
            eyeRect.SetParent(bandRect, false);
            var eyeImage = eye.GetComponent<Image>();
            var first = eyeCutFrames[0];
            float width = 1920f * 1.12f;
            float height = width * first.rect.height / Mathf.Max(1f, first.rect.width);
            eyeRect.sizeDelta = new Vector2(width, height);
            eyeImage.sprite = first;

            // 띠가 위아래로 열린다.
            for (float t = 0f; t < 0.12f; t += Time.deltaTime)
            {
                bandRect.sizeDelta = new Vector2(0f, height * Mathf.SmoothStep(0f, 1f, t / 0.12f));
                yield return null;
            }
            bandRect.sizeDelta = new Vector2(0f, height);
            float[] holds = { 0.35f, 0.12f, 0.16f, 0.5f };
            for (int i = 0; i < eyeCutFrames.Length; i++)
            {
                eyeImage.sprite = eyeCutFrames[i];
                bool last = i == eyeCutFrames.Length - 1;
                if (last)
                {
                    SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.5f);
                    follow?.Shake(0.3f, 0.08f);
                }
                float hold = holds[Mathf.Min(i, holds.Length - 1)];
                for (float t = 0f; t < hold; t += Time.deltaTime)
                {
                    // 마지막 장(눈빛 폭발)은 살짝 떨리며 천천히 다가온다.
                    float k = last ? t / hold : 0f;
                    eyeRect.localScale = Vector3.one * (1f + 0.04f * k);
                    eyeRect.anchoredPosition = last ? new Vector2(Random.Range(-4f, 4f), Random.Range(-2f, 2f)) : Vector2.zero;
                    yield return null;
                }
            }
            for (float t = 0f; t < 0.08f; t += Time.deltaTime)
            {
                bandRect.sizeDelta = new Vector2(0f, height * (1f - t / 0.08f));
                yield return null;
            }
            Destroy(band);
        }

        private void HoldIai(int index, float facing) =>
            HoldPlayerPose(iaiFrames[index], IaiBodyPixelHeight, IaiBodyTargetHeight, facing);

        // 붉은 일섬: 루나벨이 달려드는 순간 하얗게 번쩍이고, 네크로시아는 이미 루나벨 너머에서 낫을 거두고 있다.
        private IEnumerator RedFlash(float center, float side, float groundY)
        {
            float lunaFrom = transform.position.x;
            float playerFrom = player.transform.position.x;
            float lunaCharge = playerFrom + side * 1.4f;
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing, 1f);
            PlayLunaOnce(lunaSwingFrames, 0.3f, hold: true);
            MoveLuna(lunaFrom, lunaCharge, groundY, 0.22f, easeOut: false);
            bool iai = iaiFrames.Length >= 8;
            if (iai)
            {
                // 박차고 나가는 두 장(2·3번째)을 번쩍임 직전에 보여 준다.
                HoldIai(1, side);
                yield return new WaitForSeconds(0.08f);
                HoldIai(2, side);
                yield return new WaitForSeconds(0.07f);
            }
            else yield return new WaitForSeconds(0.15f);

            // 하얗게 번쩍이는 그 한순간에 지나간다.
            float lunaX = Mathf.Lerp(lunaFrom, lunaCharge, 0.7f);
            if (lunaMoveRoutine != null) StopCoroutine(lunaMoveRoutine);
            ReleaseTrail();
            transform.position = new Vector3(lunaX, groundY, transform.position.z);
            StopLunaAnim();
            if (lunaSwingFrames.Length > 1) spriteRenderer.sprite = lunaSwingFrames[1];
            var bounds = GameBootstrap.CurrentMapBounds;
            float passX = Mathf.Clamp(lunaX + side * PassBeyond, bounds.xMin + 1f, bounds.xMax - 1f);

            screenFlash.color = Color.white;
            SfxPlayer.Play(SfxPlayer.SkillA);
            SetPlayerX(passX, groundY);
            playerMovement?.Face(new Vector2(side, 0f)); // 루나벨을 등진 채
            SetDarken(0.75f);
            float lineFrom = playerFrom - side * 0.3f;
            float lineTo = passX + side * 0.6f;
            var line = SpawnSlashLine(lineFrom, lineTo, groundY + SparkHeight);
            var aSkill = iai ? null : player.GetComponent<ASkillSpriteAnimator>();
            if (iai) HoldIai(3, side); // 다 휘두르고 낫을 앞으로 뻗은 자세
            else if (aSkill != null && aSkill.HasFrames) aSkill.Play(new Vector2(side, 0f));
            follow?.Shake(0.15f, 0.25f);
            yield return new WaitForSeconds(0.06f);
            for (float t = 0f; t < 0.18f; t += Time.deltaTime)
            {
                screenFlash.color = new Color(1f, 1f, 1f, 1f - t / 0.18f);
                yield return null;
            }
            screenFlash.color = Color.clear;

            // 낫을 거두며 일어서고, 그 자세로 멈춘 채 정적.
            if (iai)
            {
                float[] settle = { 0.12f, 0.22f, 0.3f };
                for (int i = 4; i <= 6; i++)
                {
                    HoldIai(i, side);
                    yield return new WaitForSeconds(settle[i - 4]);
                }
                HoldIai(7, side); // 칼날에 붉은빛이 한 번 스친다
                // 낫을 털어 칼날에 묻은 피를 뿌린다(2026-12-05): 붉은 방울이 앞쪽 바닥으로 흩뿌려진다.
                BloodShake(player.transform.position + new Vector3(side * 0.55f, 0.95f, 0f), side);
                yield return new WaitForSeconds(0.35f);
            }
            else
            {
                float aSkillTime = aSkill != null ? aSkill.TotalDuration : 0f;
                yield return new WaitForSeconds(Mathf.Max(0f, aSkillTime - 0.24f));
                if (necroASkillFrames.Length > 0) HoldPlayerPose(necroASkillFrames[necroASkillFrames.Length - 1], 303f, 1.45f, side);
                yield return new WaitForSeconds(0.55f);
            }

            // 붉은 암전: 네크로시아 데스 모션처럼 한순간 화면이 새빨개지고 둘은 검은 실루엣, 베기 선만 하얗게 남는다.
            yield return RedBlackout(line);

            // 선이 터지며 베인다.
            StartCoroutine(FlareSlashLine(line));
            Vector3 cut = new Vector3(lunaX, groundY + SparkHeight, 0f);
            for (int i = 0; i < 3; i++)
                Burst(cut + new Vector3(Random.Range(-0.6f, 0.6f), 0f, 0f), 18, SlashRed, new Color(0.45f, 0f, 0.08f, 1f), 2f, 8f, 0.3f, 1.2f);
            spriteRenderer.color = new Color(1f, 0.4f, 0.4f, 1f);
            // 실제로 쓰러지는(보상) 건 소멸 뒤(KillForReal). 쓰러지는 소리만 지금 낸다.
            SfxPlayer.TryPlay(SfxPlayer.LunabelDefeat);
            if (bossAI != null) bossAI.DefeatSoundPlayed = true;
            BossKillFx.Play(transform.position, duckMusic: false);
            // 번쩍임에 가려진 사이 인간 모습(패배 모션 첫 장)으로 돌아온다. 돌아보지 않고 달려들던 방향(-side)을 본 채 쓰러진다.
            // 패배 그림은 오른쪽을 보므로, 왼쪽으로 달려들었으면 뒤집는다.
            if (defeatFrames.Length > 0) spriteRenderer.sprite = defeatFrames[0];
            spriteRenderer.flipX = side > 0f;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                spriteRenderer.color = Color.Lerp(new Color(1f, 0.4f, 0.4f, 1f), Color.white, t / 0.5f);
                yield return null;
            }
            spriteRenderer.color = Color.white;
            SetDarken(0f, 1.2f);
            // 정적이 끝나고 음악이 낮게 다시 들어온다(마지막 대화 동안은 작게).
            BgmPlayer.FadeTo(AfterDuelBgmLevel, 3f);
            yield return new WaitForSeconds(0.7f);

            // 천천히 돌아본다.
            ReleasePlayerPose();
            playerMovement?.Face(new Vector2(-side, 0f));
            yield return Letterbox(false, 0.4f);
        }

        // 데스 모션(DeathCinematic)의 붉은 화면과 같은 색.
        private static readonly Color DeathRed = new Color(251f / 255f, 1f / 255f, 1f / 255f);
        private const float RedBlackoutTime = 0.4f;   // 실제 시간
        private const int RedBlackoutOrder = -1;      // 배경·바닥 위, 캐릭터(0~1) 바로 아래

        private IEnumerator RedBlackout(Transform line)
        {
            var red = FxUtil.MakeSprite("DuelRedBlackout", whiteSprite, Vector3.zero, DeathRed, RedBlackoutOrder);
            red.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(red.sprite != null ? red.sprite.texture : null);
            red.transform.localScale = new Vector3(200f, 120f, 1f);
            duelObjects.Add(red.gameObject);
            FollowCamera(red.transform);

            // 둘은 검은 실루엣으로(스프라이트 색을 검게 곱한다).
            Color lunaColor = spriteRenderer.color;
            Color playerColor = playerVisual != null ? playerVisual.color : Color.white;
            spriteRenderer.color = Color.black;
            if (playerVisual != null) playerVisual.color = Color.black;

            // 붉은 그림 선은 붉은 화면에 묻히므로 잠깐 숨기고, 그 자리에 하얀 칼금을 긋는다.
            SpriteRenderer cutLine = null;
            if (line != null)
            {
                line.gameObject.SetActive(false);
                var art = line.GetComponent<SpriteRenderer>();
                float length = art != null ? art.bounds.size.x / 1.15f : Mathf.Abs(line.localScale.x);
                cutLine = FxUtil.MakeSprite("DuelRedCut", FxUtil.SoftCircleSprite, line.position, Color.white, FxOrder + 6);
                cutLine.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(cutLine.sprite != null ? cutLine.sprite.texture : null);
                cutLine.transform.localScale = new Vector3(Mathf.Max(1f, length), 0.06f, 1f);
                duelObjects.Add(cutLine.gameObject);
            }

            SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.6f);
            follow?.Shake(0.2f, 0.12f);
            for (float t = 0f; t < RedBlackoutTime; t += Time.unscaledDeltaTime)
            {
                FollowCamera(red.transform);
                if (cutLine != null) cutLine.transform.localScale = new Vector3(cutLine.transform.localScale.x, Mathf.Lerp(0.06f, 0.1f, t / RedBlackoutTime), 1f);
                yield return null;
            }

            spriteRenderer.color = lunaColor;
            if (playerVisual != null) playerVisual.color = playerColor;
            if (line != null) line.gameObject.SetActive(true);
            if (cutLine != null) Destroy(cutLine.gameObject);
            Destroy(red.gameObject);
        }

        // ---- 루나벨 움직이기 ----

        private void FaceLuna(float direction) => spriteRenderer.flipX = direction < 0f; // 2페이즈 그림은 오른쪽을 본다

        private void StopLunaAnim()
        {
            if (lunaAnimRoutine != null) StopCoroutine(lunaAnimRoutine);
            lunaAnimRoutine = null;
        }

        private void PlayLunaLoop(Sprite[] frames, float cycle)
        {
            StopLunaAnim();
            if (frames == null || frames.Length == 0) return;
            lunaAnimRoutine = StartCoroutine(LunaLoop(frames, cycle));
        }

        private void PlayLunaOnce(Sprite[] frames, float duration, bool hold)
        {
            StopLunaAnim();
            if (frames == null || frames.Length == 0) return;
            lunaAnimRoutine = StartCoroutine(LunaOnce(frames, duration, hold));
        }

        private IEnumerator LunaLoop(Sprite[] frames, float cycle)
        {
            float frameTime = cycle / frames.Length;
            for (int i = 0; ; i = (i + 1) % frames.Length)
            {
                spriteRenderer.sprite = frames[i];
                yield return new WaitForSeconds(frameTime);
            }
        }

        private IEnumerator LunaOnce(Sprite[] frames, float duration, bool hold)
        {
            float frameTime = duration / frames.Length;
            for (int i = 0; i < frames.Length; i++)
            {
                spriteRenderer.sprite = frames[i];
                yield return new WaitForSeconds(frameTime);
            }
            if (!hold) PlayLunaLoop(lunaIdleFrames, 0.7f);
        }

        private void MoveLuna(float from, float to, float y, float duration, bool easeOut)
        {
            if (lunaMoveRoutine != null) StopCoroutine(lunaMoveRoutine);
            ReleaseTrail();
            lunaMoveRoutine = StartCoroutine(MoveLunaRoutine(from, to, y, duration, easeOut));
        }

        private IEnumerator MoveLunaRoutine(float from, float to, float y, float duration, bool easeOut)
        {
            float nextGhost = 0f;
            bool trailArt = !easeOut && dashTrailFrames != null && dashTrailFrames.Length >= 4;
            float direction = to >= from ? 1f : -1f;
            if (trailArt) activeTrail = SpawnTrail(direction, Mathf.Abs(to - from));
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                if (easeOut) k = 1f - (1f - k) * (1f - k);
                transform.position = new Vector3(Mathf.Lerp(from, to, k), y, transform.position.z);
                if (activeTrail != null)
                {
                    // 궤적 머리가 루나벨 몸을 따라가고, 돌진이 진행될수록 1~3번째 장으로 길게 늘어난다.
                    activeTrail.transform.position = transform.position + new Vector3(direction * 0.25f, TrailHeightAboveFeet, 0f);
                    activeTrail.sprite = dashTrailFrames[Mathf.Min(2, (int)(k * 3f))];
                }
                if (!easeOut && t >= nextGhost)
                {
                    // 그림 궤적이 있으면 몸 복사본 잔상은 아주 옅게만 남긴다.
                    nextGhost = t + (trailArt ? 0.06f : 0.04f);
                    Afterimage(spriteRenderer, new Color(1f, 0.3f, 0.35f, trailArt ? 0.2f : 0.5f));
                }
                yield return null;
            }
            transform.position = new Vector3(to, y, transform.position.z);
            ReleaseTrail();
            lunaMoveRoutine = null;
        }

        private SpriteRenderer SpawnTrail(float direction, float distance)
        {
            var first = dashTrailFrames[0];
            var sr = FxUtil.MakeSprite("LunaDashTrail", first, transform.position + new Vector3(direction * 0.25f, TrailHeightAboveFeet, 0f),
                Color.white, spriteRenderer.sortingOrder - 1);
            sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            float length = Mathf.Clamp(distance * 1.3f, 2.5f, 5f);
            float sx = length / Mathf.Max(0.01f, first.bounds.size.x);
            float sy = TrailThickness / Mathf.Max(0.01f, first.bounds.size.y);
            // 그림은 오른쪽으로 달리는 궤적이라, 왼쪽으로 달리면 머리(피벗)를 축으로 뒤집는다.
            sr.transform.localScale = new Vector3(sx * direction, sy, 1f);
            duelObjects.Add(sr.gameObject);
            return sr;
        }

        // 돌진이 끝나거나 끊기면 궤적은 그 자리에 남아 4~6번째 장으로 흩어진다.
        private void ReleaseTrail()
        {
            if (activeTrail == null) return;
            StartCoroutine(FadeTrail(activeTrail));
            activeTrail = null;
        }

        private IEnumerator FadeTrail(SpriteRenderer sr)
        {
            for (int i = 3; i < dashTrailFrames.Length && sr != null; i++)
            {
                sr.sprite = dashTrailFrames[i];
                yield return new WaitForSeconds(0.08f);
            }
            for (float t = 0f; t < 0.15f && sr != null; t += Time.deltaTime)
            {
                sr.color = new Color(1f, 1f, 1f, 1f - t / 0.15f);
                yield return null;
            }
            if (sr != null) Destroy(sr.gameObject);
        }

        // ---- 네크로시아 움직이기 ----

        private void SetPlayerX(float x, float y)
        {
            if (playerBody != null)
            {
                playerBody.linearVelocity = Vector2.zero;
                playerBody.position = new Vector2(x, y);
            }
            player.transform.position = new Vector3(x, y, player.transform.position.z);
        }

        private IEnumerator SlidePlayer(float from, float to, float y, float duration)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = 1f - (1f - t / duration) * (1f - t / duration);
                SetPlayerX(Mathf.Lerp(from, to, k), y);
                yield return null;
            }
            SetPlayerX(to, y);
        }

        // 걷기 애니메이터를 잠시 끄고 한 장을 붙잡아 둔다(공격 시트마다 몸 키에 맞춰 크기를 맞춘다).
        private void HoldPlayerPose(Sprite frame, float bodyPixelHeight, float bodyTargetHeight, float facing)
        {
            if (playerVisual == null || frame == null) return;
            var walk = player.GetComponent<WalkSpriteAnimator>();
            var jump = player.GetComponent<JumpSpriteAnimator>();
            if (walk != null) walk.enabled = false;
            if (jump != null) jump.enabled = false;
            playerVisual.sprite = frame;
            playerVisual.flipX = facing < 0f;
            SkillFrameNormalizer.ApplyBody(playerVisual.transform, frame, bodyPixelHeight, bodyTargetHeight);
            posing = true;
        }

        private void ReleasePlayerPose()
        {
            if (!posing || player == null) return;
            posing = false;
            if (playerVisual != null) SkillFrameNormalizer.Reset(playerVisual.transform);
            var walk = player.GetComponent<WalkSpriteAnimator>();
            var jump = player.GetComponent<JumpSpriteAnimator>();
            if (walk != null) walk.enabled = true;
            if (jump != null) jump.enabled = true;
        }

        // ---- 효과 ----

        private void Spark(Vector3 at, bool strong)
        {
            Burst(at, strong ? 34 : 22, SparkWhite, new Color(1f, 0.75f, 0.35f, 1f), 3f, strong ? 11f : 8f, 0.25f, 1.6f);
            Burst(at, strong ? 14 : 8, SparkRed, SparkViolet, 2f, 7f, 0.25f, 1.2f);
            var flash = FxUtil.MakeSprite("ClashFlash", FxUtil.SoftCircleSprite, at, new Color(1f, 0.95f, 0.9f, 0.95f), FxOrder + 2);
            flash.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(flash.sprite != null ? flash.sprite.texture : null);
            duelObjects.Add(flash.gameObject);
            StartCoroutine(FadeSprite(flash, strong ? 2.6f : 1.8f, 0.14f));
            if (strong) Ring(at, 2.6f, new Color(1f, 0.85f, 0.8f, 0.8f));
            HitStop.Request(strong ? 0.07f : 0.05f, 0.04f);
            follow?.Shake(0.18f, strong ? 0.22f : 0.14f);
            follow?.Punch(strong ? 0.04f : 0.025f, 0.16f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, strong ? 0.8f : 0.55f);
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaZAttack, 0.6f);
        }

        private void SmallSpark(Vector3 at)
        {
            Burst(at, 6, SparkWhite, Random.value < 0.5f ? SparkRed : SparkViolet, 2.5f, 7f, 0.2f, 2f);
        }

        private void Dust(Vector3 at, float direction)
        {
            FxUtil.Burst(at + Vector3.up * 0.1f, new FxUtil.BurstSpec
            {
                // 결전장(어두운 바닥)에서 하얀 덩어리로 보이지 않게, 작고 어두운 핏빛 안개로(2026-12-04).
                count = 10, lifeMin = 0.3f, lifeMax = 0.6f, speedMin = 0.8f, speedMax = 2.8f,
                sizeMin = 0.15f, sizeMax = 0.32f, sizeEnd = 1.2f, gravity = -0.15f, drag = 3f,
                arcStart = direction > 0f ? 0f : 150f, arc = 30f, radius = 0.15f,
                colorA = new Color(0.55f, 0.05f, 0.1f, 0.5f), colorB = new Color(0.25f, 0.02f, 0.06f, 0.4f),
                texture = FxUtil.SoftCircle, sortingOrder = FxOrder - 5,
            });
        }

        private static void Burst(Vector3 at, int count, Color a, Color b, float speedMin, float speedMax, float life, float gravity)
        {
            FxUtil.Burst(at, new FxUtil.BurstSpec
            {
                count = count, lifeMin = life * 0.6f, lifeMax = life * 1.4f, speedMin = speedMin, speedMax = speedMax,
                sizeMin = 0.08f, sizeMax = 0.22f, sizeEnd = 0.2f, gravity = gravity, drag = 2f, radius = 0.12f,
                arcStart = 0f, arc = 360f, colorA = a, colorB = b, texture = FxUtil.Sparkle, sortingOrder = FxOrder,
            });
        }

        // 대치 중 바람에 실려 화면을 가로지르는 재·핏빛 꽃잎 몇 점. 바람이 오는 쪽 화면 끝 바깥에서 생겨 반대쪽으로 흘러간다.
        private void WindAsh(float direction)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            Vector3 c = cam.transform.position;
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector3(c.x - direction * (halfW + 0.3f), c.y + Random.Range(-halfH * 0.7f, halfH * 0.8f), 0f);
                bool petal = Random.value < 0.35f;
                FxUtil.Burst(at, new FxUtil.BurstSpec
                {
                    count = 1, lifeMin = 2.2f, lifeMax = 3f, speedMin = halfW * 0.8f, speedMax = halfW * 1.1f,
                    sizeMin = petal ? 0.1f : 0.05f, sizeMax = petal ? 0.16f : 0.09f, sizeEnd = 0.8f, gravity = 0.12f, drag = 0f,
                    arcStart = direction > 0f ? -8f : 172f, arc = 16f, radius = 0.05f,
                    colorA = petal ? new Color(0.75f, 0.08f, 0.15f, 0.8f) : new Color(0.55f, 0.5f, 0.5f, 0.55f),
                    colorB = petal ? new Color(0.45f, 0.02f, 0.08f, 0.7f) : new Color(0.3f, 0.28f, 0.3f, 0.45f),
                    texture = petal ? FxUtil.Sparkle : FxUtil.SoftCircle, sortingOrder = FxOrder + 1,
                });
            }
        }

        // 바닥 조각: 어두운 돌 부스러기가 위로 튀었다 떨어진다.
        private static void Debris(Vector3 at)
        {
            FxUtil.Burst(at + Vector3.up * 0.05f, new FxUtil.BurstSpec
            {
                count = 9, lifeMin = 0.5f, lifeMax = 0.9f, speedMin = 2.5f, speedMax = 5.5f,
                sizeMin = 0.06f, sizeMax = 0.14f, sizeEnd = 0.7f, gravity = 9f, drag = 0.5f,
                arcStart = 35f, arc = 110f, radius = 0.25f,
                colorA = new Color(0.22f, 0.16f, 0.17f, 1f), colorB = new Color(0.1f, 0.06f, 0.07f, 1f),
                texture = FxUtil.SoftCircle, sortingOrder = FxOrder - 2,
            });
        }

        // 낫을 털 때 뿌려지는 핏방울: 앞(side)으로 부채꼴로 튀어 떨어진다.
        private static void BloodShake(Vector3 at, float side)
        {
            FxUtil.Burst(at, new FxUtil.BurstSpec
            {
                count = 14, lifeMin = 0.4f, lifeMax = 0.8f, speedMin = 2f, speedMax = 5f,
                sizeMin = 0.05f, sizeMax = 0.11f, sizeEnd = 0.6f, gravity = 7f, drag = 0.8f,
                arcStart = side > 0f ? -25f : 155f, arc = 50f, radius = 0.15f,
                colorA = new Color(0.85f, 0.06f, 0.12f, 1f), colorB = new Color(0.45f, 0f, 0.06f, 1f),
                texture = FxUtil.SoftCircle, sortingOrder = FxOrder,
            });
        }

        private static void Ring(Vector3 at, float size, Color color)
        {
            FxUtil.Burst(at, new FxUtil.BurstSpec
            {
                count = 1, lifeMin = 0.35f, lifeMax = 0.35f, speedMin = 0f, speedMax = 0f,
                sizeMin = size * 0.3f, sizeMax = size * 0.3f, sizeEnd = 3.3f, radius = 0.01f,
                colorA = color, colorB = color, texture = FxUtil.Ring, sortingOrder = FxOrder - 1,
            });
        }

        private void Afterimage(SpriteRenderer source, Color color)
        {
            if (source == null || source.sprite == null) return;
            var ghost = FxUtil.MakeSprite("DuelAfterimage", source.sprite, source.transform.position, color, source.sortingOrder - 1);
            ghost.transform.localScale = source.transform.lossyScale;
            ghost.flipX = source.flipX;
            ghost.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(ghost.sprite != null ? ghost.sprite.texture : null);
            duelObjects.Add(ghost.gameObject);
            StartCoroutine(FadeSprite(ghost, 1f, 0.18f, scaleUp: false));
        }

        private IEnumerator FadeSprite(SpriteRenderer sr, float size, float duration, bool scaleUp = true)
        {
            if (sr == null) yield break;
            Color start = sr.color;
            Vector3 baseScale = scaleUp ? Vector3.one * size : sr.transform.localScale;
            for (float t = 0f; t < duration && sr != null; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                sr.color = new Color(start.r, start.g, start.b, start.a * (1f - k));
                sr.transform.localScale = scaleUp ? baseScale * (0.6f + 0.6f * k) : baseScale;
                yield return null;
            }
            if (sr != null) Destroy(sr.gameObject);
        }

        // 붉은 베기 선: 흰 심지 + 붉은 빛 + 넓게 번진 붉은 기운. 처음엔 순식간에 그어진다.
        private Transform SpawnSlashLine(float fromX, float toX, float y)
        {
            if (redFlashFrames != null && redFlashFrames.Length >= 3) return SpawnArtSlashLine(fromX, toX, y);
            var root = new GameObject("RedFlashLine").transform;
            root.position = new Vector3((fromX + toX) * 0.5f, y, 0f);
            duelObjects.Add(root.gameObject);
            float length = Mathf.Abs(toX - fromX);
            MakeLinePart(root, length * 1.05f, 1.1f, new Color(1f, 0.1f, 0.15f, 0.35f), FxOrder + 3);
            MakeLinePart(root, length, 0.42f, new Color(1f, 0.15f, 0.2f, 0.9f), FxOrder + 4);
            MakeLinePart(root, length * 0.98f, 0.07f, Color.white, FxOrder + 5);
            StartCoroutine(DrawLine(root, 0.07f));

            // 낫 일섬 궤적도 붉게 겹친다.
            var slash = FlipbookSpriteEffect.Create("RedFlashSlash", "Art/Effects/ASlash", root.position, 0.04f, loop: false, sortingOrder: FxOrder + 2);
            if (slash != null)
            {
                var sr = slash.GetComponent<SpriteRenderer>();
                sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
                sr.color = SlashRed;
                float w = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
                float s = length / Mathf.Max(0.01f, w);
                slash.transform.localScale = new Vector3(s * (toX > fromX ? 1f : -1f), s * 0.6f, 1f);
                duelObjects.Add(slash.gameObject);
            }
            return root;
        }

        private static void MakeLinePart(Transform root, float length, float thickness, Color color, int order)
        {
            var sr = FxUtil.MakeSprite("Part", FxUtil.SoftCircleSprite, root.position, color, order, root);
            sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            sr.transform.localScale = new Vector3(length, thickness, 1f);
        }

        private static IEnumerator DrawLine(Transform root, float duration)
        {
            for (float t = 0f; t < duration && root != null; t += Time.unscaledDeltaTime)
            {
                root.localScale = new Vector3(Mathf.Lerp(0.05f, 1f, t / duration), 1f, 1f);
                yield return null;
            }
            if (root != null) root.localScale = Vector3.one;
        }

        // 붉은 일섬 선 그림(6장: 그어짐 → 빛남 → 부풀어 터짐 → 흩어짐 → 잔불). 선 길이에 맞춰 통째로 키운다.
        // 정적 동안은 1~2번째 장, 베어질 때 나머지 장을 돌린다.
        private Transform SpawnArtSlashLine(float fromX, float toX, float y)
        {
            var sr = FxUtil.MakeSprite("RedFlashLine", redFlashFrames[0], new Vector3((fromX + toX) * 0.5f, y, 0f), Color.white, FxOrder + 4);
            sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            float length = Mathf.Abs(toX - fromX) * 1.15f; // 그림 양 끝이 옅어지므로 조금 길게
            float s = length / Mathf.Max(0.01f, redFlashFrames[0].bounds.size.x);
            sr.transform.localScale = new Vector3(s, s, 1f);
            sr.flipX = toX < fromX;
            duelObjects.Add(sr.gameObject);
            StartCoroutine(ArtLineDraw(sr, s));
            return sr.transform;
        }

        private IEnumerator ArtLineDraw(SpriteRenderer sr, float scale)
        {
            for (float t = 0f; t < 0.07f && sr != null; t += Time.unscaledDeltaTime)
            {
                sr.transform.localScale = new Vector3(scale * Mathf.Lerp(0.05f, 1f, t / 0.07f), scale, 1f);
                yield return null;
            }
            if (sr == null) yield break;
            sr.transform.localScale = new Vector3(scale, scale, 1f);
            yield return new WaitForSeconds(0.12f);
            if (sr != null) sr.sprite = redFlashFrames[1];
        }

        private IEnumerator FlareArtLine(SpriteRenderer sr)
        {
            for (int i = 2; i < redFlashFrames.Length && sr != null; i++)
            {
                sr.sprite = redFlashFrames[i];
                yield return new WaitForSecondsRealtime(i == 2 ? 0.1f : 0.09f);
            }
            for (float t = 0f; t < 0.3f && sr != null; t += Time.unscaledDeltaTime)
            {
                sr.color = new Color(1f, 1f, 1f, 1f - t / 0.3f);
                yield return null;
            }
            if (sr != null) Destroy(sr.gameObject);
        }

        // 선이 확 부풀었다가 흩어진다.
        private IEnumerator FlareSlashLine(Transform root)
        {
            if (root == null) yield break;
            var art = root.GetComponent<SpriteRenderer>();
            if (art != null && redFlashFrames != null && redFlashFrames.Length >= 3)
            {
                yield return FlareArtLine(art);
                yield break;
            }
            var parts = root.GetComponentsInChildren<SpriteRenderer>();
            var startColors = new Color[parts.Length];
            for (int i = 0; i < parts.Length; i++) startColors[i] = parts[i].color;
            const float duration = 0.6f;
            for (float t = 0f; t < duration && root != null; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                root.localScale = new Vector3(1f + 0.08f * k, 1f + 2.5f * Mathf.Sin(Mathf.Min(1f, k * 3f) * Mathf.PI * 0.5f) * (1f - k), 1f);
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i] == null) continue;
                    var c = startColors[i];
                    parts[i].color = new Color(c.r, c.g, c.b, c.a * (1f - k));
                }
                yield return null;
            }
            if (root != null) Destroy(root.gameObject);
        }

        // ---- 화면 덮개(위아래 검은 띠, 번쩍임) + 배경 어둡게 ----

        private void BuildDuelOverlay()
        {
            duelCanvas = new GameObject("DuelOverlay", typeof(Canvas), typeof(CanvasScaler));
            var canvas = duelCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = duelCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            letterTop = MakeBar("LetterTop", new Vector2(0f, 1f));
            letterBottom = MakeBar("LetterBottom", new Vector2(0f, 0f));

            // 구석에 작게 건너뛰기 안내(2026-12-05).
            skipHint = new GameObject("SkipHint", typeof(RectTransform), typeof(Text));
            var hintRect = (RectTransform)skipHint.transform;
            hintRect.SetParent(duelCanvas.transform, false);
            hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(1f, 1f);
            hintRect.anchoredPosition = new Vector2(-28f, -20f);
            hintRect.sizeDelta = new Vector2(400f, 40f);
            var hintText = skipHint.GetComponent<Text>();
            hintText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hintText.fontSize = 22;
            hintText.alignment = TextAnchor.UpperRight;
            hintText.color = new Color(0.85f, 0.75f, 0.8f, 0.55f);
            hintText.text = "[Esc] 건너뛰기";
            hintText.raycastTarget = false;

            var flashGo = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            var flashRect = (RectTransform)flashGo.transform;
            flashRect.SetParent(duelCanvas.transform, false);
            flashRect.anchorMin = Vector2.zero;
            flashRect.anchorMax = Vector2.one;
            flashRect.offsetMin = flashRect.offsetMax = Vector2.zero;
            screenFlash = flashGo.GetComponent<Image>();
            screenFlash.color = Color.clear;
            screenFlash.raycastTarget = false;

            if (whiteSprite == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var pixels = new Color[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply();
                whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            }
            darken = FxUtil.MakeSprite("DuelDarken", whiteSprite, Vector3.zero, new Color(0f, 0f, 0f, 0f), DarkenOrder);
            darken.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(darken.sprite != null ? darken.sprite.texture : null);
            darken.transform.localScale = new Vector3(200f, 120f, 1f);
        }

        private RectTransform MakeBar(string name, Vector2 anchorY)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(duelCanvas.transform, false);
            rect.anchorMin = new Vector2(0f, anchorY.y);
            rect.anchorMax = new Vector2(1f, anchorY.y);
            rect.pivot = new Vector2(0.5f, anchorY.y);
            rect.sizeDelta = new Vector2(0f, 0f);
            var image = go.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            return rect;
        }

        private IEnumerator Letterbox(bool show, float duration)
        {
            if (letterTop == null) yield break;
            const float height = 120f;
            float from = letterTop.sizeDelta.y;
            float to = show ? height : 0f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float h = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                letterTop.sizeDelta = new Vector2(0f, h);
                letterBottom.sizeDelta = new Vector2(0f, h);
                yield return null;
            }
            letterTop.sizeDelta = new Vector2(0f, to);
            letterBottom.sizeDelta = new Vector2(0f, to);
        }

        // 번쩍임: fadeIn 동안 차오르고, 가장 진할 때 onPeak을 부르고, hold 뒤 fadeOut 동안 사라진다.
        private IEnumerator FlashScreen(Color color, float fadeIn, float hold, float fadeOut, System.Action onPeak)
        {
            for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
            {
                screenFlash.color = new Color(color.r, color.g, color.b, color.a * t / fadeIn);
                yield return null;
            }
            screenFlash.color = color;
            onPeak?.Invoke();
            if (hold > 0f) yield return new WaitForSecondsRealtime(hold);
            for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
            {
                screenFlash.color = new Color(color.r, color.g, color.b, color.a * (1f - t / fadeOut));
                yield return null;
            }
            screenFlash.color = Color.clear;
        }

        private Coroutine darkenRoutine;

        private void SetDarken(float alpha, float duration = 0.25f)
        {
            if (darken == null) return;
            if (darkenRoutine != null) StopCoroutine(darkenRoutine);
            darkenRoutine = StartCoroutine(DarkenRoutine(alpha, duration));
        }

        private IEnumerator DarkenRoutine(float alpha, float duration)
        {
            float from = darken.color.a;
            for (float t = 0f; t < duration && darken != null; t += Time.unscaledDeltaTime)
            {
                FollowCamera(darken.transform);
                darken.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, alpha, t / duration));
                yield return null;
            }
            // 다 바뀐 뒤에도 카메라를 따라다닌다(흔들림·줌에도 화면을 덮게).
            while (darken != null)
            {
                FollowCamera(darken.transform);
                darken.color = new Color(0f, 0f, 0f, alpha);
                if (alpha <= 0f) yield break;
                yield return null;
            }
        }

        private static void FollowCamera(Transform t)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var p = cam.transform.position;
            t.position = new Vector3(p.x, p.y, 0f);
        }

        // 결착 중 만든 것들을 모두 치우고, 카메라·네크로시아 자세를 원래대로 돌린다.
        private void CleanupDuel(bool keepLetterbox = false)
        {
            StopLunaAnim();
            if (lunaMoveRoutine != null) StopCoroutine(lunaMoveRoutine);
            lunaMoveRoutine = null;
            activeTrail = null; // duelObjects에 들어 있어 아래에서 함께 지워진다
            if (darkenRoutine != null) StopCoroutine(darkenRoutine);
            darkenRoutine = null;
            ReleasePlayerPose();
            EndAir();
            transform.rotation = Quaternion.identity;
            if (skipHint != null) Destroy(skipHint);
            skipHint = null;
            // 붉은 암전 도중 건너뛰면 실루엣(검은색)이 남지 않게 되돌린다.
            if (playerVisual != null) playerVisual.color = Color.white;
            foreach (var go in duelObjects) if (go != null) Destroy(go);
            duelObjects.Clear();
            if (darken != null) Destroy(darken.gameObject);
            darken = null;
            if (!keepLetterbox && duelCanvas != null) Destroy(duelCanvas);
            if (!keepLetterbox) duelCanvas = null;
            if (camTarget != null) Destroy(camTarget);
            camTarget = null;
            if (duelCameraTaken && follow != null && player != null)
            {
                follow.SetTarget(player.transform, 0.35f);
                follow.ResetSmoothTime();
                follow.ResetZoom(0.8f);
            }
            duelCameraTaken = false;
        }
    }
}
