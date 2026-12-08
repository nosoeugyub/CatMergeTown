# 회사에서 이어하기 — 인계 메모 (12-08 집 → 회사)

회사 Claude에게: 집에서 친구 피드백을 반영한 커밋 1개(`ac0abf9b`)가 main에 올라갔다. `git pull`을 받은 뒤 이 파일을 읽고, 그다음 할 일은 `HANDOFF_집에서_이어하기.md`의 "남은 작업"(마을 8 이종머지부터)을 이어서 하면 된다.

## 상태

- main = `ac0abf9b` (fast-forward). EditMode 테스트 **1026개 모두 통과**.
- 코드 이름(클래스·필드·CSV)은 그대로다. 화면 문구만 "증강" → **"행운 카드"**로 바뀌었다. 새 문구를 쓸 때도 "행운 카드"로 맞춘다.

## 12-08 집에서 한 일 (`ac0abf9b`, 친구 피드백 1~3차)

### 1차 — 조작감·입력

| 내용 | 위치 |
|---|---|
| 로비 카메라 이동 3초 → **1초**, 감속(EaseOut). 이동 중 입력 막고 UI 옆으로 숨김 | `GameConfig.lobbyCameraSec`, `LobbyRules.EaseOut`, `LobbyQuestLayer.ApplyCameraHide` |
| 카메라 이동 중 탭해도 건너뛰지 않음 (입력만 흡수) | `LobbyScreenView` 스킵 오버레이 |
| 지도 드래그 관성 (손 떼면 미끄러짐) | `LobbyScreenView.StartInertia/TickInertia`, `MapDrag` |
| 머지 못 할 때 밀 아이콘 어둡게 | `LobbyQuestLayer.ApplyInputLock/RefreshMergeIcon` |
| 행운 카드 획득 연출 1초 → **2.5초**, 0.6초 뒤 탭하면 닫힘 | `GameConfig.augmentAcquireSec`, `AugmentSelectionView.TapAcquire` |
| 행운 카드 화면 자체 Canvas (sortingOrder 60) | `AugmentSelectionView` |
| 미션 칩을 보드 아래 → 위쪽 장면 영역 왼쪽 위로 | `LevelExtrasView` (`BoardScreenRegion.Restore`) |
| 인벤토리: 버튼으로 접기/펼치기. 조각을 집어도 자동으로 안 열림. 인벤토리 **버튼 위에 놓으면 넣기** | `VillageInventoryPanel.Toggle/HandleBoardDrop` |
| 지도에서 특수 수리 → 바로 행운 카드 | `LobbyQuestLayer.AfterRestore` → `CatchUpSpecialRepairs` |

### 2차 — 일관성

| 내용 | 위치 |
|---|---|
| 대화창 모양 통일 (떠 있는 박스, 이름표 탭, 넓은 글 영역, ▼). 오프닝·튜토리얼·섬 튜토리얼·NPC 대화 전부 | `CmtText.DialogueBoxSpec` (새 클래스) |
| 오프닝 화자 이름도 이름표 탭으로 | `OpeningView.SpeakerPlateName` |
| 지도 화면에도 보드 상단 HUD(에너지·골드) 그대로 보임 (sortingOrder 55). 로비 자체 골드바는 숨김 | `LobbyQuestLayer.SyncBoardHud` |
| 광고 팝업 자체 Canvas (sortingOrder 70) | `AdPopupController.PopupSortingOrder` |
| 코인·에너지 아이콘을 HUD 바 그림 왼쪽에서 잘라 어디서나 같게 | `TopHudView.RegisterHudArt/CoinSprite/EnergySprite` |
| 수리 버튼 "고쳐 주기" + 코인 아이콘 + "×20" | `QuestStoryView.CostLabel` |

### 3차 — 연출·안내

| 내용 | 위치 |
|---|---|
| 제목 "행운 카드 고르기". 리롤 버튼·공구상자 문구 화면에서 뺌 (LockNote 항상 숨김) | `AugmentSelectionView` |
| 튜토리얼 첫 카드는 0번만 고르게 (나머지 흐리게, ▼ 손가락, 리롤 숨김) | `AugmentSelectionView.SetForcedPick`, `TutorialGuideView.IsTutorialAugment` |
| 튜토리얼 문구: "행운 카드 하나를 골라 보세요! 고른 카드는 계속 가지고 다녀요." / V02 "행운 카드는 3칸까지…" | `TutorialScript.cs` + `Data/TutorialScript.asset` |
| 주문 완료 시 캐릭터 위에서 "+코인/+에너지" 떠오름 | `UI/FloatingReward.cs` (새 파일), `OrderPanelView` |
| 마을 완료 팝업: 회전 빛줄기, 리본 제목, 팝 + 반짝이 + 진동 | `VillageCompleteScreenView.PlayCelebrate`, `UiFx.RaysSprite` |
| 지도 캐릭터 3배 | `LobbyLayout.residentDisplayScale` = 3 (에셋 standeeHeight는 그대로 — 바꾸면 VillageArt 테스트 깨짐) |
| 지도 왼쪽 아래 **"목표로"** 버튼 → 다음 할 일 위치로 0.6초 활공 | `LobbyQuestLayer.GoToGoal`, `LobbyScreenView.GlideCamera` |
| 타이틀 배경 연출 (천천히 확대, 구름 3개, 도는 해, 빛가루) | `Lobby/TitleAmbience.cs` (새 파일) |

### Canvas sortingOrder 정리 (새 UI 넣을 때 참고)

보드 0 · 로비 50 · 지도 위 HUD 55 · 행운 카드/마을 완료 60 · 광고 팝업 70 · 설정 80 · 첫 수리 안내 85 · 가짜 광고 90 · 오프닝 95 · 타이틀 100

### 테스트에서 바뀐 것

- `ImageSettingsTests.SolidFillExceptions`에 행운 카드 획득 연출(AcquireFx) 추가 — 스프라이트 없는 Image를 새로 만들면 여기 등록해야 한다.
- 행운 카드 설명 글은 **굵게 하면 TextOverflow 테스트가 깨진다** (21종 카드 중 일부 넘침). 색만 진하게 했다.

## 못 한 것 (아트·확인 필요)

- 타이틀 로고·배·캐릭터를 따로 움직이기, 캐릭터 3종 랜덤 배치 → **레이어 분리된 그림**이 있어야 한다.
- 글꼴 교체 → 새 폰트 에셋 필요. 지금은 크기·색으로만 다듬었다.
- 친구 피드백 "글자 적힌 창의 영역도 막 눌러지고" → 어느 창인지 불분명해서 손대지 않았다. 사용자에게 물어볼 것.
- 실기기/FullPlay 캡처로 눈 확인은 아직 안 했다 (테스트만 통과). 첫 플레이에서 지도 HUD·목표로 버튼·인벤토리 버튼 위치를 한번 봐 줄 것.

## 다음 할 일

`HANDOFF_집에서_이어하기.md` "남은 작업" 그대로 — **마을 8 이종머지** (규칙 세부는 사용자에게 먼저 확인) → 마을 9 → 마을 10.
