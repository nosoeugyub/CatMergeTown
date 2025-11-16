using UnityEngine;

// 이제 MonoBehaviour를 상속받아 게임 오브젝트에 부착할 수 있는 '컴포넌트'가 됩니다.
public abstract class TriggerCondition : MonoBehaviour
{
    public abstract bool IsMet(GameObject activator);
}