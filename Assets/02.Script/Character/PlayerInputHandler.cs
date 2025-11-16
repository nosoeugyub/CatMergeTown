using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    public event Action<Vector2> OnMoveEvnet;
    public Vector2 InputValue { get; private set; }

    public void OnMove(InputValue value)
    {
        InputValue = value.Get<Vector2>();
        OnMoveEvnet.Invoke(InputValue);
    }

    public void OnInteraction(InputAction.CallbackContext ctx)
    {
        if (ctx.performed)
        {
            Debug.Log("Interact!");
        }
    }
}
