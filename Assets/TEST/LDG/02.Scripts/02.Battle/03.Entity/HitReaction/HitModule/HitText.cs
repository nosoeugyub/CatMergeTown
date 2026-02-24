using UnityEngine;
using static GlobalEnum;

[RequireComponent(typeof(EntityAnchorHandler))]
public class HitText : MonoBehaviour
{
    // 필수는 아니지만 있으면 더 정확한 위치를 가져옴
    private IGetAnchorPosition anchor;

    [Header("Settings")]
    [SerializeField] private float stackResetTime = 0.5f; // 이 시간 지나면 카운트 초기화
    [SerializeField] private float heightOffset = 2.0f;   // 앵커 없을 때 기본 높이

    // 내부 상태 변수
    private int _currentStack = 0;
    private float _lastHitTime = -999f; // 처음엔 무조건 0부터 시작하도록


    private void Awake()
    {
        anchor = GetComponent<IGetAnchorPosition>();
    }

    public void ShowDamageText(float damage, bool isCritical = false, bool isEnemyHit = false) //적과 플레이어 구분은 향후 필요에 따라 활용
    {
        // 1. 위치 결정
        Vector3 spawnPos;
        if (anchor != null)
        {
            spawnPos = anchor.GetRandomAnchorPosition();
        }
        else
        {
            spawnPos = transform.position + Vector3.up * heightOffset;
        }

        // 2. 스택(오프셋 인덱스) 관리 로직
        // 마지막 피격 이후 일정 시간이 지났으면 카운트 리셋
        if (Time.time - _lastHitTime > stackResetTime)
        {
            _currentStack = 0;
        }
        else
        {
            _currentStack++;
        }

        // 마지막 피격 시간 갱신
        _lastHitTime = Time.time;

        Color textColor = isCritical ? Color.yellow : Color.white;

        PopupTextPoolManager.Instance.SpawnText(
            damage.ToString("F1"),
            spawnPos,
            textColor,
            _currentStack);
    }
}