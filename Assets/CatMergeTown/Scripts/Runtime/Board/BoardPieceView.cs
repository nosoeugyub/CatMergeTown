using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 보드 조각 1개의 표시와 드래그 입력. 놓은 위치의 판정은 BoardView.DropPiece → BoardModel.Drop 이 한다.
    /// 두 손가락 동시 터치 (12-03): 한 번에 한 조각만 끌 수 있고(먼저 닿은 손가락), 끄는 중이거나
    /// 손가락이 2개 이상 닿아 있으면 탭을 무시한다. 같은 프레임에 탭이 두 번 들어와도 한 번만 처리한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public class BoardPieceView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private BoardView _board;
        private CanvasGroup _group;
        private Vector2 _grabOffset;
        private int _pointerId;

        /// <summary>지금 끌고 있는 조각 (보드 전체에서 하나). 없으면 null.</summary>
        public static BoardPieceView ActiveDrag { get; private set; }

        private static int s_lastTapFrame = -1;

        /// <summary>테스트용: 동시 터치 상태를 지운다.</summary>
        public static void ResetTouchGuard()
        {
            ActiveDrag = null;
            s_lastTapFrame = -1;
        }

        /// <summary>손가락이 2개 이상 닿아 있다 (레거시 입력; 에디터 마우스는 0).</summary>
        public static bool IsMultiTouch => Input.touchCount > 1;

        /// <summary>다른 조각을 끄는 중이면 새 끌기를 시작하지 않는다.</summary>
        public static bool CanBeginDrag(BoardPieceView view) => ActiveDrag == null || ActiveDrag == view;

        /// <summary>집었을 때 크기 (T-087 손맛).</summary>
        public const float DragScale = 1.15f;

        public BoardPiece Piece { get; private set; }
        public bool IsDragging { get; private set; }

        /// <summary>미끄러져 가는 목표 칸 위치 (BoardView 가 관리).</summary>
        internal Vector2 SlideTarget { get; set; }

        internal void Init(BoardView board, BoardPiece piece)
        {
            _board = board;
            Piece = piece;
            _group = GetComponent<CanvasGroup>();
        }

        /// <summary>
        /// 풀에 돌려보내기 전 상태를 지운다 (BoardView 조각 뷰 풀링, 12-10). 끄는 중이었어도 드래그를 끝낸 것으로 친다.
        /// 끄기(SetActive false) 전에 불러야 OnDisable 이 Refresh 를 다시 부르지 않는다.
        /// </summary>
        internal void ResetForPool()
        {
            if (ActiveDrag == this) ActiveDrag = null;
            IsDragging = false;
            Piece = null;
            UiTween.Kill(transform);
            transform.localScale = Vector3.one;
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_group != null)
            {
                UiTween.Kill(_group);
                _group.alpha = 1f;
                _group.blocksRaycasts = true;
                _group.interactable = true;
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_board == null || !CanBeginDrag(this) || IsMultiTouch) return; // 두 번째 손가락은 무시
            IsDragging = true;
            ActiveDrag = this;
            _pointerId = eventData.pointerId;
            _board.NotifyDragStarted(Piece);
            _group.blocksRaycasts = false; // 놓을 때 아래 칸·조각이 가려지지 않게
            _board.BringToFront(this);
            var rt = (RectTransform)transform;
            UiTween.Kill(rt); // 미끄러지던 중이면 손가락을 따라가게 멈춘다
            UiTween.ScaleTo(rt, DragScale, 0.12f, UiTween.OutBack); // 집으면 살짝 커진다
            Haptics.Light();
            _grabOffset = _board.ScreenToBoardLocal(eventData.position, eventData.pressEventCamera, out var local)
                ? rt.anchoredPosition - local
                : Vector2.zero;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging || eventData.pointerId != _pointerId) return;
            if (_board.ScreenToBoardLocal(eventData.position, eventData.pressEventCamera, out var local))
                ((RectTransform)transform).anchoredPosition = local + _grabOffset;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsDragging || eventData.pointerId != _pointerId) return;
            IsDragging = false;
            if (ActiveDrag == this) ActiveDrag = null;
            _group.blocksRaycasts = true;
            UiTween.ScaleTo(transform, 1f, 0.15f, UiTween.OutQuad);
            // 판정은 손가락(포인터) 위치 기준. 인벤토리 칸 위면 보관(M9), 화면 밖·보드 밖이면 원래 칸으로.
            _board.DropPieceAtScreen(Piece, eventData.position, eventData.pressEventCamera);
        }

        /// <summary>탭 (드래그 없이 누르고 뗌). 드래그가 시작되면 EventSystem 이 클릭을 보내지 않는다.</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (_board == null || IsDragging || eventData.dragging) return;
            if (ActiveDrag != null || IsMultiTouch) return; // 끄는 중·두 손가락이면 탭 무시
            if (Application.isPlaying && s_lastTapFrame == Time.frameCount) return; // 같은 프레임 두 번째 탭 (두 손가락 동시 탭)
            s_lastTapFrame = Time.frameCount;
            _board.TapPiece(Piece);
        }

        private void OnDisable()
        {
            if (ActiveDrag == this) ActiveDrag = null;
            if (!IsDragging) return;
            IsDragging = false;
            if (_group != null) _group.blocksRaycasts = true;
            transform.localScale = Vector3.one;
            if (_board != null) _board.Refresh();
        }
    }
}
