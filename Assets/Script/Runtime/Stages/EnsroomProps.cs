using UnityEngine;
using Aethoria.Fx;

namespace Aethoria.Stages
{
    // 엔스룸 마을 광장 소품에 붙이는 작은 움직임들.

    // 광장 비둘기(8장: 1 서 있기, 2~3 모이 쪼기, 4 두리번, 5~8 날아오르기 — 아래 가운데 기준, 발끝이 그림 맨 아래).
    // 평소에는 제자리에서 모이를 쪼거나 두리번거리다가, 플레이어가 가까이 오면 반대쪽 위로 날아올라 사라진다.
    // 플레이어가 멀어지고 잠시 지나면 원래 자리에 다시 살며시 내려앉는다.
    [RequireComponent(typeof(SpriteRenderer))]
    public class EnsroomPigeon : MonoBehaviour
    {
        public float ScareRadius = 2.2f;
        public float ReturnRadius = 4.5f;
        public float ReturnDelay = 7f;
        public float FlySpeed = 3.2f;

        private static readonly int[] PeckSequence = { 1, 2, 1, 2, 1, 0 };
        private static readonly int[] TakeOffSequence = { 4, 5, 6, 7 };
        private static readonly int[] FlapSequence = { 5, 6, 7, 6 };

        private enum State { Idle, Flying, Away, Landing }

        // 날아오르는 순간(들판 새 떼가 짹짹 소리를 붙인다).
        public event System.Action OnTakeOff;

        private SpriteRenderer spriteRenderer;
        private Sprite[] frames;
        private Transform player;
        private Vector3 home;
        private State state;
        private float timer;
        private int[] sequence;
        private int sequenceIndex;
        private float frameTimer;
        private Vector3 flyDirection;
        private float awayTimer;

        public void Initialize(Sprite[] pigeonFrames, Transform playerTransform)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            frames = pigeonFrames;
            player = playerTransform;
            home = transform.position;
            spriteRenderer.flipX = Random.value < 0.5f;
            Land(instant: true);
        }

        private void Update()
        {
            if (frames == null || frames.Length < 8) return;
            float dt = Time.deltaTime;
            switch (state)
            {
                case State.Idle: TickIdle(dt); break;
                case State.Flying: TickFlying(dt); break;
                case State.Away: TickAway(dt); break;
                case State.Landing: TickLanding(dt); break;
            }
        }

        private float PlayerDistance()
        {
            if (player == null) return float.MaxValue;
            return Mathf.Abs(player.position.x - home.x);
        }

        private void TickIdle(float dt)
        {
            if (PlayerDistance() < ScareRadius)
            {
                TakeOff();
                return;
            }

            if (sequence != null)
            {
                frameTimer -= dt;
                if (frameTimer > 0f) return;
                frameTimer = 0.12f;
                sequenceIndex++;
                if (sequenceIndex >= sequence.Length)
                {
                    sequence = null;
                    spriteRenderer.sprite = frames[0];
                    timer = Random.Range(0.6f, 2.4f);
                    return;
                }
                spriteRenderer.sprite = frames[sequence[sequenceIndex]];
                return;
            }

            timer -= dt;
            if (timer > 0f) return;
            float roll = Random.value;
            if (roll < 0.6f)
            {
                sequence = PeckSequence;
            }
            else if (roll < 0.85f)
            {
                sequence = new[] { 3, 3, 3, 3, 3, 0 }; // 두리번
            }
            else
            {
                spriteRenderer.flipX = !spriteRenderer.flipX; // 몸을 돌린다
                timer = Random.Range(0.8f, 2f);
                return;
            }
            sequenceIndex = 0;
            frameTimer = 0.12f;
            spriteRenderer.sprite = frames[sequence[0]];
        }

        // 여러 마리가 한꺼번에 날아도 날갯짓 소리는 한 번만 나게 한다.
        private static float lastFlapSoundTime = -10f;

