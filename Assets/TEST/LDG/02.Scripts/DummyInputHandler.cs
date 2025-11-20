
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class DummyInputHandler : MonoBehaviour
{
    public event Action<Vector2> OnMoveEvent;
    public event Action OnInteractEvent;

    public Vector2 InputValue { get; private set; }

    private PlayerInput _playerInput;
    private InputAction _moveAction;
    private InputAction _interactAction;

    // 추가할거

    public event Action <Vector2> OnLookEvent;

    private InputAction _lookAction;
    public Vector2 LookValue { get; private set; }



    private void Awake()
    {
        _playerInput = GetComponent<PlayerInput>();
        _moveAction = _playerInput.actions["Move"];
        _interactAction = _playerInput.actions["Interective"]; // 액션 이름 확인 필요 (Interaction vs Interact)

        _lookAction = _playerInput.actions["Look"];


    }

    private void OnEnable()
    {
        // 이동 입력 구독
        _moveAction.performed += OnMoveInput;
        _moveAction.canceled += OnMoveInput; // 키를 뗄 때도 호출되어야 (0,0)이 전달됨

        // 상호작용 입력 구독 (기존에 누락되었던 부분)
        _interactAction.performed += OnInteractionInput;
    }

    private void OnDisable()
    {
        _moveAction.performed -= OnMoveInput;
        _moveAction.canceled -= OnMoveInput;
        _interactAction.performed -= OnInteractionInput;
    }

    private void OnMoveInput(InputAction.CallbackContext context)
    {
        // 입력값 읽기 (누르면 값 발생, 떼면 (0,0))
        Vector2 move = context.ReadValue<Vector2>();
        InputValue = move;
        OnMoveEvent?.Invoke(move);
    }

    private void OnInteractionInput(InputAction.CallbackContext context)
    {
        // Debug.Log("Interact Key Pressed!");
        OnInteractEvent?.Invoke();
    }

    private void OnLookInput(InputAction.CallbackContext context)
    {
        Vector2 look = context.ReadValue<Vector2>();
        LookValue = look;

        OnLookEvent?.Invoke(LookValue);
    }

}
