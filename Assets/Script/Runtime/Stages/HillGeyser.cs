using System;
using System.Collections;
using UnityEngine;
using Aethoria.Characters;
using Aethoria.Fx;

namespace Aethoria.Stages
{
    // 절망의 언덕 바닥의 피의 간헐천. 용암 균열에서 핏물이 주기적으로 솟구친다.
    //   잠잠함(균열이 은은히 빛남) → 예고(부글부글 끓고 바닥에 붉은 띠) → 분출(핏물 기둥이 솟았다가 가라앉음) → 다시 잠잠함
    // 분출 중 기둥 안에 있으면 한 번 맞고 튕겨 나간다. 간헐천마다 시작 시점을 어긋나게 둬서 한꺼번에 터지지 않는다.
    // 그림(Art/Props/Hill/Geyser/Idle·Warn·Rise·Loop·Fall)이 없으면 코드로 그린 균열과 기둥으로 대신한다.
    // 그림 프롬프트: Sprite/Map Sprite/09_HillOfDespair/간헐천 스프라이트 프롬프트.md
    // 기둥 그림(Rise·Loop·Fall)은 피벗을 아래 가운데로, 균열 그림(Idle·Warn)은 바위 아래 1/4이 바닥에 묻히는 높이로 둔다(CharacterArtPostprocessor).
    public class HillGeyser : MonoBehaviour
    {
        public const string Folder = "Art/Props/Hill/Geyser/";

        private const float VentWidth = 1.6f;        // 균열 그림 폭(유닛)
        private const float ColumnHeight = 3.0f;     // 다 솟은 기둥 키 — 이단 점프(약 3.2)로 넘을 수 있다
        private const float ColumnWidth = 1.3f;      // 기둥 그림 폭(코드 그림일 때)
        private const float HitWidth = 0.9f;
        private const float PoolOffset = 0.22f;      // 균열 그림 속 핏물 수면 높이(바닥 줄 위)
        private const float WarnTime = 0.9f;
        private const float RiseTime = 0.18f;
        private const float HoldTime = 1.1f;
        private const float FallTime = 0.25f;
        private const float FrameRate = 12f;
        private const float HitDamageRatio = 0.1f;   // 최대 체력의 10%
        private static readonly Color BloodColor = new Color(0.85f, 0.08f, 0.14f);

        private Character player;
        private Collider2D playerCollider;
        private float floorY;
        private float idleTime;
        private float startDelay;

        private SpriteRenderer vent, column;
        private Sprite[] idleFrames, warnFrames, riseFrames, loopFrames, fallFrames;
        private ParticleSystem spray;

        private static Sprite fallbackVent, fallbackColumn;

        // cycleIdle: 분출과 분출 사이 잠잠한 시간. phase: 첫 분출까지 더 기다릴 시간(간헐천끼리 어긋나게).
        public static HillGeyser Spawn(Transform parent, Character target, float x, float mapFloorY, float cycleIdle, float phase)
        {
            var go = new GameObject("HillGeyser");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, mapFloorY, 0f);
            var geyser = go.AddComponent<HillGeyser>();
            geyser.player = target;
            geyser.playerCollider = target != null ? target.GetComponent<Collider2D>() : null;
            geyser.floorY = mapFloorY;
            geyser.idleTime = cycleIdle;
            geyser.startDelay = phase;
            return geyser;
        }

        private void Awake()
        {
            idleFrames = LoadSorted(Folder + "Idle");
            warnFrames = LoadSorted(Folder + "Warn");
            riseFrames = LoadSorted(Folder + "Rise");
            loopFrames = LoadSorted(Folder + "Loop");
            fallFrames = LoadSorted(Folder + "Fall");
        }

        private IEnumerator Start()
        {
            vent = NewSprite("Vent", idleFrames.Length > 0 ? idleFrames[0] : FallbackVent(), 2);
            FitWidth(vent, VentWidth);
            column = NewSprite("Column", null, 3);
            column.enabled = false;
            // 균열 그림이 있으면 기둥 밑동 물보라가 바닥 줄이 아니라 균열 속 핏물 위에서 시작한다.
            if (idleFrames.Length > 0) column.transform.localPosition = new Vector3(0f, PoolOffset, 0f);
            spray = MakeSpray();

            yield return Idle(startDelay);
            while (true)
            {
                yield return Warn();
                yield return Erupt();
                yield return Idle(idleTime);
            }
        }

