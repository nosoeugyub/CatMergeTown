using System.Collections;
using UnityEngine;

public class WithdrawJuiceAction : TriggerAction
{
    [SerializeField] private float withdrawInterval = 0.5f; // 주스 하나씩 주는 간격
       private Coroutine _withdrawCoroutine;

    // Trigger 안에 있는 활성화자 기억
    private GameObject currentActivator;

    public override void Execute(GameObject activator)
    {
        // 이미 코루틴이 돌고 있으면 중복 실행 방지
        if (_withdrawCoroutine != null) return;
        if (activator == null) return;

        if (activator.layer == LayerMask.NameToLayer("Player") || activator.layer == LayerMask.NameToLayer("Worker"))
        {
            var juiceMaker = GetComponentInParent<JuiceMaker>();
            var carrier = activator.GetComponent<PlayerCarrier>();

            if (juiceMaker != null && carrier != null && carrier.IsAvailableCarry)
            {
                currentActivator = activator;
                // 💡 코루틴이 꺼져 있으면 다시 시작
                    _withdrawCoroutine = StartCoroutine(WithdrawSequence(juiceMaker, carrier));
            }
        }
    }

    private IEnumerator WithdrawSequence(JuiceMaker juiceMaker, PlayerCarrier carrier)
    {
        while (true)
        {
            if (currentActivator == null) break;
            if (!carrier.IsAvailableCarry) break;

            var juice = juiceMaker.PopJuice();
            if (juice == null) break;
            juice.SetActive(true);
            carrier.StartCoroutine(carrier.AddItem(juice, null)); // 하나 끝날 때까지 대기
            yield return new WaitForSeconds(withdrawInterval); // ⏳ 다음 주스까지 텀 주기

        }
        _withdrawCoroutine = null;
        currentActivator = null;
    }

    public override void Stop(GameObject activator)
    {
        _withdrawCoroutine = null;
        // 💡 그냥 currentActivator만 null로 설정하고 코루틴은 자연 종료되게 둡니다.
        if (activator == currentActivator)
        {
            currentActivator = null;
        }
    }

    private void OnDisable()
    {
        _withdrawCoroutine = null;
        currentActivator = null;
    }
}
