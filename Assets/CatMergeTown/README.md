# CatMergeTown

세로형 머지 게임. 기존 방치형 RPG 프로토타입(`Assets/02.Script` 등)과 분리된 별도 게임이다 (메커닉 §4).
이 폴더의 코드는 asmdef 로 묶여 있어 기존 코드(Assembly-CSharp)를 참조할 수 없다.

## 폴더
- `Scenes/` — `Loading.unity` (앱 시작 로딩 씬, 빌드 0번), `CatMergeTown_Main.unity` (메인 씬, 빌드 1번)
- `Scripts/Runtime/` — 게임 코드 (`CatMergeTown.Runtime`)
- `Scripts/Editor/` — 에디터 도구 (`CatMergeTown.Editor`)
- `Data/` — 설정·데이터 테이블 (ScriptableObject/CSV). `ScreenLayoutConfig.asset` = 1080×1920 기준
- `Prefabs/`, `Art/UI/`, `Art/Items/` 등 `Art/` 하위, `Audio/` — 에셋
- `Tests/Editor/` — EditMode 테스트 (`CatMergeTown.Tests.Editor`)
- `ThirdParty/TextMesh Pro/` — TMP Essential Resources (폰트 설정 메뉴가 가져와 옮긴다)

## 씬 만들기
메뉴 `CatMergeTown/Setup/Create Folders + Main Scene`.
씬이 없으면 에디터를 열 때 한 번 자동으로 만든다 (열린 씬에 저장 안 된 변경이 없을 때).

## 로딩 씬 (T-064)
- 메뉴 `CatMergeTown/Setup/Assemble Loading Scene` (전체 조립 `Assemble Main Scene (All Steps)` 의 마지막 단계에도 들어 있다) → `Scenes/Loading.unity`.
  루트: `Main Camera`, `EventSystem`, `LoadingCanvas`(LoadingSceneView · `Background`(TapAnywhere) · `SafeAreaRoot/Logo` · `SafeAreaRoot/ProgressBar/Fill` · `SafeAreaRoot/ProgressText` · `SafeAreaRoot/TouchPrompt` · `StartupPopup/Panel/{Message, RetryButton, StoreButton}`), `LoadingController`(StartupRunner · LoadingFlowController). 여러 번 실행해도 이름마다 1개.
- 빌드 씬 목록은 조립이 Loading(0번) → 메인 씬(1번) 으로 맞춘다 (`CatMergeTownSceneAssembler.EnsureBuildSceneOrder`).
- 흐름 (T-066): 시작 검증(T-065) 진행률 → 진행 바, 단계 이름 → 진행 문구. 성공하면 "화면을 터치하여 시작" 깜빡임 문구 → 화면 아무 곳 터치 1번 → 빌드 1번 씬 (시작 버튼 없음).
  실패·업데이트 필요이면 터치 문구 대신 안내 팝업 `StartupPopup` ([다시 시도] = 검증 다시, [스토어 이동] = 업데이트 필요일 때만, 주소 `storeUrl` 은 자리). 판단은 `LoadingFlow`(순수 로직).
- T-094: 터치는 로딩 화면에서만 받는다 (T-087 검증 뒤 자동 진입 제거). 터치 전에는 메인 씬을 불러오지 않으므로 머지 보드가 비쳐 보이지 않는다.
  터치하면 `StartTouchHandoff` 로 "이미 터치함" 을 넘기고, 메인 씬 `TitleScreenView` 는 이것을 받아 다시 뜨지 않는다 → 첫 실행은 오프닝, 이후는 저장 위치로 바로 간다.
  메인 씬을 에디터에서 바로 재생하면 전달이 없으므로 예전처럼 타이틀이 뜬다. 테스트 `Tests/Editor/LoadingTouchToStartTests.cs`.
- 로고 그림은 아직 없다 → 대체 색 칸. `Logo` Image 에 그림을 넣으면 다시 조립해도 유지된다.

## 세로 해상도 기준·세이프에어리어 (T-047)
- 기준: `Data/ScreenLayoutConfig.asset` (1080×1920, Scale With Screen Size, Match Width Or Height, match 0 = 가로 폭 기준). 모든 CanvasScaler 는 이 값만 쓴다.
- `UI/SafeAreaFitter` — `Screen.safeArea` → RectTransform 앵커 (계산은 `SafeAreaMath`). `ApplySafeArea(safeArea, screen)` 로 임의 기기 값을 넣어 볼 수 있다.
- 화면 루트 패널 = 씬 루트 Canvas(`UICanvas`) 바로 아래 자식 전부 (`SafeAreaRoot`, `TutorialGuide`, `AugmentSelectionScreen`, `AdPopups`, `Lobby`, `VillageComplete`, `Opening`, `Title`) + 화면 전체로 늘어나는 `Prefabs/` 프리팹 루트. 여기에만 SafeAreaFitter 를 붙인다 (안쪽에 또 붙이면 안전 영역이 두 번 줄어든다).
- 예외: 보드 배경 `BoardBackground` 는 노치·홈 바 아래까지 덮어야 하므로 Fitter 를 붙이지 않는다 (붙어 있으면 셋업 메뉴가 뗀다).
- SafeAreaFitter 가 여러 개이므로 보드 화면 루트는 "첫 SafeAreaFitter" 가 아니라 `CatMergeTownSceneBuilder.FindSafeAreaRoot(scene)` (이름 `SafeAreaRoot`) 로 찾는다.
- 메뉴 `CatMergeTown/Setup/Apply Portrait Scaler + Safe Area` — 프리팹·메인 씬의 CanvasScaler 를 기준값으로 맞추고 빠진 SafeAreaFitter 를 붙인다. 에디터를 열 때 한 번 자동 실행 (바뀐 것이 있을 때만 저장). 새 화면을 캔버스 아래에 추가했으면 이 메뉴를 다시 실행.
- 테스트: `Tests/Editor/PortraitScreenStandardTests.cs`.

