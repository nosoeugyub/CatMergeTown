using CatMergeTown.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>화면 글자 번역 (12-29).</summary>
    public class LocTests
    {
        private const string Csv = "ko,en,source\n" +
            "부두,Dock,t\n목공소,Carpentry,t\n" +
            "{0}{j} 고치면 열려요,Repair {0} to unlock,t\n먼저 섬 홈에서 {0}부터!,Start with {0} on the island!,t\n" +
            "충전 중 {0},Recharging {0},t\n빈 번역,,t\n밀가루,Flour,t\n의자,Chair,t\n{0}일,Day {0},t\n배에 실을 {item:이} 필요하네.,I need {item} for the ship.,t\n";

        [TearDown]
        public void TearDown() => Loc.Use(null, null);

        [TestCase("부두", "Dock")]
        [TestCase("부두를 고치면 열려요", "Repair Dock to unlock")]
        [TestCase("부두를 고치면 열려요\n먼저 섬 홈에서 목공소부터!", "Repair Dock to unlock\nStart with Carpentry on the island!")]
        [TestCase("충전 중 1:05", "Recharging 1:05")]
        [TestCase("배에 실을 밀가루가 필요하네.", "I need some Flour for the ship.")]
        [TestCase("배에 실을 의자가 필요하네.", "I need a Chair for the ship.")]
        [TestCase("3일", "Day 3")]
        [TestCase("과일", "과일")]
        [TestCase("부두 <size=22><color=#B87800>1/3</color></size>", "Dock <size=22><color=#B87800>1/3</color></size>")]
        [TestCase("부두 · <sprite=0>+1 · 의자", "Dock · <sprite=0>+1 · Chair")]
        [TestCase("빈 번역", "빈 번역")]
        [TestCase("표에 없는 글자", "표에 없는 글자")]
        [TestCase("12/30", "12/30")]
        public void Table_TranslatesExactPatternAndLines(string ko, string expected) =>
            Assert.AreEqual(expected, LocTable.FromCsv(Csv).Translate(ko));

        [Test]
        public void EnglishTable_CoversPierHint_AndFontHasEveryGlyph()
        {
            var asset = Resources.Load<TextAsset>(Loc.ResourceFolder + Loc.English);
            Assert.IsNotNull(asset, "en.csv");
            var table = LocTable.FromCsv(asset.text);
            Assert.AreEqual("Restore Dock to unlock\nStart with Carpentry Shop on the island!",
                table.Translate("부두를 고치면 열려요\n먼저 섬 홈에서 목공소부터!"));
            var missing = new System.Collections.Generic.HashSet<char>();
            foreach (var r in CatMergeTown.Data.CsvTable.Parse("en", asset.text).Rows)
                foreach (char c in r.Get("en"))
                    if (!char.IsWhiteSpace(c) && !CmtText.Font.HasCharacter(c)) missing.Add(c);
            Assert.IsEmpty(missing, "폰트에 없는 글자: " + string.Join(" ", missing));
        }

        [Test]
        public void Typewriter_EnglishLongerThanKorean_RevealsEvenly()
        {
            Loc.Use(Loc.English, LocTable.FromCsv("ko,en,source\n가나다라마바사아자차,abcdefghijklmnopqrst,t\n"));
            var typer = new CatMergeTown.Dialogue.DialogueTypewriter(10f);
            typer.Begin("가나다라마바사아자차");
            typer.Tick(0.5f);
            Assert.AreEqual(10, typer.MaxVisibleCharacters, "시간이 절반이면 영어 글자도 절반");
            Loc.Use(Loc.Korean, null);
            typer.Begin("가나다라마바사아자차");
            typer.Tick(0.5f);
            Assert.AreEqual(5, typer.MaxVisibleCharacters);
        }

        [Test]
        public void Korean_AttachesNothing_English_ChangesOnlyWhatIsDrawn()
        {
            var a = new GameObject("LocKo", typeof(RectTransform));
            var b = new GameObject("LocEn", typeof(RectTransform));
            try
            {
                Loc.Use(Loc.Korean, null);
                Assert.IsNull(CmtText.Add(a, "부두", 24f, Color.white).textPreprocessor, "한국어 출시판은 그대로");
                Loc.Use(Loc.English, LocTable.FromCsv(Csv));
                var t = CmtText.Add(b, "부두", 24f, Color.white);
                Assert.IsNotNull(t.textPreprocessor);
                Assert.AreEqual("Dock", t.textPreprocessor.PreprocessText(t.text));
                Assert.AreEqual("부두", t.text, "원문(키)은 바뀌지 않는다");
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }
    }
}
