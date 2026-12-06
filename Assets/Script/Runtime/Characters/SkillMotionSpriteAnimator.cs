using System;
using System.Collections;
using UnityEngine;

namespace Aethoria.Characters
{
    // 한 번만 재생하는 스킬 모션(A 낫 일섬, S 어둠의 주먹 등)의 공용 재생기.
    // 재생 중에는 WalkSpriteAnimator(걷기/대기 스프라이트)를 잠시 꺼서 서로 스프라이트를 덮어쓰지 않게 하고,
    // 끝나면 다시 켜서 제어권을 돌려준다.
    //  - 장마다 길이를 달리 줄 수 있다(준비는 묵직하게, 타격 순간은 빠르게, 뻗은 자세는 잠깐 멈춘 듯 — 타격감).
    //  - 타격 장(impactFrame)에 들어서는 순간 onImpact를 부른다(판정·이펙트·효과음을 그 순간에 맞춘다).
    //  - recoveryFrom 장부터는 거두는 동작(후딜): 제자리 고정을 풀고, 방향키·점프를 누르면 바로 끊는다.
    //  - ghostOnImpact면 타격 장에서 바로 앞 장의 보랏빛 잔상을 남긴다(휘두른 궤적).
    // 하위 클래스는 Configure에서 그림 폴더와 장 길이 등을 정한다.
    public abstract class SkillMotionSpriteAnimator : MonoBehaviour
    {
        protected string resourcesPath;
        // 장마다 보여 줄 시간(초). 장 수가 다르면 전체 길이를 고르게 나눈다.
        protected float[] frameDurations;
        protected int impactFrame;     // 0부터 센다
        protected int recoveryFrom;    // 0부터 센다
        // 기준 장의 머리 장식~부츠 키(원본 px). 같은 캔버스에 발 위치를 맞춰 잘라 둔 시트 전체에 같은 배율을 건다.
        protected float bodyPixelHeight = 300f;
        protected float bodyTargetHeight = 1.45f;
        protected bool ghostOnImpact;
        // 0보다 크면 장이 바뀔 때 바로 앞 장을 이 시간(초) 동안 위에 겹쳐 옅어지게 해서 자세가 크게 바뀌는 장 사이를 부드럽게 잇는다.
        protected float crossfade;

        protected abstract void Configure();

        private static readonly Color GhostColor = new Color(0.75f, 0.45f, 1f, 0.55f);
        private const float GhostFade = 0.16f;

        private SpriteRenderer spriteRenderer;
        private WalkSpriteAnimator walkAnimator;
        private CharacterMovement2D movement;
        private JumpSpriteAnimator jumpAnimator;
        private Sprite[] frames;
        private Coroutine playRoutine;

        public bool HasFrames => frames != null && frames.Length > 0;

        // 재생 전체 길이(초).
        // from 장이 시작해서 to 장이 시작할 때까지(초). 장 길이를 정해 둔 모션에서만 의미가 있다(아니면 -1).
        public float TimeBetween(int from, int to)
        {
            if (!HasFrames || frameDurations == null || frameDurations.Length != frames.Length) return -1f;
            float sum = 0f;
            for (int i = Mathf.Max(0, from); i < Mathf.Min(to, frameDurations.Length); i++) sum += frameDurations[i];
            return sum;
        }

        public float TotalDuration
        {
            get
            {
                if (!HasFrames) return 0f;
                if (frameDurations == null || frameDurations.Length != frames.Length) return 0.6f;
                float sum = 0f;
                foreach (float d in frameDurations) sum += d;
                return sum;
            }
        }

        // 거두는 동작 전까지의 길이(이동이 막히는 시간).
        private float LockedDuration
        {
            get
            {
                if (frameDurations == null || frameDurations.Length != frames.Length) return TotalDuration;
                float sum = 0f;
                for (int i = 0; i < Mathf.Min(recoveryFrom, frameDurations.Length); i++) sum += frameDurations[i];
                return sum;
            }
        }

        private void Awake()
        {
            Configure();
            walkAnimator = GetComponent<WalkSpriteAnimator>();
            jumpAnimator = GetComponent<JumpSpriteAnimator>();
            movement = GetComponent<CharacterMovement2D>();

            var visual = transform.Find("Visual");
            spriteRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : GetComponent<SpriteRenderer>();

            frames = Resources.LoadAll<Sprite>(resourcesPath);
            if (frames != null && frames.Length > 0)
            {
                Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            }
        }

        // onImpact: 타격 장에 들어서는 순간 한 번 부른다(그림이 없으면 바로 부른다).
        public void Play(Vector2 facingDirection, Action onImpact = null)
        {
            if (!HasFrames)
            {
                onImpact?.Invoke();
                return;
            }
            // 공격 모션이 걸음째 미끄러져 보이지 않게 휘두르는 동안(거두기 전까지) 제자리에 세운다.
            GetComponent<CharacterMovement2D>()?.RootFor(LockedDuration);
            if (playRoutine != null) StopCoroutine(playRoutine);
            playRoutine = StartCoroutine(PlayRoutine(facingDirection, onImpact));
        }