## 한글 폰트 (T-050·T-051)
- 모든 글자는 TextMeshPro(`com.unity.textmeshpro`)다. 런타임 글자는 `CatMergeTown.UI.CmtText.Add(...)` 로만 만든다 (예전 `UI.Text`·LegacyRuntime/LiberationSans 기본 폰트 사용 금지 — 테스트가 막는다).
- 처음 한 번(또는 대사·UI 문구를 바꾼 뒤): 메뉴 `CatMergeTown/Setup/Korean TMP Font (All Steps)`
  1. TMP Essential Resources 가져오기 → `ThirdParty/TextMesh Pro` 로 옮김 (TMP Settings·셰이더)
  2. `Art/Fonts/Charset/` KS X 1001 글자 목록 파일 생성 (완성형 한글 2,350자, 1·2행 기호)
  3. `Art/Fonts/NotoSansCJKkr-Regular.otf` → `Resources/CatMergeTown/Fonts/CatMergeTownKR SDF.asset` (SDF, 정적 아틀라스)
     글자 = KS X 1001 한글 + ASCII + 기호 + 게임 문구(Data·Resources·Prefabs·Scenes 의 CSV/에셋 + `Scripts/Runtime` 문자열 리터럴. 에디터 코드의 로그 문자열은 제외)
     빠진 글자는 남은 것만 다시 넣고, 그래도 다 안 들어가면 40pt 4096×2048 → 40pt 4096×4096 → 32pt 4096×4096 → 24pt 4096×4096 순서로 다시 만든다.
     원본 폰트에 글리프가 없는 글자는 콘솔 경고로 이름을 남긴다. 기호 목록에서 대체 문자(U+FFFD)·사용자 정의 영역(U+E000~F8FF)은 뺀다.
     KS X 1001 기호 중 원본 폰트에 글리프가 없는 것은 테스트가 로그로만 알린다 (한글·ASCII·게임 문구 글자는 예외 없이 검사).
  4. TMP Settings 기본 폰트 = 위 에셋, 씬·프리팹에 저장된 TMP_Text 폰트 교체
- 문구만 바꿨으면 `CatMergeTown/Setup/Korean TMP Font - Rebuild Font Asset Only`.
- 확인: EditMode `KoreanFontTests` (빠진 글자 0개, 모든 TMP_Text 가 한글 폰트).
- TMP 는 TMP Settings 가 있어야 동작한다. EditMode 테스트를 돌리면 시작 전에 `CatMergeTownTestSetup` 이 `CatMergeTownFontSetup.EnsureReady()` 로
  빠진 것(TMP Essentials 를 `ThirdParty/TextMesh Pro` 에 직접 풀기·글자 목록·폰트 에셋·기본 폰트)만 채운다. 폰트 에셋이 있어도 넣을 수 있는 글자가 빠졌으면(문구 변경 등) 다시 만든다.

## 글자 넘침 방지 (T-052)
- `CmtText.Add` 로 만든 글자는 모두 자동 크기(TMP Auto Size)다: 정한 크기가 최대, `TextFitConfig` 기본 최소(크기 × 0.6, 바닥 18)까지 칸에 맞춰 줄어든다. 줄바꿈 켬.
- 칸마다 다른 최소·최대는 `CmtText.Fit(text, TextSlots.X)` + `TextFitConfig.rules` 로만 정한다 (코드에 `SetAutoSize(…, 8, …)` 같은 숫자를 두지 않는다 — 테스트가 막는다).
- 굵은 글씨 칸(증강 카드 이름·주문 손님 이름·주문 보상)은 규칙의 `padding`(기본 4)으로 TMP 안쪽 여백을 둔다. 자동 크기는 글자 자리 폭으로 맞추지만 굵은 글자 그림은 1~2 더 넓어, 칸에 꽉 차면 칸 밖으로 삐져나오기 때문이다.
- 설정 에셋: 메뉴 `CatMergeTown/Setup/Text Fit Config` → `Resources/CatMergeTown/TextFitConfig.asset`. 없으면 코드 기본값(`TextFitConfig.DefaultRules`).
- 확인: EditMode `TextOverflowTests` — 화면을 16:9~20:9 에 실제로 만들고 칸마다 들어갈 수 있는 데이터 문구(대사 12줄·주민 이름·증강 21종·아이템 이름·보상·튜토리얼·오프닝·로딩 문구)를 모두 넣어 `isTextOverflowing == false`, 글자 영역이 칸 안, 최소 크기 이상인지 본다.
- 로딩 씬(`Loading.unity`)은 저장된 씬이라, 자동 크기를 씬에도 넣으려면 `CatMergeTown/Setup/Assemble Loading Scene` 을 한 번 다시 실행한다.

## 데이터 테이블 (메커닉 §3·§4)
- 원본: `Data/Tables/` 의 CSV 5종 (`items`·`generators`·`villages`·`orders`·`augments`). Drive `04_데이터` 에서 내려받아 덮어쓴다.
  필수 열은 §4 정의 그대로이고, 그 밖의 열(`name`, `desc`, `stage_gold`, `stage_energy`, `restore_stages`)은 있으면 읽는다.
