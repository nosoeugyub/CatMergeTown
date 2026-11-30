using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-077 완료 기준:
    /// 1. 실패한 테스트마다 원인 작업 ID 가 붙는다 → 모든 테스트 클래스가 V02TestOwnership 표에 작업 ID 와 함께 있다.
    /// 2. 기기 점검표에 시작 시퀀스·폰트·앵커링·스프라이트·배경·사운드 6개 영역이 있고, 항목마다 확인 방법·기대 결과가 있다.
    /// 3. 에디터 자동 확인 항목(§2)과 기기 사람 확인 항목(§3)이 나뉘어 있다.
    /// </summary>
    public class V02IntegrationCheckTests
    {
        private static readonly V02Area[] SixAreas =
        {
            V02Area.시작시퀀스, V02Area.폰트, V02Area.앵커링, V02Area.스프라이트, V02Area.배경, V02Area.사운드,
        };

        private static readonly Regex TaskIdRx = new Regex(@"^T-\d{3}([·]T-\d{3})*$");

        // ───────── 1. 원인 작업 ID ─────────

        [Test]
        public void EveryTestClass_HasOwner_WithTaskId()
        {
            var fixtures = V02TestOwnership.AllFixtureNames().ToList();
            Assert.Greater(fixtures.Count, 40, "테스트 클래스를 찾지 못했다");
            var missing = fixtures.Where(f => !V02TestOwnership.ByClass.ContainsKey(f)).ToList();
            CollectionAssert.IsEmpty(missing, "V02TestOwnership.ByClass 에 없는 테스트 클래스 (영역·원인 작업 ID 를 추가)");
            var badIds = V02TestOwnership.ByClass.Where(kv => !TaskIdRx.IsMatch(kv.Value.TaskIds)).Select(kv => kv.Key + "=" + kv.Value.TaskIds).ToList();
            CollectionAssert.IsEmpty(badIds, "작업 ID 형식은 T-000 또는 T-000·T-000");
        }

        [Test]
        public void OwnerTable_HasNoClassThatDoesNotExist()
        {
            var fixtures = new HashSet<string>(V02TestOwnership.AllFixtureNames());
            var stale = V02TestOwnership.ByClass.Keys.Where(k => !fixtures.Contains(k)).ToList();
            CollectionAssert.IsEmpty(stale, "표에 있지만 테스트 클래스가 없다 (이름 바뀜·삭제)");
        }

        [Test]
        public void EverySixArea_HasAtLeastOneTestClass()
        {
            foreach (var a in SixAreas)
                Assert.IsTrue(V02TestOwnership.ByClass.Values.Any(o => o.Area == a), $"{V02TestOwnership.AreaTitle(a)} 영역 테스트 없음");
        }

        [Test]
        public void Summary_PassAll_SaysPass_AndGroupsByArea()
        {
            var leaves = new List<V02CheckRecorder.Leaf>
            {
                new V02CheckRecorder.Leaf("KoreanFontTests", "A", "Passed", ""),
                new V02CheckRecorder.Leaf("SoundConnectionTests", "B", "Passed", ""),
            };
            string s = V02CheckRecorder.BuildSummary(leaves, "stamp");
            StringAssert.Contains("전체 2 / 통과 2 / 실패 0", s);
            StringAssert.Contains("**통과** (실패 0개)", s);
            StringAssert.Contains("| 폰트 | KoreanFontTests | 1 | 1 | 0 | 0 |", s);
            StringAssert.Contains("| 사운드 | SoundConnectionTests | 1 | 1 | 0 | 0 |", s);
        }

        [Test]
        public void Summary_Failure_ListsCauseTaskId()
        {
            var leaves = new List<V02CheckRecorder.Leaf>
            {
                new V02CheckRecorder.Leaf("TextOverflowTests", "AugmentCards_Fit", "Failed", "넘침 | 카드"),
                new V02CheckRecorder.Leaf("BoardBackgroundTests", "X", "Passed", ""),
                new V02CheckRecorder.Leaf("UnknownTests", "Y", "Failed", "?"),
            };
            string s = V02CheckRecorder.BuildSummary(leaves, "stamp");
            StringAssert.Contains("**실패 2개**", s);
            StringAssert.Contains("| `TextOverflowTests.AugmentCards_Fit` | 폰트 | T-052 | 넘침 \\| 카드 |", s);
            StringAssert.Contains("| `UnknownTests.Y` | 그 밖 (게임 시스템·화면) | 미지정 |", s);
        }

        // ───────── 2·3. 점검표 문서 ─────────

        private static string[] DocLines()
        {
            Assert.IsTrue(File.Exists(V02CheckRecorder.ChecklistPath), "점검표 없음: " + V02CheckRecorder.ChecklistPath);
            return File.ReadAllText(V02CheckRecorder.ChecklistPath).Replace("\r\n", "\n").Split('\n');
        }

        /// <summary>"## N." 로 시작하는 절의 줄들 (다음 "## " 전까지).</summary>
        private static List<string> Section(string[] lines, string prefix)
        {
            int start = Array.FindIndex(lines, l => l.StartsWith(prefix, StringComparison.Ordinal));
            Assert.GreaterOrEqual(start, 0, "점검표에 절이 없음: " + prefix);
            var result = new List<string>();
            for (int i = start + 1; i < lines.Length && !lines[i].StartsWith("## ", StringComparison.Ordinal); i++) result.Add(lines[i]);
            return result;
        }

        private static List<string[]> Rows(IEnumerable<string> lines) =>
            lines.Where(l => l.StartsWith("|", StringComparison.Ordinal) && !l.StartsWith("|---", StringComparison.Ordinal))
                 .Select(l => l.Split('|').Select(c => c.Trim()).ToArray())
                 .ToList();

        [Test]
        public void Checklist_EditorAndDeviceSections_AreSeparate_AndSummaryBlockExists()
        {
            var lines = DocLines();
            string text = string.Join("\n", lines);
            Section(lines, "## 2. 에디터에서 확인한 항목");
            Section(lines, "## 3. 기기 점검표");
            Section(lines, "## 4. 발견한 문제 목록");
            StringAssert.Contains("<!-- QA-AUTO:" + V02CheckRecorder.BlockKey + " -->", text);
            StringAssert.Contains("<!-- /QA-AUTO:" + V02CheckRecorder.BlockKey + " -->", text);
            StringAssert.Contains("16:9", text);
            StringAssert.Contains("20:9", text);
        }

        [Test]
        public void Checklist_DeviceSection_HasSixAreas_EachRowHasMethodAndExpected()
        {
            var device = Section(DocLines(), "## 3. 기기 점검표");
            foreach (var area in SixAreas)
            {
                string title = V02TestOwnership.AreaTitle(area);
                int h = device.FindIndex(l => Regex.IsMatch(l, @"^### 3-\d+\. " + Regex.Escape(title)));
                Assert.GreaterOrEqual(h, 0, $"기기 점검표에 '{title}' 영역 제목이 없다");
                var block = device.Skip(h + 1).TakeWhile(l => !l.StartsWith("### ", StringComparison.Ordinal)).ToList();
                var rows = Rows(block);
                Assert.GreaterOrEqual(rows.Count, 2, $"'{title}' 표가 없다");
                var header = rows[0];
                CollectionAssert.IsSubsetOf(new[] { "항목", "확인 방법", "기대 결과", "16:9", "20:9" }, header, $"'{title}' 표 머리");
                int method = Array.IndexOf(header, "확인 방법"), expected = Array.IndexOf(header, "기대 결과");
                foreach (var r in rows.Skip(1))
                {
                    Assert.IsNotEmpty(r[method], $"'{title}' {r[1]} 확인 방법 빈칸");
                    Assert.IsNotEmpty(r[expected], $"'{title}' {r[1]} 기대 결과 빈칸");
                }
            }
        }

        [Test]
        public void Checklist_DeviceSection_CoversRequiredItems()
        {
            string device = string.Join("\n", Section(DocLines(), "## 3. 기기 점검표"));
            // 작업 결과물 항목: 로딩→검증→터치 시작, 폰트 깨짐, 노치·세이프에어리어, 글자 넘침, 스프라이트 늘어짐, 보드 배경, BGM·SFX·음소거
            foreach (var key in new[] { "로딩", "검증", "터치", "깨짐", "노치", "세이프에어리어", "넘침", "늘어", "보드 배경", "BGM", "SFX", "음소거" })
                StringAssert.Contains(key, device, "기기 점검표에 없는 항목: " + key);
        }

        [Test]
        public void Checklist_EditorSection_TestClassesExist_InMatchingArea_AndCoverSixAreas()
        {
            var editor = Section(DocLines(), "## 2. 에디터에서 확인한 항목");
            var rows = Rows(editor).Skip(1).ToList();
            var fixtures = new HashSet<string>(V02TestOwnership.AllFixtureNames());
            var seenAreas = new HashSet<string>();
            foreach (var r in rows)
            {
                string area = r[1];
                seenAreas.Add(area);
                var classes = Regex.Matches(r[3], "`(\\w+)`").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                Assert.IsNotEmpty(classes, $"§2 '{area}' 줄에 테스트 클래스가 없다");
                foreach (var c in classes)
                {
                    Assert.IsTrue(fixtures.Contains(c), $"§2 에 적힌 테스트 클래스가 없다: {c}");
                    Assert.AreEqual(area, V02TestOwnership.AreaTitle(V02TestOwnership.Of(c).Area), $"{c} 영역이 표와 다르다");
                }
                Assert.IsTrue(Regex.IsMatch(r[4], @"T-\d{3}"), $"§2 '{area}' 줄에 원인 작업 ID 가 없다");
            }
            foreach (var a in SixAreas)
                CollectionAssert.Contains(seenAreas, V02TestOwnership.AreaTitle(a), "§2 에 영역이 없다");
        }
    }
}
