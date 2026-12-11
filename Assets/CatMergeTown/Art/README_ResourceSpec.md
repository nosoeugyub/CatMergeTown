# CatMergeTown UI·프리팹 리소스 규격표 (T-069)

아트를 내보낼 때와 Unity로 가져올 때 이 표 하나만 보고 맞춘다. 0.2V 기준 문서다.

> **파일 이름은 바꾸지 않는다** (성엽님 결정 11-29). 데이터 테이블 경로와 씬 조립 코드가 지금 이름을 참조하고 있기 때문이다.
> 규격은 이름이 아니라 **크기·PPU·Border·피벗·임포트 설정**으로 맞춘다. §6 이름 규칙은 **새로 만드는 파일**에만 적용한다.

---

## 1. 기준 해상도와 Canvas

| 항목 | 값 |
|---|---|
| 기준 해상도 (CanvasScaler.referenceResolution) | **1080 x 1920** (세로) |
| Screen Match Mode | Match Width Or Height |
| Match | **0** (가로 기준). 세로가 긴 기기에서는 위아래만 늘어난다. |
| Reference Pixels Per Unit | **100** |
| 지원 비율 | 16:9 (1080x1920) ~ 20:9 (1080x2400) |
| 세이프에어리어 | SafeAreaFitter(T-047) 안에 버튼과 글자를 둔다. 배경만 화면 끝까지 깐다. |
| 머지 보드 | 7 x 7. 칸 한 변은 약 **140** 캔버스 단위 (가로 1080 − 좌우 여백 50씩 ÷ 7) |

`ScreenLayoutConfig`(T-047)에 같은 값이 들어 있다. 값을 바꾸면 이 표도 같이 고친다.

## 2. PPU · 임포트 설정 (폴더별)

모든 이미지는 `Scripts/Editor/SpriteImportPolicy.cs`의 `Rules` 표대로 자동 적용된다 (임포트할 때 `ArtImportRules.cs`가 부름). 이 표와 그 코드는 같아야 한다 (`SpriteImportSpecTests`가 확인).
이미 들어온 파일은 메뉴 **CatMergeTown/Setup/Apply Sprite Import Settings**로 일괄 적용한다 (에디터를 열 때도 한 번 자동 적용). 맞는 파일은 건드리지 않아 여러 번 실행해도 `.meta`가 더 바뀌지 않는다. Border는 건드리지 않는다.

| 폴더 | 원본 배율 | PPU | Mesh Type | Filter | Mipmap | 압축 | 최대 크기 |
|---|---|---|---|---|---|---|---|
| `Art/UI` | @2x (화면 크기의 2배로 그림) | **200** | **Full Rect** | Bilinear | 끔 | High Quality | 2048 |
| `Art/Items` · `Art/Augments` | 512 정사각 | **100** | Tight | Bilinear | **켬** | High | 2048 |
| `Art/Characters` | 512 정사각 | 100 | Tight | Bilinear | **켬** | High | 2048 |
| `Art/Effects` | 256 정사각 | 100 | Tight | Bilinear | 끔 | High | 2048 |
| `Art/Effects/fx_water_flow.png` (바다 물결 타일, 12-11) | 512 정사각, 이음새 없음 | 100 | **Full Rect** | Bilinear | 끔 | High | 2048 · Wrap **Repeat** (UV 를 흘려 반복) |
| `Art/Backgrounds` (보드 배경, T-068) | 1080 x 2400 | **100** | Tight (불투명이라 사각형) | Bilinear | 끔 | 기본 | 2048 → **4096**(긴 변 2400이라 2048이면 줄어듦) |
| `Art/Restore` · `Art/Lobby` · `Art/Opening` | 1024 정사각 | 200 | Tight | Bilinear | 끔 | 기본 | 2048 |
| `Art/Lobby/lobby_world.jpg` (섬 지도) | 8192 정사각 | 200 | Tight | Bilinear | 끔 | 기본 | **8192**(화면 너비 약 10배로 확대해 보므로 줄이면 깨짐) |
| `Art/Loading` (시작 화면) | 1080 x 2400 | 100 | Tight | Bilinear | 끔 | 기본 | **4096** |

화질 (12-02): 화면에서 원본의 1/3~1/5 로 작게 그리는 그림(아이템·증강·캐릭터·`Art/Restore`)은 **밉맵을 켠다** (Kaiser, bias -0.6). 끄면 테두리가 지글거린다.
압축은 섬 지도(`lobby_world.jpg`, 용량 때문에 기본)만 빼고 모두 High Quality. 왼쪽에 아이콘이 있는 HUD 막대는 `SliceFitHeight` 를 붙인다.

