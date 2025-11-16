using CSVParse;
using System;
using System.Globalization;
using System.IO;
using UnityEngine;

// 참조할 데이터시트의 CSV들. Util_enum으로 옮긺 여부를 고려해야함
public enum CSV
{
    Localization,
    Tutorial,
    UpgradeSetting,
    Stage1_FacilityInfo,
    Stage1_TriggerInfo,
    Stage1_Mission,
}

public static class ParsingManager
{
    /// <summary>
    /// CSV 데이터를 Database에 담아 GameInfo의 collection-에 저장하는 메서드
    /// </summary>
    public static void ParsingSet()
    {
        // 특정 문화권 나라에서 ,가 -로 통한다는 얘기가 있었음.
        // 해당 문화권에 대응되는 코드임
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

        // CSV 데이터를 파싱하여 GameInfo로 넘기기.
        // 넘겨진 데이터는 GameInfo의 각종 데이터 인스턴스에 저장됨.
        foreach (CSV enumValue in Enum.GetValues(typeof(CSV)))
        {
            GameInfo.SetSetting(LoadData(enumValue), enumValue);
        }
    }

    /// <summary>
    /// 전달받은 CSV의 파일을 찾아 DataBase로 로드하는 메서드
    /// </summary>
    /// <param name="key">CSV enum값, 파일명</param>
    /// <returns>csv 데이터가 담긴 Database 인스턴스</returns>
    static DataBase LoadData(CSV key)
    {
        string filename = $"{key}{Utill_String.Extension.Csv}";
        // Debug.Log(filename);
        string filePath = Path.Combine(Application.streamingAssetsPath, Utill_String.ProjectSetting.StageFolderSuffix, filename);

        //DebugX.Log(key + "의 경로:" + filePath);

#if UNITY_ANDROID && !UNITY_EDITOR
    // 안드로이드에서는 WWW를 사용하여 파일에 접근
    WWW www = new WWW(filePath);
    while (!www.isDone) { }

    CSVParse.DataBase dataBase = new CSVParse.DataBase();
    dataBase.Load(www.text);
#else
        // 기타 플랫폼에서는 직접 파일을 읽어옴
        CSVParse.DataBase dataBase = new CSVParse.DataBase();
    
        string data = File.ReadAllText(filePath);
        dataBase.Load(data);
#endif

        return dataBase;
    }
}
