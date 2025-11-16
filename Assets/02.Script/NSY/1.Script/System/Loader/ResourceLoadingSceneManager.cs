//using System.Threading.Tasks;
//using UnityEngine;
//using UnityEngine.SceneManagement;

//namespace ALBUSDEV.Managers
//{
//    public static class ResourceLoadingSceneManager
//    {
//        private static string LoaderSceneName = "Loader";
//        private static bool Loader = false;

//        async public static UniTask LoadSceneAsync(string sceneName)
//        {
//            if (SceneManager.GetActiveScene().name == LoaderSceneName) Loader = true;
//            else Loader = false;

//            if (System.Enum.TryParse(sceneName, out Stage stage))
//            {
//                //데이터 로드, IAP 세팅           
//                if (Loader) await UniTask.WaitUntil(() => SceneChanger.isDataReady);

//                // 이미지 로드
//                await ResourcesPoolingManager.Instance.SpriteLoad(stage);
//                Debug.Log($"<color=cyan>Init {stage} SpriteLoad Completed!</color>");

//                // 오브젝트 풀 로드
//                await ObjectPool.Instance.LoadPool();
//                Debug.Log($"<color=cyan>Init Object Pooling Completed!</color>");

//                //씬 전환
//                AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
//                await asyncLoad.ToUniTask(); 
//                Debug.Log($"<color=cyan>{sceneName} Scene Open!</color>");

//                asyncLoad.allowSceneActivation = true;
//            }
//            else Debug.LogError("스테이지 오류");

//            if (Loader)
//            {
//                SceneChanger.IsReadyChangeScene = true;
//            }
//            //로더가 아니면 로딩씬 종료 실행
//            else await Loading.ActionStart();
//            await UniTask.NextFrame();


//            //튜토리얼
//            TutorialManager.Instance.Init_Tutorial();
//        }
//    }
//}