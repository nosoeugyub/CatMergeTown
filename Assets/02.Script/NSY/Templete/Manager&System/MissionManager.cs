using ALBUSDEV;
using DB;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Utill_Eum;

public class MissionManager : Singleton<MissionManager>
{
    public GameObject MainMissionSceneUI;

    // 현재 진행 중인 그룹 및 활성 미션 ID (항상 1부터 시작)
    private int _currentMissionGroupID = 1;
    private int _activeMissionElementID = 1; // 현재 '활성' 상태인 미션 ID

    // 💡 [수정] 현재 그룹 내 모든 미션의 진행도 저장 (Key: missionElementId, Value: currentProgress)
    private Dictionary<int, int> _missionProgress = new Dictionary<int, int>();

    private bool _areAllMissionsComplete = false;
    private bool _isManagerInitialized = false;

    public bool IsInitialized => _isManagerInitialized;
    public bool AreAllMissionsComplete => _areAllMissionsComplete;
    public int CurrentMissionGroupID => _currentMissionGroupID;

    /// <summary>
    /// 현재 활성(Active) 상태인 미션의 데이터를 반환합니다. (UI 버튼 표시용)
    /// </summary>
    public Mission CurrentActiveMissionData => GetMissionData(_currentMissionGroupID, _activeMissionElementID);

    /// <summary>
    /// 현재 활성(Active) 상태인 미션의 진행도를 반환합니다. (UI 버튼 표시용)
    /// </summary>
    public int CurrentActiveMissionProgress => _missionProgress.TryGetValue(_activeMissionElementID, out int progress) ? progress : 0;


    /// <summary>
    /// 현재 활성(Active) 상태인 미션의 데이터와 진행도를 묶어 ActiveMission 객체로 반환합니다.
    /// (UI에서 사용하기 위함)
    /// </summary>
    public ActiveMission CurrentActiveMission
    {
        get
        {
            // 1. 기존 프로퍼티를 사용해 현재 활성 미션의 원본 데이터를 가져옵니다.
            Mission missionData = CurrentActiveMissionData;

            if (missionData == null)
            {
                return null; // 활성 미션이 없으면 (전부 완료했거나 로딩 전) null 반환
            }

            // 2. 기존 프로퍼티를 사용해 현재 진행도를 가져옵니다.
            int progress = CurrentActiveMissionProgress;

            // 3. 이 두 정보를 ActiveMission 객체로 포장합니다.
            ActiveMission activeMission = new ActiveMission(missionData);
            activeMission.SetProgress(progress); // (이전에 수정한 SetProgress 함수 사용)

            // 4. 포장된 객체를 반환합니다.
            return activeMission;
        }
    }

    /// <summary>
    /// 현재 플레이 중인 미션 그룹 데이터를 반환합니다.
    /// </summary>
    public MissionGroup GetCurrentMissionGroup()
    {
        if (GameInfo.missionDatas.TryGetValue(_currentMissionGroupID, out MissionGroup group)) return group;
        return null;
    }
    /// <summary>
    /// 특정 미션 ID의 현재 진행도를 반환합니다. (MissionListUI 슬롯용)
    /// </summary>
    public int GetMissionProgress(int missionElementID)
    {
        _missionProgress.TryGetValue(missionElementID, out int progress);
        return progress;
    }

    // --- 초기화 로직 ---

    private void Awake()
    {
        InitializeManager();

        if (_currentMissionGroupID >=  31)
        {
            MainMissionSceneUI.gameObject.SetActive(false);
        }
        else
        {
            if (DataManager.User.TutorialCount < 8)
            {
                MainMissionSceneUI.gameObject.SetActive(false);
            }
            else
            {
                MainMissionSceneUI.gameObject.SetActive(true);
            }
        }
    }


    private void InitializeManager()
    {
        if (_isManagerInitialized) return;
        _isManagerInitialized = true;

        Debug.Log("[MissionManager] 미션 시스템 초기화 (그룹 내 모든 미션 추적).");
        _currentMissionGroupID = DataManager.StageMission.CurrentMissionGroupID;
        _activeMissionElementID = DataManager.StageMission.ActiveMissionElementID;

        // Mission_Dic 복사
        if (DataManager.StageMission.Mission_Dic != null)
            _missionProgress = new Dictionary<int, int>(DataManager.StageMission.Mission_Dic);
        else
            _missionProgress = new Dictionary<int, int>();

        SetActiveMissionAndBroadcast(); // 첫 활성 미션 설정 및 UI 방송
    }

