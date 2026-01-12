using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class BossPatternHandler : MonoBehaviour
{
    // 보스가 가질 수 있는 모든 패턴 (인스펙터에서 할당하거나 초기화 시 주입)
    [SerializeField] private List<BossPatternSO> _bossPatterns = new List<BossPatternSO>();

    /// <summary>
    /// 현재 상황에서 실행 가능한 가장 우선순위가 높은 패턴을 반환합니다.
    /// </summary>
    public BossPatternSO SelectBestPattern(Enemy boss)
    {
        BossPatternSO bestPattern = null;
        int maxPriority = int.MinValue;

        for (int i = 0; i < _bossPatterns.Count; i++)
        {
            var pattern = _bossPatterns[i];

            if (pattern.CanExecute(boss))
            {
                // 리스트에 담지 않고 즉시 최고 우선순위 비교
                if (pattern.PatternPriority > maxPriority)
                {
                    maxPriority = pattern.PatternPriority;
                    bestPattern = pattern;
                }
            }
        }

        return bestPattern;
    }

    public void StopPattern()
    {
        //강제로 패턴을 종료해야 하는 경우

    }
}