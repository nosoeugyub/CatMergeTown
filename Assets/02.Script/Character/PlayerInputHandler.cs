using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    [SerializeField] private ContextContainer context;

    public void OnMove(InputValue value)
    {
        context.SetMove(value.Get<Vector2>());
    }

    public void OnInteraction(InputAction.CallbackContext ctx)
    {
        if (ctx.performed)
        {
            Debug.Log("Interact!");
        }
    }
}
