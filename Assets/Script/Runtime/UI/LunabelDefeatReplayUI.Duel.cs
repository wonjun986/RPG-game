using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Aethoria.Bootstrap;
using Aethoria.Fx;
using Aethoria.Monsters;
using Aethoria.Stages;

namespace Aethoria.UI
{
    // EXTRAS "루나벨 처치 장면" 다시보기의 결착 부분(2026-12-05). 게임의 LunabelDeathCutscene(Duel/Opening)을 화면 위 UI로 줄여 재현한다:
    //   마주 서기 대사 → 레이저(눈빛 번뜩임 → 대시 회피, 조준이 쫓다 놓치며 바닥을 태움) → 연속 점프 공격 → "건방지구나!" 반격 → 착지
    //   → 낫 합 두 번 → 칼날 맞대기 → 결착 대사 → 대치(눈 컷) → 붉은 일섬 → 붉은 암전 → 패배 첫 장.
    // 거리·높이는 게임의 유닛 값에 PixelsPerUnit을 곱해 쓰고, 모든 시간은 실제 시간이다. Esc를 누르면 남은 부분을 모두 건너뛴다.
    public partial class LunabelDefeatReplayUI
    {
        private const float U = PixelsPerUnit;
        private const float HalfGap = 2.5f * U;
        private const float FarHalfGap = 3.5f * U;
        private const float MeetHalf = 0.55f * U;
        private const float SparkY = 1.05f * U;
        private const float ScytheScale = 0.8f;
        private static readonly Color SparkWhite = new Color(1f, 0.96f, 0.85f, 1f);
        private static readonly Color SparkRed = new Color(1f, 0.25f, 0.3f, 1f);
        private static readonly Color SparkViolet = new Color(0.75f, 0.45f, 1f, 1f);
        private static readonly Color DeathRed = new Color(251f / 255f, 1f / 255f, 1f / 255f);

        private Image duelDarken;
        private RectTransform fxLayer;
        private bool necroPosing;
        private Coroutine lunaAnim;
        private Coroutine lunaMove;
        private Coroutine lunaFlinch;

        private Sprite[] lunaIdleFrames = System.Array.Empty<Sprite>();
        private Sprite[] lunaWindupFrames = System.Array.Empty<Sprite>();
        private Sprite[] lunaSwingFrames = System.Array.Empty<Sprite>();
        private Sprite[] lunaLaserWindup = System.Array.Empty<Sprite>();
        private Sprite[] lunaLaserFire = System.Array.Empty<Sprite>();
        private readonly HashSet<Sprite> scytheSprites = new HashSet<Sprite>();
        private Sprite[] necroAttack = System.Array.Empty<Sprite>();
        private Sprite[] necroJumpAttack = System.Array.Empty<Sprite>();
        private Sprite[] necroJump = System.Array.Empty<Sprite>();
        private Sprite[] necroHit = System.Array.Empty<Sprite>();
        private Sprite[] necroDash = System.Array.Empty<Sprite>();
        private Sprite[] necroIai = System.Array.Empty<Sprite>();
        private Sprite[] eyeCut = System.Array.Empty<Sprite>();
        private Sprite[] lunaHit = System.Array.Empty<Sprite>();
        private Sprite[] necroLand = System.Array.Empty<Sprite>();
        private Sprite[] lunaEyeCut = System.Array.Empty<Sprite>();

        private bool CanReplayDuel => lunaIdleFrames.Length > 0 && lunaSwingFrames.Length > 1 && lunaWindupFrames.Length > 0
            && necroAttack.Length > 3 && necroIai.Length >= 8;

        private void LoadDuelFrames()
        {
            lunaIdleFrames = LoadSorted(FinalBossAI.PhaseTwoIdlePath);
            var sweep = LoadSorted(FinalBossAI.ScytheSweepPath);
            int half = sweep.Length / 2;
            lunaWindupFrames = Slice(sweep, 0, half);
            lunaSwingFrames = Slice(sweep, half, sweep.Length - half);
            foreach (var s in sweep) if (s != null) scytheSprites.Add(s);
            var attack = LoadSorted(FinalBossAI.PhaseTwoAttackPath);
            if (attack.Length >= 8)
            {
                lunaLaserWindup = Slice(attack, 0, 4);
                lunaLaserFire = Slice(attack, 4, 2);
            }
            necroAttack = LoadSorted("Art/Necrosia/Attack");
            necroJumpAttack = LoadSorted("Art/Necrosia/JumpAttack");
            necroJump = LoadSorted("Art/Necrosia/Jump");
            necroHit = LoadSorted("Art/Necrosia/Hit");
            necroDash = LoadSorted("Art/Necrosia/Dash");
            necroIai = LoadSorted("Art/Necrosia/IaiSlash");
            eyeCut = LoadSorted("Art/Necrosia/EyeCutIn");
            lunaHit = LoadSorted("Art/Monsters/FinalBoss/Phase2/Hit");
            necroLand = LoadSorted("Art/Necrosia/Landing");
            lunaEyeCut = LoadSorted("Art/Effects/LunabelDuelEyeCutIn");
        }

        private static Sprite[] Slice(Sprite[] frames, int start, int count)
        {
            count = Mathf.Clamp(count, 0, Mathf.Max(0, frames.Length - start));
            var result = new Sprite[count];
            System.Array.Copy(frames, start, result, 0, count);
            return result;
        }

        private static Image MakeLayerImage(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Stretch(rect);
            var image = go.GetComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = false;
            return image;
        }

