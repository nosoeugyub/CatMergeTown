using ALBUSDEV;
using DB;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Utill_Eum;

/// <summary>
/// 튜토리얼 시스템의 핵심 관리자. 싱글톤 패턴.
/// GameInfo.tutorialDatas에서 데이터를 로드하며, PlayerPrefs로 진행 상황을 저장/로드합니다.
/// </summary>
public class TutorialManager : Singleton<TutorialManager>
{
    public GameObject MainMissionSceneUI;

    // ----------------------
    // ----------------------------------------------------
    // 1. 이벤트 정의
    // --------------------------------------------------------------------------

    // ... (기존 이벤트 정의 - OnTutorialStarted 등) ...
    public static event Action<TutorialData> OnTutorialStarted;
    public static event Action<StartOptionType> OnExecuteStartOption;
    public static event Action<TutorialClearActionType> OnExecuteClearAction;
    public static event Action<RewardType, int> OnGiveReward;
    public static event Action OnAllTutorialsCompleted;

    /// <summary>
    /// ⭐️ [신규] "최초 조작 가이드" UI(애니메이션)를 켜달라는 이벤트입니다.
    /// (UI 쪽에서 이 이벤트를 구독해야 합니다.)
    /// </summary>
    public static event Action OnShowFirstTimeGuide;

    // --------------------------------------------------------------------------
    // 2. 내부 상태 변수
    // --------------------------------------------------------------------------
    [Header("씨뿌리기 갯수")]
    public int SEED_TUTORIAL_GOAL ;
    [Header("수확하기 갯수")]
    public int HARVEST_TUTORIAL_GOAL ;

    private List<TutorialData> allTutorials;
    private TutorialData currentTutorial = null;
    private const string SAVE_KEY = "SavedTutorialIndex";

    [Header("튜토리얼 연출 설정")]
    [Tooltip("UI/텍스트가 표시된 후 CamMove가 실행되기까지 대기할 시간(초)입니다.")]
    [SerializeField] private float cameraMoveDelay = 1.0f;
    private Coroutine _startOptionCoroutine;

    // --------------------------------------------------------------------------
    // ⭐️ 2-1. [신규] 최초 조작 가이드 전용 변수
    // --------------------------------------------------------------------------

    [Header("⭐️ 최초 조작 가이드 설정")]
    [Tooltip("최초 조작 가이드(유저 조작) 완료 후, N초 뒤에 0번 튜토리얼을 시작합니다.")]
    [SerializeField] private float firstGuideDelay = 2.0f; // ⭐️ 유저가 요청한 "N초"

    /// <summary>
    /// ⭐️ [신규] "최초 조작 가이드" 시퀀스를 제어하는 코루틴입니다.
    /// </summary>
    private Coroutine _firstGuideCoroutine;

    /// <summary>
    /// ⭐️ [신규] "최초 조작 가이드"의 조작을 유저가 완료했는지 여부입니다.
    /// (WaitUntil에서 사용됩니다)
    /// </summary>
    private bool _isFirstGuideActionDone = false;


    // --------------------------------------------------------------------------
    // 3. Unity Life Cycle & 초기화
    // --------------------------------------------------------------------------

    /// <summary>
    /// ⭐️ [변경] 튜토리얼 시스템을 초기화합니다.
    /// "최초 접속"인지 "기존 접속"인지에 따라 다른 로직을 실행합니다.
    /// </summary>
    public void Init_Tutorial()
    {
        // 2. ⭐️ 0번 튜토리얼(완전 처음)인지 확인
        if (DataManager.User.TutorialCount == 0)
        {
            // 3. ⭐️ 완전 처음 유저 -> "최초 조작 가이드" 코루틴 실행
            Debug.Log("[TutorialManager] 최초 접속 유저입니다. 조작 가이드 시퀀스를 시작합니다.");

            // (이전에 실행중인 게 있다면 중지)
            if (_firstGuideCoroutine != null)
            {
                StopCoroutine(_firstGuideCoroutine);
            }
            _firstGuideCoroutine = StartCoroutine(FirstTimeGuideSequence());
        }
        else
        {
            // 4. ⭐️ 기존 유저 -> "일반 튜토리얼" 즉시 시작
            Debug.Log($"[TutorialManager] 기존 유저입니다. {DataManager.User.TutorialCount}번 튜토리얼부터 이어서 시작합니다.");
            StartRegularTutorialFlow();
        }


    


    }

