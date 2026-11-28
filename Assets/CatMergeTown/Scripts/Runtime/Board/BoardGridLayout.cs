using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 보드 칸 ↔ 화면(보드 RectTransform 로컬) 좌표 변환. 순수 계산이라 테스트로 확인한다.
    /// 로컬 좌표의 원점 = 보드 영역의 가운데, +y 가 위쪽 (Unity UI 기준).
    /// 칸 크기 = 영역에 꽉 맞는 정사각형 (min(가로/칸수, 세로/칸수)), 그리드는 영역 가운데에 놓인다.
    /// 칸 y=0 은 맨 위 줄이다 (BoardModel 과 같음).
    /// </summary>
    public readonly struct BoardGridLayout
    {
        public readonly int Columns;
        public readonly int Rows;
        public readonly float CellSize;

        public BoardGridLayout(Vector2 areaSize, int columns, int rows)
        {
            Columns = columns;
            Rows = rows;
            CellSize = columns > 0 && rows > 0
                ? Mathf.Max(0f, Mathf.Min(areaSize.x / columns, areaSize.y / rows))
                : 0f;
        }

        public Vector2 GridSize => new Vector2(Columns * CellSize, Rows * CellSize);

        /// <summary>칸 가운데의 로컬 좌표.</summary>
        public Vector2 CellCenter(Vector2Int cell)
        {
            float x = (cell.x + 0.5f) * CellSize - GridSize.x * 0.5f;
            float y = GridSize.y * 0.5f - (cell.y + 0.5f) * CellSize;
            return new Vector2(x, y);
        }

        /// <summary>로컬 좌표가 가리키는 칸. 그리드 밖이면 null (= 보드 밖에 놓음).</summary>
        public Vector2Int? CellAt(Vector2 local)
        {
            if (CellSize <= 0f) return null;
            float fx = (local.x + GridSize.x * 0.5f) / CellSize;
            float fy = (GridSize.y * 0.5f - local.y) / CellSize;
            if (fx < 0f || fy < 0f || fx >= Columns || fy >= Rows) return null;
            return new Vector2Int(Mathf.FloorToInt(fx), Mathf.FloorToInt(fy));
        }
    }
}
