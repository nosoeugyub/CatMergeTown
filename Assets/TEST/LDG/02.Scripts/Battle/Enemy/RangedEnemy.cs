using UnityEngine;

public class RangedEnemy : Enemy, IFireData
{

    //Enemy클래스 내의 Awake에서 적 정보 초기화를 진행해서 여기에서 한번 더 변경해도 괜찮을 것 같음

    protected override void SetWeapon(GameObject weaponPrefab)
    {
        base.SetWeapon(weaponPrefab);
        CurrentWeapon.SetFireData(this);
    }

    public void GetAimingData(out Vector3 firePoint, out Vector3 direction)
    {
        firePoint = transform.position + new Vector3(0, 1, 0);
        direction = transform.forward;
    }

    public void GetCurveData(out Vector3 firePoint, out Vector3 targetPoint, out Vector3 middlePoint)
    {
        firePoint = transform.position + Vector3.up;
        targetPoint = Target.position + Vector3.up;

        middlePoint = (firePoint + targetPoint) / 2 + Vector3.up * 10f;

        Debug.Log("발사지점 : " + firePoint);
        Debug.Log("중간지점 : " + middlePoint);
        Debug.Log("끝지점 : " + targetPoint);

    }
}