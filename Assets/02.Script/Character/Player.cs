using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Player : MonoBehaviour
{
    [SerializeField] private PlayerInputHandler context;
    private Vector2 zz;

    private void OnEnable()
    {
        context.OnMoveEvnet += OnMove;
    }
    private void OnDisable()
    {
        context.OnMoveEvnet -= OnMove;
    }
    public void OnMove(Vector2 _vector)
    {
        zz = _vector;
    }


    public void Update()
    {
        Vector2 dir = new Vector3(zz.x, 0, zz.y);

    }

}