- 설정: `Data/GameConfig.asset` — §3 수치(보드 크기, 에너지, 생산기 기본 생산량·쿨타임, 인벤토리, 동시 주문, 리롤, 증강 상한, 광고 횟수, 개발 시간 배율).
  인스펙터 슬라이더 범위 = §3 "범위" 열. 런타임 코드는 값을 복사하지 않고 이 에셋에서 매번 읽는다.
- 묶음: `Data/GameDataSource.asset` (CSV 5개 + GameConfig). 코드: `GameDatabase.Load(source)` → `DataValidator.Validate(db)`.
- 에셋 만들기/다시 연결: 메뉴 `CatMergeTown/Data/Create or Relink Data Assets` (없으면 에디터 로드 시 자동 생성).
- 검증: 메뉴 `CatMergeTown/Data/Validate Tables` → 콘솔에 `[CatMergeTown 데이터] orders.csv 4행 [unlock_gen]: ...` 형식으로 출력.

### 아이템·생산기 아이콘 (T-045)
- 키: `items.csv` sprite 칸, `generators.csv` sprite 칸(선택 열) = `Art/Items` 의 Sprite 이름 (파일 이름에서 `.png` 뺀 것, 예: `item_A1_밀`, `gen_A_밀바구니`).
- 에셋: `Data/IconCatalog.asset` (Art/Items 의 Sprite 전부 + 대체 아이콘 `fallback`, 비우면 회색 네모). `GameDataSource.icons` 에 연결. 메뉴 `CatMergeTown/Data/Create or Relink Data Assets` 가 만들고 다시 채운다.
- 코드: `GameDatabase.Load(source)` → `db.Icons` (`IconService`). `GetItemIcon(ItemRef)`, `GetGeneratorIcon(gen_id)`. 못 찾으면 대체 아이콘 + `[CatMergeTown 아이콘]` 경고(같은 대상 1번).
- 보드·주문 패널·인벤토리·증강 미리보기는 이 서비스만 쓴다 (화면 코드에 아이콘 경로 없음). 대체 아이콘이면 이름 글자를 함께 표시.

### 챕터 1·2 레벨 데이터 (T-003)
- 내용 = 레벨 기획서 §1 체인 표, §2 주문 표·시작 배치·생산기 해금·스테이지 보상·증강 21종. 기대값은 `Tests/Editor/LevelDataTests.cs` 에 기획서 표 그대로 적혀 있다.
- 계산 도우미: `GameDatabase.RequiredProductions(order)` (= Σ 2^(단계-1)×수량), `GetVillageProductions(village)`, `GetUnlockOrder(village, gen)`.
- 검증기 레벨 규칙 (`DataValidator.ValidateLevels`): 주문 번호 1부터 연속,
  요구 체인의 생산기가 마을에 있음(시작 배치·앞 주문 unlock_gen·섬 홈 집 생산기), unlock_gen 중복·시작 배치와 겹침 금지.
- 12-04 섬 홈 규칙 (T-105·107·108, `Data/Tables/homes.csv` → `HomeTable`, `GameDatabase.Homes`):
  복구율은 없다 (orders.restore_pct·villages.restore_stages 삭제, HUD 복구 바 숨김). 주민 주문은 끝나지 않고 계속 나온다
  (`OrderProgress`: 안 연 주문 먼저 → 다 돌면 마지막 납품 다음 번호부터 다시 연다, `PreferredOpenOrder` = 아직 납품 안 한 열린 주문).
  마을 완료 = 섬 홈 **해금 건물**(role `unlock`, 가장 비싼 건물: V01 capt · V02 chief)을 고칠 때 (`BoardScreenController.CompleteVillageFromHome`).
  **증강 건물**(role `augment` = `special:n`: V01 carp·hall, V02 sew·post) 을 고치면 3택1. 과제는 `requires` 선행 그래프로 열린다 (`LobbyQuestLayer.OpenTasks`).
  주민·생산기는 집 건물에만: `resident` 주민은 그 집을 고쳐야 오고(주문 `HomeProgress.IsOrderEligible`), `gen_id` 생산기(V01 tool_box·V02 yarn)는 그 집을 고쳐야 보드에 생긴다.
  진행 저장 = `cmt.home.{마을}` (`HomeProgress`). 확인: `SpecialRepairTimingTests`, `RestoreTests`, `OrderTests`.
- 12-03 증강 규칙: 첫 증강(마을 1 튜토리얼 후 / 이후 입장) + 섬 홈 증강 건물 수리마다 1개 (`special:n`).
  스페셜·해금·선행 지정은 `homes.csv` → `LobbyLayout` (셋업 `CatMergeTownLobbySceneSetup.ApplyHomeTable`).
  스페셜을 고치면 바로 보드로 들어가고, `AugmentTriggerService.EnterVillage()` 가 `SpecialRepairCounter` 로 수리 수를 따라잡아 3택1 을 연다.
