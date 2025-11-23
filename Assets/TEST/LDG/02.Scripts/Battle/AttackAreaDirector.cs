using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

//플레이어를 추적하는 적들에 대한 행동 로직 일부를 관리하는 클래스입니다.
//일정 거리 이내이며 공격을 못하는 적들의 상태를 관리

public class AttackAreaDirector
{
    public Dictionary<SectorType, AttackArea> attackArea = new Dictionary<SectorType, AttackArea>();

    public event Action<SectorType> onAreaAvailable; //해당 이벤트를 구독한 개체들에게 특정 구역에 자리가 남았다는 것을 알립니다.

    private readonly float checkInterval = 0.5f;

    private bool isGamePaused = false;

    public void SetArea(List<AttackArea> areaList)
    {
        //영역 별 셋팅 해주기
        foreach(var area in areaList)
        {
            attackArea.Add(area.sectorType, area);
        }
    }


    public void StartDirecting()
    {
        CheckAreaRoutine();
    }

    public void ChangeGameState(bool isGamePaused)
    {
        this.isGamePaused = isGamePaused;
    }

    public void CheckArea()
    {
        //현재 딕셔너리 내 영역 체크하는 기능
    }

    public async UniTaskVoid CheckAreaRoutine()
    {
        await UniTask.Delay(100);

        while (true)
        {
            //게임이 일시정지 상태인 경우 무한 대기
            await UniTask.WaitUntil(() => isGamePaused);

            await UniTask.WaitForSeconds(checkInterval);
            CheckArea();
        }
    }



}



public enum SectorType
{
    Forward = 0,
    Backward = 1,
    Left = 2,
    Right = 3,
}
