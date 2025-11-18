//using ALBUSDEV;
//using UnityEditor;
//using UnityEditor.SceneManagement;
//using UnityEngine;
//using UnityEngine.SceneManagement;
//// UpgradeData 클래스가 네임스페이스 안에 있다면 using을 추가하세요. (예: using DB;)

//#if UNITY_EDITOR
//public class AlbusEasyEditor : EditorWindow
//{
//    #region Play Scene Setter

//    private static SceneAsset sceneAsset;
//    const string STR_SCENE_PATH = "StartPlayScenePath";
//    private static string path;

//    private static SceneAsset StartScene
//    {
//        set
//        {
//            sceneAsset = value;
//        }
//        get
//        {
//            if (sceneAsset == null)
//            {
//                if (EditorBuildSettings.scenes != null && EditorBuildSettings.scenes.Length > 0)
//                {
//                    path = EditorBuildSettings.scenes[0].path;
//                }
//                else
//                {
//                    // 기본 경로 (필요시 수정)
//                    path = "Assets/Supercent/Core/Loader.unity";
//                }
//                sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
//            }
//            return sceneAsset;
//        }
//    }

//    #endregion

//    #region Ads Mode

//    private static bool TESTMODE = false;

//    private const string testModeTxt = "Test Ads Mode";
//    private const string realModeTxt = "Real Ads Mode";

//    private string labelTxt = string.Empty;

//    private string triggername;
//    #endregion

//    [InitializeOnLoadMethod]
//    private static void Init()
//    {
//        // 빌드 세팅에 씬이 하나도 없는 경우를 대비한 방어 코드
//        string defaultPath = (EditorBuildSettings.scenes != null && EditorBuildSettings.scenes.Length > 0)
//                            ? EditorBuildSettings.scenes[0].path
//                            : "Assets/Supercent/Core/Loader.unity";

//        path = EditorPrefs.GetString(STR_SCENE_PATH, defaultPath);
//        sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
//        EditorSceneManager.playModeStartScene = sceneAsset;

//        if (EditorPrefs.HasKey("ADS_TEST_MODE"))
//        {
//            TESTMODE = EditorPrefs.GetBool("ADS_TEST_MODE");
//        }
//        else
//        {
//            TESTMODE = true;
//            EditorPrefs.SetBool("ADS_TEST_MODE", true);
//        }
//    }

//    [MenuItem("Window/Albus/EasyEditor")]
//    public static void ShowWindow()
//    {
//        AlbusEasyEditor window = (AlbusEasyEditor)GetWindow(typeof(AlbusEasyEditor));
//        // 최소, 최대 크기 지정
//        window.minSize = new Vector2(340.0f, 100.0f);
//    }

//    private void OnEnable()
//    {
//        titleContent.text = nameof(AlbusEasyEditor);
//        Init();
//    }

//    private void OnDisable()
//    {
//        EditorPrefs.SetString(STR_SCENE_PATH, path);
//    }

//    private void OnGUI()
//    {
//        #region Play Scene Setter

//        EditorGUILayout.BeginVertical();
//        EditorGUILayout.BeginHorizontal();
//        EditorGUILayout.LabelField("Start Scene when Play : ", EditorStyles.boldLabel, GUILayout.Width(135f));
//        if (GUILayout.Button("Set Current Scene as Start Scene"))
//        {
//            Scene activeScene = EditorSceneManager.GetActiveScene();
//            path = activeScene.path;
//            StartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
//            EditorSceneManager.playModeStartScene = StartScene;
//        }
//        EditorGUILayout.EndHorizontal();
//        EditorGUI.BeginChangeCheck();
//        StartScene = EditorGUILayout.ObjectField(StartScene, typeof(SceneAsset), false) as SceneAsset;
//        if (EditorGUI.EndChangeCheck())
//        {
//            EditorSceneManager.playModeStartScene = StartScene;
//            path = AssetDatabase.GetAssetOrScenePath(StartScene);
//        }
//        EditorGUILayout.EndVertical();
//        #endregion

//        #region Ads Mode
//        // (주석 처리된 기존 코드)
//        #endregion

//        GUILayout.Space(20.0f);

