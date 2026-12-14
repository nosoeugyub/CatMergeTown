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
            R("UI", "^ui_badge_(lock|hammer|puzzle|gear|plus|check|blank|close)$", GroupCommonUI, "ui", "badge"), // 12-11 보드 칸 배지 (게임 코드가 미리 불러 쓴다)
            R("UI", "^ui_ribbon_title$", GroupCommonUI, "ui", "badge"), // 12-12 A30 창 제목 리본 (PopupSkin 이 미리 불러 쓴다)
            R("UI", "^ui_(icon|hud)_diamond$", GroupCommonUI, "ui", "badge"), // 12-11 다이아 아이콘·HUD 막대 (CurrencyIcons 가 미리 불러 쓴다)
            R("UI", "^ui_(bubble_(speech|task|task_tail)|letter|letter_seal)$", GroupCommonUI, "ui", "fx"), // 12-11 섬 위 한마디 말풍선·복구 말풍선 카드(A09), 12-12 사연 창 편지지·봉인(A32) (미리 불러 쓴다)
            R("UI", "^ui_", GroupCommonUI, "ui"),
            R("Effects", "^fx_", GroupCommonUI, "ui", "fx"),
            R("Lobby", "^lobby_bottle$", GroupCommonUI, "ui", "lobby", "fx"), // 12-12 A13 섬 아래 바다에 떠다니는 병 (미리 불러 쓴다)
            R("Lobby", "^(lobby_|pin_)", GroupCommonUI, "ui", "lobby"),
            // 아이템·생산기
            R("Items", "^item_", GroupItems, "item"),
            R("Items", "^gen_", GroupItems, "generator"),
            // 캐릭터
            R("Characters/Anim/N01", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 주민 걷기 8장 (Tools/Art/walk_2d.py)
            R("Characters/Anim/N02", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 주민 걷기 8장 (Tools/Art/walk_2d.py)
            R("Characters/Anim/N03", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 주민 걷기 8장 (Tools/Art/walk_2d.py)
            R("Characters/Anim/N04", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 주민 걷기 8장 (Tools/Art/walk_2d.py)
            R("Characters/Anim/N09", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 주민 걷기 8장 (Tools/Art/walk_2d.py)
            R("Characters/Anim/N05", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-11 방문객 걷기 8장 (활기 연출이 미리 불러 쓴다, 하위 폴더는 폴더마다 규칙)
            R("Characters/Anim/N06", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"),
            R("Characters/Anim/N07", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"),
            R("Characters/Anim/N08", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"),
            R("Characters/Anim/N18", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 3 주민 걷기
            R("Characters/Anim/N19", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 3 주민 걷기
            R("Characters/Anim/N20", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 3 주민 걷기
            R("Characters/Anim/N21", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 3 주민 걷기
            R("Characters/Anim/N26", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 4 주민 걷기
            R("Characters/Anim/N27", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 4 주민 걷기
            R("Characters/Anim/N29", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 4 주민 걷기
            R("Characters/Anim/N31", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 4 주민 걷기
            R("Characters/Anim/N34", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 5 주민 걷기
            R("Characters/Anim/N35", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 5 주민 걷기
            R("Characters/Anim/N37", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 5 주민 걷기
            R("Characters/Anim/N38", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 5 주민 걷기
            R("Characters/Anim/N42", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 6 주민 걷기
            R("Characters/Anim/N43", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 6 주민 걷기
            R("Characters/Anim/N45", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 6 주민 걷기
            R("Characters/Anim/N46", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 6 주민 걷기
            R("Characters/Anim/N50", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 7 주민 걷기
            R("Characters/Anim/N51", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 7 주민 걷기
            R("Characters/Anim/N53", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 7 주민 걷기
            R("Characters/Anim/N56", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-13 마을 7 주민 걷기
            R("Characters/Anim/N58", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 8 주민 걷기
            R("Characters/Anim/N59", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 8 주민 걷기
            R("Characters/Anim/N61", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 8 주민 걷기
            R("Characters/Anim/N62", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 8 주민 걷기
            R("Characters/Anim/N66", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 9 주민 걷기
            R("Characters/Anim/N67", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 9 주민 걷기
            R("Characters/Anim/N69", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 9 주민 걷기
            R("Characters/Anim/N70", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 9 주민 걷기
            R("Characters/Anim/N76", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 10 주민 걷기
            R("Characters/Anim/N77", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 10 주민 걷기
            R("Characters/Anim/N78", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 10 주민 걷기
            R("Characters/Anim/N80", "^walk_N\\d+_\\d+$", GroupCommonUI, "ui", "fx"), // 12-14 마을 10 주민 걷기
            R("Characters", "^PC\\d+_", GroupCharacters, "character", "player"),
            R("Characters", "^N\\d+_", GroupCharacters, "character", "npc"),
            // 마을별 배경 (보드 배경·복구 장면)
            new Rule
            {
                Folder = "Backgrounds", Pattern = new Regex("^bg_board_village(\\d+)(?:_restored)?$"),
                Group = m => GroupVillagePrefix + VillageId(m.Groups[1].Value),
                Labels = m => new[] { "background", "board_bg", VillageId(m.Groups[1].Value) },
            },
            // 마을별 잠긴 칸 덮개 (12-05): cover_board_village01_seal / _fog
            new Rule
            {
                Folder = "Backgrounds", Pattern = new Regex("^cover_board_village(\\d+)_(seal|fog)$"),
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
            /// <summary>
            /// 씬·프리팹·데이터 에셋이 직접 참조하는 공용 UI·캐릭터·오프닝 에셋 (T-054).
            /// 이미 씬과 함께 플레이어에 들어가므로 Addressables 그룹에 넣지 않는다 (번들과 중복 포함 방지 = Analyze 0건).
            /// 런타임 불러오기 그룹(아이콘·사운드·마을 배경)은 이 값이 항상 false — 직접 참조 자체가 검사 실패다.
            /// </summary>
            public bool SceneOwned;
        }

        /// <summary>
        /// 직접 참조를 보는 곳 (T-054): CatMergeTown 의 씬·프리팹·데이터·Resources 폴더.
        /// 여기에 빌드 목록 씬과 프로젝트 전체 Resources 폴더 에셋(플레이어에 그대로 들어감)을 더한다.
        /// </summary>
        public static readonly string[] ReferenceRoots =
        {
            CatMergeTownSceneBuilder.Root + "/Scenes",
            CatMergeTownSceneBuilder.Root + "/Prefabs",
            CatMergeTownSceneBuilder.Root + "/Data",
            CatMergeTownSceneBuilder.Root + "/Resources",
        };

        /// <summary>런타임에 Addressables 로 불러오는 그룹인가 (아이콘·사운드·마을 배경, T-054).</summary>
        public static bool IsRuntimeLoadedGroup(string groupName) =>
            groupName == GroupItems ||
            groupName == GroupSound ||
            (groupName != null && groupName.StartsWith(GroupVillagePrefix, StringComparison.Ordinal));

        /// <summary>항상 있어야 하는 고정 그룹 (비어도 지우지 않는다). 마을 그룹은 마을 수만큼 따로 생긴다.</summary>
        public static readonly string[] FixedGroups = { GroupCommonUI, GroupItems, GroupCharacters, GroupSound, GroupOpening };

        /// <summary>참조하는 쪽 에셋 경로 전부: 위 폴더의 씬·프리팹·ScriptableObject + 빌드 목록 씬 + 모든 Resources 폴더 에셋.</summary>
        public static List<string> ReferenceOwners()
        {
            var roots = ReferenceRoots.Where(AssetDatabase.IsValidFolder).ToArray();
            IEnumerable<string> owners = roots.Length == 0
                ? Enumerable.Empty<string>()
                : AssetDatabase.FindAssets("t:Scene t:Prefab t:ScriptableObject", roots).Select(AssetDatabase.GUIDToAssetPath);
            owners = owners.Concat(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            // Resources 폴더(에디터 폴더 제외)의 에셋은 쓰든 안 쓰든 플레이어에 들어간다 → Analyze "Resources 중복" 규칙 대상
            owners = owners.Concat(AssetDatabase.GetAllAssetPaths().Where(IsPlayerResourcesPath));
            return owners.Where(p => !string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p)).Distinct().ToList();
        }

        private static bool IsPlayerResourcesPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal)) return false;
            return path.Contains("/Resources/") && !path.Contains("/Editor/");
        }

        /// <summary>참조하는 쪽(<see cref="ReferenceOwners"/>)이 직접·간접으로 쓰는 에셋 경로 전부 (참조하는 쪽 자신 제외).</summary>
        public static HashSet<string> ReferencedPaths()
        {
            var owners = ReferenceOwners();
            var ownerSet = new HashSet<string>(owners, StringComparer.Ordinal);
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (owners.Count == 0) return set;
            foreach (var dep in AssetDatabase.GetDependencies(owners.ToArray(), true))
                if (!ownerSet.Contains(dep)) set.Add(dep);
            return set;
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

        /// <summary>
        /// Art 폴더를 훑어 규칙에 맞는 에셋 중 Addressables 에 등록할 것의 계획을 만든다. 규칙에 안 맞는 파일은 등록하지 않는다.
        /// 씬·프리팹·데이터가 직접 참조하는 공용 UI·캐릭터·오프닝 에셋(<see cref="Plan.SceneOwned"/>)은 빠진다 (T-054).
        /// </summary>
        public static List<Plan> BuildPlan() => BuildFullPlan().Where(p => !p.SceneOwned).ToList();

        /// <summary>규칙에 맞는 에셋 전부 (씬·프리팹·데이터가 직접 쓰는 것 포함, <see cref="Plan.SceneOwned"/> 로 표시).</summary>
        public static List<Plan> BuildFullPlan()
        {
            var referenced = ReferencedPaths();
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
                    string group = rule.Group(m);
                    plans.Add(new Plan
                    {
                        Path = path, Address = name, Group = group, Labels = rule.Labels(m),
                        SceneOwned = !IsRuntimeLoadedGroup(group) && referenced.Contains(path),
                    });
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
            // 기본 설정 연결(DefaultObject.asset)은 Addressables 가 Assets/AddressableAssetsData 에 만든다.
            // 새로 클론한 작업 폴더(Jenkins)에는 그 폴더가 없어 CreateAsset 이 실패하고,
            // 연결이 없으면 플레이어 빌드에 Addressables 콘텐츠가 빠진다 → 폴더를 먼저 만든다.
            var defaultFolder = AddressableAssetSettingsDefaultObject.kDefaultConfigFolder;
            if (!AssetDatabase.IsValidFolder(defaultFolder))
                AssetDatabase.CreateFolder("Assets", System.IO.Path.GetFileName(defaultFolder));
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

        /// <summary>설정이 있고, 계획한 모든 에셋이 같은 주소·그룹·라벨로 등록되어 있고, 우리 그룹(CMT_)에 계획에 없는 항목이 없는가.</summary>
        public static bool IsUpToDate()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return false;
            var plans = BuildPlan();
            var planned = new HashSet<string>(plans.Select(p => AssetDatabase.AssetPathToGUID(p.Path)), StringComparer.Ordinal);
            foreach (var name in FixedGroups)
                if (settings.FindGroup(name) == null) return false;
            foreach (var g in settings.groups.Where(g => g != null && g.Name.StartsWith(GroupPrefix, StringComparison.Ordinal)))
                if (g.entries.Any(e => e != null && !planned.Contains(e.guid))) return false;
            foreach (var p in plans)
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

            foreach (var name in FixedGroups)
                GetOrCreateGroup(settings, name);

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
                // 고정 그룹은 비어도 남긴다 (씬이 전부 직접 쓰는 그룹은 비어 있을 수 있다). 마을 그룹 등은 비면 지운다.
                if (g.entries.Count == 0 && !FixedGroups.Contains(g.Name)) settings.RemoveGroup(g);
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
