using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Audio;
using CatMergeTown.Auth;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>T-056 로그인 서비스 구조와 에디터용 가짜 로그인.</summary>
    public class AuthServiceTests
    {
        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private AuthService _prevCurrent;

        [SetUp]
        public void SetUp() => _prevCurrent = AuthService.Current;

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _cleanup) if (go != null) Object.DestroyImmediate(go);
            _cleanup.Clear();
            AuthService.Current = _prevCurrent;
        }

        private static AuthService NewService(MemoryAuthStateStore store, FakeAuthProvider fake) =>
            new AuthService(store, new IAuthProvider[] { fake });

        private static GameSaveService NewProgress(MemorySaveStorage storage)
        {
            var save = new GameSaveService(storage);
            save.Data.gold = 123;
            save.Data.tutorialStep = 4;
            save.Data.openingSeen = true;
            Assert.IsTrue(save.Flush());
            return save;
        }

        // ───────── 완료 기준 1: 로그인 → ID 저장 → 재시작 시 자동 로그인 ─────────

        [Test]
        public void FakeSignIn_SavesUserId_AndRestartAutoSignsIn()
        {
            var store = new MemoryAuthStateStore();
            var auth = NewService(store, new FakeAuthProvider("user_42"));
            Assert.AreEqual(AuthState.Guest, auth.State, "처음엔 게스트");

            auth.SignIn(AuthProviderKind.Fake);

            Assert.IsTrue(auth.IsSignedIn);
            Assert.AreEqual("user_42", auth.UserId);
            Assert.AreEqual(AuthNotice.SignedIn, auth.LastNotice);
            Assert.IsTrue(store.TryLoad(out var kind, out var savedId), "로그인 정보 저장");
            Assert.AreEqual(AuthProviderKind.Fake, kind);
            Assert.AreEqual("user_42", savedId);

            // 앱 재실행: 같은 저장소로 새 서비스·새 제공자
            var restartedFake = new FakeAuthProvider("user_42");
            var restarted = NewService(store, restartedFake);
            Assert.IsTrue(restarted.IsGuest, "자동 로그인 전");
            restarted.TryAutoSignIn();

            Assert.IsTrue(restarted.IsSignedIn, "재시작 시 자동 로그인");
            Assert.AreEqual("user_42", restarted.UserId);
            Assert.AreEqual(AuthProviderKind.Fake, restarted.SignedInProvider);
            Assert.AreEqual(AuthNotice.AutoSignedIn, restarted.LastNotice);
            Assert.AreEqual(1, restartedFake.SilentSignInCount, "창 없는 자동 로그인으로 시도");
            Assert.AreEqual(0, restartedFake.SignInCount);
        }

        [Test]
        public void AutoSignIn_WithoutSavedLogin_StaysGuest_AndDoesNotCallProvider()
        {
            var fake = new FakeAuthProvider();
            var auth = NewService(new MemoryAuthStateStore(), fake);
            auth.TryAutoSignIn();
            Assert.IsTrue(auth.IsGuest);
            Assert.AreEqual(0, fake.SilentSignInCount);
            Assert.AreEqual(AuthNotice.None, auth.LastNotice);
        }

        [Test]
        public void AutoSignIn_SilentFails_StaysGuest_KeepsSavedLoginForNextLaunch()
        {
            var store = new MemoryAuthStateStore();
            store.Save(AuthProviderKind.Fake, "user_1");
            var auth = NewService(store, new FakeAuthProvider("user_1") { SilentSucceeds = false });
            auth.TryAutoSignIn();
            Assert.IsTrue(auth.IsGuest, "자동 로그인 실패 → 게스트로 계속");
            Assert.IsTrue(store.HasValue, "다음 실행 때 다시 시도할 수 있게 저장값 유지");
        }

        // ───────── 완료 기준 2: 실패·취소 → 진행 데이터 그대로, 안내 문구 상태 ─────────

        [TestCase(FakeAuthOutcome.Fail, AuthNotice.Failed)]
        [TestCase(FakeAuthOutcome.Cancel, AuthNotice.Cancelled)]
        public void SignInFailOrCancel_DoesNotChangeProgress_AndSetsNotice(FakeAuthOutcome outcome, AuthNotice expected)
        {
            var storage = new MemorySaveStorage();
            var progress = NewProgress(storage);
            string before = storage.Text;
            int writes = storage.WriteCount;

            var store = new MemoryAuthStateStore();
            var auth = NewService(store, new FakeAuthProvider { NextOutcome = outcome });
            auth.SignIn(AuthProviderKind.Fake);

            Assert.IsTrue(auth.IsGuest, "게스트로 남는다");
            Assert.IsNull(auth.UserId);
            Assert.AreEqual(expected, auth.LastNotice, "안내 문구 상태");
            Assert.IsFalse(store.HasValue, "로그인 정보 저장 안 함");
            Assert.AreEqual(before, storage.Text, "진행 저장 파일 그대로");
            Assert.AreEqual(writes, storage.WriteCount, "진행 저장을 새로 쓰지 않음");
            Assert.IsFalse(progress.IsDirty);
            Assert.AreEqual(123, progress.Data.gold);
            Assert.AreEqual(4, progress.Data.tutorialStep);
        }

        [Test]
        public void SignIn_UnavailableProvider_SetsUnavailableNotice()
        {
            var auth = new AuthService(new MemoryAuthStateStore(),
                new IAuthProvider[] { new UnlinkedNativeAuthProvider(AuthProviderKind.Google) });
            auth.SignIn(AuthProviderKind.Google);
            Assert.IsTrue(auth.IsGuest);
            Assert.AreEqual(AuthNotice.Unavailable, auth.LastNotice);

            auth.SignIn(AuthProviderKind.Apple); // 이 기기에 없는 제공자
            Assert.IsTrue(auth.IsGuest);
            Assert.AreEqual(AuthNotice.Unavailable, auth.LastNotice);
        }

        [Test]
        public void SettingsScreen_FailedSignIn_ShowsNoticeText()
        {
            var auth = NewService(new MemoryAuthStateStore(), new FakeAuthProvider { NextOutcome = FakeAuthOutcome.Fail });
            var view = NewSettings(auth);
            view.Open();
            Assert.AreEqual("", view.AuthNoticeText);

            view.SignInButtonFor(AuthProviderKind.Fake).onClick.Invoke();

            Assert.AreEqual(view.NoticeText(AuthNotice.Failed), view.AuthNoticeText);
            Assert.IsNotEmpty(view.AuthNoticeText);
            Assert.IsTrue(view.SignInButtonFor(AuthProviderKind.Fake).gameObject.activeSelf, "다시 시도할 수 있게 버튼 유지");
            Assert.IsFalse(view.SignOutButton.gameObject.activeSelf);

            view.Close();
            Assert.AreEqual(AuthNotice.None, auth.LastNotice, "닫으면 안내 문구 지움");
        }

        // ───────── 완료 기준 3: 로그아웃 → 로그인 정보 삭제, 진행 데이터 유지 ─────────

        [Test]
        public void SignOut_ClearsSavedLogin_KeepsLocalProgress()
        {
            var storage = new MemorySaveStorage();
            NewProgress(storage);
            string before = storage.Text;

            var store = new MemoryAuthStateStore();
            var fake = new FakeAuthProvider("user_7");
            var auth = NewService(store, fake);
            auth.SignIn(AuthProviderKind.Fake);
            Assert.IsTrue(store.HasValue);

            auth.SignOut();

            Assert.IsTrue(auth.IsGuest);
            Assert.IsNull(auth.UserId);
            Assert.IsNull(auth.SignedInProvider);
            Assert.AreEqual(AuthNotice.SignedOut, auth.LastNotice);
            Assert.IsFalse(store.TryLoad(out _, out _), "저장된 로그인 정보 삭제");
            Assert.AreEqual(1, fake.SignOutCount, "제공자 세션도 정리");
            Assert.IsNull(fake.CurrentUserId);

            // 진행 데이터는 그대로 남아 다시 불러올 수 있다
            Assert.AreEqual(before, storage.Text, "진행 저장 파일 그대로");
            var reloaded = new GameSaveService(storage);
            Assert.IsTrue(reloaded.LoadedFromStorage);
            Assert.AreEqual(123, reloaded.Data.gold);
            Assert.AreEqual(4, reloaded.Data.tutorialStep);
            Assert.IsTrue(reloaded.Data.openingSeen);

            // 재시작해도 자동 로그인되지 않는다
            var restarted = NewService(store, new FakeAuthProvider("user_7"));
            restarted.TryAutoSignIn();
            Assert.IsTrue(restarted.IsGuest);
        }

        [Test]
        public void SettingsScreen_SignInThenSignOut_TogglesButtons()
        {
            var auth = NewService(new MemoryAuthStateStore(), new FakeAuthProvider());
            var view = NewSettings(auth);
            view.Open();
            var signIn = view.SignInButtonFor(AuthProviderKind.Fake);
            Assert.IsNotNull(signIn, "에디터 = 가짜 로그인 버튼");
            Assert.IsTrue(signIn.gameObject.activeSelf);
            Assert.IsFalse(view.SignOutButton.gameObject.activeSelf);
            string guestText = view.AuthStatusText;

            signIn.onClick.Invoke();
            Assert.IsTrue(auth.IsSignedIn);
            Assert.AreNotEqual(guestText, view.AuthStatusText);
            Assert.IsFalse(signIn.gameObject.activeSelf);
            Assert.IsTrue(view.SignOutButton.gameObject.activeSelf);

            view.SignOutButton.onClick.Invoke();
            Assert.IsTrue(auth.IsGuest);
            Assert.AreEqual(guestText, view.AuthStatusText);
            Assert.AreEqual(view.NoticeText(AuthNotice.SignedOut), view.AuthNoticeText);
            Assert.IsTrue(signIn.gameObject.activeSelf);
        }

        // ───────── 완료 기준 4: 게스트 ─────────

        [Test]
        public void Guest_IsDefault_AndSignInIsNeverRequired()
        {
            var auth = NewService(new MemoryAuthStateStore(), new FakeAuthProvider());
            Assert.IsTrue(auth.IsGuest);
            Assert.AreEqual(AuthNotice.None, auth.LastNotice);

            // 게임 진행 코드는 로그인 서비스를 참조하지 않는다 (설정 화면만 쓴다)
            var runtime = typeof(AuthService).Assembly;
            var users = runtime.GetTypes()
                .Where(t => t.Namespace != "CatMergeTown.Auth" && t != typeof(SettingsScreenView))
                .Where(t => t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static |
                                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                    .Any(f => f.FieldType == typeof(AuthService) || typeof(IAuthProvider).IsAssignableFrom(f.FieldType)))
                .Select(t => t.FullName).ToList();
            Assert.IsEmpty(users, "로그인 상태에 따라 진행이 막히는 곳이 없어야 한다: " + string.Join(", ", users));
        }

        // ───────── 플랫폼별 제공자 ─────────

        [Test]
        public void ProviderSelector_PicksPerPlatform()
        {
            CollectionAssert.AreEqual(new[] { AuthProviderKind.Fake },
                AuthProviderSelector.KindsFor(RuntimePlatform.WindowsEditor, true));
            CollectionAssert.AreEqual(new[] { AuthProviderKind.Fake },
                AuthProviderSelector.KindsFor(RuntimePlatform.Android, true), "에디터는 빌드 대상과 무관하게 가짜");
            CollectionAssert.AreEqual(new[] { AuthProviderKind.Google },
                AuthProviderSelector.KindsFor(RuntimePlatform.Android, false));
            CollectionAssert.AreEqual(new[] { AuthProviderKind.Apple, AuthProviderKind.Google },
                AuthProviderSelector.KindsFor(RuntimePlatform.IPhonePlayer, false));
            CollectionAssert.IsEmpty(AuthProviderSelector.KindsFor(RuntimePlatform.WindowsPlayer, false), "그 밖 = 게스트만");

            var ios = AuthProviderSelector.CreateFor(RuntimePlatform.IPhonePlayer, false);
            Assert.AreEqual(2, ios.Count);
            Assert.IsInstanceOf<AppleAuthProvider>(ios[0], "T-058: iOS Apple = 실제 Sign in with Apple");
            Assert.IsInstanceOf<UnlinkedNativeAuthProvider>(ios[1], "iOS 구글은 아직 SDK 연결 전 자리");
            Assert.IsInstanceOf<GoogleAuthProvider>(AuthProviderSelector.CreateFor(RuntimePlatform.Android, false)[0]);
            Assert.IsInstanceOf<FakeAuthProvider>(AuthProviderSelector.CreateFor(RuntimePlatform.WindowsEditor, true)[0]);
        }

        [Test]
        public void SettingsScreen_Ios_ShowsAppleAndGoogleButtons()
        {
            var auth = new AuthService(new MemoryAuthStateStore(),
                AuthProviderSelector.CreateFor(RuntimePlatform.IPhonePlayer, false));
            var view = NewSettings(auth);
            Assert.AreEqual(2, view.SignInButtons.Count);
            Assert.IsNotNull(view.SignInButtonFor(AuthProviderKind.Apple));
            Assert.IsNotNull(view.SignInButtonFor(AuthProviderKind.Google));
        }

        [Test]
        public void Settings_HidesLogin_UntilLoginIsEnabled()
        {
            Assert.IsFalse(AuthService.LoginEnabled, "서버 저장을 붙일 때 켠다 (개인정보 처리방침·스토어 설문도 같이)");
            var view = NewSettings(null);
            view.Open();
            Assert.IsFalse(view.ShowsLogin);
            Assert.AreEqual(0, view.SignInButtons.Count);
            foreach (var label in view.GetComponentsInChildren<TMPro.TMP_Text>(false))
                StringAssert.DoesNotContain("로그인", label.text);
            Assert.IsTrue(view.SoundButton.gameObject.activeInHierarchy);
            view.Close();
            Assert.IsFalse(view.IsOpen);
        }

        private SettingsScreenView NewSettings(AuthService auth)
        {
            var go = new GameObject("Settings", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<SettingsScreenView>();
            view.Settings = new SoundSettings(new MemorySoundSettingsStore());
            view.Auth = auth;
            view.BuildUi();
            return view;
        }
    }
}
