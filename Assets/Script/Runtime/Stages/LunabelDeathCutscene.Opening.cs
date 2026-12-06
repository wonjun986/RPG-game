using System.Collections;
using UnityEngine;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Fx;
using Aethoria.Monsters;

namespace Aethoria.Stages
{
    // 결착의 앞머리(2026-12-04). 마주 서서 대사를 나눈 뒤, 낫 합(Clash)에 들어가기 전에:
    //   A) 레이저: 루나벨이 손끝에 피의 구슬을 모아 네크로시아를 겨누고(붉은 예고선), 쏘는 순간 네크로시아가 앞으로 대시해 빠져나간다.
    //      레이저는 네크로시아가 서 있던 바닥을 태운다.
    //   B) 연속 점프 공격: 대시로 파고든 네크로시아가 뛰어올라 공중 회전 베기(JumpAttack) → 이단 점프로 한 번 더.
    //      한 번 돌 때마다 세 번씩 베이며 루나벨이 조금씩 밀린다.
    //   C) 반격: 마지막 베기 직후 루나벨이 낫을 휘둘러 공중의 네크로시아를 쳐 내고, 네크로시아는 처음 자리로 날아가 착지한다.
    // 그다음부터는 원래 결착(낫 합 → 칼날 맞대기 → 대치 → 붉은 일섬)이 이어진다. 그림은 모두 있는 것(루나벨 2페이즈 공격·레이저,
    // 네크로시아 대시·공중 회전 베기·이단 점프·피격)을 쓴다.
    public partial class LunabelDeathCutscene
    {
        private Sprite[] lunaLaserWindupFrames;
        private Sprite[] lunaLaserFireFrames;
        private Sprite[] lunaLaserRecoverFrames;
        private Sprite[] laserChargeFrames, laserMuzzleFrames, laserBeamFrames, laserImpactFrames, laserFadeFrames;
        private Sprite[] necroJumpAttackFrames;
        private Sprite[] necroDoubleJumpFrames;
        private Sprite[] necroHitFrames;
        private Sprite[] necroJumpFrames;
        // 결착 전용 그림(2026-12-05): 루나벨 피격 반응 4장(움찔 → 크게 젖혀짐 → 버팀 → 비웃음), 네크로시아 착지 4장
        // (떨어짐 → 한쪽 무릎·낫 박고 미끄러짐 2장 → 일어섬). 없으면 기울이기/발도 자세로 대신한다.
        private Sprite[] lunaHitFrames;
        private Sprite[] necroLandFrames;
        private const float LandBodyPixelHeight = 516f;   // 착지 시트 선 자세(4번째 장) 머리장식~부츠
        private Coroutine flinchRoutine;

        // FinalBossAI의 레이저 손 자리(발밑 기준, 오른쪽을 볼 때)와 같다.
        private static readonly Vector2 LaserChargeHand = new Vector2(0.17f, 2.6f);
        private static readonly Vector2 LaserFireHand = new Vector2(0.75f, 2.56f);
        private const float LaserChargeTime = 1.0f;
        private const float LaserBeamTime = 0.55f;
        private const float LaserAimHeight = 0.55f;   // 네크로시아 발밑에서 이만큼 위(허리)를 겨눈다
        private const float DodgeStopShort = 1.35f;   // 대시로 루나벨 앞 이만큼까지 파고든다

        // 공중 회전 베기 시트: 캔버스 346px을 1.76유닛으로(CharacterAttack2D와 같다). 회전 중심은 발 기준점 0.75 위.
        private const float AirCanvasPixels = 346f;
        private const float AirCanvasHeight = 1.76f;
        private const float AirCenterHeight = 0.75f;
        private const float AirFrameTime = 0.055f;
        private static readonly float[] AirSlashAngles = { 90f, -30f, 210f };

        private float savedGravity = -1f;

        private bool CanLaserOpening => lunaLaserFireFrames != null && lunaLaserFireFrames.Length > 0
            && laserBeamFrames != null && laserBeamFrames.Length > 0;
        private bool CanJumpAssault => necroJumpAttackFrames != null && necroJumpAttackFrames.Length >= 7;

