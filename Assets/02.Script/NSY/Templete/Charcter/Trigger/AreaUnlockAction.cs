using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class AreaUnlockAction : TriggerAction
{
    [SerializeField] private List<GameObject> _closedTarget;
    [SerializeField] private List<GameObject> _openedTarget;

    private void Awake()
    {
        AreaTurnOn(false);
    }

    public void AreaTurnOn(bool turnOn)
    {
        int count = _closedTarget.Count;
        for (int i = 0; i < count; i++)
        {
            _closedTarget[i].gameObject.SetActive(!turnOn);
        }
        count = _openedTarget.Count;
        for (int i = 0; i < count; i++)
        {
            _openedTarget[i].gameObject.SetActive(turnOn);
        }
    }

    public override void Execute(GameObject activator)
    {
        AreaTurnOn(true);

        if (TryGetComponent(out MissionTriggerSystem missionTrigger))
        {
            missionTrigger.OnComplete();

            //튜토리얼
            if (missionTrigger.Conditiontype == MissionClearConditionType.UnLock_2)
            {
                GameEventManager.NotifyTutorialConditionMet(
    TutorialCondition.Area,
    TutorialAction.UnLock_2
    );
            }
            else if (missionTrigger.Conditiontype == MissionClearConditionType.UnLock_2)
            {
                GameEventManager.NotifyTutorialConditionMet(
    TutorialCondition.Area,
    TutorialAction.UnLock_3
    );
            }

        }
    }

    public override void Stop(GameObject activator)
    {

    }

}
