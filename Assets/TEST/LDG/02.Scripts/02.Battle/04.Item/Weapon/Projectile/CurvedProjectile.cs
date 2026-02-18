using System.Net;
using UnityEngine;
using static BezierCurve_Projectile;


//원거리 적들이 날리는 투사체가 근거리 적들에 가려져서 안보이는 이슈가 있어서
//포물선을 그리며 날아가도록 설정(베지어 커브 사용)
public class CurvedProjectile : Projectile
{
    protected override void Move(float t)
    {
        // 데이터 클래스에 있는 좌표들을 사용하여 베지어 이동
        Vector3 nextPos = GetPoint(data.FirePoint, data.MiddlePoint, data.TargetPoint, t);
        transform.position = nextPos;

        // 미분 회전
        Vector3 direction = GetFirstDerivative(data.FirePoint, data.MiddlePoint, data.TargetPoint, t);
        if (direction != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }
}

