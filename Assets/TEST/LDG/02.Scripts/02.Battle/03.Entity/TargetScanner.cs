using UnityEngine;
using System;
using System.Collections.Generic;

// 타겟을 찾고 관리하는 기능만 전담하는 컴포넌트입니다.
public class TargetScanner : MonoBehaviour
{
    private TargetManagement targetManagement;
    
    [Header("Targeting Settings")]
    public Faction targetFaction = Faction.Player;
    
    [SerializeField]
    private List<TargetPriority> myPriorities = new List<TargetPriority>
    {
        TargetPriority.HitEntity,
        TargetPriority.Closest
    };

    private ITargetable currentTarget;
    private ITargetable lastAttacker;

    // 외부에서 참조할 프로퍼티들
    public Transform Target => currentTarget?.TargetTransform;
    public ITargetable CurrentTarget => currentTarget;

    // 타겟이 변경되었을 때 알림을 줄 수 있는 이벤트 (필요 시 사용)
    public event Action<ITargetable> OnTargetChanged;

    private void Start()
    {
        targetManagement = ServiceLocator.Instance.Get<TargetManagement>();
    }



    public void OnEnableScanner()
    {
        lastAttacker = null;
        if (targetManagement != null)
        {
            targetManagement.OnForcedTargetSpawned += HandleForcedTarget;
        }
        FindNewTarget();
    }

    public void OnDisableScanner()
    {
        if (targetManagement != null)
        {
            targetManagement.OnForcedTargetSpawned -= HandleForcedTarget;
        }
        UnsubscribeFromCurrentTarget();
    }

    public void NotifyHit(ITargetable attacker)
    {
        lastAttacker = attacker;
        if (myPriorities.Contains(TargetPriority.HitEntity))
        {
            FindNewTarget(lastAttacker);
        }
    }

    private void HandleForcedTarget(ITargetable forcedTarget)
    {
        if (forcedTarget.TargetFaction == targetFaction)
        {
            SetNewTarget(forcedTarget);
        }
    }

    private void HandleTargetDeath(ITargetable deadTarget)
    {
        FindNewTarget();
    }

    public void FindNewTarget(ITargetable attackerInfo = null)
    {
        UnsubscribeFromCurrentTarget();

        if (targetManagement != null)
        {
            var nextTarget = targetManagement.GetBestTarget(
                transform.position, targetFaction, myPriorities, attackerInfo);

            SetNewTarget(nextTarget);
        }
    }

    private void SetNewTarget(ITargetable newTarget)
    {
        if (currentTarget == newTarget) return;

        UnsubscribeFromCurrentTarget();
        currentTarget = newTarget;

        if (currentTarget != null)
        {
            currentTarget.OnDeath += HandleTargetDeath;
        }

        OnTargetChanged?.Invoke(currentTarget);
    }

    private void UnsubscribeFromCurrentTarget()
    {
        if (currentTarget != null)
        {
            currentTarget.OnDeath -= HandleTargetDeath;
        }
    }
}