using System.Collections;
using UnityEngine;
using Newtonsoft.Json;

public class IOSVersionChecker : MonoBehaviour
{
    public const string bundleCode = "com.Albus.RollerDisco";

//    private void Start()
//    {
//#if UNITY_IOS
//        CheckAppstoreNewVersion();
//#endif
//    }

    private void CheckAppstoreNewVersion()
    {
        System.UriBuilder defaultUrl = new System.UriBuilder($"https://itunes.apple.com/lookup?bundleId={bundleCode}");  
        
        // StartCoroutine(GetJsonStringRoutine(defaultUrl.Uri.ToString(), CheckVersion));
    }

    /// <summary>
    /// _url로 HTTP GET request를 하여 문자열 가져온다. 
    /// </summary>
    public static IEnumerator GetJsonStringRoutine(string _url, System.Action<bool, string> _result)
    {
        Debug.Log($"[WWW] URL : {_url}");

        using (UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(_url))
        {
            yield return request.SendWebRequest();
            
            try
            {
                if (request.result == UnityEngine.Networking.UnityWebRequest.Result.Success && request.responseCode == 200)
                {
                    _result.Invoke(true, request.downloadHandler.text);
                }
                else
                {
                    Debug.LogError("[Error]: " + request.responseCode + request.error);
                    _result.Invoke(false, request.error);
                }
            }
            catch (System.Exception e)
            {
                Debug.Log("[Exception]: " + e.ToString());
                _result.Invoke(false, e.ToString());
            }
            finally
            {
            }
        }
    }
    /// <summary>
    /// IOS Appstore 링크를 통해서 json형식 정보 가져오고 해당 json에서 추출한 버전코드를 반환한다.
    /// </summary>
    public static string GetVersionFromJson(string json)
    {
        // json을 1차적으로 변환 key: results 의 value 값 확인
        Newtonsoft.Json.Linq.JObject data = JsonConvert.DeserializeObject<Newtonsoft.Json.Linq.JObject>(json);
        string dataString = data["results"].ToString();
        // 1차로 변환한 문자열에서 문자열 시작과 끝에 있는 "[", "]"를 인식하지 못하여 해당 문자열을 Substring()를 이용해 제거하고 2차로 변환해준다. 
        Newtonsoft.Json.Linq.JObject resultData = JsonConvert.DeserializeObject<Newtonsoft.Json.Linq.JObject>(dataString.Substring(1, dataString.Length - 2));
        // 변환한 데이터에서  key: version 의 값이 지금 배포되고 있는 앱의 버전이다.
        string versionStr = resultData["version"].ToString();
        return versionStr;
    }

    private static void CheckVersion(bool success, string result)
    {
        if (!success)
        {
            // 확인하지 못하는 경우 체크.. 
            // 인터넷 연결?
            // 애플 서버 문제?
            // 애플 반환 문자열 형식 변경? 

            Debug.Log("버전 정보를 읽지 못함");

            return;
        }
        
        string storeVersionCode = GetVersionFromJson(result);
        string currentVersionCode = Application.version;

        // 버전코드가 동일 
        if (storeVersionCode.Equals(currentVersionCode))
        {
            return;
        }
        else
        {
            string[] storeVersionStr = storeVersionCode.Split('.');
            string[] currentVersionStr = currentVersionCode.Split('.');
            
            int storeValue;
            int curValue;


            for (int i = 0; i < storeVersionStr.Length; i++)
            {
                if (int.TryParse(storeVersionStr[i], out storeValue) && int.TryParse(currentVersionStr[i], out curValue))
                {
                    if (storeValue > curValue)
                    {
                        // Update 알림
                        Debug.Log("업데이트 권유");
//#if UNITY_IOS
//                        iOSPlugin.ShowAlertConfirmation("Infomation", "Update", "CallBack");
//#endif

                        return;
                    }
                }
                else
                {
                    Debug.LogError("Invalid version code detected");

                    return;
                }
            }
        }
    }
}
