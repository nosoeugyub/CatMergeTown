using Newtonsoft.Json;
using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 제네릭 세이브 데이터 관리 클래스.
/// - JSON 기반으로 세이브/로드를 처리함.
/// - 데이터 변경 시 자동 저장(autoSave) 가능.
/// - 데이터 타입 T는 반드시 DBClass를 상속하고 기본 생성자(new())를 가져야 함.
/// </summary>
public class SavedData<T> where T : DBClass, new()
{
    // 실제 저장될 데이터 인스턴스
    private T data;

    // 어떤 데이터 그룹(카테고리)에 속하는지 (예: User, Tutorial 등)
    private readonly DataCollection collection;

    // 데이터 최초 생성 시 초기값 세팅용 콜백
    private readonly Action<T> onInitialize;

    // 값이 변경될 때마다 자동 저장할지 여부
    private readonly bool autoSave;

    // 데이터가 변경되었는지 추적 (true면 저장 필요)
    private bool isDirty = false;

    // 외부에서 데이터 접근용 프로퍼티
    public T Data => data;

    /// <summary>
    /// 생성자: 세이브 데이터를 로드하고 초기화함.
    /// </summary>
    /// <param name="collection">데이터 그룹 이름</param>
    /// <param name="onInitialize">데이터 최초 생성 시 실행할 초기화 콜백</param>
    /// <param name="autoSave">값이 변경될 때마다 자동 저장 여부</param>
    public SavedData(DataCollection collection, Action<T> onInitialize = null, bool autoSave = false)
    {
        this.collection = collection;
        this.onInitialize = onInitialize;
        this.autoSave = autoSave;

        // JSON 데이터 로드 후 적용
        var jsonData = LoadSaveData();
        Apply(jsonData);

        // OnValueChanged 구독 - 데이터 변경 시 자동 처리
        data.OnValueChanged += OnDataChanged;
    }

    /// <summary>
    /// 데이터가 변경되었을 때 호출되는 콜백.
    /// </summary>
    private void OnDataChanged()
    {
        isDirty = true;

        if (autoSave)
        {
            Save();
        }
    }

    /// <summary>
    /// 세이브 파일이 존재하지 않을 경우 새 데이터 생성.
    /// </summary>
    protected virtual void Initialize()
    {
        Debug.Log($"<color=#ff8855>No {typeof(T).Name} Data - Creating new</color>");
        data = new T();
        // 초기화 콜백 실행 (초기값 세팅용), 보통 DataInitializer에 연계되는 메서드가 실행
        onInitialize?.Invoke(data);
        // 데이터가 새로 만들어졌으므로 저장 필요 플래그 설정
        isDirty = true;
    }

    /// <summary>
    /// 저장된 JSON 파일을 로드하는 메서드.
    /// </summary>
    /// <returns>읽은 JSON 문자열 (없으면 null)</returns>
    private string LoadSaveData()
    {
        // 저장 파일명 구성 (예: User_SaveData.json)
        string filename = $"{collection}_{Utill_String.ProjectSetting.SaveFolderSuffix}{Utill_String.Extension.Json}";
        string saveFilePath = FolderPath.PathReturn(filename);

        // 파일이 없으면 null 반환
        if (!File.Exists(saveFilePath))
        {
            return null;
        }

        try
        {
            // 파일 내용 전체 읽기
            string fileContent = File.ReadAllText(saveFilePath);

#if !UNITY_EDITOR
                byte[] bytes = Convert.FromBase64String(fileContent);
                fileContent = System.Text.Encoding.UTF8.GetString(bytes);
#endif
            return fileContent;
        }
        catch (Exception e)
        {
            Debug.LogError($"<color=#ff0000>Failed to load {typeof(T).Name}: {e.Message}</color>");
            return null;
        }
    }

    /// <summary>
    /// 로드된 JSON 데이터를 실제 객체(T)로 변환하여 적용.
    /// </summary>
    /// <param name="jsonData">JSON 문자열</param>
    protected virtual void Apply(string jsonData)
    {
        if (string.IsNullOrEmpty(jsonData))
        {
            // 저장된 데이터가 없으면 새로 생성
            Initialize();
            Save();
        }
        else
        {
            try
            {
                Debug.Log($"<color=#55ff88>Load {typeof(T).Name} Data</color>");
                data = JsonConvert.DeserializeObject<T>(jsonData);
                
                if (data == null)
                {
                    // 역직렬화 결과가 null이면 새로 생성
                    Debug.LogWarning($"<color=#ffaa00>Deserialization returned null for {typeof(T).Name}</color>");
                    Initialize();
                    Save();
                }
                else
                {
                    // 정상적으로 로드됨
                    isDirty = false;
                }
            }
            catch (Exception e)
            {
                // JSON 파싱 실패 시 새로 생성
                Debug.LogError($"<color=#ff0000>Failed to deserialize {typeof(T).Name}: {e.Message}</color>");
                Initialize();
                Save();
            }
        }
    }

    /// <summary>
    /// 현재 데이터를 JSON으로 저장하는 메서드.
    /// </summary>
    /// <param name="force">변경 여부와 상관없이 강제 저장할지 여부</param>
    public void Save(bool force = false)
    {
        //Debug.Log($":::: {collection.ToString()} Save 호출됨");

        // 데이터가 변경되지 않았고 강제 저장이 아니라면 패스
        if (!force && !isDirty)
        {
            return;
        }

        try
        {
            // 객체를 JSON 문자열로 직렬화
            string jsonData = Newtonsoft.Json.JsonConvert.SerializeObject(data);

            // 실제 저장소(LocalDatabase)에 기록
            LocalDatabase.SetData(collection.ToString(), jsonData);

            // 저장 완료 후 변경 플래그 초기화
            isDirty = false;
            Debug.Log($"<color=#55ff88>Saved {typeof(T).Name}</color>");
        }
        catch (Exception e)
        {
            Debug.LogError($"<color=#ff0000>Failed to save {typeof(T).Name}: {e.Message}</color>");
        }
    }

    /// <summary>
    /// 세이브 파일을 다시 불러와 현재 데이터에 적용.
    /// </summary>
    public void Reload()
    {
        var jsonData = LoadSaveData();
        Apply(jsonData);
    }

    public void SetData(T Data)
    {
        data = Data;
    }
}