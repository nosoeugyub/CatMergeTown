using UnityEngine;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 머지 보드 화면 영역(보드·인벤토리·주문·대표 장소·HUD)의 앵커를 BoardScreenLayoutConfig 대로 맞춘다.
    /// SafeAreaRoot 에 붙는다. 다른 화면 스크립트의 Start 전에 배치가 끝나도록 Awake 에서 적용한다.
    /// T-048: 앵커는 SafeAreaRoot 크기(화면 비율·안전 영역)에 따라 달라지므로, 크기가 바뀌면
    /// (SafeAreaFitter·CanvasScaler·Game 뷰 해상도 변경) 다시 맞춘다.
    /// 에셋 값을 바꾸면 다음 실행(또는 Apply 호출)부터 반영된다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public class BoardScreenLayoutApplier : MonoBehaviour
    {
        [SerializeField] private BoardScreenLayoutConfig config;

        [Header("영역 (비어 있으면 건너뛴다)")]
        [SerializeField] private RectTransform board;
        [SerializeField] private RectTransform inventory;
        [SerializeField] private RectTransform orders;
        [SerializeField] private RectTransform restore;
        [SerializeField] private RectTransform hud;

        [Header("HUD 항목 (SafeAreaRoot 바로 아래, HUD 띠 안에 놓는다)")]
        [SerializeField] private RectTransform hudEnergy;
        [SerializeField] private RectTransform hudGold;
        [SerializeField] private RectTransform hudRestore;

        public BoardScreenLayoutConfig Config
        {
            get => config;
            set => config = value;
        }

        public void SetRegions(RectTransform boardRt, RectTransform inventoryRt, RectTransform ordersRt,
            RectTransform restoreRt, RectTransform hudRt)
        {
            board = boardRt;
            inventory = inventoryRt;
            orders = ordersRt;
            restore = restoreRt;
            hud = hudRt;
        }

        public void SetHudItems(RectTransform energy, RectTransform gold, RectTransform restoreBar)
        {
            hudEnergy = energy;
            hudGold = gold;
            hudRestore = restoreBar;
        }

        public RectTransform Get(BoardScreenRegion region)
        {
            switch (region)
            {
                case BoardScreenRegion.Board: return board;
                case BoardScreenRegion.Inventory: return inventory;
                case BoardScreenRegion.Orders: return orders;
                case BoardScreenRegion.Restore: return restore;
                default: return hud;
            }
        }

        private Vector2 _appliedSize = new Vector2(-1f, -1f);

        private void Awake() => Apply();

        private void OnRectTransformDimensionsChange()
        {
            if (config == null || !config.IsValid) return;
            if ((AreaSize - _appliedSize).sqrMagnitude < 0.01f) return;
            Apply();
        }

        /// <summary>영역들이 놓이는 SafeAreaRoot(이 오브젝트) 의 크기 (캔버스 단위).</summary>
        public Vector2 AreaSize => transform is RectTransform rt ? rt.rect.size : Vector2.zero;

        /// <summary>앵커를 설정 값으로 맞춘다. 설정이 없거나 잘못되면 아무것도 바꾸지 않는다.</summary>
        public bool Apply()
        {
            if (config == null)
            {
                Debug.LogWarning("[CatMergeTown] BoardScreenLayoutApplier: BoardScreenLayoutConfig 가 없다");
                return false;
            }
            if (!config.IsValid)
            {
                Debug.LogError("[CatMergeTown] BoardScreenLayoutConfig 경계가 아래 → 위 순서가 아니다. 배치를 바꾸지 않는다");
                return false;
            }

            var size = AreaSize;
            _appliedSize = size;
            foreach (var region in BoardScreenLayout.AllRegions)
            {
                var rt = Get(region);
                if (rt == null) continue;
                BoardScreenLayout.GetAnchors(config, region, size, out var min, out var max);
                Set(rt, min, max);
            }

            SetHudItem(hudEnergy, config.hudEnergyX, size);
            SetHudItem(hudGold, config.hudGoldX, size);
            SetHudItem(hudRestore, config.hudRestoreX, size);
            return true;
        }

        private void SetHudItem(RectTransform rt, Vector2 x, Vector2 size)
        {
            if (rt == null) return;
            BoardScreenLayout.GetHudItemAnchors(config, x, size, out var min, out var max);
            Set(rt, min, max);
        }

        private static void Set(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }
    }
}
