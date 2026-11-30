using System;
using System.Collections.Generic;
using CatMergeTown.Audio;
using CatMergeTown.Auth;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>T-057 구글 로그인 연동 (Android): SDK 응답 → N11 결과 형식 변환, 제공자 선택, 빌드 설정.</summary>
    public class GoogleAuthProviderTests
    {
        /// <summary>SDK 응답을 흉내 내는 가짜 다리.</summary>
        private sealed class FakeBridge : IGoogleSignInBridge
        {
            public GoogleSignInRawResult Next;
            public bool Throw;
            public readonly List<bool> Calls = new List<bool>();
            public int SignOuts;

            public void SignIn(bool silent, Action<GoogleSignInRawResult> done)
            {
                Calls.Add(silent);
                if (Throw) throw new InvalidOperationException("no java");
                done(Next);
            }

            public void SignOut() => SignOuts++;
        }

        private readonly List<GameObject> _cleanup = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _cleanup) if (go != null) Object.DestroyImmediate(go);
            _cleanup.Clear();
        }

        private static AuthResult Run(GoogleSignInRawResult raw, bool silent = false)
        {
            var provider = new GoogleAuthProvider(new FakeBridge { Next = raw });
            AuthResult? got = null;
            provider.SignIn(silent, r => got = r);
            Assert.IsTrue(got.HasValue, "콜백이 불려야 한다");
            return got.Value;
        }

        // ───────── 완료 기준 2: 성공·취소·오류 → N11 결과 ─────────

        [Test]
        public void Success_MapsToSuccessWithUserId()
        {
            var r = Run(new GoogleSignInRawResult(true, "108234567890123456789", 0, null));
            Assert.AreEqual(AuthResultStatus.Success, r.Status);
            Assert.IsTrue(r.IsSuccess);
            Assert.AreEqual("108234567890123456789", r.UserId);
        }

        [Test]
        public void SuccessWithoutUserId_IsFailed()
        {
            var r = Run(new GoogleSignInRawResult(true, "", 0, null));
            Assert.AreEqual(AuthResultStatus.Failed, r.Status);
            Assert.IsNull(r.UserId);
        }

        [TestCase(GoogleSignInResultMapper.SignInCancelled)]
        [TestCase(GoogleSignInResultMapper.Canceled)]
        public void Cancel_MapsToCancelled(int code)
        {
            var r = Run(new GoogleSignInRawResult(false, null, code, "user closed"));
            Assert.AreEqual(AuthResultStatus.Cancelled, r.Status);
            Assert.IsNull(r.UserId);
        }

        [TestCase(GoogleSignInResultMapper.SignInFailed)]
        [TestCase(GoogleSignInResultMapper.NetworkError)]
        [TestCase(GoogleSignInResultMapper.DeveloperError)]
        [TestCase(GoogleSignInResultMapper.InternalError)]
        [TestCase(GoogleSignInResultMapper.SignInRequired)]
        [TestCase(GoogleSignInResultMapper.SignInCurrentlyInProgress)]
        [TestCase(GoogleSignInResultMapper.BridgeError)]
        [TestCase(99999)]
        public void Error_MapsToFailedWithDetail(int code)
        {
            var r = Run(new GoogleSignInRawResult(false, "ignored", code, "boom"));
            Assert.AreEqual(AuthResultStatus.Failed, r.Status);
            Assert.IsNull(r.UserId, "실패면 사용자 ID 를 남기지 않는다");
            StringAssert.Contains(code.ToString(), r.Detail);
            StringAssert.Contains("boom", r.Detail);
        }

        [TestCase(GoogleSignInResultMapper.ServiceMissing)]
        [TestCase(GoogleSignInResultMapper.ServiceVersionUpdateRequired)]
        [TestCase(GoogleSignInResultMapper.ServiceDisabled)]
        [TestCase(GoogleSignInResultMapper.ServiceInvalid)]
        [TestCase(GoogleSignInResultMapper.ApiNotConnected)]
        public void PlayServicesMissing_MapsToUnavailable(int code)
        {
            Assert.AreEqual(AuthResultStatus.Unavailable, Run(new GoogleSignInRawResult(false, null, code, null)).Status);
        }

        [Test]
        public void BridgeThrows_IsUnavailable_NotCrash()
        {
            var provider = new GoogleAuthProvider(new FakeBridge { Throw = true });
            AuthResult? got = null;
            Assert.DoesNotThrow(() => provider.SignIn(false, r => got = r));
            Assert.AreEqual(AuthResultStatus.Unavailable, got.Value.Status);
            Assert.AreEqual(AuthResultStatus.Unavailable, RunNullBridge());
        }

        private static AuthResultStatus RunNullBridge()
        {
            AuthResult? got = null;
            new GoogleAuthProvider(null).SignIn(false, r => got = r);
            return got.Value.Status;
        }

        [Test]
        public void Provider_PassesSilentFlag_TracksCurrentUser_SignOut()
        {
            var bridge = new FakeBridge { Next = new GoogleSignInRawResult(true, "u1", 0, null) };
            var provider = new GoogleAuthProvider(bridge);
            Assert.AreEqual(AuthProviderKind.Google, provider.Kind);
            provider.SignIn(true, _ => { });
            provider.SignIn(false, _ => { });
            CollectionAssert.AreEqual(new[] { true, false }, bridge.Calls);
            Assert.AreEqual("u1", provider.CurrentUserId);
            provider.SignOut();
            Assert.IsNull(provider.CurrentUserId);
            Assert.AreEqual(1, bridge.SignOuts);
        }

        // ───────── AuthService·설정 화면까지 (완료 기준 3 의 자동 부분) ─────────

        [Test]
        public void AuthService_WithGoogle_SuccessCancelError_AndSettingsShowsUserId()
        {
            var bridge = new FakeBridge();
            var store = new MemoryAuthStateStore();
            var auth = new AuthService(store, new IAuthProvider[] { new GoogleAuthProvider(bridge) });
            var view = NewSettings(auth);
            view.Open();

            bridge.Next = new GoogleSignInRawResult(false, null, GoogleSignInResultMapper.SignInCancelled, null);
            auth.SignIn(AuthProviderKind.Google);
            Assert.AreEqual(AuthState.Guest, auth.State);
            Assert.AreEqual(AuthNotice.Cancelled, auth.LastNotice);
            Assert.AreEqual("", view.AuthUserIdText);

            bridge.Next = new GoogleSignInRawResult(false, null, GoogleSignInResultMapper.NetworkError, "offline");
            auth.SignIn(AuthProviderKind.Google);
            Assert.AreEqual(AuthState.Guest, auth.State);
            Assert.AreEqual(AuthNotice.Failed, auth.LastNotice);
            Assert.IsFalse(store.TryLoad(out _, out _), "실패·취소는 저장하지 않는다");

            bridge.Next = new GoogleSignInRawResult(true, "108234567890123456789", 0, null);
            auth.SignIn(AuthProviderKind.Google);
            Assert.AreEqual(AuthState.SignedIn, auth.State);
            Assert.AreEqual("108234567890123456789", auth.UserId);
            StringAssert.Contains("108234567890123456789", view.AuthUserIdText, "설정 화면에 사용자 ID 표시");

            Assert.IsTrue(store.TryLoad(out var kind, out var savedId));
            Assert.AreEqual(AuthProviderKind.Google, kind);
            Assert.AreEqual("108234567890123456789", savedId);

            // 재실행 → 창 없이 자동 로그인
            var auth2 = new AuthService(store, new IAuthProvider[] { new GoogleAuthProvider(bridge) });
            bridge.Calls.Clear();
            auth2.TryAutoSignIn();
            CollectionAssert.AreEqual(new[] { true }, bridge.Calls);
            Assert.AreEqual(AuthNotice.AutoSignedIn, auth2.LastNotice);

            auth.SignOut();
            Assert.AreEqual("", view.AuthUserIdText);
            Assert.AreEqual(1, bridge.SignOuts);
        }

        // ───────── 제공자 선택 ─────────

        [Test]
        public void Selector_AndroidDevice_UsesRealGoogleProvider_EditorStaysFake()
        {
            var android = AuthProviderSelector.CreateFor(RuntimePlatform.Android, false);
            Assert.AreEqual(1, android.Count);
            Assert.IsInstanceOf<GoogleAuthProvider>(android[0]);

            Assert.IsInstanceOf<FakeAuthProvider>(AuthProviderSelector.CreateFor(RuntimePlatform.Android, true)[0]);
            foreach (var p in AuthProviderSelector.CreateFor(RuntimePlatform.IPhonePlayer, false))
                if (p.Kind == AuthProviderKind.Google)
                    Assert.IsInstanceOf<UnlinkedNativeAuthProvider>(p, "iOS 구글은 T-057 범위 밖 (Apple 은 T-058)");
        }

        // ───────── 완료 기준 1 보조: Android 빌드 설정 ─────────

        [Test]
        public void AndroidBuildSetup_PackageNameAndPluginFilesPresent()
        {
            var issues = CatMergeTownGoogleSignInSetup.Validate();
            Assert.IsEmpty(issues, string.Join("\n", issues));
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