        private IEnumerator Idle(float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                if (idleFrames.Length > 0) vent.sprite = Frame(idleFrames, t);
                else vent.color = Color.Lerp(new Color(0.6f, 0.3f, 0.3f), Color.white, 0.5f + 0.5f * Mathf.Sin(t * 2.5f));
                yield return null;
            }
        }

        private IEnumerator Warn()
        {
            DangerFx.GroundZone(new Vector2(transform.position.x, floorY), HitWidth + 0.6f, WarnTime);
            for (float t = 0f; t < WarnTime; t += Time.deltaTime)
            {
                if (warnFrames.Length > 0) vent.sprite = Frame(warnFrames, t);
                else vent.color = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.55f), Mathf.PingPong(t * 6f, 1f));
                // 끓어오르며 핏방울이 조금씩 튄다.
                if (spray != null && UnityEngine.Random.value < Time.deltaTime * 14f) spray.Emit(1);
                yield return null;
            }
            vent.color = Color.white;
        }

        private IEnumerator Erupt()
        {
            column.enabled = true;
            bool hit = false;
            if (spray != null) spray.Emit(12);
            float total = RiseTime + HoldTime + FallTime;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float height; // 0~1: 지금 기둥이 솟은 정도
                if (t < RiseTime)
                {
                    height = t / RiseTime;
                    ShowColumn(riseFrames, t / RiseTime, height);
                }
                else if (t < RiseTime + HoldTime)
                {
                    height = 1f;
                    ShowColumn(loopFrames, -1f, 1f, t);
                    if (spray != null && UnityEngine.Random.value < Time.deltaTime * 20f) spray.Emit(1);
                }
                else
                {
                    float k = (t - RiseTime - HoldTime) / FallTime;
                    height = 1f - k;
                    ShowColumn(fallFrames, k, height);
                }

                if (!hit && height > 0.3f && Overlaps(ColumnHeight * height))
                {
                    hit = true;
                    player.TakeDamage(player.MaxHp * HitDamageRatio, new Vector2(transform.position.x, floorY), hitReaction: true);
                }
                yield return null;
            }
            column.enabled = false;
        }

        // progress >= 0: 한 번 재생(솟음/가라앉음), progress < 0: 반복(분출 중). 그림이 없으면 코드 기둥을 height만큼 늘린다.
        private void ShowColumn(Sprite[] frames, float progress, float height, float time = 0f)
        {
            if (frames.Length == 0 && loopFrames.Length > 0) frames = loopFrames;
            if (frames.Length > 0)
            {
                column.sprite = progress >= 0f
                    ? frames[Mathf.Clamp(Mathf.FloorToInt(progress * frames.Length), 0, frames.Length - 1)]
                    : Frame(frames, time);
                float h = column.sprite.bounds.size.y;
                float s = h > 0f ? ColumnHeight / h : 1f;
                // 따로 솟음/가라앉음 그림이 없어 반복 그림을 쓸 때는 키를 눌러서 솟는 느낌을 낸다.
                float squash = frames == loopFrames && progress >= 0f ? Mathf.Max(0.05f, height) : 1f;
                column.transform.localScale = new Vector3(s, s * squash, 1f);
                column.color = Color.white;
            }
            else
            {
                column.sprite = FallbackColumn();
                float wobble = 1f + Mathf.Sin(Time.time * 30f) * 0.06f;
                column.transform.localScale = new Vector3(ColumnWidth * wobble, ColumnHeight * Mathf.Max(0.05f, height), 1f);
                column.color = new Color(1f, 1f, 1f, 0.95f);
            }
        }

        private bool Overlaps(float height)
        {
            if (player == null || player.IsDead) return false;
            float x = transform.position.x;
            if (playerCollider == null)
            {
                var p = player.transform.position;
                return Mathf.Abs(p.x - x) < HitWidth * 0.5f && p.y < floorY + height;
            }
            var b = playerCollider.bounds;
            return b.max.x > x - HitWidth * 0.5f && b.min.x < x + HitWidth * 0.5f && b.min.y < floorY + height && b.max.y > floorY;
        }

        private static Sprite Frame(Sprite[] frames, float t) => frames[Mathf.FloorToInt(t * FrameRate) % frames.Length];

        private SpriteRenderer NewSprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private static void FitWidth(SpriteRenderer sr, float width)
        {
            if (sr.sprite == null) return;
            float w = sr.sprite.bounds.size.x;
            float s = w > 0f ? width / w : 1f;
            sr.transform.localScale = new Vector3(s, s, 1f);
        }

        // 기둥 꼭대기에서 흩날리는 핏방울.
        private ParticleSystem MakeSpray()
        {
            var go = new GameObject("Spray");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(BloodColor, new Color(1f, 0.3f, 0.3f));
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.25f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FxUtil.MaterialFor(FxUtil.SoftCircle);
            renderer.sortingOrder = 4;
            return ps;
        }

        private static Sprite[] LoadSorted(string path)
        {
            var frames = Resources.LoadAll<Sprite>(path) ?? new Sprite[0];
            Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        // 코드 그림: 바닥에 납작한 타원 균열(가운데가 밝은 붉은빛).
        private static Sprite FallbackVent()
        {
            if (fallbackVent != null) return fallbackVent;
            const int w = 64, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) / w * 2f - 1f, y = (j + 0.5f) / h * 2f - 1f;
                float r = Mathf.Sqrt(x * x + y * y * 1.2f);
                float glow = Mathf.Clamp01(1f - r);
                var c = Color.Lerp(new Color(0.15f, 0.02f, 0.03f), new Color(1f, 0.35f, 0.25f), glow * glow);
                c.a = Mathf.Clamp01(glow * 3f);
                px[j * w + i] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            fallbackVent = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
            return fallbackVent;
        }

        // 코드 그림: 1x1유닛, 아래 가운데 기준. 가운데가 밝고 가장자리·꼭대기로 갈수록 옅어지는 핏물 기둥.
        private static Sprite FallbackColumn()
        {
            if (fallbackColumn != null) return fallbackColumn;
            const int w = 32, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = Mathf.Abs((i + 0.5f) / w * 2f - 1f), y = (j + 0.5f) / h;
                float width = Mathf.Lerp(0.75f, 1f, y);       // 위로 갈수록 퍼진다
                float body = Mathf.Clamp01((width - x) * 6f);
                float top = Mathf.Clamp01((1f - y) * 5f);
                var c = Color.Lerp(BloodColor * 0.7f, new Color(1f, 0.55f, 0.5f), Mathf.Clamp01(1f - x * 1.6f));
                c.a = body * top;
                px[j * w + i] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            fallbackColumn = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), w);
            return fallbackColumn;
        }
    }
}
