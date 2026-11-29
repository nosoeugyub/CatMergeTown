using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CatMergeTown.Audio;
using CatMergeTown.Editor;
using CatMergeTown.Lobby;
using CatMergeTown.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-051 완료 기준: 한글 TMP 폰트 에셋 생성과 전 화면 적용.
    ///   - 대사·주문·증강·UI 문구 데이터의 모든 글자가 폰트 에셋에 있다 (빠진 글자 0개)
    ///   - 씬과 UI 프리팹(+ 런타임에 만드는 화면)의 모든 TMP_Text 가 새 폰트 에셋(또는 그 머티리얼 변형)을 쓴다
    ///   - 기존 기본 폰트(LiberationSans·LegacyRuntime 등)를 쓰는 텍스트가 없다
    /// 폰트 에셋이 없으면 메뉴 CatMergeTown/Setup/Korean TMP Font (All Steps) 를 먼저 실행할 것.
    /// </summary>
    public class KoreanFontTests
    {
        private const string SetupHint = "메뉴 CatMergeTown/Setup/Korean TMP Font (All Steps) 를 먼저 실행할 것.";
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static TMP_FontAsset LoadFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CatMergeTownFontSetup.FontAssetPath);
            Assert.IsNotNull(font, $"한글 TMP 폰트 에셋이 없다: {CatMergeTownFontSetup.FontAssetPath}. {SetupHint}");
            return font;
        }

        private static List<int> MissingIn(TMP_FontAsset font, IEnumerable<int> codePoints)
        {
            var table = font.characterLookupTable;
            return codePoints.Where(cp => !table.ContainsKey((uint)cp)).ToList();
        }

        private static string Report(IEnumerable<int> missing, IDictionary<int, string> sources = null)
        {
            return string.Join("\n", missing.Take(50).Select(cp =>
                CatMergeTownFontCharset.Describe(cp) + (sources != null && sources.TryGetValue(cp, out var s) ? "  ← " + s : "")));
        }

        // ───────── 글자 목록 ─────────

        [Test]
        public void Charset_KsX1001Hangul_Is2350DistinctSyllables()
        {
            var hangul = CatMergeTownFontCharset.KsX1001Hangul();
            Assert.AreEqual(CatMergeTownFontCharset.KsX1001HangulCount, hangul.Count, "KS X 1001 완성형 한글은 2,350자");
            Assert.AreEqual(hangul.Count, hangul.Distinct().Count(), "중복 없음");
            Assert.IsTrue(hangul.All(cp => cp >= 0xAC00 && cp <= 0xD7A3), "모두 한글 음절 영역");
            Assert.AreEqual(0xAC00, hangul.First(), "첫 글자 '가'");
            Assert.AreEqual(0xD79D, hangul.Last(), "마지막 글자 '힝'");
            CollectionAssert.IsSubsetOf(new[] { (int)'모', (int)'카', (int)'빵', (int)'집' }, hangul);
            CollectionAssert.DoesNotContain(hangul, (int)'똠', "'똠' 은 KS X 1001 완성형 밖");
        }

        [Test]
        public void Charset_KsX1001Files_AreSaved()
        {
            Assert.IsTrue(File.Exists(CatMergeTownFontCharset.ToFullPath(CatMergeTownFontCharset.HangulFile)), SetupHint);
            Assert.IsTrue(File.Exists(CatMergeTownFontCharset.ToFullPath(CatMergeTownFontCharset.SymbolFile)), SetupHint);
            var symbols = CatMergeTownFontCharset.KsX1001Symbols();
            CollectionAssert.IsSubsetOf(new[] { 0x00B7, 0x2026, 0x203B, 0x2605, 0x25BC, 0x2192 }, symbols, "· … ※ ★ ▼ →");
        }

        [Test]
        public void Collector_ReadsStringLiterals_ButNotComments()
        {
            const string src =
                "// 뷁 주석\n" +
                "/* 꿻 블록 주석 */\n" +
                "var a = \"가나\";\n" +
                "var b = $\"{(x ? \"다\" : \"라\")}마 {{괄호}}\";\n" +
                "char c = '▼'; char d = '\\u2605';\n" +
                "var e = @\"바\"\"사\";\n" +
                "var f = \"\\\"아\\\" // 문자열 안\";\n";
            var set = new HashSet<int>();
            CatMergeTownFontCharset.CollectCSharpLiterals(src, set);

            foreach (char ch in "가나다라마괄호▼★바사아\"{}/")
                Assert.IsTrue(set.Contains(ch), $"'{ch}' 를 모아야 한다");
            Assert.IsFalse(set.Contains('뷁'), "줄 주석은 뺀다");
            Assert.IsFalse(set.Contains('꿻'), "블록 주석은 뺀다");
            Assert.IsFalse(set.Contains('x'), "보간 식의 코드는 뺀다");
        }

        [Test]
        public void Collector_UnescapesUnityYamlStrings()
        {
            Assert.AreEqual("나비 다음 마을", CatMergeTownFontCharset.UnescapeYaml("\\uB098\\uBE44 \\uB2E4\\uC74C \\uB9C8\\uC744"));
            Assert.AreEqual("…", CatMergeTownFontCharset.UnescapeYaml("\\u2026"));
        }

        [Test]
        public void Collector_FindsGameTextFromTablesAssetsAndCode()
        {
            var found = CatMergeTownFontCharset.GameTextCodePoints();
            Assert.Greater(found.Count, 100, "게임 문구 글자를 충분히 모은다");

            // 데이터 테이블: 대사·주문·증강·주민·아이템 CSV 의 모든 글자
            string tables = System.IO.Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables");
            foreach (var file in new[] { "order_dialogues.csv", "orders.csv", "augments.csv", "npcs.csv", "items.csv", "villages.csv", "generators.csv" })
            {
                var set = new HashSet<int>();
                CatMergeTownFontCharset.CollectDisplayable(File.ReadAllText(System.IO.Path.Combine(tables, file)), set);
                var missing = set.Where(cp => !found.ContainsKey(cp)).ToList();
                Assert.IsEmpty(missing, $"{file} 글자를 빠뜨림:\n" + Report(missing));
            }

            // ScriptableObject (\uXXXX 로 저장된 오프닝 문구)
            string opening = File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "CatMergeTown", "Data", "OpeningScript.asset"));
            var openingSet = new HashSet<int>();
            CatMergeTownFontCharset.CollectDisplayable(CatMergeTownFontCharset.UnescapeYaml(opening), openingSet);
            Assert.IsTrue(openingSet.Any(cp => cp >= 0xAC00 && cp <= 0xD7A3), "오프닝 문구는 한글");
            Assert.IsEmpty(openingSet.Where(cp => !found.ContainsKey(cp)).ToList(), "오프닝 문구 글자를 빠뜨림");

            // 코드 안 UI 문구
            Assert.IsTrue(found.ContainsKey('▼'), "튜토리얼 화살표 ▼ (코드 리터럴)");
            Assert.IsTrue(found.ContainsKey('충'), "'광고 보고 바로 충전' (코드 리터럴)");
        }

        // ───────── 폰트 에셋 ─────────

        [Test]
        public void FontAsset_HasKsX1001Hangul_Ascii_AndSymbols()
        {
            var font = LoadFont();
            var missingHangul = MissingIn(font, CatMergeTownFontCharset.KsX1001Hangul());
            Assert.IsEmpty(missingHangul, "KS X 1001 한글 중 빠진 글자:\n" + Report(missingHangul));
            var missingAscii = MissingIn(font, CatMergeTownFontCharset.AsciiPrintable());
            Assert.IsEmpty(missingAscii, "영문·숫자·기호 중 빠진 글자:\n" + Report(missingAscii));

            // KS X 1001 기호: 원본 폰트(NotoSansCJKkr)에 글리프가 있는 기호는 모두 있어야 한다.
            // 원본에 글리프가 없는 기호(인코딩 표마다 다른 몇 칸)는 어떤 설정으로도 넣을 수 없으므로 로그로만 알린다.
            // 게임 문구에 쓰인 글자는 FontAsset_HasEveryCharacterUsedInGameText 가 예외 없이 확인한다.
            var symbols = CatMergeTownFontCharset.KsX1001Symbols();
            Assert.Greater(symbols.Count, 100, "KS X 1001 1·2행 기호 목록");
            var missingSymbols = MissingIn(font, symbols);
            var source = AssetDatabase.LoadAssetAtPath<Font>(CatMergeTownFontSetup.SourceFontPath);
            Assert.IsNotNull(source, "원본 폰트: " + CatMergeTownFontSetup.SourceFontPath);
            var notInSource = CatMergeTownFontSetup.CharactersMissingInSource(source, missingSymbols);
            var buildableButMissing = missingSymbols.Where(cp => !notInSource.Contains(cp)).ToList();
            Assert.IsEmpty(buildableButMissing, "원본 폰트에는 있는데 폰트 에셋에 빠진 KS X 1001 기호:\n" + Report(buildableButMissing));
            Assert.LessOrEqual(notInSource.Count, symbols.Count / 10, "원본 폰트에 없는 기호가 너무 많다 (원본 폰트 확인):\n" + Report(notInSource));
            if (notInSource.Count > 0)
                Debug.Log($"[KoreanFontTests] 원본 폰트에 글리프가 없어 넣지 못한 KS X 1001 기호 {notInSource.Count}개:\n" + Report(notInSource));
        }

        [Test]
        public void FontAsset_HasEveryCharacterUsedInGameText()
        {
            var font = LoadFont();
            var used = CatMergeTownFontCharset.GameTextCodePoints();
            var missing = MissingIn(font, used.Keys.OrderBy(cp => cp));
            Assert.IsEmpty(missing,
                $"대사·주문·증강·UI 문구에 쓰였는데 폰트 에셋에 없는 글자 {missing.Count}개 (문구를 바꿨으면 폰트를 다시 만들 것: {SetupHint}):\n" +
                Report(missing, used));
        }

        [Test]
        public void FontAsset_IsStaticKoreanSdf_WithAtlasInsideAsset()
        {
            var font = LoadFont();
            Assert.AreEqual(AtlasPopulationMode.Static, font.atlasPopulationMode, "정적 아틀라스 (실행 중 바뀌지 않음, 원본 OTF 를 빌드에 넣지 않음)");
            Assert.IsNotNull(font.material, "머티리얼");
            Assert.IsNotNull(font.atlasTextures, "아틀라스");
            Assert.Greater(font.atlasTextures.Length, 0);
            foreach (var tex in font.atlasTextures)
            {
                Assert.IsNotNull(tex);
                Assert.AreEqual(CatMergeTownFontSetup.FontAssetPath, AssetDatabase.GetAssetPath(tex), "아틀라스는 폰트 에셋 하위 에셋");
            }
            StringAssert.StartsWith("Assets/CatMergeTown/", CatMergeTownFontSetup.FontAssetPath);
        }

        [Test]
        public void RuntimeHelper_LoadsSameFontAsset()
        {
            var font = LoadFont();
            Assert.AreSame(font, CmtText.Font, "CmtText 는 Resources 경로로 같은 폰트 에셋을 읽는다");
        }

        // ───────── TMP 기본 폰트 설정 ─────────

        [Test]
        public void TmpSettings_DefaultFont_IsKoreanFont()
        {
            var font = LoadFont();
            var settings = CatMergeTownFontSetup.FindTmpSettings();
            Assert.IsNotNull(settings, "TMP Settings 없음. " + SetupHint);
            var prop = new SerializedObject(settings).FindProperty("m_defaultFontAsset");
            Assert.IsNotNull(prop);
            Assert.AreSame(font, prop.objectReferenceValue, "TMP 기본 폰트 = 한글 폰트 에셋");
        }

        [Test]
        public void TmpEssentials_LiveUnderCatMergeTownFolder()
        {
            var settings = CatMergeTownFontSetup.FindTmpSettings();
            Assert.IsNotNull(settings, SetupHint);
            StringAssert.StartsWith("Assets/CatMergeTown/", AssetDatabase.GetAssetPath(settings), "새 에셋은 CatMergeTown 폴더 아래");
            Assert.IsFalse(AssetDatabase.IsValidFolder(CatMergeTownFontSetup.TmpEssentialsDefaultFolder),
                "Assets/TextMesh Pro 가 남아 있다 (CatMergeTown/ThirdParty 로 옮길 것)");
        }

        // ───────── 씬·프리팹 ─────────

        private static void AssertTexts(GameObject root, TMP_FontAsset font, string where)
        {
            var bad = root.GetComponentsInChildren<TMP_Text>(true)
                .Where(t => t.font != font)
                .Select(t => $"{where}: {HierarchyPath(t.transform)} → {(t.font != null ? t.font.name : "(없음)")}")
                .ToList();
            Assert.IsEmpty(bad, "한글 폰트가 아닌 TMP_Text:\n" + string.Join("\n", bad));

            var legacy = root.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => $"{where}: {HierarchyPath(t.transform)}").ToList();
            Assert.IsEmpty(legacy, "기본 폰트를 쓰는 예전 UI.Text:\n" + string.Join("\n", legacy));
        }

        private static string HierarchyPath(Transform t) => t.parent == null ? t.name : HierarchyPath(t.parent) + "/" + t.name;

        [Test]
        public void MainScene_AllTexts_UseKoreanFont()
        {
            var font = LoadFont();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                Assert.Inconclusive("메인 씬이 없다.");
            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (var root in scene.GetRootGameObjects()) AssertTexts(root, font, CatMergeTownSceneBuilder.ScenePath);
            }
            finally
            {
                if (scene.IsValid() && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void UiPrefabs_AllTexts_UseKoreanFont()
        {
            var font = LoadFont();
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/CatMergeTown" }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            Assert.IsNotEmpty(paths, "UI 프리팹 (증강 선택 화면 등)");
            foreach (var path in paths) AssertTexts(AssetDatabase.LoadAssetAtPath<GameObject>(path), font, path);
        }

        [Test]
        public void RuntimeBuiltScreens_UseKoreanFont()
        {
            var font = LoadFont();

            // 화면 글자는 모두 런타임에 CmtText 로 만든다 → 대표 화면 몇 개를 실제로 만들어 확인
            var titleGo = new GameObject("Title", typeof(RectTransform));
            _cleanup.Add(titleGo);
            var title = titleGo.AddComponent<TitleScreenView>();
            title.Layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>("Assets/CatMergeTown/Data/LobbyLayout.asset");
            title.BuildUi();

            var settingsGo = new GameObject("Settings", typeof(RectTransform));
            _cleanup.Add(settingsGo);
            var settings = settingsGo.AddComponent<SettingsScreenView>();
            settings.Settings = new SoundSettings(new MemorySoundSettingsStore());
            settings.BuildUi();

            var plainGo = new GameObject("Plain", typeof(RectTransform));
            _cleanup.Add(plainGo);
            var plain = CmtText.Add(plainGo, "모카의 빵집 ★ 1,234G", 40, Color.black);

            Assert.Greater(titleGo.GetComponentsInChildren<TMP_Text>(true).Length, 0, "타이틀 화면 글자");
            Assert.Greater(settingsGo.GetComponentsInChildren<TMP_Text>(true).Length, 0, "설정 화면 글자");
            AssertTexts(titleGo, font, "TitleScreenView");
            AssertTexts(settingsGo, font, "SettingsScreenView");
            AssertTexts(plainGo, font, "CmtText.Add");
            Assert.AreSame(font, plain.font);
        }

        // ───────── 코드 (예전 UI.Text·기본 폰트가 남지 않게) ─────────

        [Test]
        public void Sources_DoNotUseLegacyTextOrBuiltinFonts()
        {
            var forbidden = new Regex(
                @"<Text>|typeof\(Text\)|\b(private|public|internal|protected)\s+(static\s+)?(readonly\s+)?Text\s|" +
                @"UnityEngine\.UI\.Text\b|GetBuiltinResource<Font>|LegacyRuntime\.ttf|Arial\.ttf|LiberationSans");
            var hits = ScanSources(forbidden, file => true);
            Assert.IsEmpty(hits, "예전 UI.Text / 기본 폰트 사용:\n" + string.Join("\n", hits));
        }

        [Test]
        public void Sources_CreateTmpTextOnlyThroughCmtText()
        {
            var create = new Regex(@"AddComponent<TextMeshPro(UGUI)?>|typeof\(TextMeshPro(UGUI)?\)|AddComponent\(typeof\(TextMeshPro");
            var hits = ScanSources(create, file => !file.EndsWith("CmtText.cs", StringComparison.OrdinalIgnoreCase));
            Assert.IsEmpty(hits, "CmtText 를 거치지 않고 TMP 글자를 만든다 (폰트가 빠질 수 있음):\n" + string.Join("\n", hits));
        }

        [Test]
        public void RuntimeTypes_HaveNoLegacyTextFields()
        {
            var asm = typeof(CmtText).Assembly;
            var legacy = typeof(UnityEngine.UI.Text);
            var bad = new List<string>();
            foreach (var type in asm.GetTypes())
            foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var ft = f.FieldType;
                bool uses = legacy.IsAssignableFrom(ft)
                            || (ft.IsGenericType && ft.GetGenericArguments().Any(a => legacy.IsAssignableFrom(a)
                                || (a.IsGenericType && a.GetGenericArguments().Any(b => legacy.IsAssignableFrom(b)))))
                            || (ft.IsArray && legacy.IsAssignableFrom(ft.GetElementType()));
                if (uses) bad.Add($"{type.FullName}.{f.Name}");
            }
            Assert.IsEmpty(bad, "UI.Text 필드:\n" + string.Join("\n", bad));
        }

        private static List<string> ScanSources(Regex pattern, Func<string, bool> include)
        {
            string root = System.IO.Path.Combine(Application.dataPath, "CatMergeTown", "Scripts");
            return Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(include)
                .SelectMany(p => File.ReadAllLines(p).Select((line, i) => (p, i, line)))
                .Where(t => !t.line.TrimStart().StartsWith("//") && !t.line.TrimStart().StartsWith("///") && pattern.IsMatch(t.line))
                .Select(t => $"{t.p}:{t.i + 1}: {t.line.Trim()}")
                .ToList();
        }
    }
}
