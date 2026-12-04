using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

// S25 과제: 씬 두 개를 만든다.
//  1) S25_Shield    : 원래 실드(S24)와 미션 실드(S25)를 나란히 놓고 클릭하면 링이 번지게 연결
//  2) S25_Landscape : 내 정자 씬(S13_Landscape)을 복사해 Reflection Probe와 클릭/드래그 데칼 웅덩이 추가
public static class S25_BuildHomework
{
    const string Dir = "Assets/S25";

    [MenuItem("Tools/S25/1. Build Shield Scene")]
    public static void BuildShieldScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var cam = Camera.main;
        cam.transform.position = new Vector3(0f, 1.2f, -3.6f);
        cam.transform.rotation = Quaternion.Euler(5f, 0f, 0f);

        // 실드 뒤가 비쳐 보이도록 바닥과 색 기둥을 둠
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(2f, 1f, 2f);
        SetColor(ground, new Color(0.35f, 0.35f, 0.38f));
        Color[] cols = { new Color(0.9f, 0.3f, 0.3f), new Color(0.95f, 0.8f, 0.2f), new Color(0.3f, 0.6f, 0.95f), new Color(0.4f, 0.85f, 0.45f) };
        for (int i = 0; i < 4; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = "Backdrop_" + i;
            c.transform.position = new Vector3(-2.1f + i * 1.4f, 1f, 2.2f);
            c.transform.localScale = new Vector3(0.7f, 2f, 0.7f);
            SetColor(c, cols[i]);
        }

        var matA = AssetDatabase.LoadAssetAtPath<Material>("Assets/S24/Mat_S24_SG_Shield.mat");
        var matB = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Mat_S25_SG_Shield_Mission.mat");
        MakeShield("Shield_Original (S24)", new Vector3(-1.0f, 1.1f, 0f), matA);
        MakeShield("Shield_Mission (S25)", new Vector3(1.0f, 1.1f, 0f), matB);

