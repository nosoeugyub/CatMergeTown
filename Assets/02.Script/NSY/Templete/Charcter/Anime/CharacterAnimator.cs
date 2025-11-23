using UnityEngine;
using static Utill_Eum;
[RequireComponent(typeof(Animator))] // 이 스크립트는 항상 Animator와 함께 있어야 함
public class CharacterAnimator : MonoBehaviour
{
    public Character character;
    private Animator animator;
    public Animator Animator => animator;
    private readonly int speedHash = Animator.StringToHash("Blend"); // "Speed" 파라미터 이름은 그대로 사용
    [SerializeField] private Transform _handTransform;
    public Transform HandTransform => _handTransform;
    private void Awake()
    {
        animator = GetComponent<Animator>();
    }
    /// <summary>
    /// Enum 값을 받아 블렌드 트리의 상태를 변경합니다.
    /// </summary>
    /// <param name="state">재생할 애니메이션 상태 Enum</param>
    public void ChangeState(CharacterAnimState state)
    {
        switch (state)
        {
            case CharacterAnimState.WalkCarriage:
                ///  animator.speed = 1.5f;
                break;
            case CharacterAnimState.CarrageJuice_Walk:
                animator.speed = 1.55f;
                break;
            default:
                animator.speed = 1.05f;
                break;
        }
        // Enum 값을 float으로 변환하여 SetFloat에 전달합니다.
        // 예: CharacterAnimState.Walk -> 1.0f
        animator.SetFloat(speedHash, (float)state);
    }
    /// <summary>
    /// 블렌드 트리에 포함되지 않은 일회성 애니메이션(예: 점프, 피격)을 위한 함수.
    /// 이 함수는 그대로 유지하여 유연성을 확보합니다.
    /// </summary>
    public void SetTrigger(string triggerName)
    {
        animator.SetTrigger(triggerName);
    }
    //애니메이션이벤트
    public void Character_Stack()
    {
        character.kickStack();
    }
    public void Character_KickSound()
    {
        character.Kick_Sound();
    }
}