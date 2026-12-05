using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Orders;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-024 완료 기준: 주문 요청·감사 대사 (콘텐츠 §2-4), 주민 이름 (콘텐츠 §2-2), 스탠딩 없을 때 실루엣+이름표.
    /// 기대값은 기획서 문구를 그대로 옮긴 것이다 (표가 바뀌면 이 테스트도 같이 고친다).
    /// </summary>
    public class OrderDialogueTests
    {
        // 콘텐츠 §2-4 (마을-주문, 화자, 요청, 감사)
        private static readonly (string village, int no, string speaker, string request, string thanks)[] Spec =
        {
            ("V01", 1, "보리", "밀가루가 하나도 없어. 조금만 만들어 줄 수 있니?", "고마워! 다시 오븐에 불을 붙일 수 있겠어."),
            ("V01", 2, "보리", "반죽이 있으면 아침 빵을 구울 수 있을 텐데…", "빵 냄새가 나니까 다들 나오기 시작했어!"),
            ("V01", 3, "갈매 선장", "선원들이 굶고 있어. 식빵 한 덩이면 돼.", "배를 고칠 힘이 나는군. 목수한테 공구 상자도 빌려 두지."),
            ("V01", 4, "톱니", "판자랑 반죽? 반죽은 새참이야, 헤헤.", "부서진 부두를 다시 이을 수 있어!"),
            ("V01", 5, "갈매 선장", "나무 상자에 식빵을 담아 다른 배에 나눠 주려 하네.", "항구가 다시 북적이는군."),
            ("V01", 6, "느림보 이장", "마을 회관에 의자 하나와… 갓 구운 식빵이 있으면 좋겠구먼.", "마을이 되살아났네. 이건 약속한 보수일세."),
            ("V02", 1, "사과 할멈", "바람에 과수원이 엉망이야. 기운 내게 빵 반죽 좀 나눠 주련?", "아이고, 살 것 같다. 사과 할멈 집부터 고쳐 주면 사과를 따 줄게."),
            ("V02", 2, "사과 할멈", "쓰러진 사과 상자를 고칠 판자가 필요해.", "실타래 집 바늘이가 너를 찾더라."),
            ("V02", 3, "바늘", "천 조각이랑 잼이 필요해. 잼은 내 간식이야.", "찢어진 천막을 기울 수 있겠어!"),
            ("V02", 4, "쪽지", "사과 파이를 배달하면 다른 마을에 소식이 갈 거예요.", "편지랑 같이 보낼게요!"),
            ("V02", 5, "바늘", "쿠션이랑 잼, 다친 할머니께 드리려고.", "고마워, 모카."),
            ("V02", 6, "언덕 촌장", "쿠션이랑 사과 파이로 잔치를 열고 싶네.", "과수원이 살아났어! …그런데 강 건너 소식이 끊겼다네."),
        };

        // 콘텐츠 §2-2 주민 표 (ID → 이름)
        private static readonly Dictionary<string, string> SpecNames = new Dictionary<string, string>
        {
            { "N01", "보리" }, { "N02", "갈매 선장" }, { "N03", "톱니" }, { "N04", "느림보 이장" },
            { "N05", "사과 할멈" }, { "N06", "바늘" }, { "N07", "쪽지" }, { "N08", "언덕 촌장" },
        };

        private GameConfig _config;
        private GameDatabase _game;
        private DialogueDatabase _dialogue;
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _game = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            _dialogue = DialogueDatabase.FromCsv(ReadTable("npcs.csv"), ReadTable("order_dialogues.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup)
                if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            Object.DestroyImmediate(_config);
        }

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        // ───────── 데이터 ─────────

        [Test]
        public void Tables_LoadWithoutIssues_AndMatchOrders()
        {
            CollectionAssert.IsEmpty(_dialogue.Issues.Select(i => i.ToString()));
            CollectionAssert.IsEmpty(_dialogue.ValidateAgainst(_game).Select(i => i.ToString()));
            Assert.AreEqual(12, _dialogue.Dialogues.Count, "대사 12세트");
        }

        [Test]
        public void DialogueTable_MatchesContentSpec_Verbatim()
        {
            foreach (var s in Spec)
            {
                var d = _dialogue.GetDialogue(s.village, s.no);
                Assert.IsNotNull(d, $"{s.village}-{s.no} 대사");
                Assert.AreEqual(s.request, d.Request, $"{s.village}-{s.no} 요청");
                Assert.AreEqual(s.thanks, d.Thanks, $"{s.village}-{s.no} 감사");
                Assert.AreEqual(s.speaker, _dialogue.GetDisplayName(d.NpcId), $"{s.village}-{s.no} 화자");
            }
        }

        [Test]
        public void NpcNames_MatchContentResidentTable()
        {
            foreach (var kv in SpecNames)
                Assert.AreEqual(kv.Value, _dialogue.GetDisplayName(kv.Key), kv.Key);
            // orders.csv 의 모든 주민이 주민 표에 있다
            foreach (var o in _game.Orders)
                Assert.IsNotNull(_dialogue.GetNpc(o.NpcId), $"{o.VillageId}-{o.OrderNo} {o.NpcId}");
        }

        [Test]
        public void MissingDialogue_IsSkipped_NoError()
        {
            var db = DialogueDatabase.FromCsv(ReadTable("npcs.csv"), "village_id,order_no,npc_id,request,thanks\n");
            var director = new OrderDialogueDirector(db);
            Assert.IsFalse(director.TryMakeRequest("V01", _game.GetOrder("V01", 1), out _));
            Assert.IsNotEmpty(db.ValidateAgainst(_game), "대사 없는 주문은 검증에서 잡힌다");
        }

        // ───────── 주문 흐름 ─────────

        [TestCase("V01")]
        [TestCase("V02")]
        public void EveryOrder_ShowsRequestOnOpen_AndThanksOnDeliver(string villageId)
        {
            var (orders, board) = NewOrders(villageId);
            var director = new OrderDialogueDirector(_dialogue);
            director.Bind(orders);
            orders.StartVillage();

            var lines = new List<DialogueLine>();
            Drain(director, lines);

            int guard = 0;
            while (!orders.Progress.AllCompleted && guard++ < 50) // 한 바퀴 (주문은 계속 나온다, 12-04)
            {
                var o = orders.Progress.PreferredOpenOrder;
                foreach (var r in o.Req) Put(board, r.Item, r.Count);
                Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(o.OrderNo));
                int before = lines.Count;
                Drain(director, lines);
                // 납품 직후 첫 대사 = 그 주문의 감사
                Assert.Greater(lines.Count, before);
                Assert.AreEqual(DialogueLineKind.Thanks, lines[before].Kind, $"{villageId}-{o.OrderNo} 납품 후 첫 대사");
                Assert.AreEqual(o.OrderNo, lines[before].OrderNo);
            }

            foreach (var s in Spec.Where(s => s.village == villageId))
            {
                var req = lines.Where(l => l.OrderNo == s.no && l.Kind == DialogueLineKind.Request).ToList();
                var thx = lines.Where(l => l.OrderNo == s.no && l.Kind == DialogueLineKind.Thanks).ToList();
                Assert.GreaterOrEqual(req.Count, 1, $"{villageId}-{s.no} 요청 (다시 열리면 한 번 더)");
                Assert.AreEqual(1, thx.Count, $"{villageId}-{s.no} 감사 1번");
                Assert.AreEqual(s.request, req[0].Text);
                Assert.AreEqual(s.thanks, thx[0].Text);
                Assert.AreEqual(s.speaker, req[0].SpeakerName);
                Assert.AreEqual(s.speaker, thx[0].SpeakerName);
                Assert.Less(lines.IndexOf(req[0]), lines.IndexOf(thx[0]), "요청이 감사보다 먼저");
                Assert.AreEqual(NpcExpression.Smile, thx[0].Expression, "감사 = 웃음 (납품 시 반응)");
            }
            director.Dispose();
        }

        [Test]
        public void Unbind_StopsReceivingLines()
        {
            var (orders, _) = NewOrders("V01");
            var director = new OrderDialogueDirector(_dialogue);
            director.Bind(orders);
            director.Unbind();
            orders.StartVillage();
            Assert.IsFalse(director.HasPending);
        }

        // ───────── 표시 UI ─────────

        [Test]
        public void View_WithoutPortraitSprite_ShowsSilhouetteAndNamePlate_NoErrors()
        {
            var view = NewView(source: null);
            var (orders, _) = NewOrders("V01");
            view.Bind(orders);
            orders.StartVillage();

            Assert.IsTrue(view.IsShowing);
            Assert.IsTrue(view.IsSilhouette, "스프라이트 없음 → 실루엣");
            Assert.IsNull(view.Portrait.sprite);
            Assert.AreEqual("보리", view.ShownName);
            Assert.AreEqual(Spec[0].request, view.ShownText);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void View_WithEmptyPortraitEntry_FallsBackToSilhouette()
        {
            var source = ScriptableObject.CreateInstance<DialogueDataSource>();
            _cleanup.Add(source);
            source.portraits.Add(new NpcPortrait { npcId = "N01" }); // 연결 빠짐
            var view = NewView(source);

            view.Show(MakeLine("V01", 1, DialogueLineKind.Thanks));
            Assert.IsTrue(view.IsSilhouette);
            Assert.AreEqual("보리", view.ShownName);
            Assert.AreEqual(Spec[0].thanks, view.ShownText);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void View_WithPortraitSprite_ShowsStanding()
        {
            var tex = new Texture2D(4, 4);
            _cleanup.Add(tex);
            var normal = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            var smile = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            _cleanup.Add(normal);
            _cleanup.Add(smile);
            var source = ScriptableObject.CreateInstance<DialogueDataSource>();
            _cleanup.Add(source);
            source.portraits.Add(new NpcPortrait { npcId = "N01", normal = normal, smile = smile });
            var view = NewView(source);

            view.Show(MakeLine("V01", 1, DialogueLineKind.Request));
            Assert.IsFalse(view.IsSilhouette);
            Assert.AreSame(normal, view.Portrait.sprite);

            view.Show(MakeLine("V01", 1, DialogueLineKind.Thanks));
            Assert.AreSame(smile, view.Portrait.sprite);
        }

        [Test]
        public void View_Next_AdvancesThenHides()
        {
            var view = NewView(source: null);
            var (orders, board) = NewOrders("V01");
            view.Bind(orders);
            orders.StartVillage();
            Assert.AreEqual(Spec[0].request, view.ShownText);

            Put(board, new ItemRef("A", 2), 1);
            Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(1));
            view.Next(); // 주문 1 요청 닫기 → 주문 1 감사
            Assert.AreEqual(Spec[0].thanks, view.ShownText);
            view.Next(); // → 새로 열린 주문 요청
            Assert.AreEqual(DialogueLineKind.Request, view.CurrentLine.Kind);
            while (view.IsShowing) view.Next();
            Assert.IsFalse(view.IsShowing);
        }

        [Test]
        public void PortraitRelink_FindsAllResidentStandings()
        {
            var source = ScriptableObject.CreateInstance<DialogueDataSource>();
            _cleanup.Add(source);
            CatMergeTown.Editor.CatMergeTownDialogueAssets.RelinkPortraits(source);
            foreach (var id in SpecNames.Keys)
            {
                Assert.IsNotNull(source.GetPortrait(id, NpcExpression.Normal), $"{id} 기본");
                Assert.IsNotNull(source.GetPortrait(id, NpcExpression.Smile), $"{id} 웃음");
            }
            Assert.IsNull(source.GetPortrait("PC01", NpcExpression.Normal), "주인공은 주민 목록에 넣지 않는다");
        }

        // ───────── 도우미 ─────────

        private (OrderService, BoardModel) NewOrders(string villageId)
        {
            var board = new BoardModel(_config.BoardSize);
            var energy = new EnergyService(_config, () => 1_800_000_000d, new MemoryEnergyStateStore());
            return (new OrderService(_game, villageId, board, energy, new GoldWallet()), board);
        }

        private static void Put(BoardModel board, ItemRef item, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Assert.IsTrue(board.TryFindNearestEmpty(Vector2Int.zero, out var cell), "보드에 빈칸이 없다");
                Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(item), cell));
            }
        }

        private static void Drain(OrderDialogueDirector director, List<DialogueLine> into)
        {
            while (director.TryDequeue(out var l)) into.Add(l);
        }

        private DialogueLine MakeLine(string village, int no, DialogueLineKind kind)
        {
            var director = new OrderDialogueDirector(_dialogue);
            var order = _game.GetOrder(village, no);
            DialogueLine line;
            bool ok = kind == DialogueLineKind.Request
                ? director.TryMakeRequest(village, order, out line)
                : director.TryMakeThanks(village, order, out line);
            Assert.IsTrue(ok, $"{village}-{no} {kind}");
            return line;
        }

        private NpcDialogueView NewView(DialogueDataSource source)
        {
            var canvasGo = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            _cleanup.Add(canvasGo);
            var go = new GameObject("NpcDialogue", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var view = go.AddComponent<NpcDialogueView>();
            view.DataSource = source;
            view.SetDatabase(_dialogue);
            return view;
        }
    }
}