        private void LoadOpeningFrames()
        {
            var attack = LoadSorted(FinalBossAI.PhaseTwoAttackPath);
            if (attack.Length >= 8)
            {
                lunaLaserWindupFrames = Slice(attack, 0, 4);
                lunaLaserFireFrames = Slice(attack, 4, 2);
                lunaLaserRecoverFrames = Slice(attack, 6, 2);
            }
            laserChargeFrames = LoadSorted(FinalBossAI.LaserChargePath);
            laserMuzzleFrames = LoadSorted(FinalBossAI.LaserMuzzlePath);
            laserBeamFrames = LoadSorted(FinalBossAI.LaserBeamPath);
            laserImpactFrames = LoadSorted(FinalBossAI.LaserImpactPath);
            laserFadeFrames = LoadSorted(FinalBossAI.LaserFadePath);
            necroJumpAttackFrames = LoadSorted("Art/Necrosia/JumpAttack");
            necroDoubleJumpFrames = LoadSorted("Art/Necrosia/DoubleJump");
            necroHitFrames = LoadSorted("Art/Necrosia/Hit");
            necroJumpFrames = LoadSorted("Art/Necrosia/Jump");
            lunaHitFrames = LoadSorted("Art/Monsters/FinalBoss/Phase2/Hit");
            necroLandFrames = LoadSorted("Art/Necrosia/Landing");
        }

        // ---- A) 레이저 → 대시 회피 ----
        private IEnumerator LaserDodge(float side, float groundY)
        {
            if (!CanLaserOpening) yield break;
            float facing = -side; // 루나벨은 네크로시아 쪽을 본다
            FaceLuna(facing);
            float playerFrom = player.transform.position.x;
            float lunaX = transform.position.x;

            var root = new GameObject("DuelLaser");
            duelObjects.Add(root);

            // 모으기: 팔을 끌어당기고 손에 구슬이 커지며, 네크로시아 허리를 겨눈 가는 예고선이 깜빡인다.
            PlayLunaOnce(lunaLaserWindupFrames, 0.35f, hold: true);
            SfxPlayer.TryPlay(SfxPlayer.LunabelLaserCharge);
            SetDarken(0.3f, 0.5f);
            var orb = NewLaserPart(root, "Charge", FxOrder + 1, false);
            var warning = NewLaserPart(root, "Warning", FxOrder - 2, true);
            warning.sprite = laserBeamFrames[0];
            Vector2 origin = new Vector2(lunaX + LaserFireHand.x * facing, groundY + LaserFireHand.y);
            Vector2 aimAt = new Vector2(playerFrom, groundY + LaserAimHeight);
            Vector2 direction = (aimAt - origin).normalized;
            float length = LaserLengthToGround(origin, direction, groundY);
            bool glinted = false;
            for (float t = 0f; t < LaserChargeTime; t += Time.deltaTime)
            {
                float k = t / LaserChargeTime;
                // 조준이 고정되는 순간 네크로시아의 눈이 보랏빛으로 번뜩인다 — 읽었다는 신호(2026-12-05).
                if (!glinted && k > 0.72f)
                {
                    glinted = true;
                    EyeGlint(player.transform.position + new Vector3(side * 0.12f, 1.28f, 0f), SparkViolet);
                    ProceduralAudio.PlayCue(Cue.Ready, 0.8f);
                }
                if (laserChargeFrames.Length > 0)
                {
                    orb.sprite = laserChargeFrames[Mathf.Min(laserChargeFrames.Length - 1, Mathf.FloorToInt(k * laserChargeFrames.Length))];
                    orb.transform.position = new Vector3(lunaX + LaserChargeHand.x * facing, groundY + LaserChargeHand.y, 0f);
                }
                bool locked = k > 0.7f;
                float blink = 0.5f + 0.5f * Mathf.Sin(t * (locked ? 40f : 18f));
                warning.color = new Color(1f, 0.25f, 0.3f, (locked ? 0.55f : 0.3f) + 0.25f * blink);
                PlaceLaserPart(warning, origin, direction, length, 0.18f);
                yield return null;
            }
            Destroy(orb.gameObject);
            Destroy(warning.gameObject);

            // 쏘기 직전 네크로시아가 앞으로 박차고 나간다(대시 잔상). 레이저는 비어 버린 자리를 태운다.
            float dodgeTo = lunaX - side * DodgeStopShort;
            playerMovement?.Face(new Vector2(side, 0f));
            var dash = player.GetComponent<CharacterSkillDash>();
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaDash, 0.9f);
            const float dashTime = 0.16f;
            if (dash != null) dash.PlayCutsceneDash(Mathf.Abs(dodgeTo - playerFrom), dashTime);
            else StartCoroutine(SlidePlayer(playerFrom, dodgeTo, groundY, dashTime));
            yield return new WaitForSeconds(0.05f);

