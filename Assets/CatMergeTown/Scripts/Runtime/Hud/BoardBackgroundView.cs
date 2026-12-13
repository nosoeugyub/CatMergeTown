using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 머지 보드 화면 맨 뒤 배경 (T-067). UICanvas 의 첫 자식(형제 순서 0)으로 화면 전체에 늘어나 있고,
    /// 보드(BoardView)가 새 마을 모델을 연결할 때마다(ModelBound) 배경 그림(BoardBackgroundSet, 게임 전체 1개)을 다시 맞춘다.
    /// 구성: 이 오브젝트(화면 전체) ┬ Art  — Image + AspectRatioFitter(Envelope Parent): 비율을 지키며 화면을 꽉 채운다 (넘치는 쪽은 잘림)
    ///                              └ Dim  — 반투명 덮개 (보드 가독성, 색은 BoardBackgroundSet.dimColor)
    /// 씬 배치: 메뉴 CatMergeTown/Setup/Add Board Background To Main Scene.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class BoardBackgroundView : MonoBehaviour
    {
        public const string ArtObjectName = "Art";
        public const string DimObjectName = "Dim";

        [SerializeField] private BoardView board;
        [SerializeField] private BoardBackgroundSet backgrounds;
        [SerializeField] private Image art;
        [SerializeField] private AspectRatioFitter artFitter;
        [SerializeField] private Image dim;

        private bool _subscribed;

        public BoardView Board
        {
            get => board;
            set
            {
                if (board == value) return;
                Disconnect();
                board = value;
            }
        }

        public BoardBackgroundSet Backgrounds
        {
            get => backgrounds;
            set => backgrounds = value;
        }

        public Image Art => art;
        public AspectRatioFitter ArtFitter => artFitter;
        public Image Dim => dim;

        /// <summary>지금 배경을 보여 주는 마을 ID (아직 없으면 null).</summary>
        public string ShownVillageId { get; private set; }

        private void OnEnable() => Connect();
        private void OnDisable() => Disconnect();

        /// <summary>보드 이벤트에 연결한다. 이미 모델이 있으면 바로 그 마을 배경을 보인다 (EditMode 테스트에서 직접 부른다).</summary>
        public void Connect()
        {
            EnsureParts();
            if (board == null) return;
            if (!_subscribed)
            {
                board.ModelBound += OnModelBound;
                HomeProgress.TaskDone += OnHomeTaskDone;
                _subscribed = true;
            }
            if (board.Model != null) Show(board.VillageId);
        }

        public void Disconnect()
        {
            if (_subscribed)
            {
                if (board != null) board.ModelBound -= OnModelBound;
                HomeProgress.TaskDone -= OnHomeTaskDone;
            }
            _subscribed = false;
        }

        private void OnModelBound(BoardModel previous, BoardModel model)
        {
            if (model != null) Show(board.VillageId);
        }

        /// <summary>섬 홈에서 배경 마을의 과제를 고쳤다 → 고친 모습 배경으로 (A27).</summary>
        private void OnHomeTaskDone(string villageId, string taskId)
        {
            if (this == null) { HomeProgress.TaskDone -= OnHomeTaskDone; return; } // 화면이 먼저 사라졌다
            if (backgrounds != null && villageId == backgrounds.BaseVillageId) Show(ShownVillageId);
        }

        /// <summary>마을 배경으로 바꾼다 (고친 과제가 있으면 고친 모습). 그림이 없으면 false (배경 그림을 끈다).</summary>
        public bool Show(string villageId)
        {
            EnsureParts();
            ShownVillageId = villageId;
            var sprite = backgrounds != null ? backgrounds.GetBackground(villageId, HomeProgress.DoneForBoard(backgrounds.BaseVillageId)) : null;
            art.sprite = sprite;
            art.enabled = sprite != null;
            if (sprite != null && sprite.rect.height > 0f)
                artFitter.aspectRatio = sprite.rect.width / sprite.rect.height;
            if (backgrounds != null) dim.color = backgrounds.dimColor;
            if (sprite == null)
                Debug.LogWarning($"[CatMergeTown] 마을 {villageId} 의 보드 배경이 BoardBackgroundSet 에 없다");
            return sprite != null;
        }

        /// <summary>Art·Dim 자식이 없으면 만든다 (씬 조립 코드와 테스트가 같은 구성을 쓴다).</summary>
        public void EnsureParts()
        {
            var root = (RectTransform)transform;
            if (art == null) art = FindOrCreateImage(root, ArtObjectName);
            if (artFitter == null)
            {
                artFitter = art.GetComponent<AspectRatioFitter>();
                if (artFitter == null) artFitter = art.gameObject.AddComponent<AspectRatioFitter>();
            }
            artFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            art.type = Image.Type.Simple; // 배경: Simple, 화면 꽉 채움 (규격표 §3·§5)
            art.preserveAspect = true;
            art.raycastTarget = false;
            // T-054: 그림은 에셋 저장소(Addressables)에서 미리 불러온 뒤 Show 가 넣는다. 그 전(저장된 씬 포함)에는 빈 Image 를 그리지 않게 꺼 둔다.
            if (art.sprite == null) art.enabled = false;

            if (dim == null) dim = FindOrCreateImage(root, DimObjectName);
            Stretch((RectTransform)dim.transform);
            CmtImage.CreateSolidImage(dim.gameObject, backgrounds != null ? backgrounds.dimColor : dim.color); // 의도적인 단색 덮개
            dim.raycastTarget = false;

            // 그리는 순서: 그림 → 덮개
            art.transform.SetSiblingIndex(0);
            dim.transform.SetSiblingIndex(1);
        }

        private static Image FindOrCreateImage(RectTransform parent, string name)
        {
            var t = parent.Find(name);
            var go = t != null ? t.gameObject : new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt);
            return CmtImage.GetOrAdd(go);
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }
    }
}
