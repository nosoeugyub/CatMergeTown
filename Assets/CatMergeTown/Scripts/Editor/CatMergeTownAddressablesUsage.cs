using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.AssetLoading;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 아이콘·사운드·배경을 Addressables 로 불러오는 쪽의 에디터 도우미 (T-054).
    /// - 플레이 전(에디터·EditMode 테스트)에는 AssetDatabase 로 바로 채운 에셋 저장소를 공용 저장소로 쓴다 (빌드 없이 같은 주소·라벨).
    /// - 플레이 시작·끝에 공용 저장소를 비운다 (플레이 중에는 실제 Addressables 로 불러온다).
    /// - 씬을 저장할 때 Image·AudioSource 에 남은 "런타임에 불러오는 에셋" 직접 참조를 지운다 (화면이 실행 중에 다시 채운다).
    /// - 메뉴 CatMergeTown/Addressables/Check Direct References: 씬·프리팹·데이터 에셋이 런타임 불러오기 그룹의 에셋을 직접 참조하는지 검사.
    /// 런타임 불러오기 그룹 = 아이콘(CMT_ItemsGenerators)·사운드(CMT_Sound)·마을 배경(CMT_Village_*).
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownAddressablesUsage
    {
        public const string LogPrefix = "[CatMergeTown Addressables]";

        /// <summary>직접 참조를 검사하는 폴더 (씬·프리팹·데이터 에셋). = <see cref="CatMergeTownAddressablesSetup.ReferenceRoots"/></summary>
        public static string[] ReferenceRoots => CatMergeTownAddressablesSetup.ReferenceRoots;

        static CatMergeTownAddressablesUsage()
        {
            AddressableAssetStore.EditorFactory = CreateEditorStore;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorSceneManager.sceneSaving += OnSceneSaving;
        }

        // ───────── 에디터용 저장소 ─────────

        /// <summary>AssetDatabase 로 기본 라벨을 바로 채운 저장소 (미리 불러오기 끝난 상태).</summary>
        public static AddressableAssetStore CreateEditorStore()
        {
            var store = new AddressableAssetStore(new EditorAssetLoader());
            store.Preload(AssetLabels.Default).WaitForCompletion();
            return store;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            // 플레이 중 저장소는 Addressables 가 살아 있을 때(플레이 끝나기 직전) 놓는다
            if (change == PlayModeStateChange.ExitingPlayMode)
                AddressableAssetStore.ResetShared();
            // 에디터용 저장소는 놓을 것이 없다 → 참조만 비운다 (플레이 중에는 Addressables 로 새로 만든다)
            else if (change == PlayModeStateChange.ExitingEditMode || change == PlayModeStateChange.EnteredEditMode)
                AddressableAssetStore.Shared = null;
        }

        /// <summary>
        /// Addressables 설정의 라벨로 항목을 찾아 AssetDatabase 로 불러온다 (빌드·재생 모드 스크립트와 상관없이 즉시 끝난다).
        /// 키 = 항목 주소.
        /// </summary>
        public sealed class EditorAssetLoader : IAssetLoader
        {
            public IAssetLoadHandle LoadByLabel(string label, Type assetType)
            {
                var results = new List<KeyValuePair<string, Object>>();
                string error = null;
                var settings = AddressableAssetSettingsDefaultObject.Settings;
                if (settings == null)
                {
                    error = "Addressables 설정이 없다 (CatMergeTown/Addressables/Setup Groups)";
                }
                else
                {
                    foreach (var e in AllEntries(settings))
                    {
                        if (e.labels == null || !e.labels.Contains(label)) continue;
                        var asset = AssetDatabase.LoadAssetAtPath(e.AssetPath, assetType ?? typeof(Object));
                        if (asset != null) results.Add(new KeyValuePair<string, Object>(e.address, asset));
                    }
                }
                return new DoneHandle(results, error);
            }

            private sealed class DoneHandle : IAssetLoadHandle
            {
                private readonly List<KeyValuePair<string, Object>> _results;

                public DoneHandle(List<KeyValuePair<string, Object>> results, string error)
                {
                    _results = results;
                    Error = error;
                }

                public bool IsDone => true;
                public float PercentComplete => 1f;
                public string Error { get; }
                public IReadOnlyList<KeyValuePair<string, Object>> Results => _results;
                public void WaitForCompletion() { }
                public void Release() => _results.Clear();
            }
        }

        // ───────── 런타임 불러오기 그룹 ─────────

        /// <summary>런타임에 Addressables 로 불러오는 그룹인가 (아이콘·사운드·마을 배경).</summary>
        public static bool IsRuntimeLoadedGroup(string groupName) => CatMergeTownAddressablesSetup.IsRuntimeLoadedGroup(groupName);

        public static IEnumerable<AddressableAssetEntry> AllEntries(AddressableAssetSettings settings)
        {
            if (settings == null) yield break;
            foreach (var g in settings.groups)
            {
                if (g == null) continue;
                foreach (var e in g.entries)
                    if (e != null) yield return e;
            }
        }

        /// <summary>런타임 불러오기 그룹에 든 에셋 경로 전부.</summary>
        public static HashSet<string> RuntimeLoadedPaths()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            return new HashSet<string>(AllEntries(settings)
                .Where(e => e.parentGroup != null && IsRuntimeLoadedGroup(e.parentGroup.Name))
                .Select(e => e.AssetPath), StringComparer.Ordinal);
        }

        public static bool IsRuntimeLoaded(Object asset)
        {
            if (asset == null) return false;
            var path = AssetDatabase.GetAssetPath(asset);
            return !string.IsNullOrEmpty(path) && RuntimeLoadedPaths().Contains(path);
        }

        // ───────── 직접 참조 검사 ─────────

        /// <summary>Addressables 에 등록된 에셋 경로 전부 (모든 그룹).</summary>
        public static HashSet<string> AddressablePaths()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            return new HashSet<string>(AllEntries(settings).Select(e => e.AssetPath).Where(p => !string.IsNullOrEmpty(p)),
                StringComparer.Ordinal);
        }

        /// <summary>(참조하는 에셋, 참조된 런타임 불러오기 그룹 에셋) 목록. 비어 있어야 한다.</summary>
        public static List<(string owner, string asset)> FindDirectReferences() => FindDirectReferences(RuntimeLoadedPaths());

        /// <summary>
        /// (참조하는 에셋, 참조된 Addressables 에셋) 목록 — 모든 그룹 대상. 비어 있어야 한다 (완료 기준 3).
        /// 참조하는 쪽 = 씬·프리팹·데이터·Resources 폴더 + 빌드 목록 씬 + 프로젝트 전체 Resources 폴더 에셋.
        /// </summary>
        public static List<(string owner, string asset)> FindDirectReferencesToAnyGroup() => FindDirectReferences(AddressablePaths());

        private static List<(string owner, string asset)> FindDirectReferences(HashSet<string> targets)
        {
            var hits = new List<(string, string)>();
            if (targets.Count == 0) return hits;
            foreach (var owner in CatMergeTownAddressablesSetup.ReferenceOwners())
            {
                if (targets.Contains(owner)) continue;
                foreach (var dep in AssetDatabase.GetDependencies(owner, true))
                    if (dep != owner && targets.Contains(dep))
                        hits.Add((owner, dep));
            }
            return hits;
        }

        [MenuItem("CatMergeTown/Addressables/Check Direct References")]
        public static void CheckMenu()
        {
            if (!CatMergeTownAddressablesSetup.IsUpToDate()) CatMergeTownAddressablesSetup.Apply();
            var hits = FindDirectReferencesToAnyGroup();
            if (hits.Count == 0)
                Debug.Log($"{LogPrefix} 씬·프리팹·데이터 에셋이 Addressables 그룹 에셋을 직접 참조하지 않는다 (0건)");
            else
                Debug.LogError($"{LogPrefix} 직접 참조 {hits.Count}건 (번들과 중복 포함됨):\n" +
                               string.Join("\n", hits.Select(h => $"{h.owner} → {h.asset}")));
        }

        // ───────── 씬 저장 시 정리 ─────────

        private static void OnSceneSaving(Scene scene, string path)
        {
            try
            {
                int n = StripRuntimeLoadedReferences(scene);
                if (n > 0) Debug.Log($"{LogPrefix} {path}: 런타임에 불러오는 그림·소리 직접 참조 {n}건을 지우고 저장한다");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{LogPrefix} 씬 저장 전 정리 실패: {e.Message}");
            }
        }

        /// <summary>씬의 Image.sprite·AudioSource.clip 중 런타임 불러오기 그룹 에셋을 비운다. 지운 개수를 돌려준다.</summary>
        public static int StripRuntimeLoadedReferences(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return 0;
            return StripRuntimeLoadedReferences(scene.GetRootGameObjects());
        }

        /// <summary>roots 아래 Image.sprite·AudioSource.clip 중 런타임 불러오기 그룹 에셋을 비운다.</summary>
        public static int StripRuntimeLoadedReferences(IEnumerable<GameObject> roots)
        {
            var runtime = RuntimeLoadedPaths();
            if (runtime.Count == 0 || roots == null) return 0;
            int n = 0;
            foreach (var root in roots)
            {
                if (root == null) continue;
                foreach (var img in root.GetComponentsInChildren<Image>(true))
                    if (img.sprite != null && runtime.Contains(AssetDatabase.GetAssetPath(img.sprite)))
                    {
                        img.sprite = null;
                        // BoardBackgroundView.Show enables this image again after the sprite loads.
                        var parent = img.transform.parent;
                        if (parent != null && parent.TryGetComponent<CatMergeTown.Hud.BoardBackgroundView>(out var boardBg)
                            && boardBg.Art == img)
                            img.enabled = false;
                        n++;
                    }
                foreach (var src in root.GetComponentsInChildren<AudioSource>(true))
                    if (src.clip != null && runtime.Contains(AssetDatabase.GetAssetPath(src.clip)))
                    {
                        src.clip = null;
                        n++;
                    }
            }
            return n;
        }
    }
}
