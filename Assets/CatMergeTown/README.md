# CatMergeTown

세로형 머지 게임. 기존 방치형 RPG 프로토타입(`Assets/02.Script` 등)과 분리된 별도 게임이다 (메커닉 §4).
이 폴더의 코드는 asmdef 로 묶여 있어 기존 코드(Assembly-CSharp)를 참조할 수 없다.

## 폴더
- `Scenes/` — `CatMergeTown_Main.unity` (메인 씬)
- `Scripts/Runtime/` — 게임 코드 (`CatMergeTown.Runtime`)
- `Scripts/Editor/` — 에디터 도구 (`CatMergeTown.Editor`)
- `Data/` — 설정·데이터 테이블 (ScriptableObject/CSV). `ScreenLayoutConfig.asset` = 1080×1920 기준
- `Prefabs/`, `Art/Sprites/`, `Art/UI/`, `Audio/` — 에셋
- `Tests/Editor/` — EditMode 테스트 (`CatMergeTown.Tests.Editor`)

## 씬 만들기
메뉴 `CatMergeTown/Setup/Create Folders + Main Scene`.
씬이 없으면 에디터를 열 때 한 번 자동으로 만든다 (열린 씬에 저장 안 된 변경이 없을 때).

## 화면
- Canvas Scaler: Scale With Screen Size, 기준 해상도·match 값은 `Data/ScreenLayoutConfig.asset` 에서 읽는다.
- `SafeAreaRoot` (SafeAreaFitter): `Screen.safeArea` 에 맞춰 앵커를 조정한다. 모든 UI 는 이 아래에 둔다.
- 노치 확인은 Game 뷰 대신 Device Simulator(설치됨) 에서 한다.
