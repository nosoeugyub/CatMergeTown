using Cysharp.Threading.Tasks;
using FMODUnity;
using UnityEngine;

public class ExpOrb : MonoBehaviour
{
    [SerializeField] public double expValue { get; private set; } = 10.0; //기본적으로는 2이지만 엘리트 몹이나 보스 몹은 10

    [SerializeField] private EventReference collectSound;

    //경험치 오브 색깔

    public void SetExp(double exp)
    {
        expValue = exp;
    }

    private void Collect()
    {
        var SFXSoundInvokeEvent = new SFXSoundInvokeEvent(collectSound, transform.position);
        BattleEventBus.Instance.Publish(SFXSoundInvokeEvent);

        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        // 실제 수집 - IExperienceReceiver 인터페이스 확인
        IExperienceReceiver expReceiver = other.GetComponent<IExperienceReceiver>();
        if (expReceiver != null && expReceiver.CanReceiveExperience)
        {
            expReceiver.AddExperience(expValue);
            Collect();
        }
    }


}