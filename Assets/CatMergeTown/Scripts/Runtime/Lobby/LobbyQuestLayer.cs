using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 로비 섬 = 홈 (가십하버 홈처럼 한 장소를 크게, 마을 장면으로 넘어가지 않는다).
    /// - 섬 지도 위 복구할 곳마다 퀘스트 말풍선 (코인 + 보유/비용). 골드가 모이면 눌러서 복구 → 완료 표시.
    /// - 오른쪽 아래 [머지] (T-096, SafeArea 안) = 지금 마을의 머지 보드 (주문 납품으로 골드를 번다). 보드의 [홈] = 다시 섬.
    /// - 위쪽 골드 표시.
    /// 데이터: LobbyLayout.homes[마을].tasks (mapPosition = 섬 지도 위 자리, 비용·선행 과제·역할 = homes.csv). 완료 기록 HomeProgress (PlayerPrefs cmt.home.{마을}).
    /// 12-04: 집 건물을 고치면 보드에 주민·생산기가 생기고(BoardScreenController.OnHomeTaskRestored), 해금 건물을 고치면 마을 완료 → 다음 마을.
    /// LobbyScreenView 가 플레이 중에 붙인다.
    /// </summary>
    public sealed class LobbyQuestLayer : MonoBehaviour
    {
        private LobbyScreenView _lobby;
        private RectTransform _layer;
        private TMP_Text _goldText;
        private GoldWallet _gold;
        private readonly List<(RectTransform rt, Image bg, TMP_Text label, LobbyLayout.HomeTask task)> _bubbles =
            new List<(RectTransform, Image, TMP_Text, LobbyLayout.HomeTask)>();
        private readonly List<RectTransform> _coins = new List<RectTransform>();
        private readonly Dictionary<LobbyLayout.HomeTask, string> _taskVillage = new Dictionary<LobbyLayout.HomeTask, string>();
        private readonly List<(RectTransform rt, float half)> _titles = new List<(RectTransform, float)>();
        private RectTransform _bubbleLayer;

        /// <summary>
        /// 퀘스트 말풍선만 담는 자체 캔버스 (12-03 폰 깜빡임 수정). 지도(8192 그림)와 같은 캔버스에 있으면
        /// 말풍선이 움직일 때마다 지도 캔버스 전체를 다시 만든다. 지도 내용(MapRect)을 그대로 덮어 같은 좌표를 쓴다.
        /// </summary>
        public RectTransform BubbleLayer => _bubbleLayer;
        private string _builtFor;
        private QuestStoryView _story;

        /// <summary>사연 창·복구 연출 (Init 뒤).</summary>
        public QuestStoryView Story => _story;

        /// <summary>섬 홈 [머지] 버튼 (로비를 처음 열 때 만든다. 그 전에는 null).</summary>
        public Button MergeButton { get; private set; }

        public void Init(LobbyScreenView lobby)
        {
            _lobby = lobby;
            _story = GetComponent<QuestStoryView>();
            if (_story == null) _story = gameObject.AddComponent<QuestStoryView>();
            _story.Init(lobby);
            _lobby.QuestLock = () => _story != null && _story.IsPlaying;
            _lobby.Shown += Rebuild;
            if (_lobby.IsShown) Rebuild();
        }

        private void OnDestroy()
        {
            if (_lobby != null) _lobby.Shown -= Rebuild;
            if (_gold != null) _gold.Changed -= OnGold;
        }

        private LobbyLayout Layout => _lobby != null ? _lobby.Layout : null;

        private Sprite Ui(string key)
        {
            var l = Layout;
            if (l != null)
            {
                if (key == "ui_panel" && l.panelSprite != null) return l.panelSprite;
                if (key == "ui_btn_primary" && l.buttonSprite != null) return l.buttonSprite;
            }
            return CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>(key);
        }

        private void Rebuild()
        {
            var root = _lobby.RootRect;
            var map = _lobby.MapRect;
            if (root == null || map == null) return;
            BindGold();
            if (_layer == null) BuildFixedUi(root);
            string vid = _lobby.CurrentVillageId;
            RefreshMergeIcon(vid);
            // 지금 마을 + 이미 완료했지만 안 고친 과제가 남은 마을 (나중에 와서 고칠 수 있다)
            var villages = new List<string>();
            if (Layout != null && Layout.homes != null)
                foreach (var h in Layout.homes)
                    if (h != null && (h.villageId == vid || _lobby.GetPinState(h.villageId) == LobbyPinState.Completed)) villages.Add(h.villageId);
            string key = string.Join(",", villages);
            if (_builtFor != key)
            {
                foreach (var b in _bubbles) if (b.rt != null) Destroy(b.rt.gameObject);
                foreach (var kv in _taskVillage) _lobby.SetRepairHighlight(kv.Value, kv.Key.taskId, false);
                _taskVillage.Clear();
                _bubbles.Clear();
                _coins.Clear();
                _titles.Clear();
                map = EnsureBubbleLayer(map);
                _builtFor = key;
                foreach (var v in villages) BuildBubbles(map, v, Layout.GetHome(v));
                SpreadBubbles(map);
            }
            RefreshBubbles();
        }

        // ───────── 골드 ─────────

        private void BindGold()
        {
            var boot = _lobby.Boot;
            var wallet = boot != null && boot.Screen != null ? boot.Screen.Gold : null;
            if (wallet == _gold) { OnGold(0); return; }
            if (_gold != null) _gold.Changed -= OnGold;
            _gold = wallet;
            if (_gold != null) _gold.Changed += OnGold;
            OnGold(0);
        }

        private void OnGold(int _)
        {
            if (_goldText != null) _goldText.text = _gold != null ? _gold.Amount.ToString() : "0";
            RefreshBubbles();
        }

        // ───────── 과제 ─────────

        /// <summary>이 마을 홈 과제 중 복구한 수 (섬 위 마을 그림 단계에 쓴다).</summary>
        public static int DoneCount(string vid) => string.IsNullOrEmpty(vid) ? 0 : Done(vid).Count;

        /// <summary>그 마을 홈 과제를 끝냈는지 (복구 오브젝트 그림 교체용).</summary>
        public static bool IsDone(string vid, string taskId) =>
            !string.IsNullOrEmpty(vid) && !string.IsNullOrEmpty(taskId) && Done(vid).Contains(taskId);

        private static HashSet<string> Done(string vid) => HomeProgress.Done(vid);

        /// <summary>지금 단계(치우기·고치기·꾸미기)에 낼 골드. 다 고쳤으면 0.</summary>
        public static int StepCost(string vid, LobbyLayout.HomeTask task)
        {
            int step = task != null ? HomeProgress.StepsDone(vid, task.taskId) : RepairSteps.Count;
            return step >= RepairSteps.Count ? 0 : RepairSteps.Cost(task.cost, step);
        }

        /// <summary>한 단계 복구 (골드 차감). 성공하면 true.</summary>
        public bool TryRestore(string vid, LobbyLayout.HomeTask task)
        {
            if (!Pay(vid, task, out bool complete, out int energy)) return false;
            Haptics.Heavy();
            _builtFor = null;
            Rebuild();
            _lobby.RefreshVillageArts(); // 섬 위 마을 그림을 다음 복구 단계로
            _lobby.PlayRestoreCelebration(vid, task.taskId); // 12-11 마을 활기: 반짝 + 주민 폴짝
            QuestStoryView.ShowEnergyReward(_lobby, vid, task, energy);
            if (complete) AfterRestore(vid, task);
            return true;
        }

        /// <summary>골드를 쓰고 한 단계를 기록한다 (화면은 바꾸지 않는다). complete = 이번에 다 고쳤다.</summary>
        private bool Pay(string vid, LobbyLayout.HomeTask task, out bool complete, out int energy)
        {
            complete = false;
            energy = 0;
            if (_lobby != null && _lobby.IsInputLocked) return false; // T-097 섬 홈 튜토리얼 안내 중·복구 연출 중
            var done = Done(vid);
            if (task == null || _gold == null || done.Contains(task.taskId) || !_gold.TrySpend(StepCost(vid, task))) return false;
            complete = HomeProgress.MarkStep(vid, task.taskId);
            if (!complete) return true; // 주민·생산기·상자는 다 고친 뒤에
            // 집 건물: 보드에 주민 주문·생산기 (보드는 로비 뒤에 열려 있다)
            if (_lobby != null && _lobby.Screen != null) energy = _lobby.Screen.OnHomeTaskRestored(vid, task.taskId);
            return true;
        }

        /// <summary>복구 연출 뒤: 해금 건물이면 마을 완료(→ 완료 화면·다음 마을). 그 밖에는 지도에 남는다.</summary>
        private void AfterRestore(string vid, LobbyLayout.HomeTask task)
        {
            if (task == null || _lobby == null || vid != _lobby.CurrentVillageId) return;
            if (task.unlockNext && _lobby.Screen != null) _lobby.Screen.CompleteVillageFromHome(vid);
        }

        /// <summary>말풍선을 눌렀다 → 사연 창. [고쳐 주기] 를 누르면 골드를 쓰고 복구 연출을 재생한다.</summary>
        public void OpenStory(string vid, LobbyLayout.HomeTask task)
        {
            if (_story == null || task == null || (_lobby != null && _lobby.IsInputLocked)) return;
            var portrait = PortraitOf(task.npcId, out var npcName);
            int step = HomeProgress.StepsDone(vid, task.taskId);
            if (step >= RepairSteps.Count) return;
            _story.Open(task, step, _gold != null ? _gold.Amount : 0, Ui("ui_panel"), Ui("ui_btn_primary"), portrait, npcName, () =>
            {
                if (!Pay(vid, task, out bool complete, out int energy)) return;
                HideBubbles();
                _story.PlayRestore(vid, task, step, Ui("ui_panel"), portrait, npcName, _lobby.RefreshVillageArts, () =>
                {
                    _builtFor = null;
                    Rebuild();
                    if (complete) AfterRestore(vid, task);
                }, energy);
                ApplyInputLock();
            });
        }

        private void HideBubbles()
        {
            foreach (var b in _bubbles) if (b.rt != null) b.rt.gameObject.SetActive(false);
        }

        private Sprite PortraitOf(string npcId, out string npcName)
        {
            npcName = "";
            var l = Layout;
            if (l == null || string.IsNullOrEmpty(npcId)) return null;
            if (npcId == "GUIDE") { npcName = l.guideName; return l.guideSprite; }
            foreach (var r in l.residents)
                if (r != null && r.npcId == npcId) return r.sprite;
            return null;
        }

        /// <summary>
        /// 지금 말풍선으로 띄우는 안 끝난 과제.
        /// 12-04 노드 구조: 과제에 선행 과제(requires)가 있는 마을은 선행 과제를 모두 고친 과제가 모두 뜬다 (A 를 고치면 B·C).
        /// 선행 과제가 하나도 없는 마을(옛 데이터)은 일반 과제 순서대로 max 개 + 스페셜 모두.
        /// </summary>
        public static List<LobbyLayout.HomeTask> OpenTasks(LobbyLayout.VillageHome home, ICollection<string> done, int max)
        {
            var list = new List<LobbyLayout.HomeTask>();
            if (home?.tasks == null) return list;
            if (home.tasks.Exists(t => t != null && t.requires != null && t.requires.Count > 0))
            {
                foreach (var t in home.tasks)
                    if (t != null && (done == null || !done.Contains(t.taskId)) &&
                        (t.requires == null || t.requires.TrueForAll(r => done != null && done.Contains(r))))
                        list.Add(t);
                return list;
            }
            int normal = 0;
            foreach (var t in home.tasks)
            {
                if (t == null || (done != null && done.Contains(t.taskId))) continue;
                if (t.special || normal++ < Mathf.Max(1, max)) list.Add(t);
            }
            return list;
        }

        /// <summary>지금 골드로 고칠 수 있는 과제가 하나라도 있는가 (보드 [홈] 안내용).</summary>
        public static bool CanRestoreAny(LobbyLayout layout, string vid, int gold)
        {
            var home = layout != null && !string.IsNullOrEmpty(vid) ? layout.GetHome(vid) : null;
            return home != null && OpenTasks(home, Done(vid), layout.maxQuestBubbles).Exists(t => StepCost(vid, t) <= gold);
        }

        /// <summary>
        /// 화면 가장자리 말풍선의 이름표를 안쪽으로 미는 거리 (가로, 화면 가운데 = 0). 말풍선이 화면 밖이면 0.
        /// </summary>
        /// <summary>크림 바탕용 제목 색 (흰 글자용 하늘색·금색 → 같은 뜻의 진한 색).</summary>
        public static string OnCream(string title) =>
            title?.Replace("#8FE3FF", "#1F7FA8").Replace("#FFD54A", "#B87800");

        public static float TitleShift(float x, float halfTitle, float halfScreen, float margin = 12f)
        {
            float limit = halfScreen - margin - halfTitle;
            if (Mathf.Abs(x) > halfScreen || limit < 0f) return 0f;
            return Mathf.Round(Mathf.Clamp(x, -limit, limit) - x);
        }

        private void BuildBubbles(RectTransform map, string vid, LobbyLayout.VillageHome home)
        {
            var done = Done(vid);
            var open = OpenTasks(home, done, Layout != null ? Layout.maxQuestBubbles : 3);
            foreach (var t in home.tasks)
            {
                if (t != null && !done.Contains(t.taskId) && !open.Contains(t)) continue; // 한 번에 몇 개만 — 끝내면 다음 과제가 뜬다
                if (t == null || t.mapPosition.x < 0f) continue;
                // 복구 그림이 따로 있는 곳은 그림이 바뀐 것으로 충분하다 → 완료 ✓ 표시를 남기지 않는다
                if (done.Contains(t.taskId) && HasRepairedArt(vid, t.taskId)) continue;
                var rt = AdUi.Rect("Quest_" + t.taskId, map, t.mapPosition, t.mapPosition);
                rt.pivot = new Vector2(0.5f, 0f);
                if (done.Contains(t.taskId))
                {
                    rt.sizeDelta = new Vector2(56f, 56f);
                    var ok = CmtImage.CreateSolidImage(rt, new Color(0.36f, 0.75f, 0.36f, 0.95f)); // 복구 완료 표시
                    ok.raycastTarget = false;
                    AdUi.Text(AdUi.Stretch("Check", rt), "✓", 40, Color.white);
                    _bubbles.Add((rt, null, null, t));
                    continue;
                }
                // 12-11 아트 A09: 망치 배지·빨간 점·알약·제목 4조각이 세로로 쌓여 어수선했다
                //  → 받은 말풍선 카드(ui_bubble_task, 9-slice) + 꼬리(ui_bubble_task_tail) 하나 안에 [망치][코인 5/10] 한 줄 + 제목 한 줄.
                //  카드 묶음("Card")째로 화면 끝에서 안쪽으로 민다 (예전엔 제목만). 핀 = 꼬리 끝.
                rt.sizeDelta = new Vector2(BubbleSize, BubbleSize);
                var btn = rt.gameObject.AddComponent<Button>();
                var task = t;
                btn.onClick.AddListener(() => OpenStory(vid, task));

                var tailSprite = Ui("ui_bubble_task_tail");
                var tail = AdUi.Rect("Tail", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                tail.pivot = new Vector2(0.5f, 0f);
                tail.sizeDelta = new Vector2(44f, 33f);
                if (tailSprite != null) CmtImage.CreateIconImage(tail, tailSprite, Color.white).raycastTarget = false;

                var card = AdUi.Rect("Card", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                card.pivot = new Vector2(0.5f, 0f);
                var cardImg = CmtImage.CreateSlicedImage(card, Ui("ui_bubble_task") ?? Ui("ui_panel"), Color.white);
                cardImg.raycastTarget = true; // 카드 어디를 눌러도 사연이 열린다 (부모 버튼으로 전달)
                btn.targetGraphic = cardImg;

                var title = AdUi.Text(AdUi.Stretch("Text", AdUi.Rect("Title", card, new Vector2(0f, 0f), new Vector2(1f, 0f))), OnCream(t.DisplayTitle) + StepTag(vid, t), 26, new Color(0.3f, 0.2f, 0.12f));
                title.fontStyle = FontStyles.Bold;
                title.raycastTarget = false;
                title.enableWordWrapping = false;
                float titleW = Mathf.Min(title.preferredWidth, CardMaxTitleWidth);
                float cardW = Mathf.Max(CardRowWidth + CardPad * 2f, titleW + CardPad * 2f);
                card.sizeDelta = new Vector2(cardW, CardHeight);
                card.anchoredPosition = new Vector2(0f, CardLift);
                rt.sizeDelta = new Vector2(cardW, CardLift + CardHeight); // 첫 복구 안내 손가락·강조가 카드 전체를 가리키게
                var titleRt = (RectTransform)title.transform.parent;
                titleRt.pivot = new Vector2(0.5f, 0f);
                titleRt.anchoredPosition = new Vector2(0f, CardPad - 2f);
                titleRt.sizeDelta = new Vector2(-CardPad * 2f, 40f);
                title.overflowMode = TextOverflowModes.Ellipsis;

                // 윗줄: [망치 배지 72] [코인 + 5/10 알약]
                float rowY = CardHeight - CardPad - CardBadge * 0.5f;
                float left = -CardRowWidth * 0.5f;
                var badgeRt = AdUi.Rect("Badge", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                badgeRt.sizeDelta = new Vector2(CardBadge, CardBadge);
                badgeRt.anchoredPosition = new Vector2(left + CardBadge * 0.5f, rowY);
                var badge = CmtImage.CreateIconImage(badgeRt, CatMergeTown.Board.BoardBadgeIcons.Hammer(), new Color(1f, 0.95f, 0.85f));
                badge.raycastTarget = false;
                var pillRt = AdUi.Rect("Pill", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                float pillW = CardRowWidth - CardBadge - 8f;
                pillRt.sizeDelta = new Vector2(pillW, 54f);
                pillRt.anchoredPosition = new Vector2(left + CardBadge + 8f + pillW * 0.5f, rowY);
                var bg = CmtImage.CreateSlicedImage(pillRt, Ui("ui_panel"), new Color(1f, 0.98f, 0.92f, 0.97f));
                bg.raycastTarget = false;
                var coin = AdUi.Rect("Coin", pillRt, new Vector2(0.03f, 0.12f), new Vector2(0.26f, 0.88f));
                CmtImage.CreateIconImage(coin, CatMergeTown.Hud.TopHudView.CoinSprite(), Color.clear).raycastTarget = false;
                _coins.Add(coin);
                var label = AdUi.Text(AdUi.Rect("Cost", pillRt, new Vector2(0.28f, 0.08f), new Vector2(0.93f, 0.92f)), "", 28, new Color(0.3f, 0.2f, 0.12f)); // 12-14: 코인과 겹치지 않고 알약 오른쪽 끝 안쪽에서 끝난다
                label.fontStyle = FontStyles.Bold;
                label.raycastTarget = false;
                label.enableWordWrapping = false;
                CmtText.Fit(label, TextSlots.HomeCost); // 12-14: 뒤 마을은 "1234/2345" 처럼 길다
                label.overflowMode = TextOverflowModes.Truncate; // 가장 작게 줄여도 넘치면 칸 안에서 자른다 (밖으로 삐져나가지 않게)
                _titles.Add((card, cardW * 0.5f));
                _taskVillage[t] = vid;
                // 12-06: 고칠 수 있으면 카드 오른쪽 위 빨간 점 (rt 바로 아래 — RedDotName 으로 찾는다)
                var dot = AdUi.Rect(RedDotName, card, new Vector2(1f, 1f), new Vector2(1f, 1f));
                dot.sizeDelta = new Vector2(38f, 38f);
                dot.anchoredPosition = new Vector2(-4f, -4f);
                CmtImage.CreateIconImage(dot, HomeRestoreHint.BadgeCircle(), Color.clear).raycastTarget = false;
                dot.gameObject.SetActive(false);
                _bubbles.Add((rt, bg, label, t));
            }
        }

        /// <summary>12-14 성엽님: 가까운 과제 말풍선 카드가 서로 겹친다 → 지도 단위로 벌려 둔다 (마을 사이도).</summary>
        private void SpreadBubbles(RectTransform map)
        {
            var size = map.rect.size;
            if (size.x <= 0f || size.y <= 0f || _bubbles.Count < 2) return;
            var rects = new List<Rect>();
            foreach (var b in _bubbles)
            {
                var a = b.rt.anchorMin;
                var sz = b.rt.sizeDelta;
                rects.Add(new Rect(a.x * size.x - sz.x * 0.5f, a.y * size.y, sz.x, sz.y)); // pivot = 아래 가운데
            }
            var offs = Spread(rects, BubbleGap);
            for (int i = 0; i < _bubbles.Count; i++) _bubbles[i].rt.anchoredPosition += offs[i];
        }

        /// <summary>말풍선 카드 사이 최소 간격 (지도 단위).</summary>
        public const float BubbleGap = 14f;

        /// <summary>
        /// 겹치는 칸들을 서로 밀어 겹치지 않게 하는 이동량 (12-14). 덜 겹친 쪽(가로·세로)으로 반씩 민다.
        /// 가로로 밀 때는 원래 왼쪽에 있던 칸이 계속 왼쪽, 세로는 아래 칸이 아래 (꼬리 순서가 뒤집히지 않게).
        /// </summary>
        public static Vector2[] Spread(IList<Rect> rects, float gap, int iterations = 60)
        {
            int n = rects.Count;
            var off = new Vector2[n];
            for (int it = 0; it < iterations; it++)
            {
                bool moved = false;
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        var a = rects[i]; a.position += off[i];
                        var b = rects[j]; b.position += off[j];
                        float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) + gap;
                        float oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) + gap;
                        if (ox <= 0f || oy <= 0f) continue;
                        moved = true;
                        if (ox <= oy * 1.4f)
                        {
                            float d = (rects[i].center.x <= rects[j].center.x ? 1f : -1f) * (ox * 0.5f + 0.01f);
                            off[i].x -= d; off[j].x += d;
                        }
                        else
                        {
                            float d = (rects[i].yMin <= rects[j].yMin ? 1f : -1f) * (oy * 0.5f + 0.01f);
                            off[i].y -= d; off[j].y += d;
                        }
                    }
                if (!moved) break;
            }
            return off;
        }

        /// <summary>말풍선 제목 뒤 단계 표시 " 1/3".</summary>
        private static string StepTag(string vid, LobbyLayout.HomeTask task) =>
            $" <size=22><color=#B87800>{HomeProgress.StepsDone(vid, task.taskId) + 1}/{RepairSteps.Count}</color></size>";

        private bool HasRepairedArt(string vid, string taskId)
        {
            var art = Layout != null ? Layout.GetVillageArt(vid) : null;
            return art != null && art.objects != null && art.objects.Exists(o => o != null && o.taskId == taskId && o.repaired != null);
        }

        private void RefreshBubbles()
        {
            int have = _gold != null ? _gold.Amount : 0;
            foreach (var b in _bubbles)
            {
                if (b.label == null) continue;
                int cost = _taskVillage.TryGetValue(b.task, out var costVid) ? StepCost(costVid, b.task) : b.task.cost;
                bool can = have >= cost;
                // 12-11 아트 A10: 같은 자리 글자가 "복구하기" ↔ "5/10" 으로 바뀌었다 → 글자 없이 색으로 (초록 알약 = 고칠 수 있음, 비용만)
                b.label.text = can ? cost.ToString() : $"{have}/{cost}";
                b.bg.color = can ? CanRepairPill : new Color(1f, 0.98f, 0.92f, 0.97f);
                if (_taskVillage.TryGetValue(b.task, out var tv)) _lobby.SetRepairHighlight(tv, b.task.taskId, can); // 12-11 3-3 건물 밝기 펄스
                var dot = DotOf(b.rt);
                if (dot != null) dot.gameObject.SetActive(can);
            }
            ApplyInputLock();
        }

        /// <summary>그 과제의 복구 말풍선 (없거나 완료 표시면 null). 12-06 첫 복구 안내가 가리킨다.</summary>
        public RectTransform BubbleOf(string taskId)
        {
            foreach (var b in _bubbles)
                if (b.label != null && b.task != null && b.task.taskId == taskId) return b.rt;
            return null;
        }

        /// <summary>그 과제 말풍선 오른쪽 위 빨간 점이 보인다 (골드가 모여 고칠 수 있을 때, 12-06).</summary>
        public bool IsRedDotShown(string taskId)
        {
            var rt = BubbleOf(taskId);
            var dot = DotOf(rt);
            return dot != null && dot.gameObject.activeSelf;
        }

        /// <summary>말풍선의 빨간 점 (12-11 A09 부터 카드 안).</summary>
        private static Transform DotOf(RectTransform bubble)
        {
            if (bubble == null) return null;
            var dot = bubble.Find("Card/" + RedDotName);
            return dot != null ? dot : bubble.Find(RedDotName);
        }

        public const string RedDotName = "RedDot";

        /// <summary>12-11 복구 말풍선 한 변 (예전 140x124 패널 → 작은 망치 배지). A09 부터는 카드 크기로 다시 정한다.</summary>
        public const float BubbleSize = 104f;

        /// <summary>고칠 수 있을 때 비용 알약 색 (12-11 A10, 진갈색 글자가 읽히는 밝은 초록).</summary>
        public static readonly Color CanRepairPill = new Color(0.66f, 0.9f, 0.5f, 1f);

        // 12-11 아트 A09 말풍선 카드 치수 (캔버스 단위)
        public const float CardHeight = 140f, CardLift = 28f, CardPad = 16f, CardBadge = 68f, CardRowWidth = 252f, CardMaxTitleWidth = 300f;

        /// <summary>복구 퀘스트 말풍선이 지금 눌리는가 (테스트·튜토리얼 확인용).</summary>
        public bool AnyQuestInteractable
        {
            get
            {
                foreach (var b in _bubbles)
                {
                    var btn = b.rt != null ? b.rt.GetComponent<Button>() : null;
                    if (btn != null && btn.interactable) return true;
                }
                return false;
            }
        }

        /// <summary>T-097: 섬 홈 튜토리얼 안내 중에는 퀘스트 말풍선을 누를 수 없게 하고, [머지] 는 MergeLock 을 따른다.</summary>
        public void ApplyInputLock()
        {
            bool locked = _lobby != null && _lobby.IsInputLocked;
            foreach (var b in _bubbles)
            {
                var btn = b.rt != null ? b.rt.GetComponent<Button>() : null;
                if (btn != null) btn.interactable = !locked;
            }
            if (MergeButton != null) MergeButton.interactable = _lobby == null || !_lobby.IsMergeLocked;
            if (GoalButton != null) GoalButton.interactable = !locked;
            // 12-08 피드백: 버튼 틀만 흐려지고 밀 바구니 그림은 그대로였다 → 그림도 같이 흐리게
            if (_mergeIcon != null && _mergeIcon.sprite != null) _mergeIcon.color = MergeButton == null || MergeButton.interactable ? Color.white : DimmedIconColor;
        }

        public const string GoalButtonName = "GoalButton";
        public const float GoalButtonSize = 170f; // 12-11 아트 A12: [머지] 와 같은 크기

        /// <summary>섬 홈 [목표로] 버튼 (왼쪽 아래).</summary>
        public Button GoalButton { get; private set; }

        /// <summary>
        /// 지금 목표 위치 (지도 정규화 좌표): 고칠 수 있게 열린 과제 말풍선 중 첫 번째(데이터 순서), 없으면 지금 마을 핀.
        /// </summary>
        public Vector2 GoalPosition()
        {
            foreach (var b in _bubbles)
                if (b.label != null && b.task != null && b.task.mapPosition.x >= 0f) return b.task.mapPosition;
            string vid = _lobby != null ? _lobby.CurrentVillageId : null;
            return _lobby != null ? _lobby.GetPinPosition(vid) : new Vector2(0.5f, 0.5f);
        }

        /// <summary>[목표로]: 목표 위치로 지도를 쭉 끌어 옮긴다.</summary>
        public bool GoToGoal() => _lobby != null && _lobby.GlideCamera(GoalPosition());

        /// <summary>[머지] 버튼이 눌리지 않을 때 그림 색 (버튼 틀의 기본 비활성 색과 비슷하게).</summary>
        public static readonly Color DimmedIconColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);

        /// <summary>[머지] 버튼 생산기 그림 (테스트용).</summary>
        public Image MergeIcon => _mergeIcon;

        /// <summary>코인이 통통 튀는 주기(초)와 높이(캔버스 단위).</summary>
        public const float CoinHopPeriod = 2.4f, CoinHopHeight = 10f;

        /// <summary>
        /// 12-03: 말풍선 전체를 매 프레임 키웠다 줄이면(이전 숨쉬기) 글자(TMP)·9칸 테두리가 매 프레임 다시 계산돼 폰에서 깜빡여 보였다.
        /// 이제 말풍선은 가만히 두고 코인만 주기마다 한 번 통통 튄다 (정수 단위로 옮겨 글자가 떨리지 않는다).
        /// </summary>
        public static float CoinHopOffset(float time, int index)
        {
            float local = Mathf.Repeat(time + index * 0.37f, CoinHopPeriod);
            const float hop = 0.45f;
            if (local > hop) return 0f;
            return Mathf.Round(Mathf.Sin(local / hop * Mathf.PI) * CoinHopHeight);
        }

        // ───────── 지도에서도 보드와 같은 상단 바 (12-08 피드백) ─────────

        private RectTransform _goldBg;
        private CatMergeTown.Hud.BoardScreenLayoutApplier _hudSource;
        private bool _hudOnMap;

        /// <summary>섬 지도 위로 올린 보드 상단 HUD 의 캔버스 순서: 지도(50) 위, 팝업(70) 아래.</summary>
        public const int HudOnMapSortingOrder = 55;

        /// <summary>지금 보드 상단 HUD(에너지·골드·다이아)를 지도 위에 보여 주고 있다.</summary>
        public bool IsBoardHudOnMap => _hudOnMap;

        /// <summary>
        /// 12-08 피드백 "지도와 게임의 상단 바가 다르고 지도엔 에너지가 없다" → 지도가 열려 있는 동안 보드의 상단 HUD 를
        /// 자체 캔버스로 지도 위에 올려 같은 바를 쓴다. 지도 전용 골드 칸은 숨긴다. (보드 HUD 가 없으면 예전 골드 칸 그대로)
        /// </summary>
        public void SyncBoardHud(bool lobbyShown)
        {
            if (_hudSource == null) _hudSource = FindObjectOfType<CatMergeTown.Hud.BoardScreenLayoutApplier>(true);
            if (_hudSource == null || _hudSource.HudGold == null) return;
            if (_goldBg != null && _goldBg.gameObject.activeSelf) _goldBg.gameObject.SetActive(false);
            if (lobbyShown == _hudOnMap) return;
            _hudOnMap = lobbyShown;
            foreach (var rt in new[] { _hudSource.HudEnergy, _hudSource.HudGold, _hudSource.HudDiamond })
            {
                if (rt == null) continue;
                var c = rt.GetComponent<Canvas>();
                if (c == null)
                {
                    c = rt.gameObject.AddComponent<Canvas>();
                    var parentCanvas = rt.parent != null ? rt.parent.GetComponentInParent<Canvas>() : null;
                    if (parentCanvas != null) c.additionalShaderChannels = parentCanvas.rootCanvas.additionalShaderChannels;
                    rt.gameObject.AddComponent<GraphicRaycaster>();
                }
                c.overrideSorting = lobbyShown;
                c.sortingOrder = lobbyShown ? HudOnMapSortingOrder : 0;
            }
        }

        private void Update()
        {
            if (_lobby != null) SyncBoardHud(_lobby.IsShown);
            if (_lobby == null || !_lobby.IsShown) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < _coins.Count; i++)
            {
                var c = _coins[i];
                if (c == null) continue;
                var p = new Vector2(0f, CoinHopOffset(t, i));
                if (c.anchoredPosition != p) c.anchoredPosition = p; // 바뀔 때만 (멈춰 있는 동안은 다시 그리지 않음)
            }
            ApplyCameraHide(_lobby.IsCameraMoving && !_lobby.IsGlidingByUser);
        }

        private CanvasGroup _layerGroup;
        private bool _uiHidden;

        /// <summary>카메라 이동 중이라 골드·[머지] 같은 고정 UI를 숨겼다 (12-08 피드백).</summary>
        public bool IsUiHiddenForCamera => _uiHidden;

        /// <summary>
        /// 12-08 피드백: 다음 마을로 카메라가 가는 동안 고정 UI(골드·[머지])를 위아래로 잠깐 치우고 누를 수 없게 한다.
        /// 도착하면 되돌린다. 위쪽 UI는 위로, 아래쪽 UI는 아래로 빠지며 흐려진다.
        /// </summary>
        public void ApplyCameraHide(bool hide)
        {
            if (_layer == null || hide == _uiHidden) return;
            _uiHidden = hide;
            if (_layerGroup == null) _layerGroup = _layer.GetComponent<CanvasGroup>();
            if (_layerGroup == null) _layerGroup = _layer.gameObject.AddComponent<CanvasGroup>();
            _layerGroup.blocksRaycasts = !hide;
            CatMergeTown.UI.UiTween.Fade(_layerGroup, hide ? 0f : 1f, 0.2f);
            foreach (Transform child in _layer)
            {
                var rt = child as RectTransform;
                if (rt == null) continue;
                if (!_hideBase.TryGetValue(rt, out var basePos)) _hideBase[rt] = basePos = rt.anchoredPosition;
                bool top = rt.anchorMin.y >= 0.5f;
                var to = hide ? basePos + new Vector2(0f, (top ? 1f : -1f) * CameraHideSlide) : basePos;
                if (CatMergeTown.UI.UiTween.Live) CatMergeTown.UI.UiTween.MoveAnchored(rt, to, 0.2f, CatMergeTown.UI.UiTween.OutCubic);
                else rt.anchoredPosition = to;
            }
        }

        private readonly Dictionary<RectTransform, Vector2> _hideBase = new Dictionary<RectTransform, Vector2>();

        /// <summary>카메라 이동 중 고정 UI가 위아래로 빠지는 거리 (캔버스 단위).</summary>
        public const float CameraHideSlide = 160f;

        private void LateUpdate()
        {
            if (_lobby == null || !_lobby.IsShown || _lobby.RootRect == null) return;
            var root = _lobby.RootRect;
            foreach (var (rt, half) in _titles)
            {
                if (rt == null) continue;
                var bubble = rt.parent;
                float scale = bubble.lossyScale.x / Mathf.Max(1e-5f, root.lossyScale.x); // 핀치 줌
                if (scale <= 0f) continue;
                float shift = TitleShift(root.InverseTransformPoint(bubble.position).x - root.rect.center.x, half * scale, root.rect.width * 0.5f) / scale;
                if (Mathf.Abs(rt.anchoredPosition.x - shift) > 0.5f) rt.anchoredPosition = new Vector2(shift, rt.anchoredPosition.y);
            }
        }

        private RectTransform EnsureBubbleLayer(RectTransform map)
        {
            if (_bubbleLayer != null && _bubbleLayer.parent == map)
            {
                _bubbleLayer.SetAsLastSibling();
                return _bubbleLayer;
            }
            _bubbleLayer = AdUi.Stretch("QuestBubbles", map);
            var c = _bubbleLayer.gameObject.AddComponent<Canvas>(); // 중첩 캔버스: 정렬은 부모를 따르고 다시 그리기만 따로
            var parentCanvas = map.GetComponentInParent<Canvas>();
            if (parentCanvas != null) c.additionalShaderChannels = parentCanvas.rootCanvas.additionalShaderChannels; // 글자 외곽선 채널
            _bubbleLayer.gameObject.AddComponent<GraphicRaycaster>(); // 말풍선 버튼 누르기
            _bubbleLayer.SetAsLastSibling();
            return _bubbleLayer;
        }

        // ───────── [머지]·골드 ─────────

        /// <summary>섬 홈 [머지] 아이콘 버튼 한 변 (캔버스 단위, 보드 하단 아이콘 버튼보다 조금 크다).</summary>
        public const float MergeIconSize = 170f; // 12-11 아트 A12: [목표로] 와 같은 크기
        private Image _mergeIcon;

        /// <summary>[머지] 아이콘 = 지금 마을의 첫 생산기 그림 (마을 1 밀 바구니, 마을 2 과일 바구니).</summary>
        public string MergeIconGenerator { get; private set; }

        private void RefreshMergeIcon(string vid)
        {
            if (_mergeIcon == null) return;
            var db = _lobby.Screen != null && _lobby.Screen.Board != null ? _lobby.Screen.Board.Database : null;
            // 12-06: 보드는 게임 전체 1개 — 처음 생산기(밀 바구니) 그림
            string gen = db != null && db.StartBoard.BoardLayout.Count > 0 ? db.StartBoard.BoardLayout[0].GenId : null;
            if (gen == MergeIconGenerator && _mergeIcon.sprite != null) return;
            MergeIconGenerator = gen;
            CmtImage.ApplyIcon(_mergeIcon, gen != null ? db.Icons?.GetGeneratorIcon(gen) : null, new Color(1f, 0.8f, 0.3f));
            if (MergeButton != null && !MergeButton.interactable && _mergeIcon.sprite != null) _mergeIcon.color = DimmedIconColor;
        }

        /// <summary>홈 하단 버튼 아래 글자 (12-11 아트 A12: 두 버튼 같은 모양 — 크림 틀 위 진갈색 28pt, 규칙 4).</summary>
        private static void BottomLabel(RectTransform button, string text)
        {
            var label = AdUi.Text(AdUi.Rect("Label", button, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.3f)), text, 28, new Color(0.3f, 0.17f, 0.08f));
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
        }

        private void BuildFixedUi(RectTransform root)
        {
            _layer = AdUi.Stretch("QuestUi", root);
            var goldBg = CmtImage.CreateSlicedImage(AdUi.Rect("Gold", _layer, new Vector2(0.03f, 0.93f), new Vector2(0.36f, 0.985f)),
                Ui("ui_panel"), new Color(1f, 0.97f, 0.88f, 0.95f));
            _goldBg = goldBg.rectTransform;
            goldBg.raycastTarget = false;
            CmtImage.CreateIconImage(AdUi.Rect("Coin", goldBg.rectTransform, new Vector2(0.04f, 0.1f), new Vector2(0.34f, 0.9f)),
                CatMergeTown.Hud.TopHudView.CoinSprite(), Color.clear).raycastTarget = false;
            _goldText = AdUi.Text(AdUi.Rect("Amount", goldBg.rectTransform, new Vector2(0.36f, 0f), new Vector2(0.96f, 1f)), "0", 34, new Color(0.3f, 0.2f, 0.12f));
            _goldText.fontStyle = FontStyles.Bold;
            // T-096: [머지] = 오른쪽 아래 (가십하버 홈의 보드 버튼 자리). _layer 는 로비 루트(SafeArea 안)를 채우므로 노치·홈 바에 가리지 않는다.
            var l = Layout;
            var aMin = l != null ? l.mergeButtonAnchorMin : LobbyLayout.DefaultMergeButtonAnchorMin;
            var aMax = l != null ? l.mergeButtonAnchorMax : LobbyLayout.DefaultMergeButtonAnchorMax;
            // 12-04 T-110: 글자 버튼 → 아이콘 버튼 (보드 하단 [인벤토리]·[홈] 과 같은 칸 틀 + 지금 마을 생산기 그림 + 작은 이름)
            var corner = new Vector2(aMax.x, aMin.y);
            var mrt = AdUi.Rect("MergeButton", _layer, corner, corner);
            mrt.pivot = new Vector2(1f, 0f);
            mrt.sizeDelta = new Vector2(MergeIconSize, MergeIconSize);
            var bar = FindObjectOfType<CatMergeTown.Inventory.VillageInventoryPanel>(true);
            var frame = CmtImage.CreateSlicedImage(mrt, bar != null && bar.SlotSprite != null ? bar.SlotSprite : Ui("ui_btn_primary"), new Color(1f, 0.95f, 0.82f));
            MergeButton = mrt.gameObject.AddComponent<Button>();
            MergeButton.targetGraphic = frame;
            MergeButton.onClick.AddListener(() => _lobby.OpenMerge());
            // 12-05: "머지" 글자 없이 생산기 그림만 (성엽님 폴리싱 요청)
            // 12-11 아트 A12: 두 버튼 모두 [그림 + 짧은 외곽선 글자] — [머지] 는 "보드" 로 가는 뜻이 보이게
            _mergeIcon = CmtImage.CreateIconImage(AdUi.Rect("Icon", mrt, new Vector2(0.16f, 0.3f), new Vector2(0.84f, 0.94f)));
            _mergeIcon.raycastTarget = false;
            BottomLabel(mrt, "보드");

            // 12-08 피드백: [목표로] = 왼쪽 아래. 누르면 다음에 고칠 건물(없으면 지금 마을)로 지도가 쭉 끌려간다.
            var grt = AdUi.Rect(GoalButtonName, _layer, new Vector2(1f - aMax.x, aMin.y), new Vector2(1f - aMax.x, aMin.y));
            grt.pivot = new Vector2(0f, 0f);
            grt.sizeDelta = new Vector2(GoalButtonSize, GoalButtonSize);
            var gframe = CmtImage.CreateSlicedImage(grt, bar != null && bar.SlotSprite != null ? bar.SlotSprite : Ui("ui_btn_primary"), new Color(1f, 0.95f, 0.82f));
            GoalButton = grt.gameObject.AddComponent<Button>();
            GoalButton.targetGraphic = gframe;
            GoalButton.onClick.AddListener(() => GoToGoal());
            var gicon = CmtImage.CreateIconImage(AdUi.Rect("Icon", grt, new Vector2(0.16f, 0.3f), new Vector2(0.84f, 0.94f)),
                l != null ? l.pinOpen : null, new Color(1f, 0.8f, 0.3f));
            gicon.raycastTarget = false;
            BottomLabel(grt, "목표로");
            _layer.SetAsLastSibling();
            OnGold(0);
            ApplyInputLock();
        }
    }
}
