using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Audio;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Economy;
using CatMergeTown.Editor;
using CatMergeTown.Energy;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Orders;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using CatMergeTown.Villages;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-052 완료 기준: 글자 넘침 수정.
    ///   - 각 텍스트 칸에 그 칸에 들어갈 수 있는 가장 긴 데이터 문구(실제로는 그 칸에 들어갈 수 있는 문구 전부)를 넣으면
    ///     TMP isTextOverflowing 이 false 이고, 글자 영역(textBounds)이 칸 밖으로 나가지 않는다.
    ///   - 증강 카드 21종 이름·효과 문구가 카드 칸에 모두 들어간다.
    ///   - 자동 크기로 줄어든 글자가 정한 최소 크기(칸 최소, TextFitConfig.readableMinSize)보다 작지 않다.
    /// 화면은 T-049 레이아웃 테스트와 같은 LayoutStage(16:9 ~ 20:9, 노치·홈 바 안전 영역)에 실제로 만들어 본다.
    /// 세로가 가장 짧은 16:9 가 가장 빡빡하다. 문구는 데이터 테이블·대본 에셋·씬 설정에서 읽는다.
    /// </summary>
    public class TextOverflowTests
    {
        /// <summary>글자 영역이 칸 밖으로 나간 것으로 보는 허용치 (캔버스 단위).</summary>
        private const float Eps = 1f;

        private readonly List<Object> _cleanup = new List<Object>();
        private LayoutStage _stage;

        public static IEnumerable<TestCaseData> Ratios() =>
            LayoutRatio.All.Select(r => new TestCaseData(r).SetName("{m}_" + r.Name));

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _stage = null;
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private LayoutStage Stage(LayoutRatio ratio)
        {
            _stage = new LayoutStage(ratio);
            return _stage;
        }

        // ───────── 데이터 ─────────

        private static string Table(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private GameConfig NewConfig()
        {
            var config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(config);
            return config;
        }

        private static GameDatabase LoadDb(GameConfig config)
        {
            var db = GameDatabase.FromCsv(config, Table("items.csv"), Table("generators.csv"), Table("villages.csv"), Table("orders.csv"),
                Table("augments.csv"), Table("start_board.csv"));
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join("\n", db.LoadIssues));
            return db;
        }

        private static DialogueDatabase LoadDialogues()
        {
            var db = DialogueDatabase.FromCsv(Table("npcs.csv"), Table("order_dialogues.csv"));
            CollectionAssert.IsEmpty(db.Issues, string.Join("\n", db.Issues));
            return db;
        }

        private static IEnumerable<string> NpcNames(DialogueDatabase dialogues) => dialogues.Npcs.Select(n => n.Name);

        /// <summary>보드·주문 칸에 아이콘이 없을 때 보이는 이름 (BoardView.DisplayName 과 같은 형식).</summary>
        private static IEnumerable<string> PieceNames(GameDatabase db) =>
            db.Items.Select(i => $"{i.Name}\n{i.Tier}").Concat(db.Generators.Select(g => g.Name));

        private static TutorialScript ShippedTutorialScript(List<Object> cleanup)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TutorialScript>(CatMergeTownTutorialSetup.ScriptPath);
            if (asset != null) return asset;
            var s = ScriptableObject.CreateInstance<TutorialScript>();
            cleanup.Add(s);
            return s;
        }

        private static BoardScreenLayoutConfig ShippedBoardLayout(List<Object> cleanup)
        {
            var asset = AssetDatabase.LoadAssetAtPath<BoardScreenLayoutConfig>(CatMergeTownBoardScreenSetup.LayoutConfigPath);
            if (asset != null) return asset;
            var c = ScriptableObject.CreateInstance<BoardScreenLayoutConfig>();
            cleanup.Add(c);
            return c;
        }

        // ───────── 검사 도우미 ─────────

        private static string HierarchyPath(Transform t) => t.parent == null ? t.name : HierarchyPath(t.parent) + "/" + t.name;

        /// <summary>글자와 그 부모를 모두 켠다 (숨겨 둔 칸도 문구를 넣어 본다).</summary>
        private static void Activate(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (!p.gameObject.activeSelf) p.gameObject.SetActive(true);
        }

        /// <summary>AspectRatioFitter(증강 카드 틀 등)를 지금 부모 크기로 다시 맞춘다 (에디터 테스트에는 프레임 갱신이 없다).</summary>
        private static void RefreshFitters(Transform root)
        {
            foreach (var f in root.GetComponentsInChildren<AspectRatioFitter>(false))
            {
                f.enabled = false;
                f.enabled = true;
            }
        }

        private static TMP_Text FindText(Transform root, string path)
        {
            var t = root.Find(path);
            Assert.IsNotNull(t, $"{HierarchyPath(root)}/{path} 없음");
            var text = t.GetComponent<TMP_Text>();
            Assert.IsNotNull(text, $"{HierarchyPath(t)} 에 TMP_Text 없음");
            return text;
        }

        /// <summary>
        /// 글자 1칸에 문구 1개를 넣어 본다. sample 이 null 이면 지금 문구 그대로.
        /// 넘침(isTextOverflowing)·칸 밖 글자(textBounds)·최소 크기 아래로 줄어듦을 problems 에 모은다.
        /// </summary>
        private static void CheckText(TMP_Text t, string sample, string label, List<string> problems)
        {
            if (t == null)
            {
                problems.Add($"{label}: 글자 칸 없음");
                return;
            }
            Activate(t.transform);
            if (sample != null) t.text = sample;
            if (string.IsNullOrEmpty(t.text)) return;
            t.ForceMeshUpdate(true, true);

            string shown = t.text.Replace("\n", "⏎");
            var rect = t.rectTransform.rect;
            string where = $"{label} \"{shown}\" (칸 {rect.width:0}×{rect.height:0}, 글자 {t.fontSize:0.#}, 최소 {t.fontSizeMin:0.#})";
            if (rect.width <= 0f || rect.height <= 0f)
            {
                problems.Add($"{where}: 칸 크기가 없다");
                return;
            }
            if (t.isTextOverflowing)
                problems.Add($"{where}: 넘침 (isTextOverflowing)");
            else
            {
                var b = t.textBounds;
                if (b.size.x > 0f && (b.min.x < rect.xMin - Eps || b.max.x > rect.xMax + Eps ||
                                      b.min.y < rect.yMin - Eps || b.max.y > rect.yMax + Eps))
                    problems.Add($"{where}: 글자가 칸 밖으로 나간다 (글자 {b.min.x:0},{b.min.y:0}~{b.max.x:0},{b.max.y:0} / 칸 {rect.xMin:0},{rect.yMin:0}~{rect.xMax:0},{rect.yMax:0})");
            }
            CheckMinSize(t, where, problems);
        }

        private static void CheckMinSize(TMP_Text t, string where, List<string> problems)
        {
            float floor = TextFitConfig.Active.readableMinSize;
            if (t.enableAutoSizing && t.fontSizeMin < floor - 0.01f)
                problems.Add($"{where}: 자동 크기 최소 {t.fontSizeMin} 가 읽을 수 있는 최소 {floor} 보다 작다");
            if (t.enableAutoSizing && t.fontSize < t.fontSizeMin - 0.01f)
                problems.Add($"{where}: 자동 크기로 정한 최소 {t.fontSizeMin} 보다 작게 줄었다 ({t.fontSize})");
            if (t.fontSize < floor - 0.01f)
                problems.Add($"{where}: 글자 크기 {t.fontSize} 가 읽을 수 있는 최소 {floor} 보다 작다");
        }

        private static void CheckSamples(TMP_Text t, IEnumerable<string> samples, string label, List<string> problems)
        {
            var list = samples.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            Assert.IsNotEmpty(list, $"{label}: 넣어 볼 문구가 없다");
            foreach (var s in list) CheckText(t, s, label, problems);
        }

        /// <summary>화면에 지금 보이는 모든 글자가 칸 안에 있고, 숨은 글자까지 모두 최소 크기 규칙을 지킨다.</summary>
        private static void CheckWholeScreen(Transform root, string label, List<string> problems)
        {
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
                CheckText(t, null, $"{label}: {HierarchyPath(t.transform)}", problems);
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!t.enableAutoSizing && t.fontSize < TextFitConfig.Active.readableMinSize - 0.01f)
                    problems.Add($"{label}: {HierarchyPath(t.transform)} 글자 크기 {t.fontSize} 가 최소 {TextFitConfig.Active.readableMinSize} 보다 작다");
                if (t.enableAutoSizing && t.fontSizeMin < TextFitConfig.Active.readableMinSize - 0.01f)
                    problems.Add($"{label}: {HierarchyPath(t.transform)} 자동 크기 최소 {t.fontSizeMin} 가 {TextFitConfig.Active.readableMinSize} 보다 작다");
            }
        }

        private static void AssertNoProblems(LayoutRatio ratio, string screen, List<string> problems) =>
            Assert.IsEmpty(problems, $"[{ratio.Name}] {screen} 글자 넘침 {problems.Count}건:\n" + string.Join("\n", problems.Take(60)));

        // ───────── 설정 ─────────

        [Test]
        public void Config_EveryRuleMin_IsAtLeastReadableMin_AndAtMostMax()
        {
            var config = TextFitConfig.Active;
            Assert.IsNotNull(config);
            Assert.Greater(config.readableMinSize, 0f);
            var slots = typeof(TextSlots).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()).ToList();
            foreach (var slot in slots)
                Assert.IsTrue(config.TryGetRule(slot, out _), $"칸 규칙 없음: {slot}");
            foreach (var r in config.rules)
            {
                Assert.GreaterOrEqual(r.min, config.readableMinSize, $"{r.slot}: 최소 {r.min} < 읽을 수 있는 최소 {config.readableMinSize}");
                if (r.max > 0f) Assert.LessOrEqual(r.min, r.max, $"{r.slot}: 최소 > 최대");
            }
            // 굵은 글씨 칸은 안쪽 여백이 있어야 글자 그림이 칸 밖으로 삐져나오지 않는다
            foreach (var bold in new[] { TextSlots.AugmentCardName, TextSlots.OrderNpcName, TextSlots.OrderReward })
            {
                Assert.IsTrue(config.TryGetRule(bold, out var rule));
                Assert.Greater(rule.padding, 0f, $"{bold}: 굵은 글씨 칸 안쪽 여백");
            }
            for (float size = 10f; size <= 96f; size += 2f)
                Assert.GreaterOrEqual(config.DefaultMinFor(size), Mathf.Min(size, config.readableMinSize), $"기본 최소 ({size})");
        }

        [Test]
        public void CmtText_AddAndFit_TurnOnAutoSize_WithMinNotBelowReadableMin()
        {
            var config = TextFitConfig.Active;
            var go = new GameObject("Text", typeof(RectTransform));
            _cleanup.Add(go);
            var t = CmtText.Add(go, "모카", 28, Color.black);
            Assert.IsTrue(t.enableAutoSizing, "모든 글자는 자동 크기로 칸에 맞춘다");
            Assert.AreEqual(Mathf.Round(28f * CmtText.Scale()), t.fontSizeMax, 0.01f, "정한 크기 × 전체 배율(12-05, 1.2) = 최대");
            Assert.GreaterOrEqual(t.fontSizeMin, config.readableMinSize);

            // 규격(README_ResourceSpec §9): 자동 크기 18~32 × 전체 배율 — 더 크게 정해도 38 로 자른다 (12-05)
            var big = CmtText.Add(go, "모카", 40, Color.black);
            Assert.AreEqual(38f, big.fontSizeMax, 0.01f, "규격 최대 32 × 1.2");
            Assert.AreEqual(18f, config.readableMinSize, 0.01f, "규격 최소 18");
            foreach (var r in config.rules)
            {
                Assert.GreaterOrEqual(r.min, 18f, $"{r.slot} 최소");
                // 12-04 T-111 (성엽님): 대화·안내 글자만 예외로 더 크게 (최대 TextFitConfig.DialogueMaxSize)
                bool talk = r.slot == TextSlots.DialogueLine || r.slot == TextSlots.TutorialText;
                Assert.LessOrEqual(r.max, talk ? TextFitConfig.DialogueMaxSize : 32f, $"{r.slot} 최대");
            }

            Assert.IsTrue(config.TryGetRule(TextSlots.BoardPieceLabel, out var rule));
            CmtText.Fit(t, TextSlots.BoardPieceLabel);
            Assert.AreEqual(rule.min, t.fontSizeMin, 0.01f);
            Assert.AreEqual(Mathf.Min(Mathf.Round(rule.max * CmtText.Scale()), CmtText.StandardMax()), t.fontSizeMax, 0.01f);

            CmtText.SetAutoSize(t, 8f, 40f);
            Assert.GreaterOrEqual(t.fontSizeMin, config.readableMinSize, "예전 도우미로 작은 최소를 넣어도 바닥값 아래로 내려가지 않는다");
        }

        [Test]
        public void Sources_SetAutoSizeOnlyThroughTextFitConfig()
        {
            // 칸 값은 TextFitConfig 에 모은다: 코드에 SetAutoSize(…, 8, …) 같은 숫자를 다시 흩지 않는다.
            string root = Path.Combine(Application.dataPath, "CatMergeTown", "Scripts", "Runtime");
            var hits = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(p => !p.EndsWith("CmtText.cs"))
                .SelectMany(p => File.ReadAllLines(p).Select((line, i) => (p, i, line)))
                .Where(x => x.line.Contains("CmtText.SetAutoSize(") || x.line.Contains("fontSizeMin ="))
                .Select(x => $"{x.p}:{x.i + 1}: {x.line.Trim()}")
                .ToList();
            Assert.IsEmpty(hits, "자동 크기 최소값은 CmtText.Fit(칸 이름) + TextFitConfig 로:\n" + string.Join("\n", hits));
        }

        // ───────── 증강 선택 (카드 21종) ─────────

        private AugmentSelectionView OpenEntryAugment(RectTransform root, GameConfig config, GameDatabase db, string village)
        {
            var board = new BoardModel(config.BoardSize);
            double now = 1_800_000_000d;
            var energy = new EnergyService(config, () => now, new MemoryEnergyStateStore());
            var augments = new AugmentService(db, village, new MemoryAugmentStateStore());
            var orders = new OrderService(db, village, board, energy, new GoldWallet())
            {
                RewardModifiers = augments,
                RequirementModifiers = augments,
                ReturnModifiers = augments,
            };
            orders.StartVillage();
            var triggers = new AugmentTriggerService(db, orders, augments);
            var view = root.gameObject.AddComponent<AugmentSelectionView>();
            view.Bind(db, orders, augments, triggers, new SeededRandom(7));
            triggers.RequestOpened += view.HandleRequest;
            // 12-06: 입장 증강 삭제 → 마을 2 증강 화면은 증강 건물(재봉소) 1개를 고친 상태로 연다
            var prevCounter = AugmentTriggerService.SpecialRepairCounter;
            AugmentTriggerService.SpecialRepairCounter = _ => 1;
            triggers.EnterVillage();
            AugmentTriggerService.SpecialRepairCounter = prevCounter;
            Assert.IsTrue(view.IsOpen, "입장 증강 화면이 열린다");
            return view;
        }

        [TestCaseSource(nameof(Ratios))]
        public void AugmentCards_All21NamesAndEffects_FitCard(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var config = NewConfig();
            var db = LoadDb(config);
            Assert.AreEqual(21, db.Augments.Count, "증강 21종 (기획서: 마을 전용 16 + 대체 5)");

            var root = s.AddScreenRoot(CatMergeTownAugmentScreenSetup.ObjectName);
            var view = OpenEntryAugment(root, config, db, "V02");
            // 12-06: 입장 미리보기 삭제 — 안내 문구를 켠 상태가 카드가 가장 작은 경우
            // 안내 문구까지 켜면 카드 칸이 가장 작아진다 (T-025 입장 안내·첫 증강 안내)
            var script = ShippedTutorialScript(_cleanup);
            var guides = new List<string> { script.GetEntryHint("V02"), script.FormatAugmentIntro(config.rerollPerVillage) };
            view.SetGuide(guides.Where(g => !string.IsNullOrEmpty(g)).OrderByDescending(g => g.Length).First());
            RefreshFitters(root);

            var problems = new List<string>();
            var cards = view.CardViews.Where(c => c.Root.gameObject.activeSelf).ToList();
            Assert.AreEqual(3, cards.Count, "카드 3장");
            var genNames = db.Generators.Select(g => g.Name).ToList();
            foreach (var card in cards)
            {
                string label = $"증강 카드 {card.Root.name}";
                foreach (var aug in db.Augments)
                {
                    CheckText(card.Name, aug.Name, $"{label} 이름 ({aug.AugId})", problems);
                    CheckText(card.Desc, aug.Desc, $"{label} 효과 ({aug.AugId})", problems);
                    CheckText(card.Orders, AugmentScreenModel.FormatOrders(aug.AllOrdersValid, aug.ValidOrders), $"{label} 주문 ({aug.AugId})", problems);
                }
                CheckSamples(card.LockNote, genNames.Select(g => $"{g} 해금 후 적용"), $"{label} 해금 안내", problems);
            }

            // 안내 문구 칸
            CheckSamples(view.GuideText, guides, "증강 안내 문구", problems);

            // 입장 미리보기: 생산기 이름·잠김 문구, 대표 주문
            foreach (var (_, name, lockText) in view.PreviewGeneratorViews)
            {
                CheckSamples(name, genNames, "미리보기 생산기 이름", problems);
                int maxOrder = db.Orders.Max(o => o.OrderNo);
                CheckSamples(lockText, Enumerable.Range(1, maxOrder).Select(n => $"잠김 · 주문 {n} 후 해금"), "미리보기 잠김 문구", problems);
            }
            var orderTexts = db.Villages.SelectMany(v => db.GetOrders(v.VillageId))
                .Select(o => $"주문 {o.OrderNo}\n{AugmentScreenModel.FormatItems(db, o.Req)}").ToList();
            foreach (var t in view.PreviewOrderViews) CheckSamples(t, orderTexts, "미리보기 대표 주문", problems);

            // 획득 연출 "{이름}\n획득!"
            var fxName = FindText(view.AcquireFx, "Name");
            CheckSamples(fxName, db.Augments.Select(a => $"{a.Name}\n획득!"), "증강 획득 연출", problems);
            fxName.transform.parent.gameObject.SetActive(false);

            CheckWholeScreen(root, "증강 선택", problems);
            AssertNoProblems(ratio, "증강 선택", problems);
        }

        // ───────── 주문 카드 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void OrderCards_NpcNamesRewardsAndItemNames_Fit(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var config = NewConfig();
            var db = LoadDb(config);
            var dialogues = LoadDialogues();
            var layout = ShippedBoardLayout(_cleanup);

            var root = s.AddScreenRoot(CatMergeTownSceneBuilder.SafeAreaRootName);
            BoardScreenLayout.GetAnchors(layout, BoardScreenRegion.Orders, out var min, out var max);
            var panelRt = new GameObject("OrderPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            panelRt.SetParent(root, false);
            panelRt.anchorMin = min;
            panelRt.anchorMax = max;
            panelRt.offsetMin = panelRt.offsetMax = Vector2.zero;

            var board = new BoardModel(config.BoardSize);
            double now = 1_800_000_000d;
            var energy = new EnergyService(config, () => now, new MemoryEnergyStateStore());
            var orders = new OrderService(db, "V01", board, energy, new GoldWallet());
            orders.StartVillage();
            var view = panelRt.gameObject.AddComponent<OrderPanelView>();
            view.Bind(orders, board, db, dialogues.GetDisplayName);
            Assert.Greater(view.Cards.Count, 0, "주문 카드");

            // 보상: 골드 증강 상한(capGoldUpPct)까지 오른 골드 + 에너지
            float goldCap = 1f + config.capGoldUpPct / 100f;
            var rewards = db.Orders.SelectMany(o => new[]
            {
                HudFormat.OrderReward(o.Gold, o.Energy),
                HudFormat.OrderReward(Mathf.CeilToInt(o.Gold * goldCap), o.Energy),
            }).ToList();
            int maxReq = db.Orders.SelectMany(o => o.Req).Max(r => r.Count);
            var counts = Enumerable.Range(0, maxReq + 1).Select(n => HudFormat.ReqCount(n, maxReq)).ToList();

            var problems = new List<string>();
            foreach (var card in view.Cards)
            {
                CheckSamples(card.NpcText, NpcNames(dialogues), "주문 카드 손님 이름", problems);
                CheckSamples(card.RewardText, rewards, "주문 카드 보상", problems);
                foreach (var slot in card.Slots)
                {
                    CheckSamples(slot.NameText, db.Items.Select(i => $"{i.Name}\n{i.Tier}"), "주문 칸 아이템 이름", problems);
                    CheckSamples(slot.CountText, counts, "주문 칸 개수", problems);
                }
            }
            CheckWholeScreen(panelRt, "주문 패널", problems);
            AssertNoProblems(ratio, "주문 카드", problems);
        }

        // ───────── 주민 대사 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void Dialogue_AllRequestAndThanksLines_FitLineBox(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var dialogues = LoadDialogues();
            Assert.AreEqual(8, dialogues.Dialogues.Count, "이야기 주문 대사 8줄 (12-06: 마을마다 4개)");

            var root = s.AddScreenRoot("Dialogue");
            var view = root.gameObject.AddComponent<NpcDialogueView>();
            view.Hide(); // 자식 UI 를 만든다

            var problems = new List<string>();
            CheckSamples(FindText(root, "DialoguePanel/LineBox/LineArea/Line"),
                dialogues.Dialogues.SelectMany(d => new[] { d.Request, d.Thanks }), "대사 줄", problems);
            // 랜덤 주문 대사: 가장 긴 아이템 이름으로 채워도 들어가야 한다
            var db = LoadDb(NewConfig());
            var npcOrders = NpcOrderTable.FromCsv(db, Table("npc_pool.csv"), Table("npc_lines.csv"));
            CollectionAssert.IsEmpty(npcOrders.Issues, string.Join("\n", npcOrders.Issues));
            string longest = db.Items.Select(i => i.Name).OrderByDescending(n => n.Length).First();
            CheckSamples(FindText(root, "DialoguePanel/LineBox/LineArea/Line"),
                npcOrders.Lines.SelectMany(l => new[] { KoreanJosa.Fill(l.Request, longest), KoreanJosa.Fill(l.Thanks, longest) }),
                "랜덤 주문 대사 줄", problems);
            CheckSamples(FindText(root, "DialoguePanel/LineBox/NamePlate/Name"), NpcNames(dialogues), "대사 이름표", problems);
            AssertNoProblems(ratio, "주민 대사", problems);
        }

        // ───────── 튜토리얼 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void Tutorial_AllStepTexts_FitGuideBox(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var config = NewConfig();
            var script = ShippedTutorialScript(_cleanup);
            var layout = ShippedBoardLayout(_cleanup);
            var dialogues = LoadDialogues();

            var boardRoot = s.AddScreenRoot(CatMergeTownSceneBuilder.SafeAreaRootName);
            var orderRect = BoardScreenLayout.GetRect(layout, BoardScreenRegion.Orders, s.SafeArea.size);
            var target = new GameObject("OrderCard", typeof(RectTransform)).GetComponent<RectTransform>();
            target.SetParent(boardRoot, false);
            target.anchorMin = target.anchorMax = Vector2.zero;
            target.pivot = Vector2.zero;
            target.anchoredPosition = orderRect.position;
            target.sizeDelta = orderRect.size;

            var guideRoot = s.AddScreenRoot(CatMergeTownTutorialSetup.ObjectName);
            var view = guideRoot.gameObject.AddComponent<TutorialGuideView>();
            view.Script = script;
            view.ShowLayoutPreview(TutorialStep.OrderIntro, "보리", "안내 문구", target);

            var texts = new[]
            {
                script.orderIntroText, script.FormatTapGenerator(1), script.mergeText, script.deliverText,
                script.FormatRestore(100),
            };
            var problems = new List<string>();
            CheckSamples(FindText(view.BoxRect, "Text"), texts, "튜토리얼 안내 상자", problems);
            var speaker = view.NamePlateRect.GetComponentInChildren<TMP_Text>(true);
            CheckSamples(speaker, NpcNames(dialogues).Append(script.orderIntroSpeaker), "튜토리얼 이름표", problems);
            AssertNoProblems(ratio, "튜토리얼", problems);
        }

        // ───────── 오프닝 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void Opening_AllScriptLines_FitTextBox(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var shipped = AssetDatabase.LoadAssetAtPath<OpeningScript>(CatMergeTownSceneBuilder.Root + "/Data/OpeningScript.asset");
            var pages = shipped != null && shipped.pages != null && shipped.pages.Count > 0 ? shipped.pages : OpeningScript.DefaultPages();
            var lines = pages.SelectMany(p => Enumerable.Range(0, p.LineCount).Select(p.GetLine)).ToList();

            // 화면은 그림 없는 짧은 대본으로 만든다 (글자 칸 크기는 대본과 상관없다)
            var root = s.AddScreenRoot("Opening");
            var script = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(script);
            script.pages = new List<OpeningScript.Page> { new OpeningScript.Page { text = "문구" } };
            var view = root.gameObject.AddComponent<OpeningView>();
            view.Script = script;
            view.Config = NewConfig();
            view.Play();

            var problems = new List<string>();
            CheckSamples(FindText(view.TextBoxRect, "Body"), lines.Select(l => l.text), "오프닝 대사", problems);
            var speakers = lines.Select(l => l.speaker).Where(x => !string.IsNullOrEmpty(x)).ToList();
            if (speakers.Count > 0) CheckSamples(FindText(view.TextBoxRect, OpeningView.SpeakerPlateName + "/Speaker"), speakers, "오프닝 말하는 사람", problems);
            AssertNoProblems(ratio, "오프닝", problems);
        }

        // ───────── 마을 완료 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void VillageComplete_VillageNamesAndRewardLines_Fit(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var config = NewConfig();
            var db = LoadDb(config);
            int mult = config.adStageRewardMultiplier;
            int limit = config.adDailyLimit;
            // 보상 숫자는 실제 값(마을당 골드 165·에너지 24 수준)보다 넉넉한 4자리·3자리로 넣는다.
            string gold = "골드 9999  (+9999)", energy = "에너지 999  (+999)";
            string doubleLabel = $"광고 보고 {mult}배 받기\n(골드 +9999, 에너지 +999)";
            string remaining = $"오늘 남은 횟수 {limit}/{limit}";

            var root = s.AddScreenRoot(CatMergeTownVillageCompleteSetup.ObjectName);
            var view = root.gameObject.AddComponent<VillageCompleteScreenView>();
            var problems = new List<string>();
            foreach (var v in db.Villages)
            {
                view.ShowLayoutPreview(v.Name, gold, energy, doubleLabel, remaining, null);
                CheckWholeScreen(root, $"마을 완료 ({v.VillageId}, 2배 받기 전)", problems);
                view.ShowLayoutPreview(v.Name, gold, energy, doubleLabel, remaining, $"보상 {mult}배를 받았어요!");
                CheckWholeScreen(root, $"마을 완료 ({v.VillageId}, 2배 받은 뒤)", problems);
            }
            AssertNoProblems(ratio, "마을 완료", problems);
        }

        // ───────── 로비·타이틀·설정 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void Lobby_BubbleVillageNamesAndComingSoon_Fit(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var db = LoadDb(NewConfig());
            var root = s.AddScreenRoot("Lobby");
            var view = root.gameObject.AddComponent<LobbyScreenView>();
            var shipped = AssetDatabase.LoadAssetAtPath<LobbyLayout>(CatMergeTownLobbySceneSetup.LayoutPath);
            if (shipped != null) view.Layout = shipped;

            var problems = new List<string>();
            view.ShowLayoutPreview(db.Villages[0].VillageId);
            var lobby = root.Find(LobbyScreenView.RootName);
            Assert.IsNotNull(lobby);
            bool guideOnMap = shipped != null && shipped.guideMapPosition.x >= 0f;
            string bubblePath = guideOnMap ? "MapViewport/MapContent/Standees/Guide/Bubble/Text" : "Bubble/Text";
            var samples = db.Villages.Select(v => guideOnMap ? v.Name + "에 가 보자!" : v.Name);
            CheckSamples(FindText(lobby, bubblePath), samples, "로비 말풍선 (다음 마을)", problems);
            CheckWholeScreen(lobby, "로비", problems);
            view.ShowLayoutPreview(null);
            CheckWholeScreen(lobby, "로비 (다음 마을 준비 중)", problems);
            AssertNoProblems(ratio, "로비", problems);
        }

        [TestCaseSource(nameof(Ratios))]
        public void TitleAndSettings_AllTexts_Fit(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var titleRoot = s.AddScreenRoot("Title");
            var title = titleRoot.gameObject.AddComponent<TitleScreenView>();
            title.Layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(CatMergeTownLobbySceneSetup.LayoutPath);
            title.Show();

            var settingsRoot = s.AddScreenRoot("Settings");
            var settings = settingsRoot.gameObject.AddComponent<SettingsScreenView>();
            settings.Settings = new SoundSettings(new MemorySoundSettingsStore());
            settings.BuildUi();
            settings.Open();

            var problems = new List<string>();
            CheckWholeScreen(titleRoot, "타이틀", problems);
            CheckWholeScreen(settingsRoot, "설정", problems);
            AssertNoProblems(ratio, "타이틀·설정", problems);
        }

        // ───────── 광고 팝업 2종 · 가짜 광고 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void AdPopups_LongestMessages_Fit(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var config = NewConfig();
            var root = s.AddScreenRoot("AdPopups");
            var view = root.gameObject.AddComponent<AdPopupController>();
            view.BuildUi();

            var dim = root.Find(AdPopupController.DimObjectName);
            var shortage = dim.Find(AdPopupController.EnergyShortagePopupName);
            var confirm = dim.Find(AdPopupController.ConfirmPopupName);
            var fake = root.Find(AdPopupController.FakeAdObjectName);
            int limit = config.adDailyLimit;

            // AdPopupController.RefreshUi·ConfirmBody 와 같은 문구 (수치는 GameConfig)
            var problems = new List<string>();
            CheckSamples(FindText(shortage, "Timer"),
                new[] { "에너지가 가득 찼어요", "다음 에너지까지 " + HudFormat.Time(config.energyRegenSec) }, "에너지 부족 타이머", problems);
            CheckSamples(FindText(shortage, "Remaining"), new[] { $"오늘 남은 광고 {limit}/{limit}" }, "에너지 부족 남은 횟수", problems);
            CheckSamples(FindText(shortage, "AdButton/Label"), new[] { $"광고 보기 (+{config.adEnergyReward})", "광고 보기" }, "에너지 부족 광고 버튼", problems);
            CheckSamples(FindText(confirm, "Body"), new[]
            {
                $"광고를 끝까지 보면\n에너지 +{config.adEnergyReward}",
                $"광고를 끝까지 보면\n생산기가 바로 가득 차요\n(충전까지 {HudFormat.Time(config.genCooldownSec)})",
                "생산기가 이미 충전됐어요",
                $"광고를 끝까지 보면\n마을 완료 보상 {config.adStageRewardMultiplier}배",
            }, "광고 확인 본문", problems);
            CheckSamples(FindText(confirm, "Remaining"), new[] { $"오늘 남은 횟수 {limit}/{limit}" }, "광고 확인 남은 횟수", problems);
            CheckSamples(FindText(fake, "Text"), new[] { $"광고 (테스트)\n\n{Mathf.CeilToInt(Mathf.Max(config.fakeAdSeconds, 99f))}초" },
                "가짜 광고", problems);
            CheckWholeScreen(root, "광고 팝업", problems);
            AssertNoProblems(ratio, "광고 팝업", problems);
        }

        // ───────── 보드 조각 이름·생산기 표시 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void BoardPieceLabelAndGeneratorBadge_Fit(LayoutRatio ratio)
        {
            var s = Stage(ratio);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownDataAssets.GameConfigPath);
            if (config == null) config = NewConfig();
            var db = LoadDb(config);
            var layout = ShippedBoardLayout(_cleanup);

            // 조각 크기 = 보드 칸 × pieceScale (BoardView 와 같은 계산)
            var root = s.AddScreenRoot(CatMergeTownSceneBuilder.SafeAreaRootName);
            var area = BoardScreenLayout.GetRect(layout, BoardScreenRegion.Board, s.SafeArea.size);
            var grid = new BoardGridLayout(area.size, config.BoardSize.x, config.BoardSize.y);
            float pieceSize = grid.CellSize * BoardView.DefaultPieceScale;
            Assert.Greater(pieceSize, 0f);

            var piece = new GameObject("Piece", typeof(RectTransform)).GetComponent<RectTransform>();
            piece.SetParent(root, false);
            piece.anchorMin = piece.anchorMax = new Vector2(0.5f, 0.5f);
            piece.sizeDelta = Vector2.one * pieceSize;

            var problems = new List<string>();
            var label = BoardView.CreatePieceLabel(piece, "");
            CheckSamples(label, PieceNames(db), "보드 조각 이름 (아이콘 없을 때)", problems);
            label.gameObject.SetActive(false);

            // 생산기 남은 횟수·쿨타임 띠 (GeneratorStatusOverlay: 띠 높이 generatorBadgeHeight, 시계가 있으면 글자는 0.36~1)
            var badge = new GameObject("Badge", typeof(RectTransform)).GetComponent<RectTransform>();
            badge.SetParent(piece, false);
            badge.anchorMin = Vector2.zero;
            badge.anchorMax = new Vector2(1f, layout.generatorBadgeHeight);
            badge.offsetMin = badge.offsetMax = Vector2.zero;
            var badgeLabelRt = new GameObject("Label", typeof(RectTransform)).GetComponent<RectTransform>();
            badgeLabelRt.SetParent(badge, false);
            badgeLabelRt.anchorMin = new Vector2(0.36f, 0f);
            badgeLabelRt.anchorMax = Vector2.one;
            badgeLabelRt.offsetMin = badgeLabelRt.offsetMax = Vector2.zero;
            var badgeLabel = CmtText.Add(badgeLabelRt.gameObject, "", 28, Color.white);
            badgeLabel.fontStyle = FontStyles.Bold;
            CmtText.Fit(badgeLabel, TextSlots.GeneratorBadge);
            int maxCapacity = config.genCapacity + config.capCapacityUp;
            var badgeTexts = new[] { HudFormat.Time(config.genCooldownSec), HudFormat.Time(599), maxCapacity.ToString() };
            CheckSamples(badgeLabel, badgeTexts, "생산기 띠 (시계 옆)", problems);
            AssertNoProblems(ratio, "보드 조각", problems);
        }

        // ───────── 로딩 씬 ─────────

        [TestCaseSource(nameof(Ratios))]
        public void LoadingScene_ProgressPromptAndPopupMessages_Fit(LayoutRatio ratio)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneAssembler.LoadingScenePath) == null)
                Assert.Inconclusive("로딩 씬이 없다.");
            var screenConfig = AssetDatabase.LoadAssetAtPath<ScreenLayoutConfig>(CatMergeTownSceneBuilder.ConfigPath);
            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneAssembler.LoadingScenePath, OpenSceneMode.Additive);
            try
            {
                var canvasGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == CatMergeTownSceneAssembler.LoadingCanvasName);
                Assert.IsNotNull(canvasGo, "로딩 캔버스");
                // 화면 크기를 비율대로 고정한다 (Overlay 캔버스는 Game 뷰 크기를 따르므로 World Space 로 바꿔 본다, 저장하지 않음)
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var canvasRt = (RectTransform)canvasGo.transform;
                canvasRt.pivot = Vector2.zero;
                canvasRt.anchorMin = canvasRt.anchorMax = Vector2.zero;
                canvasRt.sizeDelta = ratio.CanvasSize(screenConfig);
                canvasRt.localScale = Vector3.one;
                var safe = canvasRt.Find(CatMergeTownSceneBuilder.SafeAreaRootName);
                Assert.IsNotNull(safe, "로딩 씬 안전 영역 루트");
                safe.GetComponent<SafeAreaFitter>().ApplySafeArea(ratio.SafeArea, ratio.Screen);

                var flow = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<CatMergeTown.Loading.LoadingFlowController>(true))
                    .FirstOrDefault(c => c != null);
                Assert.IsNotNull(flow, "LoadingFlowController");
                var so = new SerializedObject(flow);
                string Field(string name) => so.FindProperty(name)?.stringValue ?? "";

                // 시작 검증 단계 이름 (StartupSteps) 과 가장 긴 검증 메시지 (테이블 버전 불일치)
                var steps = new[] { "앱 버전 확인", "데이터 테이블 버전 확인", "번들 확인", "원격 버전 정보 조회", "에셋 미리 불러오기" };
                const string longestMessage = "테이블 버전 불일치: manifest 2026.11.30.01 / 로드 2026.11.28.01";
                var progress = steps.Select(st => SafeFormat(Field("stepTextFormat"), st)).Append(Field("enterText"));
                var popup = steps.Select(st => SafeFormat(Field("failureFormat"), st, longestMessage))
                    .Append(SafeFormat(Field("updateRequiredFormat"), "앱 버전 0.2.10 < 최소 요구 버전 0.3.0"));

                var problems = new List<string>();
                CheckSamples(FindText(safe, CatMergeTownSceneAssembler.LoadingProgressTextName), progress, "로딩 진행 문구", problems);
                CheckSamples(FindText(safe, CatMergeTownSceneAssembler.LoadingTouchPromptName), new[] { Field("touchPromptText") }, "터치하여 시작", problems);
                var panel = canvasRt.Find(CatMergeTownSceneAssembler.LoadingPopupName + "/" + CatMergeTownSceneAssembler.LoadingPopupPanelName);
                Assert.IsNotNull(panel, "로딩 안내 팝업");
                CheckSamples(FindText(panel, CatMergeTownSceneAssembler.LoadingPopupMessageName), popup, "로딩 안내 팝업 문구", problems);
                CheckWholeScreen(canvasRt, "로딩 씬", problems);
                AssertNoProblems(ratio, "로딩 씬", problems);
            }
            finally
            {
                if (scene.IsValid() && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static string SafeFormat(string format, params object[] args)
        {
            if (string.IsNullOrEmpty(format)) return "";
            try
            {
                return string.Format(format, args);
            }
            catch (System.FormatException)
            {
                return format;
            }
        }
    }
}