    /// <summary>
    /// ⭐️ [신규] "최초 조작 가이드" 전용 코루틴입니다.
    /// (조작 가이드 UI 표시 -> 유저 조작 대기 -> N초 대기 -> 0번 튜토리얼 시작)
    /// </summary>
    private IEnumerator FirstTimeGuideSequence()
    {
        _isFirstGuideActionDone = false; // 플래그 초기화

        // 1. 조작 가이드 UI/애니메이션을 켜달라고 "방송"
        // (UI 매니저가 이 이벤트를 받아서 처리해야 함)
        OnShowFirstTimeGuide?.Invoke();

        // 2. 조작 가이드가 완료되었다는 알림(Notify)을 받을 때까지 무한 대기
        // (이 알림은 외부에서 NotifyFirstGuideActionComplete()를 호출해줘야 함)
        Debug.Log("[TutorialManager] 유저의 최초 조작을 대기합니다...");
        yield return new WaitUntil(() => _isFirstGuideActionDone);

        Debug.Log($"[TutorialManager] 조작 가이드 동작 완료! {firstGuideDelay}초 후 튜토리얼 시작...");

        // 3. 유저가 요청한 "N초" 대기
        yield return new WaitForSeconds(firstGuideDelay);

        Debug.Log("[TutorialManager] N초 대기 완료. 일반 튜토리얼(0번)을 시작합니다.");

        // 4. "일반 튜토리얼" 흐름 시작
        StartRegularTutorialFlow();

        _firstGuideCoroutine = null; // 코루틴 완료
    }

    /// <summary>
    /// ⭐️ [신규] "일반 튜토리얼" 흐름입니다. (기존 Init_Tutorial의 로직)
    /// </summary>
    private void StartRegularTutorialFlow()
    {
        if (DataManager.User.TutorialCount >= 10)
        {
            return; //튜토리얼 진행안함
        }

        // 1. ⭐️ GameInfo.tutorialDatas(Dictionary)를 allTutorials(List)로 변환
        LoadTutorialData();

        // 2. 튜토리얼 시퀀스 시작
        if (allTutorials != null && allTutorials.Count > 0)
        {
            StartCurrentTutorial();
        }
        else
        {
            Debug.LogWarning("[TutorialManager] 로드할 튜토리얼 데이터가 없습니다.");
        }
    }

    /// <summary>
    /// ⭐️ GameInfo.tutorialDatas에서 데이터를 가져와 정렬된 리스트(allTutorials)로 만듭니다.
    /// (이 함수는 변경되지 않았지만, StartRegularTutorialFlow로 이동되었습니다)
    /// </summary>
    private void LoadTutorialData()
    {
        // ... (기존 LoadTutorialData 로직과 동일) ...
        if (GameInfo.tutorialDatas == null || GameInfo.tutorialDatas.Count == 0)
        {
            Debug.LogError("[TutorialManager] GameInfo.tutorialDatas가 비어있습니다! 튜토리얼을 로드할 수 없습니다.");
            allTutorials = new List<TutorialData>();
            return;
        }

        allTutorials = GameInfo.tutorialDatas.Values
                                .OrderBy(d => d.TutorialNumber)
                                .ToList();

        Debug.Log($"[TutorialManager] {allTutorials.Count}개의 튜토리얼을 GameInfo로부터 로드 및 정렬했습니다.");
    }


    // ... (OnEnable, OnDisable, Update, HandleConditionMet 등 기존 코드) ...
    private void OnEnable()
    {
        GameEventManager.OnTutorialConditionMet += HandleConditionMet;
    }
    private void OnDisable()
    {
        GameEventManager.OnTutorialConditionMet -= HandleConditionMet;
    }
    //private void Update()
    //{
    //    if (Input.GetKeyDown(KeyCode.Alpha1))
    //    {
    //        ResetTutorials();
    //    }
    //}
    private void HandleConditionMet(TutorialCondition condition, TutorialAction action)
    {
        if (currentTutorial == null)
            return;

        if (currentTutorial.Condition == condition && currentTutorial.Action == action)
        {
            Debug.Log($"[TutorialManager] 조건 충족! ({condition} / {action}) - 콜백 수신 성공");
            CompleteCurrentTutorial();
        }
    }


    // --------------------------------------------------------------------------
    // 4. 튜토리얼 흐름 제어
    // --------------------------------------------------------------------------

