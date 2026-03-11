
using System;
using System.Collections.Generic;
using UnityEngine;


//각 개체가 가질 추적 및 공격 대상에 대한 관리를 해주는 시스템입니다.(적, 플레이어 상관 없이 모두 관리)

[AutoRegister(priority:200)]
public class TargetManagement
{
    // 현재 필드에 활성화된 모든 타겟들
    private List<ITargetable> activeTargets = new List<ITargetable>();

    // --- 이벤트 ---
    public event Action<ITargetable> OnTargetRegistered;
    public event Action<ITargetable> OnTargetUnregistered;
    public event Action<ITargetable> OnForcedTargetSpawned; // 강제 도발 타겟 등장 알림

    // --- 등록 및 해제 ---
    public void RegisterTarget(ITargetable newTarget)
    {
        if (newTarget != null && !activeTargets.Contains(newTarget))
        {
            activeTargets.Add(newTarget);
            newTarget.OnDeath += HandleTargetDeath;

            OnTargetRegistered?.Invoke(newTarget);

            // 강제 추적 대상(도발 허수아비 등)이 스폰되었다면 긴급 방송을 날립니다.
            if (newTarget.IsForcedTarget)
            {
                OnForcedTargetSpawned?.Invoke(newTarget);
            }
        }
    }

    public void UnregisterTarget(ITargetable targetToRemove)
    {
        if (targetToRemove != null && activeTargets.Contains(targetToRemove))
        {
            activeTargets.Remove(targetToRemove);
            targetToRemove.OnDeath -= HandleTargetDeath;

            OnTargetUnregistered?.Invoke(targetToRemove);
        }
    }

    private void HandleTargetDeath(ITargetable deadTarget)
    {
        UnregisterTarget(deadTarget);
    }

    // --- 최적의 타겟 탐색 ---
    public ITargetable GetBestTarget(Vector3 searcherPosition, Faction enemyFaction, List<TargetPriority> priorityList, ITargetable lastAttacker = null)
    {
        if (activeTargets.Count == 0) return null;

        foreach (var priority in priorityList)
        {
            ITargetable foundTarget = null;

            switch (priority)
            {
                case TargetPriority.HitEntity:
                    if (lastAttacker != null && lastAttacker.IsAlive && lastAttacker.TargetFaction == enemyFaction)
                        foundTarget = lastAttacker;
                    break;

                case TargetPriority.LowestHealth:
                    foundTarget = FindLowestHealthTarget(enemyFaction);
                    break;

                case TargetPriority.Closest:
                    foundTarget = FindSpecificTargetType(searcherPosition, enemyFaction, false, false);
                    break;

                case TargetPriority.StructureOnly:
                    foundTarget = FindSpecificTargetType(searcherPosition, enemyFaction, true, false);
                    break;

                case TargetPriority.BossOnly:
                    foundTarget = FindSpecificTargetType(searcherPosition, enemyFaction, false, true);
                    break;
            }

            // 조건에 맞는 타겟을 찾았다면 즉시 반환 (Fallback 패턴)
            if (foundTarget != null) return foundTarget;
        }

        return null;
    }

    // --- 내부 헬퍼 메서드 ---
    private ITargetable FindLowestHealthTarget(Faction enemyFaction)
    {
        ITargetable lowest = null;
        float minHealth = float.MaxValue;
        foreach (var target in activeTargets)
        {
            if (target.TargetFaction != enemyFaction || !target.IsAlive) continue;
            if (target.CurrentHealth < minHealth)
            {
                minHealth = target.CurrentHealth;
                lowest = target;
            }
        }
        return lowest;
    }

    private ITargetable FindSpecificTargetType(Vector3 position, Faction enemyFaction, bool isStructure, bool isBoss)
    {
        ITargetable closest = null;
        float minDistanceSqr = float.MaxValue;

        foreach (var target in activeTargets)
        {
            if (target.TargetFaction != enemyFaction || !target.IsAlive) continue;
            if (isStructure && !target.IsStructure) continue;
            if (isBoss && !target.IsBoss) continue;

            float distSqr = (target.TargetTransform.position - position).sqrMagnitude;
            if (distSqr < minDistanceSqr)
            {
                minDistanceSqr = distSqr;
                closest = target;
            }
        }
        return closest;
    }
}

//각 진영
public enum Faction
{
    Player,
    Enemy,
    Neutral,
    Structure
}


//기본적으로 설정된 타겟 우선순위
//실시간으로 타겟의 상태나 상황에 따라 우선도 기반으로 타겟이 변경될 수 있음..
public enum TargetPriority
{
    Closest,         // 거리가 가장 가까운 대상
    LowestHealth,    // 체력이 가장 적은 대상
    HighestThreat,   // 위협도가 가장 높은 대상
    StructureOnly,   // 기물(방어타워, 건물 등)만 최우선으로 노리는 대상
    BossOnly,        // 보스만 최우선으로 노리는 대상
    HitEntity,       // 자신을 공격한 대상 (반격)

}

// 맵에 존재하며 추적당할 수 있는 모든 객체가 가져야 할 인터페이스입니다.
public interface ITargetable
{
    Transform TargetTransform { get; }
    Faction TargetFaction { get; }

    bool IsAlive { get; }
    bool IsStructure { get; } // 기물 여부
    bool IsBoss { get; }      // 보스 여부
    bool IsForcedTarget { get; } // 강제 어그로(도발 등) 여부

    float CurrentHealth { get; }

    // 타겟이 사망/파괴될 때 발생해야 하는 이벤트입니다.
    event Action<ITargetable> OnDeath;
}