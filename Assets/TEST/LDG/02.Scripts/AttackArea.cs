using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;

public class AttackArea : MonoBehaviour
{
    [SerializeField ]private SectorType sectorType;
    public SectorType SectorType => sectorType;

    public readonly int maxAttackers = 3; //상위 등급 개체는 포함하지 않음
    public int CurrentCount => enemyInArea.Count;

    public Dictionary<int, Enemy> enemyInArea = new Dictionary<int, Enemy>();
    public List<Enemy> currentEnemyInfo = new List<Enemy>();



    public event Action<bool> onAttackable; //영역 내에 존재하는 적들에게만 보내는 이벤트(공격 가능 여부 전달)

    public bool RequestAttackArea(Enemy enemy)
    {
        //현재 공격 가능 영역에 충분한 적이 있는 경우
        return false;
    }

    public void EnterArea(Enemy enemy)
    {
        //onAttackable?.Invoke(true);
        //Debug.Log("Sector : "+sectorType + ", " + CurrentCount);
        enemyInArea.Add(enemy.gameObject.GetInstanceID(), enemy);
        currentEnemyInfo.Add(enemy);
    }

    //영역 내에서 사망했을 경우 혹은 영역 내에서 벗어난 경우
    public void ExitArea(int enemyID)
    {
        //currentEnemyInfo.Remove(enemyInArea[enemyID]);

        if (enemyInArea.Remove(enemyID))
        {   
            //Debug.Log("Sector : " + sectorType + ", Exit , " + CurrentCount);
        }
    }

    public void Reset()
    {
        //현재 영역(딕셔너리) 내에 있는 적이 있다면 초기화 시키기
        enemyInArea.Clear();
    }

    public Enemy CheckEnemy(int id)
    {
        return enemyInArea.TryGetValue(id, out Enemy enemy) ? enemy : null;
    }


}