        private void BuildSkipHint(RectTransform parent)
        {
            var go = new GameObject("SkipHint", typeof(RectTransform), typeof(Text));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-28f, -20f);
            rect.sizeDelta = new Vector2(400f, 40f);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 22;
            text.alignment = TextAnchor.UpperRight;
            text.color = new Color(0.85f, 0.75f, 0.8f, 0.55f);
            text.text = "[Esc] 건너뛰기";
            text.raycastTarget = false;
        }

        private void ResetStage()
        {
            StopLuna();
            if (lunaMove != null) StopCoroutine(lunaMove);
            if (lunaFlinch != null) StopCoroutine(lunaFlinch);
            lunaMove = lunaFlinch = null;
            ClearDuelFx();
            necroPosing = false;
            necrosia.color = Color.white;
            necrosia.rectTransform.anchoredPosition = new Vector2(-CharacterGap, 0f);
            necrosia.rectTransform.localScale = Vector3.one;
            lunabel.rectTransform.anchoredPosition = new Vector2(CharacterGap, 0f);
            lunabel.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            lunabel.rectTransform.localEulerAngles = Vector3.zero;
            if (duelDarken != null) duelDarken.color = Color.clear;
            if (necrosiaFrames.Length > 0) SetFrame(necrosia, necrosiaFrames[0], NecrosiaIdleHeight);
        }

        private void ClearDuelFx()
        {
            if (fxLayer == null) return;
            for (int i = fxLayer.childCount - 1; i >= 0; i--) Destroy(fxLayer.GetChild(i).gameObject);
        }

        // ---- 자리·그림 ----

        private float NecroX => necrosia.rectTransform.anchoredPosition.x;
        private float LunaX => lunabel.rectTransform.anchoredPosition.x;
        private void SetNecro(float x, float y = 0f) => necrosia.rectTransform.anchoredPosition = new Vector2(x, y);
        private void SetLunaX(float x) => lunabel.rectTransform.anchoredPosition = new Vector2(x, 0f);
        private void FaceNecro(float dir) => necrosia.rectTransform.localScale = new Vector3(dir, 1f, 1f);

        private void SetLuna(Sprite sprite)
        {
            if (sprite == null) return;
            SetFrame(lunabel, sprite);
            if (scytheSprites.Contains(sprite)) lunabel.rectTransform.sizeDelta *= ScytheScale;
        }

        // 게임의 SkillFrameNormalizer처럼 몸 키(bodyPx 원본 px → bodyUnits)에 맞춰 그림 전체 크기를 정한다.
        private void NecroPose(Sprite sprite, float bodyPx, float bodyUnits)
        {
            if (sprite == null) return;
            necroPosing = true;
            SetFrame(necrosia, sprite, sprite.rect.height * bodyUnits / bodyPx);
        }

        private void NecroFull(Sprite sprite, float height)
        {
            if (sprite == null) return;
            necroPosing = true;
            SetFrame(necrosia, sprite, height);
        }

        private void NecroIai(int index) => NecroPose(necroIai[index], 292f, 1.45f);
        private bool HasLand => necroLand.Length >= 4;
        private void NecroLand(int index) => NecroPose(necroLand[index], 516f, 1.45f);

        private void NecroRelease()
        {
            necroPosing = false;
            if (necrosiaFrames.Length > 0) SetFrame(necrosia, necrosiaFrames[0], NecrosiaIdleHeight);
        }

        private void StopLuna()
        {
            if (lunaAnim != null) StopCoroutine(lunaAnim);
            lunaAnim = null;
        }

        private void LoopLuna(Sprite[] frames, float cycle)
        {
            StopLuna();
            if (frames.Length > 0) lunaAnim = StartCoroutine(LunaLoopRoutine(frames, cycle));
        }

        private void PlayLuna(Sprite[] frames, float duration, bool hold)
        {
            StopLuna();
            if (frames.Length > 0) lunaAnim = StartCoroutine(LunaOnceRoutine(frames, duration, hold));
        }

        private IEnumerator LunaLoopRoutine(Sprite[] frames, float cycle)
        {
            float step = cycle / frames.Length;
            for (int i = 0; ; i = (i + 1) % frames.Length)
            {
                SetLuna(frames[i]);
                yield return new WaitForSecondsRealtime(step);
            }
        }

        private IEnumerator LunaOnceRoutine(Sprite[] frames, float duration, bool hold)
        {
            float step = duration / frames.Length;
            for (int i = 0; i < frames.Length; i++)
            {
                SetLuna(frames[i]);
                yield return new WaitForSecondsRealtime(step);
            }
            lunaAnim = null;
            if (!hold) LoopLuna(lunaIdleFrames, 0.7f);
        }

        private void MoveLuna(float from, float to, float duration, bool easeOut)
        {
            if (lunaMove != null) StopCoroutine(lunaMove);
            lunaMove = StartCoroutine(Tween(duration, k => SetLunaX(Mathf.Lerp(from, to, easeOut ? 1f - (1f - k) * (1f - k) : k))));
        }

        // 실제 시간으로 duration 동안 step(0~1)을 부른다. Esc를 누르면 그만둔다.
        private IEnumerator Tween(float duration, System.Action<float> step)
        {
            for (float t = 0f; t < duration && !skipped; t += Time.unscaledDeltaTime)
            {
                step(t / duration);
                if (SkipPressed()) skipped = true;
                yield return null;
            }
            if (!skipped) step(1f);
        }

        private IEnumerator ShowDuelLines(LunabelDeathCutscene.Line[] lines)
        {
            foreach (var line in lines)
            {
                if (skipped) break;
                if (line.IsNecrosia) dialogue.ShowNecrosia(line.Text + PlayerNextHint);
                else dialogue.ShowLunabel(line.Text + LunabelNextHint);
                yield return null;
                while (!skipped && !AdvancePressed())
                {
                    skipped = SkipPressed();
                    yield return null;
                }
            }
            dialogue.Hide();
        }