        private void TakeOff()
        {
            state = State.Flying;
            if (Time.time - lastFlapSoundTime > 0.35f)
            {
                lastFlapSoundTime = Time.time;
                // 날갯짓 소리 파일이 없으면 코드로 합성한 퍼덕 소리를 낸다.
                if (!Aethoria.Bootstrap.SfxPlayer.TryPlay(Aethoria.Bootstrap.SfxPlayer.PigeonFlap, 0.7f))
                    ProceduralAudio.PlayCue(Cue.Flap, 0.8f);
            }
            OnTakeOff?.Invoke();
            bool fleeRight = player == null || player.position.x < home.x;
            spriteRenderer.flipX = !fleeRight; // 그림은 오른쪽을 본다
            flyDirection = new Vector3(fleeRight ? 1f : -1f, Random.Range(0.75f, 1.1f), 0f).normalized;
            sequence = TakeOffSequence;
            sequenceIndex = 0;
            frameTimer = 0.07f;
            spriteRenderer.sprite = frames[sequence[0]];
            timer = 0f;
        }

        private void TickFlying(float dt)
        {
            timer += dt;
            frameTimer -= dt;
            if (frameTimer <= 0f)
            {
                frameTimer = 0.07f;
                sequenceIndex++;
                if (sequence == TakeOffSequence && sequenceIndex >= sequence.Length)
                {
                    sequence = FlapSequence;
                    sequenceIndex = 0;
                }
                spriteRenderer.sprite = frames[sequence[sequenceIndex % sequence.Length]];
            }

            // 웅크렸다 뛰어오르는 첫 두 장은 거의 제자리, 그다음부터 점점 빨라진다.
            float speed = FlySpeed * Mathf.Clamp01((timer - 0.1f) / 0.4f);
            transform.position += flyDirection * speed * dt;

            float fade = Mathf.Clamp01(1f - (timer - 1.2f) / 0.8f);
            SetAlpha(fade);
            if (fade <= 0f)
            {
                state = State.Away;
                awayTimer = ReturnDelay;
            }
        }

        private void TickAway(float dt)
        {
            awayTimer -= dt;
            if (awayTimer <= 0f && PlayerDistance() > ReturnRadius) Land(instant: false);
        }

        // 원래 자리 조금 위에서 날갯짓하며 내려와 앉는다.
        private void Land(bool instant)
        {
            sequence = null;
            if (instant)
            {
                state = State.Idle;
                transform.position = home;
                spriteRenderer.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
                SetAlpha(1f);
                timer = Random.Range(0.3f, 2.5f);
                return;
            }
            state = State.Landing;
            spriteRenderer.flipX = Random.value < 0.5f;
            transform.position = home + new Vector3(spriteRenderer.flipX ? 1.2f : -1.2f, 1.4f, 0f);
            timer = 0f;
            frameTimer = 0f;
            sequenceIndex = 0;
            SetAlpha(0f);
        }

        private void TickLanding(float dt)
        {
            const float duration = 1.1f;
            timer += dt;
            float t = Mathf.Clamp01(timer / duration);
            var start = home + new Vector3(spriteRenderer.flipX ? 1.2f : -1.2f, 1.4f, 0f);
            float eased = 1f - (1f - t) * (1f - t);
            transform.position = Vector3.Lerp(start, home, eased);
            SetAlpha(Mathf.Clamp01(t * 3f));

            frameTimer -= dt;
            if (frameTimer <= 0f)
            {
                frameTimer = 0.08f;
                sequenceIndex++;
                spriteRenderer.sprite = frames[FlapSequence[sequenceIndex % FlapSequence.Length]];
            }

            if (t >= 1f)
            {
                state = State.Idle;
                spriteRenderer.sprite = frames[4]; // 웅크려 내려앉은 자세 한 장 뒤 서 있기로
                sequence = new[] { 4, 0 };
                sequenceIndex = 0;
                frameTimer = 0.12f;
            }
        }

