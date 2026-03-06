using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public abstract class InteractObject : MonoBehaviour, Battle.IInteractable
{
    [Header("Interaction Settings")]
    [SerializeField] private string interactMessage; // 상호작용 메시지
    public abstract bool autoInteract { get; }
    protected bool isInteracted = false; // 상호작용 여부

    [Header("Visual Effects (Rotation & Floating)")]
    [SerializeField] private Vector3 rotationSpeed = new Vector3(0, 100f, 0); // 초당 회전 각도
    [SerializeField] private float floatAmplitude = 0.25f; // 위아래 움직임 진폭 (미터)
    [SerializeField] private float floatFrequency = 1.5f;   // 상하 운동 속도

    private Vector3 startPosition;
    private float timeOffset;

    // 상속받는 클래스에서 확장할 수 있도록 protected virtual로 변경합니다.
    protected virtual void OnEnable()
    {
        isInteracted = false; // 활성화될 때마다 상호작용 상태 초기화

        // 1. 시각적 연출을 위한 초기값 설정
        startPosition = transform.position; // 현재 스폰된 위치를 기준점으로 저장
        timeOffset = Random.Range(0f, 2f * Mathf.PI); // 아이템마다 움직임의 박자를 다르게 설정
    }

    protected virtual void Update()
    {
        // 상호작용이 이미 일어났다면 시각적 연출을 중단할 수 있습니다.
        if (isInteracted) return;

        // 2. 지속적인 회전 적용 (3D 모델의 입체감 강조)
        transform.Rotate(rotationSpeed * Time.deltaTime);

        // 3. 부유 효과 적용 (사인파를 이용한 상하 운동)
        // 캐릭터의 바구니 위치를 고려하여 바닥이나 지형에 묻히지 않게 공중에 띄웁니다.
        float newY = startPosition.y + Mathf.Sin((Time.time * floatFrequency) + timeOffset) * floatAmplitude;
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);
    }

    public virtual void Interact(object sender)
    {
        if (isInteracted) return; // 이미 상호작용한 경우 무시

        isInteracted = true; // 상호작용 상태 업데이트

        // 상호작용 메시지 출력 (예: UI에 표시)
        Debug.Log(interactMessage);

        // 실제 상호작용 로직(경험치 획득, 아이템 효과 등)은 자식 클래스에서 구현
    }

    protected void ReturnToPool()
    {
        // 오브젝트 풀로 반환하기 전 시각적 오프셋 등을 정리할 필요가 있다면 여기서 수행합니다.
        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);
    }

    protected virtual void OnTriggerEnter(Collider other)
    {
        // IItemGetter 인터페이스를 가진 캐릭터(플레이어)와 충돌 시 상호작용 시작
        if (other.TryGetComponent(out IItemGetter getter))
        {
            Interact(other.transform);
        }
    }
}