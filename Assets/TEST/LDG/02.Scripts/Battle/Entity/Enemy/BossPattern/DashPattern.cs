using UnityEngine;

[CreateAssetMenu(fileName = "BossPattern", menuName = "BattleData/BossPattern/Dash")]
public class DashPatternSO : BossPatternSO
{
    public float dashSpeed = 20f;
    public GameObject decalPrefab; // 데칼 프리팹

    private float _timer;
    private Vector3 _targetPos;
    private GameObject _currentDecal;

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

        // 1. 돌진 위치 설정 (플레이어 방향 등)
        _targetPos = context.Target.position;

        // 2. 데칼 생성 및 방향 설정
        if (decalPrefab != null)
        {
            _currentDecal = Instantiate(decalPrefab, context.transform.position, Quaternion.identity);
            // 데칼 크기나 방향 조절 로직 추가
        }
    }

    public override void Execute(Enemy context)
    {
        _timer += Time.deltaTime;

        if (_timer < preparationTime)
        {
            // 대기 시간: 데칼 가시성 유지 및 기 모으는 연출
            return;
        }

        // 3. 실제 돌진 로직
        //context.transform.position = Vector3.MoveTowards(
        //    context.transform.position,
        //    _targetPos,
        //    dashSpeed * Time.deltaTime
        //);

        // 도착 여부 확인
        //if (Vector3.Distance(context.transform.position, _targetPos) < 0.1f)
        //{
        //    IsFinished = true;
        //}
    }

    public override void Exit(Enemy context)
    {
        // 4. 정리 작업
        if (_currentDecal != null) Destroy(_currentDecal);
        Debug.Log($"{patternName} 패턴 종료");
    }

    public override bool ShouldIgnoreState()
    {
        // 죽는 상태를 제외하고 패턴 도중 상태 전환을 막으려면 true 반환
        return !IsFinished;
    }
}