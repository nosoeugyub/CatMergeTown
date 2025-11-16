// Scripts/World/ItemPickup.cs (FruitPickup.cs에서 이름 변경)
using DG.Tweening;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ItemPickup : MonoBehaviour, IInteractable
{
    //  이 아이템을 생성한 Zone(밭)의 참조를 저장합니다.
    public HarvestableZone OriginZone { get; set; }

    private bool isInteractable = true;
    private bool _isPickable = false;
    public void SetPickable(bool isTurnOn)
    {
        _isPickable = isTurnOn;
        isInteractable = isTurnOn;
    }

    // IInteractable 인터페이스 구현
    public int Priority => 5;

    public InteractionAction GetAction()
    {
        if (_isPickable == false) return null;
        bool isPickUp = GameEventManager.CharacterCanStackObj_Handler();

        if (isPickUp == false) //더이상 pickup이안된다면
        {
            return null;
        }
        if (isInteractable)
        {
            // 이제 어떤 아이템이든 "줍는" 행동을 반환합니다.
            return new PickupAction(this.gameObject, _sequence);
        }
        return null;
    }

    public bool Interact(GameObject actor)
    {
        throw new System.NotImplementedException();
    }

    public void OnPickupBegin()
    {
        isInteractable = false;
        GetComponent<Collider>().enabled = false;
    }
    private Sequence _sequence;

    public void EnableInteraction(Sequence sequence)
    {
        // 1. 상호작용이 가능하다고 상태를 다시 바꿔줍니다.
        isInteractable = true;

        // 2. 비활성화했던 컬라이더를 다시 켜줍니다.
        GetComponent<Collider>().enabled = true;

        _sequence = sequence;
    }
}