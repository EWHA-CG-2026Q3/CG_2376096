using System.Collections.Generic;
using UnityEngine;

// 기타/베이스 바디: 곡선 윤곽을 반복문으로 따라가며 두께를 준 코드 메시 (중간 계획 "곡면이 있는 기타 바디")
// 윤곽: 각도 a에서  x = cos(a) * w(y),  y = sin(a) * length / 2
//        w(y) = 허리 폭 + 아래쪽 큰 볼록(lowerBout) + 위쪽 작은 볼록(upperBout)  (가우스 모양 두 개)
// 옆면은 윤곽의 이웃한 두 점마다 정점을 따로 만들어(정점 분할) 각진 면으로 만든다.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class LF_GuitarBodyMesh : MonoBehaviour
{
    [Range(12, 96)] public int outlineSegments = 40;
    public float length = 0.62f;
    public float waist = 0.10f;
    public float lowerBout = 0.12f;
    public float upperBout = 0.07f;
    public float thickness = 0.05f;

    Mesh mesh;
    bool dirty = true;

    void OnEnable() { dirty = true; Build(); }
    void OnValidate() { dirty = true; }
    void Update() { if (dirty) Build(); }

    float HalfWidth(float yNorm)   // yNorm: -1(아래) ~ 1(위)
    {
        float lower = lowerBout * Mathf.Exp(-Mathf.Pow((yNorm + 0.45f) / 0.38f, 2f));
        float upper = upperBout * Mathf.Exp(-Mathf.Pow((yNorm - 0.50f) / 0.30f, 2f));
        return waist + lower + upper;
    }

    Vector2 Outline(int i)
    {
        float a = 2f * Mathf.PI * i / outlineSegments;
        float s = Mathf.Sin(a);
        return new Vector2(Mathf.Cos(a) * HalfWidth(s), s * length * 0.5f);
    }

    void Build()
    {
        dirty = false;
        if (mesh == null)
        {
            mesh = new Mesh { name = "LF_GuitarBody", hideFlags = HideFlags.HideAndDontSave };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        mesh.Clear();

        int n = outlineSegments;
        float h = thickness * 0.5f;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();

        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = Outline(i), p1 = Outline((i + 1) % n);
            Vector3 f0 = new Vector3(p0.x, p0.y, -h), f1 = new Vector3(p1.x, p1.y, -h);   // 앞(-z, 객석 쪽)
            Vector3 b0 = new Vector3(p0.x, p0.y, h), b1 = new Vector3(p1.x, p1.y, h);

            // 옆면 (정점 4개를 면마다 새로 만듦)
            int s = v.Count;
            v.Add(f0); v.Add(f1); v.Add(b0); v.Add(b1);
            uv.Add(new Vector2((float)i / n, 0f)); uv.Add(new Vector2((float)(i + 1) / n, 0f));
            uv.Add(new Vector2((float)i / n, 1f)); uv.Add(new Vector2((float)(i + 1) / n, 1f));
            tri.Add(s); tri.Add(s + 1); tri.Add(s + 2);
            tri.Add(s + 2); tri.Add(s + 1); tri.Add(s + 3);

            // 앞면 뚜껑
            s = v.Count;
            v.Add(new Vector3(0f, 0f, -h)); v.Add(f1); v.Add(f0);
            uv.Add(new Vector2(0.5f, 0.5f)); uv.Add(Planar(p1)); uv.Add(Planar(p0));
            tri.Add(s); tri.Add(s + 1); tri.Add(s + 2);

            // 뒷면 뚜껑
            s = v.Count;
            v.Add(new Vector3(0f, 0f, h)); v.Add(b0); v.Add(b1);
            uv.Add(new Vector2(0.5f, 0.5f)); uv.Add(Planar(p0)); uv.Add(Planar(p1));
            tri.Add(s); tri.Add(s + 1); tri.Add(s + 2);
        }

        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    Vector2 Planar(Vector2 p)
    {
        float w = (waist + lowerBout) * 2f;
        return new Vector2(0.5f + p.x / w, 0.5f + p.y / length);
    }

    void OnDisable()
    {
        if (mesh != null) DestroyImmediate(mesh);
        mesh = null;
    }
}
