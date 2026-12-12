using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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
}
