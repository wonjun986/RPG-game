using UnityEngine;

namespace Aethoria.Stages
{
    // 마을 NPC(노아, 엘리)의 대기 모션: 숨쉬기 그림(Breath, 첫 장에서 허리 위만 조금씩 들어 올린 5장)을 1→5→1로 오가며
    // 숨을 쉬고, 숨을 다 내쉰 순간에 가끔 눈 깜빡임/윙크(Idle 시트 전체)를 한 번 넣는다. 깜빡임 시트는 숨을 내쉰 자세라
    // 한 바퀴가 끝날 때만 넣어야 몸이 튀지 않는다. 숨쉬기 그림이 없으면 첫 장으로 서 있다가 가끔 깜빡이기만 한다.
    // 습관 동작(Habit 8장)은 HabitInterval마다 숨을 다 내쉰 순간에 한 번, 인사(Greet 8장)는 플레이어가 다가와
    // RequestGreet()를 부르면 곧바로 한 번 재생한다. 두 모션 모두 1·8번이 숨쉬기 1번 자세라 끝나면 숨쉬기로 돌아간다.
    // 새 모션 그림은 숨쉬기 그림과 그린 시점이 달라 실루엣이 조금 다르므로, 모션에 들어가고 나올 때만
    // 직전 그림을 자식 렌더러에 잠깐 겹쳐 흐리게 사라지게(크로스페이드) 해서 튀는 느낌을 줄인다.
    public class NpcIdleAnimation
    {
        // 숨 한 번: 들이쉬며 1→5장, 꼭대기에서 잠깐 머물고, 내쉬며 5→1장, 바닥에서 잠깐 쉰다.
        private static readonly int[] PingPongBreath = { 0, 1, 2, 3, 4, 4, 3, 2, 1, 0 };
        // 5장(첫 장에서 만든 들숨 단계)이 아닌 숨쉬기 — 처음부터 루프로 그린 시트(릴리 8장) — 는 1→N을 그대로 돈다.
        private readonly int[] BreathSequence;

        private readonly SpriteRenderer renderer;
        private readonly Sprite[] blinkFrames;
        private readonly Sprite[] breathFrames;
        private readonly Sprite[] habitFrames;
        private readonly Sprite[] greetFrames;
        // 모션 장별 시간 배율: 처음·끝은 조금 빠르게, 가운데(동작의 정점)는 조금 오래 보여 준다.
        private static readonly float[] MotionTiming = { 0.8f, 1f, 1f, 1.35f, 1.35f, 1.35f, 1f, 0.8f };

        public float BreathPeriod = 3.2f;   // 한 번 들이쉬고 내쉬는 데 걸리는 시간(초)
        public float BlinkFrameTime = 0.12f; // 깜빡임 한 장 시간
        public float BlinkInterval = 4f;     // 깜빡임 사이 평균 간격(초). 매번 0.7~1.4배로 흔든다
        public float MotionFrameTime = 0.14f; // 습관/인사 한 장 기본 시간
        public float HabitInterval = 13f;     // 습관 동작 사이 평균 간격(초). 매번 0.8~1.5배로 흔든다
        public float GreetCooldown = 20f;     // 인사를 한 뒤 이 시간 안에는 다시 다가와도 인사하지 않는다
        public float CrossfadeTime = 0.16f;   // 숨쉬기 <-> 모션 전환 때 겹쳐 흐리는 시간

        private bool blinking;
        private int index;
        private float timer;
        private float blinkTimer;
        private Sprite[] motion;      // 지금 재생 중인 습관/인사 프레임(없으면 null)
        private float habitTimer;
        private float greetReadyTime;
        private SpriteRenderer fadeRenderer;
        private float fadeTimer;

        public NpcIdleAnimation(SpriteRenderer renderer, string blinkPath, string breathPath, string habitPath = null, string greetPath = null)
        {
            this.renderer = renderer;
            blinkFrames = LoadSorted(blinkPath);
            breathFrames = LoadSorted(breathPath);
            habitFrames = LoadSorted(habitPath);
            greetFrames = LoadSorted(greetPath);
            if (breathFrames.Length == 5 || breathFrames.Length == 0) BreathSequence = PingPongBreath;
            else
            {
                BreathSequence = new int[breathFrames.Length];
                for (int i = 0; i < BreathSequence.Length; i++) BreathSequence[i] = i;
            }
            blinkTimer = BlinkInterval * Random.Range(0.4f, 1f); // 여러 NPC가 같은 순간에 깜빡이지 않게
            habitTimer = HabitInterval * Random.Range(0.4f, 1f);   // 여러 NPC가 같은 순간에 습관 동작을 하지 않게
            if (breathFrames.Length > 0) renderer.sprite = breathFrames[0];
            else if (blinkFrames.Length > 0) renderer.sprite = blinkFrames[0];
        }

