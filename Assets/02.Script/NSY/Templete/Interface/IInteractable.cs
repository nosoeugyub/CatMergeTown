
using UnityEngine;

public interface IInteractable 
{
    // actor: 상호작용을 시도하는 주체 (플레이어, 혹은 NPC가 될 수도 있음)
    bool Interact(GameObject actor);

    // 우선순위: 여러 개의 IInteractable이 겹쳤을 때, 숫자가 높을수록 우선권을 가집니다.
    // 예: NPC(10), 과일나무(5) -> NPC가 우선
    int Priority { get; }

    // 이 객체와 상호작용했을 때 실행될 '행동(Action)' 객체를 반환합니다.
    InteractionAction GetAction();
}
