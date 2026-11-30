# T-058 Apple 로그인 (iOS) 설정 방법

로그인은 선택 사항이다 (게스트로 게임 전체 가능, 클라우드 저장 없음). Apple 로그인도 **사용자 ID 를 얻어 설정 화면에 보여 주는 것**까지만 한다. 이름·이메일은 요청하지 않는다.

## 구성
| 부분 | 위치 | 하는 일 |
|---|---|---|
| 네이티브 플러그인 | `Assets/CatMergeTown/Plugins/iOS/CmtAppleSignIn.mm` | Apple `AuthenticationServices` 직접 호출 (외부 패키지 없음). 로그인 창 = `ASAuthorizationController`, 자동 로그인 = `getCredentialStateForUserID` |
| C# 다리 | `Scripts/Runtime/Auth/AppleAuthProvider.cs` (`IosAppleSignInBridge`) | `[DllImport("__Internal")]` 로 플러그인 호출, 요청 번호로 결과를 돌려줌 |
| 결과 변환 | `Scripts/Runtime/Auth/AppleSignInResultMapper.cs` | Apple 오류 코드 → N11 `AuthResult` (성공·취소·실패·쓸 수 없음) |
| 제공자 | `AppleAuthProvider` (`IAuthProvider`) | `AuthProviderSelector` 가 **iOS 기기에서만** 고른다. 에디터는 가짜 로그인 그대로 |
| Xcode 후처리 | `Scripts/Editor/CatMergeTownAppleSignInSetup.cs` | iOS 빌드 때 자동: `AuthenticationServices.framework` 연결(weak), Signing & Capabilities 에 Sign in with Apple, 권한 파일 `Unity-iPhone/CatMergeTown.entitlements` 에 `com.apple.developer.applesignin = [Default]` |
| 점검·빌드 메뉴 | `CatMergeTown/iOS/Check Apple Sign-In Setup` · `Switch Build Target To iOS` · `Build Xcode Project` | 번들 ID·플러그인 점검, Xcode 프로젝트 생성 후 권한 파일 확인 |

플러그인 응답 → 결과 형식:
| 응답 | 결과 | 설정 화면 안내 |
|---|---|---|
| 성공 + 사용자 ID (`credential.user`) | Success | 로그인했어요 + `ID: 001234.…` 줄 |
| 1001 CANCELED | Cancelled | 로그인을 취소했어요 |
| -2 iOS 13 미만 | Unavailable | 지금은 이 방법으로 로그인할 수 없어요 |
| 그 밖 (1000 UNKNOWN, 1002~1005, -1 다리 오류, 자동 로그인 -3 저장 ID 없음 / -4 연결 해제됨 / -5 찾을 수 없음 / -6 이전됨) | Failed (상세는 로그에만) | 로그인하지 못했어요 |

- 자동 로그인(앱 재실행): 마지막으로 로그인한 Apple 사용자 ID 를 기기(NSUserDefaults)에 두고 자격 증명 상태만 확인한다 → 창이 뜨지 않는다. 실패하면 조용히 게스트.
- 로그아웃: Apple 은 앱용 로그아웃 API 가 없다 → 기기에 둔 Apple 사용자 ID 와 N11 저장값만 지운다. 진행 저장(save.json)은 그대로.
- 최소 iOS 는 프로젝트 설정 12.0 그대로다. iOS 12 기기에서는 Apple 버튼을 누르면 "쓸 수 없음" 안내가 나온다.

## 사람이 준비할 것 (Apple 개발자 계정)
1. **Apple Developer → Certificates, Identifiers & Profiles → Identifiers**
   - App ID `com.nosoeugyub.catmergetown` (Player Settings iOS 번들 ID 와 같아야 한다)를 만들거나 연다.
   - Capabilities 에서 **Sign In with Apple** 체크 → "Enable as a primary App ID" → 저장.
