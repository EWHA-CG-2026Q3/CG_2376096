using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 제출 직전 점검: 이름표를 발표자료 양식의 항목 이름과 맞추고, 반사 프로브를 구운 뒤 씬을 저장한다.
public static class LF_FinalCheck
{
    // 지금 이름표 → 양식(요구 항목 지도)의 항목 이름에 맞춘 이름표
    static readonly string[,] Map =
    {
        { "[중간] ① 반복문 메시: 원기둥과 원뿔",       "[중간] ① 반복문 메시: 원기둥과 원뿔" },
        { "[중간] ④ 변환: 무빙헤드 계층",              "[중간] ④ 변환: 무빙헤드 계층" },
        { "[중간] 추가 요소(④ 변환 하나 더): 미러볼",  "[중간] 추가 요소: 미러볼" },
        { "[기말] 코드 메시: 바 아치",                 "[기말] 코드 메시: 바 아치" },
        { "[기말] ProBuilder 메시: 스테이지 모니터",   "[기말] ProBuilder 메시: 스테이지 모니터" },
        { "[기말] ⑤ 조명: 무대 Blinn-Phong",           "[기말] ⑤ 조명 1: 무대 Blinn-Phong" },
        { "[기말] ⑤ 조명: 빛줄기 페이드",              "[기말] ⑤ 조명 2: 빛줄기 페이드" },
        { "[기말] ⑥ 카메라 경로: 투어 카메라",         "[기말] ⑥ 카메라 경로: 투어 카메라" },
        { "[기말] ⑥ 곡면 메시: 무대 커튼",             "[기말] ⑥ 곡면 메시: 무대 커튼" },
        { "[기말] 심화 데칼: 바닥 로고",               "[기말] 심화: 데칼: 바닥 로고" },
        { "[기말] 심화 포스트프로세싱: 비네트, 색 보정", "[기말] 심화: 포스트프로세싱: 비네트, 색 보정" },
        { "[기말] 심화 반사: 바 카운터 상판",          "[기말] 심화: 반사: 바 카운터 상판" },
    };

    [MenuItem("Tools/Final/3. Final Check (labels + bake + save)")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.path.EndsWith("LiveHouse_Final.unity"))
        {
            Debug.LogError("[Final] LiveHouse_Final 씬을 먼저 여세요.");
            return;
        }

        RebuildMonitor();
        MakeBloomZones();

        int renamed = 0, total = 0;
        foreach (var fl in Object.FindObjectsByType<FinalLabel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            total++;
            var so = new SerializedObject(fl);
            var p = so.FindProperty("label");
            if (p == null) continue;
            for (int i = 0; i < Map.GetLength(0); i++)
            {
                if (p.stringValue == Map[i, 0] && p.stringValue != Map[i, 1])
                {
                    p.stringValue = Map[i, 1];
                    so.ApplyModifiedProperties();
                    renamed++;
                }
            }
        }
        Debug.Log($"[Final] 이름표 {total}개 중 {renamed}개 이름을 양식에 맞췄습니다.");

