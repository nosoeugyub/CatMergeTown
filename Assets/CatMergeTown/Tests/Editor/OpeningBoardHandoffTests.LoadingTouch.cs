using CatMergeTown.Loading;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-094: 로딩 화면에서 "화면을 터치하여 시작" 을 누르고 메인 씬에 들어왔을 때 —
    /// 타이틀은 다시 뜨지 않고, 첫 실행이면 오프닝이 바로 1번(끝나면 로비), 이후에는 오프닝 없이 로비로 간다 (T-095).
    /// </summary>
    public partial class OpeningBoardHandoffTests
    {
        /// <summary>메인 씬 타이틀을 앱 시작 규칙(ShowOnLaunch)대로 붙인다 (Awake 와 같은 판단).</summary>
        private TitleScreenView AttachLaunchTitle(Session s)
        {
            var titleGo = new GameObject("Title", typeof(RectTransform));
            titleGo.transform.SetParent(s.Root.transform, false);
            s.Title = titleGo.AddComponent<TitleScreenView>();
            s.Title.Layout = _layout;
            s.Title.ShowOnLaunch();
            s.Opening.Title = s.Title;
            return s.Title;
        }

        [Test]
        public void LoadingTouch_FirstLaunch_NoTitleAgain_OpeningPlaysOnce()
        {
            StartTouchHandoff.Reset();
            try
            {
                StartTouchHandoff.MarkTouched(); // 로딩 화면 터치
                var s = Launch(new MemorySaveStorage(), NewScript(LoadShippedBackgrounds()));
                var title = AttachLaunchTitle(s);
                Assert.IsFalse(title.IsShown, "로딩 화면에서 이미 터치 → 보드 위 타이틀을 다시 띄우지 않는다");

                int finished = 0;
                s.Opening.Finished += _ => finished++;
                Assert.IsTrue(s.Opening.TryAutoPlay(), "첫 실행 → 오프닝");
                Assert.IsTrue(s.Opening.IsPlaying, "타이틀 없이 바로 재생 (추가 터치 불필요)");
                Assert.IsFalse(s.Opening.TryAutoPlay(), "두 번 재생하지 않는다");

                PlayToEnd(s.Opening);
                Assert.AreEqual(1, finished, "오프닝은 1번");
                Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen, "인트로 → 로비 (T-095)");
                Quit(s);
            }
            finally
            {
                StartTouchHandoff.Reset();
            }
        }

        [Test]
        public void LoadingTouch_SecondLaunch_NoTitleAgain_NoOpening_Lobby()
        {
            StartTouchHandoff.Reset();
            try
            {
                var storage = new MemorySaveStorage();
                var first = Launch(storage, NewScript(LoadShippedBackgrounds()));
                Assert.IsTrue(first.Opening.TryAutoPlay());
                PlayToEnd(first.Opening);
                Quit(first);

                StartTouchHandoff.MarkTouched(); // 두 번째 실행의 로딩 화면 터치
                var second = Launch(storage, NewScript(LoadShippedBackgrounds()));
                var title = AttachLaunchTitle(second);
                Assert.IsFalse(title.IsShown, "타이틀 다시 안 뜸");
                Assert.AreEqual(StartFlowScreen.Lobby, second.Opening.RunStartFlow(), "두 번째 실행 → 오프닝 없이 로비");
                Assert.IsFalse(second.Opening.IsShown);
                Assert.IsTrue(second.Lobby.IsShown, "터치 시작(로딩 화면) 다음 = 로비 (T-095)");
                Assert.AreEqual(Village1, second.View.VillageId, "마을 1 보드는 뒤에 저장 위치로 열려 있다");
                Quit(second);
            }
            finally
            {
                StartTouchHandoff.Reset();
            }
        }
    }
}
