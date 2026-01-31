using DG.Tweening;
using UnityEngine;

[RequireComponent(typeof(Collider))]
// [변경점 1] ICollectable 인터페이스 추가
public class ItemPickup : MonoBehaviour, IInteractable, ICollectable
{
    // [변경점 2] 데이터를 알기 위해 ItemHolder 참조가 필요합니다.
    // (보통 같은 오브젝트에 붙어 있으므로 Awake에서 가져옵니다)
    [SerializeField] private ItemHolder _itemHolder;

    public HarvestableZone OriginZone { get; set; }

    private bool isInteractable = true;
    private bool _isPickable = false;
    private Sequence _sequence;

    private void Awake()
    {
        // 같은 오브젝트에 있는 ItemHolder를 자동으로 찾습니다.
        if (_itemHolder == null)
            _itemHolder = GetComponent<ItemHolder>();
    }

    public void SetPickable(bool isTurnOn)
    {
        _isPickable = isTurnOn;
        isInteractable = isTurnOn;
    }

    // =========================================================
    // 기존 IInteractable 구현 (상호작용 버튼/터치용)
    // =========================================================
    public int Priority => 5;

    public InteractionAction GetAction()
    {
        if (_isPickable == false) return null;

        // 캐리어(PlayerCarrier)가 가득 찼는지 확인하는 로직 유지
        bool isPickUp = GameEventManager.CharacterCanStackObj_Handler();

        if (isPickUp == false) return null;

        if (isInteractable)
        {
            return new PickupAction(this.gameObject, _sequence);
        }
        return null;
    }

    public bool Interact(GameObject actor)
    {
        throw new System.NotImplementedException();
    }

    // =========================================================
    // [신규] ICollectable 구현 (충돌/인벤토리 획득용)
    // =========================================================

    // 1. 아이템 데이터 반환 (ItemHolder에서 가져옴)
    public ItemData GetItemData()
    {
        if (_itemHolder != null && _itemHolder.itemData != null)
        {
            // 주의: 기존 코드는 itemdataaaaa... 타입을 쓰고 계셨는데,
            // 인벤토리 시스템용 ItemData(스크립터블 오브젝트)로 변환하거나 
            // 형변환이 필요할 수 있습니다. 여기선 예시로 그대로 리턴합니다.
            return _itemHolder.itemData;
        }
        return null;
    }

    // 2. 수량 반환
    public int GetAmount() => 1;

    // 3. 획득 완료 시 처리
    public void OnCollected()
    {
        // A. 기존 시스템(Zone)에 "나 수집됐어"라고 보고
        // (PlayerCarrier 코드에 있던 로직을 여기서 처리해주면 깔끔합니다)
        if (OriginZone != null)
        {
            OriginZone.ReportProgress(Utill_Eum.ZoneStateEvent.Collectiong, this.gameObject);
        }

        // B. 상호작용 및 물리 비활성화
        OnPickupBegin();

        // C. 오브젝트 처리
        // PlayerCarrier처럼 트윈 애니메이션을 하며 날아가게 할 것인지,
        // 아니면 즉시 인벤토리에 들어가고 사라질 것인지 결정해야 합니다.

        // [옵션 1] 즉시 사라짐 (일반적인 인벤토리 방식)
        // gameObject.SetActive(false);

        // [옵션 2] PlayerCarrier 방식 유지
        // 이 경우 OnCollected에서는 아무것도 안 하고, 
        // PlayerCollector(충돌 처리자)가 애니메이션을 시작하게 할 수 있습니다.
        // 일단은 안전하게 비활성화 처리만 해둡니다.
        gameObject.SetActive(false);
    }

    // =========================================================
    // 유틸리티 메서드
    // =========================================================
    public void OnPickupBegin()
    {
        isInteractable = false;
        if (TryGetComponent(out Collider col))
            col.enabled = false;
    }

    public void EnableInteraction(Sequence sequence)
    {
        isInteractable = true;
        if (TryGetComponent(out Collider col))
            col.enabled = true;
        _sequence = sequence;
    }
}