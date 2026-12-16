# 작업 인수인계

## 12월 16일 · Claude · ART-P0 첫 머지 보드 가독성 (OFFICE)

**REVIEW_READY** — 협업 상태 OFFICE · ART-P0 · ACTIVE. 커밋·푸시·배포 안 함 (검수 후 진행).

### 변경 파일
- `Assets/CatMergeTown/Art/Backgrounds/cover_board_village01_fog.png` — 안개 덮개(갈색 포장지) 주름·끈·매듭 대비를 낮췄다. 밝기 표준편차 32→15, 평균 141→155, 어두운 5% 74→122. 색연필 질감·색상은 유지. 원본과 보정 스크립트는 `D:\WorkSpace\CMT_QA_1216_ART-P0\` (`cover_board_village01_fog_orig.png`, `soften_fog_cover.py`, 표준 라이브러리만 사용).
- `Assets/CatMergeTown/Scripts/Runtime/Board/BoardView.cs` — 안개 칸 중 상하좌우에 열린 칸이 있는 칸(옆에서 합치면 열림)은 오른쪽 위에 작은 반짝이 표시(`Openable`), 아직 손이 안 닿는 안개 칸은 한 단계 어둡게(`FarFogTint`). 봉인 칸(회색 아이템)·구역 칸(망치)은 그대로. 안개 속 실루엣이 대체 아이콘(코인·에너지 조각)이면 숨긴다 → 포장지 위 검은 네모 6개 제거.
- `Assets/CatMergeTown/Scripts/Runtime/Board/BoardBadgeIcons.cs` — 반짝이 배지 코드 그림 `Openable()` (크림 원 + 금색 네 갈래 별).
- `Assets/CatMergeTown/Tests/Editor/FogItemTests.cs` — `StartBoard_OpenableFog_HasMark_FarFogIsDarker` 추가.
- 게임 규칙·결제·광고 설정·아이콘·주문 UI·마을 그림은 바꾸지 않았다.

### 전후 캡처
- 기준(12/15 QA): `D:\WorkSpace\CMT_QA_1215\qaM31board.png`
- 수정 전: `D:\WorkSpace\CMT_QA_1216_ART-P0\before\T-048_board_1080x{1920,2160,2340,2400}.png`
- 수정 후: `D:\WorkSpace\CMT_QA_1216_ART-P0\after\T-048_board_1080x{1920,2160,2340,2400}.png`
- 같은 조건: V01 처음 시작 보드(`CMT_CAPTURE_FRESH=1`), 편집기 6000.3.29f1 배치 캡처.

### 검증 결과
- 캡처 비교(1080×1920·2400): 포장지 끈·매듭이 옅어져 가운데 줄의 밀 바구니 조각 2개·밀 2개가 먼저 보인다. 열 수 있는 안개 칸 12칸에 반짝이, 먼 안개 칸은 어둡다. 검은 네모 없음.
- EditMode 전체(수정 1차, 대체 아이콘 숨김 전): 1,082건 중 통과 1,068·실패 1·건너뜀 13. 실패 `LobbyTests.IslandMap_IsImportedAtFullResolution`(8192 기대, 4096) — 5895e717 Android 임포트 제한 때문, 이번 변경과 무관.
- 관련 테스트(최종 코드): FogItem·GossipHarborOpening·BoardLock·CrossMerge·Tutorial·OpeningBoardHandoff(첫 흐름 FirstFlow 4건 포함)·StartBoardVariant·ImageSettings·V02TestOwnership·BoardRewards 115건 중 111 통과. 실패 4건은 클래스 이름 지정으로 같이 돈 측정용(Explicit) `StartBoardVariantTests.Measure_*` 시간 초과.
- 첫 합성→밀 생산→밀가루 납품: 자동 테스트(OpeningBoardHandoffTests FirstFlow·TutorialTests)로만 확인.

### 확인하지 못한 것
- 실제 폰/LDPlayer 손 조작 확인 (LDPlayer 켜지 않음 규칙). 폰 크기 판단은 1080 캡처를 축소해 본 것.
- 최종 코드로 EditMode 전체 재실행은 안 함(관련 클래스만).

### 남은 이슈
1. **5895e717(Android 텍스처 압축) 이후 유니티를 열면 그림 .meta 약 1,100개가 Android 설정으로 다시 써진다.** 이번 작업 파일이 아니어서 손대지 않았다. 커밋할지 되돌릴지 담당자가 결정. `LobbyTests.IslandMap_IsImportedAtFullResolution` 도 같은 원인.
2. 반짝이 배지는 코드 그림이다. 디자이너 PNG(`ui_badge_openable`)가 오면 Lock 처럼 Load 우선으로 바꾼다.
3. 후속(이번 범위 밖): 아이콘 가독성, 주문 UI, 마을 그림 리터치. 봉인 칸 크림 틀도 밝아서 밀과 경쟁하는지 다음에 본다.
4. Init 때 작업 폴더에 남은 다른 변경(유니티 설정·12-10 QA 기록)은 잠시 stash 했다가 그대로 복원했다. 백업 `D:\WorkSpace\CMT_backup_1216_ART-P0\`.


## 12월 15일 · Codex · 상점 적용과 M1~M4 검수

- 상점 카드와 아이콘 8종은 53cef56b에 반영했다. 초반 밀가루 주문이 자동으로 끝나던 시작 배치와 복구 안내, 주문 배지 위치를 수정했다.
- [측정표](../Tools/QA/Milestones/M2-payers.md)는 시즌 패스 제외, 시뮬레이션 8조건 결과다. 회당 20분이면 상위 지출 두 구간 차이가 0.9일이다. 실제 사용 시간과 남는 에너지를 확인한 뒤 상품을 조정한다.
- 출시판의 광고 제거와 충전소, 상점 선물 광고를 연결했다. [출시 전 검수](../Tools/QA/Milestones/M3-acceptance.md)와 Tools/Release/Test-LaunchReadiness.ps1을 사용한다. 실제 결제, 광고, 계정 전환, 서명 및 스토어 등록은 미확인이다. 스토어 대표 그림은 store/feature-1024x500.png 시안이다.
- [마을 11~20 목표](../Tools/QA/Milestones/M4-villages.md)는 확장 계획이며 본편은 마을 10개다. 가속 플레이 기록으로 실제 소요 시간을 추정하지 않는다.


## 12월 15일 · Codex · Unity 6 Android 빌드 및 M1 점검

집 작업 기준 커밋은 2eb9242d다. 새 편집기 버전은 6000.3.30f1이다. 회사 PC의 2022 설정은 별도로 보관했다. Unity 6 프로젝트에 이전 버전의 설정을 일괄 재적용하지 않는다.

- Firebase 추가 후 개발 APK 28과 UI 수정 후 개발 APK 29가 Gradle을 통과했다. 앱 이름은 모카의 섬마을, 대상 API는 36, ABI는 ARM64와 ARMv7이다. google-services.json 없는 상태여서 실제 분석·오류 수집 전송은 검증하지 않았다.
- 빌드 후 다시 연 메인 씬의 보드 배경이 빈 Image로 켜져 있었다. Addressables 저장 시 보드 배경 직접 참조를 비우는 곳에서 해당 Image만 끄고 실제 로드 후 BoardBackgroundView.Show에서 다시 켠다. 회귀 테스트를 추가했다.
- 레시피 발견 창·버블 선택 창·미션 완료 안내에 기존 스킨을 적용했다. 보드 잠금 덮개 2종과 강화 조각 그림을 교체했다. 설정에는 앱 버전을 표시한다. 공개 문의 이메일과 정책 HTTPS 주소를 등록하기 전에는 해당 버튼을 숨긴다.
- 개발판 29 빌드 직후 EditMode 1,063건 중 통과 1,050건, 실패 0건, 미리보기·측정용 건너뜀 13건이다. 이벤트 9건·글자 넘침 43건·이미지 규격 11건을 포함한다. 이후 첫 안내의 [머지]를 실제 하단 버튼과 같은 [보드]로 바꿨다.
- LDPlayer 1080×1920에서 개발판 29의 첫 로딩, 새 로고, 오프닝, 부품 조립, 밀 생산, 첫 납품, 강화 창과 설정을 확인했다. 광고 없는 시뮬레이션은 10개 마을 × 봇 3종 × 시드 2개 총 60회 완주했다. V01 초보 봇 평균은 총 409탭 중 낭비 101탭이다. 봇의 선택 규칙도 영향을 주므로 실제 이용자 지표로 해석하지 않는다.
- 1차 안내에서 밀 바구니 부품을 어느 칸에 합치는지에 따라 이미 구역이 열려 밀가루를 가진 상태가 될 수 있다. 첫 합성을 직접 해 보는 흐름을 필수로 할지는 기획 확인이 필요하다.

- 출시 설정 검수판 29도 오류 없이 빌드됐다. 별도 패키지 com.catmergetown.releaseqa1215에 테스트 키로 서명했다. LDPlayer에서 새로 시작해 [보드] 안내와 노란 화살표, 보드 진입을 확인했다. 마을·보드에 치트와 개발판 표시가 없다.

### 다음 확인

1. 일반 Android 실기기에서 마을 1~10 연속 진행, V05 상점 가독성, 첫 강화 성공, 버블·레시피 팝업을 확인한다.
2. 운영용 계정과 설정이 준비되면 Firebase 이벤트 수신과 오류 리포트, 테스트 결제와 광고 응답, 서버 저장을 별도로 점검한다.
3. 운영자가 확정한 고객센터 이메일, 처리방침 게시 주소, 출시 서명 키와 스토어 등록 정보를 준비한다. 테스트 설치용 APK를 스토어에 제출하지 않는다.

## 12월 15일 · Claude · 유니티 6 이전 / 광고·결제·서버 저장 연결

**프로젝트를 열기 전에 유니티 6000.3.30f1을 먼저 설치한다** (Android Build Support + SDK·NDK + OpenJDK). 2022로 열지 않는다.

- 확인한 것: 전체 테스트 1,050개 중 실패 0·건너뜀 13(마지막 빌드 설정 변경 전 실행), 자동 플레이 로딩~마을 2 실패 0, 개발용 APK 27 로컬 빌드 성공.
- 확인하지 못한 것: 폰 실기기 실행, 실제 광고·결제·서버 저장(계정과 키가 아직 없음).
- 광고는 구글 테스트 광고, 개발용 결제는 가짜, 서버 저장은 꺼짐 상태다. 켜는 순서는 `Assets/CatMergeTown/Docs/스토어/5_광고_결제_서버_설정.md`.
- 윈도우 사용자 이름이 한글이면 빌드용 임시 폴더를 `드라이브:\GradleCache`로 자동으로 돌린다.
- 분석·오류 수집(파이어베이스 분석 + 크래시리틱스)도 붙였다. 코드·테스트만 확인했고 **이 코드가 들어간 APK 는 아직 안 만들었다** → 다음 빌드에서 Gradle 이 통과하는지 먼저 본다.
  설정 파일 `google-services.json` 은 Git 에 없다. 받으면 `D:\CatMergeTown_Secrets\` 에 둔다 (순서는 같은 문서 4장).

## 12월 14일 · Codex · UI-01 / V01 / BM-02 / ART-03

강화 배지 안내와 팝업, 조립 부품 표기, 마을 1 반복 주문, 개발판 모의 상품을 반영했다. 재현 조건과 확인하지 못한 부분은 [검수 기록](QA_1214.md)을 참고한다. 기존 빌드의 저장 데이터와 QA 별도 패키지의 진행 상황은 공유하지 않는다.

다음 검수에서는 첫 조립 안내와 첫 강화 가능 안내가 동시에 표시되는지, 양쪽 끝 열의 배지 안내가 잘리는지, V05 상점의 상품명과 구매 확인 버튼이 겹치는지 확인한다. 스크린샷에는 해상도와 마을 번호를 기록한다.

## Claude Desktop Code 예약 작업에 넣을 문구

각 PC에서 담당 위치를 OFFICE 또는 HOME 중 하나로 정해 아래 문구의 SITE를 바꾼다. 회사와 집의 로그인 정보는 서로 복사하지 않는다.

> CatMergeTown 루트에서 PowerShell 7로 ./AI_Collaboration/Control.ps1 Status를 확인한다. ACTIVE이고 owner가 SITE이며 작업 ID가 아래 사용자 승인 작업과 일치할 때만 진행한다. 사용자가 직접 승인한 범위 안에서 Claude 담당으로 표시된 항목을 한 번 처리한다. 이미 보고한 건은 반복하지 않는다. 요청이 불명확하거나 동일 파일을 다른 도구에서 수정 중이면 중지한다. 검증 후 이 파일 하단에 REVIEW_READY와 작업 ID, 담당, 변경 경로, 실행 결과, 남은 위험을 적는다. 계정 조작, 결제, 외부 전송, 커밋, 푸시, 배포는 수행하지 않는다.

## 사용자 승인 작업

현재 Claude에 배정된 신규 작업 없음.

## 검수 보고 양식

- 상태 및 작업 ID
- 담당 PC와 도구
- 변경 파일과 목적
- 실행한 테스트와 실패 시 재현 절차
- 미검증 항목과 사용자 결정이 필요한 사항

회사 PC의 Codex 예약은 매시간 이 PC의 작업 폴더를 읽는다. HOME의 결과는 Git으로 공유하고 회사 PC에서 동기화해야 보인다. Claude 예약과 원격 PC 연결 권한은 계정별로 설정한다.
