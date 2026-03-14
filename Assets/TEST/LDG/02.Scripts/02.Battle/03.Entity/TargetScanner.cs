using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.VirtualTexturing;

// 타겟을 찾고 관리하는 기능만 전담하는 컴포넌트입니다.
//이미 Combatant에서 타겟 매니지먼트가 주입되고 있어서 거기서 가져올 수 있도록 설정
public class TargetScanner : MonoBehaviour, IDependencyInjectable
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

    public void InjectDependencies(IServiceResolver resolver)
    {
        targetManagement = resolver.Get<TargetManagement>();

        // 주입 직후 즉시 타겟 탐색 (비활성화 상태에서도 가능)
        FindNewTarget();
    }
}