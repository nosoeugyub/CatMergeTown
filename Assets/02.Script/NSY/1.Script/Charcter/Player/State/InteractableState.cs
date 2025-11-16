using UnityEngine;
using System.Collections;

public class InteractableState : PlayerState
{
    private IInteractable target;

    // actionCoroutine 변수는 이제 OnExit에서만 사용되므로 private으로 유지합니다.
    private Coroutine actionCoroutine;

    public IInteractable Target => target;

    public InteractableState(PlayerController player, IInteractable target) : base(player)
    {
        this.target = target;
    }

    // 상태에 진입하면, 전체 액션 흐름을 관리하는 '관리자 코루틴'을 시작합니다.
    public override void OnEnter()
    {
        actionCoroutine = player.StartCoroutine(ActionRoutine());
    }

    // ActionRoutine: 액션을 실행하고, 끝나면 상태를 전환하는 전체 과정을 책임집니다.
    private IEnumerator ActionRoutine()
    {
        // 1. 타겟으로부터 실행할 액션을 받아옵니다.
        InteractionAction action = target.GetAction();

        // 2. 만약 실행할 액션이 없다면 (예: 나무가 아직 자라지 않았다면),
        //    즉시 FreeRoam 상태로 돌아가서 아무 일도 일어나지 않게 합니다.
        if (action == null)
        {
            yield break; // 코루틴 즉시 종료
        }

        // 3. 실제 액션(아이템 줍기 등)의 코루틴을 실행하고, 그것이 '끝날 때까지' 기다립니다.
        yield return player.StartCoroutine(action.Execute(player.gameObject));

        // 4. 액션 코루틴이 모두 끝났으면, 플레이어를 다시 '자유 이동 상태'로 되돌립니다.
        //    이제 플레이어는 다음 상호작용 대상을 즉시 찾을 수 있습니다.
    }

    public override void OnUpdate()
    {
        // 플레이어가 중간에 움직이면, OnExit가 호출되어 actionCoroutine이 중단됩니다.
    
    }

    public override void OnExit()
    {
        // 상태를 벗어날 때, 실행 중이던 모든 코루틴을 중단시킵니다.
        if (actionCoroutine != null)
        {
            player.StopCoroutine(actionCoroutine);
            Debug.Log("행동 중단됨.");
        }
    }
}