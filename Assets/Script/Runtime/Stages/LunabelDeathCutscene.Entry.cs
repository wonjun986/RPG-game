using System.Collections;
using UnityEngine;
using Aethoria.Bootstrap;
using Aethoria.Characters;
using Aethoria.Fx;

namespace Aethoria.Stages
{
    // 결착 진입(2026-12-04). 2페이즈 체력이 1이 되는 그 타격에서 곧바로 순간이동하지 않고, 한 박자를 둔다:
    //   1) 슬로모션: 맞는 순간 시간이 거의 멈추고(EntrySlowScale) 붉은 불꽃·고리가 터진다. 음악도 잠깐 잦아든다.
    //      그동안 보스 체력바의 "1"이 붉게 깜빡이다 사라진다(BossHealthUI.BlinkOutAndHide).
    //   2) 휘청: 시간이 돌아오며 루나벨이 뒤로 밀려 휘청인다.
    //   3) 웃음: 고개를 숙인 채 어깨를 들썩이며 웃는다("후후... 하하하..."). 그 뒤 원래 결착(붉은 번쩍임 → 마주 서기)으로.
    // 휘청+웃음 전용 그림(Art/Monsters/FinalBoss/Phase2/Stagger)이 있으면 그걸 쓰고, 없으면 2페이즈 대기 그림을 흔들어 대신한다.
    public partial class LunabelDeathCutscene
    {
        public const string StaggerPath = "Art/Monsters/FinalBoss/Phase2/Stagger";
        private const float EntrySlowScale = 0.12f;
        private const float EntrySlowHold = 0.45f;    // 실제 시간
        private const float EntrySlowRelease = 0.3f;  // 실제 시간
        private const int StaggerSplit = 3;           // 전용 그림 앞 몇 장이 휘청, 나머지가 웃음(반복)
        private bool entryFromLastHit;
        private Sprite[] staggerFrames;

        private IEnumerator FinaleEntry()
        {
            if (staggerFrames == null) staggerFrames = LoadSorted(StaggerPath);
            var cam = Camera.main;
            if (follow == null && cam != null) follow = cam.GetComponent<CameraFollow>();
            float groundY = GameBootstrap.CurrentMapBounds.yMin;

            // 1) 슬로모션 속 마지막 일격.
            Vector3 chest = transform.position + Vector3.up * 1.5f;
            Burst(chest, 30, SparkWhite, SparkRed, 2f, 9f, 0.5f, 0.8f);
            Burst(chest, 14, SparkRed, new Color(0.5f, 0f, 0.1f, 1f), 1f, 5f, 0.6f, 0.5f);
            Ring(chest, 3.6f, new Color(1f, 0.35f, 0.4f, 0.9f));
            SfxPlayer.TryPlay(SfxPlayer.StoryImpact, 0.55f);
            follow?.Punch(0.05f, 0.35f);
            StartCoroutine(RealtimeTint(spriteRenderer, new Color(1f, 0.4f, 0.45f, 1f), EntrySlowHold + EntrySlowRelease));
            BgmPlayer.FadeTo(0.3f, 0.25f);
            yield return new WaitForSecondsRealtime(EntrySlowHold);

            for (float t = 0f; t < EntrySlowRelease; t += Time.unscaledDeltaTime)
            {
                if (Time.timeScale > 0f) Time.timeScale = Mathf.Lerp(EntrySlowScale, 1f, t / EntrySlowRelease);
                yield return null;
            }
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            BgmPlayer.FadeTo(1f, 0.8f);

            // 2) 휘청: 네크로시아 반대쪽으로 밀려나며 흔들린다.
            float away = player != null && player.transform.position.x > transform.position.x ? -1f : 1f;
            FaceLuna(-away);
            bool art = staggerFrames.Length > StaggerSplit;
            if (art) PlayLunaOnce(Slice(staggerFrames, 0, StaggerSplit), 0.35f, hold: true);
            else
            {
                StopLunaAnim();
                if (lunaIdleFrames.Length > 0) spriteRenderer.sprite = lunaIdleFrames[0];
            }
            Vector3 basePos = transform.position;
            const float staggerTime = 0.35f;
            for (float t = 0f; t < staggerTime; t += Time.deltaTime)
            {
                float k = t / staggerTime;
                float push = 0.5f * (1f - (1f - k) * (1f - k));
                float wobble = Mathf.Sin(t * 55f) * 0.05f * (1f - k);
                transform.position = basePos + new Vector3(away * push + wobble, 0f, 0f);
                yield return null;
            }
            Dust(new Vector3(transform.position.x, groundY, 0f), away);
            yield return new WaitForSeconds(0.2f);

            // 3) 웃음: 어깨를 들썩이며 짧게 웃는다(대화창은 저절로 넘어간다).
            if (art) PlayLunaLoop(LaughPingPong(), 0.8f);
            dialogueUI?.ShowLunabel("후후... 하하하...");
            Vector3 laughPos = transform.position;
            const float laughTime = 1.3f;
            for (float t = 0f; t < laughTime; t += Time.deltaTime)
            {
                // 그림이 없으면 대기 그림을 위아래로 잘게 들썩여 웃음을 흉내 낸다.
                float bob = art ? 0f : Mathf.Abs(Mathf.Sin(t * 16f)) * 0.04f * (t < 1f ? 1f : (laughTime - t) / 0.3f);
                transform.position = laughPos + new Vector3(0f, bob, 0f);
                if (Random.value < 0.08f)
                    Burst(transform.position + new Vector3(0f, 1.2f, 0f), 2, SparkRed, new Color(0.5f, 0f, 0.1f, 1f), 0.3f, 1f, 0.6f, -1f);
                yield return null;
            }
            transform.position = laughPos;
            dialogueUI?.Hide();
            if (art) StopLunaAnim();
            if (lunaIdleFrames.Length > 0) spriteRenderer.sprite = lunaIdleFrames[0];
        }

        // 웃음 구간(4~8번째 장)은 끝 장에서 첫 장으로 넘어갈 때 후광이 크게 튀어서, 4→8→5로 오가며 반복한다.
        private Sprite[] LaughPingPong()
        {
            var list = new System.Collections.Generic.List<Sprite>();
            for (int i = StaggerSplit; i < staggerFrames.Length; i++) list.Add(staggerFrames[i]);
            for (int i = staggerFrames.Length - 2; i > StaggerSplit; i--) list.Add(staggerFrames[i]);
            return list.ToArray();
        }

        // 슬로모션 중에도 실제 시간으로 붉게 번쩍였다가 돌아온다.
        private static IEnumerator RealtimeTint(SpriteRenderer sr, Color tint, float duration)
        {
            for (float t = 0f; t < duration && sr != null; t += Time.unscaledDeltaTime)
            {
                sr.color = Color.Lerp(tint, Color.white, t / duration);
                yield return null;
            }
            if (sr != null) sr.color = Color.white;
        }
    }
}
