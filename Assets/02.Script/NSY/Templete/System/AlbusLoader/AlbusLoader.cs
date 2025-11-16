//using DG.Tweening;
//using Facebook.Unity;
//using Firebase;
//using Firebase.Analytics;
//using GameAnalyticsSDK;
//using System.Collections;
//using UnityEngine;
//using UnityEngine.SceneManagement;
//using UnityEngine.UI;

//namespace ALBUSDEV
//{
//    /// <summary>
//    /// Loader scene의 진입점
//    /// 앱 실행 -> Loader.scene실행 -> AlbusLoader.cs 실행 -> 로고 연출과 씬 변경(진행중인 스테이지)
//    /// </summary>
//    public class AlbusLoader : MonoBehaviour
//    {
//        private bool hasConsentForAnalytics = true;

//        [SerializeField] Image[] albusLogoImage;
//        [SerializeField] GameObject LoadingObj;
//        [SerializeField] Slider slider;

//        const float time = 0.5f;

//        readonly Color alphaColor = new Color(1, 1, 1, 0);
//        readonly WaitForSeconds waitTime = new WaitForSeconds(time);

//        // 로고 이미지에 페이드아웃 효과를 준 후, 게임 씬으로 변경합니다.
//        IEnumerator Start()
//        {
//            // 모든 로고의 알파값을 0으로 수정
//            foreach (var logo in albusLogoImage) logo.color = alphaColor;

//            Debug.Log("<color=green>[Albus Loader Begin]</color>");
//            yield return waitTime;
//            //DontDestroyOnLoad(this.gameObject);

//            // Fade in
//            foreach (var logo in albusLogoImage)
//            {
//                logo.DOFade(1f, time);
//            }

//            //1초 대기
//            yield return waitTime;

//            yield return StartCoroutine(InitializeGameAnalytics());
//            yield return StartCoroutine(InitializeFacebook());
//            yield return StartCoroutine(InitializeFirebase());

//            yield return waitTime;

//            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
//            Destroy(eventSystem.gameObject);

//            // Fade out
//            foreach (var logo in albusLogoImage)
//            {
//                logo.DOFade(0f, time);
//            }
//            yield return waitTime;

//            // 씬 로드 완료 이벤트 등록
//            //bool isLoaded = false;
//            //SceneManager.sceneLoaded += OnSceneLoaded;

//            SceneChanger.ChangeScene();
//            //SceneManager.LoadSceneAsync("Test");
            
//            //yield return new WaitUntil(() => isLoaded);

//            //void OnSceneLoaded(Scene scene, LoadSceneMode mode)
//            //{
//            //    isLoaded = true;
//            //    SceneManager.sceneLoaded -= OnSceneLoaded;
//            //}

//            //Debug.Log("<color=green>[Albus Loader End]</color>"); 

//            //Destroy(this.gameObject);
//        }


//        private IEnumerator InitializeGameAnalytics()
//        {
//            Debug.Log("[AdManager] Initializing GameAnalytics...");

//            if (hasConsentForAnalytics)
//            {
//                GameAnalytics.Initialize();
//                Debug.Log("[AdManager] GameAnalytics initialized with consent");
//            }
//            else
//            {
//                GameAnalytics.Initialize();
//                Debug.Log("[AdManager] GameAnalytics initialized with limited data collection");
//            }

//            yield return null;
//        }

//        private IEnumerator InitializeFacebook()
//        {
//            Debug.Log("[AdManager] Initializing Facebook SDK...");

//            bool isFacebookReady = false;

//            FB.Init(() =>
//            {
//                if (FB.IsInitialized)
//                {
//                    FB.ActivateApp();

//                    if (!hasConsentForAnalytics)
//                    {
//                        FB.Mobile.SetAutoLogAppEventsEnabled(false);
//                        FB.Mobile.SetAdvertiserIDCollectionEnabled(false);
//                        Debug.Log("[AdManager] Facebook SDK initialized with limited data collection");
//                    }
//                    else
//                    {
//                        FB.Mobile.SetAutoLogAppEventsEnabled(true);
//                        FB.Mobile.SetAdvertiserIDCollectionEnabled(true);
//                        Debug.Log("[AdManager] Facebook SDK initialized with full data collection");
//                    }
//                }
//                else
//                {
//                    Debug.LogError("[AdManager] Failed to initialize Facebook SDK");
//                }

//                isFacebookReady = true;
//            });

//            yield return new WaitUntil(() => isFacebookReady);
//        }

//        private IEnumerator InitializeFirebase()
//        {
//            bool isFirebaseReady = false;

//            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWith(task =>
//            {
//                var dependencyStatus = task.Result;
//                if (dependencyStatus == Firebase.DependencyStatus.Available)
//                {
//                    FirebaseApp app = FirebaseApp.DefaultInstance;
//                    FirebaseAnalytics.SetAnalyticsCollectionEnabled(hasConsentForAnalytics);
//                    //Crashlytics.ReportUncaughtExceptionsAsFatal = true;

//                    if (hasConsentForAnalytics)
//                    {
//                        Debug.Log("[AdManager] Firebase Analytics enabled with consent");
//                    }
//                    else
//                    {
//                        Debug.Log("[AdManager] Firebase Analytics disabled - no consent");
//                    }
//                }
//                else
//                {
//                    Debug.LogError($"[AdManager] Could not resolve Firebase dependencies: {dependencyStatus}");
//                }

//                isFirebaseReady = true;
//            });

//            yield return new WaitUntil(() => isFirebaseReady);
//        }
//    }
//}