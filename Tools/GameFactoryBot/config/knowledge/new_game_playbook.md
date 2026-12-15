# 신작 참고서 (모카의 섬마을 = CatMergeTown 에서 배운 것)

정리: 2026-12-16. 다음 게임을 시작할 때 기획·개발 AI가 먼저 읽는 문서다.
이 게임 자체의 기획 규칙은 `planning_core.md`, 머지 장르 노하우는 `merge_game_knowhow.md`, 마을 설계는 `level_design_bible.md` 를 본다.
이 문서는 **어느 게임에나 다시 쓰는 것**(파이프라인·외부 라이브러리·함정)만 담는다.

## 0. 쓰는 법
- 신작 기획서를 검토할 때: 4장 "시작 전 정할 것"이 빠져 있으면 지적한다.
- 신작 개발 작업을 나눌 때: 2장 모듈은 새로 만들지 말고 "가져와서 이름만 바꾸기" 작업으로 잡는다.
- 5장 함정은 이미 한 번 며칠씩 쓴 것들이다. 같은 일을 다시 조사하지 않는다.
- 아래 파일 경로는 CatMergeTown 저장소 기준이다. 출시 뒤 공용 패키지로 옮기면 이 문서의 경로도 고친다.

## 1. 전체 파이프라인 (이번 게임에서 실제로 돌린 흐름)

| 단계 | 도구 | 위치 | 다음 게임에서 |
|---|---|---|---|
| 기획서 제출·교차 검토 | 게임공장 봇 `/기획업데이트` `/기획검토` (GPT 1차 + Claude 재검토) | `Tools/GameFactoryBot` | 그대로. `knowledge.applies_to` 에 새 게임 이름 추가 |
| 기획 확정 → 작업 분해 | `/기획확정` → task_planner·task_checker | 같은 곳 | 그대로 |
| 일정 | `/일정생성` `/일정추가` `/자동진행` | `factory_bot/schedule.py` | 그대로 |
| 개발 | `/개발시작` `/개발수정` `/개발컨펌` (Claude Code 에이전트, main 반영은 컨펌 뒤) | `factory_bot/devpipe.py` | 그대로. `dev.code_root` 만 새 폴더로 |
| 아트 생성 | 파이썬 스크립트 + 이미지 생성 API, 한 화풍 기준표 | `Tools/ArtGen`, `Tools/ArtSpec`, `.claude/skills/cmt-art-director` | 스크립트 틀은 재사용, 화풍 기준은 새로 |
| 아트 반영·피드백 | `/아트반영` `/아트피드백` | `factory_bot/art.py` | 그대로 |
| 자동 플레이 검수 | FullPlay(처음~끝 자동 진행 + 화면 캡처), 첫 흐름 자동 플레이 | `Scripts/Editor/CatMergeTownFullPlay.cs`, `CatMergeTownFirstFlowAutoPlay.cs` | 게임마다 다시 짜지만 "캡처 + 실패 0" 구조는 유지 |
| 밸런스 시뮬레이션 | 봇 3종 × 시드로 전체 진행 날수 측정 | `Tools/QA/Measure-VillageRuns.ps1`, `Tools/QA/Milestones` | 구조 재사용 |
| 빌드 | `/빌드` → 젠킨스 → APK/AAB → 드라이브 업로드 → 디스코드 알림 | `factory_bot/build.py`, `Tools/Jenkins`, `Scripts/Editor/CatMergeTownBuild.cs` | 그대로. 패키지 이름·출력 이름만 |
| 출시 점검 | 출시 설정 검수, 업로드 키, AAB | `Tools/Release/*.ps1`, `Tools/QA/Milestones/M3-acceptance.md` | 그대로 |
| 스토어 등록 | 등록 순서, 스토어 문구, 데이터 보안 설문 답, 개인정보 처리방침, SDK 설정 | `Assets/CatMergeTown/Docs/스토어/1~5` | 틀 재사용, 게임 이름·수집 항목만 고침 |
| AI 도구끼리 인계 | 회사(Codex)·집(Claude) 번갈아 작업, 맨 위에 최신 인계 | `AI_Collaboration/HANDOFF.md`, `Control.ps1` | 첫날부터 만든다 |

## 2. 가져다 쓸 모듈 (출시 뒤 공용 패키지로 뺄 순서)

