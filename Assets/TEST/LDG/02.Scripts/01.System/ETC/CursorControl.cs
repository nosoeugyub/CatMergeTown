using System;
using Unity.VisualScripting;
using UnityEngine;

[RegisterService(priority: 5)]
public class CursorControl
{
    // 현재 잠금 상태 확인용 프로퍼티
    public bool IsLocked { get; private set; }


    public CursorControl()
    {
        SetCursorState(true);

        BattleEventBus.Instance.Subscribe<RewardSelectStartEvent>(OnRewardSelectStart);
        BattleEventBus.Instance.Subscribe<RewardSelectEndEvent>(OnRewardSelectEnd);
    }

    /// <summary>
    /// 생성자: 인스턴스가 생성될 때 초기 상태를 지정합니다.
    /// </summary>
    /// <param name="startLocked">true면 시작하자마자 커서를 잠급니다.</param>
    /// 
    public CursorControl(bool startLocked = true)
    {
        SetCursorState(startLocked);

        BattleEventBus.Instance.Subscribe<RewardSelectStartEvent>(OnRewardSelectStart);
        BattleEventBus.Instance.Subscribe<RewardSelectEndEvent>(OnRewardSelectEnd);
    }

    public void OnDisable()
    {
        BattleEventBus.Instance.Unsubscribe<RewardSelectStartEvent>(OnRewardSelectStart);
        BattleEventBus.Instance.Unsubscribe<RewardSelectEndEvent>(OnRewardSelectEnd);
    }

    /// <summary>
    /// 커서의 잠금 및 가시성을 설정합니다.
    /// </summary>
    /// <param name="lockCursor">true: 잠금(안 보임), false: 해제(보임)</param>
    private void SetCursorState(bool isLock)
    {
        IsLocked = isLock;
        if (IsLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    /// <summary>
    /// 현재 상태를 반전시킵니다. (Toggle)
    /// </summary>
    public void ToggleCursorState()
    {
        SetCursorState(!IsLocked);
    }

    /// <summary>
    /// 강제로 현재 상태를 다시 적용합니다.
    /// (알트탭 등으로 포커스를 잃었다가 돌아왔을 때 유니티가 커서를 초기화하는 것을 방지용)
    /// </summary>
    public void RefreshState()
    {
        SetCursorState(IsLocked);
    }

    private void OnRewardSelectEnd(RewardSelectEndEvent @event)
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnRewardSelectStart(RewardSelectStartEvent @event)
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }


}