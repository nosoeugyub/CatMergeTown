using System;
using System.Linq;
using CatMergeTown.Save;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 메인 씬 전체 조립: 작업마다 만든 "Setup/Add ... To Main Scene" 메뉴를 작업 순서대로 한 번에 실행한다.
    /// 각 단계는 이미 있으면 설정만 다시 맞추므로 여러 번 실행해도 된다.
    /// - 메뉴: CatMergeTown/Setup/Assemble Main Scene (All Steps)
    /// - 명령줄: -executeMethod CatMergeTown.Editor.CatMergeTownSceneAssembler.AssembleBatch
    /// - 빌드(CatMergeTownBuild)는 빌드 직전에 자동으로 실행한다.
    /// 새 화면을 추가하는 작업은 Steps 에 한 줄을 더한다.
    /// </summary>
    public static class CatMergeTownSceneAssembler
    {
        private static readonly (string name, Action run)[] Steps =
        {
            ("씬·폴더", () => { if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null) CatMergeTownSceneBuilder.Build(openAfterBuild: true); }),
            ("시간 배율 설정", () => CatMergeTownBuildFlavorSettings.EnsureTimeScaleConfig()),
            ("데이터 에셋", CatMergeTownDataAssets.EnsureAssetsFromMenu),
            ("대사 에셋", CatMergeTownDialogueAssets.EnsureAssetsFromMenu),
            ("머지 보드", CatMergeTownBoardSceneSetup.AddToMainSceneFromMenu),
            ("보드 화면 HUD", CatMergeTownBoardScreenSetup.AddToMainSceneFromMenu),
            ("마을 인벤토리", CatMergeTownInventorySceneSetup.AddToMainSceneFromMenu),
            ("광고·에너지 바", CatMergeTownAdSceneSetup.AddToMainSceneFromMenu),
            ("증강 화면 프리팹", CatMergeTownAugmentScreenSetup.CreatePrefabFromMenu),
            ("증강 화면", CatMergeTownAugmentScreenSetup.AddToMainSceneFromMenu),
            ("복구 장면", CatMergeTownRestoreSceneSetup.AddToMainSceneFromMenu),
            ("기기 저장", CatMergeTownSaveSetup.AddToMainSceneFromMenu),
            ("타이틀·로비", CatMergeTownLobbySceneSetup.AddToMainSceneFromMenu),
            ("마을 완료 화면", CatMergeTownVillageCompleteSetup.AddToMainSceneFromMenu),
            ("오프닝", CatMergeTownOpeningSetup.AddToMainSceneFromMenu),
            ("주민 대사", CatMergeTownDialogueAssets.AddToMainSceneFromMenu),
            ("튜토리얼", CatMergeTownTutorialSetup.AddToMainSceneFromMenu),
            ("사운드·이펙트", CatMergeTownAudioSetup.AddToMainSceneFromMenu),
            // 마지막에 둔다: UICanvas 첫 자식(형제 순서 0)으로 다시 맞춘다 (T-067)
            ("보드 화면 배경", CatMergeTownBoardBackgroundSetup.AddToMainSceneFromMenu),
            // 저장된 Image 를 규격표 §3 에 맞춘다 (Border → Sliced, 아이콘 → Preserve Aspect). 형제 순서는 바꾸지 않는다 (T-073)
            ("Image 설정", CatMergeTownImageSettings.ApplyToMainSceneAndPrefabs),
        };

        [MenuItem("CatMergeTown/Setup/Assemble Main Scene (All Steps)", priority = 0)]
        public static void AssembleFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var ok = Assemble();
            EditorUtility.DisplayDialog("CatMergeTown", ok ? "메인 씬 조립 완료" : "메인 씬 조립 중 오류 — Console 을 확인하세요", "확인");
        }

        /// <summary>명령줄 실행용: 조립 후 Unity 를 종료한다 (성공 0, 실패 1).</summary>
        public static void AssembleBatch()
        {
            var ok = false;
            try { ok = Assemble(); }
            catch (Exception e) { Debug.LogError("[CMT-ASSEMBLE] 예외: " + e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>모든 단계를 실행하고 메인 씬을 빌드 목록 맨 앞에 넣는다. 핵심 오브젝트가 있으면 true.</summary>
        public static bool Assemble()
        {
            var failed = 0;
            foreach (var (name, run) in Steps)
            {
                try
                {
                    // 앞 단계가 남긴 수정 사항을 먼저 저장 — 안 그러면 각 단계의 "저장할까요?" 창이
                    // batch 모드에서 자동 취소되어 그 단계가 아무것도 안 하고 끝난다.
                    EditorSceneManager.SaveOpenScenes();
                    run();
                    Debug.Log($"[CMT-ASSEMBLE] ✓ {name}");
                }
                catch (Exception e)
                {
                    failed++;
                    Debug.LogError($"[CMT-ASSEMBLE] ✗ {name}: {e}");
                }
            }
            AssetDatabase.SaveAssets();

            // 빌드 목록에 메인 씬
            var path = CatMergeTownSceneBuilder.ScenePath;
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            // 확인: 게임을 시작시키는 저장 부트스트랩이 씬에 있어야 한다
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var boot = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSaveBootstrap>(true)).FirstOrDefault();
            var roots = scene.GetRootGameObjects().Length;
            Debug.Log($"[CMT-ASSEMBLE] 결과: 실패 단계 {failed}개 · 루트 오브젝트 {roots}개 · GameSaveBootstrap {(boot != null ? "있음" : "없음")}");
            return boot != null;
        }
    }
}
