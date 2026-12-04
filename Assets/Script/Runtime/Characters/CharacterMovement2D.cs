using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Bootstrap;

namespace Aethoria.Characters
{
    // 좌우 이동 + 위쪽 방향키로 점프하는 옛날 플래시 액션 게임 스타일 조작.
    // 단방향 발판(PlatformEffector2D) 위에서 아래 방향키를 누르면 그 발판을 뚫고 아래로 내려온다.
    [RequireComponent(typeof(Rigidbody2D))]
    public class CharacterMovement2D : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 4f;
        // 점프 최고 높이는 초기 속도의 제곱에 비례해서(h = v² / 2g), 높이를 2배로 하려면
        // 속도는 root(2)배(약 1.414배)를 곱해야 한다. 기존 8 -> 8*root(2) ≈ 11.3.
        [SerializeField] private float jumpForce = 11.3f;
        [SerializeField] private float gravityScale = 4f;
        // 땅을 딛지 않은 채로 추가로 쓸 수 있는 공중 점프 횟수. 1이면 2단 점프.
        [SerializeField] private int maxAirJumps = 1;
        // 아래로 내려올 때 밟고 있던 발판과의 충돌을 끄는 시간. 몸이 발판 두께를 다 빠져나갈 만큼만 끈다.
        [SerializeField] private float dropThroughDuration = 0.35f;
        // 최대 낙하 속도(칸/초). 높은 방(바람의 탑·대회랑) 꼭대기에서 바닥까지 뛰어내리면 속도가 30을 넘어
        // 한 물리 프레임에 바닥 벽(두께 0.5) 너머로 빠져나가 맵 밖으로 떨어졌다. 연속 충돌 검사와 함께 막는다.
        [SerializeField] private float maxFallSpeed = 22f;

        private Rigidbody2D body;
        private Collider2D bodyCollider;
        private readonly Collider2D[] groundCheckResults = new Collider2D[8];
        private float horizontalInput;
        private bool jumpRequested;
        // 점프 여유(2026-12-05): 발판 끝에서 떨어진 직후 CoyoteTime 안에 누른 점프는 땅에서 뛴 것으로 쳐 주고(2단 점프를 쓰지 않는다),
        // 착지 직전 JumpBufferTime 안에 미리 누른 점프는 기억해 뒀다가 땅에 닿는 순간 뛴다(공중 점프를 다 쓴 경우).
        private const float CoyoteTime = 0.1f;
        private const float JumpBufferTime = 0.12f;
        private float lastGroundedTime = -10f;
        private float jumpPressedTime = -10f;
        private bool jumpedSinceGrounded;
        private bool dropRequested;
        private readonly HashSet<Collider2D> droppingThrough = new HashSet<Collider2D>();
        private bool isGrounded;
        private bool inputLocked;
        // 계단 경사로(OneWayRamp) 위에 발을 붙여 둔 상태. 아래 방향키로 내려오면 잠깐 경사로를 무시한다.
        private bool onRamp;
        private float rampIgnoreUntil = -1f;
        private const float RampSnapAbove = 0.12f;  // 내려가는 계단에서 한 걸음 사이에 뜨는 높이보다 넉넉히
        private const float RampSnapBelow = 0.35f;  // 올라가는 계단에서 한 걸음 사이에 파묻히는 깊이보다 넉넉히
        private int airJumpsUsed;

        public Vector2 FacingDirection { get; private set; } = Vector2.right;
        public bool IsMoving => Mathf.Abs(horizontalInput) > 0.01f;
        public bool IsGrounded => isGrounded;
        // 연출(보스 등장/처치, 튜토리얼 독백 등) 중에는 따로 잠근다. 스킬(대시/W 등)이 끝나며 SetInputLocked(false)를
        // 불러도 연출 잠금은 풀리지 않아서, 대사를 넘기는 [Z]가 기본 공격으로 나가지 않는다.
        // 연출이 끝나는 그 프레임에 누른 [Z]도 공격으로 이어지지 않게 그 프레임까지는 잠긴 것으로 친다.
        private bool cutsceneLocked;
        private int cutsceneUnlockFrame = -1;
        public bool IsCutsceneLocked => cutsceneLocked;
        public bool IsInputLocked => inputLocked || cutsceneLocked || Time.frameCount == cutsceneUnlockFrame;
        public float VerticalVelocity => body.linearVelocity.y;        public float JumpForce => jumpForce;
        // 보스 패턴이 플레이어를 한쪽으로 끌어당길 때 걷기 속도에 더해지는 가로 속도(루나벨 2페이즈 개막의 흡입).
        // 대시/넉백처럼 물리 이동을 직접 쥐는 동안(inputLocked)에는 더해지지 않아서, 대시로는 끌림을 뿌리칠 수 있다.
        public float ExternalPullX { get; set; }
        // 공격하며 앞으로 파고드는 속도(기본 공격 연속기가 잠깐 켠다). 제자리에 묶여 있어도 더해지고, 벽에는 막힌다.
        public float LungeX { get; set; }

