using System;
using System.Collections;
using UnityEngine;
using static Utill_Eum;

public class TutorialCameraDirector : MonoBehaviour
{
    [Header("연출 설정")]
    public float moveDuration = 1.0f;
    public float holdDuration = 2.0f;

    [Header("플레이어 참조")]
    [SerializeField] private GameObject playerCharacter;

    // ⭐️ [신규] 카메라 전용 타겟 리스트
    // 이제 이 리스트에 있는 타겟만 검색합니다.
    [Header("카메라 타겟 리스트")]
    [SerializeField] private TutorialTarget[] cameraTargets;

    void OnEnable()
    {
        // ... (기존 playerCharacter 찾기 로직) ...
        if (playerCharacter == null)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
                playerCharacter = playerObj;
        }

        // ... (기존 이벤트 구독) ...
        if (TutorialManager.Instance != null)
        {
            TutorialManager.OnExecuteStartOption += HandleStartOption;
        }
    }

    void OnDisable()
    {
        // ... (기존 이벤트 구독 해제) ...
        if (TutorialManager.Instance != null)
        {
            TutorialManager.OnExecuteStartOption -= HandleStartOption;
        }
    }

    private void HandleStartOption(StartOptionType option)
    {
        if (option == StartOptionType.CamMove)
        {
            TutorialData currentData = TutorialManager.Instance.GetCurrentTutorial();
            if (currentData == null) return;

            // ⭐️ [변경] 씬 전체 검색 대신, 전용 리스트(cameraTargets)에서 찾기
            TutorialTarget target = FindTutorialTarget(currentData.Condition);

            if (target != null)
            {
                // ... (기존 카메라 이동 로직) ...
                if (CameraManager.Instance == null) return;
                if (playerCharacter != null)
                {
                    GameEventManager.CharacterStop_Handler(playerCharacter);
                }

                CameraManager.Instance.MoveCamToTargetAddOffset(
                    target: target.transform,
                    moveDuration: moveDuration,
                    holdDuration: holdDuration,
                    onCompleteAction: () =>
                    {
                        if (playerCharacter != null)
                        {
                            GameEventManager.CharacterPlay_Handler(playerCharacter);
                        }
                    }
                );
            }
        }
    }

    // ⭐️ [변경] FindTutorialTarget 로직 수정
    private TutorialTarget FindTutorialTarget(TutorialCondition condition)
    {
        // 1. 씬 전체를 검색하는 FindObjectsOfType 대신,
        // 2. 인스펙터에 할당된 cameraTargets 리스트만 검색합니다.
        foreach (var target in cameraTargets)
        {
            if (target.Condition == condition)
            {
                return target;
            }
        }
        Debug.LogWarning($"[TutorialCamera] '{condition}'에 해당하는 TutorialTarget을 cameraTargets 리스트에서 찾을 수 없습니다.");
        return null;
    }
}