using DB;
using DG.Tweening;
using System;
using System.Collections;
using UnityEngine;
using static Utill_Eum;

public class MissionTriggerSystem : MonoBehaviour
{
    [SerializeField] private missionClearCondition_Target _target;
    [SerializeField] private MissionClearConditionType _conditionType;
    [SerializeField] private int triggerSequence;

    private bool _isOpened = false;

    public MissionClearConditionType Conditiontype => _conditionType;

    private void Awake()
    {
        if(TryGetComponent(out Facility _facility))
        {
            _facility.Initialize();
        }

        if (TryGetComponent(out ForcedComplete _forcedComplete))
        {
            return;
        }
        TriggerManager.Instance.AddTrigger($"{_target}_{_conditionType}", this);

        _isOpened = false;


        if (DataManager.StageMission.CompletedTriggers.Contains($"{_target}_{_conditionType}"))
        {
            //Debug.Log($":::: {_target}_{_conditionType}");
            if (TryGetComponent(out AnimateBuildObjectAction buildAction) == true)
            {
                StartCoroutine(Cor_DelayedCall(.5f, () =>
                    {
                        buildAction.GenerateFacility(); 
                        if (TryGetComponent(out FacilityBuildAction action))
                        {
                            action.Execute(this.gameObject);
                        }
                    }));
            }
            else if (TryGetComponent(out HireWorkerAction hireAction) == true)
            {
                StartCoroutine(Cor_DelayedCall(1f, () => hireAction.HireAction()));
            }
            else if (TryGetComponent(out AreaUnlockAction unlockAction))
            {
                StartCoroutine(Cor_DelayedCall(.5f, () => unlockAction.AreaTurnOn(true)));
            }
        }
        else
        {
            this.gameObject.SetActive(false);
        }
    }

    private IEnumerator Cor_DelayedCall(float delay, Action OnComplete)
    {
        this.transform.GetChild(0).gameObject.SetActive(false);
        yield return new WaitForSeconds(delay);
        OnComplete?.Invoke();
        yield return null;
        this.gameObject.SetActive(false);
    }

    private void Start()
    {
        
    }

    public void ActiavteTrigger()
    {
        if (_isOpened == true) return;
        _isOpened = true;
        this.gameObject.SetActive(true);
    }

    public void OnComplete()
    {
        // 미션 리포트 실행
        GameEventManager.ReportAction(_conditionType, _target, 1);
        DataManager.StageMission.AddCompleteTrigger($"{_target}_{_conditionType}");
    }
}
