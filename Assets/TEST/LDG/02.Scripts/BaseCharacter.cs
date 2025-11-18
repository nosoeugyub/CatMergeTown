using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public abstract class BaseCharacter : MonoBehaviour
{
    protected StateMachine<BaseCharacter> stateMachine;
    public StateMachine<BaseCharacter> StateMachine => stateMachine;

    private Animator animator;
    public Animator CharacterAnimator => animator;

    //기본 셋팅으로 설정하여 추후 캐릭터 별 변경 필요
    private CharacterStatus status = new CharacterStatus();
    public CharacterStatus Status => status;

    /// <summary>
    /// 애니메이터 적용
    /// </summary>
    protected virtual void Awake()
    { 
       animator = GetComponent<Animator>();
    }

    protected virtual void Start()
    {
        
    }

    protected virtual void Update()
    {

    }

    protected virtual void Initialize(CharacterStatus status)
    {
        this.status = status;
        //기타 초기 셋팅할것 추가
    }

    public void PlayAnimation(string name)
    {
        animator.Play(name);
    }

    public void AnimSetTrigger(string name)
    {
        animator.SetTrigger(name);
    }

    public abstract void Move();

    public abstract void Die();

   
}