2. **프로비저닝 프로파일**을 다시 만든다 (Capability 를 켠 뒤 만든 프로파일이어야 권한이 들어간다). Xcode 자동 서명을 쓰면 Xcode 가 알아서 갱신한다.
3. Unity **Player Settings → iOS → Other Settings → Signing Team ID** 에 팀 ID 를 넣거나, Xcode 에서 Team 을 고른다.
4. 서버 검증(identity token)은 쓰지 않으므로 Services ID·키(.p8)는 **필요 없다**.

## 빌드·확인
1. Unity Hub → 2022.3.62f3 → 모듈 추가 → **iOS Build Support** (Windows 에서도 Xcode 프로젝트는 만들 수 있다. ipa 빌드·서명은 Mac 의 Xcode 에서).
   - 설치 확인: `C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Data\PlaybackEngines\iOSSupport` 폴더가 있어야 한다. (2026-12-01 개발 PC 에는 없음 → 아직 Xcode 프로젝트를 만들어 보지 못했다)
2. 메뉴 `CatMergeTown/iOS/Check Apple Sign-In Setup` 경고 없음 확인.
3. Xcode 프로젝트 만들기 — **명령줄 권장** (처음부터 iOS 대상으로 열려야 `#if UNITY_IOS` 후처리 코드가 컴파일된다)
   ```
   Unity.exe -batchmode -nographics -quit -projectPath . -buildTarget iOS -logFile Builds/iOS_build.log
     -executeMethod CatMergeTown.Editor.CatMergeTownAppleSignInSetup.BuildIOS -cmtOutput Builds/iOS -cmtFlavor dev
   ```
   - 메뉴 `CatMergeTown/iOS/Build Xcode Project` 를 Android 대상에서 누르면 iOS 로 전환만 하고 멈춘다 → 스크립트 다시 불러오기가 끝난 뒤 한 번 더 누른다.
   - 빌드 뒤 자동 점검: 권한 파일에 `com.apple.developer.applesignin = [Default]`, `project.pbxproj` 의 `CODE_SIGN_ENTITLEMENTS` 가 그 파일을 가리킴, `AuthenticationServices.framework` 연결, `CmtAppleSignIn.mm` 포함.
   - 로그에 `[CMT-APPLE] 권한 파일 확인: … com.apple.developer.applesignin = [Default]` 가 나오고 종료 코드 0 이면 완료 기준 1 충족.
   - 증거 파일: `Builds/iOS/CMT_AppleSignIn_Verify.txt` (판정·권한 파일 내용) 와 `Builds/iOS_build.log` 를 QA 기록에 붙인다.
4. Mac 에서 `Builds/iOS/Unity-iPhone.xcodeproj` 열기 → Signing & Capabilities 에 **Sign in with Apple** 이 보이는지 확인 → 기기에 실행.
5. 기기에서 설정 → [Apple 로그인] [구글 로그인] 두 버튼 확인 → [Apple 로그인] → Face ID/암호 → 상태 "Apple 계정으로 로그인됨", 아래 줄 `ID: 001234.…` 표시.
6. 앱을 껐다 켜면 창 없이 자동 로그인("자동으로 로그인했어요").

## 문제 해결
- 로그에 `apple 1000 UNKNOWN` → 기기에서 iCloud 로그인 안 됨, 또는 프로비저닝 프로파일에 Sign in with Apple 권한이 없다 (1·2번 다시).
- Xcode 서명 오류 "Provisioning profile doesn't include the com.apple.developer.applesignin entitlement" → App ID 에서 Capability 를 켠 뒤 프로파일을 다시 받는다.
- 자동 로그인이 안 됨 + `apple -4 CREDENTIAL_REVOKED` → 사용자가 iOS 설정 → Apple ID → 암호 및 보안 → Apple로 로그인 에서 이 앱 연결을 끊었다 (정상 동작, 다시 로그인하면 된다).
- iOS 구글 로그인은 이 작업 범위 밖이다 (버튼은 보이지만 "쓸 수 없음" 안내).
