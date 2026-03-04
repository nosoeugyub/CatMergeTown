
using UnityEngine;

// 경험치 오브젝트나 자석 오브젝트 등, 플레이어에게 끌려가야 하는 아이템들이 구현해야 하는 인터페이스
public interface IMagnetCollectible
{
    void StartCollection(Transform target);
}