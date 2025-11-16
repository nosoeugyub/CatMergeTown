using UnityEngine;

public abstract class BaseTrigger : MonoBehaviour
{
    // 플레이어가 트리거 내부에 있는지 여부
    protected bool isPlayerInside = false;

    // Unity의 OnTriggerEnter 메시지를 받아 플레이어 감지
    private void OnTriggerEnter(Collider other)
    {
        Character player = other.GetComponent<Character>();
        if (player != null)
        {
            isPlayerInside = true;
            OnPlayerEnter(player);
        }
    }

    // Unity의 OnTriggerStay 메시지를 받아 플레이어 감지
    private void OnTriggerStay(Collider other)
    {
        Character player = other.GetComponent<Character>();
        if (player != null)
        {
            OnPlayerStay(player);
        }
    }

    // Unity의 OnTriggerExit 메시지를 받아 플레이어 감지
    private void OnTriggerExit(Collider other)
    {
        Character player = other.GetComponent<Character>();
        if (player != null)
        {
            isPlayerInside = false;
            OnPlayerExit(player);
        }
    }

    // 자식 클래스에서 반드시 구현해야 할 메소드들
    protected abstract void OnPlayerEnter(Character player);
    protected abstract void OnPlayerStay(Character player);
    protected abstract void OnPlayerExit(Character player);
}
