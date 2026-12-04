using UnityEngine;
using UnityEngine.InputSystem;
using Aethoria.Characters;

namespace Aethoria.Fx
{
    // 방치 연출: 아무 키도 누르지 않고 10초쯤 가만히 서 있으면, 네크로시아 주변을 작은 영혼 빛들이 천천히 맴돌고
    // 카메라가 아주 천천히 살짝 다가간다. 키를 누르는 순간 영혼은 흩어지고 카메라는 원래대로 돌아온다.
    // 대화·연출 중(입력 잠금), 일시정지·창이 열려 시간이 멈췄을 때, 근처에 쫓아오는 몬스터가 있을 때는 켜지지 않는다.
    // 카메라는 다른 연출이 줌을 쓰고 있지 않을 때만 건드리고, 돌아올 때도 우리가 건 줌일 때만 되돌린다.
    public class PlayerIdleFx : MonoBehaviour
    {
        private const float IdleDelay = 10f;
        private const float ZoomRatio = 0.88f;
        private const float ZoomInTime = 3f;
        private const int WispCount = 5;
        private const float OrbitRadiusX = 0.8f, OrbitRadiusY = 0.22f;
        private static readonly Color WispColor = new Color(0.7f, 0.55f, 1f, 0.85f);

        private CharacterMovement2D movement;
        private Character character;
        private float idleTime;
        private bool active;
        private float level;          // 영혼 빛 진하기(0~1)
        private float orbitAngle;
        private float afkZoomSize = -1f;
        private SpriteRenderer[] wisps;
        private CameraFollow follow;
        private SpriteRenderer body;

        private void Awake()
        {
            movement = GetComponent<CharacterMovement2D>();
            character = GetComponent<Character>();
            var visual = transform.Find("Visual");
            if (visual != null) body = visual.GetComponent<SpriteRenderer>();
        }

        private void OnDisable() => Wake();

        private void Update()
        {
            bool still = IsStill();
            if (still) idleTime += Time.unscaledDeltaTime;
            else { idleTime = 0f; if (active) Wake(); }

            if (!active && idleTime >= IdleDelay) Doze();

            float target = active ? 1f : 0f;
            level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / (active ? 1.6f : 0.3f));
            UpdateWisps();
        }

        private bool IsStill()
        {
            if (movement == null || Time.timeScale < 0.5f) return false;
            if (character != null && character.IsDead) return false;
            if (movement.IsInputLocked || !movement.IsGrounded || movement.HasMoveInput) return false;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.isPressed) return false;
            var pad = Gamepad.current;
            if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.05f || pad.buttonSouth.isPressed || pad.buttonEast.isPressed)) return false;
            if (Aethoria.Monsters.MonsterAI.AnyAlertedNear(transform.position, 12f)) return false;
            return true;
        }

        private void Doze()
        {
            active = true;
            orbitAngle = Random.value * Mathf.PI * 2f;
            if (follow == null && Camera.main != null) follow = Camera.main.GetComponent<CameraFollow>();
            if (follow == null || follow.BaseOrthoSize <= 0f) return;
            // 다른 연출이 줌을 걸어 두었으면(보스 등장 등) 건드리지 않는다.
            bool atBase = Mathf.Abs(follow.CurrentOrthoSize - follow.BaseOrthoSize) < 0.01f
                && (follow.ZoomTargetSize < 0f || Mathf.Abs(follow.ZoomTargetSize - follow.BaseOrthoSize) < 0.01f);
            if (!atBase) return;
            afkZoomSize = follow.BaseOrthoSize * ZoomRatio;
            follow.ZoomTo(afkZoomSize, ZoomInTime);
        }

        private void Wake()
        {
            active = false;
            if (follow != null && afkZoomSize > 0f && Mathf.Abs(follow.ZoomTargetSize - afkZoomSize) < 0.01f)
                follow.ResetZoom(0.35f);
            afkZoomSize = -1f;
        }

        private void UpdateWisps()
        {
            if (level <= 0.001f)
            {
                if (wisps != null) foreach (var w in wisps) if (w != null) w.enabled = false;
                return;
            }
            if (wisps == null) BuildWisps();

            orbitAngle += Time.unscaledDeltaTime * 1.4f;
            int playerOrder = body != null ? body.sortingOrder : 1;
            for (int i = 0; i < wisps.Length; i++)
            {
                var w = wisps[i];
                if (w == null) continue;
                float a = orbitAngle + i * Mathf.PI * 2f / wisps.Length;
                // 빙글 도는 고리를 살짝 비스듬히 보는 느낌: 뒤로 갈 때는 캐릭터 뒤로, 작고 흐리게.
                float depth = Mathf.Sin(a);
                float bob = Mathf.Sin(Time.unscaledTime * 2.3f + i * 1.7f) * 0.08f;
                float height = 1.0f + Mathf.Sin(Time.unscaledTime * 0.7f + i) * 0.15f;
                w.transform.localPosition = new Vector3(Mathf.Cos(a) * OrbitRadiusX, height + depth * OrbitRadiusY + bob, 0f);
                w.sortingOrder = depth > 0f ? playerOrder - 1 : playerOrder + 1;
                float size = 0.22f * (0.8f + 0.2f * -depth) * (0.9f + 0.1f * Mathf.Sin(Time.unscaledTime * 6f + i));
                w.transform.localScale = Vector3.one * size;
                var c = WispColor;
                c.a *= level * (depth > 0f ? 0.55f : 1f);
                w.color = c;
                w.enabled = true;
            }
        }

        private void BuildWisps()
        {
            wisps = new SpriteRenderer[WispCount];
            for (int i = 0; i < WispCount; i++)
            {
                // 플레이어 본체 밑에 둔다(Visual은 방향에 따라 뒤집히고 크기가 바뀌어서).
                wisps[i] = FxUtil.MakeSprite("IdleSoul", FxUtil.SoftCircleSprite, transform.position, WispColor, 0, transform);
                wisps[i].enabled = false;
            }
        }
    }
}
