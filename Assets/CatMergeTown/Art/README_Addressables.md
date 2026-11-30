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
| `CMT_Village_V01`, `CMT_Village_V02` … (마을별 배경) | `Backgrounds` | `bg_board_village##` | background, board_bg, V## |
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

## 참고
- 지금 게임 코드는 아직 Addressables 로 읽지 않는다 (IconCatalog·AudioFxConfig 직접 참조). 로딩 전환은 다음 작업에서 한다.
