// Scripts/Actions/PickupAction.cs
using DG.Tweening;
using System.Collections;
using UnityEngine;
using static Utill_Eum;

public class PickupAction : InteractionAction
{
    private GameObject itemToPickup;
    private Sequence _sequence;
    public PickupAction(GameObject item, Sequence sequence)
    {
 
        this.itemToPickup = item;
        _sequence = sequence;
    }

    public override IEnumerator Execute(GameObject actor)
    {
        //현재 캐릭터가 가진 도구가 Picup 타입인지 

        if (actor.layer == LayerMask.NameToLayer("Player") || actor.layer == LayerMask.NameToLayer("Worker"))
        {
            if (itemToPickup.TryGetComponent(out Rigidbody rigidBody))
            {
                rigidBody.isKinematic = true;
            }
            if (GamePlayData.Player.GetComponent<PlayerCarrier>().IsAvailableCarry == false)
                yield break;
            // 플레이어에게 아이템을 줍는 능력이 있는지 확인
            Character character = actor.GetComponent<Character>();
            PlayerCarrier carrier = actor.GetComponent<PlayerCarrier>();


            if (carrier != null)
            {
                // PlayerCarrier에게 아이템을 추가하라고 요청하고, 연출이 끝날 때까지 기다림
                yield return carrier.StartCoroutine(carrier.AddItem(itemToPickup, _sequence));
            }
            else
            {
                Debug.LogError("PlayerCarrier 컴포넌트가 없어 아이템을 주울 수 없습니다!");
            }
        }
    }
}