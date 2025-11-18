using System;
using UnityEngine;
using UnityEngine.InputSystem;

// PlayerInput 컴포넌트가 이 스크립트와 같은 오브젝트에 있음을 강제합니다.
[RequireComponent(typeof(PlayerInput))]
public class PlayerInputHandler : MonoBehaviour
{
    public event Action<Vector2> OnMoveEvent;
    public event Action OnInteractEvent; // 상호작용 이벤트도 추가

    public Vector2 InputValue { get; private set; }

    private PlayerInput _playerInput;

    private void Awake()
    {
        _playerInput = GetComponent<PlayerInput>();
    }

    private void OnEnable()
    {
        // 1. "Move" 액션 구독
        _playerInput.actions["Move"].performed += OnMoveInput; // 버튼을 누르고 있을 때
        //_playerInput.actions["Move"].canceled += OnMoveInput;  // 버튼에서 손을 뗐을 때

    }

    private void OnDisable()
    {
        // 이벤트 구독 해제 (메모리 누수 방지)
        _playerInput.actions["Move"].performed -= OnMoveInput;
        //_playerInput.actions["Move"].canceled -= OnMoveInput;

    }

    // "Move" 액션이 발생했을 때 호출될 함수
    private void OnMoveInput(InputAction.CallbackContext context)
    {
        // performed 또는 started 에서 값 읽기
        if (context.performed || context.canceled)
        {
            Vector2 move = context.ReadValue<Vector2>();
            InputValue = move;
            OnMoveEvent?.Invoke(move);
        }
    }

    // "Interaction" 액션이 발생했을 때 호출될 함수
    private void OnInteractionInput(InputAction.CallbackContext context)
    {
        Debug.Log("Interact!");
        OnInteractEvent?.Invoke();
    }
}