    // ... (StartCurrentTutorial, CompleteCurrentTutorial 등 기존 코드) ...
    // (기존 코드와 동일)
    private void StartCurrentTutorial()
    {
        if (DataManager.User.TutorialCount < 0 || DataManager.User.TutorialCount >= allTutorials.Count)
        {
            Debug.Log("--- 모든 튜토리얼 완료 ---");
            OnAllTutorialsCompleted?.Invoke();
            currentTutorial = null;
            return;
        }

        currentTutorial = allTutorials[DataManager.User.TutorialCount];
        Debug.Log($"--- 튜토리얼 시작 ({currentTutorial.TutorialNumber}): {currentTutorial.TitleKR} ---");

        OnTutorialStarted?.Invoke(currentTutorial);

        if (currentTutorial.TutorialStartOptions != null)
        {
            if (_startOptionCoroutine != null)
            {
                StopCoroutine(_startOptionCoroutine);
            }
            _startOptionCoroutine = StartCoroutine(HandleStartOptionsWithDelay(currentTutorial.TutorialStartOptions));
        }
    }

    private void CompleteCurrentTutorial()
    {
        Debug.Log($"--- 튜토리얼 완료 ({currentTutorial.TutorialNumber}): {currentTutorial.TitleKR} ---");

        if (currentTutorial.TutorialNumber >= 8) //8번 미션을 꺳을떄
        {
            //메인 미션 ui 떠야함
            if (MainMissionSceneUI.gameObject.activeSelf == false)
            {
               MainMissionSceneUI.gameObject.SetActive(true);
            }
        }

        if (currentTutorial.ClearActions != null)
        {
            foreach (var action in currentTutorial.ClearActions)
            {
                if (action != TutorialClearActionType.None)
                {
                    OnExecuteClearAction?.Invoke(action);
                }
            }
        }

        if (currentTutorial.RewardCount > 0)
        {
            OnGiveReward?.Invoke(currentTutorial.RewardType, currentTutorial.RewardCount);
        }

        DataManager.User.TutorialCount++;

        StartCurrentTutorial();
    }


    // --------------------------------------------------------------------------
    // 5. 외부 호출용 메서드
    // --------------------------------------------------------------------------

    // ... (ResetTutorials, GetCurrentTutorial, HandleStartOptionsWithDelay 등 기존 코드) ...

    /// <summary>
    /// ⭐️ [신규] "최초 조작 가이드"의 조작을 유저가 완료했을 때,
    /// 외부(예: JoystickController)에서 이 함수를 "호출"해줘야 합니다.
    /// </summary>
    public void NotifyFirstGuideActionComplete()
    {
        // 이미 완료되었으면 무시 (중복 호출 방지)
        if (_isFirstGuideActionDone) return;

        // "최초 조작 가이드" 코루틴이 현재 대기 중일 때만 유효합니다.
        if (_firstGuideCoroutine != null)
        {
            Debug.Log("[TutorialManager] '최초 조작 가이드' 동작 완료 알림 수신!");
            _isFirstGuideActionDone = true;
        }
        else
        {
            // (이미 0번 튜토리얼이 시작된 후에는 이 함수가 호출되어도 무시됩니다)
        }
    }


    /// <summary>
    /// [디버그용] 튜토리얼 진행 상황을 0으로 초기화하고 처음부터 다시 시작합니다.
    /// ⭐️ [변경] Reset 시 "최초 조작 가이드"부터 다시 시작하도록 수정
    /// </summary>
    public void ResetTutorials()
    {
        Debug.LogWarning("--- [TutorialManager] 튜토리얼 진행 상황을 0번으로 초기화합니다. ---");

        // 1. 저장된 인덱스를 0으로 덮어씁니다.


        // 2. 현재 실행 중인 인덱스를 0으로 설정합니다.
        DataManager.User.TutorialCount = 0;

        // 3. ⭐️ 0번 튜토리얼을 "다시" 시작합니다. (Init_Tutorial을 다시 호출)
        // -> Init_Tutorial이 인덱스 0을 확인하고, "최초 조작 가이드"부터 다시 시작할 것입니다.
        Init_Tutorial();
    }

    public TutorialData GetCurrentTutorial()
    {
        return currentTutorial;
    }

    private IEnumerator HandleStartOptionsWithDelay(List<StartOptionType> options)
    {
        // ... (기존 HandleStartOptionsWithDelay 로직과 동일) ...
        bool hasCamMove = false;

        foreach (var option in options)
        {
            if (option == StartOptionType.None) continue;

            if (option == StartOptionType.CamMove)
            {
                hasCamMove = true;
            }
            else
            {
                Debug.Log($"  [Start Option] 즉시 실행 요청: {option}");
                OnExecuteStartOption?.Invoke(option);
            }
        }

        if (hasCamMove)
        {
            Debug.Log($"  [Start Option] {cameraMoveDelay}초 후 CamMove 실행 대기...");
            yield return new WaitForSeconds(cameraMoveDelay);

            Debug.Log($"  [Start Option] 지연 실행 요청: CamMove");
            OnExecuteStartOption?.Invoke(StartOptionType.CamMove);
        }

        _startOptionCoroutine = null;
    }
}