        private static Sprite[] LoadSorted(string path)
        {
            if (string.IsNullOrEmpty(path)) return new Sprite[0];
            var frames = Resources.LoadAll<Sprite>(path) ?? new Sprite[0];
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        // 플레이어가 대화 범위에 들어왔을 때 부른다. 인사 그림이 있고 쿨타임이 지났으면 곧바로 인사한다.
        public void RequestGreet()
        {
            if (greetFrames.Length == 0 || motion != null || Time.time < greetReadyTime) return;
            greetReadyTime = Time.time + GreetCooldown;
            StartMotion(greetFrames);
            Aethoria.Bootstrap.SfxPlayer.TryPlay(Aethoria.Bootstrap.SfxPlayer.NpcGreet, 0.6f);
        }

        public void Tick(float deltaTime)
        {
            TickCrossfade(deltaTime);
            if (motion != null)
            {
                TickMotion(deltaTime);
                return;
            }
            if (blinkFrames.Length == 0 && breathFrames.Length == 0) return;
            blinkTimer -= deltaTime;
            habitTimer -= deltaTime;
            timer += deltaTime;

            if (blinking)
            {
                if (timer < BlinkFrameTime) return;
                timer -= BlinkFrameTime;
                index++;
                if (index < blinkFrames.Length)
                {
                    renderer.sprite = blinkFrames[index];
                    return;
                }
                // 깜빡임이 끝나면 숨을 다 내쉰 자리에서 다시 숨쉬기를 이어 간다.
                blinking = false;
                index = 0;
                blinkTimer = BlinkInterval * Random.Range(0.7f, 1.4f);
                ShowBreathFrame();
                return;
            }

            if (breathFrames.Length == 0)
            {
                if (blinkTimer <= 0f) StartBlink();
                return;
            }

            float step = BreathPeriod / BreathSequence.Length;
            if (timer < step) return;
            timer -= step;
            index = (index + 1) % BreathSequence.Length;
            if (index == 0 && habitTimer <= 0f && habitFrames.Length > 0)
            {
                StartMotion(habitFrames);
                return;
            }
            if (index == 0 && blinkTimer <= 0f && blinkFrames.Length > 0)
            {
                StartBlink();
                return;
            }
            ShowBreathFrame();
        }

        private void StartMotion(Sprite[] frames)
        {
            BeginCrossfade();
            motion = frames;
            blinking = false;
            timer = 0f;
            index = 0;
            renderer.sprite = motion[0];
        }

        private void TickMotion(float deltaTime)
        {
            timer += deltaTime;
            float frameTime = MotionFrameTime * MotionTiming[Mathf.Min(index, MotionTiming.Length - 1)];
            if (timer < frameTime) return;
            timer -= frameTime;
            index++;
            if (index < motion.Length)
            {
                renderer.sprite = motion[index];
                return;
            }
            // 모션이 끝나면 숨을 다 내쉰 자리(숨쉬기 1번)에서 숨쉬기를 다시 시작한다.
            if (motion == habitFrames) habitTimer = HabitInterval * Random.Range(0.8f, 1.5f);
            blinkTimer = Mathf.Max(blinkTimer, BlinkInterval * 0.5f); // 끝나자마자 깜빡이지 않게
            motion = null;
            timer = 0f;
            index = 0;
            BeginCrossfade();
            ShowBreathFrame();
        }

        // 지금 보이는 그림을 자식 렌더러에 복사해 위에 겹쳐 두고, CrossfadeTime 동안 투명하게 만든다.
        private void BeginCrossfade()
        {
            if (CrossfadeTime <= 0f || renderer.sprite == null) return;
            if (fadeRenderer == null)
            {
                var go = new GameObject("NpcCrossfade");
                go.transform.SetParent(renderer.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, -0.001f);
                fadeRenderer = go.AddComponent<SpriteRenderer>();
            }
            fadeRenderer.sortingLayerID = renderer.sortingLayerID;
            fadeRenderer.sortingOrder = renderer.sortingOrder;
            fadeRenderer.sharedMaterial = renderer.sharedMaterial;
            fadeRenderer.flipX = renderer.flipX;
            fadeRenderer.sprite = renderer.sprite;
            fadeRenderer.color = renderer.color;
            fadeRenderer.enabled = true;
            fadeTimer = CrossfadeTime;
        }

        private void TickCrossfade(float deltaTime)
        {
            if (fadeRenderer == null || !fadeRenderer.enabled) return;
            fadeTimer -= deltaTime;
            if (fadeTimer <= 0f)
            {
                fadeRenderer.enabled = false;
                return;
            }
            var c = renderer.color;
            c.a *= fadeTimer / CrossfadeTime;
            fadeRenderer.color = c;
        }

        private void StartBlink()
        {
            blinking = true;
            timer = 0f;
            index = 0;
            renderer.sprite = blinkFrames[0];
        }

        private void ShowBreathFrame()
        {
            if (breathFrames.Length == 0)
            {
                if (blinkFrames.Length > 0) renderer.sprite = blinkFrames[0];
                return;
            }
            renderer.sprite = breathFrames[Mathf.Min(BreathSequence[index], breathFrames.Length - 1)];
        }
    }
}