- 12-03 레벨 부가 요소 (`LevelExtras` 데이터 + `Extras/LevelExtrasService` 동작 + `LevelExtrasView` 표시, `BoardScreenController.Extras`): `missions.csv`(보드 안 목표형 미션),
  `bubbles.csv`(고단계 머지 때 확률 버블), `temp_generators.csv`(머지 확률 드롭 소멸형 생산기, 5회 생산 뒤 사라짐).
  규칙: 모두 필수 주문 2개 이상 남은 시점(주문 4 뒤)까지만 새로 등장, 대상 체인은 그때 이미 생산 가능. 확인: `LevelExtrasTests`.
  버블(방울)은 머지·납품·인벤토리 불가(`BoardPiece.IsBubble`). 12-04 T-109: 누르면 팝업 [다이아 n] [광고 보기] [닫기]
  (다이아 = 3단계 이하 3·4단계 5·5단계 이상 8, 모자라면 버튼 꺼짐 / 광고 `AdType.BubbleUnlock` 끝까지 봐야, 하루 5번).
  팝업이 떠 있어도 시간은 흐르고, 끝나면 반짝 효과와 함께 터져 골드 expire_gold(1). pop_gold 열은 더 쓰지 않는다.
  다이아(`Economy/Diamonds`, `cmt.diamond`): 처음 10 · 마을 해금 10 · 미션 완료 1 (`GameConfig` diamond*).
  소멸형 생산기는 `BoardPiece.IsTempGenerator`·`UsesLeft`.
  둘 다 보드 저장(`BoardCellSave.usesLeft`·`bubbleExpireAt`)에 들어가고, 미션 진행·드롭 수는 `cmt.extras.{마을}` 에 저장된다. 확인: `LevelExtrasServiceTests`.

### 셀 표기
| 항목 | 표기 | 예 |
| --- | --- | --- |
| 아이템 ID | `체인:단계` | `A:2` (밀가루) |
| 아이템×수량 (req, start_items) | `체인:단계x수량`, 여러 개는 `;` | `B:2x2;A:3x1` |
| board_layout | `gen_id` 또는 `gen_id@x,y`, `;` 구분 | `wheat_basket` |
| augment_thresholds | `entry` / `after_order:n` / `special:n` (스페셜 n개째 수리) / 복구율 숫자(예전), `;` 구분 | `after_order:1;special:1;special:2` |
| villages.locked_rows | 시작할 때 잠긴 아래쪽 줄 수 (12-04 T-112, 없으면 0) | `2` |
| homes.requires | 선행 과제 task_id, `;` 구분 (모두 고쳐야 열림) | `pier;hall;moka` |
| homes.role | 빈칸 / `augment`(증강 건물) / `unlock`(다음 마을 해금 건물, 마을에 1개·가장 비쌈) | `unlock` |
| augments.pool | `village_id` 또는 `fallback` | `V01` |
| augments.target | bonus_output·cooldown_down·capacity_up = `gen_id`/`*`, extra_recipe = `gen_id>chain_id`, merge_luck = `chain_id`/`*`, return_on_deliver = `chain_id`/`*`/`most_used`, order_discount = `체인:단계`, gold_up·stage_gold_up = `*` | `tool_box>A` |
| augments.valid_orders | 주문 번호, 범위, `;` 구분, 전부 = `*` (대체 증강은 `*` 만) | `1-6`, `4`, `*` |
| augments.cap_group | 상한 이름 = effect_type (`extra_recipe`, `bonus_output`, `merge_luck`, `cooldown_down`, `capacity_up`, `gold_up`) 또는 빈칸 | `bonus_output` |

## 머지 보드 M1 (T-005)
- 코드: `Scripts/Runtime/Board/` — `BoardModel`(칸 상태·이동), `BoardSetup`(마을 시작 배치), `BoardGridLayout`(칸↔화면 좌표), `BoardView`/`BoardPieceView`(표시·드래그).
- 좌표: x = 0(왼쪽)~6, y = 0(맨 위 줄)~6. 보드 크기는 `GameConfig` board_w × board_h — 기본 7×7 (성엽님 결정 11-29, 기획서 [제안] 7×9 대체, 세로 범위 6~8).
  저장본이 더 큰 보드(예전 7×9)라 보드 밖이 된 조각은 복원 시 가장 가까운 빈칸으로 옮긴다.
- 시작 배치: `gen_id@x,y` 는 그 칸 (CSV 에서는 쉼표 때문에 `"wheat_basket@3,4"` 처럼 따옴표로 감싼다),
  좌표 없는 `gen_id` 는 가운데 칸 (Width/2, Height/2), `start_items` 는 첫 생산기에서 가장 가까운 빈칸부터 (맨해튼 거리, 같으면 위 줄→왼쪽).
  마을 1 = 밀 바구니 (3,3), 밀 (3,2)·(2,3).
- 놓기: 빈칸 → 이동, 다른 조각(아이템·생산기) 위 → 자리 바꾸기, 보드 밖·같은 칸·잠긴 칸 → 원래 칸.
- 잠긴 칸 (12-04 T-112): 보드는 7×7 그대로, `villages.locked_rows`(2) 만큼 아래 줄 빈칸을 잠근 채 시작 (`BoardSetup.LockRows`).
  바로 옆(상하좌우) 칸에서 머지하면 열린다 (`BoardModel.CellUnlocked`). 저장 = `VillageSaveData.lockedCells` (옛 저장본은 잠금 없음). 확인: `BoardLockTests`.
- 씬: 메뉴 `CatMergeTown/Setup/Add Merge Board To Main Scene` (메인 씬에 `MergeBoard` 가 없으면 에디터 로드 시 자동 추가).
  `MergeBoard` 의 `villageId`(기본 V01) 마을로 플레이 시 보드를 만든다. 아트 연결 전에는 색 칸 + 이름 글자로 표시.

