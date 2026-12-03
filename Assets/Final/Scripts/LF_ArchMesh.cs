using System.Collections.Generic;
using UnityEngine;

// [기말] 코드 메시: 바 아치
// 두 다리(직선)와 반원 아치로 이어지는 띠 모양 프레임을 반복문으로 만든다.
//  - 중심선을 따라 바깥 곡선(반지름 outerRadius)과 안쪽 곡선(innerRadius)의 점을 같은 개수로 뽑고,
//    k번째 바깥 점과 k번째 안쪽 점을 이어 띠(앞면/뒷면)를 만든다.
//  - 윗면(바깥 곡선)과 안쪽 면, 다리 끝 면도 같은 반복문에서 만들고, 면마다 정점을 따로 만들어 각져 보이게 한다.
//  - arcSegments(아치를 몇 조각으로 나눌지)를 Inspector에서 바꾸면 곡선이 거칠어지거나 매끈해진다.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class LF_ArchMesh : MonoBehaviour
{
    [Range(3, 40)] public int arcSegments = 12;
    public float outerRadius = 1.6f;
    public float innerRadius = 1.4f;
    public float legHeight = 1.1f;
    public float depth = 0.22f;
    public Vector2 uvTiling = new Vector2(3f, 1f);

    Mesh mesh;
    bool dirty = true;
    List<Vector3> v = new List<Vector3>();
    List<Vector2> uv = new List<Vector2>();
    List<int> tri = new List<int>();

    void OnEnable() { dirty = true; Build(); }
    void OnValidate() { dirty = true; }
    void Update() { if (dirty) Build(); }

    // 한 곡선(반지름 r)의 점 목록: 왼쪽 다리 아래 -> 아치 -> 오른쪽 다리 아래
    List<Vector2> Path(float r)
    {
        var p = new List<Vector2>();
        p.Add(new Vector2(-r, 0f));
        for (int j = 0; j <= arcSegments; j++)
        {
            float a = Mathf.PI - Mathf.PI * j / arcSegments;     // 180도 -> 0도
            p.Add(new Vector2(Mathf.Cos(a) * r, legHeight + Mathf.Sin(a) * r));
        }
        p.Add(new Vector2(r, 0f));
        return p;
    }

    // 사각형 하나 (정점 4개를 새로 만듦). outwardHint 쪽이 앞면이 되도록 삼각형 순서를 자동으로 맞춘다
    void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 outwardHint)
    {
        int s = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(n, outwardHint) >= 0f)
        {
            tri.Add(s); tri.Add(s + 1); tri.Add(s + 2);
            tri.Add(s); tri.Add(s + 2); tri.Add(s + 3);
        }
        else
        {
            tri.Add(s); tri.Add(s + 2); tri.Add(s + 1);
            tri.Add(s); tri.Add(s + 3); tri.Add(s + 2);
        }
    }

    void Build()
    {
        dirty = false;
        if (mesh == null)
        {
            mesh = new Mesh { name = "LF_Arch", hideFlags = HideFlags.HideAndDontSave };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        mesh.Clear();
        v.Clear(); uv.Clear(); tri.Clear();

        var outer = Path(outerRadius);
        var inner = Path(innerRadius);
        int m = outer.Count;
        float h = depth * 0.5f;
        float totalH = legHeight + outerRadius;
        float lengthSum = 0f;

        for (int k = 0; k < m - 1; k++)
        {
            Vector2 o0 = outer[k], o1 = outer[k + 1], i0 = inner[k], i1 = inner[k + 1];
            float u0 = lengthSum, u1 = lengthSum + (o1 - o0).magnitude;
            lengthSum = u1;
            float t0 = u0 / (Mathf.PI * outerRadius + 2f * legHeight) * uvTiling.x;
            float t1 = u1 / (Mathf.PI * outerRadius + 2f * legHeight) * uvTiling.x;

            // 앞면(-z)과 뒷면(+z): 바깥 점 k, k+1 / 안쪽 점 k, k+1 을 잇는 띠
            AddQuad(new Vector3(o0.x, o0.y, -h), new Vector3(o1.x, o1.y, -h), new Vector3(i1.x, i1.y, -h), new Vector3(i0.x, i0.y, -h),
                    new Vector2(t0, 1f), new Vector2(t1, 1f), new Vector2(t1, 0f), new Vector2(t0, 0f), new Vector3(0f, 0f, -1f));
            AddQuad(new Vector3(o0.x, o0.y, h), new Vector3(o1.x, o1.y, h), new Vector3(i1.x, i1.y, h), new Vector3(i0.x, i0.y, h),
                    new Vector2(t0, 1f), new Vector2(t1, 1f), new Vector2(t1, 0f), new Vector2(t0, 0f), new Vector3(0f, 0f, 1f));

            // 바깥 옆면 (아치 윗면, 다리 바깥쪽)
            Vector2 mo = (o0 + o1) * 0.5f;
            Vector3 outHint = new Vector3(mo.x, mo.y > legHeight ? mo.y - legHeight : 0f, 0f);
            AddQuad(new Vector3(o0.x, o0.y, -h), new Vector3(o1.x, o1.y, -h), new Vector3(o1.x, o1.y, h), new Vector3(o0.x, o0.y, h),
                    new Vector2(t0, 0f), new Vector2(t1, 0f), new Vector2(t1, uvTiling.y), new Vector2(t0, uvTiling.y), outHint);
            // 안쪽 옆면 (아치 안쪽, 다리 안쪽)
            AddQuad(new Vector3(i0.x, i0.y, -h), new Vector3(i1.x, i1.y, -h), new Vector3(i1.x, i1.y, h), new Vector3(i0.x, i0.y, h),
                    new Vector2(t0, 0f), new Vector2(t1, 0f), new Vector2(t1, uvTiling.y), new Vector2(t0, uvTiling.y), -outHint);
        }

        // 다리 끝 면(바닥)
        foreach (int k in new[] { 0, m - 1 })
        {
            Vector2 o = outer[k], i = inner[k];
            AddQuad(new Vector3(o.x, 0f, -h), new Vector3(o.x, 0f, h), new Vector3(i.x, 0f, h), new Vector3(i.x, 0f, -h),
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector3(0f, -1f, 0f));
        }

        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    void OnDisable()
    {
        if (mesh != null) DestroyImmediate(mesh);
        mesh = null;
    }
}
