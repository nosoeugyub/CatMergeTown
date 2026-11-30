using UnityEngine;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 머지 보드 화면 영역 배치 (T-020). 레벨 §4 "보드는 화면 아래쪽, 위쪽에 마을 대표 장소" + 메커닉 §5 "상단 HUD·주문 패널".
    /// 값은 안전 영역(SafeAreaRoot) 높이에 대한 비율이며, 아래(0) → 위(1) 순서로 영역 경계를 적는다.
    ///   0 ~ boardTop            : 머지 보드 (7×7, 칸 크기는 BoardGridLayout 이 영역에 맞춘다)
    ///   boardTop ~ inventoryTop : 마을 인벤토리 줄 (M9 진입)
    ///   inventoryTop ~ ordersTop: 주문 패널 (M5, 최대 open_orders_max 장)
    ///   ordersTop ~ restoreTop  : 마을 대표 장소 (M6 복구 연출)
    ///   restoreTop ~ 1          : 상단 HUD (에너지·골드·복구율)
    /// 기획서에 정확한 비율이 없어 1080×1920 에서 7×9 보드가 들어가는 가장 단순한 값으로 정했다 (UI 연출 값).
    /// T-067 에서 보드가 7×7 로 줄었지만 칸 크기는 보드 영역 너비로 정해지므로(1080/7) 같은 값으로 그대로 들어간다.
    /// 수치는 코드에 두지 않고 이 에셋(Assets/CatMergeTown/Data/BoardScreenLayoutConfig.asset)에서 읽는다.
    /// </summary>
    [CreateAssetMenu(fileName = "BoardScreenLayoutConfig", menuName = "CatMergeTown/Board Screen Layout Config")]
    public class BoardScreenLayoutConfig : ScriptableObject
    {
        [Header("세로 경계 (안전 영역 높이 비율, 아래 → 위)")]
        [Range(0.3f, 0.8f)] public float boardTop = 0.555f;
        [Range(0.3f, 0.9f)] public float inventoryTop = 0.615f;
        [Range(0.3f, 0.95f)] public float ordersTop = 0.73f;
        [Range(0.5f, 0.99f)] public float restoreTop = 0.945f;

        [Header("T-088: 마을 인벤토리를 화면 맨 아래로 (평소 숨김, 끌 때·보관 중일 때만 보임)")]
        [Tooltip("켜면 0 ~ inventoryHeight 가 인벤토리, inventoryHeight ~ boardTop 이 보드, boardTop ~ ordersTop 이 주문 (inventoryTop 은 쓰지 않음)")]
        public bool inventoryAtBottom;

        [Range(0.03f, 0.2f)] public float inventoryHeight = 0.08f;

        /// <summary>주문 패널 아래 경계.</summary>
        public float OrdersBottom => inventoryAtBottom ? boardTop : inventoryTop;

        [Header("상단 HUD 안 가로 배치 (HUD 너비 비율, x = 시작, y = 끝)")]
        public Vector2 hudEnergyX = new Vector2(0.02f, 0.36f);
        public Vector2 hudGoldX = new Vector2(0.38f, 0.60f);
        public Vector2 hudRestoreX = new Vector2(0.62f, 0.98f);

        [Tooltip("HUD 항목의 위아래 여백 (HUD 높이 비율)")]
        [Range(0f, 0.3f)] public float hudVerticalPadding = 0.08f;

        [Header("생산기 상태 표시 (조각 높이 비율)")]
        [Tooltip("남은 생산량·쿨타임 표시 띠 높이")]
        [Range(0.15f, 0.6f)] public float generatorBadgeHeight = 0.34f;

        /// <summary>경계가 아래 → 위로 엄격히 커지는가 (영역끼리 겹치지 않는 조건).</summary>
        public bool IsValid =>
            (inventoryAtBottom
                ? 0f < inventoryHeight && inventoryHeight < boardTop && boardTop < ordersTop
                : 0f < boardTop && boardTop < inventoryTop && inventoryTop < ordersTop) &&
            ordersTop < restoreTop && restoreTop < 1f &&
            IsRange(hudEnergyX) && IsRange(hudGoldX) && IsRange(hudRestoreX) &&
            hudEnergyX.y <= hudGoldX.x && hudGoldX.y <= hudRestoreX.x;

        private static bool IsRange(Vector2 r) => 0f <= r.x && r.x < r.y && r.y <= 1f;
    }
}