1. **서비스** (`Scripts/Services`, `Scripts/Runtime/Ads|Cloud|Auth|Telemetry`, `Plugins/Android/*.androidlib`)
   - 광고: 애드몹 미디에이션(AppLovin·Unity Ads) + UMP 동의 창 + 설정 화면 [광고 개인정보 설정] (`AdPrivacy`)
   - 결제: 구글 플레이 결제, 개발판은 가짜 상품
   - 서버 저장, 플레이 게임즈 로그인 (androidlib 직접)
   - 분석·오류: 파이어베이스 분석 + 크래시리틱스를 **안드로이드 SDK 직접 호출**(androidlib + AndroidJavaClass). 유니티용 파이어베이스 SDK(61MB)는 쓰지 않았다
   - 게임 이벤트: `GameEvents` 한 곳으로 모아 이름 검사·값 정리·오류 중복 제거 (`Telemetry/GameEvents.cs`)
   - 구조 규칙: 게임 코드(Runtime)는 SDK 를 모른다. 인터페이스 + 정적 Factory/칸을 Services 쪽이 채운다 → 에디터·테스트는 가짜로 돈다
2. **빌드·출시** (`Scripts/Editor/CatMergeTownBuild.cs`, `BuildFlavorSettings`, `GradleHome`, `FirebaseConfig`, `AppIdentity`, `Tools/Release`, `Tools/Jenkins`)
   - 개발판/출시판 두 종류(치트·표시 끄기는 define 으로), 빌드 번호 = versionCode
   - 비밀 파일은 저장소 밖 `D:\<게임>_Secrets\` 에 두고 빌드가 위로 올라가며 찾는다. 서명 키는 환경 변수
3. **게임공장 봇·아트·QA 도구** (`Tools/*`) — 유니티 밖이라 그대로 복사 가능
4. **기본 뼈대** (`Runtime/Save|AssetLoading|Audio|Loading|Common|Debugging`, 한글 폰트 설정, 이미지 가져오기 규칙)
5. **머지 장르** (`Runtime/Board|Generators|Orders|Energy|Inventory|Restore`) — 다음 게임도 머지일 때만

모듈로 뺄 때 할 일: `CatMergeTown` 네임스페이스·메뉴 이름·패키지 이름 하드코딩 걷어내기, 설정 화면처럼 서비스와 게임 화면이 엉킨 곳 떼기.

## 3. 외부 라이브러리 (버전은 12-15 기준, 다음 게임에서 최신 확인)

| 용도 | 무엇 | 버전 | 메모 |
|---|---|---|---|
| 엔진 | Unity 6 | 6000.3.30f1 | 2022 에서 옮김. 처음부터 6으로 시작 |
| 렌더 | URP | 엔진 기본 | 호환 모드(Render Compatibility Mode) 끄기 — 6.3 은 켜 두면 빌드 거부 |
| 그림 불러오기 | Addressables | 엔진 기본 | 5장 함정 참고 |
| 광고 | Google Mobile Ads (`com.google.ads.mobile`) | 11.7.0 | + AppLovin 8.8.0, Unity Ads 3.23.0 미디에이션, UMP 포함 |
| 안드로이드 의존성 | External Dependency Manager | 광고 패키지와 함께 | Gradle 템플릿 3종 사용(main·properties·settings) |
| 분석·오류 | Firebase Android SDK | BoM 35.2.0 (analytics 24.0.0, crashlytics-ndk 21.1.0) | androidlib 의 build.gradle 에서 직접 |
| 대상 API | targetSdk / compileSdk | 36 | ARM64 + ARMv7 |
| 봇 | Python, discord.py, Google Drive API, OpenAI·Claude API | `Tools/GameFactoryBot/requirements.txt` | 키는 `.env` (Git 제외), `.env.example` 만 올림 |

## 4. 신작 시작 전에 정할 것 (기획서에 없으면 지적)
- 게임 이름(유저용)과 패키지 이름(바꾸지 않는 것)을 따로 정한다. 이번 게임은 중간에 이름을 바꿨고 패키지·저장소 이름은 그대로 뒀다
- 출시일에서 거꾸로: 비공개 테스트는 출시 약 4주 전, 그 전에 플레이 개발자 계정 신원 확인(며칠 걸림)
- 개발자 계정 종류(개인/조직)와 비공개 테스트 조건 확인
- 기준 게임(이번엔 가십하버)은 **수치 구조만** 참고한다
- 하루 플레이 기준(돈 안 쓰고 에너지 다 쓸 때까지)과 목표 진행 날수를 먼저 정하고 시뮬레이션으로 맞춘다
- 상품 목록과 열리는 시점(이번 결정: 상점·스타터·충전소·광고 제거를 2번째 마을부터, 시즌 패스는 첫 출시 제외)
- 수집하는 개인정보 목록 → 처리방침·데이터 보안 설문에 바로 반영
- 고객센터 이메일·처리방침 주소(HTTPS)를 일찍 정한다. 없으면 설정 화면 버튼을 숨겨야 한다

## 4-1. 콘솔 작업 체크리스트 (게임마다 사람이 직접, 반나절~하루)
계정 만들기·약관·지급(계좌·세금) 정보는 사람이 직접 한다. 앱 등록·ID 만들기·매핑은 AI와 같이 한다.
1. 파이어베이스: 프로젝트(애널리틱스 켬, 위치 대한민국) → 안드로이드 앱(패키지 이름) → `google-services.json` 을 `D:\<게임>_Secrets\` 에 (저장소 안에 받지 않게 주의) → 크래시리틱스는 첫 보고가 오면 켜짐
2. 애드몹: 계정 → 앱(아직 스토어 없음) → 보상형 광고 단위를 **자리마다 하나씩** (자리별 보고서·조절용) → 앱 ID·단위 ID 를 설정 파일에 → 지급 정보(사람)
3. 미디에이션 그룹 하나에 광고 단위 전부 + 입찰 소스 추가 (소스마다 약관 동의는 사람)
4. Unity Ads: 유니티 클라우드 Monetization → 지급 정보(사람) → 앱(새 프로젝트, 어린이 대상 아님) → 보상형 플레이스먼트 → 게임 ID·플레이스먼트 ID 를 애드몹 매핑에
5. AppLovin: 가입에 웹사이트·스토어 주소 필수(공개 전이면 플레이 주소 형식으로), 영문 이름만, 가입 뒤 승인 대기 있음
6. Mintegral·Meta: 스토어 공개 뒤가 승인 쉬움. 게임에 어댑터 패키지 따로 추가
7. 개발판·QA 패키지는 늘 테스트 광고, 실제 광고는 출시판+스토어 패키지만 (코드로 막는다)
8. app-ads.txt 를 올릴 개발자 웹사이트(처리방침과 같은 곳)를 일찍 정한다

## 5. 함정 (이미 며칠씩 쓴 것)
1. **한글 윈도우 사용자 폴더**(`C:\Users\성엽`)에서 Gradle/CMake 가 깨진다(CXX1429). `GRADLE_USER_HOME` 과 `TEMP/TMP` 를 `<드라이브>:\GradleCache` 로 돌린다 → `CatMergeTownGradleHome.cs`
2. **씬이 직접 쓰는 그림**은 Addressables 와 따로 씬 데이터에 들어간다. 캡처엔 보이는데 빌드엔 안 나오거나, 반대로 APK 가 커진다. 이름으로 찾을 그림은 Addressables 에 따로 등록한다
3. **APK 용량**: 이번 APK 431MB 중 254MB 가 메인 씬이 쓰는 그림(주민 동작 512×512 820장 + 마을 배경 2048, 둘 다 밉맵 켜짐). 처음부터 UI·스프라이트 밉맵 끄기, 화면 표시 크기에 맞춘 최대 크기, 동작 프레임은 256 이하. 플레이 기본 한도 200MB → AAB + `Split Application Binary`(설치 시 함께 받는 묶음)
4. 유니티 6.3 은 URP 호환 모드가 켜져 있으면 빌드를 거부한다
5. 젠킨스 작업 폴더에 예전 프로젝트 파일(FMOD `.bank`)이 남아 있었다. 저장소에 없는 파일이 빌드 폴더에만 있으면 의심부터
6. 봇이 도는 폴더(`D:\Git\IdleRaising-\Farm_Survive`)가 같은 저장소의 **옛 사본**이었다. 신작은 봇 폴더와 게임 저장소 관계를 첫날 정한다
7. 마을(스테이지)마다 보드를 다르게 만들었다가 전부 되돌렸다. 공통 화면은 하나로 두고 개성은 콘텐츠로만
8. 증강(행운 카드) 기능을 만들었다가 코드까지 지웠다. 장르 핵심 루프에 없는 시스템은 소프트 런칭 지표를 보고 넣는다
9. 테스트·캡처가 씬·데이터·폰트 파일을 바꿔 놓는다. 돌린 뒤 되돌리는 정리 스크립트를 같이 만든다
10. 비밀 값(API 키·토큰·google-services.json·서명 키)은 처음부터 저장소 밖 + `.gitignore`. 실수로 저장소 폴더에 받은 경우도 있었다

## 6. 이번 게임 일정 실측 (다음 계획의 기준)
- 11월 말 기획·프로토 → 12-14 이름 확정·개발자 계정 가입 → 12-15 유니티 6 이전 + 광고·결제·서버 저장·분석 연결 → 1/22 출시 목표
- SDK 연결·빌드 문제에 쓴 시간이 크다. 2장 1·2번 모듈을 가져오면 신작에서는 1~2일로 줄이는 것이 목표
- 게임 내용(기획·아트·밸런스)은 모듈화로 줄지 않는다. 일정은 콘텐츠 기준으로 잡는다
