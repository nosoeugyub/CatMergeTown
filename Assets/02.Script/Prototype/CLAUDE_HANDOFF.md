# Idle RPG 프로토타입 — AI 협업 핸드오프 (Claude ↔ GPT)

> 이 문서는 Claude와 GPT가 번갈아 작업할 때 공유하는 **단일 진실 소스**다.
> 작업을 마칠 때마다 맨 아래 **작업 로그**에 날짜·작업자·변경 내용을 한 줄 추가한다. 씬/에셋만 수정한 작업과 플레이 스타일 조정도 예외 없이 기록하며, 컨셉·구조·실행 방법이 달라졌다면 관련 섹션도 함께 갱신한다.

## 1. 컨셉 / 게임 루프 — "냥이 원정대" (세븐나이츠 키우기 스타일)

플레이어 캐릭터인 **고양이(Suriyun Pspsps Chibi_Cat)** 5마리 원정대가 **투구 쓴 왕국 경비대(Castle Guard)**를 뚫고 진격한다.

- **자동 전진 → 웨이브 조우 → 자동 전투**가 끝없이 반복 (무한 스크롤 길)
- 적 처치 시 **골드** + **처치 게이지** 상승 → 게이지가 차면 **보스 도전**
  - 자동 보스 ON이면 웨이브 정리 후 자동 도전, OFF면 `보스 도전` 버튼
  - 보스: 제한 시간 40초, 졸개 2마리 동반. 처치 시 다음 스테이지(`1-1` → `1-2` …), 골드 + 보석
  - **실패**(시간 초과/전멸) 시 자동 보스가 꺼지고 같은 스테이지 반복 사냥 → 성장 후 재도전
- **진형**: 전열(전사·탱커) / 후열(궁수·마법사·힐러), 적은 가까운 영웅을 노리고 탱커 스킬로 어그로
- **스킬**: 영웅별 1개, 쿨다운, **자동 스킬** 토글 또는 하단 스킬 버튼으로 수동 시전
  - Strike(단일 강타) / AreaBlast(적 전체) / HealAll(아군 전체 회복) / Guard(보호막 + 도발)
- **성장**: 골드로 영웅 **레벨업**(공격/체력 +12%/Lv), 골드로 **영웅 영입**(삼색 100 / 까망 300 / 루나 1,500 / 모찌 4,000). **치즈 1마리로 시작**, 웨이브 크기는 파티 인원에 맞춰 늘어남
- 웨이브 클리어 시 생존 영웅 25% 회복, 쓰러진 영웅 30% 부활. 전멸 시 2초 후 전원 부활하고 재진격
- **x2 배속**, **방치 보상**(접속 종료 시간 × 분당 6마리 처치 골드, 최대 8시간)
- 저장: `PlayerPrefs` `IdleRpg_Save_v2` (JSON, 10초마다 + 일시정지/종료 시)
- **표현 방식: 2D 횡스크롤** — 99.Assets의 고양이·경비병 3D 프리팹을 씬 빌드 때 정면 스프라이트로 굽고, 전투 런타임에는 `SpriteRenderer`를 사용한다. 대형 애니메이션 시트 없이 이동 바운스·공격 리액션·피격 플래시로 2D 모션을 준다.

### 영웅

| ID | 이름 | 직업 | 모델 | 스킬 | 시작 |
|---|---|---|---|---|---|
| cheese | 치즈 | 전사 | Chibi_Cat_01 (플레이어 캐릭터) + 나무 몽둥이 | 냥냥 펀치 (Strike) | O |
| calico | 삼색 | 궁수 | Chibi_Cat_03 | 화살비 (AreaBlast) | 영입 100 |
| kkamang | 까망 | 탱커 | Chibi_Cat_02 + 프라이팬 | 냥철벽 (Guard) | 영입 |
| luna | 루나 | 마법사 | Chibi_Cat_05 | 별똥별 (AreaBlast) | 영입 |
| mochi | 모찌 | 힐러 | Chibi_Cat_07 | 츄르 파티 (HealAll) | 영입 |

### 적
- 왕국 창병 `Castle Guard/M02` (근접), 왕국 궁병 `Castle Guard Archer/M03` (원거리), 보스 경비대장 `Dragoon/F02`

