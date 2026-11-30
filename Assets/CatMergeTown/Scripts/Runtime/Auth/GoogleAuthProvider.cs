using System;
using System.Threading;
using UnityEngine;

namespace CatMergeTown.Auth
{
    /// <summary>구글 로그인 SDK 와 직접 이야기하는 부분 (T-057). 테스트는 가짜 다리를 넣어 SDK 응답을 흉내 낸다.</summary>
    public interface IGoogleSignInBridge
    {
        /// <summary>silent = 창 없이 이전 계정으로만. 결과는 메인 스레드에서 돌려준다.</summary>
        void SignIn(bool silent, Action<GoogleSignInRawResult> done);
        void SignOut();
    }

    /// <summary>
    /// 구글 로그인 제공자 (T-057). N11(T-056) IAuthProvider 를 구현해 AuthService·설정 화면을 그대로 쓴다.
    /// SDK 응답은 GoogleSignInResultMapper 로 AuthResult 로 바꾼다.
    /// </summary>
    public sealed class GoogleAuthProvider : IAuthProvider
    {
        private readonly IGoogleSignInBridge _bridge;

        public GoogleAuthProvider(IGoogleSignInBridge bridge) => _bridge = bridge;

        public AuthProviderKind Kind => AuthProviderKind.Google;
        public string CurrentUserId { get; private set; }

        public void SignIn(bool silent, Action<AuthResult> done)
        {
            if (_bridge == null)
            {
                done?.Invoke(AuthResult.Unavailable("google bridge missing"));
                return;
            }
            try
            {
                _bridge.SignIn(silent, raw =>
                {
                    var result = GoogleSignInResultMapper.Map(raw);
                    if (result.IsSuccess) CurrentUserId = result.UserId;
                    done?.Invoke(result);
                });
            }
            catch (Exception e)
            {
                done?.Invoke(AuthResult.Unavailable("google bridge: " + e.Message));
            }
        }

        public void SignOut()
        {
            CurrentUserId = null;
            try { _bridge?.SignOut(); }
            catch (Exception e) { Debug.LogWarning("[CatMergeTown] 구글 로그아웃 오류: " + e.Message); }
        }
    }

    /// <summary>
    /// 실제 Android 다리 (T-057): Plugins/Android/CmtGoogleSignIn.androidlib 의 Java 클래스를 부른다.
    /// Android 기기에서만 쓴다 (에디터는 가짜 로그인).
    /// </summary>
    public sealed class AndroidGoogleSignInBridge : IGoogleSignInBridge
    {
        public const string JavaClass = "com.nosoeugyub.catmergetown.googlesignin.CmtGoogleSignIn";
        public const string JavaCallback = JavaClass + "$Callback";

        public void SignIn(bool silent, Action<GoogleSignInRawResult> done)
        {
            var context = SynchronizationContext.Current; // Unity 메인 스레드
            var proxy = new CallbackProxy(raw =>
            {
                if (context != null) context.Post(_ => done?.Invoke(raw), null);
                else done?.Invoke(raw);
            });
            using (var cls = new AndroidJavaClass(JavaClass))
            using (var activity = CurrentActivity())
                cls.CallStatic(silent ? "silentSignIn" : "signIn", activity, proxy);
        }

        public void SignOut()
        {
            using (var cls = new AndroidJavaClass(JavaClass))
            using (var activity = CurrentActivity())
                cls.CallStatic("signOut", activity);
        }

        private static AndroidJavaObject CurrentActivity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        private sealed class CallbackProxy : AndroidJavaProxy
        {
            private readonly Action<GoogleSignInRawResult> _done;

            public CallbackProxy(Action<GoogleSignInRawResult> done) : base(JavaCallback) => _done = done;

            // Java: void onResult(boolean success, String userId, int statusCode, String message)
            [UnityEngine.Scripting.Preserve]
            public void onResult(bool success, string userId, int statusCode, string message) =>
                _done(new GoogleSignInRawResult(success, userId, statusCode, message));
        }
    }
}
