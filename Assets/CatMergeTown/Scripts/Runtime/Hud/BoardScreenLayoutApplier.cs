using UnityEngine;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 머지 보드 화면 영역(보드·인벤토리·주문·대표 장소·HUD)의 앵커를 BoardScreenLayoutConfig 대로 맞춘다.
    /// SafeAreaRoot 에 붙는다. 다른 화면 스크립트의 Start 전에 배치가 끝나도록 Awake 에서 적용한다.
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

        /// <summary>상단 HUD 칸 (에너지·골드·다이아). 섬 지도에서도 같은 바를 보여 줄 때 쓴다 (12-08).</summary>
        public RectTransform HudEnergy => hudEnergy;
        public RectTransform HudGold => hudGold;
        public RectTransform HudDiamond => hudRestore;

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

        // T-091: 고정 높이 배치는 안전 영역 크기에 따라 앵커가 달라진다 → 크기가 바뀌면 다시 맞춘다
        // (첫 프레임 캔버스 크기 확정, 회전·노치 변화, 에디터 Game 뷰 해상도 변경)
        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && config != null && config.fixedBands) Apply();
        }

        private void LateUpdate()
        {
            if (config == null || !config.fixedBands) return;
            var size = SafeAreaSize();
            if ((size - _appliedSize).sqrMagnitude > 0.25f) Apply();
        }

        /// <summary>이 오브젝트(SafeAreaRoot)의 캔버스 단위 크기. 아직 레이아웃 전이면 기준 크기.</summary>
        public Vector2 SafeAreaSize()
        {
            var rt = transform as RectTransform;
            var s = rt != null ? rt.rect.size : Vector2.zero;
            return s.x > 1f && s.y > 1f ? s : BoardScreenLayoutConfig.ReferenceSafeArea;
        }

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

            var size = SafeAreaSize();
            _appliedSize = size;
            foreach (var region in BoardScreenLayout.AllRegions)
            {
                var rt = Get(region);
                if (rt == null) continue;
                BoardScreenLayout.GetAnchors(config, region, size, out var min, out var max);
                Set(rt, min, max);
            }

            SetHudItem(hudEnergy, config.hudEnergyX);
            SetHudItem(hudGold, config.hudGoldX);
            SetHudItem(hudRestore, config.hudRestoreX);
            return true;
        }

        private void SetHudItem(RectTransform rt, Vector2 x)
        {
            if (rt == null) return;
            BoardScreenLayout.GetHudItemAnchors(config, x, _appliedSize, out var min, out var max);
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
