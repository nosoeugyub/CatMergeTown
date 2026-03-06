using Cysharp.Threading.Tasks;
using DG.Tweening;
using FMODUnity;
using UnityEngine;

public class ExpOrb : InteractObject, IMagnetCollectible, ISpawnableItem
{
    [SerializeField] public double expValue { get; private set; } = 10.0; //기본적으로는 2이지만 엘리트 몹이나 보스 몹은 10

    public override bool autoInteract => true;

    [SerializeField] private EventReference collectSound;

    //경험치 오브 색깔


    public void OnSpawn(object data)
    {
        if (data is double amount) // 데이터가 double이면 경험치로 설정
        {
            SetExp(amount);
        }
    }

    private void SetExp(double exp)
    {
        expValue = exp;
    }

    private void Collect()
    {
        var SFXSoundInvokeEvent = new SFXSoundInvokeEvent(collectSound, transform.position);
        BattleEventBus.Instance.Publish(SFXSoundInvokeEvent);

        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);
    }

    public void StartCollection(Transform target)
    {
        // 물리 끄기
        //rb.isKinematic = true;

        // 플레이어 위치로 0.5초 동안 곡선(EaseIn)을 그리며 이동하고 도착 시 파괴
        transform.DOMove(target.position, 0.5f)
                 .SetEase(Ease.InBack)
                 .OnComplete(() => Destroy(gameObject));
    }


    protected override void OnTriggerEnter(Collider other)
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