공통 설정: Texture Type Sprite (2D and UI), Sprite Mode Single, Alpha Is Transparency 켬, 피벗 Center (0.5, 0.5), Wrap Clamp.

> 왜 UI만 PPU 200인가: 1440px 기기에서도 선명하도록 틀을 2배로 그렸다. PPU 200이면 원본 2px가 캔버스 1단위가 되어, 9-slice 모서리가 기준 해상도에서 원래 의도한 크기로 나온다.

## 3. 종류별 원본 크기 · 9-slice Border · Image 설정

Border는 Unity Sprite Editor 순서(L, B, R, T)이고 단위는 **원본 px**다. 화면에서는 PPU 200 때문에 절반 크기로 보인다.

| 종류 | 파일 (기존 이름) | 원본 크기 (px) | Border L, B, R, T | Image Type | 비고 |
|---|---|---|---|---|---|
| 버튼 | `ui_btn_primary` · `ui_btn_secondary` · `ui_btn_disabled` | 256 x 128 | **56, 56, 56, 48** | **Sliced** | 글자칸을 그림에 넣지 않는다(글자는 TMP). 아래 두께 16px는 B 안에 있다. 최소 화면 높이 64 |
| 닫기 버튼 | `ui_btn_close` | 128 x 128 | 0 | Simple + **Preserve Aspect** | 원형 단독 아이콘. 화면 크기 64~80 |
| 패널 | `ui_panel` | 256 x 256 | **64, 64, 64, 64** | **Sliced** | 대화 상자·튜토리얼 상자·증강 화면 바탕 |
| 팝업 | `ui_popup` | 256 x 256 | **64, 64, 64, 96** | **Sliced** | 위쪽 분홍 머리띠는 T(96) 안에 있다. 가로로만 늘어난다 |
| 카드(주문) | `ui_order_card` | 256 x 192 | **56, 56, 56, 56** | **Sliced** | 안의 칸·버튼은 그림에 넣지 않는다(코드가 ui_slot·버튼을 얹음) |
| 슬롯 | `ui_slot` | 160 x 160 | **48, 48, 48, 48** | **Sliced** | 주문 재료 칸·증강 슬롯 |
| HUD 바 | `ui_hud_gold` · `ui_hud_energy` · `ui_hud_restore` | 320 x 96 | **104, 40, 48, 40** | **Sliced** | 왼쪽 원형 아이콘은 L(104) 안에 있다. 채움 막대는 그림에 넣지 않는다(값은 글자) |
| 배지 | `ui_badge_timer` | 128 x 128 | 0 | Simple + **Preserve Aspect** | |
| 보드 칸 배지 (12-11) | `ui_badge_lock` · `ui_badge_hammer` · `ui_badge_puzzle` | 256 x 256 | 0 | Simple + **Preserve Aspect** | 코드가 Addressables 라벨 badge 로 불러옴, 없으면 코드 그림 |
| 복구 말풍선 (12-11) | `ui_bubble_task` | 192 x 160 | **48, 48, 48, 48** | **Sliced** | 꼬리 없는 몸통. 꼬리는 `ui_bubble_task_tail` (64 x 48, Simple) 을 따로 붙인다 |
| 편지지 (12-11) | `ui_letter` | 256 x 256 | **64, 64, 64, 64** | **Sliced** | 빈 종이 (글자는 TMP). 도장은 `ui_letter_seal` (96 x 96, Simple) 따로 |
| 증강 카드 틀 | `card_효율` · `card_속도` · `card_수익` | 336 x 480 (7:10) | 0 | Simple + **Preserve Aspect** | 고리 장식이 가운데에 있어 9-slice를 쓰지 않는다. 비율 고정 |
| 아이템·생산기 아이콘 | `item_*` · `gen_*` | 512 x 512 | 0 | Simple + **Preserve Aspect** | §4 |
| 증강 아이콘 | `aug_*` | 512 x 512 | 0 | Simple + **Preserve Aspect** | §4 |
| 보드 배경 | `bg_board_village01` · `bg_board_village02` (새 파일) | 1080 x 2400 | 0 | Simple, 화면 꽉 채움(Envelope) | §5 |