        EditorSceneManager.SaveScene(scene, Dir + "/S25_Shield.unity");
        Debug.Log("[S25] S25_Shield 씬을 만들었습니다. Play 후 실드를 클릭하세요.");
    }

    static void MakeShield(string name, Vector3 pos, Material mat)
    {
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        s.name = name;
        s.transform.position = pos;
        s.transform.localScale = Vector3.one * 1.5f;
        var r = s.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var trigger = s.AddComponent<Trigger_OnClickPoint>();
        var actor = s.AddComponent<Actor_SetImpactProperty>();
        if (trigger.OnClick == null) trigger.OnClick = new UnityEvent<Vector3>();
        // Dynamic Vector3: 클릭 지점이 그대로 Actor_SetImpact로 들어감
        UnityEventTools.AddPersistentListener(trigger.OnClick, new UnityAction<Vector3>(actor.Actor_SetImpact));
    }

    static void SetColor(GameObject go, Color c)
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(sh) { color = c };
        m.SetFloat("_Smoothness", 0.3f);
        go.GetComponent<Renderer>().sharedMaterial = m;
    }


    [MenuItem("Tools/S25/3. Set Daytime (current scene)")]
    public static void SetDaytime()
    {
        ApplyDaytime();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[S25] 낮으로 바꿨습니다. Reflection Probe를 다시 Bake하세요.");
    }

    // 밤 조명(어두운 파란 햇빛, 안개, 약한 환경광)을 낮으로 바꿈
    static void ApplyDaytime()
    {
        Light sun = null;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null)
        {
            Undo.RecordObject(sun, "Daytime");
            Undo.RecordObject(sun.transform, "Daytime");
            sun.color = new Color(1f, 0.956f, 0.84f);
            sun.intensity = 1.5f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }
        // 밤 장면의 카메라는 배경이 검은 단색이라 하늘이 안 보임 → Skybox로
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(cam, "Daytime");
            cam.clearFlags = CameraClearFlags.Skybox;
        }
        RenderSettings.fog = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = 1f;
        DynamicGI.UpdateEnvironment();
    }


    [MenuItem("Tools/S25/4. Allow Puddles On Pavilion (current scene)")]
    public static void AllowPuddlesOnPavilion()
    {
        var pav = GameObject.Find("Pavilion");
        var spawnerGo = GameObject.Find("DecalSpawner");
        if (pav == null || spawnerGo == null) { Debug.LogError("[S25] Pavilion 또는 DecalSpawner가 없습니다."); return; }
        var spawner = spawnerGo.GetComponent<Actor_SpawnDecal>();
        int n = 0;
        // 정자의 Collider마다 클릭 트리거를 붙임 (Trigger는 자기 Collider가 맞았을 때만 반응하므로)
        foreach (var col in pav.GetComponentsInChildren<Collider>(true))
        {
            var go = col.gameObject;
            foreach (var t in go.GetComponents<Trigger_OnClickSurface>()) Undo.DestroyObjectImmediate(t);
            var click = Undo.AddComponent<Trigger_OnClickSurface>(go);
            if (click.OnClick == null) click.OnClick = new UnityEvent<Vector3, Vector3>();
            UnityEventTools.AddPersistentListener(click.OnClick, new UnityAction<Vector3, Vector3>(spawner.SpawnAt));
            n++;
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[S25] 정자 Collider " + n + "개에 웅덩이 클릭을 연결했습니다.");
    }

    [MenuItem("Tools/S25/2. Build Landscape (Probe + Puddle)")]
    public static void BuildLandscape()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        const string srcPath = "Assets/S13/S13_Landscape.unity";
        const string dstPath = Dir + "/S25_Landscape.unity";
        if (!System.IO.File.Exists(dstPath)) AssetDatabase.CopyAsset(srcPath, dstPath);
        var scene = EditorSceneManager.OpenScene(dstPath, OpenSceneMode.Single);

        // 이미 만든 적이 있으면 지우고 다시 만듦
        foreach (var n in new[] { "S25_ReflectionProbe", "DecalSpawner" })
        {
            var old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        // 반사될 물체: Player를 뺀 모든 렌더러에 Reflection Probe Static
        var player = GameObject.Find("Player");
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (player != null && r.transform.IsChildOf(player.transform)) continue;
            var go = r.gameObject;
            var f = GameObjectUtility.GetStaticEditorFlags(go);
            GameObjectUtility.SetStaticEditorFlags(go, f | StaticEditorFlags.ReflectionProbeStatic);
        }

        // Reflection Probe: 정자 앞 마당(웅덩이를 찍을 곳)과 정자를 덮음
        var probeGo = new GameObject("S25_ReflectionProbe");
        probeGo.transform.position = new Vector3(0f, 1.2f, -3f);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Baked;
        probe.size = new Vector3(14f, 6f, 16f);
        probe.boxProjection = true;
        probe.resolution = 512;
        probe.importance = 1;

        // 데칼 웅덩이: 바닥 클릭(기본 켜짐), 드래그(꺼 둠)
        var spawnerGo = new GameObject("DecalSpawner");
        var spawner = spawnerGo.AddComponent<Actor_SpawnDecal>();
        spawner.DecalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/S25_Decal_Puddle.prefab");
        spawner.AlignToPath = true;

        var ground = GameObject.Find("Plane_Ground");
        if (ground == null) { Debug.LogError("[S25] Plane_Ground를 찾지 못했습니다."); return; }
        var col = ground.GetComponentInChildren<Collider>();
        var target = col != null ? col.gameObject : ground;
        foreach (var t in target.GetComponents<Trigger_OnClickSurface>()) Object.DestroyImmediate(t);
        foreach (var t in target.GetComponents<Trigger_OnDragSurface>()) Object.DestroyImmediate(t);

        var click = target.AddComponent<Trigger_OnClickSurface>();
        if (click.OnClick == null) click.OnClick = new UnityEvent<Vector3, Vector3>();
        UnityEventTools.AddPersistentListener(click.OnClick, new UnityAction<Vector3, Vector3>(spawner.SpawnAt));

        var drag = target.AddComponent<Trigger_OnDragSurface>();
        if (drag.OnDrag == null) drag.OnDrag = new UnityEvent<Vector3, Vector3>();
        if (drag.OnDragEnd == null) drag.OnDragEnd = new UnityEvent();
        UnityEventTools.AddPersistentListener(drag.OnDrag, new UnityAction<Vector3, Vector3>(spawner.SpawnAt));
        UnityEventTools.AddPersistentListener(drag.OnDragEnd, new UnityAction(spawner.EndPath));
        drag.enabled = false;   // 클릭과 동시에 켜면 겹쳐 찍힘

        ApplyDaytime();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = probeGo;
        Debug.Log("[S25] S25_Landscape 완료. 선택된 S25_ReflectionProbe의 Inspector에서 Bake를 누르세요.");
    }
}
