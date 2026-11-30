// T-058 Sign in with Apple — CatMergeTown iOS 네이티브 플러그인.
// C# 쪽: Scripts/Runtime/Auth/AppleAuthProvider.cs (IosAppleSignInBridge)
// 결과 코드: 성공 0, ASAuthorizationErrorCode(1000~), 플러그인 자체 코드(음수, AppleSignInResultMapper 와 같은 값).
// 이름·이메일은 요청하지 않는다 (사용자 ID 만 쓴다).
// Xcode 프로젝트 후처리(CatMergeTownAppleSignInSetup)가 AuthenticationServices.framework 와 권한 파일을 넣는다.

#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <AuthenticationServices/AuthenticationServices.h>

typedef void (*CmtAppleSignInCallback)(int requestId, int success, const char* userId, int errorCode, const char* message);

static const int kCmtBridgeError = -1;
static const int kCmtNotSupported = -2;
static const int kCmtNoSavedUser = -3;
static const int kCmtCredentialRevoked = -4;
static const int kCmtCredentialNotFound = -5;
static const int kCmtCredentialTransferred = -6;

static NSString* const kCmtSavedUserKey = @"cmt_apple_signin_user_id";

static void CmtSendResult(CmtAppleSignInCallback cb, int requestId, BOOL success, NSString* userId, int code, NSString* message)
{
    if (cb == NULL) return;
    // 문자열 포인터는 콜백이 끝날 때까지만 유효하다 (C# 쪽에서 바로 string 으로 복사된다).
    cb(requestId, success ? 1 : 0,
       userId != nil ? [userId UTF8String] : NULL,
       code,
       message != nil ? [message UTF8String] : NULL);
}

static void CmtSendOnMain(CmtAppleSignInCallback cb, int requestId, BOOL success, NSString* userId, int code, NSString* message)
{
    if ([NSThread isMainThread])
    {
        CmtSendResult(cb, requestId, success, userId, code, message);
        return;
    }
    dispatch_async(dispatch_get_main_queue(), ^{
        CmtSendResult(cb, requestId, success, userId, code, message);
    });
}

API_AVAILABLE(ios(13.0))
@interface CmtAppleSignInRequest : NSObject <ASAuthorizationControllerDelegate, ASAuthorizationControllerPresentationContextProviding>
@property (nonatomic, assign) int requestId;
@property (nonatomic, assign) CmtAppleSignInCallback callback;
@property (nonatomic, strong) ASAuthorizationController* controller;
@end

// 진행 중인 요청을 붙잡아 둔다 (ASAuthorizationController 의 delegate 는 weak).
static NSMutableSet* g_cmtActiveRequests = nil;

@implementation CmtAppleSignInRequest

- (void)finishSuccess:(BOOL)success userId:(NSString*)userId code:(int)code message:(NSString*)message
{
    CmtSendOnMain(self.callback, self.requestId, success, userId, code, message);
    self.controller = nil;
    [g_cmtActiveRequests removeObject:self];
}

- (void)authorizationController:(ASAuthorizationController*)controller didCompleteWithAuthorization:(ASAuthorization*)authorization
{
    if ([authorization.credential isKindOfClass:[ASAuthorizationAppleIDCredential class]])
    {
        ASAuthorizationAppleIDCredential* credential = (ASAuthorizationAppleIDCredential*)authorization.credential;
        NSString* user = credential.user;
        if (user.length > 0)
        {
            [[NSUserDefaults standardUserDefaults] setObject:user forKey:kCmtSavedUserKey];
            [[NSUserDefaults standardUserDefaults] synchronize];
        }
        [self finishSuccess:YES userId:user code:0 message:nil];
        return;
    }
    [self finishSuccess:NO userId:nil code:(int)ASAuthorizationErrorInvalidResponse message:@"unexpected credential type"];
}

