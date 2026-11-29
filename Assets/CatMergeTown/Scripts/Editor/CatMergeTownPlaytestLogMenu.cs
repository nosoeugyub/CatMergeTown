using System;
using System.IO;
using CatMergeTown.Playtest;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.EditorTools
{
    /// <summary>
    /// 테스트 로그(T-027) 에디터 메뉴. 에디터 플레이 기록 = {persistentDataPath}/CatMergeTown/playtest_log.json.
    /// 기기(개발·QA 빌드)에서는 디버그 메뉴의 Export Log 를 쓴다.
    /// </summary>
    public static class CatMergeTownPlaytestLogMenu
    {
        [MenuItem("CatMergeTown/Playtest Log/Export")]
        public static void Export()
        {
            var store = new FilePlaytestLogStore();
            if (!store.TryLoad(out var data))
            {
                EditorUtility.DisplayDialog("Playtest Log", "기록이 없습니다: " + store.FilePath, "OK");
                return;
            }
            var result = PlaytestLogExporter.Export(data, null, DateTime.UtcNow);
            Debug.Log($"[CatMergeTown] 테스트 로그 내보냄: {result.JsonPath}\n{result.RunsCsvPath}\n{result.AugmentsCsvPath}");
            EditorUtility.RevealInFinder(result.RunsCsvPath);
        }

        [MenuItem("CatMergeTown/Playtest Log/Open Folder")]
        public static void OpenFolder()
        {
            string dir = FilePlaytestLogStore.DefaultDirectory;
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }

        [MenuItem("CatMergeTown/Playtest Log/Clear")]
        public static void Clear()
        {
            if (Application.isPlaying && PlaytestLogger.Shared != null) PlaytestLogger.Shared.ClearAll();
            else new FilePlaytestLogStore().Clear();
            Debug.Log("[CatMergeTown] 테스트 로그를 지웠다");
        }
    }
}
