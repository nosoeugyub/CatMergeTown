# Idle RPG 프로토타입 — AI 협업 핸드오프 (Claude ↔ GPT)

> 이 문서는 Claude와 GPT가 번갈아 작업할 때 공유하는 **단일 진실 소스**다.
> 작업을 마치면 맨 아래 **작업 로그**에 한 줄 추가하고, 구조를 바꿨다면 해당 섹션도 갱신한다.

## 1. 게임 루프 (현재 구현)

용병단(기사·궁수)이 마을 입구에서 적을 **자동 공격** → 처치 시 **골드/나무** 획득 → 다음 지역(스테이지)으로 진행.
- 골드: 기사/궁수 **강화** (공격력 증가, 비용은 레벨마다 증가)
- 나무: **여관 복구**(공격 속도 x1.25), **작업장 복구**(처치 골드 x1.5) — 폐허 → 건물로 바뀌며 상태 저장
- **연계 스킬** 버튼: 쿨다운 8초, 큰 데미지
- 5 스테이지마다 **보스**(HP x3, 보상 x3)
- **방치 보상**: 마지막 접속 이후 시간(최대 8시간) × 분당 골드/나무
- 진행 상황은 `PlayerPrefs`의 `IdleRpg_Save_v1` 키에 JSON으로 자동 저장(10초마다 + 일시정지/종료 시)

## 2. 실행 방법

1. Unity에서 메뉴 **`IdleRpg > Build Main Scene`** 실행 → `Assets/01.Scene/Main.unity`가 열리고 계층이 생성·저장된다.
2. Play.
3. 세이브 초기화: 메뉴 **`IdleRpg > Delete Save Data`** 또는 GameManager 컴포넌트 우클릭 → `Debug/Reset Save`.
4. 치트: GameManager 컴포넌트 우클릭 → `Debug/+1000 Gold +100 Wood` (Play 중).

> ⚠️ 빌더는 `[Systems]`, `[World]`, `[UI]` 루트를 **지우고 다시 만든다**. 씬에서 손으로 배치한 내용은 재빌드 시 사라지므로,
> 배치를 확정하고 싶으면 빌더 코드(`IdleRpgSceneBuilder.cs`)의 좌표를 수정하거나, 더 이상 빌더를 돌리지 않는다.
> 밸런스 에셋(`IdleBalance.asset`)은 이미 있으면 **덮어쓰지 않는다**.

## 3. 씬 계층 (Main.unity)

```
Main Camera / Directional Light      (빌더가 위치·각도만 조정)
[Systems]
  └ GameManager                      IdleGameManager + BattleController
[World]
  ├ Environment                      Ground, Road, Village Path, Nature(나무·덤불·돌), Props
  ├ Village
  │   ├ Building - 여관              BuildingSlot (Ruined / Restored 자식 토글)
  │   └ Building - 작업장            BuildingSlot
  ├ Party
  │   ├ Knight                       Suriyun M02 + UnitAnimator + HeroUnit
  │   └ Archer                       Suriyun M03 + UnitAnimator + HeroUnit
  └ Battlefield
      ├ EnemySpawnPoint
      └ Enemies                      (런타임에 적 생성)
[UI]
  ├ HUD Canvas                       IdleHud (1600x900 기준, ScreenSpaceOverlay)
  │   ├ Damage Popups                DamagePopupSpawner
  │   ├ Top Bar                      타이틀 / 지역 / 골드 / 나무
  │   ├ Enemy Panel                  이름 / HP바
  │   └ Bottom Panel                 파티 정보 / 상태 메시지 / 버튼 5개
  └ EventSystem
```

## 4. 코드 구조 (`Assets/02.Script/Prototype/`, namespace `IdleRpg`)

| 폴더 | 파일 | 역할 |
|---|---|---|
| Core | `IdleGameManager.cs` | 진입점. 세이브 데이터 소유, 재화·강화·건물 규칙, `StateChanged`/`Message` 이벤트 |
| Core | `IdleBalanceConfig.cs` | 밸런스 ScriptableObject (`Assets/10.SO/IdleRpg/IdleBalance.asset`) |
| Core | `IdleSaveData.cs` | 저장 데이터 + `IdleSaveSystem`(PlayerPrefs JSON) |
| Core | `OfflineReward.cs` | 방치 보상 계산(순수 함수) |
| Battle | `BattleController.cs` | 적 스폰, 영웅 자동 공격, 스킬, 처치 이벤트 |
| Battle | `HeroUnit.cs` / `EnemyUnit.cs` | 유닛 단위 연출·HP |
| Battle | `UnitAnimator.cs` | 상태 이름으로 애니 재생 (`Idle/Attack/Shoot/Skill/Hit/Die/Victory`) |
| Battle | `ArrowFx.cs` | 임시 화살 연출 |
| Village | `BuildingSlot.cs` | 폐허/복구 비주얼 토글 |
| UI | `IdleHud.cs` / `DamagePopupSpawner.cs` | HUD 바인딩, 데미지 숫자 |
| Common | `PrototypeVisuals.cs` | 머티리얼 생성, 높이 맞추기(FitToHeight) |
| Editor | `IdleRpgSceneBuilder.cs` | 씬/애니메이터/밸런스 에셋 생성 |