## 주문 대사 (T-024, 콘텐츠 §2-2·§2-4)
- 데이터: `Data/Tables/npcs.csv` (npc_id,name,species,village_id,role), `Data/Tables/order_dialogues.csv` (village_id,order_no,npc_id,request,thanks — 쉼표가 들어가므로 따옴표로 감싼다).
- 에셋: `Data/DialogueDataSource.asset` — 메뉴 `CatMergeTown/Data/Create or Relink Dialogue Assets` (없으면 에디터 로드 시 자동 생성). `Art/Characters/Nxx_이름_기본|웃음.png` 를 주민 스탠딩으로 연결한다. 검증: `CatMergeTown/Data/Validate Dialogue`.
- 코드: `Scripts/Runtime/Dialogue/` — `OrderDialogueDirector`(OrderService 열림→요청, 납품→감사 대사 대기열. 감사가 다음 주문 요청보다 먼저), `NpcDialogueView`(스탠딩 + 이름표 + 대사, 누르면 다음 줄. 스탠딩이 없으면 어두운 실루엣 + 이름표).
- 씬: 메뉴 `CatMergeTown/Setup/Add Npc Dialogue To Main Scene` → `NpcDialogue`. 게임 코드에서 `view.Bind(orderService)` 후 `StartVillage()`.

## 마을 복구 M6 (T-010)
- 코드: `Scripts/Runtime/Restore/`
  - `RestoreService` — 12-04: 복구율·단계 없음. `CompleteVillage()`(섬 홈 해금 건물 수리) 때 `VillageCompleted` 를 **1회** 보낸다
    (주문으로는 끝나지 않는다). 스테이지 보상 지급·로비 이동은 이 이벤트를 받는 쪽(마을 흐름 작업)에서 한다.
  - `RestorePresentation` — 연출 시간 진행 (순수 로직). 중간 전환 = `GameConfig.restoreStageTransitionSec`(2초)·스킵 없음,
    완료 = `restoreCompleteSec`(4초)·탭 스킵 (`restoreStageSkippable`/`restoreCompleteSkippable`). 연이어 바뀌면 차례로 재생.
  - `RestoreSceneView` — 화면 위쪽 대표 장소. 배경 + 이전/다음 단계 레이어를 교차 전환한다. 완료 연출 중에만 전체 화면 탭 영역(`RestoreSkipOverlay`)이 켜진다.
    `Bind(restoreService, config)` 로 연결. 연출은 `Time.unscaledDeltaTime` 으로 흐른다 (게임 시간 배율 무관).
  - `RestoreArtSet` (`Data/RestoreArtSet.asset`) — 마을별 단계 그림. `Art/Restore/ch1_*` → V01, `ch2_*` → V02 (파일 이름 순 = 단계 0·1·2).
- 씬: 메뉴 `CatMergeTown/Setup/Add Restore Area To Main Scene` (아트셋 다시 연결 포함). 메인 씬에 `RestoreArea` 가 없으면 에디터 로드 시 자동 추가.

## 보상형 광고 M8 (T-017)
- 코드: `Scripts/Runtime/Ads/`
  - `IAdService` — 광고 SDK 경계 ("끝까지 봤는가"만 돌려준다). `FakeAdService` — SDK 연동 전 가짜 광고. `GameConfig.fakeAdSeconds`(3초)가 지나면 Completed, 그 전에 닫으면 Closed.
  - `AdDailyLimits` — 종류별(에너지 충전·쿨타임 초기화·보상 2배) 하루 횟수 `adDailyLimit`(5). 기기 현지 날짜가 바뀌면 0. PlayerPrefs `CatMergeTown.Ads.Daily` 에 날짜와 함께 저장.
  - `AdRewardService` — 횟수 확인 → 광고 → **끝까지 봤을 때만** 보상과 횟수 +1. 에너지 +`adEnergyReward`(5, 상한 무시), 쿨타임 생산기 즉시 충전, 스테이지 보상 ×`adStageRewardMultiplier`(2).
  - `AdPopupController` — 에너지 부족 팝업(기다리기·광고, 상점 없음), 광고 확인 팝업, 가짜 광고 화면. 오늘 다 본 종류의 광고 버튼은 비활성.
  - `EnergyBarView` — 상단 에너지 숫자 + 다음 회복 시간 + [+](에너지 광고 확인 팝업). 위치는 T-020 HUD 배치(`BoardScreenLayoutConfig.hudEnergyX`).
- 진입: 에너지 0 에서 생산기 탭 → 에너지 부족 팝업 / 쿨타임 생산기 탭 → 안내의 광고 버튼 → 광고 확인 팝업 / 에너지 바 [+] → 광고 확인 팝업.
  보상 2배는 마을 완료 화면(T-022 `VillageCompleteScreenView`)이 `Rewards.WatchDoubleStageReward` 를 부른다.
  가짜 광고 화면은 자체 Canvas(sortingOrder 90)로 로비·마을 완료 화면 위에 그린다.
- 씬: 메뉴 `CatMergeTown/Setup/Add Ads And Energy Bar To Main Scene` → 캔버스 아래 `AdPopups`, SafeAreaRoot 아래 `EnergyBar`. 없으면 에디터 로드 시 자동 추가.

