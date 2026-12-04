using System;
using System.Collections;
using UnityEngine;
using Aethoria.Bootstrap;
using Aethoria.Characters;

namespace Aethoria.Fx
{
    // 보스 맵 진입로의 분위기 연출(2026-12-02). 절망의 언덕 추격전의 땅울림(HillEscape.TremorLoop)과 같은 방식을
    // 다른 보스 맵에도 쓸 수 있게 뺀 것. 보스에게 가까워질수록(fromX → toX) 더 자주, 더 세게 울린다.
    // 한 번 울릴 때마다: 화면 흔들림 + 낮은 굉음 + 위에서 떨어지는 것(Falling) + 바닥에서 피어오르는 것(Rising).
    // stop()이 true가 되면(보스 등장 연출이 시작되면) 멈춘다. 피해는 없다.
    public class ApproachTremor : MonoBehaviour
    {
        public struct Style
        {
            public Color FallA, FallB;       // 위에서 떨어지는 알갱이(돌·모래·물방울)
            public Texture2D FallTexture;
            public float FallSizeMin, FallSizeMax, FallGravity;
            public Color RiseA, RiseB;       // 바닥에서 피어오르는 것(먼지·모래·물거품)
            public float RiseGravity;        // 음수면 떠오른다
            public float RiseSizeEnd;
            public float IntervalFar, IntervalNear;
            public float ShakeFar, ShakeNear;
            public float Volume;
        }

        // 고대의 황금룡: 천장에서 모래가 흘러내리고 바닥에 모래 먼지가 인다.
        public static Style Sand => new Style
        {
            FallA = new Color(0.95f, 0.8f, 0.5f, 0.95f), FallB = new Color(0.75f, 0.58f, 0.32f, 0.9f),
            FallTexture = FxUtil.SoftCircle, FallSizeMin = 0.05f, FallSizeMax = 0.13f, FallGravity = 0.7f,
            RiseA = new Color(0.9f, 0.75f, 0.5f, 0.5f), RiseB = new Color(0.7f, 0.55f, 0.35f, 0.4f),
            RiseGravity = -0.02f, RiseSizeEnd = 2.6f,
            IntervalFar = 8f, IntervalNear = 4.2f, ShakeFar = 0.06f, ShakeNear = 0.16f, Volume = 0.8f,
        };

        // 아쿠아: 위에서 물방울이 떨어지고 바닥에서 물거품이 보글보글 떠오른다.
        public static Style Sea => new Style
        {
            FallA = new Color(0.75f, 0.92f, 1f, 0.9f), FallB = new Color(0.4f, 0.7f, 1f, 0.85f),
            FallTexture = FxUtil.SoftCircle, FallSizeMin = 0.06f, FallSizeMax = 0.14f, FallGravity = 1f,
            RiseA = new Color(0.85f, 0.97f, 1f, 0.7f), RiseB = new Color(0.5f, 0.8f, 1f, 0.55f),
            RiseGravity = -0.25f, RiseSizeEnd = 1.3f,
            IntervalFar = 8.5f, IntervalNear = 4.5f, ShakeFar = 0.05f, ShakeNear = 0.13f, Volume = 0.7f,
        };

        private Transform player;
        private float fromX, toX, floorY;
        private Func<bool> stop;
        private Style style;

        public static ApproachTremor Attach(Transform parent, Transform playerTransform, float fromX, float toX, float floorY,
            Func<bool> stopWhen, Style style)
        {
            var go = new GameObject("ApproachTremor");
            go.transform.SetParent(parent, false);
            var tremor = go.AddComponent<ApproachTremor>();
            tremor.player = playerTransform;
            tremor.fromX = fromX;
            tremor.toX = toX;
            tremor.floorY = floorY;
            tremor.stop = stopWhen;
            tremor.style = style;
            return tremor;
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2.5f);
            while (player != null && (stop == null || !stop()))
            {
                float k = toX > fromX ? Mathf.Clamp01((player.position.x - fromX) / (toX - fromX)) : 0f;
                Rumble(k);
                float wait = Mathf.Lerp(style.IntervalFar, style.IntervalNear, k) + UnityEngine.Random.Range(-0.8f, 0.8f);
                for (float t = 0f; t < wait; t += Time.deltaTime)
                {
                    if (player == null || (stop != null && stop())) yield break;
                    yield return null;
                }
            }
        }

        private void Rumble(float k)
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.GetComponent<CameraFollow>()?.Shake(Mathf.Lerp(0.6f, 1.1f, k), Mathf.Lerp(style.ShakeFar, style.ShakeNear, k));
            SfxPlayer.TryPlay(SfxPlayer.HillTremor, style.Volume * Mathf.Lerp(0.5f, 1f, k));

            float halfW = cam.orthographicSize * cam.aspect;
            float camX = cam.transform.position.x;
            float top = cam.transform.position.y + cam.orthographicSize + 0.4f;

            int clumps = Mathf.RoundToInt(Mathf.Lerp(4f, 8f, k));
            for (int i = 0; i < clumps; i++)
            {
                FxUtil.Burst(new Vector3(camX + UnityEngine.Random.Range(-halfW, halfW), top, 0f), new FxUtil.BurstSpec
                {
                    count = UnityEngine.Random.Range(4, 9), lifeMin = 1.4f, lifeMax = 2.2f, speedMin = 0.2f, speedMax = 1.2f,
                    sizeMin = style.FallSizeMin, sizeMax = style.FallSizeMax, sizeEnd = 0.9f, gravity = style.FallGravity,
                    arcStart = 245f, arc = 50f, radius = 0.4f,
                    colorA = style.FallA, colorB = style.FallB, texture = style.FallTexture, sortingOrder = 6,
                });
            }

            int puffs = Mathf.RoundToInt(Mathf.Lerp(3f, 6f, k));
            for (int i = 0; i < puffs; i++)
            {
                FxUtil.Burst(new Vector3(camX + UnityEngine.Random.Range(-halfW * 0.95f, halfW * 0.95f), floorY + 0.05f, 0f), new FxUtil.BurstSpec
                {
                    count = 8, lifeMin = 0.8f, lifeMax = 1.5f, speedMin = 0.3f, speedMax = 1.3f,
                    sizeMin = 0.2f, sizeMax = 0.6f, sizeEnd = style.RiseSizeEnd, gravity = style.RiseGravity, drag = 1.2f,
                    arcStart = 30f, arc = 120f, radius = 0.6f,
                    colorA = style.RiseA, colorB = style.RiseB, texture = FxUtil.SoftCircle, sortingOrder = 3,
                });
            }
        }
    }
}
