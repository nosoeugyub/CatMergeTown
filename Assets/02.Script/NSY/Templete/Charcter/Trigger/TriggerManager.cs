using ALBUSDEV;
using System.Collections.Generic;
using UnityEngine;

public class TriggerManager : Singleton<TriggerManager>
{
    private Dictionary<string, MissionTriggerSystem> _triggerList = new();

    public void AddTrigger(string key, MissionTriggerSystem trigger)
    {
        if (_triggerList.ContainsKey(key)) return;

        _triggerList[key] = trigger;
    }

    public MissionTriggerSystem GetTriggerSystem(Utill_Eum.missionClearCondition_Target target, Utill_Eum.MissionClearConditionType condition)
    {
        string key = $"{target}_{condition}";
        if (_triggerList.ContainsKey(key) == false) return null;

        return _triggerList[key];
    }

    public void AllTriggerOpen()
    {
        foreach(var trigger in _triggerList)
        {
            trigger.Value.ActiavteTrigger();
        }
    }
}
