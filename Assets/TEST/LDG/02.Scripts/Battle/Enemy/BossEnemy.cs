
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class BossEnemy : Enemy
{
    //보스 전용 기능
    //특수 공격, 체력 바 띄워주기
    //추적 우선도 적용
    //보상을 줘야함(단순 경험치 외 아이템 드랍)

    //특수 공격 종류(공격 패턴을 단순 랜덤이 아닌 특정 데이터(플레이어 위치, 체력 등등)를 이용한 확률 기반으로)
    //특정 범위 공격(좀 더 범용적으로 사용 가능하도록)
    //돌진


    //공격 상태가 되었을 때 패턴 매니저가 패턴을 선택하고 실행
    private BossPatternHandler bossPatternHandler; //보스 패턴 관리자
    private BossPatternSO selectedPattern = null; //현재 실행 중인 패턴

    protected override void Awake()
    {
        base.Awake();

        bossPatternHandler = GetComponent<BossPatternHandler>();

    }

    protected override void UpdateAI()
    {
        //선택된 패턴이 있고, 해당 패턴을 무시할 상태가 아니거나 죽은 상태일 경우 상태머신을 업데이트 합니다.)\
        if(selectedPattern != null)
        {
            if (selectedPattern.ShouldIgnoreState() == false || isDead)
            {
                base.UpdateAI();
            }
            else
            {
                selectedPattern.Execute(this); //패턴 실행
            }
        }
        else
        {
            base.UpdateAI();
        }
    }

    public override void Attack()
    {
        //현재 상황을 고려해 적절한 패턴을 선택하라고 패턴핸들러에 명령 
        selectedPattern = bossPatternHandler.SelectBestPattern(this); //조건 및 패턴 별 우선도를 고려해 패턴 선정

        selectedPattern?.Enter(this); //선택된 패턴이 있으면 실행
    }



}