        // 공중 점프(2단 점프 이상)를 쓸 때만 발생한다. 첫 점프(땅에서 뛰는 점프)는 발생시키지 않는다.
        public event System.Action OnDoubleJump;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<Collider2D>();
            body.gravityScale = gravityScale;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 빠르게 떨어져도 얇은 바닥을 뚫지 않게
        }

        // 제자리 공격 모션(기본 공격, A/D스킬)이 재생되는 동안 그 자리에 멈춰 세운다. 걷던 중에 공격하면 공격 그림이 걸음째
        // 미끄러져 보여서, 그동안 좌우 이동·점프·바라보는 방향 입력을 받지 않고 가로 속도를 0으로 둔다.
        // 입력 잠금(IsInputLocked)과 달리 다른 공격·스킬 입력은 막지 않는다.
        private float rootedUntil = -1f;
        public bool IsRooted => Time.time < rootedUntil;

        public void RootFor(float seconds)
        {
            rootedUntil = Mathf.Max(rootedUntil, Time.time + seconds);
            horizontalInput = 0f;
            jumpRequested = false;
            jumpPressedTime = -10f;
        }

        // 공중 공격처럼 체공감을 주는 동작: 떨어지던 중이면 세로 속도를 최소 minUpSpeed로 끌어올린다(이미 더 빨리 오르는 중이면 그대로).
        public void LiftAtLeast(float minUpSpeed)
        {
            if (isGrounded || body == null) return;
            if (body.linearVelocity.y < minUpSpeed) body.linearVelocity = new Vector2(body.linearVelocity.x, minUpSpeed);
        }

        // 대시처럼 공격을 끊고 나가는 동작이 제자리 묶임을 바로 푼다.
        public void ClearRoot() => rootedUntil = -1f;

        // 좌우 이동 입력이 들어와 있는지(공격 끝자락을 걸음으로 끊을 때 쓴다).
        public bool HasMoveInput => Mathf.Abs(horizontalInput) > 0.01f;

        // 지금 눌린 좌우 방향키(-1, 0, 1). 묶여 있어 입력을 읽지 않는 동안에도 키보드를 직접 본다.
        public static float HeldHorizontal()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return 0f;
            float input = 0f;
            if (keyboard.leftArrowKey.isPressed) input -= 1f;
            if (keyboard.rightArrowKey.isPressed) input += 1f;
            return input;
        }

        private void Update()
        {
            if (IsInputLocked) return;
            if (IsRooted) horizontalInput = 0f;
            else ReadInput();
        }

        // 연출 잠금. 풀 때는 연출 도중 스킬(연출용 대시 등)이 걸어 둔 일반 잠금도 함께 푼다(연출 전과 같은 상태로 돌려준다).
        public void SetCutsceneLocked(bool locked)
        {
            cutsceneLocked = locked;
            if (locked)
            {
                horizontalInput = 0f;
                return;
            }
            inputLocked = false;
            cutsceneUnlockFrame = Time.frameCount;
        }

        // 돌진기 등 스킬이 물리 이동을 직접 제어하는 동안 평소 좌우/점프 입력을 잠근다.
        public void SetInputLocked(bool locked)
        {
            inputLocked = locked;
            if (locked) horizontalInput = 0f;
        }

        // 연출 잠금 중에 캐릭터를 걷게 한다(엔딩에서 마을로 걸어 들어올 때). dir: -1 왼쪽, 1 오른쪽, 0 멈춤.
        // 잠금 중에는 키 입력을 읽지 않으므로 여기서 넣은 값이 그대로 유지되고, 걷기 그림도 평소처럼 나온다.
        public void SetCutsceneWalk(float dir)
        {
            horizontalInput = Mathf.Clamp(dir, -1f, 1f);
            if (Mathf.Abs(dir) > 0.01f) Face(new Vector2(dir, 0f));
        }

        // 순간이동 직후처럼 입력 없이 바라보는 방향만 정해 줄 때 쓴다.
        public void Face(Vector2 direction)
        {
            if (Mathf.Abs(direction.x) > 0.01f) FacingDirection = direction.x > 0f ? Vector2.right : Vector2.left;
        }

        private void FixedUpdate()
        {
            if (body.linearVelocity.y < -maxFallSpeed)
                body.linearVelocity = new Vector2(body.linearVelocity.x, -maxFallSpeed);

            isGrounded = CheckGrounded();
            onRamp = !inputLocked && TrySnapToRamp();
            if (onRamp) isGrounded = true;
            if (isGrounded) airJumpsUsed = 0;
            if (isGrounded && body.linearVelocity.y <= 0.01f)
            {
                lastGroundedTime = Time.time;
                jumpedSinceGrounded = false;
            }

            if (inputLocked)
            {
                dropRequested = false;
                return;
            }

            body.linearVelocity = new Vector2(horizontalInput * moveSpeed + ExternalPullX + LungeX, body.linearVelocity.y);

            if (dropRequested && isGrounded) TryDropThrough();
            dropRequested = false;

            // 막 눌렀거나, 조금 전에 눌러 둔 점프가 아직 기억돼 있으면.
            bool buffered = !jumpRequested && Time.time - jumpPressedTime <= JumpBufferTime;
            bool canGroundJump = isGrounded || (!jumpedSinceGrounded && Time.time - lastGroundedTime <= CoyoteTime);
            if (jumpRequested || (buffered && canGroundJump))
            {
                if (canGroundJump)
                {
                    body.linearVelocity = new Vector2(body.linearVelocity.x, jumpForce);
                    SfxPlayer.Play(SfxPlayer.NecrosiaJump);
                    isGrounded = false; // 착지 전까지 재점프 금지
                    jumpedSinceGrounded = true;
                    jumpPressedTime = -10f;
                }
                else if (jumpRequested && airJumpsUsed < maxAirJumps)
                {
                    body.linearVelocity = new Vector2(body.linearVelocity.x, jumpForce);
                    if (!SfxPlayer.TryPlay(SfxPlayer.NecrosiaDoubleJump)) SfxPlayer.Play(SfxPlayer.NecrosiaJump);
                    airJumpsUsed++;
                    OnDoubleJump?.Invoke();
                    jumpPressedTime = -10f;
                }
            }
            jumpRequested = false;
        }

        // 발밑의 단방향 발판들과 잠깐 충돌을 꺼서 아래로 떨어지게 한다. 단단한 바닥(일반 콜라이더)을 밟고 있으면 아무 일도 없다.
        private void TryDropThrough()
        {
            if (onRamp)
            {
                rampIgnoreUntil = Time.time + dropThroughDuration;
                onRamp = false;
                isGrounded = false;
                lastGroundedTime = -10f;
                body.linearVelocity = new Vector2(body.linearVelocity.x, -2f);
                return;
            }

            if (bodyCollider == null) return;

            int count = Physics2D.OverlapBox(GroundCheckCenter, GroundCheckSize, 0f, new ContactFilter2D { useTriggers = false }, groundCheckResults);
            bool onSolidGround = false;
            var platforms = new List<Collider2D>();
            for (int i = 0; i < count; i++)
            {
                var hit = groundCheckResults[i];
                if (hit == bodyCollider || droppingThrough.Contains(hit)) continue;
                if (hit.usedByEffector) platforms.Add(hit);
                else onSolidGround = true;
            }
            // 발판 가장자리가 바닥과 겹친 자리 등 단단한 바닥도 같이 밟고 있으면 내려가지 않는다(바닥을 뚫을 수는 없으니).
            if (onSolidGround || platforms.Count == 0) return;

            foreach (var platform in platforms) StartCoroutine(DropThrough(platform));
            isGrounded = false;
            lastGroundedTime = -10f; // 발판 아래로 내려가는 건 떨어진 게 아니라서 여유 점프를 주지 않는다
            body.linearVelocity = new Vector2(body.linearVelocity.x, -2f);
        }

        private IEnumerator DropThrough(Collider2D platform)
        {
            droppingThrough.Add(platform);
            Physics2D.IgnoreCollision(bodyCollider, platform, true);
            yield return new WaitForSeconds(dropThroughDuration);
            if (platform != null && bodyCollider != null) Physics2D.IgnoreCollision(bodyCollider, platform, false);
            droppingThrough.Remove(platform);
        }

        // 내려가는 도중에 꺼지면 코루틴이 멈춰 충돌이 영영 꺼진 채 남으므로 여기서 되돌린다.
        private void OnDisable()
        {
            foreach (var platform in droppingThrough)
            {
                if (platform != null && bodyCollider != null) Physics2D.IgnoreCollision(bodyCollider, platform, false);
            }
            droppingThrough.Clear();
        }

        // 발이 경사로 근처(조금 위~조금 아래)에 있고 위로 솟구치는 중이 아니면 발을 경사로 높이에 붙인다.
        // 아래에서 점프해 올라가는 동안(위로 움직이는 중)은 붙지 않으므로 그대로 뚫고 올라간다.
        private bool TrySnapToRamp()
        {
            if (Time.time < rampIgnoreUntil || body.linearVelocity.y > 0.01f) return false;
            var ramps = OneWayRamp.Active;
            if (ramps.Count == 0) return false;

            Vector2 position = body.position;
            if (!TryGetRampY(position, RampSnapAbove, RampSnapBelow, out float best)) return false;
            // 경사로보다 조금 높은 발판/바닥에 이미 서 있으면 그쪽을 밟는다.
            if (isGrounded && position.y > best + 0.01f) return false;

            body.position = new Vector2(position.x, best);
            body.linearVelocity = new Vector2(body.linearVelocity.x, 0f);
            return true;
        }

        public bool IsOnRamp => onRamp;

        // position 근처(발보다 above만큼 아래 ~ below만큼 위)에 있는 경사로 중 가장 높은 길의 높이.
        public bool TryGetRampY(Vector2 position, float above, float below, out float surfaceY)
        {
            surfaceY = float.NegativeInfinity;
            var ramps = OneWayRamp.Active;
            for (int i = 0; i < ramps.Count; i++)
            {
                if (!ramps[i].TryGetSurfaceY(position.x, out float y)) continue;
                if (position.y > y + above || position.y < y - below) continue;
                if (y > surfaceY) surfaceY = y;
            }
            return !float.IsNegativeInfinity(surfaceY);
        }

        private Vector2 GroundCheckCenter => (Vector2)transform.position + Vector2.down * 0.05f;
        private static readonly Vector2 GroundCheckSize = new Vector2(0.5f, 0.06f);

        // 발밑(자신의 콜라이더 바로 아래)에 뭔가 있는지로 착지 여부를 매 프레임 새로 판정한다.
        // 콜리전 이벤트 기반보다 단순하고, "공중에서 점프가 다시 풀리는" 문제가 없다.
        // 트리거 콜라이더(퀘스트/영역 감지 등)와 자기 자신의 콜라이더는 바닥으로 치지 않는다.
        // (이걸 걸러내지 않으면 공중의 트리거 안에서도 착지 판정이 나서 무한 점프가 가능해진다.)
        private bool CheckGrounded()
        {
            var filter = new ContactFilter2D { useTriggers = false };
            int count = Physics2D.OverlapBox(GroundCheckCenter, GroundCheckSize, 0f, filter, groundCheckResults);
            for (int i = 0; i < count; i++)
            {
                var hit = groundCheckResults[i];
                if (hit == bodyCollider) continue;
                // 뚫고 내려가는 중인 발판은 발밑에 걸려도 바닥으로 치지 않는다.
                if (droppingThrough.Contains(hit)) continue;

                // 단방향 발판(PlatformEffector2D)은 아래에서 뚫고 올라가는 중에도 발밑 검사에 걸린다.
                // 올라가는 중이거나 발이 아직 발판 윗면보다 아래에 있으면 착지로 치지 않는다(2단 점프가 풀리는 것 방지).
                if (hit.usedByEffector
                    && (body.linearVelocity.y > 0.01f || transform.position.y < hit.bounds.max.y - 0.05f))
                {
                    continue;
                }
                return true;
            }
            return false;
        }

        private void ReadInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
            {
                horizontalInput = 0f;
                return;
            }

            float input = 0f;
            if (keyboard.leftArrowKey.isPressed) input -= 1f;
            if (keyboard.rightArrowKey.isPressed) input += 1f;
            horizontalInput = input;

            if (Mathf.Abs(input) > 0.01f)
            {
                FacingDirection = input > 0f ? Vector2.right : Vector2.left;
            }

            if (keyboard.upArrowKey.wasPressedThisFrame)
            {
                jumpRequested = true;
                jumpPressedTime = Time.time;
            }

            if (keyboard.downArrowKey.wasPressedThisFrame)
            {
                dropRequested = true;
            }
        }
    }
}