## 2. 실행 방법

1. Unity 메뉴 **`IdleRpg > Build Main Scene`** → 캐릭터 스프라이트 생성 후 `Assets/01.Scene/Main.unity` 생성·저장
2. **Game 뷰 해상도를 1080x1920(세로)** 로 설정 (또는 Device Simulator). 가로 화면에선 UI가 겹친다.
3. Play
4. 세이브 초기화: **`IdleRpg > Delete Save Data`** / GameManager 우클릭 → `Debug/Reset Save`
5. 치트(Play 중 GameManager 우클릭): `Debug/+10000 Gold`, `Debug/Fill Boss Gauge`
6. 밸런스/영웅 데이터를 기본값으로: **`IdleRpg > Reset Balance and Hero Data`**

> ⚠️ 빌더는 `[Systems]`, `[World]`, `[UI]` 루트를 **지우고 다시 만든다**. 씬에서 손으로 바꾼 배치는 사라진다.
> `IdleBalance.asset`(dataVersion 2 이상), `HeroDatabase.asset`은 이미 있으면 **덮어쓰지 않는다** — 수치 조정은 에셋에서.
> 프로젝트 설정(화면 방향 등)은 MainScene과 공유라 건드리지 않았다.

## 3. 씬 계층 (Main.unity)

```
Main Camera                          BattleCamera (Orthographic, XY 평면 횡스크롤)
[Systems]
  └ GameManager                      IdleGameManager + BattleController
[World]
  ├ Environment                      ScrollingGround + 2D 잔디길·나무·꽃 타일, 지나가면 앞으로 재배치
  └ Battlefield
      ├ PartyAnchor                  진형 기준점 (전진하며 이동)
      ├ Heroes                       SpriteRenderer 캐릭터 (런타임 생성, XY 진형)
      └ Enemies                      SpriteRenderer 경비병 (런타임 생성)
[UI]
  ├ HUD Canvas                       IdleHud (1080x1920, ScreenSpaceOverlay)
  │   ├ HP Bars / Popups             HpBarLayer, DamagePopupSpawner
  │   ├ Top Bar                      골드 / 보석 / 전투력
  │   ├ Stage Panel                  스테이지명, 처치 게이지, 자동 보스, 보스 도전
  │   ├ Boss Panel                   보스 HP / 남은 시간 (보스전에만 표시)
  │   ├ Speed / Auto Skill           우측 토글
  │   ├ Banner                       "1-1 클리어!" 등 중앙 배너
  │   └ Bottom Panel                 상태 메시지 / 스킬 버튼 5 / 영웅 행 5 (레벨업·영입)
  └ EventSystem
```

## 4. 코드 구조 (`Assets/02.Script/Prototype/`, namespace `IdleRpg`)

| 폴더 | 파일 | 역할 |
|---|---|---|
| Core | `IdleGameManager.cs` | 진입점. 세이브 소유, 골드/보석/레벨업/영입/스테이지/토글 규칙, `StateChanged`·`Message`·`Banner` 이벤트 |
| Core | `IdleBalanceConfig.cs` | 밸런스 SO (`Assets/10.SO/IdleRpg/IdleBalance.asset`) |
| Core | `HeroDatabase.cs` | 영웅 SO (`Assets/10.SO/IdleRpg/HeroDatabase.asset`) + `HeroDefinition`/`SkillDefinition`/`EnemyDefinition` |
| Core | `IdleSaveData.cs` | 저장 데이터 + `IdleSaveSystem` |
| Core | `OfflineReward.cs` | 방치 보상 계산(순수 함수) |
| Battle | `BattleController.cs` | 페이즈(Advancing/Fighting/Boss/Regrouping), 진형, 타겟팅, 웨이브/보스 스폰, 스킬 시전 |
| Battle | `CombatUnit.cs` | 영웅·적 공용 유닛: 이동, 평타(치명타 12%), 피격, 보호막, 회복, 사망/부활 |
| Battle | `UnitAnimator.cs` | 2D 스프라이트 이동 바운스·공격/피격/사망 리액션 |
| Battle | `BattleCamera.cs` / `ScrollingGround.cs` | Orthographic XY 카메라 / 2D 무한 길 |
| Battle | `ArrowFx.cs` | 2D 화살·마법구 스프라이트 투사체 |
| UI | `IdleHud.cs` / `HpBarLayer.cs` / `DamagePopupSpawner.cs` | HUD 바인딩 / 머리 위 HP바 / 데미지·회복·스킬명 팝업 |
| Common | `PrototypeVisuals.cs` | 머티리얼 생성, FitToHeight |
| Editor | `IdleRpgSceneBuilder.cs` | 씬, 애니메이터 2종, 데이터 에셋 생성 |

