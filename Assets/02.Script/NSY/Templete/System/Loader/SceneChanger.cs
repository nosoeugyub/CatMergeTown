//using System.Collections;
//using UnityEngine;
//using ALBUSDEV.Managers;
//using System.Threading.Tasks;

///// <summary>
///// 씬 전환을 담당하는 매니저 클래스.
///// 플랫폼별(iOS/Android) 처리 분기를 포함하며,
///// iOS에서는 App Store 버전 검사를 수행한 뒤 씬을 전환한다.
///// </summary>
//public class SceneChanger : MonoBehaviour
//{
//    // ======= 상태 플래그 =======
//    public static bool IsReadyChangeScene = false; // 씬 전환 준비 완료 여부
//    public static bool IsReadyMove = false;        // 이동(transition) 준비 완료 여부
//    public static bool isDataReady = false;        // 데이터 로드 완료 여부

//    /// <summary>
//    /// 씬 전환을 수행하는 진입 메서드.
//    /// 플랫폼별로 다른 로직을 수행한다.
//    /// </summary>
//    public static void ChangeScene()
//    {
//#if UNITY_IOS
//        // iOS에서는 App Store 버전 검사를 수행 후 씬 전환
//        WaitIOSVirsionCheck().Forget();
//#elif UNITY_ANDROID
//        // Android에서는 바로 씬 로드
//        ResourceLoadingSceneManager.LoadSceneAsync(DB.DataManager.User.SelectedStage.ToString()).Forget();
//#endif
//    }

//    /// <summary>
//    /// iOS 버전 확인 루틴 (코루틴 버전, 현재는 미사용)
//    /// </summary>
//    private IEnumerator WaitIOSVersionCheckRoutine()
//    {
//        System.UriBuilder defaultUrl = new System.UriBuilder($"https://itunes.apple.com/lookup?bundleId={IOSVersionChecker.bundleCode}");
//        yield return StartCoroutine(IOSVersionChecker.GetJsonStringRoutine(defaultUrl.Uri.ToString(), CheckVersion));
//    }

//    /// <summary>
//    /// iOS 버전 확인 루틴 (UniTask 비동기 버전)
//    /// App Store API에서 버전 정보를 가져와 CheckVersion으로 전달한다.
//    /// </summary>
//    async private static UniTaskVoid WaitIOSVirsionCheck()
//    {
//        System.UriBuilder defaultUrl = new System.UriBuilder($"https://itunes.apple.com/lookup?bundleId={IOSVersionChecker.bundleCode}");
//        await IOSVersionChecker.GetJsonStringRoutine(defaultUrl.Uri.ToString(), CheckVersion).ToUniTask();
//    }

//    /// <summary>
//    /// App Store에서 받아온 버전 정보를 확인하고,
//    /// 현재 앱 버전과 비교한 뒤 업데이트 유도 또는 씬 전환을 수행한다.
//    /// </summary>
//    /// <param name="success">버전 정보 요청 성공 여부</param>
//    /// <param name="result">App Store에서 받아온 JSON 결과</param>
//    private static void CheckVersion(bool success, string result)
//    {
//        if (!success)
//        {
//            // 버전 정보를 가져오지 못한 경우: 네트워크 문제, 서버 문제 등
//            Debug.Log("버전 정보를 읽지 못함");
//            ResourceLoadingSceneManager.LoadSceneAsync(DB.DataManager.User.SelectedStage.ToString()).Forget();
//            return;
//        }

//        // 스토어 버전 및 현재 앱 버전 추출
//        string storeVersionCode = IOSVersionChecker.GetVersionFromJson(result);
//        string currentVersionCode = Application.version;

//        // 버전이 동일한 경우 → 바로 씬 전환
//        if (storeVersionCode.Equals(currentVersionCode))
//        {
//            Debug.Log("버전 동일");
//            ResourceLoadingSceneManager.LoadSceneAsync(DB.DataManager.User.SelectedStage.ToString()).Forget();
//            return;
//        }
//        else
//        {
//            // 버전 비교를 위해 '.' 기준으로 분리
//            string[] storeVersionStr = storeVersionCode.Split('.');
//            string[] currentVersionStr = currentVersionCode.Split('.');

//            int storeValue;
//            int curValue;

//            // 각 버전 자리수별 비교 (예: 1.2.3)
//            for (int i = 0; i < storeVersionStr.Length; i++)
//            {
//                if (int.TryParse(storeVersionStr[i], out storeValue) && int.TryParse(currentVersionStr[i], out curValue))
//                {
//                    // 스토어 버전이 더 높은 경우 → 업데이트 필요
//                    if (storeValue > curValue)
//                    {
//                        // Update 알림
//                        Debug.Log("업데이트 권유");
//#if UNITY_IOS
//                        // iOS 네이티브 팝업으로 스토어 이동 유도
//                        // iOSPlugin.ShowYesNoAlertConfirmation("Infomation", "Update", "OpenStore", "QuitApplication");
//#endif
//                        break;
//                    }
//                }
//                else
//                {
//                    // 버전 문자열 파싱 실패 시 → 오류 출력 후 기본 씬 로드
//                    Debug.LogError("Invalid version code detected");
//                    ResourceLoadingSceneManager.LoadSceneAsync(DB.DataManager.User.SelectedStage.ToString()).Forget();
//                    return;
//                }
//            }
//            // 버전 비교 종료 후 씬 전환 수행
//            ResourceLoadingSceneManager.LoadSceneAsync(DB.DataManager.User.SelectedStage.ToString()).Forget();
//        }
//    }
//}