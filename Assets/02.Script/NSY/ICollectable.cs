using UnityEngine;

// 이 인터페이스를 가진 오브젝트는 인벤토리에 들어갈 자격이 있습니다.
public interface ICollectable
{
    // 아이템 데이터 반환
    ItemData GetItemData();

    // 수량 반환
    int GetAmount();

    // 획득 성공 시 호출 (오브젝트 파괴 등 처리)
    void OnCollected();
}