**의존 방향 (지킬 것):** `UI → Core ↔ Battle`
- 재화/레벨/진행 변경은 반드시 `IdleGameManager` API로 (`LevelUp`, `Recruit`, `ChallengeBoss`, `Handle*`).
- 전투 내 상태(유닛 HP, 페이즈)는 `BattleController`가 소유. UI는 이벤트를 구독해 **표시만** 한다.
- 수치는 하드코딩하지 말고 `IdleBalanceConfig` / `HeroDatabase`에 필드를 추가한다.
- HUD 영웅 행/스킬 버튼은 `HeroDatabase.heroes` **순서(인덱스)** 에 대응 (현재 5칸).

**생성 에셋**
- `Assets/12.Animator/IdleRpg/IdleCat.controller` (Pspsps `Anim_Chibi@*`), `IdleSD.controller` (`AnimSD@*`) — 빌드 때 정면 스프라이트를 캡처할 때만 사용
- `Assets/05.Materials/IdleRpg/*.mat`
- `Assets/02.Script/Prototype/Generated2D/*.png` — 고양이·경비병 3D 프리팹에서 빌드 때 생성하는 정면 스프라이트

## 5. 협업 규칙 (Claude / GPT 공통)

1. **작업 범위**: 이 폴더와 `Main.unity`만. `MainScene.unity`와 기존 농장 게임 코드(`02.Script/NSY`, `TEST/` 등)는 건드리지 않는다. (`AttackTestPlayer` 등 기존 플레이어 프리팹은 게임플레이 스크립트가 많이 붙어 있어 쓰지 않고 원본 Pspsps 모델을 사용)
2. **씬 파일 동시 편집 금지**: 씬 구조 변경은 **빌더 코드로** 하고 씬은 빌더로 재생성한다.
3. **한 번에 한 AI가 한 영역**: 작업 전 아래 "진행 중"에 담당/영역을 적는다.
4. 새 스크립트는 `namespace IdleRpg`, MonoBehaviour는 **파일명 = 클래스명**.
5. 컴파일 확인 후 커밋, 메시지 접두어 `[Proto]`.
6. 세이브 구조(`IdleSaveData`) 필드는 추가만, 이름 변경/삭제 금지 — 필요하면 키 버전을 올린다(현재 `v2`).
7. **모든 작업 완료 시 이 문서의 작업 로그를 갱신한다.** 코드 변경이 없어도 씬, 에셋, UI/플레이 스타일만 변경했다면 기록한다. 다음 작업자가 현재 상태를 알 수 있도록 바뀐 대상과 결과를 구체적으로 적는다.

## 6. 진행 중

| 담당 | 영역 | 상태 |
|---|---|---|
| GPT | 2D 씬 및 SD 캐릭터 애니메이션 | 2D Main 씬 빌드와 기존 캡처 PNG 16종 생성 완료. 새 손그림 SD 애니메이션 시트 8종은 프롬프트 준비 완료(`tmp/imagegen/cat-animation-sheets.jsonl`); API 키는 등록됐지만 생성 요청이 `insufficient_quota`로 거절됨. API 크레딧 충전 후 재개 필요 |

## 7. 다음 작업 후보

