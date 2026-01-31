
using TMPro;
using Unity.VisualScripting;
using UnityEngine;

public class StraightProjectile : Projectile
{
    Vector2 randomDirection = Utill_Standard.vector2zero;
    Vector3 finalDirection = Utill_Standard.vector3zero;


    //시작 위치 도착 위치 설정
    protected override void OnInitialized()
    {
        // 초기 방향 설정 방향을 제대로 설정 못받을 시 랜덤 방향으로 날아감
        if (data.Direction != Vector3.zero)
        {
            transform.LookAt(data.Direction);
        }
        else
        {
            randomDirection = Random.insideUnitCircle.normalized;
            finalDirection.x = randomDirection.x; finalDirection.z = randomDirection.y;

            transform.forward = finalDirection;
        }
    }

    protected override void Move(float t)
    {
        transform.Translate(Vector3.forward * data.Speed * Time.deltaTime);
    }
}