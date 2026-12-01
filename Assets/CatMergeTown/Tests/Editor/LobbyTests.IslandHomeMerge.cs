using CatMergeTown.Lobby;
using CatMergeTown.Save;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-096: 섬 홈 오른쪽 아래 [머지] 버튼 → 지금 마을의 머지 보드.
    /// - 버튼이 SafeArea(노치·홈 바를 뺀 영역) 안 오른쪽 아래에 있다.
    /// - 버튼 클릭 한 번 = 지금 마을 보드 진입 요청 한 번. 핀으로는 들어가지 않는다.
    /// </summary>
    public partial class LobbyTests
    {
        private static readonly Vector2 PhoneScreen = new Vector2(1080f, 2400f);
        // 노치 폰 흉내: 위 110px(노치), 아래 90px(홈 바), 좌우 40px(둥근 모서리)
        private static readonly Rect NotchSafeArea = new Rect(40f, 90f, 1000f, 2200f);

        /// <summary>로비(섬 홈)를 SafeArea 에 맞추고 [머지]·골드 층을 붙여 연다.</summary>
        private LobbyQuestLayer OpenIslandHome(Session s, Rect safeArea)
        {
            var rootRt = (RectTransform)s.Root.transform;
            rootRt.sizeDelta = PhoneScreen;
            var lobbyGo = s.Lobby.gameObject;
            var fitter = lobbyGo.AddComponent<SafeAreaFitter>(); // 씬처럼 로비 화면 루트에 SafeAreaFitter (T-047)
            fitter.ApplySafeArea(safeArea, PhoneScreen);

            _layout.pinsEnterVillage = false; // 섬 홈: 핀으로 들어가지 않는다
            s.Lobby.ShowOnStart();
            var quest = lobbyGo.AddComponent<LobbyQuestLayer>();
            quest.Init(s.Lobby);
            return quest;
        }

        [Test]
        public void IslandHome_MergeButton_IsInsideSafeArea_BottomRight()
        {
            var s = Launch(new MemorySaveStorage());
            var quest = OpenIslandHome(s, NotchSafeArea);

            var btn = s.Lobby.MergeButton;
            Assert.IsNotNull(btn, "[머지] 버튼이 만들어졌다");
            Assert.AreSame(quest.MergeButton, btn);

            var r = SafeAreaMath.RectIn((RectTransform)btn.transform, (RectTransform)s.Root.transform);
            Assert.Greater(r.width, 0f);
            Assert.Greater(r.height, 0f);
            Assert.IsTrue(SafeAreaMath.Contains(NotchSafeArea, r), $"SafeArea {NotchSafeArea} 안에 있어야 한다: {r}");
            Assert.Greater(r.xMin, NotchSafeArea.center.x, "오른쪽 절반");
            Assert.Less(r.yMax, NotchSafeArea.yMin + NotchSafeArea.height * 0.25f, "아래 1/4");
            Assert.Greater(r.xMax, NotchSafeArea.xMax - NotchSafeArea.width * 0.1f, "오른쪽 끝 가까이");
            Assert.Less(r.yMin, NotchSafeArea.yMin + NotchSafeArea.height * 0.1f, "아래 끝 가까이");

            // 노치 없는 화면에서도 같은 자리 (오른쪽 아래)
            s.Lobby.GetComponent<SafeAreaFitter>().ApplySafeArea(new Rect(Vector2.zero, PhoneScreen), PhoneScreen);
            var full = SafeAreaMath.RectIn((RectTransform)btn.transform, (RectTransform)s.Root.transform);
            Assert.Greater(full.xMin, PhoneScreen.x * 0.5f);
            Assert.Less(full.yMax, PhoneScreen.y * 0.25f);
        }

        [Test]
        public void ShippedLobbyLayout_MergeButtonAnchors_AreBottomRightInsideSafeArea()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<LobbyLayout>("Assets/CatMergeTown/Data/LobbyLayout.asset");
            Assert.IsNotNull(shipped);
            Assert.IsFalse(shipped.pinsEnterVillage, "섬 홈: 핀으로 마을에 들어가지 않는다");
            var min = shipped.mergeButtonAnchorMin;
            var max = shipped.mergeButtonAnchorMax;
            Assert.IsTrue(min.x >= 0.5f && max.x <= 1f && min.x < max.x, $"오른쪽 (SafeArea 안): {min}~{max}");
            Assert.IsTrue(min.y >= 0f && max.y <= 0.25f && min.y < max.y, $"아래 (SafeArea 안): {min}~{max}");
        }

        [Test]
        public void IslandHome_ClickMerge_SendsOneEnterRequest_ForCurrentVillage()
        {
            var s = Launch(new MemorySaveStorage());
            CompleteVillage(s, Village1);
            s.Lobby.TapSkip();
            // 마을 완료 뒤 보드 모델은 남아 있되 내용물만 비워진다 (VillageDataCleaner). 마을 2 보드는 아직 열리지 않았다.
            Assert.AreNotEqual(Village2, s.View.VillageId, "[머지] 전에는 마을 2 보드가 아니다");
            Assert.IsNull(s.Screen.Orders, "[머지] 전에는 주문이 없다");

            OpenIslandHome(s, NotchSafeArea);
            Assert.IsTrue(s.Lobby.IsShown);
            Assert.AreEqual(Village2, s.Lobby.CurrentVillageId, "지금 마을 = 마을 2");
            Assert.IsFalse(s.Lobby.TapPin(Village2), "섬 홈에서는 핀으로 들어가지 않는다");
            Assert.IsTrue(s.Lobby.IsShown);

            int requested = 0, entered = 0;
            string requestedId = null;
            s.Lobby.MergeRequested += id => { requested++; requestedId = id; };
            s.Lobby.VillageEntered += _ => entered++;

            s.Lobby.MergeButton.onClick.Invoke(); // [머지] 클릭

            Assert.AreEqual(1, requested, "보드 진입 요청 한 번");
            Assert.AreEqual(Village2, requestedId);
            Assert.AreEqual(1, entered);
            Assert.IsFalse(s.Lobby.IsShown, "보드가 열리면 섬 홈을 닫는다");
            Assert.AreEqual(Village2, s.View.VillageId, "지금 마을 보드");
            Assert.IsNotNull(s.Screen.Orders);
            Assert.AreEqual(Village2, s.Screen.Orders.VillageId);
        }

        [Test]
        public void IslandHome_FirstRun_ClickMerge_OpensVillage1Board()
        {
            var s = Launch(new MemorySaveStorage());
            OpenIslandHome(s, NotchSafeArea);
            Assert.AreEqual(Village1, s.Lobby.CurrentVillageId);

            int requested = 0;
            s.Lobby.MergeRequested += id => { requested++; Assert.AreEqual(Village1, id); };
            s.Lobby.MergeButton.onClick.Invoke();

            Assert.AreEqual(1, requested);
            Assert.IsFalse(s.Lobby.IsShown);
            Assert.AreEqual(Village1, s.View.VillageId);
        }
    }
}
