using UnityEngine;

public class ActivateGameObjectAction : TriggerAction
{
    [Tooltip("활성화/비활성화할 대상 오브젝트")]
    public GameObject targetObject;
    [Tooltip("활성화할지 여부")]
    public bool activate = true;

    public override void Execute(GameObject activator)
    {
        if (targetObject != null)
        {
            Debug.Log($"{targetObject.name}을(를) {activate} 상태로 변경합니다.");
            targetObject.SetActive(activate);
        }
    }

    public override void Stop(GameObject activator)
    {
        //throw new System.NotImplementedException();
    }
}
