using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// 네 모서리(Transform)로 둘러싸인 면(bilinear patch)을 실제 Mesh로 만든다
// P(u,v) = (1-u)(1-v)*P00 + u(1-v)*P10 + (1-u)v*P01 + uv*P11
// 같은 스크립트로 나뭇잎과 파빌리온 캐노피를 만든다: 네 모서리를 어디에 두느냐에 따라 모양이 달라짐
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class S23_BilinearPatch : MonoBehaviour
{
    public Transform corner00;   // u=0, v=0
    public Transform corner10;   // u=1, v=0
    public Transform corner01;   // u=0, v=1
    public Transform corner11;   // u=1, v=1
    [Range(1, 20)] public int uSegments = 8;   // 가로로 나눌 칸 수
    [Range(1, 20)] public int vSegments = 8;   // 세로로 나눌 칸 수

    Mesh mesh;
    Vector3 p00, p10, p01, p11;   // 지난번에 만든 모서리 위치 (움직였을 때만 다시 만들기 위해 기억)
    int lastU, lastV;

    void OnEnable()
    {
        mesh = new Mesh { name = "S23_BilinearPatch", hideFlags = HideFlags.HideAndDontSave };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        BuildMesh();
    }

    void OnDisable()
    {
        if (mesh != null) DestroyImmediate(mesh);
    }

    void OnValidate()
    {
        if (mesh != null) BuildMesh();
    }

    void Update()
    {
        if (corner00 == null || corner10 == null || corner01 == null || corner11 == null) return;
        bool moved = corner00.position != p00 || corner10.position != p10 ||
                     corner01.position != p01 || corner11.position != p11 ||
                     uSegments != lastU || vSegments != lastV;
        if (moved) BuildMesh();
    }

    void BuildMesh()
    {
        if (mesh == null || corner00 == null || corner10 == null || corner01 == null || corner11 == null) return;

        int uCount = uSegments + 1;   // 점 수는 칸 수보다 하나 많음 (칸 2개 = 점 3개)
        int vCount = vSegments + 1;

        Vector3[] vertices = new Vector3[uCount * vCount];   // 격자 전체 점의 위치
        Vector2[] uv = new Vector2[vertices.Length];          // 각 점의 텍스처 좌표

        for (int j = 0; j < vCount; j++)                      // 세로(v) 방향으로 한 줄씩
        {
            float v = (float)j / vSegments;                   // 줄 번호를 0~1 비율로
            for (int i = 0; i < uCount; i++)                  // 가로(u) 방향으로 한 칸씩
            {
                float u = (float)i / uSegments;               // 칸 번호를 0~1 비율로
                int index = j * uCount + i;                   // 2차원 (i, j)를 1차원 index로

                // bilinear patch 공식: 네 모서리를 (u, v) 비율로 섞음
                Vector3 worldPos =
                    (1 - u) * (1 - v) * corner00.position +
                    u * (1 - v) * corner10.position +
                    (1 - u) * v * corner01.position +
                    u * v * corner11.position;

                vertices[index] = transform.InverseTransformPoint(worldPos);   // 월드 → 로컬
                uv[index] = new Vector2(u, v);                                  // 같은 (u, v)를 텍스처 좌표로
            }
        }

        int[] triangles = new int[uSegments * vSegments * 6];   // 칸 수 x 삼각형 2개 x 꼭짓점 3개
        int t = 0;
        for (int j = 0; j < vSegments; j++)                      // 칸 기준이라 Segments
        {
            for (int i = 0; i < uSegments; i++)
            {
                int a = j * uCount + i, b = a + 1, c = a + uCount, d = c + 1;   // 칸 하나의 네 꼭짓점
                triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;     // 삼각형 1
                triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;     // 삼각형 2
            }
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        p00 = corner00.position; p10 = corner10.position;
        p01 = corner01.position; p11 = corner11.position;
        lastU = uSegments; lastV = vSegments;

#if UNITY_EDITOR
        SceneView.RepaintAll();   // 에디터에서 화면을 바로 갱신
#endif
    }
}
