using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[CreateAssetMenu(menuName = "ContextController")]
public class ContextContainer : ScriptableObject
{
    public Vector2 MoveVec;

    public System.Action<Vector2> OnMoveEvent;

    public void SetMove(Vector2 value)
    {
        MoveVec = value;
        OnMoveEvent?.Invoke(value);
    }
}