## 머지 보드 화면 HUD·주문 패널·생산기 표시 (T-020, 메커닉 §5·레벨 §4)
- 코드: `Scripts/Runtime/Hud/`
  - `BoardScreenLayoutConfig` (`Data/BoardScreenLayoutConfig.asset`) — 안전 영역 높이 비율로 아래→위 영역 경계: 보드 → 마을 인벤토리 → 주문 패널 → 마을 대표 장소 → 상단 HUD. HUD 안 에너지·골드·복구율 가로 위치.
  - `BoardScreenLayoutApplier` (SafeAreaRoot) — Awake 에서 영역 앵커를 에셋 값대로 맞춘다. `BoardScreenLayout` 이 순수 계산(테스트용).
  - `BoardScreenController` (SafeAreaRoot) — 마을이 보드에 연결되면 `OrderService`·`RestoreService`·골드를 만들고 HUD·주문 패널·대표 장소·대사에 연결. 주문 완료 → 생산기 해금.
  - `TopHudView` — 골드(즉시 갱신)·복구율 바. 에너지는 기존 `EnergyBar`(숫자 + 다음 회복 시간, 상한 이상이면 시간 표시 없음).
  - `OrderPanelView` — 열린 주문 최대 `openOrdersMax` 장. 요구 아이템 칸에 보드 개수/요구 개수, 보드에 요구 수량이 있으면 초록 체크. [납품] 은 모두 있을 때만 켜진다.
  - `GeneratorStatusOverlay` (MergeBoard) — 생산기 조각 아래쪽 띠에 남은 생산량, 쿨타임 중이면 시계(`ui_badge_timer`) + 남은 시간.
- 씬: 메뉴 `CatMergeTown/Setup/Add Board Screen HUD To Main Scene` → `TopHud`·`HudGold`·`HudRestore`·`OrderPanel` 추가, 기존 영역 재배치. 없으면 에디터 로드 시 자동 추가.

## 타이틀·로비 (T-021, 컨셉 §4 마을 완료 루프·콘텐츠 §2-3·§2-5·볼륨 §3)
- 코드: `Scripts/Runtime/Lobby/`
  - `TitleScreenView` — 앱을 켜면 맨 위에 뜬다. 화면 아무 곳 터치(`TapAnywhere`, 시작 버튼 없음 — T-066) → 닫힘. 시작 위치(마을/로비)는 `GameSaveBootstrap` 이 이미 정해 둔다. 로딩 화면에서 이미 터치하고 들어오면 뜨지 않는다 (T-094).
  - `LobbyScreenView` — `BoardScreenController.VillageLeft`(복구 완료 연출 → 마을 데이터 삭제) 를 받으면 곧바로 로비를 열고,
    카메라가 완료한 마을 핀 → 다음 해금 마을 핀으로 `GameConfig.lobbyCameraSec`(3초) 이동. `lobbyCameraSkippable` 이면 탭 즉시 도착.
    앱을 로비 상태로 켜면(`GameSaveBootstrap.LobbyRequested`) 카메라 이동 없이 다음 마을을 비춘다.
    핀: 해금·미완료 = 누르면 `GameSaveBootstrap.EnterVillage`, 완료·미해금 = 버튼 꺼짐. 들어갈 마을이 없으면 "다음 마을 준비 중".
    왼쪽 아래 동료 나비 스탠딩 + 말풍선(다음 마을 이름, villages.csv `name`).
  - `LobbyRules` / `LobbyCameraMove` — 핀 상태·다음 마을 판단, 카메라 이동 진행 (순수 로직, 테스트 `Tests/Editor/LobbyTests.cs`).
  - `LobbyLayout` (`Data/LobbyLayout.asset`) — 지도·핀·나비·버튼 그림, 지도 확대 배율, 마을별 핀 위치(지도 정규화 좌표), 문구.
- 씬: 메뉴 `CatMergeTown/Setup/Add Title And Lobby To Main Scene` → 캔버스 아래 `Lobby`·`Title` (각자 Canvas sortingOrder 50·100 으로 보드 화면 위).
  `GameSave` 의 "로비 없이 다음 마을 바로 시작" 임시 옵션을 끈다. 없으면 에디터 로드 시 자동 추가.

## 섬 홈 (12-01~12-02, 위 "타이틀·로비" 의 핀 입장 설명보다 이 절이 우선)
- 로비 = 섬 지도 하나가 곧 홈. `LobbyLayout.pinsEnterVillage = false` → 핀은 이름표만 (열린 마을 핀은 숨김), 마을 입장은 오른쪽 아래 [머지] (`LobbyScreenView.OpenMerge`). 보드 [홈] = 섬 홈. 지도는 끌어서 둘러본다 (`PanBy`).
- `LobbyQuestLayer` — 지금 마을의 복구 과제 말풍선(골드). 데이터 `LobbyLayout.homes`(V01·V02 10개씩), 완료 기록은 PlayerPrefs `cmt.home.<마을>`. 복구하면 `villageArts.objects` 의 그림이 broken → repaired 로 바뀌고 말풍선은 사라진다. 말풍선은 일반 과제가 한 마을에 `maxQuestBubbles`(3)개까지 순서대로, 스페셜은 늘 모두 뜬다 (`LobbyQuestLayer.OpenTasks`).
- `QuestStoryView` — 말풍선 → 사연 창(`HomeTask.npcId·story`) → [고쳐 주기] → 복구 연출 → 한마디(`thanks`). 연출 중에는 지도·말풍선·[머지] 를 막는다.
- `HomeRestoreHint` — 보드에서 고칠 골드가 모이면 [홈] 버튼에 ! , 막 모인 순간엔 말풍선 5초 (튜토리얼·대사 중엔 기다린다).
- 마을을 완료해도 안 고친 과제는 낡은 채로 남고, 나중에 섬 홈에서 고칠 수 있다.
- `IslandHomeTutorialView` / `IslandHomeTutorial` — 첫 진입 안내: 집터 → 대사 → [머지] 강조 → 보드 등장 → 마을 1 튜토리얼 (T-097).
- 그림: `Art/Lobby/lobby_world.jpg` (8192, `Tools/Blender/island_iso.py`) + `lobby_world.json`(핀 20개·주민 자리) + `Art/Restore/V01_iso/`·`Art/Restore/V02_iso/`(배경·복구 오브젝트 10개씩 파손/복구·layout.json). 마을 2 폐허·새 집 = `Tools/Blender/village02_iso.py`.
  그림과 json 은 한 묶음이다. `CatMergeTownLobbySceneSetup` 이 json 자리를 매번 다시 적용하므로 자리는 에셋이 아니라 Blender 스크립트에서 고친다.
