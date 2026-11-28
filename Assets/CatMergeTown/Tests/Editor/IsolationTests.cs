using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 완료 기준: CatMergeTown 폴더의 스크립트가 기존 방치형 RPG 프로토타입 타입을 참조하지 않는다.
    /// 메커닉 §4: 새 씬·새 폴더, 기존 코드 재사용 없음.
    /// </summary>
    public class IsolationTests
    {
        private static readonly string[] OurAssemblies =
        {
            "CatMergeTown.Runtime",
            "CatMergeTown.Editor",
            "CatMergeTown.Tests.Editor",
        };

        // 기존 프로젝트 코드가 들어가는 기본 어셈블리 (프로토타입 포함)
        private static readonly string[] ForbiddenAssemblies =
        {
            "Assembly-CSharp",
            "Assembly-CSharp-Editor",
            "Assembly-CSharp-firstpass",
            "Assembly-CSharp-Editor-firstpass",
        };

        [Test]
        public void CatMergeTownAssemblies_DoNotReferenceProjectDefaultAssemblies()
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var name in OurAssemblies)
            {
                var asm = loaded.FirstOrDefault(a => a.GetName().Name == name);
                Assert.IsNotNull(asm, $"{name} 어셈블리가 로드되지 않았다");

                var refs = asm.GetReferencedAssemblies().Select(r => r.Name).ToArray();
                var bad = refs.Where(r => ForbiddenAssemblies.Contains(r)).ToArray();
                Assert.IsEmpty(bad, $"{name} 이(가) 기존 코드 어셈블리를 참조함: {string.Join(", ", bad)}");
            }
        }

        [Test]
        public void CatMergeTownSources_DoNotMentionPrototypeTypes()
        {
            // 기존 프로토타입 대표 타입·네임스페이스. 이 테스트 파일 자체는 검사에서 뺀다.
            var forbidden = new Regex(@"\b(IdleBalance|HeroDatabase|IdleRpg|ALBUSDEV|RPGStatSystem|CSVParse)\b");

            string root = Path.Combine(Application.dataPath, "CatMergeTown");
            var self = Path.GetFullPath(Path.Combine(root, "Tests", "Editor", "IsolationTests.cs"));

            var hits = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(p => !string.Equals(Path.GetFullPath(p), self, StringComparison.OrdinalIgnoreCase))
                .SelectMany(p => File.ReadAllLines(p)
                    .Select((line, i) => (p, i, line))
                    .Where(t => forbidden.IsMatch(t.line)))
                .Select(t => $"{t.p}:{t.i + 1}: {t.line.Trim()}")
                .ToArray();

            Assert.IsEmpty(hits, "프로토타입 타입 참조 발견:\n" + string.Join("\n", hits));
        }
    }
}
