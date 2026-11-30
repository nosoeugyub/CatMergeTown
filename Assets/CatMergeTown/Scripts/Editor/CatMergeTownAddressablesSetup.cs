using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// Addressables 설정과 에셋 그룹 구성 (T-053).
    /// 메뉴: CatMergeTown/Addressables/Setup Groups — 설정 파일을 만들고 Art 폴더 에셋을 그룹·라벨로 등록한다.
    ///       CatMergeTown/Addressables/Build (New Build) — 그룹 설정 후 기본 빌드 스크립트로 새로 빌드한다.
    /// 주소 이름 규칙: 주소 = 파일 이름에서 확장자를 뺀 것 (= items.csv / generators.csv sprite 칸 키). 문서: Art/README_Addressables.md
    /// 에디터를 열 때 설정이 없거나 등록이 모자라면 한 번 자동으로 맞춘다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownAddressablesSetup
    {
        public const string SettingsFolder = CatMergeTownSceneBuilder.Root + "/AddressableAssetsData";
        public const string ArtRoot = CatMergeTownSceneBuilder.Root + "/Art";
        public const string GroupPrefix = "CMT_";

        public const string GroupCommonUI = GroupPrefix + "CommonUI";
        public const string GroupItems = GroupPrefix + "ItemsGenerators";
        public const string GroupCharacters = GroupPrefix + "Characters";
        public const string GroupSound = GroupPrefix + "Sound";
        public const string GroupOpening = GroupPrefix + "Opening";
        /// <summary>마을별 배경 그룹: CMT_Village_V01, CMT_Village_V02 ... (village_id 는 villages.csv 와 같다).</summary>
        public const string GroupVillagePrefix = GroupPrefix + "Village_";

        private const string AutoSessionKey = "CatMergeTown.AddressablesChecked";

        private static readonly string[] AssetExtensions = { ".png", ".wav", ".ogg", ".mp3" };

        /// <summary>등록 규칙 한 줄: Art 아래 폴더 + 파일 이름 패턴 → 그룹·라벨.</summary>
        public sealed class Rule
        {
            public string Folder;   // Art 아래 하위 폴더
            public Regex Pattern;   // 파일 이름(확장자 제외)
            public Func<Match, string> Group;
            public Func<Match, string[]> Labels;
        }

        private static Rule R(string folder, string pattern, string group, params string[] labels) => new Rule
        {
            Folder = folder,
            Pattern = new Regex(pattern),
            Group = _ => group,
            Labels = _ => labels,
        };

        private static string VillageId(string digits) => "V" + int.Parse(digits).ToString("00");

        /// <summary>규칙은 위에서부터 처음 맞는 것 하나만 쓴다.</summary>
        public static readonly Rule[] Rules =
        {
            // 공용 UI
            R("UI", "^ui_", GroupCommonUI, "ui"),
            R("Effects", "^fx_", GroupCommonUI, "ui", "fx"),
            R("Augments", "^aug_", GroupCommonUI, "ui", "augment", "augment_icon"),
            R("Augments", "^card_", GroupCommonUI, "ui", "augment", "augment_card"),
            R("Lobby", "^(lobby_|pin_)", GroupCommonUI, "ui", "lobby"),
            // 아이템·생산기
            R("Items", "^item_", GroupItems, "item"),
            R("Items", "^gen_", GroupItems, "generator"),
            // 캐릭터
            R("Characters", "^PC\\d+_", GroupCharacters, "character", "player"),
            R("Characters", "^N\\d+_", GroupCharacters, "character", "npc"),
            // 마을별 배경 (보드 배경·복구 장면)
            new Rule
            {
                Folder = "Backgrounds", Pattern = new Regex("^bg_board_village(\\d+)$"),
                Group = m => GroupVillagePrefix + VillageId(m.Groups[1].Value),
                Labels = m => new[] { "background", "board_bg", VillageId(m.Groups[1].Value) },
            },
            new Rule
            {
                Folder = "Restore", Pattern = new Regex("^ch(\\d+)_"),
                Group = m => GroupVillagePrefix + VillageId(m.Groups[1].Value),
                Labels = m => new[] { "background", "restore", VillageId(m.Groups[1].Value) },
            },
            // 사운드
            R("Audio", "^bgm_", GroupSound, "sound", "bgm"),
            R("Audio", "^sfx_", GroupSound, "sound", "sfx"),
            // 오프닝
            R("Opening", "^opening_", GroupOpening, "opening"),
        };

        /// <summary>등록할 에셋 1개 (경로·주소·그룹·라벨).</summary>
        public sealed class Plan
        {
            public string Path;
            public string Address;
            public string Group;
            public string[] Labels;
        }

        static CatMergeTownAddressablesSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                try
                {
                    if (!IsUpToDate()) Apply();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[CatMergeTown] Addressables 자동 설정 실패: " + e.Message);
                }
            };
        }

        /// <summary>Art 폴더를 훑어 규칙에 맞는 에셋의 등록 계획을 만든다. 규칙에 안 맞는 파일은 등록하지 않는다.</summary>
        public static List<Plan> BuildPlan()
        {
            var plans = new List<Plan>();
            foreach (var rule in Rules)
            {
                string folder = ArtRoot + "/" + rule.Folder;
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                foreach (var guid in AssetDatabase.FindAssets("", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (AssetDatabase.IsValidFolder(path)) continue;
                    // 하위 폴더는 보지 않는다
                    if (!string.Equals(System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/'), folder, StringComparison.Ordinal)) continue;
                    if (!AssetExtensions.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant())) continue;
                    string name = System.IO.Path.GetFileNameWithoutExtension(path);
                    if (plans.Any(p => p.Path == path)) continue; // 앞 규칙이 이미 가져감
                    var m = rule.Pattern.Match(name);
                    if (!m.Success) continue;
                    plans.Add(new Plan { Path = path, Address = name, Group = rule.Group(m), Labels = rule.Labels(m) });
                }
            }
            return plans;
        }

        public static AddressableAssetSettings GetOrCreateSettings()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings != null) return settings;

            string assetPath = SettingsFolder + "/" + AddressableAssetSettingsDefaultObject.kDefaultConfigAssetName + ".asset";
            settings = AssetDatabase.LoadAssetAtPath<AddressableAssetSettings>(assetPath);
            if (settings == null)
                settings = AddressableAssetSettings.Create(SettingsFolder, AddressableAssetSettingsDefaultObject.kDefaultConfigAssetName, true, true);
            AddressableAssetSettingsDefaultObject.Settings = settings;
            return settings;
        }

        private static AddressableAssetGroup GetOrCreateGroup(AddressableAssetSettings settings, string name)
        {
            var g = settings.FindGroup(name);
            if (g != null) return g;
            g = settings.CreateGroup(name, false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var bundled = g.GetSchema<BundledAssetGroupSchema>();
            bundled.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
            bundled.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
            bundled.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
            g.GetSchema<ContentUpdateGroupSchema>().StaticContent = false;
            return g;
        }

        /// <summary>설정이 있고, 계획한 모든 에셋이 같은 주소·그룹·라벨로 등록되어 있는가.</summary>
        public static bool IsUpToDate()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return false;
            foreach (var p in BuildPlan())
            {
                var e = settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(p.Path));
                if (e == null || e.address != p.Address || e.parentGroup == null || e.parentGroup.Name != p.Group) return false;
                if (p.Labels.Any(l => !e.labels.Contains(l))) return false;
            }
            return true;
        }

        [MenuItem("CatMergeTown/Addressables/Setup Groups")]
        public static void ApplyMenu()
        {
            int n = Apply();
            Debug.Log($"[CatMergeTown] Addressables 그룹 설정 완료: 에셋 {n}개 등록");
        }

        /// <summary>설정 파일·그룹·라벨을 만들고 계획대로 등록한다. 우리 그룹(CMT_)에서 계획에 없는 항목은 뺀다. 등록 개수를 돌려준다.</summary>
        public static int Apply()
        {
            var settings = GetOrCreateSettings();
            var plans = BuildPlan();

            var dup = plans.GroupBy(p => p.Address).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
            if (dup.Length > 0)
                Debug.LogError("[CatMergeTown] Addressables 주소 중복 (파일 이름이 겹침): " + string.Join(", ", dup));

            foreach (var label in plans.SelectMany(p => p.Labels).Distinct())
                settings.AddLabel(label, false);

            var keep = new HashSet<string>();
            foreach (var p in plans)
            {
                var group = GetOrCreateGroup(settings, p.Group);
                string guid = AssetDatabase.AssetPathToGUID(p.Path);
                var entry = settings.CreateOrMoveEntry(guid, group, false, false);
                entry.SetAddress(p.Address, false);
                foreach (var l in entry.labels.ToArray())
                    if (!p.Labels.Contains(l)) entry.SetLabel(l, false, false, false);
                foreach (var l in p.Labels)
                    entry.SetLabel(l, true, false, false);
                keep.Add(guid);
            }

            foreach (var g in settings.groups.Where(g => g != null && g.Name.StartsWith(GroupPrefix, StringComparison.Ordinal)).ToArray())
            {
                foreach (var e in g.entries.ToArray())
                    if (!keep.Contains(e.guid)) g.RemoveAssetEntry(e, false);
                if (g.entries.Count == 0) settings.RemoveGroup(g);
            }

            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            AssetDatabase.SaveAssets();
            // 에디터용 에셋 저장소(T-054)를 새 등록 내용으로 다시 채우게 비운다
            if (!Application.isPlaying) CatMergeTown.AssetLoading.AddressableAssetStore.ResetShared();
            return plans.Count;
        }

        /// <summary>그룹을 맞춘 뒤 Build &gt; New Build &gt; Default Build Script 와 같은 빌드를 한다. 오류 문자열을 돌려준다 (성공이면 null).</summary>
        public static string BuildContent()
        {
            Apply();
            var settings = GetOrCreateSettings();
            int idx = settings.DataBuilders.FindIndex(b => b is UnityEditor.AddressableAssets.Build.DataBuilders.BuildScriptPackedMode);
            if (idx >= 0) settings.ActivePlayerDataBuilderIndex = idx;
            AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
            return string.IsNullOrEmpty(result.Error) ? null : result.Error;
        }

        [MenuItem("CatMergeTown/Addressables/Build (New Build)")]
        public static void BuildMenu()
        {
            string err = BuildContent();
            if (err == null) Debug.Log("[CatMergeTown] Addressables 빌드 성공");
            else Debug.LogError("[CatMergeTown] Addressables 빌드 실패: " + err);
        }

        /// <summary>배치 모드용: -executeMethod CatMergeTown.Editor.CatMergeTownAddressablesSetup.BatchBuild</summary>
        public static void BatchBuild()
        {
            string err;
            try { err = BuildContent(); }
            catch (Exception e) { err = e.ToString(); }
            if (err == null) Debug.Log("[CatMergeTown] Addressables 빌드 성공");
            else Debug.LogError("[CatMergeTown] Addressables 빌드 실패: " + err);
            if (Application.isBatchMode) EditorApplication.Exit(err == null ? 0 : 1);
        }
    }
}
