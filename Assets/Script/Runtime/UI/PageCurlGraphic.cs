using UnityEngine;
using UnityEngine.UI;

namespace Aethoria.UI
{
    // 책장이 말려 넘어가는 모양을 그리는 UI 그림(2026-12-06, 도입 스토리의 책 넘김).
    // 종이를 원통에 감듯 접는다: 접힘선(curl)보다 앞쪽(free edge 쪽)은 반지름 radius의 원통을 따라 말려 올라가고,
    // 반 바퀴를 넘은 부분은 뒤집혀 접힘선 뒤로 겹쳐 눕는다. 한 장을 세 겹으로 나눠 그린다:
    //   Shadow — 넘어가는 장이 밑장에 드리우는 그림자(밑장 바로 위)
    //   Front  — 넘어가는 장의 앞면(그림). 말려 올라갈수록 어두워진다
    //   Back   — 넘어가는 장의 뒷면(낡은 종이색). 앞면 위에 겹친다
    // 앞면끼리·뒷면끼리는 화면에서 서로 겹치지 않아서 따로 정렬할 필요가 없다(뒷면은 늘 앞면 위).
    [RequireComponent(typeof(CanvasRenderer))]
    public class PageCurlGraphic : MaskableGraphic
    {
        public enum Part { Front, Back, Shadow }

        private const int Cols = 48;
        private const int Rows = 28;

        public Part part;
        public Texture texture;
        public Color paperColor = new Color(0.66f, 0.58f, 0.46f);

        private float progress;      // 0 = 펼쳐짐, 1 = 다 넘어감
        private float angle = -20f;  // 접힘 방향 기울기(도). 음수면 오른쪽 아래 귀퉁이가 먼저 들린다
        private float radiusRatio = 0.12f;

        public override Texture mainTexture => texture != null ? texture : s_WhiteTexture;

        public void SetTurn(float progress01, float angleDegrees, float radius01)
        {
            progress = progress01;
            angle = angleDegrees;
            radiusRatio = radius01;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (r.width < 1f || r.height < 1f) return;

            float a = angle * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); // 자유단(넘기는 쪽)을 가리킨다
            float dMin = float.MaxValue, dMax = float.MinValue;
            foreach (var c in new[] { r.min, r.max, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMin) })
            {
                float d = Vector2.Dot(c, dir);
                dMin = Mathf.Min(dMin, d);
                dMax = Mathf.Max(dMax, d);
            }
            float radius = Mathf.Max(1f, r.width * radiusRatio);
            // 펼쳐진 상태(접힘선이 자유단 끝)에서, 원통 꼭대기까지 왼쪽 끝을 넘어가 다 사라진 상태까지.
            float curl = Mathf.Lerp(dMax, dMin - radius, progress);

            var verts = new UIVertex[(Cols + 1) * (Rows + 1)];
            var front = new bool[verts.Length];
            for (int y = 0; y <= Rows; y++)
            {
                for (int x = 0; x <= Cols; x++)
                {
                    Vector2 uv = new Vector2(x / (float)Cols, y / (float)Rows);
                    Vector2 p = new Vector2(Mathf.Lerp(r.xMin, r.xMax, uv.x), Mathf.Lerp(r.yMin, r.yMax, uv.y));
                    float d = Vector2.Dot(p, dir);
                    float s = d - curl;
                    float shade;
                    bool isFront;
                    Vector2 q = p;
                    if (s <= 0f)
                    {
                        isFront = true;
                        shade = 1f;
                    }
                    else if (s < Mathf.PI * radius)
                    {
                        float theta = s / radius;
                        q = p + dir * (curl + radius * Mathf.Sin(theta) - d);
                        isFront = theta <= Mathf.PI * 0.5f;
                        // 앞면은 말려 올라갈수록 빛을 덜 받고, 뒷면은 꼭대기(가장자리)가 어둡고 눕을수록 밝다.
                        shade = isFront ? 0.55f + 0.45f * Mathf.Cos(theta) : 0.62f - 0.38f * Mathf.Cos(theta);
                    }
                    else
                    {
                        q = p + dir * (curl - (s - Mathf.PI * radius) - d);
                        isFront = false;
                        shade = 1f;
                    }

                    var v = UIVertex.simpleVert;
                    v.uv0 = uv;
                    front[y * (Cols + 1) + x] = isFront;
                    switch (part)
                    {
                        case Part.Front:
                            v.position = q;
                            v.color = (Color32)new Color(color.r * shade, color.g * shade, color.b * shade, color.a);
                            break;
                        case Part.Back:
                            v.position = q;
                            v.color = (Color32)new Color(paperColor.r * shade, paperColor.g * shade, paperColor.b * shade, color.a);
                            break;
                        default:
                        {
                            // 밑장에 드리우는 그림자: 원통 꼭대기 바로 너머가 가장 짙고 바깥으로 옅어진다.
                            float edge = curl + radius;
                            float k = Mathf.Clamp01(1f - (d - edge) / (radius * 1.6f));
                            if (d < edge) k = 1f;
                            float strength = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI); // 넘기기 시작·끝엔 옅게
                            v.position = p;
                            v.color = (Color32)new Color(0f, 0f, 0f, 0.6f * k * k * strength * color.a);
                            break;
                        }
                    }
                    verts[y * (Cols + 1) + x] = v;
                }
            }
            for (int i = 0; i < verts.Length; i++) vh.AddVert(verts[i]);

            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Cols; x++)
                {
                    int i0 = y * (Cols + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + Cols + 1;
                    int i3 = i2 + 1;
                    if (part != Part.Shadow)
                    {
                        int frontCount = (front[i0] ? 1 : 0) + (front[i1] ? 1 : 0) + (front[i2] ? 1 : 0) + (front[i3] ? 1 : 0);
                        bool quadFront = frontCount >= 2;
                        if (quadFront != (part == Part.Front)) continue;
                    }
                    vh.AddTriangle(i0, i2, i3);
                    vh.AddTriangle(i0, i3, i1);
                }
            }
        }
    }
}