**9-slice 그리기 규칙** (새 틀을 만들 때)
- 모서리 장식, 둥근 모서리, 그림자, 하이라이트는 모두 Border 안에 넣는다.
- Border 사이의 가운데 줄(가로·세로)은 **단색이거나 늘어나는 방향과 나란한 띠**만 둔다. 무늬나 글자칸은 넣지 않는다.
- 바깥 투명 여백은 **2px 이하**로 한다. 여백이 크면 Image 크기보다 틀이 작게 보인다. 0.1V 틀의 512 캔버스 문제가 이것이었다.
- 외곽선 6px(원본) = 화면 3단위.

## 4. 아이콘 크기와 패딩

| 항목 | 값 |
|---|---|
| 캔버스 | **512 x 512** 정사각, 투명 배경 |
| 그림 크기 | 긴 변 **416px**. 사방 패딩 **48px** (9.4%) |
| 정렬 | 가운데 (가로·세로) |
| 그림자 | 그림 안에 넣지 않는다 (필요하면 UI에서 따로) |
| 외곽선 | 원본 기준 6~8px, 색 `#a2867c` |
| 화면 크기 단계 | 보드 칸 **128**(칸 140 − 안쪽 여백) · 주문 재료 **72** · 증강 카드 **160** · 인벤토리 **96** |

같은 패딩이면 보드 칸 안에서 아이콘 크기가 들쭉날쭉하지 않다. 긴 변 기준이라 납작한 그림(판자 등)은 세로가 작게 보이는데, 이건 의도한 것이다.

## 5. 배경

| 항목 | 값 |
|---|---|
| 크기 | **1080 x 2400** (20:9 기준) |
| 안전 영역 | 가운데 **1080 x 1920**. 주요 그림은 여기 안에 둔다. 위아래 240px씩은 20:9에서만 보인다 |
| 보드 자리 | 화면 가운데 약 **1000 x 1000** (7x7 보드). 낮은 채도·낮은 대비로 비워 둔다 |
| 마을별 | 마을마다 1장 (`bg_board_village01` 빵집 항구, `bg_board_village02` 과수원 언덕) |
| 화면 맞춤 | AspectRatioFitter Envelope Parent. 남는 부분은 잘린다 |
| 오프닝 컷 | **1080 x 1920** 세로 전체 화면. 오른쪽 위 약 20%x8%(SKIP 자리)와 아래 22%(자막 자리)에는 중요한 그림을 두지 않는다 |

## 6. 파일 이름 규칙 (새 파일만)

기존 파일은 지금 이름을 그대로 쓴다. 새로 만드는 파일만 아래를 따른다. 소문자 영문, 숫자, `_`를 쓰고, 한글 설명은 끝에 붙여도 된다.

| 접두사 | 종류 | Image Type |
|---|---|---|
| `ui_btn_` | 버튼 (9-slice) | Sliced |
| `ui_panel` · `ui_popup` · `ui_slot` · `ui_*_card` | 틀 (9-slice) | Sliced |
| `ui_hud_` | HUD 바 (9-slice) | Sliced |
| `ui_badge_` · `ui_icon_` | UI 단독 아이콘 | Simple + Preserve |
| `item_` · `gen_` · `aug_` | 게임 아이콘 | Simple + Preserve |
| `card_` | 비율 고정 카드 틀 | Simple + Preserve |
| `bg_` | 배경 | Simple |
| `fx_` | 이펙트 | Simple |

> 이름 접두사로 종류를 판단하지 않는다(T-072). 검사는 §3 표의 파일 목록과 Border 유무로 한다.

## 7. 기존 파일 분류 (0.1V 상태 → 0.2V 조치)

조사일 2026-11-29. 0.1V에서는 모든 파일이 PPU 100, Tight, Border 0이었다.

### Art/UI — 12개 모두 **다시 내보내기** (T-070에서 완료)
| 파일 | 0.1V 문제 | 조치 |
|---|---|---|
| ui_btn_primary / secondary / disabled | 512 캔버스 안에 494x190 그림, 여백 큼. 흰 글자칸이 그림에 박혀 있음 | 256x128로 다시 그림, 글자칸 제거, Border 56/56/56/48 |
| ui_panel | 512 캔버스, 좌우 여백 50px | 256x256, Border 64 |
| ui_popup | 512 캔버스, 머리띠가 가운데 장식이라 늘이면 찌그러짐 | 256x256, 머리띠를 가로 띠로, Border T96 |
| ui_order_card | 칸·원·버튼이 그림에 박혀 있음 | 256x192 빈 카드, Border 56 |
| ui_slot | 512 캔버스, Border 없음 | 160x160, Border 48 |
| ui_hud_gold / energy / restore | 채움 막대(고정 %)가 그림에 박혀 있음 | 320x96, 아이콘은 그대로 잘라 씀, 빈 트랙, Border L104 |
| ui_btn_close / ui_badge_timer | 여백 큼 | 128x128, Simple |

