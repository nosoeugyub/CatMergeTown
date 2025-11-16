#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace ALBUSDEV
{
    public class GoogleSheet
    {
        readonly string URL = "https://docs.google.com/spreadsheets/d/1MUxrghlFAFoQZIU-PrsAPlfIXQQMdXJjy9mkOmamoLk/export?format=csv&range=A1:ZZZ&gid=";

        private static Dictionary<CSV, string> sheetURLs = new Dictionary<CSV, string>
        {
            { CSV.Localization, "0" },
            { CSV.Tutorial, "1183838644" },
            { CSV.UpgradeSetting, "1361560521" },
            { CSV.Stage1_FacilityInfo, "1212374814" },
            { CSV.Stage1_TriggerInfo, "2058327413" },
            { CSV.Stage1_Mission, "591961179" },
        };


        // 저장할 파일 경로
        readonly string filePath = Path.Combine(Application.streamingAssetsPath, "StageData/");

        public async void SheetReset()
        {
            List<Task> downloadTasks = new List<Task>();

            foreach (var sheet in sheetURLs)
            {
                downloadTasks.Add(DownloadAndSaveCSV(sheet.Key, URL + sheet.Value));
            }

            // 모든 다운로드 작업이 완료될 때까지 기다립니다.
            await Task.WhenAll(downloadTasks);

            Debug.Log("<color=lime>데이터 시트 갱신 완료</color>");
        }
        //요청다수로 딜레이 추가
        private async Task DownloadAndSaveCSV(CSV key, string URL)
        {
            int maxRetry = 3;
            int tryCount = 0;

            while (tryCount < maxRetry)
            {
                using (UnityWebRequest www = UnityWebRequest.Get(URL))
                {
                    var operation = www.SendWebRequest();
                    while (!operation.isDone)
                        await Task.Yield();

                    // 에러 처리
                    if (www.result == UnityWebRequest.Result.ConnectionError || www.result == UnityWebRequest.Result.ProtocolError)
                    {
                        if ((int)www.responseCode == 429)
                        {
                            string retryAfter = www.GetResponseHeader("Retry-After");
                            float waitTime = 5f;

                            if (!string.IsNullOrEmpty(retryAfter) && float.TryParse(retryAfter, out float parsed))
                                waitTime = parsed;

                            Debug.LogWarning($"[{key}] 429 Too Many Requests - {waitTime}초 후 재시도 ({tryCount + 1}/{maxRetry})");
                            await Task.Delay(TimeSpan.FromSeconds(waitTime));
                            tryCount++;
                            continue;
                        }
                        else
                        {
                            Debug.LogError($"[{key}] 오류: {www.error}");
                            break;
                        }
                    }

                    // 성공 시 처리
                    string data = www.downloadHandler.text + "\r\n";
                    string file = filePath + key.ToString() + Utill_String.Extension.Csv;

                    if (File.Exists(file))
                    {
                        string beforedata = File.ReadAllText(file);
                        if (beforedata == data)
                        {
                            Debug.Log($"<color=#FF6666>[{key}] - 데이터가 동일합니다. 패스</color>");
                        }
                        else
                        {
                            Debug.Log($"<color=cyan>[{key}] - 다운로드 완료 (변경됨)</color>");
                            File.WriteAllText(file, data);
                        }
                    }
                    else
                    {
                        Debug.Log($"<color=cyan>[{key}] - 다운로드 완료 (신규)</color>");
                        File.WriteAllText(file, data);
                    }

                    break; // 성공했으면 while 종료
                }
            }

            if (tryCount >= maxRetry)
            {
                Debug.LogError($"[{key}] 3회 재시도 실패 - 다운로드 중단");
            }
        }
    }
}

#endif