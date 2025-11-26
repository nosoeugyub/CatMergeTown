using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;

//플레이어를 추적하는 적들에 대한 행동 로직 일부를 관리하는 클래스입니다.
//일정 거리 이내이며 공격을 못하는 적들의 상태를 관리

[System.Serializable]
public class AttackAreaDirector
{
    private EnemyDetector enemyDectector;
    private SectorManager sectorManager;

    private readonly float checkInterval = 0.5f;
    private bool isGamePaused = false;

    public AttackAreaDirector(EnemyDetector enemyDectector)
    {
        this.enemyDectector = enemyDectector;
        sectorManager = new SectorManager((List<AttackArea>)enemyDectector.AreaList);
    }


    public void StartDirecting()
    {
        enemyDectector.onEnemyDetected += sectorManager.EnemyEnter;
        enemyDectector.onEnemyDisappear += sectorManager.EnemyExit;


        CheckAreaRoutine().Forget(); //비동기 메서드 호출
    }

    public void StopDirecting()
    {
        enemyDectector.onEnemyDetected -= sectorManager.EnemyEnter;
        enemyDectector.onEnemyDisappear -= sectorManager.EnemyExit;
    }

    public void ChangeGameState(bool isGamePaused)
    {
        this.isGamePaused = isGamePaused;
    }

    public void CheckArea()
    {
        sectorManager.ClearDisableEnemies();
        sectorManager.RefreshAttackArea();

        ReAssignAttackers();
    }

    public void ReAssignAttackers()
    {
        foreach(var attackArea in sectorManager.AttackAreas)
        {
               foreach(var enemy in attackArea.Value.enemyInArea.Values)
                {
                    Debug.Log("attack 활성화");
                    AssignAttack(enemy);
                }
        }

        foreach(var waitEnemy in sectorManager.CurrentWaitEnemies.Values)
        {
            RevokeAttack(waitEnemy);
        }

    }

    private void UpdateAttackers()
    {
        //감지하는 곳에서 범위가 멀어진 적이 있는지 체크


    }


    public void AssignAttack(Enemy enemy)
    {
        enemy.SetAttackPermission(true);
    }
    public void RevokeAttack(Enemy enemy)
    {
        enemy.SetAttackPermission(false);
    }


    public async UniTaskVoid CheckAreaRoutine()
    {
        await UniTask.Delay(100);

        while (true)
        {
            //게임이 일시정지 상태인 경우 무한 대기
            await UniTask.WaitWhile(() => isGamePaused);

            await UniTask.WaitForSeconds(checkInterval);
            CheckArea();
        }
    }



}



public enum SectorType
{
    Front = 0,
    Back = 1,
    Left = 2,
    Right = 3,

    Wait = 100,
}