- [ ] API 크레딧 준비 후 SD 고양이 5종·적 3종 애니메이션 시트 생성, 프레임 분리 및 Unity 전투 상태에 연결; 이후 1080x1920 Game 뷰 시각 확인
- [ ] 밸런스 1차 튜닝 (1-1 보스가 레벨업 2~4회 후 깨지는지)
- [ ] 소환(가챠): 보석으로 영웅 획득 + 중복 시 별(성급) 상승 — 지금은 보석이 쌓이기만 함
- [ ] 스킬 컷인 연출(초상화 + 스킬명 띠), 히트 이펙트(`Hovl Studio`)
- [ ] 영웅 장비/훈련(공격·체력 별도 강화) 탭, 하단 메뉴 탭화
- [ ] 레벨업 x1/x10/MAX 일괄 버튼
- [ ] 방치 보상 팝업(상자 수령 UI)
- [ ] 큰 숫자 표기(1.2만, 3.4억) — `02.Script/NSY/Templete/Common/LargeNumber.cs` 재사용 검토
- [ ] 6번째 이상 영웅 지원 (HUD 행 스크롤)

## 8. 작업 로그

| 날짜 | 작업자 | 내용 |
|---|---|---|
| 2026-10-17 | GPT | 단일 스크립트 `IdleRpgPrototype.cs`로 런타임 생성 프로토타입 작성 |
| 2026-10-17 | Claude | 역할별 스크립트로 분리, 에디터 빌더로 씬 계층 저장, 세이브/방치보상/보스/스킬 쿨다운/데미지 숫자/전용 애니메이터 추가 |
| 2026-10-17 | GPT | Unity `IdleRpgSceneBuilder.Build` 실행, `Main.unity`에 월드·파티·전투·HUD 계층 생성 및 저장 |
| 2026-10-17 | Claude | **컨셉 변경**: 마을 방어 → "냥이 원정대"(세븐나이츠 키우기 스타일). 영웅=플레이어 고양이 5종, 적=투구 경비대. 5인 진형, 자동 전진/웨이브/처치 게이지/보스 도전(제한시간), 적 반격·전멸/부활, 스킬 4종+자동 스킬, 레벨업/영입, x2 배속, HP바, 세로 1080x1920 HUD, 무한 스크롤 지형. `HeroUnit`/`EnemyUnit`/`BuildingSlot` 삭제 → `CombatUnit`, 세이브 키 v2 |
| 2026-10-17 | GPT | 최신 냥이 원정대 씬 빌더 실행, 세로형 전투·무한 스크롤 환경·5인 파티 HUD 구성을 `Main.unity`에 재생성 |
| 2026-10-17 | Claude | 폴리싱: ① 치즈 1마리로 시작(삼색은 영입 100), 웨이브 크기·보스 졸개 수를 파티 인원에 맞춤, 보스 배율 HP 14→8 / 공격 2.2→1.6 (`HeroDatabase.asset`, `IdleBalance.asset`도 같이 수정) ② 유닛별 애니 속도·시작 위치를 무작위로 해서 동기화 해소, Animator 컬링 끔 ③ 카메라가 전투 중인 영웅+적 x범위를 담도록 중심·줌 자동 조정(`BattleCamera`, `BattleController.TryGetCombatBounds`), 조우 거리 9→6. **기존 세이브는 삼색이 이미 영입된 상태라 `IdleRpg > Delete Save Data` 필요, 씬은 재빌드 필요** |
| 2026-10-17 | GPT | 2D 횡스크롤 전환 코드 작성: 정면 스프라이트, XY 진형/Orthographic 카메라/2D 배경·투사체/스프라이트 HUD 초상화 적용. Unity 2022 API 오류(`spriteAlignment`)를 `spritePivot`으로 수정하고, Editor 재로드 후 `Main.unity` 빌드 및 기존 캡처 PNG 16종 생성을 완료 |
| 2026-10-17 | GPT | 첨부 SD 일러스트 스타일을 바탕으로 영웅 5종·적 3종의 4x5 애니메이션 시트 생성 프롬프트 작성. API 키 설정을 확인하고 8종 생성을 시도했으나 계정 잔여 크레딧 없음(`insufficient_quota`)으로 모두 실패; 크레딧 충전 후 `tmp/imagegen/cat-animation-sheets.jsonl`로 재개 |
| 2026-11-27 | Claude | Unity 외부 도구 추가: `Tools/GameFactoryBot/` (Discord 기획 검토·작업 분해 봇, Python). `Assets/` 밖이라 Unity 프로젝트·씬·에셋에는 영향 없음. 사용법은 해당 폴더 README |
