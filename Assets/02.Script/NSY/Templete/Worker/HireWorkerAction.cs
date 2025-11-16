using UnityEngine;
using static Utill_Eum;

[RequireComponent(typeof(WorkerTriggerImageSetter))]
public class HireWorkerAction : TriggerAction
{
    [SerializeField] private WorkerAttribute _attribute;

    public JuiceType JuiceType => _attribute.WorkerJuiceType;
    public WorkType WorkType => _attribute.WorkerWorkType;

    public override void Execute(GameObject activator)
    {
        HireAction();
        if (TryGetComponent(out MissionTriggerSystem missionTrigger))
        {
            missionTrigger.OnComplete();
        }
    }

    public void HireAction()
    {
        _attribute.RequestGenerateWorker();
    }

    public override void Stop(GameObject activator)
    {
        Debug.Log($":::: STOP?");
    }
}