        // ---- 효과 ----

        private Image MakeFx(string name, Sprite sprite, Vector2 at, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(fxLayer, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, GroundAnchorY);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // from에서 to로 뻗은 막대(레이저·예고선·베기 선).
        private Image MakeBar(string name, Vector2 from, Vector2 to, float thickness, Color color)
        {
            var image = MakeFx(name, null, from, Vector2.zero, color);
            PlaceBar(image, from, to, thickness);
            return image;
        }

        private static void PlaceBar(Image bar, Vector2 from, Vector2 to, float thickness)
        {
            var rect = bar.rectTransform;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = from;
            Vector2 d = to - from;
            rect.sizeDelta = new Vector2(d.magnitude, thickness);
            rect.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        private IEnumerator FadeFx(Image image, float duration, float grow)
        {
            if (image == null) yield break;
            Color start = image.color;
            Vector2 size = image.rectTransform.sizeDelta;
            for (float t = 0f; t < duration && image != null; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                image.color = new Color(start.r, start.g, start.b, start.a * (1f - k));
                image.rectTransform.sizeDelta = size * (1f + grow * k);
                yield return null;
            }
            if (image != null) Destroy(image.gameObject);
        }

        private void Flash(Vector2 at, float size, Color color, float duration = 0.15f)
        {
            var image = MakeFx("Flash", FxUtil.SoftCircleSprite, at, Vector2.one * size, color);
            StartCoroutine(FadeFx(image, duration, 0.8f));
        }

        private void Sparks(Vector2 at, int count, Color a, Color b, float speed, float gravity = 1400f)
        {
            StartCoroutine(SparksRoutine(at, count, a, b, speed, gravity));
        }

        private IEnumerator SparksRoutine(Vector2 at, int count, Color a, Color b, float speed, float gravity)
        {
            var parts = new Image[count];
            var velocity = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                velocity[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(speed * 0.35f, speed);
                parts[i] = MakeFx("Spark", FxUtil.SparkleSprite, at, Vector2.one * Random.Range(14f, 30f), Color.Lerp(a, b, Random.value));
            }
            const float life = 0.35f;
            for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
            {
                float dt = Time.unscaledDeltaTime;
                for (int i = 0; i < count; i++)
                {
                    if (parts[i] == null) continue;
                    velocity[i] += Vector2.down * gravity * dt;
                    velocity[i] *= 1f - 2f * dt;
                    parts[i].rectTransform.anchoredPosition += velocity[i] * dt;
                    var c = parts[i].color;
                    parts[i].color = new Color(c.r, c.g, c.b, 1f - t / life);
                }
                yield return null;
            }
            foreach (var p in parts) if (p != null) Destroy(p.gameObject);
        }

        private void Afterimage(Image source, Color color)
        {
            if (source == null || source.sprite == null) return;
            var ghost = MakeFx("Afterimage", source.sprite, source.rectTransform.anchoredPosition, source.rectTransform.sizeDelta, color);
            ghost.rectTransform.pivot = source.rectTransform.pivot;
            ghost.rectTransform.localScale = source.rectTransform.localScale;
            ghost.rectTransform.localEulerAngles = source.rectTransform.localEulerAngles;
            StartCoroutine(FadeFx(ghost, 0.2f, 0f));
        }

        private IEnumerator Tint(Image image, Color tint, float duration)
        {
            for (float t = 0f; t < duration && image != null; t += Time.unscaledDeltaTime)
            {
                image.color = Color.Lerp(tint, Color.white, t / duration);
                yield return null;
            }
            if (image != null) image.color = Color.white;
        }

        private void Shake(float duration, float magnitude) => StartCoroutine(ShakeRoutine(duration, magnitude));

        private IEnumerator ShakeRoutine(float duration, float magnitude)
        {
            var rect = (RectTransform)root.transform;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                Vector2 o = Random.insideUnitCircle * magnitude * (1f - t / duration);
                rect.offsetMin = o;
                rect.offsetMax = o;
                yield return null;
            }
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void Flinch(float degrees, float duration)
        {
            if (lunaFlinch != null) StopCoroutine(lunaFlinch);
            lunaFlinch = StartCoroutine(Tween(duration, k =>
                lunabel.rectTransform.localEulerAngles = new Vector3(0f, 0f, -degrees * (1f - k) * Mathf.Cos(k * Mathf.PI * 2.5f))));
        }

        private IEnumerator Darken(Color color, float duration)
        {
            Color from = duelDarken.color;
            yield return Tween(duration, k => duelDarken.color = Color.Lerp(from, color, k));
        }

        // ---- 결착 ----

        private IEnumerator ReplayDuel()
        {
            SetNecro(-HalfGap);
            SetLunaX(HalfGap);
            FaceNecro(1f);
            LoopLuna(lunaIdleFrames, 0.7f);
            yield return ShowDuelLines(LunabelDeathCutscene.DuelLines);
            if (!skipped) yield return Laser();
            if (!skipped) yield return JumpAssault();
            if (!skipped) yield return Wait(0.3f);
            if (!skipped) yield return Clash(1, 0.17f);
            if (!skipped) yield return Wait(0.4f);
            if (!skipped) yield return Clash(3, 0.12f);
            if (!skipped) yield return Wait(0.25f);
            if (!skipped) yield return BladeLock();
            if (!skipped) yield return ShowDuelLines(LunabelDeathCutscene.ResolveLines);
            if (!skipped) yield return Standoff();
            if (!skipped) yield return RedFlash();

            // 건너뛰었으면 결착 효과를 걷고 패배 첫 장으로.
            StopLuna();
            if (skipped)
            {
                ClearDuelFx();
                duelDarken.color = Color.clear;
                necrosia.color = lunabel.color = Color.white;
                lunabel.rectTransform.localEulerAngles = Vector3.zero;
                NecroRelease();
                if (defeatFrames.Length > 0) SetLuna(defeatFrames[0]);
            }
        }

        private IEnumerator Laser()
        {
            if (lunaLaserFire.Length == 0) yield break;
            float lunaX = LunaX;
            float necroFrom = NecroX;
            PlayLuna(lunaLaserWindup, 0.35f, hold: true);
            SfxPlayer.TryPlay(SfxPlayer.LunabelLaserCharge, 0.8f);
            StartCoroutine(Darken(new Color(0f, 0f, 0f, 0.3f), 0.5f));
            Vector2 origin = new Vector2(lunaX - 0.75f * U, 2.56f * U);
            Vector2 aim = new Vector2(necroFrom, 0.55f * U);
            Vector2 direction = (aim - origin).normalized;
            var warning = MakeBar("Warning", origin, GroundHit(origin, direction), 8f, new Color(1f, 0.25f, 0.3f, 0.4f));
            var orb = MakeFx("Charge", FxUtil.SoftCircleSprite, new Vector2(lunaX - 0.17f * U, 2.6f * U), Vector2.one * 20f, new Color(1f, 0.2f, 0.25f, 0.9f));
            bool glinted = false;
            yield return Tween(1f, k =>
            {
                bool locked = k > 0.7f;
                float blink = 0.5f + 0.5f * Mathf.Sin(k * (locked ? 40f : 18f));
                warning.color = new Color(1f, 0.25f, 0.3f, (locked ? 0.55f : 0.3f) + 0.25f * blink);
                orb.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(20f, 80f, k);
                if (!glinted && k > 0.72f)
                {
                    glinted = true;
                    Glint(new Vector2(NecroX + 0.12f * U, 1.28f * U), SparkViolet);
                }
            });
            Destroy(warning.gameObject);
            Destroy(orb.gameObject);
            if (skipped) yield break;

            // 대시로 빠져나가고, 쏘는 순간 시간이 잠깐 느려진 듯 천천히 미끄러진다.
            float dodgeTo = lunaX - 1.35f * U;
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaDash, 0.9f);
            if (necroDash.Length > 0) NecroFull(necroDash[Mathf.Min(2, necroDash.Length - 1)], 1.5f);
            StartCoroutine(Tween(0.4f, k =>
            {
                SetNecro(Mathf.Lerp(necroFrom, dodgeTo, 1f - (1f - k) * (1f - k)));
                if (Random.value < 0.5f) Afterimage(necrosia, new Color(0.7f, 0.45f, 1f, 0.4f));
            }));
            yield return Wait(0.05f);
            LoopLuna(lunaLaserFire, 0.12f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelLaserFire, 0.9f);
            Shake(0.55f, 6f);
            var glow = MakeBar("BeamGlow", origin, origin, 56f, new Color(1f, 0.1f, 0.2f, 0.45f));
            var beam = MakeBar("Beam", origin, origin, 22f, new Color(1f, 0.55f, 0.6f, 1f));
            Vector2 aimDirection = direction;
            float nextScorch = 0f, elapsed = 0f;
            yield return Tween(0.6f, k =>
            {
                elapsed = k * 0.6f;
                if (elapsed < 0.2f)
                {
                    Vector2 chase = (new Vector2(NecroX, 0.55f * U) - origin).normalized;
                    direction = Vector2.Lerp(aimDirection, chase, Mathf.SmoothStep(0f, 0.45f, elapsed / 0.2f)).normalized;
                }
                Vector2 end = GroundHit(origin, direction);
                float wobble = 1f + 0.12f * Mathf.Sin(elapsed * 60f);
                PlaceBar(glow, origin, end, 56f * wobble);
                PlaceBar(beam, origin, end, 22f * wobble);
                if (elapsed >= nextScorch)
                {
                    nextScorch = elapsed + 0.05f;
                    var mark = MakeFx("Scorch", FxUtil.SoftCircleSprite, new Vector2(end.x, 4f), new Vector2(110f, 24f), new Color(0.12f, 0.02f, 0.03f, 0.75f));
                    mark.transform.SetAsFirstSibling();
                    StartCoroutine(FadeFx(mark, 2.6f, 0f));
                    Sparks(new Vector2(end.x, 10f), 3, SparkRed, new Color(1f, 0.55f, 0.2f, 1f), 400f);
                }
            });
            StartCoroutine(FadeFx(glow, 0.2f, 0f));
            StartCoroutine(FadeFx(beam, 0.2f, 0f));
            StartCoroutine(Darken(Color.clear, 0.4f));
            SetNecro(dodgeTo);
            NecroRelease();
            LoopLuna(lunaIdleFrames, 0.7f);
        }

        // origin에서 direction으로 뻗어 땅(y=0)이나 화면 끝에 닿는 곳.
        private Vector2 GroundHit(Vector2 origin, Vector2 direction)
        {
            float length = 14f * U;
            if (direction.y < -0.01f) length = Mathf.Min(length, origin.y / -direction.y);
            return origin + direction * length;
        }

        private void Glint(Vector2 at, Color color)
        {
            var glint = MakeFx("Glint", FxUtil.SparkleSprite, at, Vector2.one * 60f, color);
            StartCoroutine(FadeFx(glint, 0.35f, 1.2f));
            Sparks(at, 5, SparkWhite, color, 200f, 0f);
            ProceduralAudio.PlayCue(Cue.Ready, 0.8f);
        }

        private IEnumerator JumpAssault()
        {
            if (necroJumpAttack.Length < 7) yield break;
            float lunaX = LunaX;
            float startX = NecroX;
            if (necroJump.Length >= 2)
            {
                NecroFull(necroJump[0], 1.5f);
                yield return Wait(0.07f);
                NecroFull(necroJump[1], 1.5f);
                yield return Wait(0.04f);
            }
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaJump, 0.8f);
            yield return AirSpin(new Vector2(startX, 0f), new Vector2(lunaX - 1.0f * U, 1.25f * U), new Vector2(lunaX - 1.05f * U, 1.0f * U), false);
            if (skipped) yield break;
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaDoubleJump, 0.8f);
            Vector2 here = necrosia.rectTransform.anchoredPosition;
            Flash(here + Vector2.up * 10f, 120f, new Color(0.75f, 0.5f, 1f, 0.7f), 0.3f);
            yield return AirSpin(here, new Vector2(lunaX - 0.85f * U, 2.0f * U), new Vector2(lunaX - 0.9f * U, 1.75f * U), true);
            if (skipped) yield break;