        private void SetAlpha(float a)
        {
            var c = spriteRenderer.color;
            c.a = a;
            spriteRenderer.color = c;
        }
    }

    // 등나무 꽃잎이 바람에 흩날리며 천천히 떨어진다(그림 없이 코드로 만든 작은 타원 꽃잎).
    // 카메라 화면 안에서만 돌리고, 바닥 아래로 내려가거나 화면 밖으로 밀려나면 화면 위쪽에서 다시 떨어뜨린다.
    public class EnsroomPetals : MonoBehaviour
    {
        public int Count = 26;
        public int FrontCount = 6;         // 이 중 몇 장은 캐릭터 앞으로(조금 크고 흐리게)
        public float FloorY;

        private static Sprite petalSprite;
        private static readonly Color[] Colors =
        {
            new Color(0.80f, 0.66f, 0.98f, 0.9f), // 연보라
            new Color(0.68f, 0.52f, 0.92f, 0.9f), // 등나무 보라
            new Color(1f, 0.97f, 1f, 0.9f),       // 흰 꽃잎
            new Color(0.98f, 0.78f, 0.88f, 0.85f), // 연분홍
        };

        private struct Petal
        {
            public Transform transform;
            public float fallSpeed, swayAmp, swayFreq, phase, spin, wind;
        }

        private Petal[] petals;
        private Camera cam;

        private static Sprite PetalSprite
        {
            get
            {
                if (petalSprite != null) return petalSprite;
                const int w = 24, h = 14;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color[w * h];
                for (int j = 0; j < h; j++)
                {
                    for (int i = 0; i < w; i++)
                    {
                        float x = (i + 0.5f) / w * 2f - 1f, y = (j + 0.5f) / h * 2f - 1f;
                        // 한쪽 끝이 뾰족한 꽃잎 모양: 오른쪽으로 갈수록 폭이 좁아진다.
                        float width = Mathf.Lerp(1f, 0.35f, (x + 1f) * 0.5f);
                        float d = Mathf.Sqrt(x * x + (y / width) * (y / width));
                        float a = Mathf.Clamp01((1f - d) * 3f);
                        float shade = Mathf.Lerp(0.85f, 1f, (y + 1f) * 0.5f);
                        px[j * w + i] = new Color(shade, shade, shade, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                petalSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
                return petalSprite;
            }
        }

        private void Start()
        {
            cam = Camera.main;
            petals = new Petal[Count];
            for (int i = 0; i < Count; i++)
            {
                bool front = i < FrontCount;
                var sr = FxUtil.MakeSprite("Petal", PetalSprite, Vector3.zero, Colors[Random.Range(0, Colors.Length)],
                    front ? 15 : -6, transform);
                float size = front ? Random.Range(1.1f, 1.5f) : Random.Range(0.6f, 1f);
                sr.transform.localScale = new Vector3(size, size, 1f);
                if (front)
                {
                    var c = sr.color;
                    c.a *= 0.7f;
                    sr.color = c;
                }
                petals[i] = new Petal { transform = sr.transform };
                Respawn(ref petals[i], anywhere: true);
            }
        }

        private void Respawn(ref Petal p, bool anywhere)
        {
            if (cam == null) cam = Camera.main;
            Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
            float halfH = cam != null ? cam.orthographicSize : 5f;
            float halfW = cam != null ? halfH * cam.aspect : 9f;
            float x = c.x + Random.Range(-halfW - 1f, halfW);
            float y = anywhere ? Random.Range(FloorY, c.y + halfH) : c.y + halfH + Random.Range(0.2f, 1.5f);
            p.transform.position = new Vector3(x, y, 0f);
            p.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            p.fallSpeed = Random.Range(0.35f, 0.7f);
            p.swayAmp = Random.Range(0.3f, 0.8f);
            p.swayFreq = Random.Range(0.6f, 1.3f);
            p.phase = Random.value * Mathf.PI * 2f;
            p.spin = Random.Range(-120f, 120f);
            p.wind = Random.Range(0.25f, 0.6f); // 바람은 오른쪽으로 살짝
        }

        private void Update()
        {
            if (petals == null) return;
            if (cam == null) cam = Camera.main;
            float dt = Time.deltaTime;
            float t = Time.time;
            Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
            float halfW = cam != null ? cam.orthographicSize * cam.aspect : 9f;
            for (int i = 0; i < petals.Length; i++)
            {
                ref var p = ref petals[i];
                float sway = Mathf.Cos(t * p.swayFreq + p.phase) * p.swayAmp;
                p.transform.position += new Vector3((p.wind + sway) * dt, -p.fallSpeed * dt, 0f);
                p.transform.Rotate(0f, 0f, p.spin * dt);
                // 꽃잎이 뒤집히며 떨어지는 느낌: 가로 폭을 출렁인다.
                var s = p.transform.localScale;
                float baseSize = Mathf.Abs(s.y);
                p.transform.localScale = new Vector3(baseSize * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * p.swayFreq * 1.7f + p.phase))), baseSize, 1f);

                var pos = p.transform.position;
                if (pos.y < FloorY - 0.2f || pos.x > c.x + halfW + 1.5f || pos.x < c.x - halfW - 2.5f)
                    Respawn(ref p, anywhere: false);
            }
        }
    }
}
