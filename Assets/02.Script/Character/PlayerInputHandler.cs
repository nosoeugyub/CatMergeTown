using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    public event Action<Vector2> OnMoveEvent;
    public event Action OnInteractEvent;
    public event Action OnInventoryEvent; // 인벤토리 이벤트

    public Vector2 InputValue { get; private set; }

    private PlayerInput _playerInput;
    private InputAction _moveAction;
    //private InputAction _interactAction;
    private InputAction _inventoryAction;

    private void Awake()
    {
        _playerInput = GetComponent<PlayerInput>();

        // 문자열 이름은 Input Actions 에디터에 설정한 이름과 정확히 같아야 합니다.
        _moveAction = _playerInput.actions["Move"];
       //_interactAction = _playerInput.actions["Interact"]; // 기존 코드에서 초기화 누락됨 -> 추가
        _inventoryAction = _playerInput.actions["Inventory"]; // 오타 수정 (Inventroy -> Inventory)
    }

    private void OnEnable()
    {
        // 1. 이동 구독
        _moveAction.performed += OnMoveInput;
        _moveAction.canceled += OnMoveInput;

        // 2. 상호작용 구독
      //  _interactAction.performed += OnInteractionInput;

        // 3. 인벤토리 구독 (새로 추가된 부분)
        // started(누르는 순간) 혹은 performed(눌렀음) 중 하나 사용
        _inventoryAction.performed += OnInventoryInput;
    }

    private void OnDisable()
    {
        _moveAction.performed -= OnMoveInput;
        _moveAction.canceled -= OnMoveInput;
        //_interactAction.performed -= OnInteractionInput;

        // 구독 해제 필수
        _inventoryAction.performed -= OnInventoryInput;
    }

    private void OnMoveInput(InputAction.CallbackContext context)
    {
        Vector2 move = context.ReadValue<Vector2>();
        InputValue = move;
        OnMoveEvent?.Invoke(move);
    }

    private void OnInteractionInput(InputAction.CallbackContext context)
    {
        OnInteractEvent?.Invoke();
    }

    // 콜백 함수 연결
    private void OnInventoryInput(InputAction.CallbackContext context)
    {
        // Debug.Log("Inventory Key Pressed!");
        OnInventoryEvent?.Invoke(); // 이벤트 발생
    }
}