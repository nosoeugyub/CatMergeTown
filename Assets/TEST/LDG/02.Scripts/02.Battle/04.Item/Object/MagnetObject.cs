
using System.Xml.Linq;
using UnityEngine;

public class MagnetObject : InteractObject
{
    private float detectRadius = 30f;              //감지할 범위
    private readonly int maxDetectionCount = 100; // 한 번에 감지할 최대 개수
    private Collider[] hitColliders;             // 결과를 담을 배열 (재사용)

    [SerializeField] private LayerMask expLayer;

    public override bool autoInteract => true;

    private void Awake()
    {
        // 배열을 미리 생성하여 메모리 할당을 방지합니다.
        hitColliders = new Collider[maxDetectionCount];
    }

    public override void Interact(object sender)
    {
        base.Interact(sender);

        Transform senderTransform = sender as Transform;

        if (senderTransform == null) return;

        // NonAlloc 방식을 사용하여 주변의 Collider 감지
        int numFound = Physics.OverlapSphereNonAlloc(
            senderTransform.position,
            detectRadius,
            hitColliders,
            expLayer
        );

        // 감지된 개수만큼 반복문 실행
        for (int i = 0; i < numFound; i++)
        {
            // Collider에서 경험치 스크립트 가져오기
            if (hitColliders[i].TryGetComponent(out ExpOrb exp))
            {
                // 수집 시작 (플레이어 방향으로 이동)
                exp.StartCollection(senderTransform);
            }
        }

        ReturnToPool();
    }
}