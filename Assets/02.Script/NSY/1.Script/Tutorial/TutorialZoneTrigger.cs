using UnityEngine;
using static Utill_Eum; // 튜토리얼 Enum 사용을 위해 필수

/// <summary>
/// 튜토리얼 목표 지점에 부착하여, 플레이어 도착 시 GameEventManager에 알림을 보냅니다.
/// 이 스크립트는 씬의 다른 매니저(TutorialManager 등)를 몰라도 독립적으로 작동합니다.
/// </summary>
[RequireComponent(typeof(Collider))] // 트리거 콜라이더 강제
public class TutorialZoneTrigger : MonoBehaviour
{
    [Header("알림 설정")]
    [Tooltip("이 트리거가 만족시키는 튜토리얼 조건")]
    public TutorialCondition conditionToNotify;

    [Tooltip("이 트리거가 만족시키는 튜토리얼 행동")]
    public TutorialAction actionToNotify = TutorialAction.Arrive; // 대부분 '도착'일 것입니다.

    [Tooltip("한 번만 호출되도록 설정")]
    public bool triggerOnce = true;

    private bool hasBeenTriggered = false;
    private Collider col; // 최적화를 위해 콜라이더 캐싱

    private void Awake()
    {
        col = GetComponent<Collider>();

        // 실수로 IsTrigger를 끄는 것을 방지
        if (!col.isTrigger)
        {
            Debug.LogWarning($"'{gameObject.name}'의 콜라이더가 IsTrigger=true가 아닙니다. 강제로 설정합니다.");
            col.isTrigger = true;
        }
    }

    /// <summary>
    /// 새 튜토리얼이 시작될 때마다 트리거를 리셋하기 위해 이벤트를 구독합니다.
    /// </summary>
    private void OnEnable()
    {
        TutorialManager.OnTutorialStarted += OnNewTutorial;
    }

    /// <summary>
    /// 오브젝트 비활성화 시 이벤트 구독을 해제합니다.
    /// </summary>
    private void OnDisable()
    {
        TutorialManager.OnTutorialStarted -= OnNewTutorial;
    }

    /// <summary>
    /// 플레이어가 트리거에 진입했을 때 호출됩니다.
    /// </summary>
    private void OnTriggerEnter(Collider other)
    {
        // (트리거가 1회용일 경우) 이미 호출되었으면 무시
        if (triggerOnce && hasBeenTriggered) return;

        // 플레이어 태그 확인
        if (other.gameObject.name == "TestPlayer")
        {
            Debug.Log($"[TutorialZoneTrigger] 플레이어가 '{conditionToNotify}'에 '{actionToNotify}'함! -> GameEventManager에 방송!");
            // GameEventManager에게 "알림" (TutorialManager의 존재를 모름)
            GameEventManager.NotifyTutorialConditionMet(
                conditionToNotify,
                actionToNotify
            );

            hasBeenTriggered = true;
        }
    }

    /// <summary>
    /// TutorialManager에서 새 튜토리얼이 시작되었다는 방송을 받으면 호출됩니다.
    /// (이벤트 콜백)
    /// </summary>
    private void OnNewTutorial(TutorialData data)
    {
        // 새 튜토리얼이 시작되면 트리거 다시 활성화
        hasBeenTriggered = false;
    }
}