    private void SyncMissionProgressToStageMission()
    {
        // Dictionary 직접 대입
        DataManager.StageMission.Mission_Dic = new Dictionary<int, int>(_missionProgress);

        // 현재 그룹/활성 미션도 저장
        DataManager.StageMission.CurrentMissionGroupID = _currentMissionGroupID;
        DataManager.StageMission.ActiveMissionElementID = _activeMissionElementID;

        // NotifyChanged() 호출은 StageMission에서 자동
    }


    //public void Update()
    //{
    //    // 스페이스바를 누르면(테스트용)
    //    if (Input.GetKeyDown(KeyCode.Space))
    //    {
    //        Debug.LogWarning("[DEBUG] 스페이스바 입력: 다음 미션 그룹으로 강제 이동을 시도합니다.");

    //        // 기존의 그룹 보상 청구 및 다음 그룹 이동 함수를 호출합니다.
    //        // 이 때 버튼 위치(Transform)가 없으므로 null을 전달합니다.
    //        ClaimGroupRewardAndAdvance(null , null);
    //    }
    //}


    // --- 이벤트 구독/해제 (단순화) ---

    private void OnEnable()
    {
        if (_isManagerInitialized)
        {
            SubscribeEvents();
        }
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void SubscribeEvents()
    {
        // 하나의 이벤트만 구독
        GameEventManager.OnActionReported += HandleActionReported;
    }

    private void UnsubscribeEvents()
    {
        // 하나의 이벤트만 구독 해제
        GameEventManager.OnActionReported -= HandleActionReported;
    }

    // --- 콜백 처리 핸들러 (단순화) ---

    private void HandleActionReported(MissionClearConditionType actionType, missionClearCondition_Target targetType, int value)
    {
        MissionGroup currentGroup = GetCurrentMissionGroup();
        if (currentGroup == null || currentGroup.missions == null) return;

        bool updated = false; // 진행도 변경 여부 플래그

        // 현재 그룹의 *모든* 미션을 순회
        foreach (var mission in currentGroup.missions)
        {
            if (mission == null || mission.clearCondition == null) continue;

            // 저장된 현재 진행도 가져오기 (없으면 0)
            _missionProgress.TryGetValue(mission.id, out int currentProgress);

            // 이미 완료된 미션은 건너뛰기
            if (currentProgress == -1) continue;

            // 보고된 액션이 이 미션의 조건과 일치하는지 확인
            if (mission.clearCondition.Type == actionType &&
                mission.clearCondition.TargetType == targetType)
            {
                // 진행도 업데이트
                if (IsValueBasedMission(actionType))
                {
                    currentProgress = value; // 값 덮어쓰기
                }
                else
                {
                    currentProgress += value; // 횟수 누적
                }
                currentProgress = Mathf.Min(currentProgress, mission.clearCondition.RequiredCount); // 상한

                // 딕셔너리에 진행도 저장 및 플래그 설정
                _missionProgress[mission.id] = currentProgress;
                SyncMissionProgressToStageMission();

                updated = true;

                Debug.Log($"[Mission] 진행도 업데이트: {mission.missionName[0]} ({currentProgress} / {mission.clearCondition.RequiredCount})");

                // (선택적) 여기서 바로 UI 업데이트 방송? (잦은 호출 가능성)
                // if (mission.id == _activeMissionElementID) BroadcastActiveMissionUpdate();
            }
            MissionTriggerOpen(mission);
        }

        // 루프 종료 후, 진행도 변경이 있었다면 현재 활성 미션 상태 방송 (UI 갱신 유도)
        if (updated)
        {
            BroadcastActiveMissionUpdate(); // 현재 활성 미션의 (변경되었을 수도 있는) 상태를 방송
            // SaveCurrentGroupProgress(); // 변경 사항 저장
        }
    }

    private void MissionTriggerOpen(Mission mission)
    {
        var target = mission.clearCondition.TargetType;
        var condition = mission.clearCondition.Type;

        MissionTriggerSystem triggerSystem = TriggerManager.Instance.GetTriggerSystem(target, condition);
        if (triggerSystem == null)
        {
            // 검색된 트리거 없음.
            return;
        }
        triggerSystem.ActiavteTrigger();
    }

    // --- 미션 상태 관리 ---

    /// <summary>
    /// 현재 활성 미션 ID(_activeMissionElementID)에 해당하는 미션 데이터를 설정하고 UI 방송
    /// </summary>
    private void SetActiveMissionAndBroadcast()
    {
        if (!_isManagerInitialized) return;

        Mission missionData = GetMissionData(_currentMissionGroupID, _activeMissionElementID);

        if (missionData == null)
        {
            // 다음 활성 미션 없음 (그룹 완료 후 새 그룹 못 찾음 등)
            CheckForAllMissionsCompletion(); // 전체 완료 상태 확인 및 방송
            return;
        }

        // ActiveMission 객체를 임시로 만들어 방송 (UI 갱신용)
        _missionProgress.TryGetValue(_activeMissionElementID, out int currentProgress);
        ActiveMission tempActive = new ActiveMission(missionData);
        tempActive.SetProgress(currentProgress); // 진행도 설정 함수 필요

        _areAllMissionsComplete = false; // 활성 미션이 있으므로 전체 완료 아님
        GameEventManager.BroadcastMissionStarted(tempActive); // UI 업데이트 방송
        Debug.Log($"[Mission] 현재 활성 미션 설정됨: {missionData.missionName[0]} (ID: {_activeMissionElementID})");

        MissionTriggerOpen(tempActive.missionData);
    }

    /// <summary>
    /// 외부(MissionSlotUI)에서 호출. 현재 활성 미션 보상 지급 후 다음 활성 미션으로 진행.
    /// </summary>
    public void AdvanceToNextMission(Transform buttonTransform , Transform parentpos)
    {
        Mission currentMissionData = GetMissionData(_currentMissionGroupID, _activeMissionElementID);
        if (currentMissionData == null) return;

        _missionProgress.TryGetValue(_activeMissionElementID, out int currentProgress);

        // 1.완료 (미청구) 상태인지 확인
        if (currentProgress < currentMissionData.clearCondition.RequiredCount)
        {
            Debug.LogWarning("[Mission] AdvanceToNextMission: 현재 활성 미션이 완료되지 않았습니다.");
            return;
        }

        // 2.  보상 지급 및 '청구됨' 처리
        if (currentProgress >= currentMissionData.clearCondition.RequiredCount)
        {
            foreach (var reward in currentMissionData.reward)
                GiveReward(reward, buttonTransform , parentpos);

            _missionProgress[_activeMissionElementID] = -1; // '청구됨'
            SyncMissionProgressToStageMission();
        }
        // (else: currentProgress > required 이면 이미 청구됨. 보상 없이 다음 미션으로 스킵)

        // 3. 그룹 내에서 다음 *미청구* 미션 ID 찾기
        int nextActiveID = FindNextUncompletedMissionID(_currentMissionGroupID, _activeMissionElementID);

        if (nextActiveID == -1) // 그룹 내 모든 미션 완료
        {
           
        }
        else // 그룹 내 다음 미완료 미션 존재
        {
            _activeMissionElementID = nextActiveID;
        }

        // 4. 새 활성 미션 설정 및 방송
        SetActiveMissionAndBroadcast();
    }

    // --- 헬퍼 함수 ---

    private Mission GetMissionData(int groupID, int elementID)
    {
        if (GameInfo.missionDatas.TryGetValue(groupID, out MissionGroup group))
        {
            // CSV의 missionElementId(m.id)가 elementID와 일치하는 미션을 찾음
            return group.missions.Find(m => m.id == elementID);
        }
        return null;
    }

    //미션 클리어 보상지급하는 로직
    /// <summary>
    /// 미션 클리어 보상 지급 (연출 + 실제 데이터 적용)
    /// </summary>
    /// <param name="reward">지급할 보상 데이터</param>
    /// <param name="startEffectTransform">연출이 시작될 UI 위치 (예: 클릭한 버튼)</param>
    public async void GiveReward(MissionClearReward reward, Transform startEffectTransform, Transform parentpos)
    {
        // 1. 보상 타입에 따라 연출 목표(targetTransform)와 파티클(particleType) 결정
        Transform targetTransform = null;
        string particleType = Utill_String.Money; // 기본값

        switch (reward.rewardType)
        {
            case MissionRewardType.Money:
                targetTransform = UIManager.Instance.MoneyIconTransform;
                particleType = Utill_String.Money;
                break;
            case MissionRewardType.Exp:
                targetTransform = UIManager.Instance.ExpIconTransform; // UIManager에 추가 필요
                particleType = Utill_String.Exp; // (Utill_String에 Exp가 있다고 가정)
                break;
            case MissionRewardType.Item:
                // TODO: 아이템 보상 연출 (예: 가방 아이콘)
                // targetTransform = UIManager.Instance.InventoryIconTransform;
                break;
        }

        // 2. 연출 재생
        if (targetTransform != null && startEffectTransform != null)
        {
            await Utill_Tween.FlyToMoneyIcon( // (함수 이름이 FlyToMoneyIcon이지만 범용적으로 쓴다고 가정)
                15,                // 날아갈 갯수 (int로 변경 권장)
                parentpos, //해당 버튼의 부모 오브젝트
                startEffectTransform,       // ◀◀ 하드코딩된 _GroupMissionRewardBtn 대신 매개변수 사용
                targetTransform,            // ◀◀ 보상 종류에 맞는 아이콘 위치
                particleType  ,
               onComplete: () =>
                {
                    if (targetTransform != null)
                    {
                        targetTransform.localScale = Vector3.one;
                    }
                }// ◀◀ 보상 종류에 맞는 파티클 타입
            );
            
        }

        // 3. 실제 보상 데이터 지급 (연출이 끝난 후)
        switch (reward.rewardType)
        {
            case MissionRewardType.Money:
                // ◀◀ CurrencyManager로 실제 돈 추가
                CurrencyManager.Instance.AddCurrency(CurrencyType.Money, reward.rewardAmount);
                Debug.Log($"[Mission] 보상: Money {reward.rewardAmount}");
                break;
            case MissionRewardType.Exp:
                // ◀◀ InfoData로 실제 경험치 추가
                InfoData.AddExp((int)reward.rewardAmount.Value);
                Debug.Log($"[Mission] 보상: Exp {reward.rewardAmount}");
                break;
            case MissionRewardType.Item:
                // InventoryManager.Instance.AddItem(...);
                break;
        }
    }


    /// <summary>
    /// 지정된 그룹 내에서, 주어진 ID 다음으로 나오는 첫 번째 미완료 미션의 ID를 찾습니다.
    /// </summary>
    /// <param name="startAfterID">이 ID 다음부터 검색 시작 (0이면 처음부터)</param>
    /// <returns>다음 미완료 미션 ID, 없으면 -1</returns>
    private int FindNextUncompletedMissionID(int groupID, int startAfterID)
    {
        MissionGroup group = GetMissionData(groupID);
        if (group == null || group.missions == null) return -1;

        var sortedMissions = group.missions.Where(m => m != null).OrderBy(m => m.id).ToList();

        foreach (var mission in sortedMissions)
        {
            if (mission.id > startAfterID)
            {
                _missionProgress.TryGetValue(mission.id, out int progress);

                if (progress != -1 && progress <= mission.clearCondition.RequiredCount)
                {
                    return mission.id; // 첫 미완료/미청구 미션 ID 반환
                }
            }
        }
        return -1; // 그룹 내 미완료/미청구 미션 없음
    }
    /// <summary>
    /// 모든 미션 그룹을 확인하여 전체 완료 상태를 설정하고 방송합니다.
    /// </summary>
    private void CheckForAllMissionsCompletion()
    {
        int lastGroupID = GameInfo.missionDatas.Keys.Max(); // 마지막 그룹 ID 찾기
        int lastMissionID = FindNextUncompletedMissionID(lastGroupID, 0); // 마지막 그룹에 미완료 미션 있는지 확인

        if (_currentMissionGroupID > lastGroupID && lastMissionID == -1)
        {
            Debug.Log("[Mission] 모든 미션 완료됨!");
            _areAllMissionsComplete = true;
            GameEventManager.BroadcastAllMissionsCompleted(); // 전체 완료 방송
        }
        else
        {
            _areAllMissionsComplete = false; // 아직 완료 아님
                                             // 마지막 그룹 로드 시도 또는 오류 처리
            if (_currentMissionGroupID > lastGroupID) _currentMissionGroupID = lastGroupID; // 그룹 ID 보정
            _activeMissionElementID = FindNextUncompletedMissionID(_currentMissionGroupID, 0);
            if (_activeMissionElementID != -1) SetActiveMissionAndBroadcast(); // 찾았으면 활성화
        }
    }

    /// <summary>
    /// 현재 활성 미션(_activeMissionElementID)의 상태를 UI에 방송합니다.
    /// </summary>
    private void BroadcastActiveMissionUpdate()
    {
        Mission missionData = CurrentActiveMissionData;
        if (missionData != null)
        {
            _missionProgress.TryGetValue(_activeMissionElementID, out int currentProgress);
            ActiveMission tempActive = new ActiveMission(missionData);
            tempActive.SetProgress(currentProgress);
            GameEventManager.BroadcastMissionProgressUpdated(tempActive);
        }
        SyncMissionProgressToStageMission();
    }

    // GetMissionData 오버로드 추가 (그룹만 반환)
    private MissionGroup GetMissionData(int groupID)
    {
        GameInfo.missionDatas.TryGetValue(groupID, out MissionGroup group);
        return group;
    }

    /// <summary>
    /// 해당 미션 타입이 '값 달성' 방식(누적이 아닌 덮어쓰기)인지 확인하는 헬퍼 함수
    /// </summary>
    private bool IsValueBasedMission(MissionClearConditionType type)
    {
        // 💡 'Get' 또는 'Reach' 타입의 미션만 true로 설정합니다.
        switch (type)
        {
            // --- 값 덮어쓰기 (Value-Based) ---
            case MissionClearConditionType.GetMoney:
            case MissionClearConditionType.Upgrade:
                // case MissionClearConditionType.ReachLevel: (예시)
                return true;

            // --- 횟수 누적 (Count-Based) ---
            case MissionClearConditionType.Seed:
            case MissionClearConditionType.Harvest:
            case MissionClearConditionType.MakeJuice:
            case MissionClearConditionType.Display:
            case MissionClearConditionType.JuiceSell:
            case MissionClearConditionType.BuildJuiceBlender:
            case MissionClearConditionType.BuildDisplay:
            case MissionClearConditionType.ZoneOpen:
            case MissionClearConditionType.UnLock_2:
            case MissionClearConditionType.UnLock_3:
            case MissionClearConditionType.DeliveryScout:
            case MissionClearConditionType.Watering:
            case MissionClearConditionType.HarvestScout:
            case MissionClearConditionType.DisplayScout:
            default:
                return false; // 횟수 누적
        }
    }

    /// <summary>
    /// '비활성' 미션의 보상을 청구합니다. (활성 미션은 변경되지 않음)
    /// </summary>
    public void ClaimNonActiveReward(int missionElementID ,Transform buttonPos  , Transform parent)
    {
        Mission missionData = GetMissionData(_currentMissionGroupID, missionElementID);
        if (missionData == null) return;

        _missionProgress.TryGetValue(missionElementID, out int currentProgress);

        // 1. '완료됨 (미청구)' 상태인지 확인
        if (currentProgress >= missionData.clearCondition.RequiredCount)
        {
            // 2. 보상 지급
            Debug.Log($"[Mission] 보상 지급 (비활성): {missionData.missionName[0]}");
            foreach (var reward in missionData.reward) GiveReward(reward, buttonPos , parent);

            // 3. '청구됨' 상태로 변경 (required + 1)
            _missionProgress[missionElementID] = -1;

            // 4. UI 갱신 (MissionListUI가 이 신호를 받아 스스로 갱신해야 함)
            BroadcastActiveMissionUpdate();
        }
    }

    /// <summary>
    /// MissionListUI의 그룹 보상 버튼이 호출할 함수.
    /// 그룹 보상을 지급하고, 다음 그룹으로 미션 상태를 이전합니다.
    /// </summary>
    public void ClaimGroupRewardAndAdvance(Transform buttonpos, Transform parentpos, double rewaradcont = -1) // ◀◀ parentpos 파라미터 추가
    {
        Debug.Log($"[Mission] 그룹 {_currentMissionGroupID}의 보상 청구 및 다음 그룹으로 이동.");

        // 1. 현재 그룹 보상 지급
        if (GameInfo.missionDatas.TryGetValue(_currentMissionGroupID, out MissionGroup currentGroup))
        {
            foreach (var groupReward in currentGroup.reward)
            {
                // 🚫 그룹 보상에서 Exp는 무시한다.
                if (groupReward.rewardType == MissionRewardType.Exp)
                {
                    // 그룹 보상(돈, 아이템 등)을 실제로 지급합니다.
                    groupReward.rewardType = MissionRewardType.Money;
                    groupReward.rewardAmount = new LargeNumber(rewaradcont);
                    GiveReward(groupReward, buttonpos, parentpos);
                }
              
            }
        }
        else
        {
            Debug.LogWarning($"[Mission] 그룹 보상을 지급하려 했으나, ID {_currentMissionGroupID}의 그룹 데이터를 찾을 수 없습니다.");
        }

        // 2. 다음 그룹으로 이동
        _currentMissionGroupID++;
        if(_currentMissionGroupID >= 31) //DataManager.StageMission.Mission_Dic.Count)
        {
            //미션끝 버튼 비활성화히고 리턴
            MainMissionSceneUI.gameObject.SetActive(false);
            return;
        }
        _activeMissionElementID = FindNextUncompletedMissionID(_currentMissionGroupID, 0);
        
        CheckForPrecompletedMissions(_currentMissionGroupID);


        DataManager.StageMission.CurrentMissionGroupID = _currentMissionGroupID;
        DataManager.StageMission.ActiveMissionElementID = _activeMissionElementID;

        if (_activeMissionElementID == -1)
        {
            CheckForAllMissionsCompletion();
            return;
        }

        // 3. 다음 그룹의 첫 미션을 새 활성 미션으로 설정하고 UI 갱신
        SetActiveMissionAndBroadcast();
    }

    /// <summary>
    /// 현재 활성 그룹의 그룹 보상 목록을 반환합니다.
    /// (MissionListUI에서 그룹 보상 슬롯을 표시할 때 사용)
    /// </summary>
    public List<MissionClearReward> GetCurrentMissionGroupRewards()
    {
        MissionGroup currentGroup = GetCurrentMissionGroup();

        if (currentGroup != null && currentGroup.reward != null)
        {
            return currentGroup.reward;
        }

        // 그룹이 없거나 보상 리스트가 null이면,
        // NullReferenceException 방지를 위해 비어있는 리스트 반환
        return new List<MissionClearReward>();
    }


    /// <summary>
        /// 새 미션 그룹이 활성화될 때 '달성형(Value-Based)' 미션들의 선행 클리어 여부를 확인합니다.
        /// (예: '블렌더 30레벨' 미션이 열렸는데 이미 30레벨인 경우)
        /// </summary>
        /// <param name="groupID">새롭게 활성화될 그룹 ID</param>
    private void CheckForPrecompletedMissions(int groupID)
    {
        MissionGroup group = GetMissionData(groupID);
        if (group == null || group.missions == null) return;

        Debug.Log($"[Mission] 그룹 {groupID}의 선행 클리어 여부 확인 중...");

        bool progressUpdated = false;

        foreach (var mission in group.missions)
        {
            // 1. 달성형 미션인지 확인
            if (mission != null && IsValueBasedMission(mission.clearCondition.Type))
            {
                // 2. 이미 완료(청구됨) 상태(-1)가 아닌지 확인
                _missionProgress.TryGetValue(mission.id, out int currentProgress);
                if (currentProgress == -1) continue;

                // 3. 플레이어의 '현재' 실제 값 가져오기
                int playerCurrentValue = GetCurrentStatForMission(mission.clearCondition.Type, mission.clearCondition.TargetType);
                int requiredValue = mission.clearCondition.RequiredCount;

                // ⭐️ --- [버그 수정] --- ⭐️

                // 4. "진짜" 값(1 이상)을 가져왔는지 확인합니다.
                // playerCurrentValue가 0 또는 -1("못 찾음")이면,
                // 기존 진행도를 덮어쓰지 않고 그냥 건너뜁니다.
                if (playerCurrentValue <= 0)
                {
                    continue; // 덮어쓰기 방지 (초기화 버그 해결)
                }

                // 5. "진짜" 값을 가져왔고, 이 값이 기존에 저장된 값보다 *클 때만* 갱신합니다.
                if (playerCurrentValue > currentProgress)
                {
                    _missionProgress[mission.id] = playerCurrentValue; // 덮어쓰기 (정상)
                    progressUpdated = true;

                    if (playerCurrentValue >= requiredValue)
                    {
                        Debug.LogWarning($"[Mission] 선행 클리어 발견: {mission.missionName[0]} (플레이어: {playerCurrentValue} / 목표: {requiredValue})");
                    }
                    else
                    {
                        Debug.Log($"[Mission] '달성형' 미션 값 갱신: {mission.missionName[0]} (플레이어: {playerCurrentValue})");
                    }
                }
            }
        }

        // 5. 변경 사항이 있었다면 데이터 저장 및 ⭐️ UI 갱신 방송
        if (progressUpdated)
        {
            SyncMissionProgressToStageMission();
            BroadcastActiveMissionUpdate();
        }
    }

    /// <summary>
    /// '달성형' 미션의 현재 플레이어 상태 값을 반환합니다.
    /// 💡 이 함수는 프로젝트의 데이터 매니저에 맞게 직접 채워야 합니다.
    /// </summary>
    private int GetCurrentStatForMission(MissionClearConditionType type, missionClearCondition_Target targetType)
    {
        int calculatedValue = 0;

        switch (type)
        {
            case MissionClearConditionType.GetMoney:
                calculatedValue = (int)CurrencyManager.Instance.GetCurrencyData(CurrencyType.Money).Amount.Value;
                break;

            case MissionClearConditionType.Upgrade:
                switch (targetType)
                {
                    // ⭐️ --- [수정된 로직] --- ⭐️
                    case missionClearCondition_Target.Strawberry:
                        // 1. CraftManager에서 "딸기 주스 메이커"를 직접 찾습니다.
                        JuiceMaker strawberryMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.StBerryJuiceMaker);
                        // 2. 찾았으면, 레벨을 "직접" 물어봅니다.
                        if (strawberryMaker != null)
                            calculatedValue = strawberryMaker.GetUpgradeLevel(UpgradeItemType.ProductPrice);
                        break; 

                    case missionClearCondition_Target.Apple:
                        JuiceMaker appleMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.AppleJuiceMaker);
                        if (appleMaker != null)
                            calculatedValue = appleMaker.GetUpgradeLevel(UpgradeItemType.ProductPrice);
                        break;

                    case missionClearCondition_Target.Blueberry:
                        JuiceMaker blueberryMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.BlueBerryuiceMaker);
                        if (blueberryMaker != null)
                            calculatedValue = blueberryMaker.GetUpgradeLevel(UpgradeItemType.ProductPrice);
                        break;

                    case missionClearCondition_Target.Lemon:
                        JuiceMaker lemonMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.LemonJuiceMaker);
                        if (lemonMaker != null)
                            calculatedValue = lemonMaker.GetUpgradeLevel(UpgradeItemType.ProductPrice);
                        break;

