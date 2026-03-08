using System.Collections.Generic;
using UnityEngine;
using static GlobalEnum;

[RegisterService(priority: 4)]
public class EnemyConditionChecker
{
    private List<ActiveCondition> activeConditions = new List<ActiveCondition>();


    private void AddConditionInternal(IConditionListener target, EnemyCondition type, float duration)
    {
        bool wasActive = HasActiveCondition(target, type, -1);

        activeConditions.Add(new ActiveCondition
        {
            Target = target,
            Type = type,
            RemainingTime = duration
        });

        if (!wasActive)
        {
            target.GetCondition(type);
        }
    }

    public void ApplyTimedCondition(IConditionListener target, EnemyCondition type, float duration)
    {
        AddConditionInternal(target, type, duration);
    }

    public void ApplyPermanentCondition(IConditionListener target, EnemyCondition type)
    {
        // float.PositiveInfinity는 수학적 무한대를 의미합니다.
        AddConditionInternal(target, type, float.PositiveInfinity);
    }


    public void RemoveConditionInstant(IConditionListener target, EnemyCondition type)
    {
        // 타이머 리스트에서도 해당 타입의 모든 효과 제거 (강제 정화)
        //ClearTimedConditions(target, type);
        target.LoseCondition(type);
    }

    // [핵심 최적화] 리스트 삭제 시 배열 복사(Shift)를 막는 함수
    private void RemoveAtSwap(int index)
    {
        int lastIndex = activeConditions.Count - 1;

        // 지울 녀석 자리에 맨 뒷녀석을 덮어씌움
        activeConditions[index] = activeConditions[lastIndex];

        // 맨 뒷녀석을 삭제 (이건 비용이 0에 가까움)
        activeConditions.RemoveAt(lastIndex);
    }

    // (수정됨) 중첩 체크 시, '지금 지우려는 녀석(selfIndex)'은 제외하고 찾아야 함
    private bool HasActiveCondition(IConditionListener target, EnemyCondition type, int skipIndex)
    {
        for (int i = 0; i < activeConditions.Count; i++)
        {
            // 지금 지우려는 녀석은 건너뜀
            if (i == skipIndex) continue;

            if (activeConditions[i].Target == target && activeConditions[i].Type == type)
            {
                return true;
            }
        }
        return false;
    }


    public void UpdateConditions()
    {
        int count = activeConditions.Count;

        for (int i = 0; i < count; i++)
        {
            ActiveCondition active = activeConditions[i];

            // 1. 타겟(적)이 죽거나 사라졌으면 리스트에서 정리
            if (active.Target == null || (active.Target as Object) == null)
            {
                RemoveAtSwap(i); // 최적화된 삭제
                i--; count--;    // 인덱스 조정
                continue;
            }

            // 2. 시간 감소
            active.RemainingTime -= Time.deltaTime;

            // 3. 시간이 다 되었다면?
            if (active.RemainingTime <= 0)
            {
                // 중첩 상태 체크
                if (!HasActiveCondition(active.Target, active.Type, i)) // i번째는 제외하고 검색
                {
                    active.Target.LoseCondition(active.Type);
                }

                RemoveAtSwap(i); // 최적화된 삭제
                i--; count--;    // 인덱스 조정
            }
        }

    }


}

    [System.Serializable]
    public class ActiveCondition
    {
        public IConditionListener Target; // 누가 걸렸는지
        public EnemyCondition Type;        // 무슨 상태인지
        public float RemainingTime;    // 남은 시간
    }
