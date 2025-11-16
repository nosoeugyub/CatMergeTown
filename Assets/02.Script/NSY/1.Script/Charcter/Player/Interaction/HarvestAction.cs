using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;
using System.Linq;

public class HarvestAction : InteractionAction
{
    // 단일 수확 Action이므로 intervalBetweenDrops는 더 이상 사용되지 않습니다.
    private List<FruitTree> treesToHarvest;

    // 이 변수들은 단발성 수확에서는 더 이상 필요하지 않지만, Cancel 로직을 위해 유지합니다.
    private GameObject currentActor;
    private CharacterAnimator actorAnimator;

    // 💡 1. 단일 FruitTree를 받기 위한 생성자 추가 (트리거 역할 유지)
    public HarvestAction(FruitTree singleTree)
    {
        // treesToHarvest는 이 생성자에서는 초기화하지 않습니다. (실행되지 않으므로)
    }

    // 💡 변경: 그룹 수확 생성자
    public HarvestAction(List<IInteractable> interactables)
    {
        this.treesToHarvest = interactables.OfType<FruitTree>().ToList();
        // 이벤트 구독 로직은 제거 (단발성 액션이므로)
    }

    // 💡 변경: Cancel 시 애니메이션 초기화 로직만 남깁니다.
    public override void Stop()
    {
        Debug.Log("수확 행동이 취소(Stop)되었습니다. 애니메이션을 초기화합니다.");

        // 'actorAnimator' 필드는 Execute()에서 이미 할당되었습니다.
        if (actorAnimator != null)
        {
            actorAnimator.ChangeState(CharacterAnimState.Idle);
        }

        // ⭐️ 중요: base.Stop()을 호출해야 합니다.
        // 이것을 호출해야 isInterrupted = true가 되고
        // OnActionInterrupted 이벤트가 발생합니다.
        base.Stop();
    }

    public override IEnumerator Execute(GameObject actor)
    {
        this.currentActor = actor;
        this.actorAnimator = actor.GetComponentInChildren<CharacterAnimator>();

        // 💡 1. Execute가 시작될 때 isInterrupted 플래그를 초기화합니다.
        // (base.Execute가 없으므로 InteractionAction의 필드를 직접 제어)
        isInterrupted = false;

        // ... (기존 수확 로직) ...
        if (treesToHarvest == null || treesToHarvest.Count == 0)
        {
            // ⭐️ 행동이 즉시 '완료'된 것이므로 Complete() 호출
            Complete();
            yield break;
        }

        Debug.Log($"그룹 수확 시작: {treesToHarvest.Count}개 나무를 즉시 수확합니다.");

        for (int i = treesToHarvest.Count - 1; i >= 0; i--)
        {
            // 💡 2. 매 루프마다 중단 요청이 있었는지 확인합니다.
            if (isInterrupted)
            {
                Debug.Log("그룹 수확 중 중단됨.");
                yield break; // 코루틴 즉시 종료
            }

            FruitTree tree = treesToHarvest[i];

            if (tree.gameObject.activeInHierarchy && tree.GetAction() != null)
            {
                yield return tree.HarvestRoutine(actor);
            }
        }

        // 💡 3. 모든 작업이 끝난 후, 중단되지 않았다면 '완료' 신호를 보냅니다.
        if (!isInterrupted)
        {
            Complete();
        }
    }

}