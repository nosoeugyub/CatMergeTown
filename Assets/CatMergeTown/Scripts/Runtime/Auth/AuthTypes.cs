using System;

namespace CatMergeTown.Auth
{
    /// <summary>로그인 제공자 종류 (T-056). 저장값은 이 이름(문자열)으로 남긴다.</summary>
    public enum AuthProviderKind
    {
        /// <summary>에디터·테스트용 가짜 로그인.</summary>
        Fake,
        Google,
        Apple,
    }

    /// <summary>로그인 시도 결과.</summary>
    public enum AuthResultStatus
    {
        Success,
        Failed,
        Cancelled,
        /// <summary>이 기기·빌드에서 쓸 수 없는 제공자 (SDK 미연결 등).</summary>
        Unavailable,
    }

    /// <summary>제공자가 돌려주는 로그인 결과.</summary>
    public readonly struct AuthResult
    {
        public AuthResultStatus Status { get; }
        /// <summary>성공일 때 사용자 ID. 그 밖에는 null.</summary>
        public string UserId { get; }
        /// <summary>로그용 상세 내용 (화면에 그대로 보여 주지 않는다).</summary>
        public string Detail { get; }

        public AuthResult(AuthResultStatus status, string userId = null, string detail = null)
        {
            Status = status;
            UserId = status == AuthResultStatus.Success ? userId : null;
            Detail = detail;
        }

        public bool IsSuccess => Status == AuthResultStatus.Success && !string.IsNullOrEmpty(UserId);

        public static AuthResult Success(string userId) => new AuthResult(AuthResultStatus.Success, userId);
        public static AuthResult Failed(string detail = null) => new AuthResult(AuthResultStatus.Failed, null, detail);
        public static AuthResult Cancelled() => new AuthResult(AuthResultStatus.Cancelled);
        public static AuthResult Unavailable(string detail = null) => new AuthResult(AuthResultStatus.Unavailable, null, detail);
    }

    /// <summary>현재 로그인 상태. 로그인하지 않으면 게스트로 게임 전체를 할 수 있다.</summary>
    public enum AuthState
    {
        Guest,
        SigningIn,
        SignedIn,
    }

    /// <summary>설정 화면에 보여 줄 안내 문구 종류 (문구 자체는 화면 쪽 설정에 있다).</summary>
    public enum AuthNotice
    {
        None,
        SignedIn,
        AutoSignedIn,
        Failed,
        Cancelled,
        Unavailable,
        SignedOut,
    }

    /// <summary>
    /// 로그인 제공자 공통 인터페이스 (구글·Apple·가짜를 같은 방식으로 다룬다).
    /// 결과는 콜백으로 돌려준다 (실제 SDK 는 비동기). 같은 프레임에 바로 불러도 된다.
    /// </summary>
    public interface IAuthProvider
    {
        AuthProviderKind Kind { get; }

        /// <summary>로그인. silent = 앱 재실행 시 자동 로그인 (창을 띄우지 않고 이전 계정으로만 시도).</summary>
        void SignIn(bool silent, Action<AuthResult> done);

        /// <summary>로그아웃 (제공자 쪽 세션 정리).</summary>
        void SignOut();

        /// <summary>제공자가 알고 있는 현재 사용자 ID (로그인 안 됨 = null).</summary>
        string CurrentUserId { get; }
    }
}
