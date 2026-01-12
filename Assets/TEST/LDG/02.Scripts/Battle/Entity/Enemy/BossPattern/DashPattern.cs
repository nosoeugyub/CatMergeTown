using UnityEngine;

[CreateAssetMenu(fileName = "BossPattern", menuName = "BattleData/BossPattern/Dash")]
public class DashPatternSO : BossPatternSO
{
    public float dashSpeed = 20f;
    private float _timer;
    private Vector3 dashDirection;

    private TelegraphVisualizer visualizer;

    public override bool CanExecute(Enemy context)
    {
        if(context.CanAttack)
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    public override bool CanExecute(Enemy context)
    {
        //현재 상태 변화 무시 플래그에 걸린다면 패스 아니라면 무시
        //if (stateChangeIgnoreFlags == 적의 현재 상태)
        //return true;            
        //else
        //return false;
    
        return true;
    }

    public override void Enter(Enemy context)
    {
        IsFinished = false;
        _timer = 0f;

        // 1. 돌진 위치 방향 설정
        dashDirection = (context.Target.position - context.transform.position).normalized;

        //풀링된 곳에서 가져오기
        visualizer = ObjectPool.Instance.GetObjectFromPool(telegraphData.effectPrefabName).GetComponent<TelegraphVisualizer>();
        visualizer.gameObject.SetActive(true);
        visualizer.Initialize(telegraphData, telegraphData.rotationOffset, context.transform, context.Target);


    }

    public override void Execute(Enemy context)
    {
        _timer += Time.deltaTime;

        if (_timer < telegraphData.duration)
        {
            // 대기 시간: 데칼 가시성 유지 및 기 모으는 연출
            return;
        }

        // 3. 실제 돌진 로직
        context.transform.position += dashDirection * dashSpeed * Time.deltaTime;

        // 도착 여부 확인
        if (_timer >= duration)
        {
            IsFinished = true;
        }
    }

    public override void Exit(Enemy context)
    {
        // 4. 정리 작업
        Debug.Log($"{patternName} 패턴 종료");
    }

    public override bool ShouldIgnoreState()
    {
        // 죽는 상태를 제외하고 패턴 도중 상태 전환을 막으려면 true 반환
        return !IsFinished;
    }
}