- 지도는 화면 너비의 약 10배로 확대된다 → `SpriteImportPolicy` 가 이 파일만 최대 8192 로 들여온다 (2048 이면 깨져 보임).

## 마을 완료 화면·보상 2배 광고 (T-022, 메커닉 M6·M8, 볼륨 §2 UI)
- 흐름: 마지막 납품 → 스테이지 보상 지급·완료 기록 저장(M6 순서 1) → 복구 완료 연출 → 마을 데이터 삭제(`VillageLeft`)
  → **마을 완료 화면** → [확인] → 로비(카메라 이동). 로비는 `LobbyScreenView.CompleteScreen` 이 닫힐 때까지 기다린다.
- 코드: `Scripts/Runtime/Villages/`
  - `VillageCompleteRewardModel` — 스테이지 보상(골드·에너지, stage_gold_up 반영 값) 표시 값, 보상 2배 광고.
    끝까지 보면 스테이지 보상 × (`adStageRewardMultiplier` - 1) 추가 지급. 중간에 닫기·실패 = 지급·횟수 변화 없음.
    **마을 1개당 1회**: `VillageProgressState.doubleRewardClaimedIds` 에 기록·저장 (다시 켜도 다시 받지 못함).
  - `VillageCompleteScreenView` — 화면(Canvas sortingOrder 60): 마을 이름, 스테이지 보상 골드·에너지, [광고 보고 2배 받기] + 오늘 남은 횟수, [확인].
    광고 재생은 `AdPopupController` 의 광고 흐름(가짜 광고 화면·일일 횟수)을 쓴다.
- 씬: 메뉴 `CatMergeTown/Setup/Add Village Complete Screen To Main Scene` → 캔버스 아래 `VillageComplete`, 로비에 연결. 없으면 에디터 로드 시 자동 추가.
- 테스트: `Tests/Editor/VillageCompleteScreenTests.cs`.

## 화면
- Canvas Scaler: Scale With Screen Size, 기준 해상도·match 값은 `Data/ScreenLayoutConfig.asset` 에서 읽는다.
- `SafeAreaRoot` (SafeAreaFitter): `Screen.safeArea` 에 맞춰 앵커를 조정한다. 모든 UI 는 이 아래에 둔다.
- 노치 확인은 Game 뷰 대신 Device Simulator(설치됨) 에서 한다.

## 시작 검증 단계 (T-065)
- `Scripts/Runtime/Startup/`: `IStartupStep`(이름·가중치·결과 Success/Failure/UpdateRequired) → `StartupSequence` 가 넣은 순서대로 실행하고 진행률(0→1)을 알린다. 성공이 아닌 단계에서 멈춘다.
- 기본 순서(`StartupSteps.CreateDefault`): 원격 manifest 조회 → 앱 버전(`Application.version` ≥ `minAppVersion`) → 데이터 테이블 버전(`GameDataSource.tableVersion` == manifest `tableVersion`) → 번들 확인(자리, 항상 성공, TODO) → 에셋 미리 불러오기(T-054, `AssetPreloadStep`). 그룹·주소 설정은 T-053, `Art/README_Addressables.md`.
- Addressables 불러오기 (T-054): 아이콘(라벨 `item`·`generator`)·사운드(`sound`)·마을 배경(`board_bg`·`restore`)은 `AddressableAssetStore`(Scripts/Runtime/AssetLoading)가 로딩 씬에서 미리 불러와 캐시하고, 화면 코드는 `TryGet`/`Find` 로 동기로 받는다. 미리 불러오기 전이면 아이콘은 대체 아이콘, 소리는 무음. 데이터 에셋(`AudioFxConfig`·`BoardBackgroundSet`·`RestoreArtSet`)은 그림·소리 대신 주소(파일 이름)만 든다 — 씬·프리팹이 이 그룹 에셋을 직접 참조하면 안 된다 (메뉴 `CatMergeTown/Addressables/Check Direct References`, 씬 저장 시 Image·AudioSource 직접 참조는 자동으로 지운다). 메인 씬을 바로 플레이하면 처음 요청 때 동기로 미리 불러온다.
- 기준값: `Resources/CatMergeTown/StartupManifest.json`. `remoteManifestUrl` 에 정적 JSON(같은 형식) URL 을 넣으면 받아서 덮어쓰고, 비어 있거나 받지 못하면 로컬 값을 쓴다.
- CSV 를 새로 받으면 `GameDataSource.tableVersion` 과 manifest `tableVersion` 을 함께 올린다.
- `StartupRunner`(MonoBehaviour): 검증이 성공이 아니면 0.2V 는 `WarningRaised` 로 경고만 알리고 계속 진행한다 (강제 업데이트는 스토어 출시 때).

## 게임 시간·시간 배율 (T-004)
- 에너지 회복·생산기 쿨타임은 모두 `CatMergeTown.Timing.GameTime.Now`(Unix 초)로 기준 시각/종료 시각을 저장·비교한다.
  기기 UTC 시계 기준이라 앱이 꺼진 동안에도 진행된다 (메커닉 M4). `UnityEngine.Time` 은 쓰지 않는다.
- 배율 설정: `Resources/CatMergeTown/TimeScaleConfig.asset` (기본 10, 범위 1~60). 에디터를 열면 없을 때 자동 생성,
  또는 메뉴 `CatMergeTown/Setup/Create Time Scale Config`.
