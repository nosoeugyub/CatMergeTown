using System.IO;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 주문 대사(T-024) 에셋과 씬 설정.
    /// - CatMergeTown/Data/Create or Relink Dialogue Assets : DialogueDataSource.asset 을 만들고
    ///   npcs.csv · order_dialogues.csv · Art/Characters 의 주민 스탠딩(Nxx_이름_기본/웃음.png)을 연결한다.
    /// - CatMergeTown/Data/Validate Dialogue : 대사 표를 orders.csv 와 대조한다.
    /// - CatMergeTown/Setup/Add Npc Dialogue To Main Scene : 메인 씬 SafeAreaRoot 아래에 NpcDialogueView 를 넣는다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownDialogueAssets
    {
        public const string SourcePath = CatMergeTownDataAssets.DataFolder + "/DialogueDataSource.asset";
        public const string NpcsPath = CatMergeTownDataAssets.TablesFolder + "/npcs.csv";
        public const string DialoguesPath = CatMergeTownDataAssets.TablesFolder + "/order_dialogues.csv";
        public const string CharactersFolder = CatMergeTownSceneBuilder.Root + "/Art/Characters";
        public const string PanelSpritePath = CatMergeTownSceneBuilder.Root + "/Art/UI/ui_panel.png";
        public const string ViewObjectName = "NpcDialogue";

        // 스탠딩 파일 이름 끝 (아트 작업 T-033·T-034 규칙: Nxx_이름_기본.png / Nxx_이름_웃음.png)
        private const string NormalSuffix = "기본";
        private const string SmileSuffix = "웃음";

        private const string AutoSessionKey = "CatMergeTown.DialogueAssetsChecked";

        static CatMergeTownDialogueAssets()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<DialogueDataSource>(SourcePath) == null) EnsureAssets();
            };
        }

        [MenuItem("CatMergeTown/Data/Create or Relink Dialogue Assets")]
        public static void EnsureAssetsFromMenu()
        {
            var source = EnsureAssets();
            Selection.activeObject = source;
            Debug.Log($"[CatMergeTown] 대사 에셋 준비 완료: {SourcePath} (스탠딩 {source.portraits.Count}명 연결)");
        }

        [MenuItem("CatMergeTown/Data/Validate Dialogue")]
        public static void ValidateFromMenu()
        {
            var source = EnsureAssets();
            var db = DialogueDatabase.Load(source);
            var game = GameDatabase.Load(CatMergeTownDataAssets.EnsureAssets());
            var issues = db.ValidateAgainst(game);
            issues.InsertRange(0, db.Issues);
            foreach (var i in issues)
            {
                if (i.Severity == IssueSeverity.Error) Debug.LogError(i.ToString());
                else Debug.LogWarning(i.ToString());
            }
            Debug.Log($"[CatMergeTown] 대사 검증 끝: 문제 {issues.Count}개 · 주민 {db.Npcs.Count} · 주문 대사 {db.Dialogues.Count}");
        }

        /// <summary>DialogueDataSource 가 없으면 만들고, 비어 있는 연결을 채운다. 스탠딩 목록은 매번 다시 찾는다.</summary>
        public static DialogueDataSource EnsureAssets()
        {
            CatMergeTownSceneBuilder.EnsureFolders();
            var source = AssetDatabase.LoadAssetAtPath<DialogueDataSource>(SourcePath);
            if (source == null)
            {
                source = ScriptableObject.CreateInstance<DialogueDataSource>();
                AssetDatabase.CreateAsset(source, SourcePath);
            }

            if (source.npcs == null) source.npcs = AssetDatabase.LoadAssetAtPath<TextAsset>(NpcsPath);
            if (source.orderDialogues == null) source.orderDialogues = AssetDatabase.LoadAssetAtPath<TextAsset>(DialoguesPath);
            RelinkPortraits(source);

            EditorUtility.SetDirty(source);
            AssetDatabase.SaveAssets();
            return source;
        }

        /// <summary>Art/Characters 에서 Nxx_*_기본 / Nxx_*_웃음 스프라이트를 찾아 연결한다 (PC01 등 주인공은 제외).</summary>
        public static void RelinkPortraits(DialogueDataSource source)
        {
            source.portraits.Clear();
            if (!AssetDatabase.IsValidFolder(CharactersFolder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { CharactersFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(path);
                var parts = file.Split('_');
                if (parts.Length < 2 || !parts[0].StartsWith("N")) continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) continue;

                string id = parts[0];
                var entry = source.portraits.Find(p => p.npcId == id);
                if (entry == null)
                {
                    entry = new NpcPortrait { npcId = id };
                    source.portraits.Add(entry);
                }
                string suffix = parts[parts.Length - 1];
                if (suffix == NormalSuffix) entry.normal = sprite;
                else if (suffix == SmileSuffix) entry.smile = sprite;
            }
            source.portraits.Sort((a, b) => string.CompareOrdinal(a.npcId, b.npcId));
        }

        [MenuItem("CatMergeTown/Setup/Add Npc Dialogue To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var view = AddToScene(scene, EnsureAssets());
            if (view == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = view.gameObject;
            Debug.Log($"[CatMergeTown] 주민 대사 UI 추가: {CatMergeTownSceneBuilder.ScenePath} / {ViewObjectName}");
        }

        /// <summary>씬의 SafeAreaRoot 아래(맨 위 그리기 순서)에 화면 전체 크기 대사 UI 를 만든다. 이미 있으면 설정만 맞춘다.</summary>
        public static NpcDialogueView AddToScene(Scene scene, DialogueDataSource source)
        {
            Transform root = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                var fitter = go.GetComponentInChildren<SafeAreaFitter>(true);
                if (fitter != null)
                {
                    root = fitter.transform;
                    break;
                }
            }
            if (root == null)
            {
                Debug.LogError("[CatMergeTown] SafeAreaRoot 가 없다. CatMergeTown/Setup/Create Folders + Main Scene 을 먼저 실행할 것");
                return null;
            }

            var existing = root.Find(ViewObjectName);
            var viewGo = existing != null ? existing.gameObject : new GameObject(ViewObjectName, typeof(RectTransform));
            viewGo.layer = root.gameObject.layer;
            var rt = (RectTransform)viewGo.transform;
            rt.SetParent(root, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();

            var view = viewGo.GetComponent<NpcDialogueView>();
            if (view == null) view = viewGo.AddComponent<NpcDialogueView>();
            view.DataSource = source;

            var so = new SerializedObject(view);
            var panelSprite = so.FindProperty("panelSprite");
            if (panelSprite.objectReferenceValue == null)
                panelSprite.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(view);
            return view;
        }
    }
}
