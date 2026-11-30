using CatMergeTown.UI;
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

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_board == null) return;
            IsDragging = true;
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
            if (!IsDragging) return;
            if (_board.ScreenToBoardLocal(eventData.position, eventData.pressEventCamera, out var local))
                ((RectTransform)transform).anchoredPosition = local + _grabOffset;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            IsDragging = false;
            _group.blocksRaycasts = true;
            UiTween.ScaleTo(transform, 1f, 0.15f, UiTween.OutQuad);
            // 판정은 손가락(포인터) 위치 기준. 인벤토리 칸 위면 보관(M9), 화면 밖·보드 밖이면 원래 칸으로.
            _board.DropPieceAtScreen(Piece, eventData.position, eventData.pressEventCamera);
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
            transform.localScale = Vector3.one;
            if (_board != null) _board.Refresh();
        }
    }
}
