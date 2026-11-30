namespace CatMergeTown.Auth
{
    /// <summary>구글 로그인 SDK 가 돌려준 값 그대로 (T-057). Android 다리(Java)가 이 네 값을 넘긴다.</summary>
    public readonly struct GoogleSignInRawResult
    {
        public bool Success { get; }
        public string UserId { get; }
        /// <summary>GoogleSignInStatusCodes / CommonStatusCodes 값 (성공 = 0, 다리 오류 = -1).</summary>
        public int StatusCode { get; }
        public string Message { get; }

        public GoogleSignInRawResult(bool success, string userId, int statusCode, string message)
        {
            Success = success;
            UserId = userId;
            StatusCode = statusCode;
            Message = message;
        }
    }

    /// <summary>
    /// 구글 로그인 SDK 응답 → N11(T-056) AuthResult 변환 (T-057).
    /// 상태 코드 값은 Google Play services 공개 상수와 같다.
    /// </summary>
    public static class GoogleSignInResultMapper
    {
        /// <summary>다리(Java) 쪽 예외 — SDK 가 코드를 주지 않았다.</summary>
        public const int BridgeError = -1;

        // CommonStatusCodes
        public const int ServiceMissing = 1;
        public const int ServiceVersionUpdateRequired = 2;
        public const int ServiceDisabled = 3;
        public const int SignInRequired = 4;
        public const int NetworkError = 7;
        public const int InternalError = 8;
        public const int ServiceInvalid = 9;
        public const int DeveloperError = 10;
        public const int Canceled = 16;
        public const int ApiNotConnected = 17;

        // GoogleSignInStatusCodes
        public const int SignInFailed = 12500;
        public const int SignInCancelled = 12501;
        public const int SignInCurrentlyInProgress = 12502;

        public static AuthResult Map(GoogleSignInRawResult raw)
        {
            if (raw.Success)
            {
                return string.IsNullOrEmpty(raw.UserId)
                    ? AuthResult.Failed("google: success without user id")
                    : AuthResult.Success(raw.UserId);
            }

            string detail = $"google {raw.StatusCode} {Describe(raw.StatusCode)}"
                            + (string.IsNullOrEmpty(raw.Message) ? "" : $": {raw.Message}");
            switch (raw.StatusCode)
            {
                case SignInCancelled:
                case Canceled:
                    return AuthResult.Cancelled();
                case ServiceMissing:
                case ServiceVersionUpdateRequired:
                case ServiceDisabled:
                case ServiceInvalid:
                case ApiNotConnected:
                    return AuthResult.Unavailable(detail);
                default:
                    return AuthResult.Failed(detail);
            }
        }

        public static AuthResult Map(bool success, string userId, int statusCode, string message) =>
            Map(new GoogleSignInRawResult(success, userId, statusCode, message));

        /// <summary>로그용 짧은 설명 (화면에는 보여 주지 않는다).</summary>
        public static string Describe(int statusCode)
        {
            switch (statusCode)
            {
                case 0: return "SUCCESS";
                case BridgeError: return "BRIDGE_ERROR";
                case ServiceMissing: return "SERVICE_MISSING";
                case ServiceVersionUpdateRequired: return "SERVICE_VERSION_UPDATE_REQUIRED";
                case ServiceDisabled: return "SERVICE_DISABLED";
                case SignInRequired: return "SIGN_IN_REQUIRED";
                case NetworkError: return "NETWORK_ERROR";
                case InternalError: return "INTERNAL_ERROR";
                case ServiceInvalid: return "SERVICE_INVALID";
                case DeveloperError: return "DEVELOPER_ERROR (패키지 이름·SHA-1 이 구글 콘솔과 맞는지 확인)";
                case Canceled: return "CANCELED";
                case ApiNotConnected: return "API_NOT_CONNECTED";
                case SignInFailed: return "SIGN_IN_FAILED";
                case SignInCancelled: return "SIGN_IN_CANCELLED";
                case SignInCurrentlyInProgress: return "SIGN_IN_CURRENTLY_IN_PROGRESS";
                default: return "UNKNOWN";
            }
        }
    }
}