//        EditorGUILayout.BeginVertical();
//        EditorGUILayout.BeginHorizontal();
//        GUILayout.Label("로컬 데이터 초기화", EditorStyles.boldLabel);
//        if (GUILayout.Button("초기화"))
//        {
//            if (EditorApplication.isPlaying)
//            {
//                Debug.LogError("플레이모드에서는 초기화 불가능!");
//            }
//            else
//            {
//                // 1. 기존 로컬 데이터(PlayerPrefs, 파일) 삭제
//                LocalDatabase.DeleteAllData();
//                Debug.Log("로컬 게임데이터 초기화! (PlayerPrefs, Files)");

//                // 2. 요청하신 SO 데이터 초기화 실행
//                ResetUpgradeSOData();
//            }
//        }
//        EditorGUILayout.EndHorizontal();
//        EditorGUILayout.EndVertical();

//        GUILayout.Space(20.0f);

//        EditorGUILayout.BeginVertical();
//        EditorGUILayout.BeginHorizontal();
//        GUILayout.Label("데이터 시트 갱신", EditorStyles.boldLabel);
//        if (GUILayout.Button("갱신"))
//        {
//            if (EditorApplication.isPlaying)
//            {
//                Debug.LogError("플레이모드에서는 갱신 불가능!");
//            }
//            else
//            {
//                GoogleSheet googleSheet = new GoogleSheet();
//                googleSheet.SheetReset();
//            }
//        }
//        EditorGUILayout.EndHorizontal();
//        EditorGUILayout.EndVertical();
//    }

//    /// <summary>
//    /// 'UpgradeData' ScriptableObject를 찾아 레벨을 1로 초기화합니다.
//    /// </summary>
//    private static void ResetUpgradeSOData()
//    {
//        // "UpgradeData" 타입의 에셋 GUID를 모두 찾습니다.
//        string[] guids = AssetDatabase.FindAssets("t:UpgradeData");

//        if (guids.Length == 0)
//        {
//            Debug.LogWarning("'t:UpgradeData' 타입의 ScriptableObject 에셋을 찾을 수 없습니다. 클래스 이름을 확인하세요.");
//            return;
//        }

//        bool dataWasReset = false;

//        foreach (string guid in guids)
//        {
//            string path = AssetDatabase.GUIDToAssetPath(guid);

//            // 요청하신 대로 "SO" 폴더 경로에 포함된 에셋인지 확인합니다.
//            // (대소문자 구분 없이 "/so/" 또는 "/SO/" 등을 모두 포함)
//            if (path.Contains("/08,SO/"))
//            {
//                // 에셋을 로드합니다.
//                UpgradeData upgradeData = AssetDatabase.LoadAssetAtPath<UpgradeData>(path);

//                if (upgradeData != null)
//                {
//                    Debug.Log($"[SO 초기화] 에셋 발견: {path}. 레벨을 1로 초기화합니다.");

//                    // --- 수정된 부분 ---
//                    // UpgradeList에 있는 모든 항목의 레벨을 1로 설정하고,
//                    // init()을 호출하여 Level 1 기준의 CurrentValue와 Cost를 다시 계산합니다.
//                    foreach (var item in upgradeData.UpgradeList)
//                    {
//                        item.Level = 1;     // 레벨을 1로 설정
//                        item.init();        // Level 1 기준으로 스탯(CurrentValue, Cost) 재계산
//                    }
//                    // -------------------

//                    // 변경사항을 에디터에 알림 (저장을 위해)
//                    EditorUtility.SetDirty(upgradeData);
//                    dataWasReset = true;
//                }
//            }
//        }

//        if (!dataWasReset && guids.Length > 0)
//        {
//            Debug.LogWarning("프로젝트에서 'UpgradeData' 에셋은 찾았으나, 'SO' 폴더 내에서는 찾지 못했습니다. 경로를 확인해주세요.");
//        }

//        if (dataWasReset)
//        {
//            // 변경된 SO 에셋을 디스크에 저장
//            AssetDatabase.SaveAssets();
//            AssetDatabase.Refresh();
//            Debug.Log("[SO 초기화] 'UpgradeData' SO 파일의 레벨이 1로 초기화되고 저장되었습니다.");
//        }
//    }
//}
//#endif