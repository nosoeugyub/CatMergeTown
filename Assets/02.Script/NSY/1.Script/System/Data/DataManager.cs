using DB;
using Newtonsoft.Json;
using System;
using System.IO;
using UnityEngine;

namespace DB
{
    /// <summary>
    /// 데이터의 로드/저장을 관리하는 클래스
    /// </summary>
    public class DataManager
    {
        // Singleton 적용 - Lazy Initialize로 요청 시점에 데이터를 로드하도록 설정
        private static readonly Lazy<DataManager> instance = new Lazy<DataManager>(() => new DataManager());
        public static DataManager Instance { get { return instance.Value; } }

        // CSV 데이터들을 저장하고 Save 파일을 불러와 데이터 클래스에 삽입합니다.
        private DataManager()
        {
            ParsingManager.ParsingSet();
            LoadSaveData();
        }

        // ====================================
        // User
        // ====================================
        private static SavedData<User> _userData;
        public static User User => _userData.Data;
        public static void SaveUser() => _userData?.Save();

        // ====================================
        // Tutorial
        // ====================================
        private static SavedData<Tutorial> _tutorialData;
        public static Tutorial Tutorial => _tutorialData.Data;
        public static void SaveTutorial() => _tutorialData?.Save();

        // ====================================
        // StageMission
        // ====================================
        private static SavedData<StageMission> _stageMissionData;
        public static StageMission StageMission => _stageMissionData.Data;
        public static void SaveStageMission() => _stageMissionData?.Save();

        public static void SaveAll()
        {
            _userData?.Save();
            _tutorialData?.Save();
            _stageMissionData?.Save();
        }

        //세이브 데이터 로드
        private void LoadSaveData()
        {
            SaveFolderCheck();

            // ====================================
            // User 데이터 로드
            // ====================================
            _userData = new SavedData<User>(
                DataCollection.User,
                onInitialize: (data) => DataInitializer.InitUserData(data),
                autoSave: true  // 수동 저장
            );

            // ====================================
            // Tutorial 데이터 로드
            // ====================================
            _tutorialData = new SavedData<Tutorial>(
                DataCollection.Tutorial,
                onInitialize: (data) => DataInitializer.InitTutorialData(data),
                autoSave: true  // 자동 저장 (튜토리얼은 바로바로 저장)
            );

            // ====================================
            // StageMission 데이터 로드
            // ====================================
            _stageMissionData = new SavedData<StageMission>(
                DataCollection.StageMission,
                onInitialize: (data) => DataInitializer.InitStageMissionData(data),
                autoSave: true
            );
            // 데이터가 준비되었음을 알림.
            SceneChanger.isDataReady = true;
        }

        /// <summary>
        /// 플랫폼 별 폴더가 있나 없나 체크
        /// </summary>
        public void SaveFolderCheck()
        {
            string saveFolderPath = FolderPath.GetSaveFolderPath();
            //폴더가 없으면 생성
            if (!Directory.Exists(saveFolderPath)) Directory.CreateDirectory(saveFolderPath);
        }

        // ===== DataManager 생성 없이 데이터만 로드 =====
        // data validation용도.
        public static T LoadDataOnly<T>(DataCollection collection) where T : DBClass, new()
        {
            string filename = $"{collection}_{Utill_String.ProjectSetting.SaveFolderSuffix}.{Utill_String.Extension.Json}";
            string saveFilePath = FolderPath.PathReturn(filename);

            if (!File.Exists(saveFilePath))
            {
                Debug.Log($"<color=#ff8855>No {typeof(T).Name} file found</color>");
                return new T();
            }

            try
            {
                string fileContent = File.ReadAllText(saveFilePath);

#if !UNITY_EDITOR
                byte[] bytes = Convert.FromBase64String(fileContent);
                fileContent = System.Text.Encoding.UTF8.GetString(bytes);
#endif
                var data = JsonConvert.DeserializeObject<T>(fileContent);
                Debug.Log($"<color=#55ff88>Loaded {typeof(T).Name} (validation mode)</color>");
                return data ?? new T();
            }
            catch (Exception e)
            {
                Debug.LogError($"<color=#ff0000>Failed to load {typeof(T).Name}: {e.Message}</color>");
                return new T();
            }
        }
    }
}