            PlayLunaLoop(lunaLaserFireFrames, 0.12f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelLaserFire);
            // 쏘는 순간 시간이 잠깐 느려져 아슬아슬하게 빠져나가는 게 보인다(불릿타임).
            StartCoroutine(BulletTime(0.3f, 0.22f));
            follow?.Shake(LaserBeamTime, 0.07f);
            var beam = NewLaserPart(root, "Beam", FxOrder - 1, true);
            var muzzle = NewLaserPart(root, "Muzzle", FxOrder, false);
            var impact = NewLaserPart(root, "Impact", FxOrder, false);
            Vector2 end = origin + direction * length;
            Dust(new Vector3(end.x, groundY, 0f), side);
            Dust(new Vector3(end.x, groundY, 0f), -side);
            bool settled = false;
            Vector2 aimDirection = direction;
            float nextScorch = 0f;
            for (float t = 0f; t < LaserBeamTime; t += Time.deltaTime)
            {
                // 처음 잠깐은 대시하는 네크로시아를 따라 꺾이다가 놓친다(바닥을 긁으며 쫓아온다).
                if (t < 0.2f)
                {
                    Vector2 chase = (new Vector2(player.transform.position.x, groundY + LaserAimHeight) - origin).normalized;
                    direction = Vector2.Lerp(aimDirection, chase, Mathf.SmoothStep(0f, 0.45f, t / 0.2f)).normalized;
                    length = LaserLengthToGround(origin, direction, groundY);
                    end = origin + direction * length;
                }
                if (t >= nextScorch)
                {
                    nextScorch = t + 0.05f;
                    Scorch(new Vector3(end.x, groundY, 0f), t < 0.2f ? 0.7f : 1.1f);
                }
                int frame = Mathf.FloorToInt(t / 0.06f);
                beam.sprite = laserBeamFrames[frame % laserBeamFrames.Length];
                PlaceLaserPart(beam, origin, direction, length, 1f);
                if (laserMuzzleFrames.Length > 0) { muzzle.sprite = laserMuzzleFrames[frame % laserMuzzleFrames.Length]; PlaceLaserPart(muzzle, origin, direction, 0f, 1f); }
                if (laserImpactFrames.Length > 0) { impact.sprite = laserImpactFrames[frame % laserImpactFrames.Length]; PlaceLaserPart(impact, end, direction, 0f, 1f); }
                if (!settled && t >= dashTime - 0.05f)
                {
                    settled = true;
                    SetPlayerX(dodgeTo, groundY);
                }
                if (frame % 3 == 0) Burst(new Vector3(end.x, groundY + 0.2f, 0f), 3, SparkRed, new Color(0.5f, 0f, 0.08f, 1f), 1.5f, 4f, 0.35f, 1.5f);
                yield return null;
            }
            if (!settled) SetPlayerX(dodgeTo, groundY);
            Destroy(muzzle.gameObject);
            Destroy(impact.gameObject);
            StartCoroutine(FadeLaser(beam, origin, direction, length));
            SetDarken(0f, 0.4f);
            PlayLunaOnce(lunaLaserRecoverFrames, 0.16f, hold: false);
        }

