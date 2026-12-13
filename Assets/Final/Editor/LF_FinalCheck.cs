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
        { "[기말] ⑥ 곡면 메시: 무대 커튼",             "[기말] ⑥ 곡면 메시: 대기실 출입구 커튼" },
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
        RebuildKeyboard();
        foreach (var n in new[] { "Guitar", "Bass" })
        {
            var g = GameObject.Find(n);
            if (g != null) AddGuitarDetails(g, n == "Bass");
        }
        MakeBloomZones();
        MakeWallArt();
        BuildBackstageDoor();
        RebuildTourPath();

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

        // 바 상판: 금속은 반사에 자기 색을 곱하므로, 거의 검정(0.07)이면 반사도 사라짐 → 밝은 스테인리스로
        var barTop = AssetDatabase.LoadAssetAtPath<Material>("Assets/Final/Materials/LF_BarTop.mat");
        if (barTop != null)
        {
            barTop.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.88f));
            barTop.SetFloat("_Metallic", 1f);
            barTop.SetFloat("_Smoothness", 0.985f);   // 거의 거울처럼 또렷하게 비침
            EditorUtility.SetDirty(barTop);
        }

        // Baked 반사 프로브는 "Reflection Probe Static"으로 표시된 물체만 찍는다.
        // 코드로 만든 물체에는 이 표시가 없어서 하늘만 찍혔으므로, 모든 렌더러에 이 표시 하나만 더한다
        // (Batching Static 등은 건드리지 않아 무빙헤드, 미러볼처럼 움직이는 물체도 그대로 움직임)
        int marked = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer) continue;
            var go = r.gameObject;
            var f = GameObjectUtility.GetStaticEditorFlags(go);
            if ((f & StaticEditorFlags.ReflectionProbeStatic) == 0)
            {
                GameObjectUtility.SetStaticEditorFlags(go, f | StaticEditorFlags.ReflectionProbeStatic);
                marked++;
            }
        }
        Debug.Log("[Final] 반사에 찍히도록 Reflection Probe Static을 " + marked + "개 물체에 표시했습니다.");

        // 반사 프로브 굽기 (바 카운터 상판이 주변을 비추게)
        var probe = GameObject.Find("ReflectionProbe_Room");
        var rp = probe != null ? probe.GetComponent<ReflectionProbe>() : Object.FindFirstObjectByType<ReflectionProbe>();
        if (rp != null)
        {
            string path = "Assets/Final/LF_ReflectionProbe.exr";
            rp.cullingMask = ~0;                          // 모든 레이어(벽, 바, 포스터)를 찍음
            rp.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
            rp.resolution = 512;
            if (Lightmapping.BakeReflectionProbe(rp, path))
            {
                AssetDatabase.ImportAsset(path);
                // 구운 큐브맵을 씬에 직접 연결해 둔다 (Baked 방식은 Lighting Data가 없으면 씬을 다시 열 때 비어 버림)
                rp.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                MakeRealtime(rp);
                EditorUtility.SetDirty(rp);
                Debug.Log("[Final] Reflection Probe를 구웠습니다: " + path);
            }
            else Debug.LogError("[Final] Reflection Probe 굽기 실패");
        }
        else Debug.LogError("[Final] Reflection Probe가 없습니다.");

        BakeBarProbe();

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
        var off = so.FindProperty("offset");
        if (off != null) off.vector3Value = new Vector3(0f, 0.5f, 0f);   // 기본(1.5m 위)은 키 작은 모니터에서 너무 높음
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

    // ---------------- 무대 키보드(신시사이저) ----------------
    // 61건반(흰 건반 36 + 검은 건반 25), 양옆 마감판, 피치/모듈레이션 휠,
    // 뒤쪽 조작부(LCD 화면, 노브 8개, 버튼 10개), X자 스탠드, 서스테인 페달
    public static GameObject BuildKeyboard(Transform parent, Vector3 pos)
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var body = Mat("LF_KeyboardBody", lit, new Color(0.04f, 0.04f, 0.05f), 0.45f, 0f);
        var white = Mat("LF_KeyboardKeys", lit, new Color(0.92f, 0.91f, 0.88f), 0.55f, 0f);
        var black = Mat("LF_KeyboardBlackKeys", lit, new Color(0.02f, 0.02f, 0.02f), 0.8f, 0f);
        var metal = Mat("LF_KeyboardStand", lit, new Color(0.25f, 0.25f, 0.27f), 0.6f, 0.8f);
        var knob = Mat("LF_KeyboardKnob", lit, new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f);
        var button = Mat("LF_KeyboardButton", lit, new Color(0.9f, 0.35f, 0.15f), 0.4f, 0f);
        var screen = Mat("LF_KeyboardScreen", unlit, new Color(0.35f, 0.85f, 1f), 0f, 0f);

        var kb = new GameObject("Keyboard");
        kb.transform.SetParent(parent, false);
        kb.transform.position = pos;

        // 본체와 양옆 마감판
        B(kb, "Chassis", new Vector3(0f, 0.79f, 0f), new Vector3(1.12f, 0.06f, 0.36f), body);
        B(kb, "CheekL", new Vector3(-0.578f, 0.81f, 0f), new Vector3(0.035f, 0.1f, 0.36f), body);
        B(kb, "CheekR", new Vector3(0.578f, 0.81f, 0f), new Vector3(0.035f, 0.1f, 0.36f), body);

        // 건반: 흰 건반 36개, 옥타브마다 C D F G A 뒤에 검은 건반 (61건반)
        float pitch = 0.0265f, x0 = -0.47f;
        var keys = new GameObject("Keys"); keys.transform.SetParent(kb.transform, false);
        for (int w = 0; w < 36; w++)
        {
            float x = x0 + pitch * (w + 0.5f);
            B(keys, "W" + w, new Vector3(x, 0.831f, 0.095f), new Vector3(0.0245f, 0.022f, 0.15f), white);
            int n = w % 7;   // 0=C 1=D 2=E 3=F 4=G 5=A 6=B
            if (w < 35 && n != 2 && n != 6)
                B(keys, "K" + w, new Vector3(x0 + pitch * (w + 1), 0.851f, 0.072f), new Vector3(0.014f, 0.018f, 0.09f), black);
        }

        // 피치/모듈레이션 휠
        Cylinder(kb, "PitchWheel", new Vector3(-0.535f, 0.835f, 0.09f), new Vector3(0.05f, 0.006f, 0.05f), new Vector3(0f, 0f, 90f), body);
        Cylinder(kb, "ModWheel", new Vector3(-0.505f, 0.835f, 0.09f), new Vector3(0.05f, 0.006f, 0.05f), new Vector3(0f, 0f, 90f), body);

        // 뒤쪽 조작부: LCD, 노브, 버튼
        B(kb, "ControlPanel", new Vector3(0f, 0.835f, -0.11f), new Vector3(1.06f, 0.025f, 0.11f), body);
        B(kb, "Screen", new Vector3(0f, 0.849f, -0.11f), new Vector3(0.16f, 0.004f, 0.05f), screen);
        for (int i = 0; i < 8; i++)
            Cylinder(kb, "Knob" + i, new Vector3(-0.45f + i * 0.042f, 0.855f, -0.11f), new Vector3(0.024f, 0.008f, 0.024f), Vector3.zero, knob);
        for (int i = 0; i < 10; i++)
            B(kb, "Button" + i, new Vector3(0.14f + (i % 5) * 0.07f, 0.85f, i < 5 ? -0.13f : -0.09f), new Vector3(0.04f, 0.008f, 0.018f), i % 3 == 0 ? button : body);

        // X자 스탠드: 앞뒤 두 겹의 엇갈린 다리, 바닥 받침, 위쪽 받침대, 가운데 조임 노브
        var stand = new GameObject("XStand"); stand.transform.SetParent(kb.transform, false);
        foreach (float z in new[] { -0.1f, 0.1f })
        {
            BR(stand, "ArmA", new Vector3(0f, 0.39f, z), new Vector3(1.06f, 0.03f, 0.03f), new Vector3(0f, 0f, 44f), metal);
            BR(stand, "ArmB", new Vector3(0f, 0.39f, z), new Vector3(1.06f, 0.03f, 0.03f), new Vector3(0f, 0f, -44f), metal);
        }
        foreach (float x in new[] { -0.38f, 0.38f })
        {
            B(stand, "Foot", new Vector3(x, 0.015f, 0f), new Vector3(0.04f, 0.03f, 0.42f), body);
            B(stand, "Support", new Vector3(x, 0.745f, 0f), new Vector3(0.03f, 0.03f, 0.38f), metal);
        }
        Cylinder(stand, "Pivot", new Vector3(0f, 0.39f, 0f), new Vector3(0.05f, 0.12f, 0.05f), new Vector3(90f, 0f, 0f), knob);

        // 서스테인 페달 (연주자 쪽 바닥)
        BR(kb, "SustainPedal", new Vector3(0.25f, 0.02f, 0.38f), new Vector3(0.08f, 0.03f, 0.2f), new Vector3(-6f, 0f, 0f), body);
        return kb;
    }

    static void RebuildKeyboard()
    {
        var old = GameObject.Find("Keyboard");
        Transform parent = old != null ? old.transform.parent : null;
        Vector3 pos = old != null ? old.transform.position : new Vector3(3.6f, 0.6f, 4.8f);
        Quaternion rot = old != null ? old.transform.rotation : Quaternion.identity;
        if (old != null) Object.DestroyImmediate(old);
        var kb = BuildKeyboard(parent, pos);
        kb.transform.rotation = rot;
        Debug.Log("[Final] 키보드를 61건반, 휠, 조작부, X자 스탠드로 다시 만들었습니다.");
    }

    static Material Mat(string name, Shader shader, Color c, float smooth, float metallic)
    {
        string path = "Assets/Final/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else m.shader = shader;
        m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject B(GameObject parent, string name, Vector3 lp, Vector3 scale, Material m)
    {
        return BR(parent, name, lp, scale, Vector3.zero, m);
    }

    static GameObject BR(GameObject parent, string name, Vector3 lp, Vector3 scale, Vector3 euler, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent.transform, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    static void Cylinder(GameObject parent, string name, Vector3 lp, Vector3 scale, Vector3 euler, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = name;
        g.transform.SetParent(parent.transform, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
    }

    // ---------------- 기타와 베이스 디테일 ----------------
    // 지판, 프렛(12평균율 간격), 포지션 마크, 줄(기타 6, 베이스 4), 브리지, 픽업과 폴피스,
    // 픽가드, 볼륨·톤 노브, 헤드의 줄감개, 기타 스탠드
    public static void AddGuitarDetails(GameObject g, bool bass)
    {
        var old = g.transform.Find("Details");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var bodyMesh = g.GetComponentInChildren<LF_GuitarBodyMesh>();
        var neckT = g.transform.Find("Neck");
        if (bodyMesh == null || neckT == null) return;

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var metal = Mat("LF_GuitarMetal", lit, new Color(0.82f, 0.82f, 0.85f), 0.85f, 1f);
        var dark = Mat("LF_GuitarPickup", lit, new Color(0.03f, 0.03f, 0.03f), 0.5f, 0f);
        var board = Mat("LF_GuitarFingerboard", lit, new Color(0.13f, 0.07f, 0.04f), 0.35f, 0f);
        var guard = bass ? Mat("LF_BassPickguard", lit, new Color(0.08f, 0.08f, 0.09f), 0.7f, 0f)
                         : Mat("LF_GuitarPickguard", lit, new Color(0.93f, 0.92f, 0.88f), 0.7f, 0f);
        var inlay = Mat("LF_GuitarInlay", lit, new Color(0.95f, 0.95f, 0.92f), 0.6f, 0f);

        var d = new GameObject("Details");
        d.transform.SetParent(g.transform, false);

        float L = bodyMesh.length, neck = neckT.localScale.y;
        float zf = -bodyMesh.thickness * 0.5f;                 // 몸통 앞면 (객석 쪽 -z)
        float yc = L * 0.5f + 0.02f;                           // 몸통 가운데 높이
        float yNut = L + neck - 0.03f;                         // 너트(목 꼭대기)
        float yBridge = yc - 0.24f * L;
        float neckFront = neckT.localPosition.z - neckT.localScale.z * 0.5f;
        int strings = bass ? 4 : 6;

        // 지판과 프렛: 너트에서 k번째 프렛까지의 거리 = 줄 길이 × (1 − 2^(−k/12))
        float scale = yNut - yBridge;
        float yNeckBottom = L - 0.01f;
        B(d, "Fingerboard", new Vector3(0f, (yNut + yNeckBottom) * 0.5f, neckFront - 0.002f),
          new Vector3(0.048f, yNut - yNeckBottom, 0.004f), board);
        for (int k = 1; k <= 22; k++)
        {
            float y = yNut - scale * (1f - Mathf.Pow(2f, -k / 12f));
            if (y < yNeckBottom) break;
            B(d, "Fret" + k, new Vector3(0f, y, neckFront - 0.0045f), new Vector3(0.048f, 0.0018f, 0.002f), metal);
            if (k == 3 || k == 5 || k == 7 || k == 9 || k == 12)
            {
                float yPrev = yNut - scale * (1f - Mathf.Pow(2f, -(k - 1) / 12f));
                float ym = (y + yPrev) * 0.5f;
                foreach (float x in k == 12 ? new[] { -0.012f, 0.012f } : new[] { 0f })
                    Cylinder(d, "Inlay" + k, new Vector3(x, ym, neckFront - 0.0042f), new Vector3(0.007f, 0.0005f, 0.007f), new Vector3(90f, 0f, 0f), inlay);
            }
        }

        // 브리지, 픽업, 픽가드, 노브
        B(d, "Bridge", new Vector3(0f, yBridge, zf - 0.007f), new Vector3(bass ? 0.075f : 0.07f, 0.03f, 0.014f), metal);
        BR(d, "Pickguard", new Vector3(0.035f, yc - 0.05f * L, zf - 0.0015f), new Vector3(0.11f, 0.26f * L, 0.002f), new Vector3(0f, 0f, -12f), guard);
        float[] pickups = bass ? new[] { yc + 0.02f * L } : new[] { yc + 0.1f * L, yc - 0.08f * L };
        int pi = 0;
        foreach (float py in pickups)
        {
            B(d, "Pickup" + pi, new Vector3(0f, py, zf - 0.008f), new Vector3(bass ? 0.085f : 0.072f, 0.022f, 0.01f), dark);
            for (int s = 0; s < strings; s++)
            {
                float sx = (s - (strings - 1) * 0.5f) * (bass ? 0.017f : 0.0105f);
                Cylinder(d, "Pole" + pi + "_" + s, new Vector3(sx, py, zf - 0.0135f), new Vector3(0.004f, 0.001f, 0.004f), new Vector3(90f, 0f, 0f), metal);
            }
            pi++;
        }
        for (int k = 0; k < (bass ? 2 : 3); k++)
            Cylinder(d, "Knob" + k, new Vector3(0.075f + 0.012f * k, yc - 0.22f * L + 0.035f * k, zf - 0.008f),
                     new Vector3(0.022f, 0.008f, 0.022f), new Vector3(90f, 0f, 0f), dark);

        // 줄: 브리지에서 너트까지, 너트 쪽은 간격이 좁아짐
        for (int s = 0; s < strings; s++)
        {
            float t = s - (strings - 1) * 0.5f;
            var a = new Vector3(t * (bass ? 0.017f : 0.0105f), yBridge + 0.012f, zf - 0.022f);
            var b = new Vector3(t * (bass ? 0.009f : 0.0068f), yNut, neckFront - 0.008f);
            Line(d, "String" + s, a, b, bass ? 0.0016f : 0.0010f, metal);
        }

        // 헤드의 줄감개: 기타 3+3, 베이스 2+2 (양옆으로 튀어나옴)
        var head = g.transform.Find("Headstock");
        if (head != null)
        {
            float hy = head.localPosition.y, hw = head.localScale.x * 0.5f, hz = head.localPosition.z;
            int per = strings / 2;
            for (int k = 0; k < per; k++)
            {
                float y = hy - 0.05f + k * (0.1f / Mathf.Max(1, per - 1));
                foreach (float side in new[] { -1f, 1f })
                {
                    Cylinder(d, "Peg", new Vector3(side * (hw + 0.012f), y, hz), new Vector3(0.008f, 0.012f, 0.008f), new Vector3(0f, 0f, 90f), metal);
                    B(d, "PegKey", new Vector3(side * (hw + 0.03f), y, hz), new Vector3(0.012f, 0.018f, 0.006f), metal);
                }
            }
        }

        // 기타 스탠드: 뒤쪽 기둥, 목을 받치는 요크, 몸통을 받치는 받침, 바닥 다리
        float zb = bodyMesh.thickness * 0.5f + 0.06f;
        B(d, "StandPost", new Vector3(0f, (L + 0.15f) * 0.5f, zb), new Vector3(0.02f, L + 0.15f, 0.02f), dark);
        B(d, "StandYoke", new Vector3(0f, L + 0.15f, zb * 0.5f), new Vector3(0.07f, 0.02f, zb), dark);
        B(d, "StandCradle", new Vector3(0f, 0.035f, zf - 0.02f), new Vector3(0.22f, 0.025f, 0.04f), dark);
        BR(d, "StandArm", new Vector3(0f, 0.03f, (zf - 0.02f + zb) * 0.5f), new Vector3(0.02f, 0.02f, zb - zf + 0.02f), Vector3.zero, dark);
        foreach (float sx in new[] { -0.12f, 0.12f })
            BR(d, "StandLeg", new Vector3(sx * 0.5f, 0.012f, zb + 0.05f), new Vector3(0.02f, 0.02f, 0.2f), new Vector3(0f, sx > 0 ? 30f : -30f, 0f), dark);
    }

    static void Line(GameObject parent, string name, Vector3 a, Vector3 b, float w, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent.transform, false);
        g.transform.localPosition = (a + b) * 0.5f;
        g.transform.localRotation = Quaternion.LookRotation(b - a, Vector3.back);
        g.transform.localScale = new Vector3(w, w, (b - a).magnitude);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
    }

    // ---------------- 벽 포스터 ----------------
    // 좋아하는 아티스트의 실제 공연 포스터(외부 이미지, Assets/ThirdParty/Posters)를 양쪽 벽에 2줄로 일정한 간격으로 붙임
    // 바 옆에는 직접 만든 오늘의 타임테이블(설, 리도어, 하현상)
    const string ArtDir = "Assets/ThirdParty/Posters/";
    static readonly string[] PosterFiles =
    {
        "Poster_HaHyunSang_NavyHorizon", "Poster_Redoor_Nocturne", "Poster_SURL_Xyrup", "Poster_HaHyunSang_FunnyFamily",
        "Poster_CountdownFantasy", "Poster_SURL_Concert", "Poster_HaHyunSang_NewBoat"
    };

    static void MakeWallArt()
    {
        AssetDatabase.Refresh();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ThirdParty/Posters" }))
        {
            var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
            if (ti == null || ti.wrapMode == TextureWrapMode.Clamp) continue;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }

        var old = GameObject.Find("WallArt");
        if (old != null) Object.DestroyImmediate(old);
        var art = new GameObject("WallArt");
        var root = GameObject.Find("Final_Additions");
        if (root != null) art.transform.SetParent(root.transform, false);

        int count = 0, pi = 0;
        var table = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Final/Textures/LF_Poster_Tonight_Timetable.png");
        PosterTex(art, table, "Poster_Tonight_Timetable", new Vector3(-6.08f, 1.7f, -4.7f), -90f, 0.8f); count++;

        // 양쪽 벽: 2줄, 0.8m 간격, 기울이지 않음
        float[] rows = { 1.25f, 2.4f };   // 세로로 긴 포스터(높이 약 0.85m)도 위아래가 겹치지 않는 간격
        foreach (float side in new[] { -1f, 1f })
        {
            float yaw = side < 0 ? -90f : 90f;
            for (float z = side < 0 ? -3.8f : -4.6f; z <= 2.9f; z += 0.8f)
                foreach (float y in rows)
                {
                    string n = PosterFiles[pi++ % PosterFiles.Length];
                    float x = side * (y > 2f ? 6.075f : 6.08f);   // 벽(6.1)에서 2cm 띄우고, 위아래 줄은 깊이를 달리 함
                    PosterTex(art, AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + n + ".png"), n, new Vector3(x, y, z), yaw, 0.6f);
                    count++;
                }
        }
        // 객석 뒤 벽(+z를 봄): 가운데에서 오른쪽으로 4열 2줄
        for (int k = 0; k < 4; k++)
            foreach (float y in rows)
            {
                string n = PosterFiles[pi++ % PosterFiles.Length];
                PosterTex(art, AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + n + ".png"), n, new Vector3(-0.6f + k * 0.8f, y, y > 2f ? -7.175f : -7.18f), 180f, 0.6f);
                count++;
            }
        Debug.Log($"[Final] 벽 포스터 {count}장을 붙였습니다.");
    }

    static void PosterTex(GameObject parent, Texture2D t, string name, Vector3 pos, float yaw, float width)
    {
        if (t == null) { Debug.LogWarning("[Final] 포스터 이미지를 찾지 못했습니다: " + name); return; }
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var m = Mat("LF_" + name, lit, Color.white, 0.25f, 0f);
        m.SetTexture("_BaseMap", t);
        // 어두운 공연장에서도 보이도록 은은하게 스스로 빛남 (Bloom Threshold보다 낮게)
        m.SetTexture("_EmissionMap", t);
        m.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.35f));
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);

        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        q.transform.SetParent(parent.transform, false);
        q.transform.position = pos;
        q.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        // Unity는 이미지를 2의 거듭제곱 크기로 바꿔 불러오므로(예: 700×990 → 512×1024) 원본 크기로 비율을 계산함
        float aspect = (float)t.height / t.width;
        var ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
        if (ti != null) { ti.GetSourceTextureWidthAndHeight(out int sw, out int sh); if (sw > 0) aspect = (float)sh / sw; }
        q.transform.localScale = new Vector3(width, width * aspect, 1f);
        Object.DestroyImmediate(q.GetComponent<Collider>());
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---------------- ⑥ 곡면 메시: 대기실 출입구 커튼 ----------------
    // 무대 오른쪽 옆 뒷벽에 대기실로 들어가는 출입구를 두고, 문 대신 검은 천 커튼(베지어 패치 곡면)을 친다.
    // 대기실 안은 만들지 않고, 문틀 안쪽은 검은 판으로 막아 어두운 통로처럼 보이게 함.
    static void BuildBackstageDoor()
    {
        var oldStage = GameObject.Find("Curtain");               // 예전 무대 뒤 커튼은 뺌
        if (oldStage != null) Object.DestroyImmediate(oldStage);
        var old = GameObject.Find("BackstageDoor");
        if (old != null) Object.DestroyImmediate(old);

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var frameMat = Mat("LF_DoorFrame", lit, new Color(0.08f, 0.08f, 0.09f), 0.35f, 0f);
        var voidMat = Mat("LF_DoorVoid", unlit, new Color(0.01f, 0.01f, 0.012f), 0f, 0f);
        var railMat = Mat("LF_DoorRail", lit, new Color(0.6f, 0.6f, 0.62f), 0.7f, 1f);
        var cloth = Mat("LF_BackstageCurtain", lit, new Color(0.24f, 0.22f, 0.26f), 0.35f, 0f);   // 빛을 받으면 주름이 보이는 짙은 회흑색
        cloth.SetFloat("_Cull", 0f);                              // 천의 앞뒤 모두 보이게
        var sign = Mat("LF_Sign_Backstage", lit, Color.white, 0.3f, 0f);
        var signTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Final/Textures/LF_Sign_Backstage.png");
        sign.SetTexture("_BaseMap", signTex);
        sign.SetTexture("_EmissionMap", signTex);
        sign.SetColor("_EmissionColor", new Color(0.6f, 0.6f, 0.6f));
        sign.EnableKeyword("_EMISSION");
        sign.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(sign);

        var door = new GameObject("BackstageDoor");
        var root = GameObject.Find("Final_Additions");
        if (root != null) door.transform.SetParent(root.transform, false);
        door.transform.position = new Vector3(5.35f, 0f, 7.7f);   // 뒷벽 안쪽 면(z=7.7), 무대(x≤4.5) 바로 오른쪽

        const float w = 1.0f, h = 2.15f;
        B(door, "JambL", new Vector3(-w * 0.5f - 0.04f, h * 0.5f, -0.06f), new Vector3(0.08f, h, 0.12f), frameMat);
        B(door, "JambR", new Vector3(w * 0.5f + 0.04f, h * 0.5f, -0.06f), new Vector3(0.08f, h, 0.12f), frameMat);
        B(door, "Header", new Vector3(0f, h + 0.05f, -0.06f), new Vector3(w + 0.16f, 0.1f, 0.12f), frameMat);
        B(door, "Threshold", new Vector3(0f, 0.01f, -0.06f), new Vector3(w + 0.16f, 0.02f, 0.12f), frameMat);
        B(door, "DarkPassage", new Vector3(0f, h * 0.5f, -0.005f), new Vector3(w, h, 0.01f), voidMat);
        Cylinder(door, "Rail", new Vector3(0f, h - 0.03f, -0.1f), new Vector3(0.025f, w * 0.5f + 0.04f, 0.025f), new Vector3(0f, 0f, 90f), railMat);

        var c = new GameObject("BackstageCurtain");
        c.transform.SetParent(door.transform, false);
        c.transform.localPosition = new Vector3(0f, 0.02f, -0.1f);
        c.AddComponent<MeshFilter>();
        var mr = c.AddComponent<MeshRenderer>();
        mr.sharedMaterial = cloth;
        var cs = c.AddComponent<LF_CurtainSurface>();
        cs.patches = 12; cs.uSteps = 6; cs.vSteps = 24;   // 패치 12개 = 제어점 37열 → 약 18cm 간격의 촘촘한 세로 주름
        cs.width = w; cs.height = h - 0.06f;
        cs.foldDepth = 0.05f;          // 주름 깊이 (아래로 갈수록 깊고, 레일 쪽은 모여 얕아짐)
        cs.waveAmount = 0f; cs.animate = false;   // 움직이지 않는 일반 커튼
        var fl = c.AddComponent<FinalLabel>();
        var so = new SerializedObject(fl);
        so.FindProperty("label").stringValue = "[기말] ⑥ 곡면 메시: 대기실 출입구 커튼";
        so.ApplyModifiedProperties();

        if (signTex != null)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Sign_Backstage";
            q.transform.SetParent(door.transform, false);
            q.transform.localPosition = new Vector3(0f, h + 0.3f, -0.02f);
            q.transform.localScale = new Vector3(0.8f, 0.2f, 1f);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.GetComponent<MeshRenderer>().sharedMaterial = sign;
        }
        // 문 위 벽등: 작은 갓과 전구, 커튼을 위에서 비스듬히 비추는 따뜻한 스포트라이트
        var shade = Mat("LF_DoorLampShade", lit, new Color(0.1f, 0.1f, 0.11f), 0.5f, 0.6f);
        var bulb = Mat("LF_DoorLampBulb", unlit, new Color(0.7f, 0.55f, 0.4f), 0f, 0f);   // Bloom이 크게 번지지 않을 밝기
        BR(door, "LampArm", new Vector3(0f, h + 0.55f, -0.08f), new Vector3(0.03f, 0.03f, 0.16f), Vector3.zero, shade);
        Cylinder(door, "LampShade", new Vector3(0f, h + 0.5f, -0.17f), new Vector3(0.12f, 0.05f, 0.12f), Vector3.zero, shade);
        Cylinder(door, "LampBulb", new Vector3(0f, h + 0.44f, -0.17f), new Vector3(0.06f, 0.015f, 0.06f), Vector3.zero, bulb);
        var lampGo = new GameObject("DoorLamp");
        lampGo.transform.SetParent(door.transform, false);
        lampGo.transform.localPosition = new Vector3(0f, h + 0.4f, -0.9f);   // 커튼에서 떨어뜨려 넓게 고르게 비춤
        lampGo.transform.rotation = Quaternion.LookRotation((door.transform.position + new Vector3(0f, 0.9f, -0.1f)) - lampGo.transform.position);
        var lamp = lampGo.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.color = new Color(1f, 0.78f, 0.55f);
        lamp.intensity = 5f;
        lamp.range = 5f;
        lamp.spotAngle = 95f;
        lamp.innerSpotAngle = 70f;
        lamp.shadows = LightShadows.Soft;
        Debug.Log("[Final] 무대 옆 대기실 출입구와 검은 천 커튼을 만들었습니다.");
    }

    // ---------------- ⑥ 카메라 경로: 요구 항목을 차례로 보여 주는 투어 ----------------
    // 입구 → 바(코드 메시 아치, 반사 상판, 반복문 메시 그릇, 타임테이블) → 미러볼 → 바닥 로고 데칼
    // → 무대 왼쪽(ProBuilder 모니터, 빛줄기) → 무대 가운데(Blinn-Phong 드럼, 무빙헤드) → 키보드 → 대기실 커튼 → 전체 모습
    static void RebuildTourPath()
    {
        var camGo = GameObject.Find("Tour_Camera");
        if (camGo == null) { Debug.LogWarning("[Final] Tour_Camera가 없습니다."); return; }
        var sc = camGo.GetComponent<LF_SplineCamera>();
        Transform parent = camGo.transform.parent;

        foreach (var n in new[] { "Tour_Path", "Tour_LookPoints" })
        {
            var o = GameObject.Find(n);
            if (o != null) Object.DestroyImmediate(o);
        }

        // (카메라 위치, 바라볼 곳)
        Vector3[,] shots =
        {
            { new Vector3( 0.6f, 1.7f, -6.6f), new Vector3(-4.2f, 1.3f, -6.3f) },   // 입구에서 바 쪽
            { new Vector3(-2.4f, 1.5f, -4.0f), new Vector3(-4.0f, 1.0f, -6.0f) },   // 바 앞: 아치, 반사 상판, 그릇
            { new Vector3(-3.6f, 1.7f, -3.2f), new Vector3(-6.1f, 1.8f, -4.4f) },   // 바 옆 벽 타임테이블과 포스터
            { new Vector3( 1.0f, 1.7f, -3.6f), new Vector3( 2.3f, 1.0f, -5.4f) },   // 엔지니어석: 믹싱 콘솔, 노트북, 랙
            { new Vector3(-1.0f, 1.8f, -1.4f), new Vector3( 0.0f, 3.3f,  0.8f) },   // 올려다본 미러볼
            { new Vector3( 0.0f, 2.7f, -0.6f), new Vector3( 0.0f, 0.1f,  1.9f) },   // 내려다본 바닥 로고 데칼
            { new Vector3(-2.0f, 1.6f,  2.8f), new Vector3(-3.0f, 1.2f,  4.6f) },   // 무대 왼쪽: 모니터와 빛줄기
            { new Vector3(-1.1f, 1.45f, 4.0f), new Vector3(-1.35f, 1.0f, 5.75f) },  // 기타
            { new Vector3( 0.0f, 1.7f,  3.0f), new Vector3( 0.0f, 1.8f,  6.0f) },   // 무대 가운데: 드럼, 무빙헤드
            { new Vector3( 1.1f, 1.45f, 4.0f), new Vector3( 1.35f, 1.0f, 5.75f) },  // 베이스
            { new Vector3( 2.8f, 1.9f,  3.6f), new Vector3( 3.6f, 1.35f, 4.9f) },   // 키보드 (위에서 건반이 보이게)
            { new Vector3( 5.0f, 1.6f,  4.3f), new Vector3( 5.35f, 1.1f, 7.6f) },   // 대기실 출입구 커튼
            { new Vector3( 0.0f, 2.3f, -2.6f), new Vector3( 0.0f, 1.4f,  5.6f) },   // 물러나 공연장 전체
        };
        int count = shots.GetLength(0);
        var pathRoot = new GameObject("Tour_Path");
        var lookRoot = new GameObject("Tour_LookPoints");
        if (parent != null) { pathRoot.transform.SetParent(parent, false); lookRoot.transform.SetParent(parent, false); }
        var pts = new Transform[count];
        var looks = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            var p = new GameObject("P" + i); p.transform.SetParent(pathRoot.transform, false); p.transform.position = shots[i, 0]; pts[i] = p.transform;
            var l = new GameObject("L" + i); l.transform.SetParent(lookRoot.transform, false); l.transform.position = shots[i, 1]; looks[i] = l.transform;
        }
        sc.controlPoints = pts;
        sc.lookPoints = looks;
        sc.loop = false;
        sc.duration = 65f;            // 구간마다 약 5.4초
        camGo.transform.position = shots[0, 0];
        camGo.transform.rotation = Quaternion.LookRotation(shots[0, 1] - shots[0, 0]);
        EditorUtility.SetDirty(sc);
        Debug.Log("[Final] 투어 카메라 경로를 요구 항목 순서로 다시 놓았습니다 (제어점 13개, 65초).");
    }

    // ---------------- 바 전용 반사 프로브 ----------------
    // 방 전체 프로브는 방 한가운데에서 찍어서 바의 술병과 아치가 거의 담기지 않음.
    // 바 바로 위에 작은 프로브를 두고 바 영역에 맞춘 Box Projection으로 구워, 상판에 술병, 선반, 아치가 비치게 한다.
    static void BakeBarProbe()
    {
        var old = GameObject.Find("ReflectionProbe_Bar");
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject("ReflectionProbe_Bar");
        var root = GameObject.Find("Final_Additions");
        if (root != null) go.transform.SetParent(root.transform, false);
        go.transform.position = new Vector3(-4.2f, 1.45f, -6.0f);      // 상판(높이 1.12) 바로 위, 앞 카운터와 뒷장 사이
        var rp = go.AddComponent<ReflectionProbe>();
        rp.mode = UnityEngine.Rendering.ReflectionProbeMode.Baked;
        rp.size = new Vector3(3.8f, 2.6f, 2.6f);                        // 바 카운터, 뒷장, 아치를 감싸는 상자
        rp.boxProjection = true;
        rp.importance = 2;                                               // 방 전체 프로브보다 우선
        rp.blendDistance = 0.3f;
        rp.resolution = 512;
        rp.cullingMask = ~0;
        rp.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
        string path = "Assets/Final/LF_ReflectionProbe_Bar.exr";
        if (Lightmapping.BakeReflectionProbe(rp, path))
        {
            AssetDatabase.ImportAsset(path);
            rp.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            Debug.Log("[Final] 바 전용 반사 프로브를 구웠습니다.");
        }
        MakeRealtime(rp);
        EditorUtility.SetDirty(rp);

        // 반사 이름표를 술병 높이가 아니라 상판 바로 위로 내림
        var top = GameObject.Find("BarCounter/Top");
        var fl = top != null ? top.GetComponent<FinalLabel>() : null;
        if (fl != null)
        {
            var so = new SerializedObject(fl);
            var off = so.FindProperty("offset");
            if (off != null) { off.vector3Value = new Vector3(0f, 0.12f, -0.25f); so.ApplyModifiedProperties(); }
        }
    }

    // Realtime 프로브: Play를 시작할 때 한 번, Static 표시와 상관없이 장면의 모든 물체를 찍는다
    static void EnableRealtimeProbesInQuality()
    {
        // Project Settings > Quality의 모든 단계에서 Realtime Reflection Probes를 켬 (꺼져 있으면 Realtime 프로브가 아무것도 찍지 않음)
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
        if (assets == null || assets.Length == 0) return;
        var so = new SerializedObject(assets[0]);
        var levels = so.FindProperty("m_QualitySettings");
        for (int i = 0; levels != null && i < levels.arraySize; i++)
        {
            var p = levels.GetArrayElementAtIndex(i).FindPropertyRelative("realtimeReflectionProbes");
            if (p != null) p.boolValue = true;
        }
        so.ApplyModifiedProperties();
        QualitySettings.realtimeReflectionProbes = true;
        AssetDatabase.SaveAssets();
    }

    static void MakeRealtime(ReflectionProbe rp)
    {
        EnableRealtimeProbesInQuality();
        rp.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        rp.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
        rp.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        rp.cullingMask = ~0;
        rp.resolution = 512;
        rp.hdr = true;
    }
}
