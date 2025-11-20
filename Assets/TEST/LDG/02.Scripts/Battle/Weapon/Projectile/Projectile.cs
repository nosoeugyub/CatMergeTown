using UnityEngine;
using static BezierCurve_Projectile;


//원거리 적들이 날리는 투사체가 근거리 적들에 가려져서 안보이는 이슈가 있어서
//포물선을 그리며 날아가도록 설정(베지어 커브 사용)
//추후 현재 거리에 비례해서 근접한 경우에는 직선으로 날아가도록 조건 추가 예정


public class Projectile : MonoBehaviour
{
    private CharacterStats CharacterStats; 

    private ProjectileData status;
    private float lifeTimer = 0f;

    private void OnEnable()
    {
        lifeTimer = 0f;
    }

    private void Update()
    {
        lifeTimer+= Time.deltaTime;

        //투사체 이동
        //transform.Translate(status.Direction * status.Speed * Time.deltaTime);

        Vector3 movePoint = GetPoint(
            status.FirePoint,
            status.MiddlePoint,
            status.TargetPoint,
            lifeTimer / status.LifeTime);

        SetCurrentRotation(movePoint);

        transform.position = movePoint;

       

        if (lifeTimer >= status.LifeTime)
        {
            ObjectPool.Instance.ReturnObjectToPool(gameObject);
        }

    }

    public void Setup(ProjectileData status)
    {
        this.status = status;
        transform.position = status.FirePoint;
    }

    //베지어 커브로 날아가야 함
    public void SetFireData(Vector3 firePos, Vector3 fireDir)
    {
        transform.position = firePos;
        transform.forward = fireDir;
    }

    public void SetCurveData(Vector3 firePoint, Vector3 targetPoint, Vector3 middlePoint)
    {
        transform.position = firePoint;
        status.SetCurveData(targetPoint, middlePoint);
    }

    private void SetCurrentRotation(Vector3 movePoint)
    {
        float t = lifeTimer / status.LifeTime;


        // 1. 현재 위치 계산
        Vector3 currentPos = movePoint;
        transform.position = currentPos;

        // 2. 회전 핵심: 아주 짧은 다음 순간의 위치를 계산합니다.
        float nextT = t + 0.01f; // 다음 순간의 진행도
        if (nextT <= 1.0f)
        {
            Vector3 nextPos = GetPoint(
            status.FirePoint,
            status.MiddlePoint,
            status.TargetPoint, nextT);

            // 3. 진행 방향 (접선 방향) 벡터 계산
            Vector3 forwardDirection = nextPos - currentPos;

            // 4. 오브젝트의 앞 방향을 진행 방향에 맞춥니다.
            // LookRotation은 주어진 벡터를 바라보는 회전값(Quaternion)을 생성합니다.
            Quaternion targetRotation = Quaternion.LookRotation(forwardDirection);

            // 5. 회전을 부드럽게 보간하여 적용합니다. (선택 사항)
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 10f);
        }
    }




    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player"))
        {
            other.GetComponent<IDamagable>()?.TakeDamage((int)(CharacterStats.Attack * status.DamageMultiples));
        }
    }

   



}