- (void)authorizationController:(ASAuthorizationController*)controller didCompleteWithError:(NSError*)error
{
    int code = error != nil ? (int)error.code : (int)ASAuthorizationErrorUnknown;
    [self finishSuccess:NO userId:nil code:code message:error.localizedDescription];
}

- (ASPresentationAnchor)presentationAnchorForAuthorizationController:(ASAuthorizationController*)controller
{
    UIWindow* window = nil;
    for (UIWindow* w in [UIApplication sharedApplication].windows)
    {
        if (w.isKeyWindow) { window = w; break; }
    }
    if (window == nil) window = [UIApplication sharedApplication].windows.firstObject;
    return window;
}

@end

API_AVAILABLE(ios(13.0))
static void CmtStartInteractive(int requestId, CmtAppleSignInCallback cb)
{
    ASAuthorizationAppleIDProvider* provider = [[ASAuthorizationAppleIDProvider alloc] init];
    ASAuthorizationAppleIDRequest* request = [provider createRequest];
    request.requestedScopes = @[]; // 이름·이메일 요청 안 함

    CmtAppleSignInRequest* holder = [[CmtAppleSignInRequest alloc] init];
    holder.requestId = requestId;
    holder.callback = cb;
    holder.controller = [[ASAuthorizationController alloc] initWithAuthorizationRequests:@[request]];
    holder.controller.delegate = holder;
    holder.controller.presentationContextProvider = holder;

    if (g_cmtActiveRequests == nil) g_cmtActiveRequests = [[NSMutableSet alloc] init];
    [g_cmtActiveRequests addObject:holder];
    [holder.controller performRequests];
}

API_AVAILABLE(ios(13.0))
static void CmtStartSilent(int requestId, CmtAppleSignInCallback cb)
{
    NSString* saved = [[NSUserDefaults standardUserDefaults] stringForKey:kCmtSavedUserKey];
    if (saved.length == 0)
    {
        CmtSendOnMain(cb, requestId, NO, nil, kCmtNoSavedUser, @"no saved apple user");
        return;
    }

    ASAuthorizationAppleIDProvider* provider = [[ASAuthorizationAppleIDProvider alloc] init];
    [provider getCredentialStateForUserID:saved completion:^(ASAuthorizationAppleIDProviderCredentialState state, NSError* error) {
        switch (state)
        {
            case ASAuthorizationAppleIDProviderCredentialAuthorized:
                CmtSendOnMain(cb, requestId, YES, saved, 0, nil);
                break;
            case ASAuthorizationAppleIDProviderCredentialRevoked:
                [[NSUserDefaults standardUserDefaults] removeObjectForKey:kCmtSavedUserKey];
                CmtSendOnMain(cb, requestId, NO, nil, kCmtCredentialRevoked, error.localizedDescription);
                break;
            case ASAuthorizationAppleIDProviderCredentialTransferred:
                CmtSendOnMain(cb, requestId, NO, nil, kCmtCredentialTransferred, error.localizedDescription);
                break;
            default:
                CmtSendOnMain(cb, requestId, NO, nil, kCmtCredentialNotFound, error.localizedDescription);
                break;
        }
    }];
}

extern "C" {

void CmtAppleSignIn_Start(int requestId, int silent, CmtAppleSignInCallback callback)
{
    @try
    {
        if (@available(iOS 13.0, *))
        {
            if (silent != 0) CmtStartSilent(requestId, callback);
            else CmtStartInteractive(requestId, callback);
        }
        else
        {
            CmtSendOnMain(callback, requestId, NO, nil, kCmtNotSupported, @"Sign in with Apple requires iOS 13");
        }
    }
    @catch (NSException* e)
    {
        CmtSendOnMain(callback, requestId, NO, nil, kCmtBridgeError, e.reason);
    }
}

void CmtAppleSignIn_SignOut()
{
    // Apple 은 앱에서 로그아웃 API 를 주지 않는다 — 자동 로그인에 쓰는 저장 ID 만 지운다.
    [[NSUserDefaults standardUserDefaults] removeObjectForKey:kCmtSavedUserKey];
}

}
