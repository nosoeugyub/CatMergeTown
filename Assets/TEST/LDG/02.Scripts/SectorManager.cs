
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SectorManager
{
    //영역내에 들어온 적들에 대한 딕셔너리 필요
    private Dictionary<int, Enemy> detectedEnemies = new Dictionary<int, Enemy>();
    //각 섹터 타입 별 공격 영역 딕셔너리
    private Dictionary<SectorType, AttackArea> attackAreas = new Dictionary<SectorType, AttackArea>();
    //각 적이 어떤 AttackArea에 속해있는지 매핑된 딕셔너리
    private Dictionary<int, AttackArea> enemyAreaInfo = new Dictionary<int, AttackArea>();
    //대기 상태의 적들에 대한 딕셔너리
    private Dictionary<int, Enemy> currentWaitEnemies = new Dictionary<int, Enemy>();

    private List<Enemy> _activeAttackers = new List<Enemy>();


    /// <summary>
    /// 전체 감지된 적들의 목록입니다. (적 ID(int) -> 적 컴포넌트(Enemy))
    /// 읽기 전용으로 제공됩니다.
    /// </summary>
    public IReadOnlyDictionary<int, Enemy> DetectedEnemies => detectedEnemies;

    /// <summary>
    /// 모든 섹터 타입별 AttackArea 정보입니다.
    /// 읽기 전용으로 제공됩니다.
    /// </summary>
    public IReadOnlyDictionary<SectorType, AttackArea> AttackAreas => attackAreas;

    /// <summary>
    /// 현재 각 적(ID)이 어떤 AttackArea에 속해 있는지 매핑된 정보입니다.
    /// 읽기 전용으로 제공됩니다.
    /// </summary>
    public IReadOnlyDictionary<int, AttackArea> EnemyAreaInfoMap => enemyAreaInfo;

    /// <summary>
    /// 현재 대기 상태의 적의 수
    /// </summary>
    public IReadOnlyDictionary<int, Enemy> CurrentWaitEnemies => currentWaitEnemies;


    public SectorManager(List<AttackArea> areaList)
    {
        SetArea(areaList);
    }

    public void SetArea(List<AttackArea> areaList)
    {
        //영역 별 셋팅 해주기
        foreach (var area in areaList)
        {
            attackAreas.Add(area.SectorType, area);
        }
    }

    //비활성화된 적들을 체크하여 딕셔너리에서 제거
    public void ClearDisableEnemies()
    {
        List<int> keysToRemove = new List<int>();

        foreach (var pair in detectedEnemies)
        {
            if (pair.Value == null || !pair.Value.gameObject.activeInHierarchy)
            {
                keysToRemove.Add(pair.Key);
            }
        }

        foreach (var key in keysToRemove)
        {
            RemoveEnemy(key);
        }
    }
    //Exit 메서드 호출 및 새로고침시 이중 호출 방지용 제거 메서드(단일)
    public void RemoveEnemy(int id)
    {
        if (detectedEnemies.Remove(id))
        {
            // 맵을 통해 해당 적이 있던 구역을 즉시 찾음 (반복문 불필요)
            if (enemyAreaInfo.TryGetValue(id, out AttackArea area))
            {
                area.ExitArea(id);
                enemyAreaInfo.Remove(id); // 맵에서도 삭제
            }
            else
            {
                currentWaitEnemies.Remove(id);
            }
            //Debug.Log($"Enemy Removed: {id}");
        }
    }

    public void RemoveFromArea(int id)
    {
        if (enemyAreaInfo.TryGetValue(id, out AttackArea area))
        {
            area.ExitArea(id);
            enemyAreaInfo.Remove(id); // 맵에서도 삭제
        }
    }

    public void InsertToArea(int id, Enemy enemy, SectorType sectorType)
    {
        if (attackAreas.TryGetValue(sectorType, out AttackArea targetArea))
        {
            targetArea.EnterArea(enemy);

            if (enemyAreaInfo.ContainsKey(id))
            {
                enemyAreaInfo[id] = targetArea; // 이미 있으면 갱신 (안전장치)
            }
            else
            {
                enemyAreaInfo.Add(id, targetArea); // 없으면 추가
            }
        }
    }



    //적의 위치에 따라 섹터 타입을 갱신(섹터 타입이 변경될 수 있음)
    public void RefreshAttackArea()
    {
        var enemyIds = detectedEnemies.Keys.ToList();

        foreach (var id in enemyIds)
        {
            Enemy enemy = detectedEnemies[id];

            if (enemy.CanAttack) continue; //공격권을 가지고 있는 적은 패스

            SectorType sectorType = SectorType.Wait;
          
            //현재 딕셔너리에 적이 존재하는지 확인
            if (enemyAreaInfo.ContainsKey(id))
            {
                sectorType = GetSectorType(enemy.transform.position, enemyAreaInfo[id].SectorType);

                SectorType currentSector = enemyAreaInfo[id].SectorType;

                //공격가능 섹터에서 대기 섹터로 이동
                if(sectorType == SectorType.Wait)
                {
                    RemoveFromArea(id);

                    currentWaitEnemies.Add(id, enemy);
                }
                //현재 섹터에서 다른 공격 섹터로 이동
                else if (currentSector != sectorType)
                    {
                    RemoveFromArea(id);

                    InsertToArea(id, enemy, sectorType);
                }
            }
            else
            {
                //대기 섹터에서 공격 가능 섹터로 이동
                if(sectorType != SectorType.Wait)
                {
                    currentWaitEnemies.Remove(id);

                    InsertToArea(id, enemy, sectorType);
                }
            }

        }
    }

    //현재 적의 위치 중 가장 근처에 있는 섹터 타입 반환
    public SectorType GetSectorType(Vector3 enemyPosition, SectorType currentSector)
    {
        //현재 위치에서 제일 근방의 섹터로 안내
         float minDistance = 100f;
        SectorType bestSector = SectorType.Wait;

       
        foreach (var sectorArea in attackAreas)
        {
            SectorType checkSector = sectorArea.Key;
            AttackArea area = sectorArea.Value;


            //거리 비교 후 거리가 더 짧을 경우 현재 거리 및 섹터 구역 갱신
            int currentCount = area.CurrentCount;

            //현재섹터에 이미 들어가있는 경우 제외
            if (checkSector == currentSector)
            {
                currentCount--;
            }

            if (currentCount >= area.maxAttackers) continue;

            float checkDistance = (area.transform.position - enemyPosition).sqrMagnitude;
            
            if(checkSector == currentSector)
            {
                //근처 섹터와의 거리가 거의 비슷하기 때문에 현재 섹터에 거리에 대한 가산점을 줌
                //다른 섹터로 전환하는 문제 방지
                checkDistance *= 0.7f;
            }
            if (checkDistance < minDistance)
            {
                minDistance = checkDistance;
                bestSector = checkSector;
            }

        }
        return bestSector;
    }

    public void UpdateAtiveAttackers()
    {
        foreach(var area in attackAreas.Values)
        {
            // 해당 구역에 인원이 없으면 패스
            if (area.CurrentCount <= 0) continue;

            // 구역 내의 적들을 순회
            foreach (var enemy in area.enemyInArea.Values)
            {
               _activeAttackers.Add(enemy);
            }


        }
    }


    public void EnemyEnter(Enemy enemy)
    {
        if (enemy != null)
        {
            int enemyID = enemy.gameObject.GetInstanceID();

            if (!detectedEnemies.ContainsKey(enemyID))
                detectedEnemies.Add(enemyID, enemy);

            SectorType sectorType = GetSectorType(enemy.transform.position, SectorType.Wait);

            if (sectorType == SectorType.Wait)
            {
                if (!currentWaitEnemies.ContainsKey(enemyID))
                    currentWaitEnemies.Add(enemyID, enemy);
            }
            else
            {
                InsertToArea(enemyID, enemy, sectorType);
            }

            
        }
    }

    public void EnemyExit(Enemy enemy)
    {
        if (enemy != null)
        {
            int enemyID = enemy.gameObject.GetInstanceID();
            RemoveEnemy(enemyID);
            
            //사망처리가 아니라 단순 범위만 벗어난 경우 추적명령
            if (enemy.gameObject.activeInHierarchy)
            {
                enemy.ChaseTarget(enemy.Target);
            }

        }
    }


}