using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Economy;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 마을 홈 (가십하버 홈처럼): 섬 지도에서 마을을 고르면 먼저 그 마을 장면이 크게 열린다.
    /// - 장면을 끌어서 둘러보고, 주민이 장면 안에서 생활한다 (숨쉬기·거닐기).
    /// - 복구할 곳 위에 퀘스트 말풍선(골드 비용). 골드가 모이면 눌러서 복구 → 그 자리에 완료 표시, 장면 단계 그림이 바뀐다.
    /// - 왼쪽 아래 [머지] = 머지 보드 열기 (주문 납품으로 골드를 번다). 보드의 [홈] = 다시 이 화면.
    /// - 오른쪽 아래 [섬] = 섬 지도(로비).
    /// 데이터: LobbyLayout.homes (마을별 장면 그림·과제·주민). 완료한 과제는 PlayerPrefs (cmt.home.{마을}).
    /// LobbyScreenView 가 플레이 중에 같은 오브젝트에 붙인다 (씬 수정 없음).
    /// </summary>
    public sealed class VillageHomeView : MonoBehaviour
    {
        public const string RootName = "VillageHomeRoot";
        public const int SortingOrder = 45; // 보드 위, 로비(50) 아래

        private LobbyScreenView _lobby;
        private RectTransform _root, _viewport, _scene;
        private Image _sceneImage;
        private TMP_Text _goldText, _titleText;
        private readonly List<(RectTransform rt, Button btn, Image bg, TMP_Text label, LobbyLayout.HomeTask task)> _bubbles =
            new List<(RectTransform, Button, Image, TMP_Text, LobbyLayout.HomeTask)>();
        private readonly List<(RectTransform rt, float wander, float phase)> _residents = new List<(RectTransform, float, float)>();
        private readonly List<(Image img, string key)> _pending = new List<(Image, string)>();
        private string _villageId;
        private GoldWallet _gold;
        private Vector2 _cam = new Vector2(0.5f, 0.5f);

        public bool IsShown => _root != null && _root.gameObject.activeSelf;
        public string VillageId => _villageId;

        public void Init(LobbyScreenView lobby)
        {
            _lobby = lobby;
            _lobby.HomeButtonOpensLobby = false;
            _lobby.VillageEntered += Show;
            var inv = FindObjectOfType<CatMergeTown.Inventory.VillageInventoryPanel>(true);
            if (inv != null) inv.HomeClicked += OnBoardHomeClicked;
        }

        private void OnDestroy()
        {
            if (_lobby != null) _lobby.VillageEntered -= Show;
            if (_gold != null) _gold.Changed -= OnGold;
        }

        private void OnBoardHomeClicked()
        {
            var boot = _lobby != null ? _lobby.Boot : null;
            string id = boot != null && boot.Screen != null && boot.Screen.Board != null ? boot.Screen.Board.VillageId : _villageId;
            if (!string.IsNullOrEmpty(id) && Layout?.GetHome(id) != null) Show(id);
            else _lobby?.OpenFromVillage();
        }

        private LobbyLayout Layout => _lobby != null ? _lobby.Layout : null;

        // ───────── 열기·닫기 ─────────

        public void Show(string villageId)
        {
            var home = Layout?.GetHome(villageId);
            if (home == null) return; // 마을 홈이 없는 마을 = 예전처럼 바로 보드
            Build();
            _villageId = villageId;
            BindGold();
            Fill(home);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _cam = new Vector2(0.5f, 0.42f); // 처음엔 살짝 아래 (위쪽 UI 에 지붕 과제가 가리지 않게)
            ApplyCamera();
        }

        public void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void OpenMerge() => Hide();

        private void OpenIsland()
        {
            Hide();
            _lobby?.OpenFromVillage();
        }

        // ───────── 골드 ─────────

        private void BindGold()
        {
            var boot = _lobby != null ? _lobby.Boot : null;
            var wallet = boot != null && boot.Screen != null ? boot.Screen.Gold : null;
            if (wallet == _gold) { OnGold(0); return; }
            if (_gold != null) _gold.Changed -= OnGold;
            _gold = wallet;
            if (_gold != null) _gold.Changed += OnGold;
            OnGold(0);
        }

        private void OnGold(int _)
        {
            if (_goldText != null) _goldText.text = _gold != null ? _gold.Amount.ToString() : "-";
            RefreshBubbles();
        }

        // ───────── 과제 저장 ─────────

        private string PrefKey => "cmt.home." + _villageId;

        private HashSet<string> Done()
        {
            var set = new HashSet<string>();
            string raw = PlayerPrefs.GetString(PrefKey, "");
            foreach (var id in raw.Split(',')) if (!string.IsNullOrEmpty(id)) set.Add(id);
            return set;
        }

        private void MarkDone(string taskId)
        {
            var set = Done();
            set.Add(taskId);
            PlayerPrefs.SetString(PrefKey, string.Join(",", set));
            PlayerPrefs.Save();
        }

        /// <summary>과제 복구 (골드 차감). 성공하면 true.</summary>
        public bool TryRestore(LobbyLayout.HomeTask task)
        {
            if (task == null || _gold == null || Done().Contains(task.taskId)) return false;
            if (!_gold.TrySpend(task.cost)) return false;
            MarkDone(task.taskId);
            Haptics.Heavy();
            Fill(Layout.GetHome(_villageId));
            return true;
        }

        // ───────── 화면 ─────────

        private void Fill(LobbyLayout.VillageHome home)
        {
            var done = Done();
            int stage = home.stages.Count <= 1 || home.tasks.Count == 0 ? 0
                : Mathf.Clamp(done.Count * (home.stages.Count - 1) / home.tasks.Count, 0, home.stages.Count - 1);
            var sprite = home.stages.Count > 0 ? home.stages[stage] : null;
            CmtImage.ApplyIcon(_sceneImage, sprite, new Color(0.85f, 0.8f, 0.7f));
            var db = _lobby != null && _lobby.Boot != null ? _lobby.Boot.Database : null;
            var row = db != null ? db.GetVillage(_villageId) : null;
            _titleText.text = row != null ? row.Name : _villageId;

            foreach (Transform c in _scene) if (c != _sceneImage.transform) Destroy(c.gameObject);
            _bubbles.Clear();
            _residents.Clear();

            int i = 0;
            foreach (var r in home.residents)
            {
                if (r == null || r.sprite == null) continue;
                var rt = AdUi.Rect("Resident", _scene, r.scenePosition, r.scenePosition);
                rt.pivot = new Vector2(0.5f, 0f);
                var img = CmtImage.CreateIconImage(rt, r.sprite, Color.clear);
                img.raycastTarget = false;
                rt.sizeDelta = Vector2.one * (_viewport.rect.width * r.height);
                _residents.Add((rt, r.wander, i++ * 1.7f));
            }

            foreach (var t in home.tasks)
            {
                if (t == null) continue;
                bool isDone = done.Contains(t.taskId);
                var rt = AdUi.Rect("Task_" + t.taskId, _scene, t.scenePosition, t.scenePosition);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = isDone ? new Vector2(70f, 70f) : new Vector2(150f, 150f);
                if (isDone)
                {
                    var check = CmtImage.CreateSolidImage(rt, new Color(0.36f, 0.75f, 0.36f, 0.95f)); // 복구 완료 표시 (단색 원 대용)
                    check.raycastTarget = false;
                    AdUi.Text(AdUi.Stretch("Check", rt), "✓", 48, Color.white);
                    continue;
                }
                var bg = CmtImage.CreateSlicedImage(rt, Find("ui_panel"), new Color(1f, 0.98f, 0.92f, 0.97f));
                if (bg.sprite == null) _pending.Add((bg, "ui_panel"));
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                var task = t;
                btn.onClick.AddListener(() => TryRestore(task));
                var icon = CmtImage.CreateIconImage(AdUi.Rect("Coin", rt, new Vector2(0.22f, 0.42f), new Vector2(0.78f, 0.92f)),
                    CatMergeTown.Hud.TopHudView.CoinSprite(), Color.clear);
                icon.raycastTarget = false;
                var label = AdUi.Text(AdUi.Rect("Cost", rt, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.42f)), "", 30, new Color(0.3f, 0.2f, 0.12f));
                label.fontStyle = FontStyles.Bold;
                var title = AdUi.Text(AdUi.Rect("Title", rt, new Vector2(-0.5f, -0.32f), new Vector2(1.5f, -0.02f)), t.title, 26, Color.white);
                title.fontStyle = FontStyles.Bold;
                CmtText.SetOutline(title, new Color(0.25f, 0.15f, 0.08f), 0.25f);
                _bubbles.Add((rt, btn, bg, label, t));
            }
            RefreshBubbles();
        }

        private void RefreshBubbles()
        {
            int have = _gold != null ? _gold.Amount : 0;
            foreach (var b in _bubbles)
            {
                bool can = have >= b.task.cost;
                b.label.text = can ? "복구하기" : $"{have}/{b.task.cost}";
                b.bg.color = can ? new Color(0.75f, 0.95f, 0.6f, 0.97f) : new Color(1f, 0.98f, 0.92f, 0.97f);
            }
        }

        /// <summary>UI 틀: LobbyLayout 이 직접 참조하는 그림을 먼저 쓰고, 없으면 Addressables 에서 찾는다.</summary>
        private Sprite Find(string key)
        {
            var l = Layout;
            if (l != null)
            {
                if (key == "ui_panel" && l.panelSprite != null) return l.panelSprite;
                if (key == "ui_btn_primary" && l.buttonSprite != null) return l.buttonSprite;
                if (key == "ui_btn_secondary" && l.secondaryButtonSprite != null) return l.secondaryButtonSprite;
            }
            return CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>(key);
        }

        private void Update()
        {
            if (!IsShown) return;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var (img, key) = _pending[i];
                var sp = img != null ? Find(key) : null;
                if (img == null) { _pending.RemoveAt(i); continue; }
                if (sp == null) continue;
                CmtImage.ApplySliced(img, sp, img.color);
                _pending.RemoveAt(i);
            }
            float t = Time.unscaledTime, w = _viewport.rect.width;
            foreach (var (rt, wander, phase) in _residents)
            {
                float x = Mathf.Sin(t * 0.4f + phase) * wander * w;
                float hop = wander > 0f ? Mathf.Abs(Mathf.Sin(t * 5f + phase)) * rt.sizeDelta.y * 0.03f : 0f;
                rt.anchoredPosition = new Vector2(x, hop);
                float breathe = 1f + Mathf.Sin(t * 2.2f + phase) * 0.02f;
                float face = wander > 0f && Mathf.Cos(t * 0.4f + phase) < 0f ? -1f : 1f;
                rt.localScale = new Vector3(face * (2f - breathe), breathe, 1f);
            }
            foreach (var b in _bubbles) // 말풍선 살짝 둥실
                b.rt.localScale = Vector3.one * (1f + Mathf.Sin(t * 3f + b.rt.GetInstanceID()) * 0.03f);
        }

        // ───────── 끌어서 둘러보기 ─────────

        private void ApplyCamera()
        {
            if (_viewport == null || _scene == null) return;
            var vp = _viewport.rect.size;
            if (vp.x <= 0f) return;
            var sp = _sceneImage.sprite;
            float aspect = sp != null ? sp.rect.height / sp.rect.width : 16f / 9f;
            // 화면 높이를 꽉 채우고, 넓으면 좌우로 끌어 본다 (가십하버처럼 가까이)
            float h = Mathf.Max(vp.y, vp.x * aspect) * 1.12f;
            var size = new Vector2(h / aspect, h);
            _scene.sizeDelta = size;
            float mx = Mathf.Max(0f, (size.x - vp.x) * 0.5f), my = Mathf.Max(0f, (size.y - vp.y) * 0.5f);
            var off = new Vector2(-(_cam.x - 0.5f) * size.x, -(_cam.y - 0.5f) * size.y);
            off.x = Mathf.Clamp(off.x, -mx, mx);
            off.y = Mathf.Clamp(off.y, -my, my);
            _cam = new Vector2(0.5f - off.x / size.x, 0.5f - off.y / size.y);
            _scene.anchoredPosition = off;
        }

        private sealed class Drag : MonoBehaviour, IBeginDragHandler, IDragHandler
        {
            public VillageHomeView Owner;
            private Vector2 _last;
            public void OnBeginDrag(PointerEventData e) => _last = e.position;
            public void OnDrag(PointerEventData e)
            {
                var d = e.position - _last;
                _last = e.position;
                var canvas = Owner._root.GetComponentInParent<Canvas>();
                float s = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
                var size = Owner._scene.sizeDelta;
                Owner._cam -= new Vector2(d.x / s / size.x, d.y / s / size.y);
                Owner.ApplyCamera();
            }
        }

        // ───────── 만들기 ─────────

        private void Build()
        {
            if (_root != null) return;
            _root = AdUi.Stretch(RootName, transform.parent != null ? transform.parent : transform);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();

            var back = AdUi.Stretch("Backdrop", _root);
            CmtImage.CreateSolidImage(back, new Color(0.55f, 0.75f, 0.45f)); // 장면 밖 바탕 (단색)

            _viewport = AdUi.Stretch("SceneViewport", _root);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _scene = AdUi.Rect("Scene", _viewport, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _sceneImage = CmtImage.CreateIconImage(AdUi.Stretch("SceneArt", _scene), null, new Color(0.85f, 0.8f, 0.7f));
            _sceneImage.raycastTarget = true; // 끌기 입력
            _viewport.gameObject.AddComponent<Drag>().Owner = this;

            // 위: 마을 이름 + 골드
            var top = AdUi.Rect("TopBar", _root, new Vector2(0.03f, 0.925f), new Vector2(0.80f, 0.985f)); // 오른쪽 위는 [설정] 버튼 자리
            var titleBg = CmtImage.CreateSlicedImage(AdUi.Rect("Title", top, new Vector2(0f, 0f), new Vector2(0.6f, 1f)), Find("ui_panel"), new Color(1f, 0.97f, 0.88f, 0.95f));
            if (titleBg.sprite == null) _pending.Add((titleBg, "ui_panel"));
            _titleText = AdUi.Text(AdUi.Stretch("Text", titleBg.rectTransform), "", 34, new Color(0.3f, 0.2f, 0.12f));
            _titleText.fontStyle = FontStyles.Bold;
            var goldBg = CmtImage.CreateSlicedImage(AdUi.Rect("Gold", top, new Vector2(0.63f, 0f), new Vector2(1f, 1f)), Find("ui_panel"), new Color(1f, 0.97f, 0.88f, 0.95f));
            if (goldBg.sprite == null) _pending.Add((goldBg, "ui_panel"));
            CmtImage.CreateIconImage(AdUi.Rect("Coin", goldBg.rectTransform, new Vector2(0.04f, 0.1f), new Vector2(0.34f, 0.9f)),
                CatMergeTown.Hud.TopHudView.CoinSprite(), Color.clear).raycastTarget = false;
            _goldText = AdUi.Text(AdUi.Rect("Amount", goldBg.rectTransform, new Vector2(0.36f, 0f), new Vector2(0.96f, 1f)), "0", 34, new Color(0.3f, 0.2f, 0.12f));
            _goldText.fontStyle = FontStyles.Bold;

            // 아래: [머지] (왼쪽) · [섬] (오른쪽)
            var merge = AdUi.Button("MergeButton", _root, new Vector2(0.03f, 0.025f), new Vector2(0.33f, 0.115f),
                Find("ui_btn_primary"), new Color(1f, 0.8f, 0.3f), "머지", 44, OpenMerge, out var ml);
            ml.fontStyle = FontStyles.Bold;
            if (((Image)merge.targetGraphic).sprite == null) _pending.Add(((Image)merge.targetGraphic, "ui_btn_primary"));
            var island = AdUi.Button("IslandButton", _root, new Vector2(0.72f, 0.03f), new Vector2(0.97f, 0.1f),
                Find("ui_btn_secondary"), new Color(0.85f, 0.85f, 0.85f), "섬 지도", 32, OpenIsland, out _);
            if (((Image)island.targetGraphic).sprite == null) _pending.Add(((Image)island.targetGraphic, "ui_btn_secondary"));

            _root.gameObject.SetActive(false);
        }
    }
}
