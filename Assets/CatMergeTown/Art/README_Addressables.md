# Addressables 주소 이름 규칙 (T-053)

## 핵심 규칙
- **주소 = 파일 이름에서 확장자를 뺀 것.** 예: `Art/Items/item_A1_밀.png` → 주소 `item_A1_밀`
- **데이터의 sprite 키 = 주소.** `items.csv`·`generators.csv` 의 `sprite` 칸 값이 그대로 Addressables 주소다.
- 사운드 연결표(`CatMergeTownAudioSetup.SfxFiles`, `LobbyBgmFile`, `VillageBgmFile`)의 파일 이름도 그대로 주소다.
- 주소는 프로젝트 전체에서 겹치면 안 된다 (다른 폴더라도 같은 파일 이름 금지). 테스트가 검사한다.
- 파일 이름 앞머리(접두어)로 그룹·라벨이 정해진다. 새 에셋은 아래 표의 폴더·접두어를 지켜 넣으면 자동으로 등록된다.
  접두어가 맞지 않는 파일은 등록되지 않는다.

## 그룹과 라벨

| 그룹 | 폴더 (`Assets/CatMergeTown/Art/…`) | 파일 접두어 | 라벨 |
|---|---|---|---|
| `CMT_CommonUI` (공용 UI) | `UI` | `ui_` | ui |
| | `Effects` | `fx_` | ui, fx |
| | `Augments` | `aug_` / `card_` | ui, augment, augment_icon / augment_card |
| | `Lobby` | `lobby_`, `pin_` | ui, lobby |
| `CMT_ItemsGenerators` (아이템·생산기) | `Items` | `item_` / `gen_` | item / generator |
| `CMT_Characters` (캐릭터) | `Characters` | `PC##_` / `N##_` | character, player / character, npc |
| `CMT_Village_V01`, `CMT_Village_V02` (마을별 배경, 12-13 마을 3부터는 만들지 않음) | `Backgrounds` | `bg_board_village##` | background, board_bg, V## |
| | `Restore` | `ch#_` | background, restore, V## |
| `CMT_Sound` (사운드) | `Audio` | `bgm_` / `sfx_` | sound, bgm / sound, sfx |
| `CMT_Opening` (오프닝) | `Opening` | `opening_` | opening |

- 마을 번호는 `villages.csv` 의 `village_id` (V01, V02 …) 와 같다. `bg_board_village01`·`ch1_…` → `V01`.
- 그룹 묶음 방식: Pack Together, 로컬 빌드·로드 경로 (서버 없음, 기획서 §4).

## 메뉴
- `CatMergeTown/Addressables/Setup Groups` — 설정 파일(`Assets/CatMergeTown/AddressableAssetsData`)·그룹·라벨을 만들고 등록을 맞춘다.
  에디터를 열 때 등록이 모자라면 한 번 자동으로 실행된다.
- `CatMergeTown/Addressables/Build (New Build)` — 그룹을 맞춘 뒤 Default Build Script 로 새로 빌드한다
  (Addressables Groups 창의 Build > New Build > Default Build Script 와 같다).
- 배치 모드: `-executeMethod CatMergeTown.Editor.CatMergeTownAddressablesSetup.BatchBuild`

## 게임 코드에서 불러오기 (T-054)
- 아이콘(`CMT_ItemsGenerators`)·사운드(`CMT_Sound`)·마을 배경(`CMT_Village_*`)은 게임 코드가 Addressables 로 불러온다.
  - 로딩 씬 시작 검증 마지막 단계 `에셋 미리 불러오기`(AssetPreloadStep)가 라벨 `item`·`generator`·`sound`·`board_bg`·`restore` 를 불러와
    `AddressableAssetStore`(Scripts/Runtime/AssetLoading)에 캐시한다. 화면 코드는 주소로 바로(동기) 받는다.
  - 미리 불러오기 전에 요청하면 아이콘은 대체 아이콘, 소리·배경은 없음으로 넘어간다 (오류 아님).
  - 메인 씬을 바로 플레이하면 처음 요청 때 동기로 미리 불러온다. 플레이 전 에디터·EditMode 테스트는 AssetDatabase 로 같은 주소를 채운다.
- 데이터 에셋은 그림·소리 대신 **주소(= 파일 이름에서 확장자 뺀 것)** 만 든다:
  `items.csv`/`generators.csv` sprite 칸, `AudioFxConfig`(clipKey·lobbyBgmKey·villageBgmKey), `BoardBackgroundSet`(backgroundKey),
  `RestoreArtSet`(backgroundKey·stageLayerKeys), 증강 화면 `acquireSfxKey`. `IconCatalog.sprites` 는 비워 둔다.
- 이 세 그룹의 에셋을 씬·프리팹·데이터 에셋이 직접 참조하면 안 된다 (번들과 중복 포함).
  - 씬을 저장할 때 Image·AudioSource 에 남은 직접 참조는 자동으로 지운다 (실행 중에 다시 채움).

## 씬이 직접 쓰는 에셋은 그룹에 넣지 않는다 (T-054)
- 공용 UI·캐릭터·오프닝 에셋은 아직 씬·프리팹·데이터가 직접 참조한다 (게임 코드가 Addressables 로 불러오지 않음).
  이런 에셋은 씬과 함께 플레이어에 이미 들어가므로, `Setup Groups` 가 **Addressables 그룹에 등록하지 않는다** (번들과 중복 포함 방지).
  - "직접 참조" = `Scenes`·`Prefabs`·`Data`·`Resources` 폴더의 씬·프리팹·ScriptableObject, 빌드 목록 씬, 프로젝트의 모든 Resources 폴더 에셋이
    직접·간접으로 쓰는 에셋 (`CatMergeTownAddressablesSetup.ReferencedPaths`).
  - 그래서 `CMT_CommonUI`·`CMT_Characters`·`CMT_Opening` 그룹에는 씬이 쓰지 않는 에셋만 남는다 (비어 있어도 그룹은 남긴다).
  - 나중에 이 에셋을 게임 코드가 Addressables 로 불러오게 바꾸면, 먼저 씬·데이터의 직접 참조를 주소로 바꾼다. 그러면 다음 `Setup Groups` 때 자동으로 등록된다.
  - 아이콘·사운드·마을 배경 그룹은 이 예외가 없다. 씬이 직접 참조하면 등록에서 빼지 않고 검사가 실패한다.
- 검사 (모든 그룹, 0건이어야 함):
  - 메뉴 `CatMergeTown/Addressables/Check Direct References` — 씬·프리팹·데이터가 Addressables 그룹 에셋을 직접 참조하는지
  - EditMode 테스트 `AddressableAssetStoreTests` — 같은 검사 + Analyze 규칙
    "Check Scene to Addressable Duplicate Dependencies"·"Check Resources to Addressable Duplicate Dependencies" 를 실제로 실행해 결과 0건 확인
    (결과를 거르지 않고, 열린 씬 상태와 관계없이 항상 실행한다)
