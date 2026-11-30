using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Auth
{
    /// <summary>가짜 로그인 시도 결과 (에디터·테스트에서 고른다).</summary>
    public enum FakeAuthOutcome
    {
        Success,
        Fail,
        Cancel,
    }

    /// <summary>
    /// 에디터·테스트용 가짜 로그인 (T-056). 창 없이 즉시 결과를 돌려준다.
    /// NextOutcome 으로 성공·실패·취소를 고른다. 자동 로그인(silent)은 SilentSucceeds 를 따른다.
    /// </summary>
    public sealed class FakeAuthProvider : IAuthProvider
    {
        public const string DefaultUserId = "fake_editor_user";

        public AuthProviderKind Kind => AuthProviderKind.Fake;
        public string UserId { get; set; }
        public FakeAuthOutcome NextOutcome { get; set; } = FakeAuthOutcome.Success;
        public bool SilentSucceeds { get; set; } = true;
        public int SignInCount { get; private set; }
        public int SilentSignInCount { get; private set; }
        public int SignOutCount { get; private set; }
        public string CurrentUserId { get; private set; }

        public FakeAuthProvider(string userId = DefaultUserId) => UserId = userId;

        public void SignIn(bool silent, Action<AuthResult> done)
        {
            AuthResult result;
            if (silent)
            {
                SilentSignInCount++;
                result = SilentSucceeds ? AuthResult.Success(UserId) : AuthResult.Failed("fake silent sign-in off");
            }
            else
            {
                SignInCount++;
                switch (NextOutcome)
                {
                    case FakeAuthOutcome.Fail: result = AuthResult.Failed("fake failure"); break;
                    case FakeAuthOutcome.Cancel: result = AuthResult.Cancelled(); break;
                    default: result = AuthResult.Success(UserId); break;
                }
            }
            CurrentUserId = result.IsSuccess ? result.UserId : CurrentUserId;
            done?.Invoke(result);
        }

        public void SignOut()
        {
            SignOutCount++;
            CurrentUserId = null;
        }
    }

    /// <summary>
    /// 아직 SDK 가 연결되지 않은 로그인 자리 (T-056). 항상 "쓸 수 없음"을 돌려준다.
    /// T-057 부터 Android 구글은 GoogleAuthProvider, T-058 부터 iOS Apple 은 AppleAuthProvider 를 쓰고, iOS 구글은 아직 이 자리다.
    /// </summary>
    public sealed class UnlinkedNativeAuthProvider : IAuthProvider
    {
        public AuthProviderKind Kind { get; }
        public string CurrentUserId => null;

        public UnlinkedNativeAuthProvider(AuthProviderKind kind) => Kind = kind;

        public void SignIn(bool silent, Action<AuthResult> done)
        {
            Debug.Log($"[CatMergeTown] {Kind} 로그인 SDK 가 아직 연결되지 않았다 (게스트로 계속).");
            done?.Invoke(AuthResult.Unavailable($"{Kind} SDK not linked"));
        }

        public void SignOut() { }
    }

    /// <summary>플랫폼별 로그인 제공자 선택 (Android=구글, iOS=Apple+구글, 에디터=가짜, 그 밖=없음·게스트만).</summary>
    public static class AuthProviderSelector
    {
        public static List<AuthProviderKind> KindsFor(RuntimePlatform platform, bool isEditor)
        {
            if (isEditor) return new List<AuthProviderKind> { AuthProviderKind.Fake };
            switch (platform)
            {
                case RuntimePlatform.Android: return new List<AuthProviderKind> { AuthProviderKind.Google };
                case RuntimePlatform.IPhonePlayer: return new List<AuthProviderKind> { AuthProviderKind.Apple, AuthProviderKind.Google };
                default: return new List<AuthProviderKind>();
            }
        }

        /// <summary>플랫폼과 무관한 기본 제공자 (가짜 또는 SDK 미연결 자리).</summary>
        public static IAuthProvider Create(AuthProviderKind kind) =>
            kind == AuthProviderKind.Fake ? new FakeAuthProvider() : (IAuthProvider)new UnlinkedNativeAuthProvider(kind);

        /// <summary>
        /// 이 플랫폼에서 쓸 제공자. T-057: Android 기기(에디터 아님)의 구글 = 실제 구글 로그인 SDK.
        /// T-058: iOS 기기의 Apple = 실제 Sign in with Apple. iOS 구글은 아직 SDK 미연결 자리.
        /// </summary>
        public static IAuthProvider Create(AuthProviderKind kind, RuntimePlatform platform, bool isEditor)
        {
            if (kind == AuthProviderKind.Google && platform == RuntimePlatform.Android && !isEditor)
                return new GoogleAuthProvider(new AndroidGoogleSignInBridge());
            if (kind == AuthProviderKind.Apple && platform == RuntimePlatform.IPhonePlayer && !isEditor)
                return new AppleAuthProvider(new IosAppleSignInBridge());
            return Create(kind);
        }

        public static List<IAuthProvider> CreateFor(RuntimePlatform platform, bool isEditor)
        {
            var list = new List<IAuthProvider>();
            foreach (var kind in KindsFor(platform, isEditor)) list.Add(Create(kind, platform, isEditor));
            return list;
        }
    }
}
