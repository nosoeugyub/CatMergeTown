namespace CatMergeTown.Auth
{
    /// <summary>
    /// Apple 로그인(AuthenticationServices) 이 돌려준 값 그대로 (T-058).
    /// iOS 네이티브 플러그인(Plugins/iOS/CmtAppleSignIn.mm)이 이 네 값을 넘긴다.
    /// </summary>
    public readonly struct AppleSignInRawResult
    {
        public bool Success { get; }
        /// <summary>ASAuthorizationAppleIDCredential.user (앱·팀마다 고정된 사용자 식별자).</summary>
        public string UserId { get; }
        /// <summary>ASAuthorizationError 코드 (1000~) 또는 플러그인 자체 코드 (음수). 성공 = 0.</summary>
        public int ErrorCode { get; }
        public string Message { get; }

        public AppleSignInRawResult(bool success, string userId, int errorCode, string message)
        {
            Success = success;
            UserId = userId;
            ErrorCode = errorCode;
            Message = message;
        }
    }

    /// <summary>
    /// Apple 로그인 응답 → N11(T-056) AuthResult 변환 (T-058).
    /// 1000~ 값은 Apple 공개 상수 ASAuthorizationErrorCode 와 같다. 음수는 플러그인(CmtAppleSignIn.mm)이 정한 값.
    /// </summary>
    public static class AppleSignInResultMapper
    {
        // 플러그인 자체 코드 (CmtAppleSignIn.mm 과 값이 같아야 한다)
        /// <summary>C#↔네이티브 호출 자체가 실패.</summary>
        public const int BridgeError = -1;
        /// <summary>iOS 13 미만 — Sign in with Apple 없음.</summary>
        public const int NotSupported = -2;
        /// <summary>자동 로그인: 이 기기에 저장된 Apple 사용자 ID 가 없다.</summary>
        public const int NoSavedUser = -3;
        /// <summary>자동 로그인: 사용자가 설정에서 이 앱의 Apple 로그인을 끊었다 (Revoked).</summary>
        public const int CredentialRevoked = -4;
        /// <summary>자동 로그인: 자격 증명을 찾을 수 없다 (NotFound).</summary>
        public const int CredentialNotFound = -5;
        /// <summary>자동 로그인: 다른 팀으로 이전된 앱 (Transferred).</summary>
        public const int CredentialTransferred = -6;

        // ASAuthorizationErrorCode
        public const int Unknown = 1000;
        public const int Canceled = 1001;
        public const int InvalidResponse = 1002;
        public const int NotHandled = 1003;
        public const int Failed = 1004;
        public const int NotInteractive = 1005;

        public static AuthResult Map(AppleSignInRawResult raw)
        {
            if (raw.Success)
            {
                return string.IsNullOrEmpty(raw.UserId)
                    ? AuthResult.Failed("apple: success without user id")
                    : AuthResult.Success(raw.UserId);
            }

            string detail = $"apple {raw.ErrorCode} {Describe(raw.ErrorCode)}"
                            + (string.IsNullOrEmpty(raw.Message) ? "" : $": {raw.Message}");
            switch (raw.ErrorCode)
            {
                case Canceled:
                    return AuthResult.Cancelled();
                case NotSupported:
                    return AuthResult.Unavailable(detail);
                default:
                    return AuthResult.Failed(detail);
            }
        }

        public static AuthResult Map(bool success, string userId, int errorCode, string message) =>
            Map(new AppleSignInRawResult(success, userId, errorCode, message));

        /// <summary>로그용 짧은 설명 (화면에는 보여 주지 않는다).</summary>
        public static string Describe(int code)
        {
            switch (code)
            {
                case 0: return "SUCCESS";
                case BridgeError: return "BRIDGE_ERROR";
                case NotSupported: return "NOT_SUPPORTED (iOS 13 미만)";
                case NoSavedUser: return "NO_SAVED_USER";
                case CredentialRevoked: return "CREDENTIAL_REVOKED";
                case CredentialNotFound: return "CREDENTIAL_NOT_FOUND";
                case CredentialTransferred: return "CREDENTIAL_TRANSFERRED";
                case Unknown: return "UNKNOWN (Sign in with Apple 권한·iCloud 로그인 확인)";
                case Canceled: return "CANCELED";
                case InvalidResponse: return "INVALID_RESPONSE";
                case NotHandled: return "NOT_HANDLED";
                case Failed: return "FAILED";
                case NotInteractive: return "NOT_INTERACTIVE";
                default: return "UNKNOWN_CODE";
            }
        }
    }
}
