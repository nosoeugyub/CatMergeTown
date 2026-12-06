using CatMergeTown.Dialogue;
using CatMergeTown.Lobby;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-097: 섬 홈 튜토리얼 — 첫 마을(무너진 집터)을 비추고 대사(터치) 뒤 [머지] 만 누르게 안내 → 보드 등장 뒤 마을 1 튜토리얼 첫 단계.
    /// </summary>
    public partial class LobbyTests
    {
        private const string TestTaskId = "t097_test_task";

        private sealed class IslandRig
        {
            public Session S;
            public LobbyQuestLayer Quest;
            public IslandHomeTutorialView View;
            public TutorialGuideView Guide;
        }

        /// <summary>마을 1 보드 튜토리얼 안내 화면 (씬처럼 캔버스 아래).</summary>
        private static TutorialGuideView AddGuide(Session s)
        {
            var go = new GameObject("Tutorial", typeof(RectTransform));
            go.transform.SetParent(s.Root.transform, false);
            var guide = go.AddComponent<TutorialGuideView>();
            guide.Controller = s.Screen;
            guide.Subscribe();
            return guide;
        }

        /// <summary>섬 홈을 열고 퀘스트 층·섬 홈 튜토리얼을 붙인다 (플레이 중 LobbyScreenView.Attach 와 같은 순서).</summary>
        private IslandRig OpenIslandHomeWithTutorial(Session s, TutorialGuideView guide, Vector2? cameraBefore = null)
        {
            // 섬 위 복구 퀘스트 하나 (입력 막기 확인용)
            if (_layout.GetHome(Village1) == null)
            {
                var home = new LobbyLayout.VillageHome { villageId = Village1 };
                home.tasks.Add(new LobbyLayout.HomeTask { taskId = TestTaskId, title = "집터", cost = 1, mapPosition = Pin1 });
                _layout.homes.Add(home);
            }
            var quest = OpenIslandHome(s, NotchSafeArea);
            if (cameraBefore.HasValue) s.Lobby.FocusCamera(cameraBefore.Value);
            var view = s.Lobby.gameObject.AddComponent<IslandHomeTutorialView>();
            view.Guide = guide;
            view.Init(s.Lobby);
            return new IslandRig { S = s, Quest = quest, View = view, Guide = guide };
        }

        private static void TapThroughDialogue(IslandHomeTutorialView view)
        {
            int guard = 0;
            while (view.Step == IslandHomeStep.Dialogue && guard++ < 20)
            {
                var r = view.Tap();
                Assert.AreNotEqual(DialogueTapResult.None, r, "대사 단계에서는 터치를 받는다");
            }
            Assert.AreEqual(IslandHomeStep.PressMerge, view.Step, "대사 뒤 [머지] 안내");
        }

        [Test]
        public void IslandTutorial_FirstRun_CameraGoesToFirstVillage_AndGuideStarts()
        {
            var s = Launch(new MemorySaveStorage());
            var guide = AddGuide(s);
            Assert.AreEqual(TutorialStep.OrderIntro, guide.Flow.Step, "마을 1 보드 튜토리얼은 시작 전 단계");

            var rig = OpenIslandHomeWithTutorial(s, guide, cameraBefore: new Vector2(0.9f, 0.9f));
            var view = rig.View;
            var script = view.Script;

            Assert.AreEqual(Village1, s.Lobby.CurrentVillageId);
            AssertNear(Pin1, s.Lobby.CameraPosition, "카메라가 첫 마을(무너진 집터) 위치로 간다");
            Assert.AreEqual(IslandHomeStep.Dialogue, view.Step, "안내 단계 시작");
            Assert.IsTrue(view.IsOverlayVisible);
            Assert.IsTrue(view.IsPinpointVisible, "첫 번째 핀포인트 강조");
            AssertNear(Pin1, view.PinpointMapPosition, "핀포인트 = 첫 마을");
            Assert.AreEqual(script.islandLines[0].speaker, view.ShownSpeaker);
            Assert.AreEqual(script.islandLines[0].text, view.ShownText);
            Assert.IsFalse(view.IsFingerVisible, "대사 중에는 손가락이 없다");
            Assert.AreEqual(IslandHomeStep.Dialogue, (IslandHomeStep)s.Boot.Save.Data.islandTutorialStep, "진행 저장");

            guide.Tick(0.1f);
            Assert.IsFalse(guide.IsOverlayVisible, "섬 홈 안내 중에는 보드 튜토리얼 안내를 잡아 둔다");
        }

        [Test]
        public void IslandTutorial_Dialogue_ShowsSpeakerPortrait()
        {
            // 12-06: 대사 상자만 나오던 것 → 말하는 캐릭터(나비·모카) 반신 그림도 함께
            var s = Launch(new MemorySaveStorage());
            var rig = OpenIslandHomeWithTutorial(s, AddGuide(s));
            var view = rig.View;
            var script = view.Script;
            var tex = new Texture2D(4, 4);
            var navi = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            var moka = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            var set = ScriptableObject.CreateInstance<CatMergeTown.Opening.CharacterSpriteSet>();
            set.characters.Add(new CatMergeTown.Opening.CharacterSpriteSet.Entry { characterId = "N09", displayName = "나비", normal = navi });
            set.characters.Add(new CatMergeTown.Opening.CharacterSpriteSet.Entry { characterId = "PC01", displayName = "모카", normal = moka });
            try
            {
                view.Characters = set;
                view.Refresh();
                Assert.AreEqual("나비", view.ShownSpeaker);
                Assert.AreSame(navi, view.ShownPortrait, "첫 줄 = 나비 그림");

                int guard = 0;
                while (view.ShownSpeaker == "나비" && view.Step == IslandHomeStep.Dialogue && guard++ < 10) view.Tap();
                Assert.AreEqual("모카", view.ShownSpeaker);
                Assert.AreSame(moka, view.ShownPortrait, "둘째 줄 = 모카 그림");

                TapThroughDialogue(view);
                Assert.IsNull(view.ShownPortrait, "[머지] 안내 때는 그림 없음");
            }
            finally
            {
                Object.DestroyImmediate(set);
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void IslandTutorial_GuideStep_BlocksEverythingButMerge()
        {
            var s = Launch(new MemorySaveStorage());
            var guide = AddGuide(s);
            var rig = OpenIslandHomeWithTutorial(s, guide);
            var view = rig.View;
            s.Screen.Gold.Add(100); // 퀘스트를 복구할 수 있는 골드

            // 대사 중: [머지] 도 아직 눌리지 않는다 (대사부터 넘긴다)
            s.Lobby.MergeButton.onClick.Invoke();
            Assert.IsTrue(s.Lobby.IsShown, "대사 중 [머지] 는 막힌다");
            Assert.IsFalse(s.Lobby.MergeButton.interactable);
            Assert.IsTrue(view.IsBlockerActive, "화면 전체 덮개");

            TapThroughDialogue(view);

            // [머지] 안내: 손가락이 [머지] 를 가리키고, [머지] 만 덮개 위로 올라온다
            Assert.IsTrue(view.IsFingerVisible, "손가락 표시");
            Assert.IsTrue(view.IsBlockerActive, "덮개가 나머지 입력을 받는다");
            Assert.AreEqual(s.Lobby.RootRect.childCount - 1, view.OverlayRect.GetSiblingIndex(), "덮개는 섬 홈 맨 위 (지도·핀·퀘스트·골드 위)");
            Assert.IsTrue(view.IsMergeButtonRaised, "[머지] 만 덮개 위");
            Assert.Greater(view.RaisedMergeSortingOrder, s.Lobby.RootRect.GetComponent<Canvas>().sortingOrder);
            Assert.IsTrue(s.Lobby.MergeButton.interactable);
            Assert.AreEqual(view.Script.islandMergeText, view.ShownText);
            var fingerX = view.FingerRect.position.x;
            var btnRt = (RectTransform)s.Lobby.MergeButton.transform;
            var c = new Vector3[4];
            btnRt.GetWorldCorners(c);
            Assert.IsTrue(fingerX >= c[0].x && fingerX <= c[2].x, "손가락은 [머지] 위");
            Assert.Greater(view.FingerRect.position.y, c[2].y, "손가락은 [머지] 바로 위");

            // 다른 입력은 막힌다
            var cam = s.Lobby.CameraPosition;
            s.Lobby.PanBy(new Vector2(400f, 300f));
            AssertNear(cam, s.Lobby.CameraPosition, "지도 끌기 막힘");
            Assert.IsFalse(s.Lobby.TapPin(Village1), "핀 막힘");
            Assert.IsFalse(s.Lobby.TapSkip());
            Assert.IsFalse(rig.Quest.AnyQuestInteractable, "퀘스트 말풍선 막힘");
            var task = _layout.GetHome(Village1).tasks[0];
            Assert.IsFalse(rig.Quest.TryRestore(Village1, task), "퀘스트 복구 막힘");
            Assert.AreEqual(100, s.Screen.Gold.Amount, "골드를 쓰지 않았다");
            Assert.AreEqual(DialogueTapResult.None, view.Tap(), "덮개 터치는 아무것도 하지 않는다");
            Assert.AreEqual(IslandHomeStep.PressMerge, view.Step);
            Assert.IsTrue(s.Lobby.IsShown);
            guide.Tick(0.1f);
            Assert.IsFalse(guide.IsOverlayVisible);
        }

        [Test]
        public void IslandTutorial_PressMerge_BoardAppears_ThenVillage1TutorialFirstStepStarts()
        {
            var s = Launch(new MemorySaveStorage());
            var guide = AddGuide(s);
            var rig = OpenIslandHomeWithTutorial(s, guide);
            var view = rig.View;
            TapThroughDialogue(view);

            s.Lobby.MergeButton.onClick.Invoke();

            Assert.IsFalse(s.Lobby.IsShown, "[머지] → 보드");
            Assert.AreEqual(Village1, s.View.VillageId);
            Assert.AreEqual(IslandHomeStep.BoardAppearing, view.Step, "보드 등장 연출 중");
            float appear = view.BoardAppearRemaining;
            Assert.Greater(appear, 0f);
            Assert.AreEqual(s.View.AppearWaveDuration, appear, 0.0001f, "보드 등장 물결 시간만큼 기다린다");
            Assert.IsFalse(view.IsOverlayVisible);
            Assert.IsFalse(view.IsMergeButtonRaised);
            var leftCanvas = s.Lobby.MergeButton.GetComponent<Canvas>();
            Assert.IsTrue(leftCanvas == null || leftCanvas.enabled,
                "안내가 끝난 [머지] 버튼에 꺼진 Canvas 가 남으면 버튼이 안 그려진다 (보드 → [홈] 복귀 시 [머지] 사라짐)");

            view.Tick(appear * 0.5f);
            guide.Tick(0f);
            Assert.AreEqual(IslandHomeStep.BoardAppearing, view.Step);
            Assert.IsFalse(guide.IsOverlayVisible, "보드 등장이 끝나기 전에는 마을 1 튜토리얼 안내가 나오지 않는다");

            view.Tick(appear);
            guide.Tick(0f);
            Assert.AreEqual(IslandHomeStep.Done, view.Step, "보드 등장 끝 = 섬 홈 안내 끝");
            Assert.AreEqual((int)IslandHomeStep.Done, s.Boot.Save.Data.islandTutorialStep, "끝 저장");
            Assert.IsTrue(guide.Flow.IsActive);
            Assert.AreEqual(TutorialStep.OrderIntro, guide.Flow.Step, "마을 1 튜토리얼 첫 단계");
            Assert.IsTrue(guide.IsOverlayVisible, "첫 단계 안내가 보인다");
            Assert.AreEqual(guide.Script.orderIntroText, guide.ShownText);
            Assert.AreEqual(0, guide.VisibleChars, "첫 단계 문구를 처음부터 한 글자씩");
        }

        [Test]
        public void IslandTutorial_AfterFinished_DoesNotShowAgain()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            var guide = AddGuide(s);
            var rig = OpenIslandHomeWithTutorial(s, guide);
            TapThroughDialogue(rig.View);
            s.Lobby.MergeButton.onClick.Invoke();
            rig.View.Tick(rig.View.BoardAppearRemaining + 0.01f);
            Assert.AreEqual(IslandHomeStep.Done, rig.View.Step);

            // 같은 실행에서 다시 섬 홈 ([홈])
            s.Lobby.ShowOnStart();
            Assert.AreEqual(IslandHomeStep.Done, rig.View.Step);
            Assert.IsFalse(rig.View.IsOverlayVisible, "안내가 다시 나오지 않는다");
            Assert.IsFalse(s.Lobby.IsInputLocked);
            Assert.IsTrue(s.Lobby.MergeButton.interactable);
            Assert.IsTrue(rig.Quest.AnyQuestInteractable);

            // 앱을 다시 켜도 나오지 않는다 (기기 저장)
            Quit(s);
            var s2 = Launch(storage);
            var guide2 = AddGuide(s2);
            var rig2 = OpenIslandHomeWithTutorial(s2, guide2);
            Assert.AreEqual(IslandHomeStep.Done, rig2.View.Step);
            Assert.IsFalse(rig2.View.IsOverlayVisible);
            Assert.IsFalse(s2.Lobby.IsInputLocked);
            s2.Lobby.MergeButton.onClick.Invoke();
            Assert.IsFalse(s2.Lobby.IsShown, "[머지] 는 바로 보드로");
        }

        [Test]
        public void IslandTutorial_BoardTutorialAlreadyProgressed_IsSkipped()
        {
            var s = Launch(new MemorySaveStorage());
            s.Boot.Save.TutorialStore.SaveStep((int)TutorialStep.Merge); // 예전 저장본: 보드 튜토리얼을 이미 진행
            var rig = OpenIslandHomeWithTutorial(s, null);
            Assert.AreEqual(IslandHomeStep.Done, rig.View.Step);
            Assert.IsFalse(rig.View.IsOverlayVisible);
            Assert.IsFalse(s.Lobby.IsInputLocked);
        }

        [Test]
        public void IslandTutorial_QuitDuringGuide_RestartsFromFirstLine()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            var rig = OpenIslandHomeWithTutorial(s, null);
            TapThroughDialogue(rig.View);
            Quit(s);

            var s2 = Launch(storage);
            var rig2 = OpenIslandHomeWithTutorial(s2, null);
            Assert.AreEqual(IslandHomeStep.Dialogue, rig2.View.Step, "안내 중에 끄면 처음 대사부터");
            Assert.AreEqual(rig2.View.Script.islandLines[0].text, rig2.View.ShownText);
        }
    }
}
