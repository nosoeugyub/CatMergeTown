using UnityEngine;


//패턴 당 무시하는 상태 변화 플래그
[System.Flags]
public enum StateChangeIgnore
{
    None = 0,
    LeaveAttackRange = 1 << 0, // 공격 범위 이탈
    Hit = 1 << 1, // 피격
    ChaseFail = 1 << 2, // 추적 실패
    PhaseChange = 1 << 3, // 페이즈 전환 요청
    All = ~0
}



// 추상 클래스로 선언하여 실제 패턴들이 이를 상속받게 합니다.
public abstract class BossPatternSO : ScriptableObject
{
    [Header("Pattern Settings")]
    public string patternName;

    /// <summary>
    /// 패턴 실행 우선도(높을수록 우선 실행됩니다.)
    /// </summary>
    [field : SerializeField] public int PatternPriority { get; private set; } 
    /// <summary>
    /// 대기 시간(공격 전 해당 시간 동안 공격할 범위를 표시해줍니다.)
    /// </summary>
    public float duration = 3f; //총 수행 시간

    public TelegraphData telegraphData; //공격 범위 표시

    public GameObject AttackEffectObj; //공격 시 보여주는 이펙트 오브젝트

    public int damage;


    /// <summary>
    /// 무시할 상태 변화 플래그 설정
    /// </summary>
    public StateChangeIgnore stateChangeIgnoreFlags = StateChangeIgnore.None; // 상태 변화 무시 플래그


    // 패턴 종료 여부를 확인하기 위한 프로퍼티
    public bool IsFinished { get; protected set; }

    // 인터페이스의 메서드들을 추상 메서드로 정의
    public abstract void Enter(Enemy context);
    public abstract void Execute(Enemy context);
    public abstract void Exit(Enemy context);

    // 상태 변화 무시 플래그체크(true : 무시, false : 무시 안함)
    public abstract bool ShouldIgnoreState();

    // 패턴 실행 가능 여부 확인
    public abstract bool CanExecute(Enemy context);

}