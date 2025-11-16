using System.IO;
using UnityEngine;

/// <summary>
/// 플랫폼별로 알맞은 세이브/리소스 파일 경로를 반환하는 유틸리티 클래스.
/// - 세이브 데이터, 설정 파일 등의 위치를 안전하게 관리.
/// - Android / iOS / PC / Editor 환경별로 다른 경로를 자동 처리.
/// </summary>
public class FolderPath
{
    /// <summary>
    /// 저장 폴더(디렉토리)의 절대 경로를 반환.
    /// </summary>
    /// <remarks>
    /// - Android/iOS: Application.persistentDataPath를 기반으로 (읽기/쓰기 가능)
    /// - PC/Editor: StreamingAssetsPath 기반 (기본적으로 읽기 전용)
    /// </remarks>
    /// <returns>저장 폴더의 전체 경로</returns>
    public static string GetSaveFolderPath()
    {
        string folderPath = string.Empty;
        //플랫폼 별 경로
        switch (Application.platform)
        {
            case RuntimePlatform.Android:
                folderPath = Path.Combine(Application.persistentDataPath, Utill_String.ProjectSetting.SaveFolderSuffix);
                break;

            case RuntimePlatform.IPhonePlayer:
            case RuntimePlatform.OSXEditor:
            case RuntimePlatform.OSXPlayer:
                folderPath = Path.Combine(Application.persistentDataPath, $"{Utill_String.ProjectSetting.SaveFolderPrefix}_{Utill_String.ProjectSetting.SaveFolderSuffix}");
                break;

            default:
                folderPath = Path.Combine(Application.streamingAssetsPath, Utill_String.ProjectSetting.SaveFolderSuffix);
                break;
        }

        return folderPath;
    }

    /// <summary>
    /// 전달받은 파일명(path)에 대해 플랫폼에 맞는 전체 파일 경로를 반환.
    /// </summary>
    /// <param name="path">파일명 또는 하위 경로 (예: "SaveData.json")</param>
    /// <returns>플랫폼별 전체 파일 경로</returns>
    public static string PathReturn(string path)
    {
        switch (Application.platform)
        {
            case RuntimePlatform.Android:
                return System.IO.Path.Combine(Application.persistentDataPath, Utill_String.ProjectSetting.SaveFolderSuffix, path);

            case RuntimePlatform.IPhonePlayer:
            case RuntimePlatform.OSXEditor:
            case RuntimePlatform.OSXPlayer:
                return System.IO.Path.Combine(Application.persistentDataPath, $"{Utill_String.ProjectSetting.SaveFolderPrefix}_{Utill_String.ProjectSetting.SaveFolderSuffix}", path);

            default:
                return System.IO.Path.Combine(Application.streamingAssetsPath, Utill_String.ProjectSetting.SaveFolderSuffix, path);
        }
    }
}