        private IEnumerator FadeLaser(SpriteRenderer beam, Vector2 origin, Vector2 direction, float length)
        {
            for (int i = 0; i < laserFadeFrames.Length && beam != null; i++)
            {
                beam.sprite = laserFadeFrames[i];
                PlaceLaserPart(beam, origin, direction, length, 1f);
                yield return new WaitForSeconds(0.06f);
            }
            if (beam != null) Destroy(beam.gameObject);
        }

        private static float LaserLengthToGround(Vector2 origin, Vector2 direction, float groundY)
        {
            float length = 14f;
            if (direction.y < -0.01f) length = Mathf.Min(length, (origin.y - groundY) / -direction.y);
            Rect bounds = GameBootstrap.CurrentMapBounds;
            if (Mathf.Abs(direction.x) > 0.01f)
            {
                float edge = direction.x > 0f ? bounds.xMax : bounds.xMin;
                length = Mathf.Min(length, (edge - origin.x) / direction.x);
            }
            return Mathf.Max(0.5f, length);
        }

        private static SpriteRenderer NewLaserPart(GameObject root, string name, int sortingOrder, bool tiled)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            if (tiled)
            {
                renderer.drawMode = SpriteDrawMode.Tiled;
                renderer.tileMode = SpriteTileMode.Continuous;
            }
            return renderer;
        }

        // FinalBossAI.PlaceLaserPart와 같다: 그림은 오른쪽을 보므로 왼쪽으로 쏠 때는 위아래를 뒤집는다.
        private static void PlaceLaserPart(SpriteRenderer renderer, Vector2 at, Vector2 direction, float length, float thickness)
        {
            renderer.transform.position = at;
            renderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            renderer.transform.localScale = new Vector3(1f, direction.x < 0f ? -thickness : thickness, 1f);
            if (length > 0f && renderer.sprite != null) renderer.size = new Vector2(length, renderer.sprite.bounds.size.y);
        }

        // ---- B) 연속 점프 공격 → C) 루나벨 반격 ----
        private IEnumerator JumpAssault(float center, float side, float groundY)
        {
            if (!CanJumpAssault) yield break;
            BeginAir();
            float lunaX = transform.position.x;
            float startX = player.transform.position.x;

            // 도약: 점프 첫 장들(웅크렸다 차오름)을 짧게 보여 준 뒤 회전에 들어간다(2026-12-05).
            if (necroJumpFrames != null && necroJumpFrames.Length >= 2)
            {
                HoldPlayerFrame(necroJumpFrames[0], 1.5f, side);
                yield return new WaitForSeconds(0.07f);
                HoldPlayerFrame(necroJumpFrames[1], 1.5f, side);
                yield return new WaitForSeconds(0.04f);
            }
            // 첫 번째: 뛰어오르며 한 바퀴.
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaJump, 0.8f);
            Dust(new Vector3(startX, groundY, 0f), -side);
            Vector2 from = new Vector2(startX, 0f);
            Vector2 apex = new Vector2(lunaX - side * 1.0f, 1.25f);
            yield return AirSpin(from, apex, new Vector2(lunaX - side * 1.05f, 1.0f), side, groundY, finalStrong: false);

            // 두 번째: 이단 점프로 더 높이 올라 한 바퀴 더.
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaDoubleJump, 0.8f);
            Vector2 here = (Vector2)player.transform.position - new Vector2(0f, groundY);
            Burst(player.transform.position, 10, SparkViolet, new Color(0.35f, 0.1f, 0.6f, 1f), 1f, 3f, 0.35f, 0.5f);
            Ring(player.transform.position + Vector3.up * 0.1f, 1.6f, new Color(0.75f, 0.5f, 1f, 0.7f));
            if (necroDoubleJumpFrames.Length > 0)
            {
                // 이단 점프 첫 장들을 짧게 보여 주며 솟는다.
                int show = Mathf.Min(3, necroDoubleJumpFrames.Length);
                for (int i = 0; i < show; i++)
                {
                    HoldPlayerFrame(necroDoubleJumpFrames[i], 1.48f, side);
                    float k = (i + 1f) / show;
                    SetPlayerX(Mathf.Lerp(here.x, lunaX - side * 0.85f, k * 0.5f), groundY + Mathf.Lerp(here.y, 1.9f, Mathf.Sin(k * Mathf.PI * 0.5f) * 0.6f));
                    yield return new WaitForSeconds(0.04f);
                }
                here = (Vector2)player.transform.position - new Vector2(0f, groundY);
            }
            yield return AirSpin(here, new Vector2(lunaX - side * 0.85f, 2.0f), new Vector2(lunaX - side * 0.9f, 1.75f), side, groundY, finalStrong: true);

            // 반격: 루나벨의 눈이 붉게 번뜩이고("건방지구나!") 시간이 살짝 늘어지는 사이 낫을 젖혔다가, 공중의 네크로시아를 쳐 낸다.
            const float windup = 0.26f;
            // 피격 그림이 있으면 먼저 몸을 바로 세우며 비웃는다(4번째 장).
            bool sneer = lunaHitFrames != null && lunaHitFrames.Length >= 4;
            if (sneer)
            {
                PlayLunaOnce(new[] { lunaHitFrames[3] }, 0.2f, hold: true);
                EyeGlint(transform.position + new Vector3(-side * 0.1f, 2.65f, 0f), SparkRed);
                dialogueUI?.ShowLunabel("건방지구나!");
                if (Time.timeScale > 0f) Time.timeScale = 0.55f;
                Vector2 hold = (Vector2)player.transform.position - new Vector2(0f, groundY);
                for (float t = 0f; t < 0.2f; t += Time.deltaTime)
                {
                    SetPlayerX(hold.x, groundY + hold.y);
                    yield return null;
                }
            }
            PlayLunaOnce(lunaWindupFrames, windup, hold: true);
            if (!sneer)
            {
                EyeGlint(transform.position + new Vector3(-side * 0.1f, 2.55f, 0f), SparkRed);
                dialogueUI?.ShowLunabel("건방지구나!");
            }
            if (Time.timeScale > 0f) Time.timeScale = 0.55f;
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing, 0.9f);
            // 그 사이 네크로시아는 회전을 마친 자세로 아주 조금 떠 있는다.
            Vector2 hang = (Vector2)player.transform.position - new Vector2(0f, groundY);
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                SetPlayerX(hang.x, groundY + hang.y + 0.15f * (t / windup));
                yield return null;
            }
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            PlayLunaOnce(lunaSwingFrames, 0.22f, hold: true);
            Vector3 hitAt = player.transform.position + Vector3.up * AirCenterHeight;
            Spark(hitAt, strong: true);
            Ring(hitAt, 3.4f, new Color(1f, 0.4f, 0.45f, 0.85f));
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaHurt, 0.7f);
            if (necroHitFrames.Length > 0) HoldPlayerFrame(necroHitFrames[Mathf.Min(1, necroHitFrames.Length - 1)], 1.8f, side);
            if (playerVisual != null) StartCoroutine(TintFlash(playerVisual, new Color(1f, 0.45f, 0.5f, 1f), 0.25f));

            // 처음 자리 쪽으로 포물선을 그리며 날아가 착지한다.
            float knockFromX = player.transform.position.x;
            float knockFromY = player.transform.position.y - groundY;
            float knockToX = center - side * DuelHalfGap;
            const float flyTime = 0.45f;
            bool land = necroLandFrames != null && necroLandFrames.Length >= 4;
            bool dropping = false;
            for (float t = 0f; t < flyTime; t += Time.deltaTime)
            {
                float k = t / flyTime;
                // 떨어지기 시작하면 다리를 모으며 착지 자세로.
                if (land && !dropping && k > 0.6f)
                {
                    dropping = true;
                    HoldPlayerPose(necroLandFrames[0], LandBodyPixelHeight, IaiBodyTargetHeight, side);
                }
                float x = Mathf.Lerp(knockFromX, knockToX, 1f - (1f - k) * (1f - k));
                float y = Mathf.Lerp(knockFromY, 0f, k) + Mathf.Sin(k * Mathf.PI) * 0.6f;
                SetPlayerX(x, groundY + Mathf.Max(0f, y));
                if (playerVisual != null && Random.value < 0.5f) Afterimage(playerVisual, new Color(0.7f, 0.45f, 1f, 0.35f));
                yield return null;
            }
            SetPlayerX(knockToX, groundY);
            EndAir();
            Dust(new Vector3(knockToX, groundY, 0f), -side);
            follow?.Shake(0.2f, 0.15f);
            // 착지 자세(2026-12-05): 낫을 등 뒤로 돌린 채 낮게 웅크려 미끄러지며 버틴다(발도 자세 1번째 장). 발밑에 미끄러진 자국 먼지.
            // 착지 그림이 있으면: 한쪽 무릎을 꿇고 낫을 바닥에 박은 채 미끄러지다(낫 끝에서 불꽃), 낫을 뽑으며 일어선다.
            bool brace = land || (iaiFrames != null && iaiFrames.Length >= 8);
            if (land) HoldPlayerPose(necroLandFrames[1], LandBodyPixelHeight, IaiBodyTargetHeight, side);
            else if (brace) HoldIai(0, side);
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaJump, 0.4f);
            if (land) SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, 0.3f);
            StartCoroutine(SlidePlayer(knockToX, knockToX - side * 0.45f, groundY, 0.25f));
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForSeconds(0.08f);
                Dust(new Vector3(player.transform.position.x, groundY, 0f), -side);
                if (land) SmallSpark(new Vector3(player.transform.position.x + side * 0.3f, groundY + 0.05f, 0f));
                if (land && i == 1) HoldPlayerPose(necroLandFrames[2], LandBodyPixelHeight, IaiBodyTargetHeight, side);
            }
            if (land)
            {
                yield return new WaitForSeconds(0.15f);
                HoldPlayerPose(necroLandFrames[3], LandBodyPixelHeight, IaiBodyTargetHeight, side);
                yield return new WaitForSeconds(0.2f);
            }
            else if (brace) yield return new WaitForSeconds(0.2f);
            dialogueUI?.Hide();
            ReleasePlayerPose();
            playerMovement?.Face(new Vector2(side, 0f));
            PlayLunaLoop(lunaIdleFrames, 0.7f);
            // 루나벨도 밀려난 만큼 제자리로 돌아온다.
            MoveLuna(transform.position.x, center + side * DuelHalfGap, groundY, 0.35f, easeOut: true);
            yield return new WaitForSeconds(0.4f);
        }

        // 공중 회전 베기 한 번: from에서 apex로 솟으며 8장을 돌리고 end 높이로 살짝 내려온다. 3·5·7번째 장에서 루나벨을 벤다.
        // 좌표의 y는 바닥 위 높이.
        private IEnumerator AirSpin(Vector2 from, Vector2 apex, Vector2 end, float side, float groundY, bool finalStrong)
        {
            int frames = necroJumpAttackFrames.Length;
            float total = frames * AirFrameTime;
            int hitIndex = 0;
            int[] hitFrames = { 2, 4, 6 };
            int shown = -1;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float k = t / total;
                // 앞 40% 동안 솟고, 나머지는 거의 떠 있다가 end 높이로.
                Vector2 p = k < 0.4f
                    ? Vector2.Lerp(from, apex, 1f - (1f - k / 0.4f) * (1f - k / 0.4f))
                    : Vector2.Lerp(apex, end, (k - 0.4f) / 0.6f);
                SetPlayerX(p.x, groundY + p.y);
                int index = Mathf.Min(frames - 1, Mathf.FloorToInt(t / AirFrameTime));
                if (index != shown)
                {
                    shown = index;
                    HoldPlayerPose(necroJumpAttackFrames[index], AirCanvasPixels, AirCanvasHeight, side);
                    if (hitIndex < hitFrames.Length && index >= hitFrames[hitIndex])
                    {
                        bool strong = finalStrong && hitIndex == hitFrames.Length - 1;
                        AirStrike(side, AirSlashAngles[hitIndex], strong);
                        hitIndex++;
                    }
                }
                yield return null;
            }
        }

        // 몸 둘레에 낫 궤적을 띄우고 루나벨을 벤다: 불꽃, 붉게 번쩍임, 살짝 밀림.
        private void AirStrike(float side, float angle, bool strong)
        {
            Vector2 center = (Vector2)player.transform.position + Vector2.up * AirCenterHeight;
            SpawnAirSlash(center, angle, side);
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaZAttack, 0.7f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, strong ? 0.6f : 0.35f);
            Vector3 contact = new Vector3(Mathf.Lerp(center.x, transform.position.x, 0.55f), center.y, 0f);
            Burst(contact, strong ? 22 : 12, SparkWhite, SparkViolet, 2.5f, strong ? 9f : 6f, 0.25f, 1.4f);
            Burst(contact, strong ? 12 : 6, SparkRed, new Color(0.5f, 0f, 0.1f, 1f), 1.5f, 5f, 0.3f, 1.2f);
            HitStop.Request(strong ? 0.08f : 0.045f, 0.04f);
            follow?.Shake(0.14f, strong ? 0.2f : 0.1f);
            StartCoroutine(TintFlash(spriteRenderer, new Color(1f, 0.5f, 0.55f, 1f), 0.14f));
            transform.position += new Vector3(side * (strong ? 0.22f : 0.12f), 0f, 0f);
            // 맞을 때마다 몸이 뒤로 휘청이고, 마지막 일격에는 크게 젖혀진다.
            // 피격 그림이 있으면: 약한 일격은 움찔(1번째 장), 마지막 일격은 크게 젖혀졌다가(2번째) 버틴다(3번째).
            bool hitArt = lunaHitFrames != null && lunaHitFrames.Length >= 3;
            if (hitArt)
            {
                if (strong) PlayLunaOnce(new[] { lunaHitFrames[1], lunaHitFrames[1], lunaHitFrames[2] }, 0.3f, hold: true);
                else PlayLunaOnce(new[] { lunaHitFrames[0] }, 0.12f, hold: false);
            }
            if (flinchRoutine != null) StopCoroutine(flinchRoutine);
            float lean = hitArt ? (strong ? 4f : 2f) : (strong ? 10f : 4f);
            flinchRoutine = StartCoroutine(LunaFlinch(side, lean, strong ? 0.45f : 0.2f));
        }

        // 위쪽이 네크로시아 반대쪽(side)으로 젖혀졌다가 흔들리며 돌아온다. 기준점이 발밑이라 발은 제자리.
        private IEnumerator LunaFlinch(float side, float degrees, float duration)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                float angle = degrees * (1f - k) * Mathf.Cos(k * Mathf.PI * 2.5f);
                transform.rotation = Quaternion.Euler(0f, 0f, -side * angle);
                yield return null;
            }
            transform.rotation = Quaternion.identity;
            flinchRoutine = null;
        }

        // 눈빛 번뜩임: 작은 십자 반짝임이 커졌다 사라진다.
        private void EyeGlint(Vector3 at, Color color)
        {
            var glint = FxUtil.MakeSprite("DuelEyeGlint", FxUtil.SparkleSprite, at, color, FxOrder + 3);
            glint.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(glint.sprite != null ? glint.sprite.texture : null);
            duelObjects.Add(glint.gameObject);
            StartCoroutine(FadeSprite(glint, 0.9f, 0.35f));
            Burst(at, 5, SparkWhite, color, 0.5f, 1.5f, 0.25f, 0f);
        }

        // 실제 시간으로 잠깐 느려졌다가 돌아온다(건너뛰기로 끊겨도 Esc 처리에서 1로 되돌린다).
        private static IEnumerator BulletTime(float scale, float hold)
        {
            if (Time.timeScale <= 0f) yield break;
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(hold);
            for (float t = 0f; t < 0.12f; t += Time.unscaledDeltaTime)
            {
                if (Time.timeScale > 0f) Time.timeScale = Mathf.Lerp(scale, 1f, t / 0.12f);
                yield return null;
            }
            if (Time.timeScale > 0f) Time.timeScale = 1f;
        }

        // 레이저가 태운 바닥: 검붉은 그을음이 잠깐 남아 잔불을 튀기다 사라진다.
        private void Scorch(Vector3 at, float width)
        {
            var mark = FxUtil.MakeSprite("DuelScorch", FxUtil.SoftCircleSprite, at + Vector3.up * 0.03f,
                new Color(0.12f, 0.02f, 0.03f, 0.7f), DarkenOrder - 1);
            mark.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(mark.sprite != null ? mark.sprite.texture : null);
            mark.transform.localScale = new Vector3(width, width * 0.22f, 1f);
            duelObjects.Add(mark.gameObject);
            StartCoroutine(FadeScorch(mark));
        }

        private IEnumerator FadeScorch(SpriteRenderer mark)
        {
            const float life = 2.6f;
            Color start = mark.color;
            float nextEmber = Random.Range(0.1f, 0.4f);
            for (float t = 0f; t < life && mark != null; t += Time.deltaTime)
            {
                float k = t / life;
                mark.color = new Color(start.r, start.g, start.b, start.a * (1f - k * k));
                if (t >= nextEmber && k < 0.7f)
                {
                    nextEmber = t + Random.Range(0.3f, 0.7f);
                    Burst(mark.transform.position, 1, SparkRed, new Color(1f, 0.55f, 0.2f, 1f), 0.2f, 0.8f, 0.6f, -0.8f);
                }
                yield return null;
            }
            if (mark != null) Destroy(mark.gameObject);
        }

        private void SpawnAirSlash(Vector2 center, float angle, float side)
        {
            const string path = "Art/Effects/ASlash";
            float a = side < 0f ? 180f - angle : angle;
            float rad = a * Mathf.Deg2Rad;
            Vector2 at = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * 1.0f;
            var fx = FlipbookSpriteEffect.Create("DuelAirSlash", path, at, 0.035f, loop: false, sortingOrder: FxOrder + 1);
            if (fx == null) return;
            var sr = fx.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            float w = sr != null && sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
            float s = 2.0f / Mathf.Max(0.01f, w);
            fx.transform.localScale = new Vector3(s * side, s, 1f);
            fx.transform.rotation = Quaternion.Euler(0f, 0f, a - 90f);
            duelObjects.Add(fx.gameObject);
        }

        private IEnumerator TintFlash(SpriteRenderer sr, Color tint, float duration)
        {
            if (sr == null) yield break;
            for (float t = 0f; t < duration && sr != null; t += Time.deltaTime)
            {
                sr.color = Color.Lerp(tint, Color.white, t / duration);
                yield return null;
            }
            if (sr != null) sr.color = Color.white;
        }

        // 피격처럼 키에 맞춰 잰 한 장을 붙잡아 둔다(SkillFrameNormalizer.Apply).
        private void HoldPlayerFrame(Sprite frame, float targetHeight, float facing)
        {
            if (playerVisual == null || frame == null) return;
            var walk = player.GetComponent<WalkSpriteAnimator>();
            var jump = player.GetComponent<JumpSpriteAnimator>();
            if (walk != null) walk.enabled = false;
            if (jump != null) jump.enabled = false;
            playerVisual.sprite = frame;
            playerVisual.flipX = facing < 0f;
            SkillFrameNormalizer.Apply(playerVisual.transform, frame, targetHeight);
            posing = true;
        }

        // 공중에 띄워 둔 동안 중력이 끌어내리지 않게 한다.
        private void BeginAir()
        {
            if (playerBody == null || savedGravity >= 0f) return;
            savedGravity = playerBody.gravityScale;
            playerBody.gravityScale = 0f;
            playerBody.linearVelocity = Vector2.zero;
        }

        private void EndAir()
        {
            if (playerBody == null || savedGravity < 0f) return;
            playerBody.gravityScale = savedGravity;
            savedGravity = -1f;
        }
    }
}
