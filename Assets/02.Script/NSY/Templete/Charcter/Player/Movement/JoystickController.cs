// JoystickController.cs (최종 수정본)
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class JoystickController : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField]
    private RectTransform joystickBackground; // 조이스틱의 배경 (움직임의 기준점)
    [SerializeField] private Image _imageJoystickBackground;

    public RectTransform handleTrf;
    [SerializeField] private Image _imageHandle;
    [SerializeField]
    private float handleRange = 1.5f; // 핸들이 움직일 수 있는 최대 반경

    // 플레이어 스크립트가 이 값을 읽어가서 사용합니다.
    public Vector2 InputDirection { get; private set; }

    private bool _isDragging = false;
    public bool IsDragging => _isDragging;
    private bool _isInputEnabled = true;

    private void Awake()
    {
        JoystickUIOn(false);
    }

    /// <summary>
    /// 조이스틱 입력을 비활성화하고 현재 입력을 즉시 초기화합니다.
    /// </summary>
    public void DisableJoystick()
    {

        _isInputEnabled = false;


        // 현재 드래그 중이었다면 강제로 중지시킴
        _isDragging = false;
        InputDirection = Vector2.zero;
        handleTrf.anchoredPosition = Vector3.zero;
        JoystickUIOn(false);
    }

    /// <summary>
    /// 조이스틱 입력을 다시 활성화합니다.
    /// </summary>
    public void EnableJoystick()
    {
        _isInputEnabled = true;
    }


    // 터치가 시작될 때 호출
    public void OnPointerDown(PointerEventData eventData)
    {
        if (!_isInputEnabled) return; // 입력이 비활성화면 아무것도 안 함

        JoystickUIOn(true);
        handleTrf.transform.parent.position = eventData.position;
    }

    private void JoystickUIOn(bool TurnOn)
    {
        _imageJoystickBackground.enabled = TurnOn;
        _imageHandle.enabled = TurnOn;
    }

    // 드래그하는 동안 계속 호출
    public void OnDrag(PointerEventData eventData)
    {
        if (!_isInputEnabled) return; // 입력이 비활성화면 아무것도 안 함

        JoystickUIOn(true);
        _isDragging = true;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(joystickBackground, eventData.position, eventData.pressEventCamera, out Vector2 localVector))
        {
            if (localVector.magnitude < handleRange)
            {
                handleTrf.transform.localPosition = localVector;
            }
            else   //localVector 값이 handleRange보다 크거다 같다면 값을 handleRange의 값 만큼 고정합니다.
            {
                handleTrf.transform.localPosition = localVector.normalized * handleRange;
            }
            Vector2 direction = localVector.normalized;
            float distance = Mathf.Min(localVector.magnitude, handleRange);
            InputDirection = direction * (distance / handleRange);
        }
    }

    // 터치가 끝났을 때 호출
    public void OnPointerUp(PointerEventData eventData)
    {
        // --- [추가] ---
        // 입력이 비활성화된 상태에서 손을 떼도 OnPointerUp이 호출될 수 있습니다.
        // DisableJoystick()에서 이미 정리를 했으므로,
        // _isInputEnabled가 false일 때는 아무것도 하지 않도록 막습니다.
        if (!_isInputEnabled)
        {
            // 만약 DisableJoystick()가 호출되지 않았는데도
            // _isInputEnabled만 false인 상황을 대비해 UI를 한 번 더 끕니다.
            if (_imageJoystickBackground.enabled)
            {
                JoystickUIOn(false);
            }
            return;
        }

        JoystickUIOn(false);
        // 입력 방향과 핸들 위치 초기화
        _isDragging = false;

        InputDirection = Vector2.zero;
        handleTrf.anchoredPosition = Vector3.zero;

    }
}