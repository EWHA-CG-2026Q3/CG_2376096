#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Tools > Final > 1. Build Final Additions
// LiveHouse_Final 씬에 기말 요구 요소를 한 번에 만든다 (여러 번 실행해도 같은 결과: 만든 오브젝트를 지우고 다시 만듦)
//  - 코드 메시(별 기둥), 곡면 메시(커튼), ProBuilder 메시(스테이지 모니터)
//  - 조명 셰이더 2개를 장면의 재질에 적용
//  - 카메라 경로(투어 카메라), 데칼, Reflection Probe, 포스트프로세싱(비네트, 색 보정)
//  - 채점용 이름표(FinalLabel)
public static class LF_BuildFinal
{
    const string Dir = "Assets/Final";
    const string RootName = "Final_Additions";

    [MenuItem("Tools/Final/1. Build Final Additions")]
    static void Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.name.StartsWith("LiveHouse_Final"))
        {
            Debug.LogError("[Final] Assets/Final/LiveHouse_Final 씬을 연 다음 실행하세요.");
            return;
        }

        FixTextureImports();

        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(RootName);

        // ---------- 재질 ----------
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        var matCurtain = MakeMat("Materials/LF_Curtain.mat", litShader);
        matCurtain.SetColor("_BaseColor", new Color(0.42f, 0.04f, 0.08f, 1f));
        matCurtain.SetFloat("_Smoothness", 0.25f);
        matCurtain.SetFloat("_Cull", 0f);   // 양면

        var matWedge = MakeMat("Materials/LF_WedgeMonitor.mat", litShader);
        matWedge.SetColor("_BaseColor", new Color(0.08f, 0.08f, 0.09f, 1f));
        matWedge.SetFloat("_Smoothness", 0.35f);

        // ---------- 곡면 메시: 무대 커튼 ----------
        var curtain = new GameObject("Curtain");
        curtain.transform.SetParent(root.transform, false);
        curtain.transform.position = new Vector3(0f, 0.65f, 7.55f);
        curtain.AddComponent<MeshFilter>();
        curtain.AddComponent<MeshRenderer>().sharedMaterial = matCurtain;
        curtain.AddComponent<LF_CurtainSurface>();

        // ---------- ProBuilder 메시: 스테이지 모니터 ----------
        var wedge = MakeWedge(root.transform, matWedge);

        // ---------- 조명 셰이더 2개를 장면 재질에 적용 ----------
        var blinn = ReplaceMaterial("LH_DrumRed", "Materials/LF_DrumBlinn.mat", "CG/LF_StageBlinnPhong", true);
        var drum = GameObject.Find("BassDrum");
        SwitchBeamShaders();

        // ---------- 데칼 ----------
        var decalShader = Shader.Find("Shader Graphs/Decal");
        GameObject decalLogo = null;
        if (decalShader != null)
        {
            var logoMat = MakeMat("Materials/LF_Decal_Logo.mat", decalShader);
            logoMat.SetTexture("Base_Map", Load<Texture2D>("Textures/LF_Decal_Logo.png"));
            var tapeMat = MakeMat("Materials/LF_Decal_Tape.mat", decalShader);
            tapeMat.SetTexture("Base_Map", Load<Texture2D>("Textures/LF_Decal_Tape.png"));

            decalLogo = MakeDecal(root.transform, "Decal_FloorLogo", new Vector3(0f, 1.5f, 1.6f), new Vector3(3.4f, 3.4f, 2f), logoMat);
            MakeDecal(root.transform, "Decal_Tape_1", new Vector3(-1.8f, 1.5f, 4.8f), new Vector3(0.5f, 0.5f, 1.2f), tapeMat);
            MakeDecal(root.transform, "Decal_Tape_2", new Vector3(0f, 1.5f, 4.55f), new Vector3(0.5f, 0.5f, 1.2f), tapeMat);
            MakeDecal(root.transform, "Decal_Tape_3", new Vector3(1.8f, 1.5f, 4.8f), new Vector3(0.5f, 0.5f, 1.2f), tapeMat);
        }
        else Debug.LogWarning("[Final] 'Shader Graphs/Decal' 셰이더를 찾지 못해 데칼을 만들지 못했습니다.");

        // ---------- Reflection Probe ----------
        var probeGo = new GameObject("ReflectionProbe_Room");
        probeGo.transform.SetParent(root.transform, false);
        probeGo.transform.position = new Vector3(0f, 1.75f, 0.25f);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Baked;
        probe.boxProjection = true;
        probe.size = new Vector3(12.2f, 3.5f, 15f);   // 방 크기에 맞춤
        probe.resolution = 256;
        probe.importance = 1;

        // ---------- 카메라 경로 ----------
        var tour = MakeTour(root.transform);

        // ---------- 포스트프로세싱 ----------
        SetupPostProcessing();

        // ---------- 중간 계획과 코멘트 반영 ----------
        BuildPlanItems(root.transform);

        // ---------- 이름표 ----------
        Label(curtain, "[기말] ⑥ 곡면 메시: 무대 커튼", 1.6f);
        Label(wedge, "[기말] ProBuilder 메시: 스테이지 모니터", 0.9f);
        Label(tour, "[기말] ⑥ 카메라 경로: 투어 카메라", 0.5f);
        if (drum != null) Label(drum, "[기말] ⑤ 조명: 무대 Blinn-Phong", 1.2f);
        var firstBeam = GameObject.Find("Beam");
        if (firstBeam != null) Label(firstBeam, "[기말] ⑤ 조명: 빛줄기 페이드", 0.2f);
        if (decalLogo != null) Label(decalLogo, "[기말] 심화 데칼: 바닥 로고", -1.2f);
        Label(GameObject.Find("Global Volume"), "[기말] 심화 포스트프로세싱: 비네트, 색 보정", 0.3f);

        var cyl = Object.FindFirstObjectByType<LF_CylinderMesh>();
        if (cyl != null) Label(cyl.gameObject, "[중간] ① 반복문 메시: 원기둥과 원뿔", 1.0f);
        var yoke = GameObject.Find("MovingHead_Yoke");
        if (yoke != null) Label(yoke, "[중간] ④ 변환: 무빙헤드 계층", 0.6f);
        var ball = GameObject.Find("MirrorBall");
        if (ball != null) Label(ball, "[중간] 추가 요소(④ 변환 하나 더): 미러볼", 0.6f);

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        Debug.Log("[Final] 기말 요소 생성 완료. 씬을 저장하고, Reflection Probe는 Tools > Final > 2. Bake Reflection Probe 로 구우세요.");
    }

    [MenuItem("Tools/Final/2. Bake Reflection Probe")]
    static void BakeProbe()
    {
        var probe = Object.FindFirstObjectByType<ReflectionProbe>();
        if (probe == null) { Debug.LogError("[Final] ReflectionProbe가 없습니다. 먼저 1번을 실행하세요."); return; }
        string path = Dir + "/LF_ReflectionProbe.exr";
        if (Lightmapping.BakeReflectionProbe(probe, path))
        {
            AssetDatabase.ImportAsset(path);
            probe.bakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[Final] Reflection Probe를 구웠습니다: " + path);
        }
        else Debug.LogError("[Final] Reflection Probe 굽기에 실패했습니다.");
    }

    // 중간보고서의 기말 계획과 갤러리 워크 코멘트를 반영한 오브젝트
    static void BuildPlanItems(Transform root)
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");

        // 드럼 세트가 벽 쪽을 보고 있었으므로 180도 돌려 베이스 드럼이 객석을 향하고, 의자가 드럼 뒤(벽 쪽)로 가게 함
        var kit = GameObject.Find("DrumKit");
        if (kit != null) { kit.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); EditorUtility.SetDirty(kit.transform); }

        // 무빙헤드는 이전처럼 천천히 (박자 동기화 끔)
        foreach (var mh in Object.FindObjectsByType<LF_MovingHead>(FindObjectsSortMode.None))
        {
            mh.beatSync = false;
            EditorUtility.SetDirty(mh);
        }

        // 코멘트: 무대 조명을 더 밝게
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.name == "StageWash" && l.intensity <= 5.5f) l.intensity *= 1.5f;

        // 계획: 광택 바닥의 반사 (Reflection Probe가 비치도록 바닥과 무대를 매끄럽게)
        foreach (var name in new[] { "LH_Floor", "LH_Stage" })
        {
            var guids = AssetDatabase.FindAssets(name + " t:Material", new[] { Dir + "/Materials" });
            foreach (var g in guids)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m != null && m.name == name) { m.SetFloat("_Smoothness", 0.72f); EditorUtility.SetDirty(m); }
            }
        }

        // 계획 + 코멘트: 기타와 베이스, 키보드 (밴드 공연장 정체성)
        var matGuitar = MakeMat("Materials/LF_Guitar.mat", lit);
        matGuitar.SetColor("_BaseColor", new Color(0.55f, 0.12f, 0.05f, 1f));
        matGuitar.SetFloat("_Smoothness", 0.85f);
        var matBass = MakeMat("Materials/LF_Bass.mat", lit);
        matBass.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.07f, 1f));
        matBass.SetFloat("_Smoothness", 0.85f);
        var matNeck = MakeMat("Materials/LF_Neck.mat", lit);
        matNeck.SetColor("_BaseColor", new Color(0.25f, 0.14f, 0.07f, 1f));
        matNeck.SetFloat("_Smoothness", 0.4f);
        MakeGuitar(root, "Guitar", new Vector3(-1.35f, 0.6f, 5.75f), 8f, 0.62f, 0.10f, 0.12f, 0.07f, 0.65f, matGuitar, matNeck);
        MakeGuitar(root, "Bass", new Vector3(1.35f, 0.6f, 5.75f), -8f, 0.70f, 0.09f, 0.10f, 0.06f, 0.85f, matBass, matNeck);

        // 기타와 베이스가 잘 보이도록 위에서 비추는 따뜻한 Spot Light
        foreach (var sx in new[] { -1.35f, 1.35f })
        {
            var sg = new GameObject(sx < 0f ? "GuitarSpot" : "BassSpot");
            sg.transform.SetParent(root, false);
            sg.transform.position = new Vector3(sx * 1.3f, 3.0f, 4.0f);
            sg.transform.rotation = Quaternion.LookRotation(new Vector3(sx, 1.0f, 5.75f) - sg.transform.position);
            var sl = sg.AddComponent<Light>();
            sl.type = LightType.Spot;
            sl.spotAngle = 38f;
            sl.range = 8f;
            sl.intensity = 28f;
            sl.color = new Color(1f, 0.85f, 0.65f);
            sl.shadows = LightShadows.None;
        }

        var matKeyBody = MakeMat("Materials/LF_KeyboardBody.mat", lit);
        matKeyBody.SetColor("_BaseColor", new Color(0.04f, 0.04f, 0.05f, 1f));
        var matKeyWhite = MakeMat("Materials/LF_KeyboardKeys.mat", lit);
        matKeyWhite.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.88f, 1f));
        var kb = new GameObject("Keyboard");
        kb.transform.SetParent(root, false);
        kb.transform.position = new Vector3(3.6f, 0.6f, 4.8f);     // 객석에서 볼 때 무대 오른쪽 앞
        Box(kb.transform, "Body", new Vector3(0f, 0.78f, 0f), new Vector3(1.1f, 0.07f, 0.34f), matKeyBody);
        Box(kb.transform, "Keys", new Vector3(0f, 0.825f, -0.07f), new Vector3(1.0f, 0.02f, 0.2f), matKeyWhite);
        Box(kb.transform, "LegL", new Vector3(-0.45f, 0.37f, 0f), new Vector3(0.05f, 0.74f, 0.05f), matKeyBody);
        Box(kb.transform, "LegR", new Vector3(0.45f, 0.37f, 0f), new Vector3(0.05f, 0.74f, 0.05f), matKeyBody);

        // 엔지니어석(FOH): 객석 뒤쪽 오른쪽에서 무대를 바라보는 믹싱 데스크
        var matFohTable = MakeMat("Materials/LF_FohTable.mat", lit);
        matFohTable.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.13f, 1f));
        matFohTable.SetFloat("_Smoothness", 0.3f);
        var matConsole = MakeMat("Materials/LF_FohConsole.mat", lit);
        matConsole.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.07f, 1f));
        matConsole.SetFloat("_Smoothness", 0.5f);
        var matFader = MakeMat("Materials/LF_FohFader.mat", lit);
        matFader.SetColor("_BaseColor", new Color(0.78f, 0.78f, 0.8f, 1f));
        var matKnob = MakeMat("Materials/LF_FohKnob.mat", lit);
        matKnob.SetColor("_BaseColor", new Color(0.85f, 0.2f, 0.3f, 1f));
        var matScreen = MakeMat("Materials/LF_FohScreen.mat", unlit);
        matScreen.SetColor("_BaseColor", new Color(0.45f, 0.75f, 1f, 1f));

        var foh = new GameObject("EngineerBooth");
        foh.transform.SetParent(root, false);
        foh.transform.position = new Vector3(2.4f, 0.3f, -5.4f);     // 단(0.3m) 위에 올림
        Box(foh.transform, "TableTop", new Vector3(0f, 0.74f, 0f), new Vector3(1.9f, 0.05f, 0.75f), matFohTable);
        foreach (var lx in new[] { -0.85f, 0.85f })
            foreach (var lz in new[] { -0.3f, 0.3f })
                Box(foh.transform, "Leg", new Vector3(lx, 0.36f, lz), new Vector3(0.05f, 0.72f, 0.05f), matKeyBody);

        var con = new GameObject("MixingConsole");
        con.transform.SetParent(foh.transform, false);
        con.transform.localPosition = new Vector3(-0.25f, 0.80f, 0f);
        con.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        Box(con.transform, "Body", new Vector3(0f, 0.04f, 0f), new Vector3(0.95f, 0.08f, 0.5f), matConsole);
        for (int ch = 0; ch < 8; ch++)
        {
            float cx = -0.39f + ch * 0.11f;
            Box(con.transform, "Fader_" + ch, new Vector3(cx, 0.092f, 0.07f), new Vector3(0.02f, 0.02f, 0.07f), matFader);
            Box(con.transform, "Knob_" + ch, new Vector3(cx, 0.093f, -0.12f), new Vector3(0.03f, 0.025f, 0.03f), matKnob);
        }

        Box(foh.transform, "LaptopBase", new Vector3(0.6f, 0.775f, 0.05f), new Vector3(0.34f, 0.02f, 0.24f), matConsole);
        Box(foh.transform, "LaptopScreen", new Vector3(0.6f, 0.89f, 0.17f), new Vector3(0.34f, 0.22f, 0.01f), matScreen);
        foh.transform.Find("LaptopScreen").localRotation = Quaternion.Euler(-12f, 0f, 0f);
        Box(foh.transform, "RackCase", new Vector3(-1.25f, 0.45f, 0f), new Vector3(0.5f, 0.9f, 0.55f), matConsole);

        var chair = new GameObject("EngineerChair");
        chair.transform.SetParent(foh.transform, false);
        chair.transform.localPosition = new Vector3(-0.2f, 0f, -0.95f);
        Cyl(chair.transform, "Base", new Vector3(0f, 0f, 0f), 0.26f, 0.05f, 0.05f, matConsole);
        Cyl(chair.transform, "Post", new Vector3(0f, 0.05f, 0f), 0.03f, 0.03f, 0.40f, matFader);
        Cyl(chair.transform, "Seat", new Vector3(0f, 0.45f, 0f), 0.22f, 0.22f, 0.06f, matConsole);

        var lamp = new GameObject("BoothLamp");
        lamp.transform.SetParent(foh.transform, false);
        lamp.transform.localPosition = new Vector3(0f, 1.4f, 0.1f);
        var ll = lamp.AddComponent<Light>();
        ll.type = LightType.Point;
        ll.color = new Color(0.55f, 0.75f, 1f);
        ll.intensity = 2.5f;
        ll.range = 3f;

        // 계획 + 코멘트: 바 카운터와 음료병 (음식과 음료를 파는 공간)
        var matCounter = MakeMat("Materials/LF_BarCounter.mat", lit);
        matCounter.SetColor("_BaseColor", new Color(0.18f, 0.08f, 0.04f, 1f));
        matCounter.SetFloat("_Smoothness", 0.5f);
        var matTop = MakeMat("Materials/LF_BarTop.mat", lit);
        matTop.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.08f, 1f));
        matTop.SetFloat("_Smoothness", 0.92f);
        matTop.SetFloat("_Metallic", 0.9f);            // 주변이 비치는 반사 상판
        var bar = new GameObject("BarCounter");
        bar.transform.SetParent(root, false);
        bar.transform.position = new Vector3(-4.2f, 0f, -6.4f);
        // 바텐더가 안에서 제조할 수 있도록: 객석 쪽 앞 카운터(상판 + 앞판)와 벽 쪽 뒷 카운터 사이를 0.8m 비워 둔다
        Box(bar.transform, "FrontPanel", new Vector3(0f, 0.55f, 1.05f), new Vector3(3.0f, 1.1f, 0.10f), matCounter);
        Box(bar.transform, "Top", new Vector3(0f, 1.12f, 0.8f), new Vector3(3.1f, 0.06f, 0.65f), matTop);
        Box(bar.transform, "SidePanel", new Vector3(-1.5f, 0.55f, 0.25f), new Vector3(0.08f, 1.1f, 1.7f), matCounter);
        Box(bar.transform, "BackCabinet", new Vector3(0f, 0.45f, -0.55f), new Vector3(3.0f, 0.9f, 0.5f), matCounter);
        Box(bar.transform, "BackTop", new Vector3(0f, 0.93f, -0.55f), new Vector3(3.05f, 0.05f, 0.55f), matCounter);
        var matShaker = MakeMat("Materials/LF_Shaker.mat", lit);
        matShaker.SetColor("_BaseColor", new Color(0.85f, 0.86f, 0.9f, 1f));
        matShaker.SetFloat("_Metallic", 0.95f);
        matShaker.SetFloat("_Smoothness", 0.9f);
        // 엔지니어석 단차(0.3m 높은 단 + 계단 한 칸)와 칸막이
        var matPartition = MakeMat("Materials/LF_FohPartition.mat", lit);
        matPartition.SetColor("_BaseColor", new Color(0.10f, 0.05f, 0.03f, 1f));
        matPartition.SetFloat("_Smoothness", 0.4f);
        var platform = new GameObject("EngineerPlatform");
        platform.transform.SetParent(root, false);
        Box(platform.transform, "Deck", new Vector3(2.5f, 0.15f, -5.9f), new Vector3(3.4f, 0.3f, 2.4f), matPartition);
        Box(platform.transform, "Step", new Vector3(1.7f, 0.075f, -4.45f), new Vector3(1.0f, 0.15f, 0.4f), matPartition);
        // 칸막이: 앞쪽은 계단 자리(x 1.2~2.2)를 비워 두고, 오른쪽과 왼쪽 옆은 막음
        Box(platform.transform, "Partition_FrontRight", new Vector3(3.2f, 0.775f, -4.78f), new Vector3(2.0f, 0.95f, 0.06f), matPartition);
        Box(platform.transform, "Partition_FrontLeft", new Vector3(1.0f, 0.775f, -4.78f), new Vector3(0.4f, 0.95f, 0.06f), matPartition);
        Box(platform.transform, "Partition_Right", new Vector3(4.17f, 0.775f, -5.9f), new Vector3(0.06f, 0.95f, 2.4f), matPartition);
        Box(platform.transform, "Partition_Left", new Vector3(0.83f, 0.775f, -5.9f), new Vector3(0.06f, 0.95f, 2.4f), matPartition);
        var matRail = matShaker;
        Box(platform.transform, "Rail_FrontRight", new Vector3(3.2f, 1.27f, -4.78f), new Vector3(2.05f, 0.04f, 0.1f), matRail);
        Box(platform.transform, "Rail_FrontLeft", new Vector3(1.0f, 1.27f, -4.78f), new Vector3(0.45f, 0.04f, 0.1f), matRail);
        Box(platform.transform, "Rail_Right", new Vector3(4.17f, 1.27f, -5.9f), new Vector3(0.1f, 0.04f, 2.45f), matRail);
        Box(platform.transform, "Rail_Left", new Vector3(0.83f, 1.27f, -5.9f), new Vector3(0.1f, 0.04f, 2.45f), matRail);

        var shaker = new GameObject("CocktailShaker");
        shaker.transform.SetParent(bar.transform, false);
        shaker.transform.localPosition = new Vector3(0.5f, 0.955f, -0.55f);
        shaker.AddComponent<MeshFilter>();
        shaker.AddComponent<MeshRenderer>().sharedMaterial = matShaker;
        var shm = shaker.AddComponent<LF_CylinderMesh>();
        shm.segments = 20; shm.radiusBottom = 0.035f; shm.radiusTop = 0.048f; shm.height = 0.22f;
        Color[] glass = { new Color(0.1f, 0.35f, 0.15f), new Color(0.35f, 0.18f, 0.05f), new Color(0.7f, 0.8f, 0.85f) };
        for (int i = 0; i < 6; i++)
        {
            var bm = MakeMat("Materials/LF_Bottle_" + (i % 3) + ".mat", lit);
            bm.SetColor("_BaseColor", glass[i % 3]);
            bm.SetFloat("_Smoothness", 0.9f);
            var b = new GameObject("Bottle_" + i);
            b.transform.SetParent(bar.transform, false);
            b.transform.localPosition = new Vector3(-1.2f + i * 0.45f, 1.15f, 0.65f);
            b.AddComponent<MeshFilter>();
            b.AddComponent<MeshRenderer>().sharedMaterial = bm;
            var cm = b.AddComponent<LF_CylinderMesh>();
            cm.segments = 16; cm.radiusBottom = 0.045f; cm.radiusTop = 0.02f; cm.height = 0.28f;
        }

        // 기말 코드 메시: 바 아치 (Base / Normal / Occlusion 맵)
        var matArch = MakeMat("Materials/LF_Arch.mat", lit);
        matArch.SetTexture("_BaseMap", Load<Texture2D>("Textures/LF_Arch_Base.png"));
        matArch.SetColor("_BaseColor", Color.white);
        matArch.SetTexture("_BumpMap", Load<Texture2D>("Textures/LF_Arch_Normal.png"));
        matArch.SetFloat("_BumpScale", 1f);
        matArch.EnableKeyword("_NORMALMAP");
        matArch.SetTexture("_OcclusionMap", Load<Texture2D>("Textures/LF_Arch_Occlusion.png"));
        matArch.SetFloat("_OcclusionStrength", 1f);
        matArch.EnableKeyword("_OCCLUSIONMAP");
        matArch.SetFloat("_Smoothness", 0.35f);
        var arch = new GameObject("BarArch");
        arch.transform.SetParent(root, false);
        arch.transform.position = new Vector3(-4.2f, 0.95f, -6.95f);     // 뒷 카운터 위에 세움
        arch.AddComponent<MeshFilter>();
        arch.AddComponent<MeshRenderer>().sharedMaterial = matArch;
        var am = arch.AddComponent<LF_ArchMesh>();
        am.outerRadius = 1.45f; am.innerRadius = 1.27f; am.legHeight = 0.75f;
        Label(arch, "[기말] 코드 메시: 바 아치", 2.4f);
        var topObj = bar.transform.Find("Top");
        if (topObj != null) Label(topObj.gameObject, "[기말] 심화 반사: 바 카운터 상판", 0.6f);

        // 아치 안쪽 선반과 술병
        var matShelf = MakeMat("Materials/LF_Shelf.mat", lit);
        matShelf.SetColor("_BaseColor", new Color(0.25f, 0.12f, 0.05f, 1f));
        for (int sIdx = 0; sIdx < 2; sIdx++)
        {
            float sy = 1.55f + sIdx * 0.5f;
            Box(bar.transform, "Shelf_" + sIdx, new Vector3(0f, sy, -0.5f), new Vector3(2.5f, 0.04f, 0.22f), matShelf);
            for (int i = 0; i < 7; i++)
            {
                var bm = MakeMat("Materials/LF_Bottle_" + ((i + sIdx) % 3) + ".mat", lit);
                var b = new GameObject("ShelfBottle_" + sIdx + "_" + i);
                b.transform.SetParent(bar.transform, false);
                b.transform.localPosition = new Vector3(-1.05f + i * 0.35f, sy + 0.02f, -0.5f);
                b.AddComponent<MeshFilter>();
                b.AddComponent<MeshRenderer>().sharedMaterial = bm;
                var cm = b.AddComponent<LF_CylinderMesh>();
                cm.segments = 16; cm.radiusBottom = 0.045f; cm.radiusTop = 0.02f; cm.height = 0.3f;
            }
        }
        var warm = new GameObject("BarLight");
        warm.transform.SetParent(root, false);
        warm.transform.position = new Vector3(-4.2f, 2.5f, -6.2f);
        var wl = warm.AddComponent<Light>();
        wl.type = LightType.Point;
        wl.color = new Color(1f, 0.62f, 0.3f);
        wl.intensity = 4f;
        wl.range = 4.5f;

        // 칵테일 잔 (원뿔 + 받침대)
        var matGlass = MakeMat("Materials/LF_CocktailGlass.mat", lit);
        matGlass.SetColor("_BaseColor", new Color(0.8f, 0.9f, 0.95f, 1f));
        matGlass.SetFloat("_Smoothness", 0.95f);
        for (int i = 0; i < 3; i++)
        {
            var cg = new GameObject("Cocktail_" + i);
            cg.transform.SetParent(bar.transform, false);
            cg.transform.localPosition = new Vector3(0.1f + i * 0.35f, 1.15f, 0.95f);
            var stem = new GameObject("Stem");
            stem.transform.SetParent(cg.transform, false);
            stem.AddComponent<MeshFilter>(); stem.AddComponent<MeshRenderer>().sharedMaterial = matGlass;
            var sm = stem.AddComponent<LF_CylinderMesh>();
            sm.segments = 12; sm.radiusBottom = 0.03f; sm.radiusTop = 0.006f; sm.height = 0.07f;
            var bowl = new GameObject("Bowl");
            bowl.transform.SetParent(cg.transform, false);
            bowl.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            bowl.AddComponent<MeshFilter>(); bowl.AddComponent<MeshRenderer>().sharedMaterial = matGlass;
            var bm2 = bowl.AddComponent<LF_CylinderMesh>();
            bm2.segments = 20; bm2.radiusBottom = 0.006f; bm2.radiusTop = 0.06f; bm2.height = 0.09f;
        }

        // 계획: 무대 뒤 로고 (LED 화면이 아니라 조명으로 벽에 띄움): 글자 모양 쿠키(gobo)를 가진 Spot Light
        var gobo = new GameObject("Gobo_CG");
        gobo.transform.SetParent(root, false);
        gobo.transform.position = new Vector3(0f, 3.0f, 4.4f);
        gobo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 2.75f, 7.5f) - gobo.transform.position);
        var gl = gobo.AddComponent<Light>();
        gl.type = LightType.Spot;
        gl.spotAngle = 40f;
        gl.range = 10f;
        gl.intensity = 45f;
        gl.color = new Color(1f, 0.45f, 0.85f);
        gl.cookie = Load<Texture2D>("Textures/LF_Gobo_CG.png");
        gl.shadows = LightShadows.None;
    }

    static void SwitchBeamShaders()
    {
        var shader = Shader.Find("CG/LF_BeamFade");
        if (shader == null) { Debug.LogError("[Final] CG/LF_BeamFade 셰이더를 찾지 못했습니다 (컴파일 오류 확인)"); return; }
        foreach (var g in AssetDatabase.FindAssets("LH_Beam_ t:Material", new[] { Dir + "/Materials" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (m == null) continue;
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            m.shader = shader;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Gain", 6f);
            m.SetFloat("_FadePower", 1.5f);
            m.SetFloat("_EdgePower", 2f);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
        }
    }

    static void Cyl(Transform parent, string name, Vector3 localPos, float radiusBottom, float radiusTop, float height, Material mat)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.AddComponent<MeshFilter>();
        g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var c = g.AddComponent<LF_CylinderMesh>();
        c.segments = 20; c.radiusBottom = radiusBottom; c.radiusTop = radiusTop; c.height = height;
    }

    static void Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
        c.name = name;
        c.transform.SetParent(parent, false);
        c.transform.localPosition = localPos;
        c.transform.localScale = scale;
        c.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    static void MakeGuitar(Transform root, string name, Vector3 pos, float lean, float length, float waist, float lower, float upper,
                           float neckLength, Material body, Material neck)
    {
        var g = new GameObject(name);
        g.transform.SetParent(root, false);
        g.transform.position = pos;
        g.transform.rotation = Quaternion.Euler(0f, 0f, lean);

        var b = new GameObject("Body");
        b.transform.SetParent(g.transform, false);
        b.transform.localPosition = new Vector3(0f, length * 0.5f + 0.02f, 0f);
        b.AddComponent<MeshFilter>();
        b.AddComponent<MeshRenderer>().sharedMaterial = body;
        var m = b.AddComponent<LF_GuitarBodyMesh>();
        m.length = length; m.waist = waist; m.lowerBout = lower; m.upperBout = upper;

        Box(g.transform, "Neck", new Vector3(0f, length + 0.02f + neckLength * 0.5f - 0.05f, 0.01f), new Vector3(0.05f, neckLength, 0.035f), neck);
        Box(g.transform, "Headstock", new Vector3(0f, length + 0.02f + neckLength - 0.02f, 0.01f), new Vector3(0.075f, 0.16f, 0.03f), neck);
    }

    // ---------------------------------------------------------------- helpers
    static T Load<T>(string rel) where T : Object { return AssetDatabase.LoadAssetAtPath<T>(Dir + "/" + rel); }

    static Material MakeMat(string rel, Shader shader)
    {
        string path = Dir + "/" + rel;
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void FixTextureImports()
    {
        SetImport("Textures/LF_Arch_Normal.png", ti => { ti.textureType = TextureImporterType.NormalMap; });
        SetImport("Textures/LF_Arch_Occlusion.png", ti => { ti.sRGBTexture = false; });
        SetImport("Textures/LF_Decal_Logo.png", ti => { ti.alphaIsTransparency = true; });
        SetImport("Textures/LF_Decal_Tape.png", ti => { ti.alphaIsTransparency = true; });
        SetImport("Textures/LF_Gobo_CG.png", ti => { ti.textureType = TextureImporterType.Cookie; ti.alphaSource = TextureImporterAlphaSource.FromGrayScale; ti.wrapMode = TextureWrapMode.Clamp; });
    }

    static void SetImport(string rel, System.Action<TextureImporter> edit)
    {
        string path = Dir + "/" + rel;
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("[Final] 텍스처를 찾지 못했습니다: " + path); return; }
        edit(ti);
        ti.SaveAndReimport();
    }

    static GameObject MakeWedge(Transform parent, Material mat)
    {
        // 기본 도형(큐브)에서 정점 이동 + 면 밀어내기로 바닥 모니터 모양을 만든다
        var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(0.9f, 0.55f, 0.6f));
        pb.name = "StageMonitor_PB";
        pb.transform.SetParent(parent, false);
        pb.transform.position = new Vector3(-3.1f, 0.6f + 0.275f, 4.55f);

        // 객석 쪽(-z) 윗 정점 4개 중 2개를 내려 앞쪽이 낮은 쐐기 모양으로
        float top = pb.positions.Max(p => p.y);
        float front = pb.positions.Min(p => p.z);
        var frontTop = new List<int>();
        for (int i = 0; i < pb.positions.Count; i++)
        {
            var p = pb.positions[i];
            if (p.y > top - 0.001f && p.z < front + 0.001f) frontTop.Add(i);
        }
        pb.TranslateVertices(frontTop, new Vector3(0f, -0.32f, 0f));

        // 기울어진 윗면(스피커 면)을 안쪽으로 살짝 밀어 넣는다
        var slope = pb.faces.OrderByDescending(f => Math.Normal(pb, f).y).First();
        pb.Extrude(new[] { slope }, ExtrudeMethod.FaceNormal, -0.04f);

        pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
        pb.ToMesh();
        pb.Refresh();
        return pb.gameObject;
    }

    static Material ReplaceMaterial(string oldName, string newRel, string shaderName, bool useBaseMap)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogError("[Final] 셰이더를 찾지 못했습니다: " + shaderName + " (컴파일 오류를 먼저 확인하세요)"); return null; }
        var nm = MakeMat(newRel, shader);
        bool colored = false;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name == oldName)
                {
                    if (!colored && mats[i].HasProperty("_BaseColor")) { nm.SetColor("_BaseColor", mats[i].GetColor("_BaseColor")); colored = true; }
                    mats[i] = nm; changed = true;
                }
            }
            if (changed) r.sharedMaterials = mats;
        }
        return nm;
    }

    static GameObject MakeDecal(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 아래(-y)를 향해 투사
        var d = go.AddComponent<DecalProjector>();
        d.material = mat;
        d.size = size;
        d.pivot = new Vector3(0f, 0f, size.z * 0.5f);
        return go;
    }

    static GameObject MakeTour(Transform parent)
    {
        var pathRoot = new GameObject("Tour_Path");
        pathRoot.transform.SetParent(parent, false);
        // 공연장 입구(객석 뒤)에서 무대 앞까지 곡선을 그리며 걸어 들어가는 오프닝 카메라
        Vector3[] pts =
        {
            new Vector3(-1.6f, 1.7f, -6.9f), new Vector3(1.2f, 1.65f, -4.9f), new Vector3(-1.0f, 1.55f, -2.4f),
            new Vector3(0.9f, 1.6f, 0.2f),   new Vector3(-0.4f, 1.7f, 2.2f),  new Vector3(0.0f, 1.9f, 3.3f)
        };
        var tf = new Transform[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            var p = new GameObject("P" + i);
            p.transform.SetParent(pathRoot.transform, false);
            p.transform.position = pts[i];
            tf[i] = p.transform;
        }
        var look = new GameObject("Tour_LookTarget");
        look.transform.SetParent(parent, false);
        look.transform.position = new Vector3(0f, 1.3f, 5.8f);

        var camGo = new GameObject("Tour_Camera");
        camGo.transform.SetParent(parent, false);
        camGo.transform.position = pts[0];
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.1f;
        camGo.AddComponent<UniversalAdditionalCameraData>();

        var sc = camGo.AddComponent<LF_SplineCamera>();
        sc.controlPoints = tf;
        sc.lookTarget = look.transform;
        sc.tourCamera = cam;
        var main = Camera.main;
        sc.playerCamera = main;
        sc.loop = false;
        sc.duration = 30f;
        return camGo;
    }

    static void SetupPostProcessing()
    {
        var volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
        var vol = volumes.FirstOrDefault(v => v.name == "Global Volume") ?? volumes.FirstOrDefault();
        if (vol == null) { Debug.LogWarning("[Final] Volume을 찾지 못했습니다."); return; }
        var profile = vol.sharedProfile;
        if (profile == null) { Debug.LogWarning("[Final] Volume에 프로필이 없습니다."); return; }

        if (!profile.TryGet(out Vignette vg))
        {
            vg = ScriptableObject.CreateInstance<Vignette>();
            vg.name = "Vignette";
            profile.components.Add(vg);
            AssetDatabase.AddObjectToAsset(vg, profile);
        }
        vg.active = true;
        vg.intensity.Override(0.38f);
        vg.smoothness.Override(0.45f);
        vg.color.Override(Color.black);

        if (!profile.TryGet(out ColorAdjustments ca))
        {
            ca = ScriptableObject.CreateInstance<ColorAdjustments>();
            ca.name = "ColorAdjustments";
            profile.components.Add(ca);
            AssetDatabase.AddObjectToAsset(ca, profile);
        }
        ca.active = true;
        ca.contrast.Override(14f);
        ca.saturation.Override(12f);
        ca.colorFilter.Override(new Color(1f, 0.93f, 0.97f, 1f));

        EditorUtility.SetDirty(profile);
    }

    static void Label(GameObject go, string text, float height)
    {
        if (go == null) return;
        var l = go.GetComponent<FinalLabel>();
        if (l == null) l = go.AddComponent<FinalLabel>();
        var so = new SerializedObject(l);
        so.FindProperty("label").stringValue = text;
        so.FindProperty("offset").vector3Value = new Vector3(0f, height, 0f);
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
