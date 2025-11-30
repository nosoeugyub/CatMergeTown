using ALBUSDEV.Sound;
using System.Collections;
using UnityEngine;
using static Utill_Eum;

public class DisplayJuiceAction : TriggerAction
{
    [SerializeField] private float depositInterval = 0.1f;
    private bool isDepositing = false;
    private Coroutine _depositCoroutine;

    public override void Execute(GameObject activator)
    {
        if (isDepositing) return;

        if (activator.layer == LayerMask.NameToLayer("Player") || activator.layer == LayerMask.NameToLayer("Worker"))
        {
            var carrier = activator.GetComponent<PlayerCarrier>();
            var displayStand = GetComponentInParent<DisplayStand>();
            if (carrier == null || displayStand == null) return;

            // 플레이어가 가공품을 들고 있을 때 진열 시작 (슬롯 체크 제거)
            if (carrier.HasItem(ItemCategory.ProcessedGood))
            {
                MonoBehaviour coroutineRunner = GetComponent<MonoBehaviour>();
                if (coroutineRunner != null)
                {
                    if (_depositCoroutine != null) coroutineRunner.StopCoroutine(_depositCoroutine);
                    _depositCoroutine = coroutineRunner.StartCoroutine(DepositRoutine(carrier, displayStand));
                }
                else
                {
                    Debug.LogError("DisplayJuiceAction에 코루틴을 실행할 MonoBehaviour가 없습니다!");
                }
            }
        }
    }

    public override void Stop(GameObject activator)
    {
        MonoBehaviour coroutineRunner = GetComponent<MonoBehaviour>();
        if (coroutineRunner != null && _depositCoroutine != null)
        {
            coroutineRunner.StopCoroutine(_depositCoroutine);
            _depositCoroutine = null;
        }
        isDepositing = false;
    }

    // DisplayJuiceAction.cs (DepositRoutine 부분만 수정)
    // DisplayJuiceAction.cs (원래대로 복구)
    private IEnumerator DepositRoutine(PlayerCarrier carrier, DisplayStand displayStand)
    {
        displayStand._isDisplaying = true;
        isDepositing = true;

        while (isDepositing)
        {
            // 1. 진열대에 놓을 수 있는 아이템을 찾습니다.
            GameObject itemToDeposit = carrier.FindItem(itemData => displayStand.CanAcceptJuice(itemData));

            if (itemToDeposit == null)
            {
                // 진열할 아이템이 더 이상 없으므로 루프 종료
                break;
            }
            // 3. Pop할 아이템의 데이터를 가져옵니다.
            itemdataaaaaaaaaaaaaaaaaaaaaaaaaa dataToPop = itemToDeposit.GetComponent<ItemHolder>().itemData;

            // 5. 미션 리포트
            ReportDisplayMission(displayStand);

            // 6. 진열대 슬롯 확인
            if (displayStand.TryGetEmptySlot(out Transform targetSlot))
            {
                // ⭐ 7. 애니메이션 시작 위치로 'itemToDeposit.transform.position' 대신,
                //      미리 저장해둔 'startPosition'을 사용합니다.
                displayStand.StartCoroutine(displayStand.DisplayJuice(itemToDeposit, itemToDeposit.transform.position, targetSlot));
                _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectTube);
            }
            else
            {
                displayStand.AddToOverflow(itemToDeposit);
            }

            // 빠른 간격으로 진행
            yield return new WaitForSeconds(depositInterval);
        }

        displayStand._isDisplaying = false;
        isDepositing = false; // isDepositing 플래그를 여기서 false로 설정 (루프가 끝났으므로)
    }
    private void ReportDisplayMission(DisplayStand displayStand)
    {
        missionClearCondition_Target tpye = missionClearCondition_Target.None;
        switch (displayStand.standData.prefabType)
        {
            case PoolType.AppleDisplayStand:
                tpye = missionClearCondition_Target.Apple;
                break;
            case PoolType.StrawberryDisplayStand:
                tpye = missionClearCondition_Target.Strawberry;
                break;
            case PoolType.BlueberryDisplayStand:
                tpye = missionClearCondition_Target.Blueberry;
                break;
            case PoolType.LemonDisplayStand:
                tpye = missionClearCondition_Target.Lemon;
                break;
            case PoolType.CoconutDisplayStand:
                tpye = missionClearCondition_Target.Coconut;
                break;
        }

        if (tpye != missionClearCondition_Target.None)
        {
            GameEventManager.ReportAction(Utill_Eum.MissionClearConditionType.Display, tpye, 1);
        }
    }
}