using System.Collections;
using UnityEngine;
using Aethoria.Characters;
using Aethoria.Monsters;
using Aethoria.UI;

namespace Aethoria.Stages
{
    // 평야 슬라임킹 등장 컷. 예전에는 맵에 들어오자마자 이름 자막이 떴는데, 카메라는 맵 왼쪽 끝의 네크로시아를 비춘 채라
    // 정작 슬라임은 화면에 없었다(게다가 슬라임은 네크로시아 반대쪽을 보고 서 있었다).
    // 조작을 막고 → 슬라임이 네크로시아 쪽을 보게 한 뒤 카메라가 슬라임으로 넘어가 클로즈업 → 이름 자막(onReveal에서 체력바 연결)
    // → 자막이 끝나면 카메라가 돌아오고 조작이 풀린다. 연출 동안 슬라임 AI는 멈춰 둔다.
    public class BossSlimeIntro : MonoBehaviour
    {
        private const float CloseUpSize = 3.2f;
        private const float ZoomDuration = 0.6f;
        private const float CameraSmoothTime = 0.4f;
        private const float MaxPanTime = 2.5f;       // 카메라가 슬라임에 닿기를 기다리는 최대 시간
        private const float PanArriveDistance = 0.6f;

        private Character player;
        private CharacterMovement2D playerMovement;
        private BossSlimeAI ai;
        private CameraFollow cameraFollow;
        private System.Action onReveal;
        private bool finished;

        public void Initialize(Character targetPlayer, System.Action reveal)
        {
            player = targetPlayer;
            playerMovement = player != null ? player.GetComponent<CharacterMovement2D>() : null;
            onReveal = reveal;
            ai = GetComponent<BossSlimeAI>();
            if (ai != null) ai.enabled = false;
        }

        private void Start()
        {
            var cam = Camera.main;
            cameraFollow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            playerMovement?.SetCutsceneLocked(true);
            if (player != null)
            {
                float dx = transform.position.x - player.transform.position.x;
                playerMovement?.Face(dx >= 0f ? Vector2.right : Vector2.left);
                var sr = GetComponent<SpriteRenderer>();
                if (sr != null) sr.flipX = dx > 0f; // 네크로시아가 왼쪽에 있으면 왼쪽을 본다
            }

            if (cameraFollow != null)
            {
                cameraFollow.SetTarget(transform, CameraSmoothTime);
                cameraFollow.ZoomTo(CloseUpSize, ZoomDuration);
                var cam = cameraFollow.transform;
                for (float t = 0f; t < MaxPanTime; t += Time.deltaTime)
                {
                    if (t >= ZoomDuration && Mathf.Abs(cam.position.x - transform.position.x) < PanArriveDistance) break;
                    yield return null;
                }
            }

            onReveal?.Invoke();
            onReveal = null;
            yield return BossTitleCard.WaitUntilDone();

            if (cameraFollow != null && player != null)
            {
                cameraFollow.SetTarget(player.transform, CameraSmoothTime);
                cameraFollow.ResetZoom(ZoomDuration);
                yield return new WaitForSeconds(ZoomDuration);
            }
            Finish();
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            onReveal?.Invoke(); // 도중에 끊겨도 체력바는 연결한다
            onReveal = null;
            if (ai != null) ai.enabled = true;
            playerMovement?.SetCutsceneLocked(false);
            if (cameraFollow != null)
            {
                if (player != null) cameraFollow.SetTarget(player.transform, CameraSmoothTime);
                cameraFollow.ResetSmoothTime();
            }
        }

        // 연출 도중 스테이지가 다시 지어지면(사망·포탈 등) 슬라임과 함께 지워지므로, 막아 둔 조작·카메라만 풀고 나간다.
        private void OnDestroy()
        {
            if (finished) return;
            finished = true;
            playerMovement?.SetCutsceneLocked(false);
            if (cameraFollow != null)
            {
                if (player != null) cameraFollow.SetTarget(player.transform, CameraSmoothTime);
                cameraFollow.ResetSmoothTime();
            }
        }
    }
}
