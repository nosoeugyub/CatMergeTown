using UnityEngine;

public class RangedEnemy : Enemy, IFireData
{

    //Enemy클래스 내의 Awake에서 적 정보 초기화를 진행해서 여기에서 한번 더 변경해도 괜찮을 것 같음

    protected override void RefreshWeaponStats()
    {
        // 1. 부모의 기본 스태트 갱신(공격력, 사거리, 쿨타임) 실행
        base.RefreshWeaponStats();

        // 2. 원거리 무기 전용 설정 (FireData 및 레이어 할당)
        if (CurrentWeapon != null)
        {
            CurrentWeapon.SetFireData(this);

            // attackableLayer는 부모 혹은 상위 클래스에 정의되어 있다고 가정합니다.
            CurrentWeapon.SetTargetLayer(attackableLayer);
        }
    }

    // 발사 지점 및 방향 계산 (직사)
    public void GetAimingData(out Vector3 firePoint, out Vector3 direction)
    {
        // 머리 위 혹은 총구 위치 보정 (예: 높이 1f)
        firePoint = transform.position + Vector3.up;
        direction = transform.forward;

        if (Target != null)
        {
            // 타겟 방향으로 좀 더 정확하게 보정하고 싶다면:
            direction = (Target.position + Vector3.up - firePoint).normalized;
        }
    }

    // 곡사 병기용 데이터 계산
    public void GetCurveData(out Vector3 firePoint, out Vector3 targetPoint, out Vector3 middlePoint)
    {
        firePoint = transform.position + Vector3.up;

        if (Target != null)
        {
            targetPoint = Target.position + Vector3.up;
            // 포물선 정점: 시작과 끝의 중간 지점에서 위로 10만큼 높게 설정
            middlePoint = (firePoint + targetPoint) / 2 + Vector3.up * 10f;
        }
        else
        {
            targetPoint = firePoint + transform.forward * 5f;
            middlePoint = (firePoint + targetPoint) / 2 + Vector3.up * 5f;
        }
    }

    //public void GetAimingData(out Vector3 firePoint, out Vector3 direction)
    //{
    //    firePoint = transform.position + new Vector3(0, 1, 0);
    //    direction = transform.forward;
    //}

    //public void GetCurveData(out Vector3 firePoint, out Vector3 targetPoint, out Vector3 middlePoint)
    //{
    //    firePoint = transform.position + Vector3.up;
    //    targetPoint = Target.position + Vector3.up;
    //    middlePoint = (firePoint + targetPoint) / 2 + Vector3.up * 10f;
    //}
}