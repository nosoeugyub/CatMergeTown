using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-099 수정 2차: 자동 에디터 플레이(CatMergeTownFirstFlowAutoPlay)가 점검표 §3-7 을 올바르게 채우는지.
    /// 실제 점검표 파일 내용을 읽어 메모리에서만 바꿔 본다 (파일은 바꾸지 않는다).
    /// </summary>
    public partial class OpeningBoardHandoffTests
    {
        private static string ChecklistText()
        {
            string path = Path.Combine(Application.dataPath, CatMergeTownFirstFlowAutoPlay.ChecklistRelPath);
            Assert.IsTrue(File.Exists(path), path);
            return File.ReadAllText(path);
        }

        private static string RowOf(string md, string id) =>
            md.Replace("\r\n", "\n").Split('\n').FirstOrDefault(l => l.StartsWith("| " + id + " |") && l.Split('|').Length >= 10);

        [Test]
        public void FirstFlowAutoPlay_Checklist_HasEveryRowAndAutoBlock()
        {
            string md = ChecklistText();
            foreach (var id in CatMergeTownFirstFlowAutoPlay.ItemIds)
            {
                var row = RowOf(md, id);
                Assert.IsNotNull(row, $"점검표 §3-7 에 {id} 줄이 있다");
                Assert.AreEqual(10, row.Split('|').Length, $"{id}: 칸 8개 (# · 항목 · 확인 방법 · 기대 결과 · 자동 · 에디터 · 16:9 · 20:9)");
            }
            int b = md.IndexOf(CatMergeTownFirstFlowAutoPlay.BlockBegin);
            int e = md.IndexOf(CatMergeTownFirstFlowAutoPlay.BlockEnd);
            Assert.GreaterOrEqual(b, 0, "QA-AUTO:T099-FIRSTFLOW 시작 표시");
            Assert.Greater(e, b, "QA-AUTO:T099-FIRSTFLOW 끝 표시");
        }

        [Test]
        public void FirstFlowAutoPlay_ApplyToChecklist_ChangesOnlyEditorColumnAndAutoBlock()
        {
            string md = ChecklistText();
            var summary = new Dictionary<string, (bool ok, string note)>();
            foreach (var id in CatMergeTownFirstFlowAutoPlay.ItemIds) summary[id] = (id != "N-6", id == "N-6" ? "손가락 | 위치" : "");
            string block = CatMergeTownFirstFlowAutoPlay.BuildBlock(summary, "2026-12-02 10:00", true);
            string outMd = CatMergeTownFirstFlowAutoPlay.ApplyToChecklist(md, summary, "2026-12-02 10:00", block);

            foreach (var id in CatMergeTownFirstFlowAutoPlay.ItemIds)
            {
                var before = RowOf(md, id).Split('|');
                var after = RowOf(outMd, id).Split('|');
                Assert.AreEqual(before.Length, after.Length, id);
                for (int i = 0; i < before.Length; i++)
                {
                    if (i == 6)
                        Assert.AreEqual(id == "N-6" ? " 자동 X (2026-12-02) " : " 자동 O (2026-12-02) ", after[i], $"{id} 에디터 칸");
                    else
                        Assert.AreEqual(before[i], after[i], $"{id} {i}번 칸은 그대로");
                }
            }
            StringAssert.Contains("N-1~N-11: 통과 10 / 11", outMd);
            StringAssert.Contains("| N-6 | 자동 X | 손가락 / 위치 |", outMd.Replace("\r\n", "\n"), "실패 내용의 | 는 표를 깨지 않게 바꾼다");
            // 자동 칸 안의 "아직 실행 기록 없음" 만 바뀐다 (§3-7 설명 문장에도 같은 말이 있어 칸 안만 본다)
            int bb = outMd.IndexOf(CatMergeTownFirstFlowAutoPlay.BlockBegin);
            int be = outMd.IndexOf(CatMergeTownFirstFlowAutoPlay.BlockEnd);
            Assert.Greater(be, bb);
            string autoBlock = outMd.Substring(bb, be - bb);
            StringAssert.DoesNotContain("아직 실행 기록 없음", autoBlock);
            StringAssert.DoesNotContain("\r\r", outMd, "줄바꿈이 겹치지 않는다");

            // 표·자동 칸 밖은 그대로 (줄 수만 자동 칸 길이만큼 다를 수 있다)
            int cut = md.IndexOf("## 4. 발견한 문제 목록");
            Assert.Greater(cut, 0);
            StringAssert.EndsWith(md.Substring(cut), outMd, "§4 이후는 바뀌지 않는다");

            // 두 번 적용해도 같은 결과 (다시 실행해도 칸이 쌓이지 않는다)
            Assert.AreEqual(outMd, CatMergeTownFirstFlowAutoPlay.ApplyToChecklist(outMd, summary, "2026-12-02 10:00", block));
        }
    }
}
