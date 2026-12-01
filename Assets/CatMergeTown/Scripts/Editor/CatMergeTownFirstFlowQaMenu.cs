using CatMergeTown.Save;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// T-099 점검표 §3-7 (새 첫 실행 흐름) 에디터 플레이 확인용.
    /// 저장 파일(save.json·.tmp·.bak)과 이 프로젝트의 PlayerPrefs(섬 홈 퀘스트 완료 기록 cmt.home.* 포함, §4 P-09)를 모두 지우고
    /// Loading 씬을 열어 플레이를 시작한다 → "새로 설치한 상태"와 같은 조건으로 N-1~N-9 를 본다.
    /// N-10·N-11(도중 종료·두 번째 실행)은 플레이를 멈춘 뒤 이 메뉴 대신 Loading 씬에서 그냥 ▶ 를 누른다.
    /// </summary>
    public static class CatMergeTownFirstFlowQaMenu
    {
        public const string MenuPath = "CatMergeTown/QA/First Flow - New Save And Play From Loading (T-099)";

        [MenuItem(MenuPath)]
        private static void NewSaveAndPlay()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[CatMergeTown] 플레이 중에는 실행할 수 없다. 플레이를 멈춘 뒤 다시 실행한다.");
                return;
            }
            if (!EditorUtility.DisplayDialog("CatMergeTown — 첫 실행 흐름 확인 (T-099)",
                    "저장 파일과 이 프로젝트의 PlayerPrefs 를 모두 지우고 Loading 씬부터 플레이합니다.\n(새로 설치한 상태와 같은 조건)",
                    "지우고 플레이", "취소"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ResetToNewSave();
            EditorSceneManager.OpenScene(CatMergeTownSceneAssembler.LoadingScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>저장 파일 + PlayerPrefs 를 지워 첫 실행 상태로 만든다.</summary>
        public static void ResetToNewSave()
        {
            new AtomicFileSaveStorage(GameSaveService.DefaultPath).Delete();
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log($"[CatMergeTown] 새 저장 상태로 초기화: {GameSaveService.DefaultPath} 삭제 + PlayerPrefs 전체 삭제");
        }
    }
}