- 빌드 종류
  - 개발·QA = 에디터 또는 Development Build. 처음 실행 배율 10, 디버그 메뉴(오른쪽 위 `DBG` 버튼 / F1)에서 1~60 정수로 조절.
    고른 배율과 게임 시계 기준점은 PlayerPrefs 에 남아 재실행·앱 종료 중에도 같은 배율로 흐른다.
  - 출시 = Development Build 꺼짐 또는 스크립팅 심볼 `CMT_RELEASE`. 배율 1 고정(게임 시간 = 실제 시간), 디버그 메뉴 없음.
  - 전환 메뉴: `CatMergeTown/Build Settings/Dev-QA ...`, `CatMergeTown/Build Settings/Release ...`
    (Development Build 체크와 `CMT_RELEASE` 심볼을 현재 선택된 플랫폼에 함께 바꾼다). 빌드 시 종류가 콘솔에 찍힌다.

## 통합 플레이 테스트·수용 기준 점검 (T-028)
- 점검표: `QA/T-028_수용기준_점검표.md` (메커닉 §6 9개·레벨 §6 6개·콘텐츠 §6·볼륨 §5 — 통과/실패·확인 방법·실패 재현 절차).
- 자동 플레이: `Scripts/Runtime/Playtest/QaPlaythrough.cs` — 화면 없이 실제 서비스로 두 마을을 끝까지 플레이
  (10배 `GameTimeService`, 광고 없음, 막히면 기다림, 테스트 로그 연결). 시나리오는 `QaAcceptanceScenarios.cs`.
- 메뉴 `CatMergeTown/QA/Run Acceptance Playthrough (T-028)`: 증강·광고 없는 두 마을 / 마을 1 주문 순서 2가지 /
  효율 증강 2개(A1+A4, 시드 20개) 결과 표와 테스트 로그를 `{persistentDataPath}/CatMergeTown/qa/` 에 쓴다.
- 테스트: `Tests/Editor/AcceptancePlaythroughTests.cs`.

## 0.2V 통합 점검 (T-077)
- 점검표: `QA/T-077_0.2V_통합_점검표.md` — §1 EditMode 결과(자동 기록) · §2 에디터 자동 확인 항목 · §3 기기 점검표(6개 영역, 안드로이드 16:9·20:9) · §4 발견한 문제.
- EditMode 전체 실행이 끝나면 `Tests/Editor/V02CheckRecorder.cs` 가 영역별 통과/실패와 실패 테스트별 원인 작업 ID 를
  `QA/RunRecords/editmode_summary_T-077_latest.md` 와 점검표 §1 에 쓴다 (일부만 돌린 실행은 건너뜀).
- 원인 작업 ID 표: `Tests/Editor/V02TestOwnership.cs` (테스트 클래스 → 영역·작업 ID). **새 테스트 클래스를 만들면 한 줄 추가** — 빠지면 `V02IntegrationCheckTests` 가 실패한다.
- T-099 첫 실행 흐름(§3-7 N-1~N-11) 자동 에디터 플레이: `Scripts/Editor/CatMergeTownFirstFlowAutoPlay.cs`
  (메뉴 **CatMergeTown → QA → First Flow - Auto Play N-1~N-11 (T-099)** 또는 배치 `-executeMethod CatMergeTown.Editor.CatMergeTownFirstFlowAutoPlay.RunBatch`, `-nographics`·`-quit` 없이).
  실제 Loading → 메인 씬을 5번 플레이하고 `QA/RunRecords/first_flow_editor_play_latest.md` 와 점검표 §3-7 "에디터" 칸을 쓴다.
  EditMode 전체 + 자동 플레이를 한 번에: `QA/run_T-099_checks.bat`.

## 구글 로그인 Android (T-057)
- 설정 방법·구글 콘솔 준비물(패키지 이름·SHA-1): `Docs/T-057_구글로그인_설정방법.md`.
- Java 플러그인 `Plugins/Android/CmtGoogleSignIn.androidlib` (play-services-auth) ↔ C# `Auth/GoogleAuthProvider` (Android 기기에서만, 에디터는 가짜 로그인). SDK 응답 변환은 `Auth/GoogleSignInResultMapper`.
- 메뉴 `CatMergeTown/Android/Check Google Sign-In Setup` — 패키지 이름·플러그인 파일 점검과 SHA-1 확인 명령. 설정 화면에 로그인한 사용자 ID 줄(`AuthUserId`)이 나온다.

## Apple 로그인 iOS (T-058)
- 설정 방법·Apple 개발자 계정 준비물: `Docs/T-058_Apple로그인_설정방법.md`.
- 네이티브 플러그인 `Plugins/iOS/CmtAppleSignIn.mm` (AuthenticationServices, 외부 패키지 없음) ↔ C# `Auth/AppleAuthProvider` (`IosAppleSignInBridge`, iOS 기기에서만). 응답 변환은 `Auth/AppleSignInResultMapper`.
- Xcode 후처리(`Editor/CatMergeTownAppleSignInSetup`, iOS 빌드 대상일 때만 컴파일): AuthenticationServices.framework 연결 + 권한 파일에 `com.apple.developer.applesignin = [Default]`.
- 메뉴 `CatMergeTown/iOS/Check Apple Sign-In Setup` · `Switch Build Target To iOS` · `Build Xcode Project` (명령줄 `CatMergeTownAppleSignInSetup.BuildIOS`). iOS 설정 화면 버튼 = [Apple 로그인] [구글 로그인].
