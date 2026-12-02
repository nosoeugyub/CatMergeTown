using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 왼쪽에 아이콘이 그려진 HUD 막대(ui_hud_*)용: 9-slice 테두리 배율을 칸 높이에 맞춘다.
    /// 그냥 Sliced 로 두면 칸이 원래 높이보다 클 때 위아래만 늘어나 아이콘(번개·코인·집)이 홀쭉해진다.
    /// 배율 = 그림 원래 높이 / 칸 높이 → 왼쪽 아이콘 칸이 가로세로 같은 비율로 커지고 가운데 띠만 옆으로 늘어난다.
    /// </summary>
    public sealed class SliceFitHeight : UIBehaviour
    {
        private Image _image;

        public static void Attach(Image image)
        {
            if (image == null) return;
            var fit = image.GetComponent<SliceFitHeight>();
            if (fit == null) fit = image.gameObject.AddComponent<SliceFitHeight>();
            fit.Apply();
        }

        /// <summary>그림 높이(px)·PPU·캔버스 기준 PPU·칸 높이로 정한 배율.</summary>
        public static float MultiplierFor(float spriteHeightPx, float spritePpu, float canvasPpu, float rectHeight)
        {
            if (spriteHeightPx <= 0f || spritePpu <= 0f || rectHeight <= 0f) return 1f;
            return spriteHeightPx / spritePpu * canvasPpu / rectHeight;
        }

        protected override void OnEnable() => Apply();

        protected override void OnRectTransformDimensionsChange() => Apply();

        public void Apply()
        {
            if (_image == null) _image = GetComponent<Image>();
            if (_image == null || _image.sprite == null || _image.type != Image.Type.Sliced) return;
            float h = _image.rectTransform.rect.height;
            if (h <= 0f) return;
            float canvasPpu = _image.canvas != null ? _image.canvas.referencePixelsPerUnit : 100f;
            float m = MultiplierFor(_image.sprite.rect.height, _image.sprite.pixelsPerUnit, canvasPpu, h);
            if (!Mathf.Approximately(m, _image.pixelsPerUnitMultiplier)) _image.pixelsPerUnitMultiplier = m;
        }
    }
}
