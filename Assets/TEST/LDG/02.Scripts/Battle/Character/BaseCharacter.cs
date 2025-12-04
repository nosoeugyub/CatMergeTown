using System.Collections;
using System.Collections.Generic;
using UnityEngine;


public abstract class BaseCharacter : MonoBehaviour
{
    protected Animator animator;
    public Animator CharacterAnimator => animator;

    //기본 셋팅으로 설정하여 추후 캐릭터 별 변경 필요
    [SerializeField] private CharacterDataSO characterData;
    public CharacterStats Status => characterData.GetStat();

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

    protected virtual void OnEnable()
    {

    }

    protected virtual void OnDisable()
    {

    }

    protected virtual void Update()
    {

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
