using UnityEngine;
using UnityEngine.EventSystems;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 보드 조각 1개의 표시와 드래그 입력. 놓은 위치의 판정은 BoardView.DropPiece → BoardModel.Drop 이 한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public class BoardPieceView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private BoardView _board;
        private CanvasGroup _group;
        private Vector2 _grabOffset;

        public BoardPiece Piece { get; private set; }
        public bool IsDragging { get; private set; }

        internal void Init(BoardView board, BoardPiece piece)
        {
            _board = board;
            Piece = piece;
            _group = GetComponent<CanvasGroup>();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_board == null) return;
            IsDragging = true;
            _group.blocksRaycasts = false; // 놓을 때 아래 칸·조각이 가려지지 않게
            _board.BringToFront(this);
            var rt = (RectTransform)transform;
            _grabOffset = _board.ScreenToBoardLocal(eventData.position, eventData.pressEventCamera, out var local)
                ? rt.anchoredPosition - local
                : Vector2.zero;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            if (_board.ScreenToBoardLocal(eventData.position, eventData.pressEventCamera, out var local))
                ((RectTransform)transform).anchoredPosition = local + _grabOffset;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            IsDragging = false;
            _group.blocksRaycasts = true;
            // 판정은 손가락(포인터) 위치 기준. 화면 밖·보드 밖이면 null → 원래 칸으로.
            Vector2? drop = _board.ScreenToBoardLocal(eventData.position, eventData.pressEventCamera, out var local)
                ? local
                : (Vector2?)null;
            _board.DropPiece(Piece, drop);
        }

        /// <summary>탭 (드래그 없이 누르고 뗌). 드래그가 시작되면 EventSystem 이 클릭을 보내지 않는다.</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (_board == null || IsDragging || eventData.dragging) return;
            _board.TapPiece(Piece);
        }

        private void OnDisable()
        {
            if (!IsDragging) return;
            IsDragging = false;
            if (_group != null) _group.blocksRaycasts = true;
            if (_board != null) _board.Refresh();
        }
    }
}
