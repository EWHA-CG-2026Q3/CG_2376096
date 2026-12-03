using System.Collections.Generic;
using UnityEngine;

// [기말] ⑥ 곡면 메시: 무대 커튼
// 수업의 Bilinear Patch(제어점 4개)를 3차 Bezier 곡면 패치(제어점 4 x 4)로 바꾸고,
// 패치를 가로로 이어 붙인 뒤 제어점의 깊이(z)를 시간에 따라 움직여 천이 일렁이게 한다.
//   P(u, v) = sum_i sum_j B_i(v) * B_j(u) * C[i, j]    (B는 3차 Bernstein 기저)
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class LF_CurtainSurface : MonoBehaviour
{
    [Range(1, 6)] public int patches = 3;          // 가로로 이어 붙이는 패치 수
    [Range(4, 40)] public int uSteps = 16;         // 패치 하나의 가로 분할 수
    [Range(4, 40)] public int vSteps = 20;         // 세로 분할 수
    public float width = 8.8f;
    public float height = 2.8f;
    public float foldDepth = 0.28f;                // 주름 깊이
    public float waveSpeed = 0.7f;
    public float waveAmount = 0.35f;               // 일렁이는 정도 (주름 깊이에 곱함)
    public bool animate = true;

    Mesh mesh;
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<int> tris = new List<int>();

    void OnEnable() { Build(); }
    void OnValidate() { Build(); }
    void Update() { if (animate) Build(); }

    static float Bernstein(int i, float t)
    {
        float s = 1f - t;
        switch (i)
        {
            case 0: return s * s * s;
            case 1: return 3f * t * s * s;
            case 2: return 3f * t * t * s;
            default: return t * t * t;
        }
    }

    // 전체 제어점 열(column) c의 위치: 가로로 고르게, 깊이는 번갈아 앞뒤로 (주름)
    Vector3 ControlPoint(int row, int column, int totalColumns, float time)
    {
        float x = ((float)column / (totalColumns - 1) - 0.5f) * width;
        float y = (float)row / 3f * height;
        float side = (column % 2 == 0) ? 1f : -1f;                       // 번갈아 앞/뒤
        float hang = Mathf.Lerp(1f, 0.25f, row / 3f);                      // 위로 갈수록 레일에 고정되어 주름이 작아짐
        float wave = 1f + waveAmount * Mathf.Sin(time * waveSpeed + column * 1.3f + row * 0.7f);
        float z = side * foldDepth * hang * wave;
        return new Vector3(x, y, z);
    }

    void Build()
    {
        if (mesh == null)
        {
            mesh = new Mesh { name = "LF_Curtain", hideFlags = HideFlags.HideAndDontSave };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        mesh.Clear();
        verts.Clear(); uvs.Clear(); tris.Clear();

        float time = Application.isPlaying ? Time.time : 0f;
        int totalColumns = patches * 3 + 1;
        var cp = new Vector3[4, 4];

        for (int p = 0; p < patches; p++)
        {
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                    cp[r, c] = ControlPoint(r, p * 3 + c, totalColumns, time);

            int start = verts.Count;
            for (int iu = 0; iu <= uSteps; iu++)
            {
                float u = (float)iu / uSteps;
                for (int iv = 0; iv <= vSteps; iv++)
                {
                    float v = (float)iv / vSteps;
                    Vector3 pos = Vector3.zero;
                    for (int r = 0; r < 4; r++)
                        for (int c = 0; c < 4; c++)
                            pos += Bernstein(r, v) * Bernstein(c, u) * cp[r, c];
                    verts.Add(pos);
                    uvs.Add(new Vector2((p + u) / patches * 4f, v));
                }
            }
            int stride = vSteps + 1;
            for (int iu = 0; iu < uSteps; iu++)
            {
                for (int iv = 0; iv < vSteps; iv++)
                {
                    int a = start + iu * stride + iv;      // (u, v)
                    int b = a + 1;                         // (u, v+1)
                    int c2 = a + stride;                   // (u+1, v)
                    int d = c2 + 1;                        // (u+1, v+1)
                    // -z 쪽(객석)에서 볼 때 시계 방향이 앞면
                    tris.Add(a); tris.Add(b); tris.Add(c2);
                    tris.Add(c2); tris.Add(b); tris.Add(d);
                }
            }
        }

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    void OnDisable()
    {
        if (mesh != null) DestroyImmediate(mesh);
        mesh = null;
    }
}
