using CatMergeTown.Editor;
using CatMergeTown.Lobby;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-02 피드백: 섬 마을이 캐릭터 손그림 퀄리티를 못 따라감 → (5차) 섬 전체를 V01 아이소 마을과 같은 화풍으로 렌더(island_iso.py)하고,
    /// V01 복구 오브젝트·V02 복구 단계는 같은 카메라로 잘라 얹는다.
    /// </summary>
    public partial class LobbyTests
    {
        [Test]
        public void VillageArt_StageIndex_FollowsRestoreProgress()
        {
            Assert.AreEqual(0, LobbyLayout.StageIndex(3, 0, 6, false), "과제 0개 = 폐허");
            Assert.AreEqual(1, LobbyLayout.StageIndex(3, 1, 6, false), "일부 = 중간");
            Assert.AreEqual(1, LobbyLayout.StageIndex(3, 5, 6, false));
            Assert.AreEqual(2, LobbyLayout.StageIndex(3, 6, 6, false), "전부 = 복구 완료");
            Assert.AreEqual(0, LobbyLayout.StageIndex(3, 0, 0, false), "과제 없는 마을은 마을 완료 여부");
            Assert.AreEqual(2, LobbyLayout.StageIndex(3, 0, 0, true));
            Assert.AreEqual(0, LobbyLayout.StageIndex(1, 6, 6, true), "그림 한 장이면 그대로");
        }

        [Test]
        public void LobbySetup_LinksVillageArtStages_ForV02()
        {
            var layout = CatMergeTownLobbySceneSetup.EnsureLayout(false);
            var art = layout.GetVillageArt("V02");
            Assert.IsNotNull(art, "V02 섬 위 손그림");
            Assert.AreEqual(3, art.stages.Count, "V02 폐허·중간·완료 3단계");
            foreach (var s in art.stages) Assert.IsNotNull(s, "V02 단계 그림");
            Assert.AreEqual(layout.GetPin("V02").mapPosition, art.mapPosition, "그림 중심 = 핀 자리");
        }

        /// <summary>12-02 3차: V01 = 가십하버식 아이소 마을 — 배경 1장 + 홈 과제마다 파손/복구 오브젝트 그림.</summary>
        [Test]
        public void LobbySetup_LinksIsoVillageObjects_ForV01()
        {
            var layout = CatMergeTownLobbySceneSetup.EnsureLayout(false);
            var art = layout.GetVillageArt("V01");
            Assert.IsNotNull(art, "V01 섬 위 마을 그림");
            Assert.AreEqual(1, art.stages.Count, "배경 1장");
            Assert.IsNotNull(art.stages[0]);
            Assert.AreEqual(layout.GetPin("V01").mapPosition, art.mapPosition, "그림 중심 = 핀 자리");
            var home = layout.GetHome("V01");
            Assert.IsNotNull(home);
            foreach (var t in home.tasks)
            {
                var obj = art.objects.Find(o => o.taskId == t.taskId);
                Assert.IsNotNull(obj, t.taskId + " 복구 오브젝트");
                Assert.IsNotNull(obj.broken, t.taskId + " 파손 그림");
                Assert.IsNotNull(obj.repaired, t.taskId + " 복구 그림");
                Assert.IsTrue(obj.rect.xMin >= 0f && obj.rect.yMin >= 0f && obj.rect.xMax <= 1f && obj.rect.yMax <= 1f, t.taskId + " 자리는 그림 안");
                // 퀘스트 말풍선은 마을 그림 안에 선다
                var lo = art.ArtToMap(Vector2.zero);
                var hi = art.ArtToMap(Vector2.one);
                Assert.IsTrue(t.mapPosition.x > lo.x && t.mapPosition.x < hi.x && t.mapPosition.y > lo.y && t.mapPosition.y < hi.y, t.taskId + " 말풍선 자리");
            }
        }

        /// <summary>12-02 4차: 주민은 돌아다니지 않고 자기 건물 문 앞(마을 그림 안)에 가만히 선다.</summary>
        [Test]
        public void LobbySetup_V01Residents_StandStillInsideVillage()
        {
            var layout = CatMergeTownLobbySceneSetup.EnsureLayout(false);
            var art = layout.GetVillageArt("V01");
            var lo = art.ArtToMap(Vector2.zero);
            var hi = art.ArtToMap(Vector2.one);
            int n = 0;
            foreach (var r in layout.residents)
            {
                Assert.AreEqual(0f, r.wander, r.npcId + " 제자리");
                if (r.villageId != "V01") continue;
                n++;
                Assert.IsTrue(r.mapPosition.x > lo.x && r.mapPosition.x < hi.x && r.mapPosition.y > lo.y && r.mapPosition.y < hi.y, r.npcId + " 마을 안");
            }
            Assert.AreEqual(4, n, "V01 주민 4명");
        }

        [Test]
        public void IsoStandeeHeight_MakesCharacterDoorHigh()
        {
            Assert.AreEqual(0.0075f * CatMergeTownLobbySceneSetup.StandeePadding, CatMergeTownLobbySceneSetup.IsoStandeeHeight(0.12f, 0.0625f, 0.02f), 1e-5f, "캐릭터 키 = 그림 너비 × 그림 안 문 높이 비율 × 여백");
            Assert.AreEqual(0.05f, CatMergeTownLobbySceneSetup.IsoStandeeHeight(0.3f, 0.5f, 0.02f), 1e-5f, "상한");
            Assert.AreEqual(0.02f, CatMergeTownLobbySceneSetup.IsoStandeeHeight(0.12f, 0f, 0.02f), 1e-5f, "비율 없으면 그대로");
        }

        [Test]
        public void LobbySetup_V01_CharacterMatchesBuildingScale()
        {
            var layout = CatMergeTownLobbySceneSetup.EnsureLayout(false);
            var art = layout.GetVillageArt("V01");
            float ratio = art.width / layout.standeeHeight;
            Assert.That(ratio, Is.InRange(12f, 24f), "마을 그림 너비 ≈ 캐릭터 키의 12~24배 (집 한 채 ≈ 캐릭터 2.5~3배)");
            Assert.AreEqual(CatMergeTownLobbySceneSetup.IsoMapZoomFor(layout.standeeHeight), layout.mapZoom, 1e-4f, "작아진 캐릭터를 지도 배율로 보탠다");
            Assert.AreEqual(CatMergeTownLobbySceneSetup.StandeeScreenFrac, layout.standeeHeight * layout.mapZoom, 1e-3f, "캐릭터가 화면에서 늘 같은 크기");
        }

        /// <summary>12-02 5차: 핀 20개·V01/V02 그림 자리 = 지도 렌더가 쓴 lobby_world.json 과 같다.</summary>
        [Test]
        public void LobbySetup_Pins_FollowMapRender()
        {
            var layout = CatMergeTownLobbySceneSetup.EnsureLayout(false);
            for (int i = 1; i <= 20; i++)
            {
                var pin = layout.GetPin($"V{i:00}");
                Assert.IsNotNull(pin, $"V{i:00} 핀");
                Assert.IsTrue(pin.mapPosition.x > 0.02f && pin.mapPosition.x < 0.98f && pin.mapPosition.y > 0.02f && pin.mapPosition.y < 0.98f, $"V{i:00} 지도 안");
            }
            var v02 = layout.GetVillageArt("V02");
            Assert.Greater(v02.aspect, 0.3f, "V02 그림 비율");
            foreach (var r in layout.residents)
            {
                if (r.villageId != "V02") continue;
                var lo = v02.ArtToMap(Vector2.zero);
                var hi = v02.ArtToMap(Vector2.one);
                Assert.IsTrue(r.mapPosition.x > lo.x && r.mapPosition.x < hi.x && r.mapPosition.y > lo.y && r.mapPosition.y < hi.y, r.npcId + " V02 그림 안 (자기 집 앞)");
            }
        }

        [Test]
        public void VillageArt_ArtToMap_UsesWidthAndAspect()
        {
            var a = new LobbyLayout.VillageArt { mapPosition = new Vector2(0.5f, 0.3f), width = 0.1f, aspect = 2f };
            Assert.AreEqual(new Vector2(0.5f, 0.3f), a.ArtToMap(new Vector2(0.5f, 0.5f)));
            var lo = a.ArtToMap(Vector2.zero);
            Assert.AreEqual(0.45f, lo.x, 1e-5f);
            Assert.AreEqual(0.2f, lo.y, 1e-5f, "높이 = 너비 × 비율");
        }
    }
}