                    case missionClearCondition_Target.Coconut:
                        JuiceMaker coconutMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.CoconumJucieMaker);
                        if (coconutMaker != null)
                            calculatedValue = coconutMaker.GetUpgradeLevel(UpgradeItemType.ProductPrice);
                        break;

                    default:
                        calculatedValue = 0;
                        break;
                }
                break;

            default:
                calculatedValue = 0;
                break;
        }

        // 이제 calculatedValue는 35, 0, -1이 아니라
        // "35" (딸기) 또는 "0" (바나나)만 반환합니다.
        return calculatedValue;
    }

    /// <summary>
    /// ⭐️ [신규] 외부에서 현재 그룹의 선행 완료 상태를 강제로
    /// ⭐️ 다시 확인하도록 요청합니다. (예: MissionListUI가 켤 때)
    /// </summary>
    public void ForceRecheckPrecompletedMissions()
    {
        if (_areAllMissionsComplete || !_isManagerInitialized)
        {
            // 이미 다 깼거나, 초기화 전이면 실행 안 함
            return;
        }

        Debug.Log($"[Mission] {nameof(ForceRecheckPrecompletedMissions)}: 현재 그룹 {_currentMissionGroupID}의 선행 클리어 상태를 강제 확인합니다.");

        // 1. 기존의 선행 클리어 로직을 *현재 그룹*에 대해 실행
        CheckForPrecompletedMissions(_currentMissionGroupID);

        // 2. ⭐️ 중요: 상태가 변경되었을 수 있으므로 UI에 "전체 갱신"을 방송
        // (이걸 안하면 MissionManager의 데이터는 바뀌어도 UI가 모름)
        BroadcastActiveMissionUpdate();
    }
}