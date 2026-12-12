using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// S28 실습: S27_Landscape를 S28_Landscape로 복사하고 슬라이드 표대로 포스트프로세싱을 설정한다.
//  - Global Volume + S28_Profile : Bloom, Tonemapping, Color Adjustments, Vignette
//  - Pavilion Volume(Local) + S28_Local_Profile : 정자 안은 따뜻하게
public static class S28_BuildPostProcessing
{
    const string Dir = "Assets/S28";

    [MenuItem("Tools/S28/Build Post Processing Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string scenePath = Dir + "/S28_Landscape.unity";
        if (!System.IO.File.Exists(scenePath)) AssetDatabase.CopyAsset("Assets/S27/S27_Landscape.unity", scenePath);
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // ---- 효과가 보일 조건: Main Camera의 Post Processing 켜기 ----
        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            EditorUtility.SetDirty(data);
        }

        // ---- Global Volume + S28_Profile ----
        var global = FindOrCreate("Global Volume");
        var gv = GetOrAdd<Volume>(global);
        gv.isGlobal = true; gv.weight = 1f; gv.priority = 0f;
        var profile = LoadOrCreateProfile(Dir + "/S28_Profile.asset");

        var bloom = Get<Bloom>(profile);
        bloom.threshold.Override(1f);
        bloom.intensity.Override(1f);
        bloom.scatter.Override(0.7f);
        bloom.tint.Override(Color.white);

        var tone = Get<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.ACES);

        var ca = Get<ColorAdjustments>(profile);
        ca.contrast.Override(15f);
        ca.colorFilter.Override(new Color(200f / 255f, 220f / 255f, 1f));
        ca.saturation.Override(-15f);

        var vig = Get<Vignette>(profile);
        vig.color.Override(Color.black);
        vig.center.Override(new Vector2(0.5f, 0.5f));
        vig.intensity.Override(0.35f);
        vig.smoothness.Override(0.4f);
        vig.rounded.Override(false);

        EditorUtility.SetDirty(profile);
        gv.sharedProfile = profile;

        // ---- Pavilion Volume (Local) + S28_Local_Profile ----
        var local = FindOrCreate("Pavilion Volume");
        var box = GetOrAdd<BoxCollider>(local);
        box.isTrigger = true;
        var pav = GameObject.Find("Pavilion");
        if (pav != null)
        {
            var rs = pav.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                local.transform.position = b.center;
                local.transform.rotation = Quaternion.identity;
                local.transform.localScale = Vector3.one;
                box.center = Vector3.zero;
                box.size = b.size;
            }
        }
        var lv = GetOrAdd<Volume>(local);
        lv.isGlobal = false; lv.blendDistance = 3f; lv.priority = 1f; lv.weight = 1f;
        var lprofile = LoadOrCreateProfile(Dir + "/S28_Local_Profile.asset");
        var lca = Get<ColorAdjustments>(lprofile);
        lca.colorFilter.Override(new Color(1f, 210f / 255f, 170f / 255f));
        lca.postExposure.Override(0.3f);
        EditorUtility.SetDirty(lprofile);
        lv.sharedProfile = lprofile;

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = global;
        Debug.Log("[S28] S28_Landscape에 Global Volume(S28_Profile)과 Pavilion Volume(S28_Local_Profile)을 만들었습니다.");
    }

    // Unity 오브젝트는 ?? 연산자로 null 확인이 안 되므로 직접 확인
    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    static GameObject FindOrCreate(string name)
    {
        var go = GameObject.Find(name);
        return go != null ? go : new GameObject(name);
    }

    static VolumeProfile LoadOrCreateProfile(string path)
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
        }
        return p;
    }

    // Profile에 Override가 없으면 추가하고, 있으면 그대로 씀
    static T Get<T>(VolumeProfile p) where T : VolumeComponent
    {
        if (!p.TryGet(out T c))
        {
            c = p.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
        }
        c.active = true;
        EditorUtility.SetDirty(c);
        return c;
    }
}
