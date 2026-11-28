using UnityEngine;
using UnityEngine.EventSystems;

namespace CatMergeTown.Inventory
{
    /// <summary>
    /// 마을 인벤토리 칸 1개의 입력. 탭 → 선택, 드래그해서 보드 빈칸에 놓기 → 꺼내기.
    /// 판정은 VillageInventoryPanel 이 한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class InventorySlotView : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private VillageInventoryPanel _panel;
        private RectTransform _content;
        private Vector2 _contentHome;

        public int Index { get; private set; }
        public bool IsDragging { get; private set; }

        internal void Init(VillageInventoryPanel panel, int index, RectTransform content)
        {
            _panel = panel;
            Index = index;
            _content = content;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_panel != null && !IsDragging) _panel.OnSlotClicked(Index);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_panel == null || !_panel.HasItemAt(Index) || _content == null) return;
            IsDragging = true;
            _contentHome = _content.anchoredPosition;
            transform.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            var parent = (RectTransform)_content.parent;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out var local))
                _content.anchoredPosition = local - parent.rect.center;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            IsDragging = false;
            _content.anchoredPosition = _contentHome;
            _panel.OnSlotDropped(Index, eventData.position, eventData.pressEventCamera);
        }

        private void OnDisable()
        {
            if (!IsDragging) return;
            IsDragging = false;
            if (_content != null) _content.anchoredPosition = _contentHome;
        }
    }
}
