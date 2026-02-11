using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class AttackPatternHandler : MonoBehaviour
{
    [SerializeField] private List<AttackPatternSO> _attackPatterns = new List<AttackPatternSO>();

    private BossPatternState _currentState; // 현재 실행 중인 패턴의 '상태' 객체
    public AttackPatternSO SelectBestPattern(Enemy boss)
    {
        AttackPatternSO bestPattern = null;
        int maxPriority = int.MinValue;

        //셔플기능 추가
        var shuffledList = new List<AttackPatternSO>(_attackPatterns);
        ShufflePatterns(shuffledList);

        foreach (var pattern in shuffledList)
        {
            // 기본 실행 조건 체크
            if (!pattern.CanExecute(boss)) continue;

            // 상태 무시 조건 체크
            if (!CheckStateCondition(boss, pattern)) continue;

            // 우선순위 비교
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
    private bool CheckStateCondition(Enemy boss, AttackPatternSO pattern)
    {
        // 예시 로직: 보스가 '행동 불가' 상태인데, 패턴이 이를 무시하도록 설정되지 않았다면 false 반환
        // if (boss.IsCCApplied && !pattern.ShouldIgnoreState()) return false;

        // 여기서는 기본적으로 true를 반환하며, 필요에 따라 보스의 상태 변수와 연동하시면 됩니다.
        return true;
    }

    private void ShufflePatterns(List<AttackPatternSO> patterns)
    {
        for (int i = 0; i < patterns.Count; i++)
        {
            // 현재 인덱스(i)부터 마지막 인덱스 사이의 임의의 번호를 선택
            int randomIndex = UnityEngine.Random.Range(i, patterns.Count);

            // 현재 요소와 랜덤하게 선택된 요소를 스왑(Swap)
            AttackPatternSO temp = patterns[i];
            patterns[i] = patterns[randomIndex];
            patterns[randomIndex] = temp;
        }
    }


}