**의존 방향 (지킬 것):** `UI → Core ← Battle/Village`. 
- 상태 변경은 반드시 `IdleGameManager` API를 통해서만 (`UpgradeHero`, `Repair`, `UseSkill`, `HandleEnemyKilled`).
- UI는 이벤트를 구독해서 **표시만** 한다. UI에서 `Data`를 직접 수정하지 않는다.
- 수치는 코드에 하드코딩하지 말고 `IdleBalanceConfig`에 필드를 추가한다.

**생성되는 에셋**
- `Assets/12.Animator/IdleRpg/IdleUnit.controller` — Suriyun `Animations_v3` 클립으로 만든 단순 컨트롤러 (빌드할 때마다 재생성).
  원본 `Animations_check.controller`는 int 파라미터 방식이라 코드에서 다루기 어려워 사용하지 않음.
- `Assets/05.Materials/IdleRpg/*.mat` — 지면/길/폐허 임시 머티리얼

## 5. 사용 에셋

- 영웅: `Suriyun/Characters/Castle Guard/M02`(기사), `Castle Guard Archer/M03`(궁수)
- 적: `RedKnight/M05`(숲 도적), `RedMage/F05`(붉은 마법사), 보스 `Dragoon/F02`(용기병 두목)
- 건물: `Suntail Village/Prefabs/Buildings/House_2`(여관), `House_4`(작업장)
- 자연/소품: `Suntail Village/Prefabs/Nature/*`, `Environment/*`, `Props/*`
- 폰트: `Assets/07.Asset/Font/NotoSansCJKkr-Black.otf` (UGUI Text, 한글 TMP 폰트 에셋이 없어서 Legacy Text 사용)
- 에셋 스케일이 제각각이라 빌더/스폰 시 `PrototypeVisuals.FitToHeight`로 높이를 맞춘다 (영웅 1.6, 건물 4.5).

## 6. 협업 규칙 (Claude / GPT 공통)

1. **작업 범위**: 이 폴더(`Assets/02.Script/Prototype/`)와 `Main.unity`만. `MainScene.unity`와 기존 농장 게임 코드(`02.Script/NSY` 등)는 건드리지 않는다.
2. **씬 파일 동시 편집 금지**: `Main.unity`는 머지가 거의 불가능하다. 씬 구조 변경은 가능한 한 **빌더 코드로** 하고, 씬은 빌더로 재생성한다.
3. **한 번에 한 AI가 한 영역**: 작업 시작 전 아래 "진행 중" 칸에 담당/영역을 적는다. 겹치면 먼저 적은 쪽 우선.
4. 새 스크립트는 `namespace IdleRpg` 안에, 적절한 하위 폴더에 둔다.
5. 컴파일 확인 후 커밋. 커밋 메시지에 `[Proto]` 접두어.
6. 세이브 구조(`IdleSaveData`)에 필드를 추가할 때는 기본값이 안전해야 한다(구 세이브 호환). 필드 이름 변경/삭제 금지 — 필요하면 키 버전을 `v2`로 올린다.

## 7. 진행 중

| 담당 | 영역 | 상태 |
|---|---|---|
| - | - | - |

## 8. 다음 작업 후보

- [ ] Unity에서 빌드 후 Game 뷰 확인 (16:9, 좁은 화면). 카메라/UI 위치 미세 조정 — 빌더 `ConfigureCameraAndLight`, `BuildHud`
- [ ] 영웅 공격 시 앞으로 살짝 돌진했다가 복귀하는 연출
- [ ] 적이 영웅을 반격(영웅 HP, 패배 시 이전 지역으로 후퇴)
- [ ] 히트 이펙트 교체 (`Hovl Studio` 파티클), 화살 프리팹 교체 (`Castle Guard Archer/Prefab/ArrowMG`)
- [ ] 방치 보상 팝업 UI (지금은 하단 메시지로만 표시)
- [ ] 용병 추가 (`RedKnight`, `Archbishop`, `Nana` 등) + 고용 버튼
- [ ] 건물 레벨(복구 이후 추가 업그레이드)
- [ ] 큰 숫자 표기 (`02.Script/NSY/Templete/Common/LargeNumber.cs` 재사용 검토)
- [ ] 세로(포트레이트) 모바일 레이아웃 여부 결정 — 현재 가로 1600x900 기준

## 9. 작업 로그

| 날짜 | 작업자 | 내용 |
|---|---|---|
| 2026-10-17 | GPT | 단일 스크립트 `IdleRpgPrototype.cs`로 런타임 생성 프로토타입 작성 |
| 2026-10-17 | Claude | 역할별 스크립트로 분리(Core/Battle/Village/UI), 에디터 빌더로 씬 계층을 실제 저장하도록 변경, 세이브/방치보상/보스/작업장/스킬 쿨다운/데미지 숫자/전용 애니메이터 추가. 기존 `IdleRpgPrototype.cs`, `IdleRpgPrototypeBuilder.cs` 삭제 |