### Art/Items — 36개 모두 **다시 내보내기** (T-071에서 완료)
512 캔버스는 맞았지만 그림 긴 변이 313~420px로 제각각이었다(예: `item_D7_텐트` 313, `item_A3_반죽` 334, `gen_B_공구상자` 420). 모두 긴 변 416px, 가운데 정렬로 맞췄다.

### Art/Augments — 12개
| 파일 | 조치 |
|---|---|
| aug_* 9개 | **다시 내보내기** (T-071 완료). 긴 변 416px |
| card_효율 / 속도 / 수익 | **다시 내보내기** (T-071 완료). 바깥 여백을 자르고 336x480 |

### 그 밖의 폴더 (이번 버전은 건드리지 않음)
| 폴더 | 분류 |
|---|---|
| Characters (22) | 맞음. 512 정사각, 대사창에서 Preserve Aspect로 쓴다 |
| Effects (7) | 맞음 |
| Restore · Lobby | 맞음 (PPU 200) |
| Opening | **다시 그림** (T-080, 안 A): opening_1·2·3을 세로 **1080x1920**으로 다시 그렸다(이름 그대로). 새 컷 `opening_0_storm_night`(T-078)과 `opening_2b_moka_arrive`(T-079)를 추가했다. PPU 200 |

## 8. 다시 만들기 (도구)

- `Tools/ArtSpec/make_ui_frames.py <Art 폴더>`: UI 틀 12개를 §3 크기로 다시 그린다.
- `Tools/ArtSpec/make_icons.py <Art 폴더>`: 아이콘과 카드 틀을 §4 규격으로 맞춘다. 여러 번 돌려도 같은 결과가 나온다.
- Border 값은 각 `.png.meta`의 `spriteBorder`(x=L, y=B, z=R, w=T)에 들어 있다.
- 임포트 설정 일괄 적용: Unity 메뉴 `CatMergeTown/Setup/Apply Sprite Import Settings` (T-072).
- 규격 검사: EditMode 테스트 `SpriteImportSpecTests` (Sprite 타입·폴더별 PPU, 9-slice 틀의 Border·Full Rect, 아이콘 정사각, 도구 두 번 실행 시 .meta 불변).

## 9. 글자 크기 (성엽님 결정 11-30)

- **모든 글자는 TMP 자동 크기(Auto Size) 18 ~ 32** (기준 해상도 1080×1920 캔버스 단위).
  - 최소 18: `TextFitConfig.readableMinSize` — 칸이 좁아 줄어들어도 이보다 작아지지 않는다.
  - 최대 32: `TextFitConfig.standardMaxSize` — 코드에서 더 크게 정해도 `CmtText.Add`·`CmtText.SetAutoSize` 가 32 로 자른다.
- 칸별 규칙(`TextFitConfig.DefaultRules`)도 이 범위 안에서만 정한다.
- 대사 창(`NpcDialogueView`)은 18~32, 글자 칸을 넉넉히 둬 보통 32 로 보인다.

## 10. 캐릭터 초상 (T-094)

- 캐릭터 스프라이트: 512×512, 발끝 y=487, 키 454 (`Art/Characters/<id>_<표정>.png`).
- 대사 창·인트로는 그림 560×560 을 두고 위 300 만 보인다 (허리 아래는 상자 윗변에서 잘림). 값: `HalfBodyPortrait.Size`·`Visible`.
- 주문 손님은 같은 잘림 비율로 **0.7배**(392×392, 위 210)이고 아이템 판 윗변에 선다 (12-02 성엽님: 주문이 너무 커서 HUD 에 잘림). 값: `OrderPanelView.PortraitScale`·`PlateTop`.
- T-093: 반신 규칙은 `UI/HalfBodyPortrait` 하나로 모았다 (Size 560 · Visible 300 · VisibleRatio). 주문 카드·대사 창·**인트로 캐릭터**가 같이 쓴다.
  인트로는 캐릭터마다 자르기 영역(RectMask2D, 아래 끝 = 대사 상자 위 끝 `CharacterMotionSettings.areaMin.y`) 안에 그림을 허리 pivot 으로 둔다 → 발끝이 보이지 않는다.
