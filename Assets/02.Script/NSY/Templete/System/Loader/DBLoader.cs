using DB;
using UnityEngine;
using UnityEngine.Android;

public class DBLoader : MonoBehaviour
{
    private void Awake()
    {
        // target frame rate 60으로 설정
        Application.targetFrameRate = 60;

        // DB 저장에 필요한 권한 요청(필요시)
        RequestPermissionForDB();

        // DataManager 인스턴스 호출 -> Lazy Initialize로 GameInfo 설정 및 데이터 로드
        _ = DataManager.Instance;

        // 기본 언어 설정
        LanguageManager.SetAppLanguage();
    }

    /// <summary>
    /// 게임 진행 파일 저장에 필요한 권한(읽기/쓰기) 요청 메서드
    /// </summary>
    private void RequestPermissionForDB()
    {
        if (!Permission.HasUserAuthorizedPermission(Permission.ExternalStorageRead))
        {
            Permission.RequestUserPermission(Permission.ExternalStorageRead);
        }
        if (!Permission.HasUserAuthorizedPermission(Permission.ExternalStorageWrite))
        {
            Permission.RequestUserPermission(Permission.ExternalStorageWrite);
        }
    }
}