        // 반사 프로브 굽기 (바 카운터 상판이 주변을 비추게)
        var probe = GameObject.Find("ReflectionProbe_Room");
        var rp = probe != null ? probe.GetComponent<ReflectionProbe>() : Object.FindFirstObjectByType<ReflectionProbe>();
        if (rp != null)
        {
            string path = "Assets/Final/LF_ReflectionProbe.exr";
            if (Lightmapping.BakeReflectionProbe(rp, path))
            {
                AssetDatabase.ImportAsset(path);
                rp.bakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                EditorUtility.SetDirty(rp);
                Debug.Log("[Final] Reflection Probe를 구웠습니다: " + path);
            }
            else Debug.LogError("[Final] Reflection Probe 굽기 실패");
        }
        else Debug.LogError("[Final] Reflection Probe가 없습니다.");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Final] 점검 완료, 씬 저장함.");
    }

    // ---------------- ProBuilder 메시: 스테이지 모니터 ----------------
    // 큐브 하나에서 정점 이동 2번 + Extrude 4번으로 만든 바닥 모니터(쐐기 스피커)
    //  1) 객석 쪽 윗 정점을 내려 쐐기 모양
    //  2) 스피커 면: 0만큼 밀어낸 뒤 안쪽으로 줄여 테두리를 만들고, 다시 안으로 밀어 넣어 그릴 홈
    //  3) 뒷면: 밀어낸 뒤 줄여 뒤쪽 앰프 뭉치
    //  4) 밑면: 밀어낸 뒤 줄여 받침
    public static GameObject BuildMonitor(Transform parent, Material mat, Vector3 pos)
    {
        var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(0.9f, 0.55f, 0.6f));
        pb.name = "StageMonitor_PB";
        pb.transform.SetParent(parent, false);
        pb.transform.position = pos;

        float top = pb.positions.Max(p => p.y);
        float front = pb.positions.Min(p => p.z);
        var frontTop = new List<int>();
        for (int i = 0; i < pb.positions.Count; i++)
        {
            var p = pb.positions[i];
            if (p.y > top - 0.001f && p.z < front + 0.001f) frontTop.Add(i);
        }
        pb.TranslateVertices(frontTop, new Vector3(0f, -0.32f, 0f));

        var slope = pb.faces.OrderByDescending(f => UnityEngine.ProBuilder.Math.Normal(pb, f).y).First();
        pb.Extrude(new[] { slope }, ExtrudeMethod.FaceNormal, 0f);
        ScaleFace(pb, slope, 0.8f);
        pb.Extrude(new[] { slope }, ExtrudeMethod.FaceNormal, -0.05f);

        var back = pb.faces.OrderByDescending(f => UnityEngine.ProBuilder.Math.Normal(pb, f).z).First();
        pb.Extrude(new[] { back }, ExtrudeMethod.FaceNormal, 0.14f);
        ScaleFace(pb, back, 0.7f);

        var bottom = pb.faces.OrderBy(f => UnityEngine.ProBuilder.Math.Normal(pb, f).y).First();
        pb.Extrude(new[] { bottom }, ExtrudeMethod.FaceNormal, 0.04f);
        ScaleFace(pb, bottom, 0.85f);

        pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
        pb.ToMesh();
        pb.Refresh();
        return pb.gameObject;
    }

    // 면의 정점들을 면 가운데 쪽으로 s배 모음 (붙어 있는 정점도 함께 움직임)
    static void ScaleFace(ProBuilderMesh pb, Face f, float s)
    {
        var idx = f.distinctIndexes.ToArray();
        var pos = pb.positions.ToArray();
        Vector3 c = Vector3.zero;
        foreach (var i in idx) c += pos[i];
        c /= idx.Length;
        foreach (var i in idx)
        {
            Vector3 target = c + (pos[i] - c) * s;
            pb.TranslateVertices(new[] { i }, target - pb.positions[i]);
        }
    }

    static void RebuildMonitor()
    {
        var old = GameObject.Find("StageMonitor_PB");
        Transform parent = old != null ? old.transform.parent : null;
        Material mat = old != null ? old.GetComponent<MeshRenderer>().sharedMaterial : null;
        float x = old != null ? old.transform.position.x : -3.1f;
        float z = old != null ? old.transform.position.z : 4.55f;
        if (old != null) Object.DestroyImmediate(old);
        // 무대 높이 0.6 + 본체 절반 0.275 + 받침 0.04
        var go = BuildMonitor(parent, mat, new Vector3(x, 0.6f + 0.275f + 0.04f, z));
        var fl = go.AddComponent<FinalLabel>();
        var so = new SerializedObject(fl);
        so.FindProperty("label").stringValue = "[기말] ProBuilder 메시: 스테이지 모니터";
        so.ApplyModifiedProperties();
        Debug.Log("[Final] 스테이지 모니터를 Extrude 4번으로 다시 만들었습니다.");
    }

    // ---------------- 구역별 Bloom ----------------
    // 전체(Global): Threshold 1, Intensity 1.5 (객석 가운데)
    // 무대 구역: Bloom을 세게 → 빛줄기, 무빙헤드, 미러볼 반짝임이 번져 공연 분위기
    // 바·엔지니어석 구역: Bloom을 약하게 → 바 조명과 노트북 화면이 번지지 않아 소품이 또렷
    static void MakeBloomZones()
    {
        MakeZone("BloomZone_Stage", new Vector3(0f, 1.75f, 5.6f), new Vector3(12.2f, 3.5f, 4.3f),
                 "Assets/Final/LF_Bloom_Stage.asset", 0.8f, 2.5f, 0.75f);
        MakeZone("BloomZone_Back", new Vector3(0f, 1.75f, -5.8f), new Vector3(12.2f, 3.5f, 3f),
                 "Assets/Final/LF_Bloom_Back.asset", 1.3f, 0.5f, 0.6f);
    }

    static void MakeZone(string name, Vector3 center, Vector3 size, string profilePath, float threshold, float intensity, float scatter)
    {
        var old = GameObject.Find(name);
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject(name);
        var root = GameObject.Find("Final_Additions");
        if (root != null) go.transform.SetParent(root.transform, false);
        go.transform.position = center;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;
        var v = go.AddComponent<Volume>();
        v.isGlobal = false;
        v.blendDistance = 2f;
        v.priority = 1f;

        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, profilePath); }
        if (!p.TryGet(out Bloom b)) { b = p.Add<Bloom>(false); b.name = "Bloom"; AssetDatabase.AddObjectToAsset(b, p); }
        b.active = true;
        b.threshold.Override(threshold);
        b.intensity.Override(intensity);
        b.scatter.Override(scatter);
        EditorUtility.SetDirty(b);
        EditorUtility.SetDirty(p);
        v.sharedProfile = p;
    }
}
