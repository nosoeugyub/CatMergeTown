using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Loading
{
    /// <summary>
    /// 로딩 씬 화면 (T-064): 로고 Image · 진행 바 · 진행 문구.
    /// 진행 바는 채움 막대(Fill)의 anchorMax.x 를 진행률로 맞춘다 (복구율 막대와 같은 방식, 그림 없이도 동작).
    /// 오브젝트는 에디터 메뉴 CatMergeTown/Setup/Assemble Loading Scene 이 만든다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoadingSceneView : MonoBehaviour
    {
        [SerializeField] private Image logo;
        [Tooltip("진행 바 채움 막대. anchorMin.x = 0, anchorMax.x = 진행률")]
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private TMP_Text progressText;

        public Image Logo => logo;
        public RectTransform ProgressFill => progressFill;
        public TMP_Text ProgressText => progressText;

        /// <summary>마지막으로 넣은 진행률 (0~1).</summary>
        public float Progress { get; private set; }

        /// <summary>진행 바 채움 값 (0~1). 채움 막대의 anchorMax.x.</summary>
        public float FillAmount => progressFill != null ? progressFill.anchorMax.x : 0f;

        /// <summary>참조를 한 번에 넣는다 (씬 조립용).</summary>
        public void Bind(Image logoImage, RectTransform fill, TMP_Text text)
        {
            logo = logoImage;
            progressFill = fill;
            progressText = text;
            SetProgress(Progress);
        }

        /// <summary>진행률 0~1 을 진행 바에 표시한다. 범위를 벗어나면 잘라낸다.</summary>
        public void SetProgress(float progress)
        {
            if (float.IsNaN(progress)) progress = 0f;
            Progress = Mathf.Clamp01(progress);
            if (progressFill == null) return;
            progressFill.anchorMin = new Vector2(0f, progressFill.anchorMin.y);
            progressFill.anchorMax = new Vector2(Progress, progressFill.anchorMax.y);
        }

        /// <summary>진행 문구(지금 하는 단계)를 표시한다.</summary>
        public void SetStage(string text)
        {
            if (progressText != null) progressText.text = text ?? string.Empty;
        }
    }
}