        private IEnumerator PlayRoutine(Vector2 facingDirection, Action onImpact)
        {
            if (walkAnimator != null) walkAnimator.enabled = false;
            if (jumpAnimator != null) jumpAnimator.enabled = false; // 공중에서도 점프 스프라이트가 덮어쓰지 않게
            spriteRenderer.flipX = facingDirection.x < 0f;

            bool custom = frameDurations != null && frameDurations.Length == frames.Length;
            int impact = custom ? Mathf.Clamp(impactFrame, 0, frames.Length - 1) : frames.Length / 3;
            bool impacted = false;
            for (int i = 0; i < frames.Length; i++)
            {
                if (crossfade > 0f && i > 0) SpawnCrossfade(frames[i - 1], Mathf.Min(crossfade, (custom ? frameDurations[i] : 0.6f / frames.Length) * 0.8f));
                spriteRenderer.sprite = frames[i];
                SkillFrameNormalizer.ApplyBody(spriteRenderer.transform, frames[i], bodyPixelHeight, bodyTargetHeight);
                if (i == impact && !impacted)
                {
                    impacted = true;
                    if (ghostOnImpact && i > 0) SpawnGhost(frames[i - 1]);
                    onImpact?.Invoke();
                }
                float wait = custom ? frameDurations[i] : 0.6f / frames.Length;
                if (custom && i >= recoveryFrom && movement != null)
                {
                    // 거두는 동작: 방향키나 점프로 바로 끊는다.
                    for (float t = 0f; t < wait; t += Time.deltaTime)
                    {
                        if (movement.IsMoving || !movement.IsGrounded)
                        {
                            EndPlayback();
                            yield break;
                        }
                        yield return null;
                    }
                }
                else
                {
                    yield return new WaitForSeconds(wait);
                }
                // 그새 다른 동작(스킬/피격 등)이 스프라이트를 가져갔으면 조용히 물러난다. 걷기/점프
                // 애니메이터 복구와 스케일 초기화는 마지막에 가져간 쪽이 끝날 때 한다(여기서 하면
                // 그쪽 재생 도중에 걷기 스프라이트가 덮어써서 이상하게 캔슬된 것처럼 보였다).
                if (spriteRenderer.sprite != frames[i])
                {
                    playRoutine = null;
                    yield break;
                }
            }

            EndPlayback();
        }

        private void EndPlayback()
        {
            SkillFrameNormalizer.Reset(spriteRenderer.transform);
            if (walkAnimator != null) walkAnimator.enabled = true;
            if (jumpAnimator != null) jumpAnimator.enabled = true;
            playRoutine = null;
        }

        // 바로 앞 자세를 보랏빛 반투명으로 잠깐 남겼다가 지운다(휘두른 궤적).
        // 앞 장을 같은 자리·크기로 위에 겹쳐 두고 빠르게 옅어지게 한다(장 사이 섞기). 캐릭터를 따라다니게 Visual의 부모에 붙인다.
        private void SpawnCrossfade(Sprite sprite, float duration)
        {
            if (duration <= 0.005f) return;
            var t = spriteRenderer.transform;
            var go = new GameObject("SkillMotionCrossfade");
            go.transform.SetParent(t.parent, false);
            go.transform.localPosition = t.localPosition;
            go.transform.localRotation = t.localRotation;
            go.transform.localScale = t.localScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = spriteRenderer.flipX;
            sr.sortingLayerID = spriteRenderer.sortingLayerID;
            sr.sortingOrder = spriteRenderer.sortingOrder + 1;
            sr.sharedMaterial = spriteRenderer.sharedMaterial;
            sr.color = new Color(1f, 1f, 1f, 0.7f);
            go.AddComponent<GhostFader>().Init(sr, duration);
        }

        private void SpawnGhost(Sprite sprite)
        {
            var go = new GameObject("SkillMotionGhost");
            go.transform.SetPositionAndRotation(spriteRenderer.transform.position, spriteRenderer.transform.rotation);
            go.transform.localScale = spriteRenderer.transform.lossyScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = spriteRenderer.flipX;
            sr.sortingLayerID = spriteRenderer.sortingLayerID;
            sr.sortingOrder = spriteRenderer.sortingOrder - 1;
            sr.sharedMaterial = Aethoria.Fx.FxUtil.MaterialFor(sr.sprite != null ? sr.sprite.texture : null);
            sr.color = GhostColor;
            go.AddComponent<GhostFader>().Init(sr, GhostFade);
        }

        private class GhostFader : MonoBehaviour
        {
            private SpriteRenderer sr;
            private float duration, t;
            private Color start;

            public void Init(SpriteRenderer renderer, float time)
            {
                sr = renderer;
                duration = time;
                start = renderer.color;
            }

            private void Update()
            {
                t += Time.unscaledDeltaTime; // 히트스톱 중에도 사라지게
                if (sr != null) sr.color = new Color(start.r, start.g, start.b, start.a * (1f - t / duration));
                if (t >= duration) Destroy(gameObject);
            }
        }
    }
}
