using UnityEngine;

// 메시의 정점마다 색을 칠한다 (mesh.colors). S20_VertexColor 셰이더가 이 정점 색을 읽어서 쓴다
// S13_OctahedronMesh 같은 직접 만든 메시는 정점 색이 없어서, 정점 번호마다 다른 색을 넣어 준다
// DefaultExecutionOrder: 메시를 만드는 스크립트(OnEnable)보다 나중에 실행되도록 함
[ExecuteAlways]
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(MeshFilter))]
public class S23_VertexColorPaint : MonoBehaviour
{
    void OnEnable() { Paint(); }
    void Start() { Paint(); }

    void Paint()
    {
        Mesh mesh = GetComponent<MeshFilter>().sharedMesh;
        if (mesh == null || mesh.vertexCount == 0) return;

        Color[] colors = new Color[mesh.vertexCount];
        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = Color.HSVToRGB((float)i / colors.Length, 0.75f, 1f);   // 정점 번호마다 색상환의 다른 색
        }
        mesh.colors = colors;
    }
}
