using RPGStatSystem;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GlobalEnum;

public class EnemyEntityManager : MonoBehaviour
{

    [Header("Merge Settings")]
    [SerializeField] private float mergeCheckInterval = 0.5f;
    [SerializeField] private float mergeRadius = 1.8f;
    [SerializeField] private int requiredMergeCount = 8;

    private Dictionary<EnemyType, List<Enemy>> enemyGroups = new Dictionary<EnemyType, List<Enemy>>();
    private float lastCheckTime;

    private void OnEnable()
    {
        // 이벤트 구독
        BattleEventBus.Instance.Subscribe<EnemyMergeEvent>(Merge);

        foreach (EnemyType type in System.Enum.GetValues(typeof(EnemyType)))
            enemyGroups[type] = new List<Enemy>();
    }

    private void OnDisable()
    {
        // 이벤트 구독 해제
        BattleEventBus.Instance.Unsubscribe<EnemyMergeEvent>(Merge);
    }

    private void Update()
    {
        if (Time.time >= lastCheckTime + mergeCheckInterval)
        {
            CheckAndMergeByTypes();
            lastCheckTime = Time.time;
        }
    }

    #region 적 등록 및 해제
    public void RegisterEnemy(Enemy enemy)
    {
        if (!enemyGroups[enemy.enemyType].Contains(enemy))
            enemyGroups[enemy.enemyType].Add(enemy);
    }

    public void UnregisterEnemy(Enemy enemy)
    {
        if (enemyGroups.ContainsKey(enemy.enemyType))
            enemyGroups[enemy.enemyType].Remove(enemy);
    }
    #endregion

    private void CheckAndMergeByTypes()
    {
        foreach (var group in enemyGroups)
        {
            if (group.Key == EnemyType.Boss) continue; // 보스는 합체 제외

            var enemies = group.Value;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy current = enemies[i];
                if (current == null || !current.gameObject.activeInHierarchy) continue;

                // 1. 주변 같은 타입의 적 탐색
                var neighbors = GetNearbySameTypeEnemies(current, enemies, mergeRadius);

                if (neighbors.Count >= requiredMergeCount)
                {
                    // 2. 이벤트 발행 (주변 적들을 미리 비활성화 처리 후 발행)
                    int count = neighbors.Count;

                    // 재료가 되는 적들 처리 (대장 제외)
                    for (int j = 1; j < neighbors.Count; j++)
                    {
                        Enemy material = neighbors[j];
                        material.gameObject.SetActive(false); // 오브젝트 풀 반환
                        UnregisterEnemy(material);
                    }

                    // 3. 합체 이벤트 발행
                    BattleEventBus.Instance.Publish(new EnemyMergeEvent(current, current.enemyType, count));
                    break;
                }
            }
        }
    }

    // 실제 합체 로직 처리 (Event Handler)
    public void Merge(EnemyMergeEvent mergeEvent)
    {
        Enemy baseEnemy = mergeEvent.enemyBase;
        int count = mergeEvent.mergeCount;

        // [연출] 빨려 들어가는 연출이나 이펙트 실행 가능
        Debug.Log($"[Merge Event] {mergeEvent.type} 타입 {count}마리 합체 시작!");

        // 1. 능력치 강화 (RPGStatSystem 활용)
        // 예: 마릿수당 최대 체력 15% 보너스
        float hpBonus = baseEnemy.Stats.GetStatValue(StatType.MaxHealth) * (0.15f * count);
        baseEnemy.IncreaseCurrentStatus(StatType.MaxHealth, new StatModifier(hpBonus, StatModifierType.Flat, this));

        // 2. 크기 및 비주얼 변경
        float scaleMultiplier = 1f + (count * 0.1f);
        baseEnemy.transform.localScale *= scaleMultiplier;

        // 3. 타입 진화 (Normal -> Elite)
        if (mergeEvent.type == EnemyType.Normal)
        {
            // 여기서 스포너에게 "Elite" 생성을 요청하거나, 현재 개체를 엘리트로 변환
            Transform elitePos = baseEnemy.transform;

            // 만약 아예 새로운 개체로 교체하고 싶다면:
            // RequestEliteSpawn(elitePos.position);
            // baseEnemy.gameObject.SetActive(false);
        }

        // [VFX] 합체 완료 펑! 하는 이펙트
        // EffectManager.Instance.Play(baseEnemy.transform.position);
    }

    private List<Enemy> GetNearbySameTypeEnemies(Enemy center, List<Enemy> group, float radius)
    {
        List<Enemy> neighbors = new List<Enemy> { center };
        float sqrRadius = radius * radius;

        foreach (var other in group)
        {
            if (other == center) continue;
            if ((center.transform.position - other.transform.position).sqrMagnitude <= sqrRadius)
                neighbors.Add(other);
        }
        return neighbors;
    }
}