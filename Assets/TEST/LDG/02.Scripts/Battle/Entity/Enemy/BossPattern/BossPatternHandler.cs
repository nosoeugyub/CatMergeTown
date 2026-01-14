using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class BossPatternHandler : MonoBehaviour
{
    [SerializeField] private List<BossAttackPatternSO> _bossPatterns = new List<BossAttackPatternSO>();

    private BossPatternState _currentState; // 현재 실행 중인 패턴의 '상태' 객체
    public BossAttackPatternSO SelectBestPattern(Enemy boss)
    {
        BossAttackPatternSO bestPattern = null;
        int maxPriority = int.MinValue;

        foreach (var pattern in _bossPatterns)
        {
            // 1. 기본 실행 조건 체크 (사거리, 쿨타임 등)
            if (!pattern.CanExecute(boss)) continue;

            // 2. 상태 무시 조건 체크 (ShouldIgnoreState)
            // 보스가 특정 상태(CC기 등)일 때, 이 패턴이 그것을 무시하고 실행 가능한지 확인
            if (!CheckStateCondition(boss, pattern)) continue;

            // 3. 우선순위 비교
            if (pattern.PatternPriority > maxPriority)
            {
                maxPriority = pattern.PatternPriority;
                bestPattern = pattern;
            }
        }

        return bestPattern;
    }

    /// <summary>
    /// 보스의 현재 상태와 패턴의 무시 플래그를 대조
    /// </summary>
    private bool CheckStateCondition(Enemy boss, BossAttackPatternSO pattern)
    {
        // 예시 로직: 보스가 '행동 불가' 상태인데, 패턴이 이를 무시하도록 설정되지 않았다면 false 반환
        // if (boss.IsCCApplied && !pattern.ShouldIgnoreState()) return false;

        // 여기서는 기본적으로 true를 반환하며, 필요에 따라 보스의 상태 변수와 연동하시면 됩니다.
        return true;
    }
}