using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public abstract class InteractObject : MonoBehaviour, Battle.IInteractable
{
    [SerializeField] private string interactMessage; // 상호작용 메시지

    public abstract bool autoInteract { get; }

    protected bool isInteracted = false; // 상호작용 여부
    private void OnEnable()
    {
        isInteracted = false; // 활성화될 때마다 상호작용 상태 초기화
    }

    public virtual void Interact(object sender)
    {
            if (isInteracted) return; // 이미 상호작용한 경우 무시
    
            isInteracted = true; // 상호작용 상태 업데이트
    
            // 상호작용 메시지 출력 (예: UI에 표시)
            Debug.Log(interactMessage);

        // 실제 상호작용 로직은 자식 클래스에서 구현
    }
    
    protected void ReturnToPool()
    {
        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);
    }

    //일단 임시로
    protected void OnTriggerEnter(Collider other)
    {
        if(other.TryGetComponent(out IItemGetter getter))
        {
            Interact(other.transform);
        }
    }


}