using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace CatMergeTown.Auth
{
    /// <summary>Apple 로그인과 직접 이야기하는 부분 (T-058). 테스트는 가짜 다리를 넣어 응답을 흉내 낸다.</summary>
    public interface IAppleSignInBridge
    {
        /// <summary>
        /// silent = 창 없이: 이 기기에 저장된 Apple 사용자 ID 의 자격 증명 상태만 확인한다.
        /// 결과는 메인 스레드에서 돌려준다.
        /// </summary>
        void SignIn(bool silent, Action<AppleSignInRawResult> done);
        void SignOut();
    }

    /// <summary>
    /// Apple 로그인 제공자 (T-058). N11(T-056) IAuthProvider 를 구현해 AuthService·설정 화면을 그대로 쓴다.
    /// 응답은 AppleSignInResultMapper 로 AuthResult 로 바꾼다. 이름·이메일은 요청하지 않는다 (사용자 ID 만 쓴다).
    /// </summary>
    public sealed class AppleAuthProvider : IAuthProvider
    {
        private readonly IAppleSignInBridge _bridge;

        public AppleAuthProvider(IAppleSignInBridge bridge) => _bridge = bridge;

        public AuthProviderKind Kind => AuthProviderKind.Apple;
        public string CurrentUserId { get; private set; }

        public void SignIn(bool silent, Action<AuthResult> done)
        {
            if (_bridge == null)
            {
                done?.Invoke(AuthResult.Unavailable("apple bridge missing"));
                return;
            }
            try
            {
                _bridge.SignIn(silent, raw =>
                {
                    var result = AppleSignInResultMapper.Map(raw);
                    if (result.IsSuccess) CurrentUserId = result.UserId;
                    done?.Invoke(result);
                });
            }
            catch (Exception e)
            {
                done?.Invoke(AuthResult.Unavailable("apple bridge: " + e.Message));
            }
        }

        public void SignOut()
        {
            CurrentUserId = null;
            try { _bridge?.SignOut(); }
            catch (Exception e) { Debug.LogWarning("[CatMergeTown] Apple 로그아웃 오류: " + e.Message); }
        }
    }

    /// <summary>
    /// 실제 iOS 다리 (T-058): Plugins/iOS/CmtAppleSignIn.mm 의 C 함수를 부른다.
    /// iOS 기기에서만 동작한다 (에디터·다른 플랫폼에서는 호출하면 예외 → 제공자가 "쓸 수 없음"으로 바꾼다).
    /// 네이티브 콜백은 iOS 메인 스레드(= Unity 메인 스레드)에서 온다.
    /// </summary>
    public sealed class IosAppleSignInBridge : IAppleSignInBridge
    {
        /// <summary>네이티브 콜백 서명: (요청 번호, 성공 1/0, 사용자 ID, 오류 코드, 메시지).</summary>
        public delegate void NativeCallback(int requestId, int success, string userId, int errorCode, string message);

        private static readonly Dictionary<int, Action<AppleSignInRawResult>> Pending =
            new Dictionary<int, Action<AppleSignInRawResult>>();
        private static int _nextId;

        public void SignIn(bool silent, Action<AppleSignInRawResult> done)
        {
            int id = ++_nextId;
            Pending[id] = done;
            try
            {
                Start(id, silent);
            }
            catch
            {
                Pending.Remove(id);
                throw;
            }
        }

        public void SignOut() => NativeSignOut();

        /// <summary>네이티브 → C# (테스트에서도 직접 불러 요청 번호 처리를 확인할 수 있다).</summary>
        [AOT.MonoPInvokeCallback(typeof(NativeCallback))]
        public static void OnNativeResult(int requestId, int success, string userId, int errorCode, string message)
        {
            if (!Pending.TryGetValue(requestId, out var done)) return;
            Pending.Remove(requestId);
            done?.Invoke(new AppleSignInRawResult(success != 0, userId, errorCode, message));
        }

        public static int PendingCount => Pending.Count;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void CmtAppleSignIn_Start(int requestId, int silent, NativeCallback callback);
        [DllImport("__Internal")] private static extern void CmtAppleSignIn_SignOut();

        private static void Start(int id, bool silent) => CmtAppleSignIn_Start(id, silent ? 1 : 0, OnNativeResult);
        private static void NativeSignOut() => CmtAppleSignIn_SignOut();
#else
        private static void Start(int id, bool silent) =>
            throw new PlatformNotSupportedException("Sign in with Apple 은 iOS 기기에서만 쓸 수 있다");
        private static void NativeSignOut() { }
#endif
    }
}
