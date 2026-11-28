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
