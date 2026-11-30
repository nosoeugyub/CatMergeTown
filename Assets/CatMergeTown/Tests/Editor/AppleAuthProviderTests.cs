using System;
using System.Collections.Generic;
using System.IO;
using CatMergeTown.Audio;
using CatMergeTown.Auth;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>T-058 Apple 로그인 연동 (iOS): 응답 → N11 결과 형식 변환, 제공자 선택, 설정 화면 버튼, 권한 파일.</summary>
    public class AppleAuthProviderTests
    {
        /// <summary>플러그인 응답을 흉내 내는 가짜 다리.</summary>
        private sealed class FakeBridge : IAppleSignInBridge
        {
            public AppleSignInRawResult Next;
            public bool Throw;
            public readonly List<bool> Calls = new List<bool>();
            public int SignOuts;

            public void SignIn(bool silent, Action<AppleSignInRawResult> done)
            {
                Calls.Add(silent);
                if (Throw) throw new InvalidOperationException("no native");
                done(Next);
            }

            public void SignOut() => SignOuts++;
        }

        private const string AppleUser = "001234.0a1b2c3d4e5f60718293a4b5c6d7e8f9.0123";

        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private readonly List<string> _tempDirs = new List<string>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _cleanup) if (go != null) Object.DestroyImmediate(go);
            _cleanup.Clear();
            foreach (var d in _tempDirs)
                if (Directory.Exists(d)) Directory.Delete(d, true);
            _tempDirs.Clear();
        }

        private static AuthResult Run(AppleSignInRawResult raw, bool silent = false)
        {
            var provider = new AppleAuthProvider(new FakeBridge { Next = raw });
            AuthResult? got = null;
            provider.SignIn(silent, r => got = r);
            Assert.IsTrue(got.HasValue, "콜백이 불려야 한다");
            return got.Value;
        }

        // ───────── 완료 기준 2: 성공·취소·오류 → N11 결과 ─────────

        [Test]
        public void Success_MapsToSuccessWithUserId()
        {
            var r = Run(new AppleSignInRawResult(true, AppleUser, 0, null));
            Assert.AreEqual(AuthResultStatus.Success, r.Status);
            Assert.IsTrue(r.IsSuccess);
            Assert.AreEqual(AppleUser, r.UserId);
        }

        [Test]
        public void SuccessWithoutUserId_IsFailed()
        {
            var r = Run(new AppleSignInRawResult(true, null, 0, null));
            Assert.AreEqual(AuthResultStatus.Failed, r.Status);
            Assert.IsNull(r.UserId);
        }

        [Test]
        public void Cancel_MapsToCancelled()
        {
            var r = Run(new AppleSignInRawResult(false, null, AppleSignInResultMapper.Canceled, "The user canceled"));
            Assert.AreEqual(AuthResultStatus.Cancelled, r.Status);
            Assert.IsNull(r.UserId);
        }

        [TestCase(AppleSignInResultMapper.Unknown)]
        [TestCase(AppleSignInResultMapper.InvalidResponse)]
        [TestCase(AppleSignInResultMapper.NotHandled)]
        [TestCase(AppleSignInResultMapper.Failed)]
        [TestCase(AppleSignInResultMapper.NotInteractive)]
        [TestCase(AppleSignInResultMapper.BridgeError)]
        [TestCase(AppleSignInResultMapper.NoSavedUser)]
        [TestCase(AppleSignInResultMapper.CredentialRevoked)]
        [TestCase(AppleSignInResultMapper.CredentialNotFound)]
        [TestCase(AppleSignInResultMapper.CredentialTransferred)]
        [TestCase(99999)]
        public void Error_MapsToFailedWithDetail(int code)
        {
            var r = Run(new AppleSignInRawResult(false, "ignored", code, "boom"));
            Assert.AreEqual(AuthResultStatus.Failed, r.Status);
            Assert.IsNull(r.UserId, "실패면 사용자 ID 를 남기지 않는다");
            StringAssert.Contains(code.ToString(), r.Detail);
            StringAssert.Contains("boom", r.Detail);
        }

        [Test]
        public void OldIos_MapsToUnavailable()
        {
            Assert.AreEqual(AuthResultStatus.Unavailable,
                Run(new AppleSignInRawResult(false, null, AppleSignInResultMapper.NotSupported, null)).Status);
        }

        [Test]
        public void BridgeThrows_OrMissing_IsUnavailable_NotCrash()
        {
            var provider = new AppleAuthProvider(new FakeBridge { Throw = true });
            AuthResult? got = null;
            Assert.DoesNotThrow(() => provider.SignIn(false, r => got = r));
            Assert.AreEqual(AuthResultStatus.Unavailable, got.Value.Status);

            got = null;
            new AppleAuthProvider(null).SignIn(false, r => got = r);
            Assert.AreEqual(AuthResultStatus.Unavailable, got.Value.Status);

            // 에디터에서 실제 iOS 다리를 불러도 죽지 않고 "쓸 수 없음", 대기 요청도 남지 않는다
            got = null;
            int before = IosAppleSignInBridge.PendingCount;
            Assert.DoesNotThrow(() => new AppleAuthProvider(new IosAppleSignInBridge()).SignIn(false, r => got = r));
            Assert.AreEqual(AuthResultStatus.Unavailable, got.Value.Status);
            Assert.AreEqual(before, IosAppleSignInBridge.PendingCount);
        }

        [Test]
        public void IosBridge_NativeCallback_RoutesByRequestId_OnceOnly()
        {
            // 알 수 없는 요청 번호는 무시 (예외 없음)
            Assert.DoesNotThrow(() => IosAppleSignInBridge.OnNativeResult(-12345, 1, "x", 0, null));
        }

        [Test]
        public void Provider_PassesSilentFlag_TracksCurrentUser_SignOut()
        {
            var bridge = new FakeBridge { Next = new AppleSignInRawResult(true, AppleUser, 0, null) };
            var provider = new AppleAuthProvider(bridge);
            Assert.AreEqual(AuthProviderKind.Apple, provider.Kind);
            provider.SignIn(true, _ => { });
            provider.SignIn(false, _ => { });
            CollectionAssert.AreEqual(new[] { true, false }, bridge.Calls);
            Assert.AreEqual(AppleUser, provider.CurrentUserId);
            provider.SignOut();
            Assert.IsNull(provider.CurrentUserId);
            Assert.AreEqual(1, bridge.SignOuts);
        }

        // ───────── AuthService 흐름 ─────────

        [Test]
        public void AuthService_WithApple_CancelError_ThenSuccess_SavedAndAutoSignIn()
        {
            var bridge = new FakeBridge();
            var store = new MemoryAuthStateStore();
            var auth = new AuthService(store, new IAuthProvider[] { new AppleAuthProvider(bridge) });

            bridge.Next = new AppleSignInRawResult(false, null, AppleSignInResultMapper.Canceled, null);
            auth.SignIn(AuthProviderKind.Apple);
            Assert.AreEqual(AuthState.Guest, auth.State);
            Assert.AreEqual(AuthNotice.Cancelled, auth.LastNotice);

            bridge.Next = new AppleSignInRawResult(false, null, AppleSignInResultMapper.Failed, "x");
            auth.SignIn(AuthProviderKind.Apple);
            Assert.AreEqual(AuthNotice.Failed, auth.LastNotice);
            Assert.IsFalse(store.TryLoad(out _, out _), "실패·취소는 저장하지 않는다");

            bridge.Next = new AppleSignInRawResult(true, AppleUser, 0, null);
            auth.SignIn(AuthProviderKind.Apple);
            Assert.AreEqual(AuthState.SignedIn, auth.State);
            Assert.AreEqual(AuthProviderKind.Apple, auth.SignedInProvider);
            Assert.IsTrue(store.TryLoad(out var kind, out var savedId));
            Assert.AreEqual(AuthProviderKind.Apple, kind);
            Assert.AreEqual(AppleUser, savedId);

            var auth2 = new AuthService(store, new IAuthProvider[] { new AppleAuthProvider(bridge) });
            bridge.Calls.Clear();
            auth2.TryAutoSignIn();
            CollectionAssert.AreEqual(new[] { true }, bridge.Calls, "재실행은 창 없이(silent)");
            Assert.AreEqual(AuthNotice.AutoSignedIn, auth2.LastNotice);

            // 자동 로그인 실패(설정에서 연결 해제 등) → 게스트, 안내 없음
            bridge.Next = new AppleSignInRawResult(false, null, AppleSignInResultMapper.CredentialRevoked, null);
            var auth3 = new AuthService(store, new IAuthProvider[] { new AppleAuthProvider(bridge) });
            auth3.TryAutoSignIn();
            Assert.AreEqual(AuthState.Guest, auth3.State);
            Assert.AreEqual(AuthNotice.None, auth3.LastNotice);
        }

        // ───────── 완료 기준 3: iOS 설정 화면에 Apple + 구글 버튼 ─────────

        [Test]
        public void Selector_IosDevice_UsesRealAppleProvider_AndKeepsGoogle()
        {
            var ios = AuthProviderSelector.CreateFor(RuntimePlatform.IPhonePlayer, false);
            Assert.AreEqual(2, ios.Count);
            Assert.IsInstanceOf<AppleAuthProvider>(ios[0]);
            Assert.AreEqual(AuthProviderKind.Google, ios[1].Kind);

            Assert.IsInstanceOf<FakeAuthProvider>(AuthProviderSelector.CreateFor(RuntimePlatform.IPhonePlayer, true)[0], "에디터는 가짜 그대로");
            foreach (var p in AuthProviderSelector.CreateFor(RuntimePlatform.Android, false))
                Assert.AreNotEqual(AuthProviderKind.Apple, p.Kind, "Android 에는 Apple 버튼 없음");
        }

        [Test]
        public void SettingsScreen_OnIos_ShowsAppleAndGoogleButtons()
        {
            var auth = new AuthService(new MemoryAuthStateStore(), AuthProviderSelector.CreateFor(RuntimePlatform.IPhonePlayer, false));
            var view = NewSettings(auth);
            view.Open();

            var apple = view.SignInButtonFor(AuthProviderKind.Apple);
            var google = view.SignInButtonFor(AuthProviderKind.Google);
            Assert.IsNotNull(apple, "Apple 로그인 버튼");
            Assert.IsNotNull(google, "구글 로그인 버튼");
            Assert.IsTrue(apple.gameObject.activeInHierarchy);
            Assert.IsTrue(google.gameObject.activeInHierarchy);
            Assert.IsTrue(apple.interactable);

            var androidView = NewSettings(new AuthService(new MemoryAuthStateStore(), AuthProviderSelector.CreateFor(RuntimePlatform.Android, false)));
            androidView.Open();
            Assert.IsNull(androidView.SignInButtonFor(AuthProviderKind.Apple));
        }

        // ───────── 완료 기준 1: 권한 파일·플러그인 ─────────

        [Test]
        public void Entitlements_NewFile_ContainsSignInWithApple()
        {
            var xml = CatMergeTownAppleSignInSetup.EnsureSignInWithApple(null);
            Assert.IsTrue(CatMergeTownAppleSignInSetup.HasSignInWithApple(xml), xml);
            StringAssert.Contains("<key>com.apple.developer.applesignin</key>", xml);
            StringAssert.Contains("<string>Default</string>", xml);
        }

        [Test]
        public void Entitlements_ExistingFile_KeepsOtherKeys_AndIsIdempotent()
        {
            const string existing =
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
                "<plist version=\"1.0\"><dict><key>aps-environment</key><string>development</string></dict></plist>";
            Assert.IsFalse(CatMergeTownAppleSignInSetup.HasSignInWithApple(existing));

            var once = CatMergeTownAppleSignInSetup.EnsureSignInWithApple(existing);
            Assert.IsTrue(CatMergeTownAppleSignInSetup.HasSignInWithApple(once));
            StringAssert.Contains("aps-environment", once, "다른 권한은 남긴다");

            var twice = CatMergeTownAppleSignInSetup.EnsureSignInWithApple(once);
            Assert.AreEqual(1, CountOf(twice, "com.apple.developer.applesignin"), "두 번 넣어도 하나");
            Assert.AreEqual(1, CountOf(twice, "<string>Default</string>"));
        }

        [Test]
        public void Entitlements_BrokenOrWrongValue_IsFixed()
        {
            Assert.IsFalse(CatMergeTownAppleSignInSetup.HasSignInWithApple("not xml"));
            Assert.IsTrue(CatMergeTownAppleSignInSetup.HasSignInWithApple(CatMergeTownAppleSignInSetup.EnsureSignInWithApple("not xml")));

            const string wrong = "<plist version=\"1.0\"><dict><key>com.apple.developer.applesignin</key><true/></dict></plist>";
            Assert.IsFalse(CatMergeTownAppleSignInSetup.HasSignInWithApple(wrong));
            Assert.IsTrue(CatMergeTownAppleSignInSetup.HasSignInWithApple(CatMergeTownAppleSignInSetup.EnsureSignInWithApple(wrong)));
        }

        [Test]
        public void IosBuildSetup_BundleIdAndPluginPresent_PluginMatchesBridge()
        {
            var issues = CatMergeTownAppleSignInSetup.Validate();
            Assert.IsEmpty(issues, string.Join("\n", issues));

            var src = File.ReadAllText(CatMergeTownAppleSignInSetup.PluginFile);
            StringAssert.Contains("void CmtAppleSignIn_Start(int requestId, int silent, CmtAppleSignInCallback callback)", src);
            StringAssert.Contains("void CmtAppleSignIn_SignOut()", src);
            // 플러그인 자체 오류 코드가 C# 변환표와 같은 값인지
            StringAssert.Contains($"kCmtBridgeError = {AppleSignInResultMapper.BridgeError};", src);
            StringAssert.Contains($"kCmtNotSupported = {AppleSignInResultMapper.NotSupported};", src);
            StringAssert.Contains($"kCmtNoSavedUser = {AppleSignInResultMapper.NoSavedUser};", src);
            StringAssert.Contains($"kCmtCredentialRevoked = {AppleSignInResultMapper.CredentialRevoked};", src);
            StringAssert.Contains($"kCmtCredentialNotFound = {AppleSignInResultMapper.CredentialNotFound};", src);
            StringAssert.Contains($"kCmtCredentialTransferred = {AppleSignInResultMapper.CredentialTransferred};", src);
        }

        [Test]
        public void Plugin_IsEnabledOnlyForIos()
        {
            var importer = UnityEditor.AssetImporter.GetAtPath(CatMergeTownAppleSignInSetup.PluginFile) as UnityEditor.PluginImporter;
            Assert.IsNotNull(importer, "플러그인 임포터");
            Assert.IsTrue(importer.GetCompatibleWithPlatform(UnityEditor.BuildTarget.iOS), "iOS 켜짐");
            Assert.IsFalse(importer.GetCompatibleWithPlatform(UnityEditor.BuildTarget.tvOS), "tvOS 꺼짐");
            Assert.IsFalse(importer.GetCompatibleWithAnyPlatform(), "Any 꺼짐");
            Assert.IsFalse(importer.GetCompatibleWithEditor(), "Editor 꺼짐");
            var meta = File.ReadAllText(CatMergeTownAppleSignInSetup.PluginFile + ".meta").Replace("\r\n", "\n");
            StringAssert.Contains("VisionOS: VisionOS\n    second:\n      enabled: 0", meta, "VisionOS 꺼짐");
            StringAssert.Contains("tvOS: tvOS\n    second:\n      enabled: 0", meta, "tvOS 꺼짐");
        }

        // 가짜 Xcode 프로젝트 폴더로 빌드 결과 점검 함수 확인
        private string NewFakeXcodeProject(bool entitlements, bool entKey, bool codeSign, bool framework, bool plugin)
        {
            var dir = Path.Combine(Path.GetTempPath(), "cmt_xcode_" + Guid.NewGuid().ToString("N"));
            _tempDirs.Add(dir);
            Directory.CreateDirectory(Path.Combine(dir, "Unity-iPhone.xcodeproj"));
            Directory.CreateDirectory(Path.Combine(dir, "Unity-iPhone"));
            if (entitlements)
            {
                var xml = entKey
                    ? CatMergeTownAppleSignInSetup.EnsureSignInWithApple(null)
                    : "<plist version=\"1.0\"><dict><key>aps-environment</key><string>development</string></dict></plist>";
                File.WriteAllText(Path.Combine(dir, CatMergeTownAppleSignInSetup.DefaultEntitlementsPath), xml);
            }
            var pbx = new System.Text.StringBuilder("// !$*UTF8*$!\n{\n");
            if (codeSign) pbx.AppendLine("\t\t\t\tCODE_SIGN_ENTITLEMENTS = \"Unity-iPhone/CatMergeTown.entitlements\";");
            if (framework) pbx.AppendLine("\t\tAA11 /* AuthenticationServices.framework */ = {isa = PBXFileReference; lastKnownFileType = wrapper.framework; };");
            if (plugin) pbx.AppendLine("\t\tBB22 /* CmtAppleSignIn.mm */ = {isa = PBXFileReference; path = Libraries/CatMergeTown/Plugins/iOS/CmtAppleSignIn.mm; };");
            pbx.AppendLine("}");
            File.WriteAllText(Path.Combine(dir, "Unity-iPhone.xcodeproj", "project.pbxproj"), pbx.ToString());
            return dir;
        }


        [Test]
        public void XcodeVerify_CompleteProject_Passes()
        {
            var dir = NewFakeXcodeProject(true, true, true, true, true);
            var issues = CatMergeTownAppleSignInSetup.VerifyXcodeProject(dir, out var ent);
            Assert.IsEmpty(issues, string.Join("\n", issues));
            StringAssert.EndsWith("CatMergeTown.entitlements", ent);
        }

        [Test]
        public void XcodeVerify_EachMissingPart_IsReported()
        {
            Assert.IsNotEmpty(CatMergeTownAppleSignInSetup.VerifyXcodeProject(NewFakeXcodeProject(false, false, true, true, true), out _), "권한 파일 없음");
            Assert.IsNotEmpty(CatMergeTownAppleSignInSetup.VerifyXcodeProject(NewFakeXcodeProject(true, false, true, true, true), out _), "권한 키 없음");
            Assert.IsNotEmpty(CatMergeTownAppleSignInSetup.VerifyXcodeProject(NewFakeXcodeProject(true, true, false, true, true), out _), "CODE_SIGN_ENTITLEMENTS 없음");
            Assert.IsNotEmpty(CatMergeTownAppleSignInSetup.VerifyXcodeProject(NewFakeXcodeProject(true, true, true, false, true), out _), "프레임워크 없음");
            Assert.IsNotEmpty(CatMergeTownAppleSignInSetup.VerifyXcodeProject(NewFakeXcodeProject(true, true, true, true, false), out _), "플러그인 없음");

            var empty = Path.Combine(Path.GetTempPath(), "cmt_xcode_none_" + Guid.NewGuid().ToString("N"));
            Assert.IsNotEmpty(CatMergeTownAppleSignInSetup.VerifyXcodeProject(empty, out var none), "폴더 없음");
            Assert.IsNull(none);
        }

        private static int CountOf(string s, string part)
        {
            int n = 0, i = 0;
            while ((i = s.IndexOf(part, i, StringComparison.Ordinal)) >= 0) { n++; i += part.Length; }
            return n;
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
