using ALBUSDEV.Sound;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Utill_Eum;

public class MissionListUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform missionSlotParent;
    [SerializeField] private Button[] closeButton;

    [Header("UI Elements")]
    public RectTransform MissionContent;
    public TextMeshProUGUI CurrentStagetxt;
    public TextMeshProUGUI CurrentStageMission;
    public TextMeshProUGUI Title;
    public TextMeshProUGUI MissionGaugeText;
    public Image MissionGroupReawadImg;
    public TextMeshProUGUI MissionGroupAmonttext;
    public Image Prograssbar; // 오타 주의: ProgressBar

    private List<GameObject> _spawnedSlots = new List<GameObject>();
    private MissionGroup _currentGroupData;

    //그릅 미션 보상 버튼
    [Header("그룹 보상")]
    [SerializeField] private Button _GroupMissionRewardBtn;

    private bool _isPooled = false;

    // --- Unity Lifecycle ---

    private void Awake()
    {
        if (closeButton != null)
        {
            foreach(var button in closeButton)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(ClosePanel);
            }
        }
        else
        {
            Debug.LogError("[MissionListUI] Close Button이 할당되지 않았습니다.", this.gameObject);
        }

        // [신규] 그룹 보상 버튼 리스너 추가
        if (_GroupMissionRewardBtn != null)
        {
            _GroupMissionRewardBtn.onClick.AddListener(OnGroupRewardClicked);
        }
        else
        {
            Debug.LogError("[MissionListUI] _GroupMissionRewardBtn이 할당되지 않았습니다.", this.gameObject);
        }
    }

    private void OnEnable()
    {
        if (_isPooled == false)
        {
            _isPooled = true;
            return;
        }

        GameEventManager.OnMissionStarted += HandleMissionStateChanged;
        GameEventManager.OnMissionProgressUpdated += HandleMissionStateChanged;
        GameEventManager.OnAllMissionsCompleted += HandleAllMissionsDone_ListUI;

        if (MissionManager.Instance != null && MissionManager.Instance.IsInitialized)
        {
            // -----------------------------------------------------------
            // ⭐️ 1. [신규] ⭐️
            // UI를 켜는 시점에, MissionManager에게 "선행 클리어" 상태를
            // 강제로 다시 확인하라고 명령합니다. (업그레이드 미션 등)
            MissionManager.Instance.ForceRecheckPrecompletedMissions();
            // -----------------------------------------------------------

            // ⭐️ 2. [기존]
            // (위의 ForceRecheck가 데이터를 갱신했으므로, 갱신된 최신 데이터로 UI를 그립니다)
            Initialize(MissionManager.Instance.GetCurrentMissionGroup(),
            MissionManager.Instance.CurrentActiveMissionData, // Mission 데이터
                        MissionManager.Instance.CurrentActiveMissionProgress); // int 진행도
        }
        else
        {
            Initialize(null, null, 0); // 초기화
            Debug.LogWarning("[MissionListUI] MissionManager가 아직 준비되지 않았습니다.", this.gameObject);
        }

        SortAndRepositionSlots();
    }

    private void OnDisable()
    {
        GameEventManager.OnMissionStarted -= HandleMissionStateChanged;
        GameEventManager.OnMissionProgressUpdated -= HandleMissionStateChanged;
        GameEventManager.OnAllMissionsCompleted -= HandleAllMissionsDone_ListUI;
    }

    // --- Public Methods ---

    /// <summary>
    /// (기존 Initialize 함수 - 슬롯 재활용 로직 포함)
    /// </summary>
    public void Initialize(MissionGroup group, Mission activeMissionData, int activeMissionProgress)
    {
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Btn_01);

        _currentGroupData = group;

        if (group == null || group.missions == null)
        {
            // ( ... 그룹 데이터 null 처리 ... )
            foreach (var slot in _spawnedSlots) slot.SetActive(false);
            UpdateHeaderAndFooter(null, null, 0);
            UpdateProgressBar();
            if (MissionContent != null) MissionContent.sizeDelta = new Vector2(MissionContent.sizeDelta.x, 0);
            return;
        }

        UpdateHeaderAndFooter(group, activeMissionData, activeMissionProgress);
        int currentMissionIndex = FindCurrentMissionIndex(group, activeMissionData);

        // ---슬롯 재활용 루프 ---
        for (int i = 0; i < group.missions.Count; i++)
        {
            Mission mission = group.missions[i];
            if (mission == null) continue;
            GameObject slotGO;
            MissionSlotUI slotUI;
            if (i < _spawnedSlots.Count)
            {
                slotGO = _spawnedSlots[i];
                slotGO.transform.SetParent(missionSlotParent, false);
                slotUI = slotGO.GetComponent<MissionSlotUI>();
            }
            else
            {
                slotGO = ObjectPool.Instance.GetObjectFromPool(Utill_String.MissionSlot);
                if (slotGO == null) continue;
                slotGO.transform.SetParent(missionSlotParent, false);
                slotUI = slotGO.GetComponent<MissionSlotUI>();
                if (slotUI == null) continue;
                _spawnedSlots.Add(slotGO);
            }
            slotGO.SetActive(true);
            int progress = MissionManager.Instance.GetMissionProgress(mission.id);
            MissionStatus status = DetermineMissionStatus(i, currentMissionIndex, progress, mission);
            slotUI.transform.localScale = Utill_Standard.vector3one;
            slotUI.SetData(mission, status, progress, this);
        }
        if (group.missions.Count < _spawnedSlots.Count)
        {
            for (int i = group.missions.Count; i < _spawnedSlots.Count; i++)
            {
                _spawnedSlots[i].SetActive(false);
            }
        }
        // --- 슬롯 재활용 루프 끝 ---

        LayoutRebuilder.ForceRebuildLayoutImmediate(MissionContent);
        UpdateMissionContentHeight();
        UpdateProgressBar(); // [중요] 그룹 보상 버튼 활성화 로직이 이 안에 있습니다.

        // 💡 [수정] 버그 1 해결: UI 갱신 시 정렬 함수를 다시 호출합니다.
        SortAndRepositionSlots();
    }

    /// <summary>
    ///  프로그레스 바를 업데이트하고, 그룹 보상 버튼의 활성 상태를 결정합니다.
    /// </summary>
    public void UpdateProgressBar()
    {
        if (Prograssbar == null || MissionGaugeText == null || _currentGroupData == null || _currentGroupData.missions == null)
        {
            return;
        }

        int claimedCount = 0;
        int totalMissions = _currentGroupData.missions.Count;

        if (totalMissions == 0)
        {
            Prograssbar.fillAmount = 0f;
            MissionGaugeText.text = "0 / 0";
            return;
        }

        // 1. 그룹 내 모든 미션을 순회합니다.
        foreach (var mission in _currentGroupData.missions)
        {
            if (mission == null || mission.clearCondition == null)
            {
                totalMissions--;
                continue;
            }
            int progress = MissionManager.Instance.GetMissionProgress(mission.id);
            int required = mission.clearCondition.RequiredCount;
            if (progress == -1) // '청구됨' 상태
            {
                claimedCount++;
            }
        }

        // 4. UI를 갱신합니다.
        Prograssbar.fillAmount = (totalMissions > 0) ? (float)claimedCount / totalMissions : 0f;
        MissionGaugeText.text = $"{claimedCount} / {totalMissions}";

        // --- [신규] 그룹 보상 버튼 활성화 로직 ---
        bool allMissionsClaimed = (totalMissions > 0 && claimedCount == totalMissions);

        if (_GroupMissionRewardBtn != null)
        {
            // 모든 미션이 '청구 완료' 상태일 때만 버튼을 활성화합니다.
            _GroupMissionRewardBtn.interactable = allMissionsClaimed;

        }
    }

    // --- Private Helper Methods ---

    /// <summary>
    ///  그룹 보상 버튼 클릭 시 호출됩니다.
    /// </summary>
    private void OnGroupRewardClicked()
    {
        Debug.Log("[MissionListUI] 그룹 보상 버튼 클릭!");
        _GroupMissionRewardBtn.interactable = false; // 중복 클릭 방지

        Transform btnTransform = _GroupMissionRewardBtn.gameObject.transform;
        double rewaradcont = GetMissionGroupRewardMoney(MissionManager.Instance.CurrentMissionGroupID);
        MissionManager.Instance.ClaimGroupRewardAndAdvance(btnTransform, btnTransform.parent, rewaradcont);

        // 사운드 재생
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectMoney_v3);
    }

    private double GetMissionGroupRewardMoney(int missionGroupId)
    {
        long reward = 0;

        switch (missionGroupId)
        {
            case 1:
                reward = 10L;
                break;
            case 2:
                reward = 20L;
                break;
            case 3:
                reward = 600L;
                break;
            case 4:
                reward = 2000L;
                break;
            case 5:
                reward = 3000L;
                break;
            case 6:
                reward = 350000L;
                break;
            case 7:
                reward = 746947L;
                break;
            case 8:
                reward = 1493894L;
                break;
            case 9:
                reward = 2240841L;
                break;
            case 10:
                reward = 2987788L;
                break;
            case 11:
                reward = 7469470L;
                break;
            case 12:
                reward = 20000000L;
                break;
            case 13:
                reward = 827907354L;
                break;
            case 14:
                reward = 1655814708L;
                break;
            case 15:
                reward = 2483722062L;
                break;
            case 16:
                reward = 3311629417L;
                break;
            case 17:
                reward = 4139536771L;
                break;
            case 18:
                reward = 4967444125L;
                break;
            case 19:
                reward = 5727241078L;
                break;
            case 20:
                reward = 11454482157L;
                break;
            case 21:
                reward = 17181723235L;
                break;
            case 22:
                reward = 22908964314L;
                break;
            case 23:
                reward = 28636205392L;
                break;
            case 24:
                reward = 34363446470L;
                break;
            case 25:
                reward = 40090687549L;
                break;
            case 26:
                reward = 45817928627L;
                break;
            case 27:
                reward = 51545169706L;
                break;
            case 28:
                reward = 57272410784L;
                break;
            case 29:
                reward = 68726892941L;
                break;
            case 30:
                reward = 114544821568L;
                break;
            default:
                reward = 0L; // 해당하는 missionGroupId가 없을 경우 기본값
                break;
        }

        return reward;
    }


    /// <summary>
    ///  미션 상태 변경 시 UI 새로고침
    /// </summary>
    private void HandleMissionStateChanged(ActiveMission tempActiveMission = null)
    {
        if (this.gameObject.activeInHierarchy && MissionManager.Instance != null && MissionManager.Instance.IsInitialized)
        {
            MissionGroup managerGroup = MissionManager.Instance.GetCurrentMissionGroup();

            Initialize(managerGroup,
                        MissionManager.Instance.CurrentActiveMissionData,
                        MissionManager.Instance.CurrentActiveMissionProgress);
        }
    }

    /// <summary>
    ///  상단/하단 UI 업데이트
    /// </summary>
    private void UpdateHeaderAndFooter(MissionGroup group, Mission activeMissionData, int activeMissionProgress)
    {
        bool hasGroupData = group != null && group.missions != null;

        int currentGroupID = MissionManager.Instance?.CurrentMissionGroupID ?? 1;
        int totalGroups = GameInfo.missionDatas?.Count ?? 1;
        if (CurrentStagetxt != null) CurrentStagetxt.text = "Stage1"; // [수정필요] "Stage" + currentGroupID.ToString()
        if (CurrentStageMission != null) CurrentStageMission.text = $" {currentGroupID} / {totalGroups}";

        if (Title != null)
        {
            if (hasGroupData && group.missions.Count > 0 && group.missions[0]?.clearCondition != null)
            {
                string titleText = group.missions[0].clearCondition.TargetType.ToString();
                Title.text = $"MISSION";
            }
            else Title.text = "MISSION";
        }

        bool hasReward = hasGroupData && group.reward != null && group.reward.Count > 0;

        if (hasReward && MissionGroupAmonttext != null)
        {
            int missionGroupId = MissionManager.Instance.CurrentMissionGroupID;
            MissionGroupAmonttext.text = new LargeNumber(GetMissionGroupRewardMoney(missionGroupId)).ToString();
        }
    }

    /// <summary>
    ///  현재 활성 미션 데이터(Mission)를 기준으로 그룹 내 인덱스를 찾습니다.
    /// </summary>
    private int FindCurrentMissionIndex(MissionGroup group, Mission activeMissionData)
    {
        if (group == null || group.missions == null) return -1;
        bool isActiveMissionInThisGroup = activeMissionData != null &&
                        GameInfo.missionDatas.ContainsKey(MissionManager.Instance.CurrentMissionGroupID) &&
                        GameInfo.missionDatas[MissionManager.Instance.CurrentMissionGroupID] == group;
        if (isActiveMissionInThisGroup)
        {
            return group.missions.FindIndex(m => m != null && m.id == activeMissionData.id);
        }
        else
        {
            int currentManagerGroupId = MissionManager.Instance?.CurrentMissionGroupID ?? 0;
            int thisUIGroupId = GameInfo.missionDatas.FirstOrDefault(kvp => kvp.Value == group).Key;
            if (currentManagerGroupId > thisUIGroupId || (MissionManager.Instance?.AreAllMissionsComplete ?? false)) return group.missions.Count; // Completed
            else return -1; // Not started yet
        }
    }



    /// <summary>
    /// 미션 상태 결정
    /// </summary>
    private MissionStatus DetermineMissionStatus(int loopIndex, int currentMissionIndex, int currentProgress, Mission mission)
    {
        int progress = MissionManager.Instance.GetMissionProgress(mission.id);
        int required = mission.clearCondition.RequiredCount;

        // 💡 [수정] -1 상태를 명확히 Completed로 처리
        if (progress == -1) // 2a. '청구 완료'
        {
            return MissionStatus.Completed; // (SlotUI에서 버튼 비활성화)
        }
        if (progress >= required) // 2b. '완료 (미청구)'
        {
            return MissionStatus.Completed; // (SlotUI에서 버튼 활성화)
        }
        return MissionStatus.InProgress;
    }

    private void ClosePanel()
    {
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Btn_02);
        gameObject.SetActive(false);

        foreach (var slot in _spawnedSlots)
        {
            if (slot != null && slot.activeSelf) // 활성화된 슬롯만 반환
            {
                ObjectPool.Instance.ReturnObjectToPool(slot);
            }
        }
        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);
    }

    private void UpdateMissionContentHeight()
    {
        if (MissionContent == null) return;
        int activeSlotCount = _spawnedSlots.Count(s => s.activeSelf);
        if (activeSlotCount == 0)
        {
            MissionContent.sizeDelta = new Vector2(MissionContent.sizeDelta.x, 0);
            return;
        }
        RectTransform firstSlotRect = _spawnedSlots.FirstOrDefault(s => s.activeSelf)?.GetComponent<RectTransform>();
        if (firstSlotRect == null) return;
        float slotHeight = firstSlotRect.rect.height;
        VerticalLayoutGroup layoutGroup = MissionContent.GetComponent<VerticalLayoutGroup>();
        float currentSlotSpacing = (layoutGroup != null) ? layoutGroup.spacing : 10f;
        float padding = (layoutGroup != null) ? layoutGroup.padding.top + layoutGroup.padding.bottom : 0;
        float totalHeight = (slotHeight * activeSlotCount) + (currentSlotSpacing * Mathf.Max(0, activeSlotCount - 1)) + padding;
        MissionContent.sizeDelta = new Vector2(MissionContent.sizeDelta.x, totalHeight);
    }


    /// <summary>
    /// (기존 함수) OnAllMissionsCompleted 래퍼
    /// </summary>
    private void HandleAllMissionsDone_ListUI()
    {
        HandleMissionStateChanged(null);
    }

    /// <summary>
    /// [신규] 활성화된 미션 슬롯들을 정렬하고 스크롤 위치를 맨 위로 리셋합니다.
    /// </summary>
    public void SortAndRepositionSlots()
    {
        // 1. MissionContent의 스크롤 위치를 맨 위(0)로 리셋합니다.
        if (MissionContent != null)
        {
            MissionContent.anchoredPosition = new Vector2(MissionContent.anchoredPosition.x, 0f);
        }

        // 2. 활성화된 모든 슬롯의 리스트를 가져옵니다.
        List<GameObject> activeSlots = _spawnedSlots.Where(s => s.activeSelf).ToList();

        // 3. 슬롯을 정렬합니다. (LINQ의 OrderBy 사용)
        var sortedSlots = activeSlots.OrderBy(slot => {
            var slotUI = slot.GetComponent<MissionSlotUI>();

            if (slotUI == null || slotUI.MissionData == null)
            {
                Debug.LogWarning("[MissionListUI] 정렬 중 MissionData가 없는 슬롯 발견.", slot);
                return 99;
            }

            int missionId = slotUI.MissionData.id;
            int progress = MissionManager.Instance.GetMissionProgress(missionId);
            int required = slotUI.MissionData.clearCondition.RequiredCount;

            // 💡 [수정] 버그 2 해결: '활성 미션 ID'를 정확히 가져옵니다.
            int activeId = MissionManager.Instance.CurrentActiveMissionData?.id ?? -1;

            // 1순위: '활성 & 진행중'
            if (missionId == activeId && progress < required)
                return 0;

            // 2순위: '완료 가능' (미청구)
            // (progress == -1)은 '청구 완료'이므로, '청구 가능'은 -1이 아니면서 목표치 이상인 상태입니다.
            if (progress >= required && progress != -1)
                return 1;

            // 4순위(맨 뒤): '청구 완료'
            if (progress == -1)
                return 3;

            // 3순위: '비활성 & 진행중' (위에서 걸러지지 않은 나머지)
            return 2;
          
        }).ToList();

        // 4. 정렬된 순서대로 Hierarchy의 순서(SiblingIndex)를 재설정합니다.
        for (int i = 0; i < sortedSlots.Count; i++)
        {
            sortedSlots[i].transform.SetSiblingIndex(i);
        }
    }
}