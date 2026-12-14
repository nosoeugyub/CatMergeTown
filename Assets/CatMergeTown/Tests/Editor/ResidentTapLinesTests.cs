using System.IO;
using System.Linq;
using CatMergeTown.Dialogue;
using CatMergeTown.Lobby;
using NUnit.Framework;

namespace CatMergeTown.Tests
{
    /// <summary>12-14 성엽님: 거북이를 눌렀는데 "냥냥" → 주민 터치 한마디는 그 동물·역할에 맞게.</summary>
    public class ResidentTapLinesTests
    {
        private static DialogueDatabase LoadNpcs() =>
            DialogueDatabase.FromCsv(File.ReadAllText("Assets/CatMergeTown/Data/Tables/npcs.csv"), "village_id,order_no,npc_id,request,thanks\n");

        [Test]
        public void EveryResident_HasOwnLines()
        {
            foreach (var npc in LoadNpcs().Npcs)
            {
                Assert.IsTrue(ResidentTapLines.ByNpc.ContainsKey(npc.NpcId), $"{npc.NpcId} {npc.Name} 터치 대사 없음");
                Assert.GreaterOrEqual(ResidentTapLines.For(npc.NpcId).Length, 3, npc.NpcId);
            }
        }

        [Test]
        public void OnlyCats_SayNyang()
        {
            foreach (var npc in LoadNpcs().Npcs.Where(n => n.Species != "고양이"))
                foreach (var line in ResidentTapLines.For(npc.NpcId).Concat(ResidentTapLines.ForVisitor(npc.NpcId)))
                    StringAssert.DoesNotContain("냥", line, $"{npc.NpcId} {npc.Name}({npc.Species}): {line}");
            StringAssert.Contains("느릿", ResidentTapLines.For("N04")[0], "거북 이장은 느릿느릿");
        }

        [Test]
        public void Fallback_HasNoNyang()
        {
            foreach (var line in ResidentTapLines.Fallback.Concat(ResidentTapLines.VisitorExtra))
                StringAssert.DoesNotContain("냥", line);
        }
    }
}
