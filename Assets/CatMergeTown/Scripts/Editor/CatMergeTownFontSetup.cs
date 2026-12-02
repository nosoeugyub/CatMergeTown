using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// T-051: 한글 TMP 폰트 에셋을 만들고 게임 전체에 적용한다.
    /// 메뉴 CatMergeTown/Setup/Korean TMP Font (All Steps) 한 번이면 아래를 차례로 한다.
    ///   1) TMP Essential Resources(셰이더·TMP Settings)가 없으면 패키지에서 가져와
    ///      Assets/CatMergeTown/ThirdParty/TextMesh Pro 로 옮긴다 (CatMergeTown 폴더 밖에 새 에셋을 두지 않기 위해).
    ///   2) KS X 1001 글자 목록 파일이 없으면 만든다.
    ///   3) NotoSansCJKkr-Regular(T-050, OFL)로 SDF 폰트 에셋을 만든다
    ///      (KS X 1001 한글 2,350자 + ASCII + KS X 1001 1·2행 기호 + 게임 문구에 쓰인 글자). 정적(Static) 아틀라스.
    ///   4) TMP Settings 기본 폰트를 이 에셋으로 바꾼다.
    ///   5) 씬·프리팹에 저장된 TMP_Text 가 있으면 폰트를 이 에셋으로 바꾼다.
    /// 배치 모드: -executeMethod CatMergeTown.Editor.CatMergeTownFontSetup.SetupFromCommandLine
    /// 런타임 글자는 CmtText 가 이 에셋을 Resources 에서 읽어 쓴다.
    /// </summary>
    public static class CatMergeTownFontSetup
    {
        public const string SourceFontPath = "Assets/CatMergeTown/Art/Fonts/NotoSansCJKkr-Regular.otf";
        public const string FontAssetFolder = "Assets/CatMergeTown/Resources/CatMergeTown/Fonts";
        public const string FontAssetName = "CatMergeTownKR SDF";
        public const string FontAssetPath = FontAssetFolder + "/" + FontAssetName + ".asset";

        public const string TmpPackageName = "com.unity.textmeshpro";
        public const string TmpEssentialsDefaultFolder = "Assets/TextMesh Pro";
        public const string ThirdPartyFolder = "Assets/CatMergeTown/ThirdParty";
        public const string TmpEssentialsFolder = ThirdPartyFolder + "/TextMesh Pro";

        // 아틀라스 생성 값 (도구 값 — 게임 수치 아님).
        // TMP 3.0.x 의 TryAddCharacters(uint[]) 는 아틀라스 한 장이 차면 나머지 글자를 새 장에 넣지 않고 '빠진 글자'로 돌려준다.
        // 그래서 2,700자 안팎이 한 장에 다 들어갈 때까지 아래 순서로 다시 만든다.
        public static readonly AtlasConfig[] AtlasConfigs =
        {
            // 12-02: 글씨가 뭉개져 보여 원본을 키움. 여백(pad)/크기 비율이 커야 굵은 글씨·외곽선이 잘리지 않는다 (5/40 → 10/54).
            new AtlasConfig(54, 10, 4096, 4096),
            new AtlasConfig(50, 9, 4096, 4096),
            new AtlasConfig(40, 5, 4096, 2048),
            new AtlasConfig(40, 5, 4096, 4096),
            new AtlasConfig(32, 4, 4096, 4096),
            new AtlasConfig(24, 3, 4096, 4096),
        };

        public readonly struct AtlasConfig
        {
            public readonly int PointSize, Padding, Width, Height;
            public AtlasConfig(int pointSize, int padding, int width, int height)
            {
                PointSize = pointSize;
                Padding = padding;
                Width = width;
                Height = height;
            }
            public override string ToString() => $"{PointSize}pt/pad {Padding}/{Width}x{Height}";
        }

        private const string PendingKey = "CatMergeTown.FontSetup.PendingAfterImport";

        [MenuItem("CatMergeTown/Setup/Korean TMP Font (All Steps)")]
        public static void SetupAll()
        {
            if (FindTmpSettings() == null)
            {
                if (!ImportTmpEssentials()) return;
                // 가져오기 완료 콜백이 이미 이어서 했으면 끝
                if (!SessionState.GetBool(PendingKey, false)) return;
                // 아직 가져오는 중이면 OnImportCompleted 가 이어서 한다
                if (FindTmpSettings() == null) return;
                SessionState.SetBool(PendingKey, false); // 동기로 끝난 경우 (배치 모드 등)
            }
            ContinueAfterEssentials();
        }

        /// <summary>배치 모드 진입점.</summary>
        public static void SetupFromCommandLine()
        {
            SetupAll();
            if (SessionState.GetBool(PendingKey, false))
                Debug.LogWarning("[CatMergeTown] TMP Essential Resources 가져오기가 끝나지 않았다. 다시 실행할 것.");
        }

        [MenuItem("CatMergeTown/Setup/Korean TMP Font - Rebuild Font Asset Only")]
        public static void RebuildFontAssetOnly()
        {
            if (FindTmpSettings() == null)
            {
                Debug.LogError("[CatMergeTown] TMP Settings 가 없다. 'Korean TMP Font (All Steps)' 를 먼저 실행할 것.");
                return;
            }
            var font = BuildFontAsset();
            if (font == null) return;
            ApplyDefaultFont(font);
            ApplyToSerializedTexts(font);
        }

        /// <summary>
        /// 한글 폰트 준비가 끝났는지 확인하고, 빠진 단계만 동기로 채운다 (TMP Essentials·글자 목록·폰트 에셋·기본 폰트).
        /// 새로 받은 복사본에서 배치 모드 -runTests 만 돌려도 폰트가 준비되도록 EditMode 테스트 시작 전에 부른다.
        /// 이미 다 있으면 아무것도 바꾸지 않는다. 준비가 끝나면 true.
        /// </summary>
        public static bool EnsureReady()
        {
            if (FindTmpSettings() == null)
            {
                ImportTmpEssentialsNow();
                if (FindTmpSettings() == null)
                {
                    Debug.LogError("[CatMergeTown] TMP Essential Resources 를 가져오지 못했다.");
                    return false;
                }
            }
            MoveEssentialsIntoCatMergeTown();

            if (!File.Exists(CatMergeTownFontCharset.ToFullPath(CatMergeTownFontCharset.HangulFile))
                || !File.Exists(CatMergeTownFontCharset.ToFullPath(CatMergeTownFontCharset.SymbolFile)))
            {
                CatMergeTownFontCharset.WriteKsX1001Files();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null || IsMissingBuildableCharacters(font))
            {
                // 없거나, 문구가 바뀌어(또는 예전 빌드가 아틀라스에 다 못 넣어) 넣을 수 있는 글자가 빠졌으면 다시 만든다.
                font = BuildFontAsset();
                if (font == null) return false;
            }

            var settings = FindTmpSettings();
            var prop = settings != null ? new SerializedObject(settings).FindProperty("m_defaultFontAsset") : null;
            if (prop != null && prop.objectReferenceValue != font) ApplyDefaultFont(font);
            ApplyToSerializedTexts(font);
            return true;
        }

        /// <summary>원본 폰트에는 있는데 폰트 에셋에 없는 글자(게임 문구·KS X 1001·ASCII)가 있으면 true.</summary>
        private static bool IsMissingBuildableCharacters(TMP_FontAsset font)
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null) return false;
            var table = font.characterLookupTable;
            var absent = CatMergeTownFontCharset.FullCharacterSet().Where(cp => !table.ContainsKey((uint)cp)).ToList();
            if (absent.Count == 0) return false;
            var notInSource = CharactersMissingInSource(source, absent);
            return absent.Any(cp => !notInSource.Contains(cp));
        }

        /// <summary>
        /// TMP Essential Resources 를 동기로 가져온다. AssetDatabase.ImportPackage 는 끝나는 시점이 보장되지 않아(테스트 실행 중 등),
        /// .unitypackage(gzip tar)를 바로 CatMergeTown/ThirdParty 아래에 푼다 (패키지에 든 GUID·meta 그대로).
        /// </summary>
        private static void ImportTmpEssentialsNow()
        {
            string package = EssentialsPackagePath();
            if (package == null) return;
            int written = ExtractUnityPackage(package, TmpEssentialsDefaultFolder, TmpEssentialsFolder);
            Debug.Log($"[CatMergeTown] TMP Essential Resources 직접 풀기: 파일 {written}개 → {TmpEssentialsFolder}");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static string EssentialsPackagePath()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + TmpPackageName);
            if (info == null)
            {
                Debug.LogError($"[CatMergeTown] {TmpPackageName} 패키지가 없다 (Packages/manifest.json 확인).");
                return null;
            }
            string package = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            if (File.Exists(package)) return package;
            Debug.LogError("[CatMergeTown] TMP Essential Resources 패키지 파일이 없다: " + package);
            return null;
        }

        /// <summary>
        /// .unitypackage 를 풀어 프로젝트에 쓴다. 경로가 fromPrefix 로 시작하면 toPrefix 로 바꾼다.
        /// 항목 형식: {guid}/pathname (에셋 경로), {guid}/asset (내용), {guid}/asset.meta.
        /// </summary>
        public static int ExtractUnityPackage(string packagePath, string fromPrefix, string toPrefix)
        {
            var entries = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, byte[]>>();
            using (var file = File.OpenRead(packagePath))
            using (var gz = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress))
            {
                var header = new byte[512];
                string longName = null;
                while (ReadExactly(gz, header, 512))
                {
                    if (header.All(b => b == 0)) break;
                    string name = TarString(header, 0, 100);
                    string prefix = TarString(header, 345, 155);
                    if (longName != null) name = longName;
                    else if (prefix.Length > 0) name = prefix + "/" + name;
                    longName = null;
                    string sizeText = TarString(header, 124, 12).Trim();
                    long size = sizeText.Length == 0 ? 0 : Convert.ToInt64(sizeText, 8);
                    char type = (char)header[156];
                    var data = new byte[size];
                    if (!ReadExactly(gz, data, (int)size)) break;
                    long pad = (512 - size % 512) % 512;
                    if (pad > 0) ReadExactly(gz, new byte[pad], (int)pad);

                    if (type == 'L') { longName = Encoding.UTF8.GetString(data).TrimEnd('\0'); continue; }
                    if (type != '0' && type != '\0') continue;
                    var parts = name.Replace('\\', '/').TrimStart('.', '/').Split('/');
                    if (parts.Length != 2) continue;
                    if (!entries.TryGetValue(parts[0], out var e)) entries[parts[0]] = e = new System.Collections.Generic.Dictionary<string, byte[]>();
                    e[parts[1]] = data;
                }
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            int written = 0;
            foreach (var e in entries.Values)
            {
                if (!e.TryGetValue("pathname", out var pn)) continue;
                string assetPath = Encoding.UTF8.GetString(pn).Split('\n')[0].Trim();
                if (assetPath.StartsWith(fromPrefix, StringComparison.Ordinal)) assetPath = toPrefix + assetPath.Substring(fromPrefix.Length);
                string full = Path.Combine(projectRoot, assetPath);
                if (e.TryGetValue("asset", out var content))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(full));
                    File.WriteAllBytes(full, content);
                    written++;
                }
                else Directory.CreateDirectory(full); // 폴더 항목
                if (e.TryGetValue("asset.meta", out var meta))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(full));
                    File.WriteAllBytes(full + ".meta", meta);
                }
            }
            return written;
        }

        private static bool ReadExactly(Stream s, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = s.Read(buffer, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }

        private static string TarString(byte[] header, int offset, int length)
        {
            int end = offset;
            while (end < offset + length && header[end] != 0) end++;
            return Encoding.ASCII.GetString(header, offset, end - offset);
        }

        private static void ContinueAfterEssentials()
        {
            MoveEssentialsIntoCatMergeTown();
            if (!File.Exists(CatMergeTownFontCharset.ToFullPath(CatMergeTownFontCharset.HangulFile)))
            {
                CatMergeTownFontCharset.WriteKsX1001Files();
                AssetDatabase.Refresh();
            }
            var font = BuildFontAsset();
            if (font == null) return;
            ApplyDefaultFont(font);
            ApplyToSerializedTexts(font);
            Debug.Log($"[CatMergeTown] 한글 TMP 폰트 적용 완료: {FontAssetPath} (글자 {font.characterTable.Count}개)");
        }

        // ───────── 1) TMP Essential Resources ─────────

        public static TMP_Settings FindTmpSettings()
        {
            var guid = AssetDatabase.FindAssets("t:TMP_Settings").FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<TMP_Settings>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private static bool ImportTmpEssentials()
        {
            string package = EssentialsPackagePath();
            if (package == null) return false;
            SessionState.SetBool(PendingKey, true);
            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh();
            return true;
        }

        [InitializeOnLoadMethod]
        private static void RegisterImportCallback()
        {
            AssetDatabase.importPackageCompleted -= OnImportCompleted;
            AssetDatabase.importPackageCompleted += OnImportCompleted;
            AssetDatabase.importPackageFailed -= OnImportFailed;
            AssetDatabase.importPackageFailed += OnImportFailed;
        }

        private static void OnImportCompleted(string packageName)
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            if (packageName.IndexOf("TMP Essential", StringComparison.OrdinalIgnoreCase) < 0) return;
            SessionState.SetBool(PendingKey, false);
            AssetDatabase.Refresh();
            ContinueAfterEssentials();
        }

        private static void OnImportFailed(string packageName, string error)
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.SetBool(PendingKey, false);
            Debug.LogError($"[CatMergeTown] {packageName} 가져오기 실패: {error}");
        }

        /// <summary>기본 위치(Assets/TextMesh Pro)의 Essentials 를 CatMergeTown/ThirdParty 아래로 옮긴다.</summary>
        public static void MoveEssentialsIntoCatMergeTown()
        {
            if (!AssetDatabase.IsValidFolder(TmpEssentialsDefaultFolder)) return;
            if (AssetDatabase.IsValidFolder(TmpEssentialsFolder))
            {
                Debug.LogWarning($"[CatMergeTown] {TmpEssentialsFolder} 가 이미 있어 {TmpEssentialsDefaultFolder} 를 옮기지 않았다. 하나만 남길 것.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(ThirdPartyFolder)) AssetDatabase.CreateFolder("Assets/CatMergeTown", "ThirdParty");
            string error = AssetDatabase.MoveAsset(TmpEssentialsDefaultFolder, TmpEssentialsFolder);
            if (!string.IsNullOrEmpty(error)) Debug.LogError("[CatMergeTown] TMP Essentials 이동 실패: " + error);
        }

        // ───────── 3) 폰트 에셋 ─────────

        public static TMP_FontAsset BuildFontAsset()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null)
            {
                Debug.LogError("[CatMergeTown] 원본 폰트가 없다: " + SourceFontPath);
                return null;
            }

            var chars = CatMergeTownFontCharset.FullCharacterSet();
            var notInSource = CharactersMissingInSource(source, chars);
            if (notInSource.Count > 0)
            {
                // 원본 폰트에 글리프가 없는 글자는 어떤 설정으로도 넣을 수 없다. KoreanFontTests 가 글자 이름을 들어 실패시킨다.
                var sb = new StringBuilder();
                foreach (var cp in notInSource) sb.Append(CatMergeTownFontCharset.Describe(cp)).Append(' ');
                Debug.LogWarning($"[CatMergeTown] 원본 폰트({SourceFontPath})에 없는 글자 {notInSource.Count}개: {sb}");
            }
            var wanted = chars.Where(cp => !notInSource.Contains(cp)).ToList();

            TMP_FontAsset font = null;
            foreach (var config in AtlasConfigs)
            {
                font = BuildFontAsset(source, wanted, config);
                if (font == null) return null;
                var table = font.characterLookupTable;
                var overflow = wanted.Where(cp => !table.ContainsKey((uint)cp)).ToList();
                if (overflow.Count == 0)
                {
                    Debug.Log($"[CatMergeTown] 한글 TMP 폰트 에셋 생성 ({config}): 글자 {font.characterTable.Count}개, 아틀라스 {font.atlasTextures.Length}장");
                    break;
                }
                Debug.LogWarning($"[CatMergeTown] 아틀라스 {config} 에 글자 {overflow.Count}개가 들어가지 않았다 (첫 글자 {CatMergeTownFontCharset.Describe(overflow[0])}). 다음 설정으로 다시 만든다.");
            }
            return font;
        }

        /// <summary>원본 폰트에 글리프가 없는 글자 (.notdef 로만 그려질 글자).</summary>
        public static HashSet<int> CharactersMissingInSource(Font source, IEnumerable<int> codePoints)
        {
            var missing = new HashSet<int>();
            FontEngine.InitializeFontEngine();
            if (FontEngine.LoadFontFace(source, AtlasConfigs[0].PointSize) != FontEngineError.Success)
            {
                Debug.LogWarning("[CatMergeTown] 원본 폰트를 FontEngine 으로 열지 못해 글리프 검사를 건너뛴다: " + SourceFontPath);
                return missing;
            }
            foreach (int cp in codePoints)
            {
                bool has = FontEngine.TryGetGlyphWithUnicodeValue((uint)cp, GlyphLoadFlags.LOAD_NO_BITMAP, out Glyph glyph) && glyph != null && glyph.index != 0;
                if (!has && cp == 0xA0) continue; // TMP 는 NBSP 를 공백 글리프로 대신한다
                if (!has) missing.Add(cp);
            }
            return missing;
        }

        private static TMP_FontAsset BuildFontAsset(Font source, List<int> chars, AtlasConfig config)
        {
            EnsureFolder(FontAssetFolder);
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(FontAssetPath) != null) AssetDatabase.DeleteAsset(FontAssetPath);

            var font = TMP_FontAsset.CreateFontAsset(source, config.PointSize, config.Padding, GlyphRenderMode.SDFAA,
                config.Width, config.Height, AtlasPopulationMode.Dynamic, true);
            if (font == null)
            {
                Debug.LogError("[CatMergeTown] TMP_FontAsset.CreateFontAsset 실패 (TMP 셰이더가 없으면 Essentials 부터).");
                return null;
            }
            font.name = FontAssetName;

            // 먼저 디스크에 저장해 두어야 글자를 넣을 때 새 아틀라스 장을 하위 에셋으로 붙일 수 있다.
            AssetDatabase.CreateAsset(font, FontAssetPath);
            font.atlasTextures[0].name = FontAssetName + " Atlas";
            AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
            font.material.name = FontAssetName + " Material";
            AssetDatabase.AddObjectToAsset(font.material, font);

            // 한 번에 다 안 들어가면(아틀라스가 차서 뒤쪽 코드 포인트 — 전각 기호 U+FFxx 등 — 가 빠지면) 남은 글자만 다시 넣는다.
            // 멀티 아틀라스가 켜져 있으면 다시 넣을 때 새 장이 생긴다. 더 늘지 않으면 멈춘다.
            var remaining = chars.Select(c => (uint)c).ToArray();
            for (int attempt = 0; attempt < 4 && remaining.Length > 0; attempt++)
            {
                font.TryAddCharacters(remaining, out _);
                var table = font.characterLookupTable;
                var next = remaining.Where(u => !table.ContainsKey(u)).ToArray();
                if (next.Length == remaining.Length) break;
                remaining = next;
            }

            // 여러 장이 된 아틀라스도 하위 에셋으로 붙인다.
            for (int i = 0; i < font.atlasTextures.Length; i++)
            {
                var tex = font.atlasTextures[i];
                if (tex == null || AssetDatabase.Contains(tex)) continue;
                tex.name = $"{FontAssetName} Atlas {i}";
                AssetDatabase.AddObjectToAsset(tex, font);
            }

            // 정적 아틀라스: 원본 폰트 파일(OTF)을 빌드에 넣지 않고, 실행 중 아틀라스가 바뀌지 않는다.
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath);
            // 빠진 글자는 경고만 (테스트 시작 전 준비 단계에서 불려도 테스트 전체를 막지 않게). KoreanFontTests 가 이름을 들어 실패시킨다.
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        }

        // ───────── 4) TMP 기본 폰트 ─────────

        public static void ApplyDefaultFont(TMP_FontAsset font)
        {
            var settings = FindTmpSettings();
            if (settings == null || font == null) return;
            var so = new SerializedObject(settings);
            var prop = so.FindProperty("m_defaultFontAsset");
            if (prop == null)
            {
                Debug.LogError("[CatMergeTown] TMP Settings 에 m_defaultFontAsset 이 없다 (TMP 버전 확인).");
                return;
            }
            prop.objectReferenceValue = font;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        // ───────── 5) 씬·프리팹에 저장된 TMP_Text ─────────

        public static void ApplyToSerializedTexts(TMP_FontAsset font)
        {
            if (font == null) return;

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/CatMergeTown" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || !asset.GetComponentsInChildren<TMP_Text>(true).Any(t => t.font != font)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) t.font = font;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/CatMergeTown" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var loaded = EditorSceneManager.GetSceneByPath(path);
                bool wasLoaded = loaded.IsValid() && loaded.isLoaded;
                var scene = wasLoaded ? loaded : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                bool changed = false;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t.font == font) continue;
                    t.font = font;
                    EditorUtility.SetDirty(t);
                    changed = true;
                }
                if (changed) EditorSceneManager.SaveScene(scene);
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void EnsureFolder(string assetFolder)
        {
            var parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