            // 반격: (몸을 바로 세우며 비웃고) 눈빛 + "건방지구나!" → 낫을 젖혔다가 쳐 낸다.
            if (lunaHit.Length >= 4)
            {
                StopLuna();
                SetLuna(lunaHit[3]);
            }
            Glint(new Vector2(LunaX + 0.1f * U, 2.6f * U), SparkRed);
            dialogue.ShowLunabel("건방지구나!");
            if (lunaHit.Length >= 4) yield return Wait(0.3f);
            PlayLuna(lunaWindupFrames, 0.42f, hold: true);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing, 0.9f);
            Vector2 hang = necrosia.rectTransform.anchoredPosition;
            yield return Tween(0.42f, k => SetNecro(hang.x, hang.y + 0.15f * U * k));
            if (skipped) yield break;
            PlayLuna(lunaSwingFrames, 0.22f, hold: true);
            Vector2 hitAt = necrosia.rectTransform.anchoredPosition + Vector2.up * 0.75f * U;
            Flash(hitAt, 260f, new Color(1f, 0.95f, 0.9f, 0.95f));
            Sparks(hitAt, 26, SparkWhite, SparkRed, 900f);
            Shake(0.2f, 10f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, 0.8f);
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaHurt, 0.7f);
            if (necroHit.Length > 0) NecroFull(necroHit[Mathf.Min(1, necroHit.Length - 1)], 1.8f);
            StartCoroutine(Tint(necrosia, new Color(1f, 0.45f, 0.5f, 1f), 0.25f));

            Vector2 from = necrosia.rectTransform.anchoredPosition;
            yield return Tween(0.45f, k =>
            {
                float x = Mathf.Lerp(from.x, -HalfGap, 1f - (1f - k) * (1f - k));
                float y = Mathf.Lerp(from.y, 0f, k) + Mathf.Sin(k * Mathf.PI) * 0.6f * U;
                SetNecro(x, Mathf.Max(0f, y));
                if (HasLand && k > 0.6f && necrosia.sprite != necroLand[0]) NecroLand(0);
                if (Random.value < 0.5f) Afterimage(necrosia, new Color(0.7f, 0.45f, 1f, 0.35f));
            });
            if (skipped) yield break;
            // 착지: 한쪽 무릎을 꿇고 낫을 박은 채 미끄러지다 일어선다(그림이 없으면 웅크린 발도 자세).
            SetNecro(-HalfGap);
            if (HasLand) NecroLand(1); else NecroIai(0);
            Shake(0.2f, 8f);
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaJump, 0.4f);
            float nextSpark = 0f;
            yield return Tween(0.25f, k =>
            {
                SetNecro(-HalfGap - 0.45f * U * (1f - (1f - k) * (1f - k)));
                if (HasLand && k > 0.5f && necrosia.sprite == necroLand[1]) NecroLand(2);
                if (HasLand && k >= nextSpark)
                {
                    nextSpark = k + 0.3f;
                    Sparks(new Vector2(NecroX + 0.3f * U, 6f), 5, SparkWhite, SparkViolet, 500f);
                }
            });
            if (HasLand)
            {
                yield return Wait(0.15f);
                NecroLand(3);
            }
            yield return Wait(0.2f);
            dialogue.Hide();
            NecroRelease();
            LoopLuna(lunaIdleFrames, 0.7f);
            MoveLuna(LunaX, HalfGap, 0.35f, true);
            yield return Wait(0.4f);
        }

        private IEnumerator AirSpin(Vector2 from, Vector2 apex, Vector2 end, bool finalStrong)
        {
            int frames = necroJumpAttack.Length;
            const float frameTime = 0.055f;
            int[] hitFrames = { 2, 4, 6 };
            int hitIndex = 0, shown = -1;
            yield return Tween(frames * frameTime, k =>
            {
                Vector2 p = k < 0.4f
                    ? Vector2.Lerp(from, apex, 1f - (1f - k / 0.4f) * (1f - k / 0.4f))
                    : Vector2.Lerp(apex, end, (k - 0.4f) / 0.6f);
                SetNecro(p.x, p.y);
                int index = Mathf.Min(frames - 1, Mathf.FloorToInt(k * frames));
                if (index == shown) return;
                shown = index;
                NecroPose(necroJumpAttack[index], 346f, 1.76f);
                if (hitIndex < hitFrames.Length && index >= hitFrames[hitIndex])
                {
                    bool strong = finalStrong && hitIndex == hitFrames.Length - 1;
                    hitIndex++;
                    Vector2 c = p + Vector2.up * 0.75f * U;
                    Vector2 contact = new Vector2(Mathf.Lerp(c.x, LunaX, 0.55f), c.y);
                    Flash(contact, strong ? 220f : 150f, new Color(1f, 0.85f, 1f, 0.9f));
                    Sparks(contact, strong ? 22 : 12, SparkWhite, SparkViolet, strong ? 900f : 650f);
                    SfxPlayer.TryPlay(SfxPlayer.NecrosiaZAttack, 0.7f);
                    Shake(0.14f, strong ? 9f : 5f);
                    StartCoroutine(Tint(lunabel, new Color(1f, 0.5f, 0.55f, 1f), 0.14f));
                    SetLunaX(LunaX + (strong ? 0.22f : 0.12f) * U);
                    bool hitArt = lunaHit.Length >= 3;
                    if (hitArt)
                    {
                        if (strong) PlayLuna(new[] { lunaHit[1], lunaHit[1], lunaHit[2] }, 0.3f, hold: true);
                        else PlayLuna(new[] { lunaHit[0] }, 0.12f, hold: false);
                    }
                    Flinch(hitArt ? (strong ? 4f : 2f) : (strong ? 10f : 4f), strong ? 0.45f : 0.2f);
                }
            });
        }

        private IEnumerator Clash(int hits, float dashTime)
        {
            float lunaFrom = LunaX, necroFrom = NecroX;
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaDash, 0.8f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing, 0.7f);
            if (necroDash.Length > 0) NecroFull(necroDash[Mathf.Min(2, necroDash.Length - 1)], 1.5f);
            PlayLuna(lunaWindupFrames, dashTime, hold: true);
            MoveLuna(lunaFrom, MeetHalf, dashTime, false);
            yield return Tween(dashTime, k =>
            {
                SetNecro(Mathf.Lerp(necroFrom, -MeetHalf, k));
                Afterimage(necrosia, new Color(0.7f, 0.45f, 1f, 0.35f));
            });
            float[] heights = { 0f, 0.35f * U, -0.25f * U };
            float[] drift = { 0f, -0.3f * U, 0.22f * U };
            for (int h = 0; h < hits && !skipped; h++)
            {
                float contact = hits > 1 ? drift[h % drift.Length] : 0f;
                if (hits > 1 && h > 0)
                {
                    float nFrom = NecroX;
                    MoveLuna(LunaX, contact + MeetHalf, 0.07f, true);
                    yield return Tween(0.07f, k => SetNecro(Mathf.Lerp(nFrom, contact - MeetHalf, k)));
                }
                NecroPose(necroAttack[Mathf.Min(3, necroAttack.Length - 1)], 364f, 1.5f);
                bool upswing = h % 2 == 1;
                PlayLuna(upswing ? lunaWindupFrames : lunaSwingFrames, upswing ? 0.12f : 0.2f, hold: true);
                bool strong = h == hits - 1;
                Vector2 at = new Vector2(contact, SparkY + heights[h % heights.Length]);
                Flash(at, strong ? 260f : 180f, new Color(1f, 0.95f, 0.9f, 0.95f));
                Sparks(at, strong ? 30 : 20, SparkWhite, new Color(1f, 0.75f, 0.35f, 1f), strong ? 1000f : 750f);
                Shake(0.18f, strong ? 10f : 6f);
                SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, strong ? 0.8f : 0.55f);
                SfxPlayer.TryPlay(SfxPlayer.NecrosiaZAttack, 0.6f);
                if (hits > 1)
                {
                    Afterimage(necrosia, new Color(0.7f, 0.45f, 1f, 0.35f));
                    Afterimage(lunabel, new Color(1f, 0.35f, 0.4f, 0.35f));
                }
                yield return Wait(strong ? 0.12f : 0.1f);
            }
            LoopLuna(lunaIdleFrames, 0.7f);
            NecroRelease();
            float n = NecroX;
            MoveLuna(LunaX, HalfGap, 0.3f, true);
            yield return Tween(0.3f, k => SetNecro(Mathf.Lerp(n, -HalfGap, 1f - (1f - k) * (1f - k))));
        }

        private IEnumerator BladeLock()
        {
            float lunaFrom = LunaX, necroFrom = NecroX;
            SfxPlayer.TryPlay(SfxPlayer.NecrosiaDash, 0.8f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing, 0.8f);
            PlayLuna(lunaWindupFrames, 0.1f, hold: true);
            MoveLuna(lunaFrom, MeetHalf, 0.1f, false);
            yield return Tween(0.1f, k => SetNecro(Mathf.Lerp(necroFrom, -MeetHalf, k)));
            if (skipped) yield break;
            Flash(new Vector2(0f, SparkY), 260f, new Color(1f, 0.95f, 0.9f, 0.95f));
            Sparks(new Vector2(0f, SparkY), 30, SparkWhite, SparkRed, 1000f);
            StopLuna();
            SetLuna(lunaSwingFrames[1]);
            NecroPose(necroAttack[3], 364f, 1.5f);
            StartCoroutine(Darken(new Color(0f, 0f, 0f, 0.25f), 0.2f));
            bool split = lunaEyeCut.Length >= 4 && eyeCut.Length >= 4;
            float lockTime = split ? 1.6f : 1.2f;
            if (split) StartCoroutine(SplitEyeCutIn(lockTime));
            float nextSpark = 0f, nextGrind = 0f, elapsed = 0f;
            yield return Tween(lockTime, k =>
            {
                elapsed = k * lockTime;
                float push = (Mathf.Sin(elapsed * 13f) * 0.06f + Mathf.Sin(elapsed * 5.3f) * 0.08f - 0.18f * k) * U;
                SetNecro(push - MeetHalf);
                SetLunaX(push + MeetHalf);
                Vector2 o = Random.insideUnitCircle * 4f;
                ((RectTransform)root.transform).offsetMin = ((RectTransform)root.transform).offsetMax = o;
                if (elapsed >= nextSpark)
                {
                    nextSpark = elapsed + 0.07f;
                    Sparks(new Vector2(push, SparkY + Random.Range(-0.12f, 0.12f) * U), 6, SparkWhite, Random.value < 0.5f ? SparkRed : SparkViolet, 700f);
                }
                if (elapsed >= nextGrind)
                {
                    nextGrind = elapsed + 0.13f;
                    SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, 0.16f + 0.08f * k);
                }
            });
            ((RectTransform)root.transform).offsetMin = ((RectTransform)root.transform).offsetMax = Vector2.zero;
            if (skipped) yield break;
            float meet = LunaX - MeetHalf;
            Flash(new Vector2(meet, SparkY), 420f, new Color(1f, 0.9f, 0.85f, 0.9f), 0.3f);
            Sparks(new Vector2(meet, SparkY), 34, SparkWhite, SparkRed, 1100f);
            Sparks(new Vector2(meet, 6f), 12, new Color(0.22f, 0.16f, 0.17f, 1f), new Color(0.1f, 0.06f, 0.07f, 1f), 600f, 2200f);
            Shake(0.35f, 16f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheImpact, 0.9f);
            NecroRelease();
            LoopLuna(lunaIdleFrames, 0.7f);
            StartCoroutine(Darken(Color.clear, 0.3f));
            float n = NecroX;
            MoveLuna(LunaX, FarHalfGap, 0.45f, true);
            yield return Tween(0.45f, k => SetNecro(Mathf.Lerp(n, -FarHalfGap, 1f - (1f - k) * (1f - k))));
            yield return Wait(0.1f);
        }

        private IEnumerator Standoff()
        {
            StartCoroutine(Darken(new Color(0f, 0f, 0f, 0.6f), 0.8f));
            PlayLuna(lunaWindupFrames, 0.5f, hold: true);
            NecroIai(0);
            ProceduralAudio.PlayCue(Cue.Gust, 0.9f);
            for (float t = 0f; t < 1.3f && !skipped; t += 0.16f)
            {
                Sparks(new Vector2(LunaX, 0.6f * U), 4, SparkRed, new Color(0.6f, 0f, 0.1f, 1f), 160f, -500f);
                Sparks(new Vector2(NecroX, 0.6f * U), 3, SparkViolet, new Color(0.35f, 0.1f, 0.6f, 1f), 130f, -450f);
                yield return Wait(0.16f);
            }
            if (!skipped && eyeCut.Length > 0) yield return EyeCutIn();
            yield return Wait(0.15f);
        }

        // 칼날 맞대기의 나눈 컷: 위 띠 루나벨의 눈(오른쪽에서), 아래 띠 네크로시아의 눈(왼쪽에서).
        private IEnumerator SplitEyeCutIn(float total)
        {
            const float bandHeight = 190f, gap = 8f, slide = 0.14f;
            float width = ((RectTransform)root.transform).rect.width * 1.1f;
            var top = MakeEyeBand("LunaEyeBand", lunaEyeCut[0], bandHeight, gap, true, width, out var topEye);
            var bottom = MakeEyeBand("NecroEyeBand", eyeCut[0], bandHeight, gap, false, width, out var bottomEye);
            yield return Tween(slide, k =>
            {
                float e = 1f - Mathf.Pow(1f - k, 3f);
                top.anchoredPosition = new Vector2(width * (1f - e), gap);
                bottom.anchoredPosition = new Vector2(-width * (1f - e), -gap);
            });
            float[] at = { 0f, 0.28f, 0.42f, total - slide - 0.45f };
            int shown = 0;
            yield return Tween(total - slide, k =>
            {
                float t = k * (total - slide);
                int index = 0;
                for (int i = 0; i < at.Length; i++) if (t >= at[i]) index = i;
                if (index != shown)
                {
                    shown = index;
                    topEye.sprite = lunaEyeCut[index];
                    bottomEye.sprite = eyeCut[index];
                    if (index == 3) SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.45f);
                }
                if (shown == 3)
                {
                    topEye.rectTransform.anchoredPosition = new Vector2(Random.Range(-4f, 4f), Random.Range(-2f, 2f));
                    bottomEye.rectTransform.anchoredPosition = new Vector2(Random.Range(-4f, 4f), Random.Range(-2f, 2f));
                }
            });
            if (top != null) Destroy(top.gameObject);
            if (bottom != null) Destroy(bottom.gameObject);
        }

        private RectTransform MakeEyeBand(string name, Sprite first, float height, float gap, bool upper, float width, out Image eyeImage)
        {
            var band = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            var rect = (RectTransform)band.transform;
            rect.SetParent(fxLayer, false);
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0.5f, upper ? 0f : 1f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(upper ? width : -width, upper ? gap : -gap);
            band.GetComponent<Image>().color = Color.black;
            var eye = new GameObject("Eye", typeof(RectTransform), typeof(Image));
            var eyeRect = (RectTransform)eye.transform;
            eyeRect.SetParent(rect, false);
            eyeRect.sizeDelta = new Vector2(width, width * first.rect.height / Mathf.Max(1f, first.rect.width));
            eyeRect.pivot = new Vector2(0.5f, upper ? 0.68f : 0.5f);
            eyeRect.anchoredPosition = Vector2.zero;
            eyeImage = eye.GetComponent<Image>();
            eyeImage.sprite = first;
            return rect;
        }

        private IEnumerator EyeCutIn()
        {
            var go = new GameObject("EyeBand", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            var band = (RectTransform)go.transform;
            band.SetParent(fxLayer, false);
            band.anchorMin = new Vector2(0f, 0.5f);
            band.anchorMax = new Vector2(1f, 0.5f);
            band.sizeDelta = Vector2.zero;
            go.GetComponent<Image>().color = Color.black;
            var eyeGO = new GameObject("Eye", typeof(RectTransform), typeof(Image));
            var eyeRect = (RectTransform)eyeGO.transform;
            eyeRect.SetParent(band, false);
            var eye = eyeGO.GetComponent<Image>();
            eye.sprite = eyeCut[0];
            float width = ((RectTransform)root.transform).rect.width * 1.12f;
            float height = width * eyeCut[0].rect.height / Mathf.Max(1f, eyeCut[0].rect.width);
            eyeRect.sizeDelta = new Vector2(width, height);
            yield return Tween(0.12f, k => band.sizeDelta = new Vector2(0f, height * Mathf.SmoothStep(0f, 1f, k)));
            float[] holds = { 0.35f, 0.12f, 0.16f, 0.5f };
            for (int i = 0; i < eyeCut.Length && !skipped; i++)
            {
                eye.sprite = eyeCut[i];
                if (i == eyeCut.Length - 1)
                {
                    SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.5f);
                    Shake(0.3f, 6f);
                }
                yield return Wait(holds[Mathf.Min(i, holds.Length - 1)]);
            }
            yield return Tween(0.08f, k => band.sizeDelta = new Vector2(0f, height * (1f - k)));
            Destroy(go);
        }

        private IEnumerator RedFlash()
        {
            float lunaFrom = LunaX, necroFrom = NecroX;
            float lunaCharge = necroFrom + 1.4f * U;
            SfxPlayer.TryPlay(SfxPlayer.LunabelScytheSwing, 1f);
            PlayLuna(lunaSwingFrames, 0.3f, hold: true);
            MoveLuna(lunaFrom, lunaCharge, 0.22f, false);
            NecroIai(1);
            yield return Wait(0.08f);
            NecroIai(2);
            yield return Wait(0.07f);
            if (skipped) yield break;

            float lunaX = Mathf.Lerp(lunaFrom, lunaCharge, 0.7f);
            if (lunaMove != null) StopCoroutine(lunaMove);
            SetLunaX(lunaX);
            StopLuna();
            SetLuna(lunaSwingFrames[1]);
            float passX = lunaX + 2.6f * U;
            var white = MakeLayerImage(fxLayer, "WhiteFlash");
            white.color = Color.white;
            SfxPlayer.Play(SfxPlayer.SkillA);
            SetNecro(passX);
            FaceNecro(1f);
            duelDarken.color = new Color(0f, 0f, 0f, 0.75f);
            Vector2 a = new Vector2(necroFrom - 0.3f * U, SparkY), b = new Vector2(passX + 0.6f * U, SparkY);
            var lineGlow = MakeBar("SlashGlow", a, b, 40f, new Color(1f, 0.12f, 0.18f, 0.7f));
            var line = MakeBar("Slash", a, b, 10f, Color.white);
            NecroIai(3);
            Shake(0.15f, 14f);
            yield return Wait(0.06f);
            yield return Tween(0.18f, k => white.color = new Color(1f, 1f, 1f, 1f - k));
            Destroy(white.gameObject);
            if (skipped) yield break;

            float[] settle = { 0.12f, 0.22f, 0.3f };
            for (int i = 4; i <= 6 && !skipped; i++)
            {
                NecroIai(i);
                yield return Wait(settle[i - 4]);
            }
            NecroIai(7);
            // 낫을 털어 핏방울을 뿌린다.
            Sparks(new Vector2(passX + 0.55f * U, 0.95f * U), 14, new Color(0.85f, 0.06f, 0.12f, 1f), new Color(0.45f, 0f, 0.06f, 1f), 500f, 1800f);
            yield return Wait(0.35f);
            if (skipped) yield break;

            // 붉은 암전: 화면이 새빨개지고 둘은 검은 실루엣, 베기 선만 하얗게 남는다.
            duelDarken.color = DeathRed;
            necrosia.color = lunabel.color = Color.black;
            lineGlow.color = new Color(1f, 1f, 1f, 0.5f);
            yield return Wait(0.4f);

            // 선이 터지며 베인다.
            duelDarken.color = new Color(0f, 0f, 0f, 0.75f);
            necrosia.color = Color.white;
            StartCoroutine(Tween(0.6f, k =>
            {
                if (line == null || lineGlow == null) return;
                PlaceBar(line, a, b, 10f + 30f * k);
                PlaceBar(lineGlow, a, b, 40f + 120f * k);
                line.color = new Color(1f, 1f, 1f, 1f - k);
                lineGlow.color = new Color(1f, 0.12f, 0.18f, 0.7f * (1f - k));
            }));
            for (int i = 0; i < 3; i++)
                Sparks(new Vector2(lunaX + Random.Range(-0.6f, 0.6f) * U, SparkY), 18, new Color(1f, 0.12f, 0.18f, 1f), new Color(0.45f, 0f, 0.08f, 1f), 900f);
            SfxPlayer.TryPlay(SfxPlayer.LunabelDefeat);
            Shake(0.3f, 12f);
            if (defeatFrames.Length > 0) SetLuna(defeatFrames[0]);
            yield return Tween(0.5f, k => lunabel.color = Color.Lerp(new Color(1f, 0.4f, 0.4f, 1f), Color.white, k));
            lunabel.color = Color.white;
            StartCoroutine(Darken(Color.clear, 1.2f));
            yield return Wait(0.7f);
            if (line != null) Destroy(line.gameObject);
            if (lineGlow != null) Destroy(lineGlow.gameObject);
            // 천천히 돌아본다.
            NecroRelease();
            FaceNecro(-1f);
        }
    }
}
