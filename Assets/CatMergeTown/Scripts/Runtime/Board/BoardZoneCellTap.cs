using UnityEngine;
using UnityEngine.EventSystems;

namespace CatMergeTown.Board
{
    /// <summary>구역 잠금 칸 탭 (12-10): 보드에 알려 "부두를 고치면 열려요" 안내를 띄운다. BoardView 가 구역 칸에만 붙인다.</summary>
    public sealed class BoardZoneCellTap : MonoBehaviour, IPointerClickHandler
    {
        public BoardView Board;
        public Vector2Int Cell;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Board == null || eventData.dragging || BoardPieceView.ActiveDrag != null) return;
            Board.TapZoneCell(Cell);
        }
    }
}
