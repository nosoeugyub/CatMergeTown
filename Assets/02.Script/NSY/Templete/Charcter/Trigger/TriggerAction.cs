using UnityEngine;

public abstract class TriggerAction : MonoBehaviour
{
    public abstract void Execute(GameObject activator);

    public abstract void Stop(GameObject activator);
}