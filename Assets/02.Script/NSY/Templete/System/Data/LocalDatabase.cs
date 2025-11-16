using DB;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>
/// 로컬(기기 내부)에 데이터를 저장하고 불러오는 유틸리티 클래스.
/// 내부적으로 Unity의 PlayerPrefs 또는 파일 입출력을 사용.
/// </summary>
public static class LocalDatabase
{
    #region GetData
    public static bool TryGetData(string key, out string data)
    {
        data = default;
        if (!PlayerPrefs.HasKey(key)) { return false; }
        data = PlayerPrefs.GetString(key);
        return true;
    }

    public static bool TryGetData(string key, out int data)
    {
        data = default;
        if (!PlayerPrefs.HasKey(key)) { return false; }
        data = PlayerPrefs.GetInt(key);
        return true;
    }

    public static bool TryGetData(string key, out float data)
    {
        data = default;
        if (!PlayerPrefs.HasKey(key)) { return false; }
        data = PlayerPrefs.GetFloat(key);
        return true;
    }

    #endregion

    #region SetData
    public static void SetData(string key, string data)
    {
        string savekey = $"{key}_{Utill_String.ProjectSetting.SaveFolderSuffix}{Utill_String.Extension.Json}";
        string saveFilePath = FolderPath.PathReturn(savekey);

        // 문자열을 Base64로 인코딩
#if !UNITY_EDITOR
        data = System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(data));
#endif

        // Base64로 인코딩된 문자열을 파일에 저장
        System.IO.File.WriteAllText(saveFilePath, data);

    }

    public static void SetData(DataCollection collection, DBClass data, bool starpointanimstart)
    {
        if (starpointanimstart)
        {
            data.OnValueChanged?.Invoke();
        }

        //키
        string key = $"{collection}_{Utill_String.ProjectSetting.SaveFolderSuffix}{Utill_String.Extension.Json}";
        string saveFilePath = FolderPath.PathReturn(key);
        string jsonData = JsonConvert.SerializeObject(data);

        //에디터가 아니면 부호화
#if !UNITY_EDITOR
        jsonData = System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(jsonData));
#endif


        System.IO.File.WriteAllText(saveFilePath, jsonData);
    }

    public static void SetData(string key, DBClass data)
    {

        string jsonData = JsonConvert.SerializeObject(data);
        PlayerPrefs.SetString(key, jsonData);

    }

    #endregion

    /// <summary>
    /// 모든 데이터 삭제
    /// </summary>
    public static void DeleteAllData()
    {
        PlayerPrefs.DeleteAll();

        string folderPath = FolderPath.GetSaveFolderPath();

        //폴더가 존재하면 폴더 안에 있는거 다 삭제
        if (System.IO.Directory.Exists(folderPath))
        {
            string[] files = System.IO.Directory.GetFiles(folderPath);

            foreach (string filePath in files)
            {
                System.IO.File.Delete(filePath);
            }
        }
    }


}