using Cysharp.Threading.Tasks;
using FMODUnity;
using UnityEngine;

public class ExpOrb : MonoBehaviour
{
    [SerializeField] public int expValue { get; private set; } = 2; //기본적으로는 2이지만 엘리트 몹이나 보스 몹은 10

    [SerializeField] private EventReference collectSound;

    //경험치 오브 색깔

    public void Collect()
    {
        var SFXSoundInvokeEvent = new SFXSoundInvokeEvent(collectSound, transform.position);
        BattleEventBus.Instance.Publish(SFXSoundInvokeEvent);

        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);
    }

}