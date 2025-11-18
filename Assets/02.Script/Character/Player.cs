using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Player : MonoBehaviour
{
    // [SerializeField]를 제거하고 private으로 변경
    private PlayerInputHandler context;
    private Vector2 zz;

    private void Awake()
    {
        // 게임이 시작될 때 같은 오브젝트에서 PlayerInputHandler를 자동으로 찾습니다.
        context = GetComponent<PlayerInputHandler>();
    }

    private void OnEnable()
    {
        // Null 예외 방지를 위해 ? 추가
        if (context != null)
        {
            context.OnMoveEvent += OnMove; // "Event"로 수정
        }
    }

    private void OnDisable()
    {
        if (context != null)
        {
            context.OnMoveEvent -= OnMove; // "Event"로 수정
        }
    }

    public void OnMove(Vector2 _vector)
    {
        zz = _vector;
    }
}