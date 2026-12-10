using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CatMergeTown.Ads;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Inventory;
using CatMergeTown.Orders;
using CatMergeTown.Save;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-019 완료 기준: 기기 로컬 저장·복원.
    /// "앱 재실행" = 화면 오브젝트를 모두 지우고 같은 저장소로 새로 만들어 GameSaveBootstrap.Boot 를 다시 부른다.
    /// 실제 데이터 테이블(마을 1·2)을 쓰고, 게임 시계는 가짜 기기 시계(배율 1)로 고정한다.
    /// </summary>
    public class SaveTests
    {
        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
        }

        /// <summary>임시 파일을 반쯤 쓰다가 "강제 종료"되는 저장소.</summary>
        private sealed class CrashingFileStorage : AtomicFileSaveStorage
        {
            public bool CrashNext;

            public CrashingFileStorage(string path) : base(path) { }

            protected override void WriteTempFile(string tempPath, byte[] bytes)
            {
                if (!CrashNext)
                {
                    base.WriteTempFile(tempPath, bytes);
                    return;
                }
                CrashNext = false;
                using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
                    fs.Write(bytes, 0, bytes.Length / 2);
                throw new IOException("쓰는 도중 강제 종료 (테스트)");
            }
        }

        private const string Village1 = "V01";
        private const string Village2 = "V02";
        private const string WheatBasket = "wheat_basket";

        private GameConfig _config;
        private TimeScaleConfig _timeConfig;
        private GameDataSource _source;
        private GameDatabase _db;
        private string _dir;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _timeConfig = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _source = ScriptableObject.CreateInstance<GameDataSource>();
            _source.config = _config;
            _cleanup.Add(_config);
            _cleanup.Add(_timeConfig);
            _cleanup.Add(_source);
            GameTime.SetService(new GameTimeService(_timeConfig, false, new FakeClock(), new MemoryTimeStateStore()));
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
            _dir = Path.Combine(Path.GetTempPath(), "CatMergeTownSaveTests_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            GameTime.SetService(null);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private string SavePath => Path.Combine(_dir, "save.json");

        // ───────── 화면 묶음 ("앱 1회 실행") ─────────

        private sealed class Session
        {
            public GameObject Root;
            public GameObject BootObject;
            public BoardView View;
            public BoardGeneratorController Gens;
            public BoardScreenController Screen;
            public VillageInventoryPanel Panel;
            public AdPopupController Ads;
            public GameSaveBootstrap Boot;

            public BoardModel Board => View.Model;
            public GameSaveService Save => Boot.Save;
        }

        private static void CallPrivate(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(target, null);

        /// <summary>앱 실행: 씬 구성(보드·생산기·화면·인벤토리·광고) → 저장 연결 → 시작 계획대로 열기.</summary>
        private Session Launch(ISaveStorage storage, bool startNextVillageWithoutLobby = true)
        {
            var s = new Session { Root = new GameObject("SafeAreaRoot", typeof(RectTransform)) };
            _cleanup.Add(s.Root);

            var viewGo = new GameObject("MergeBoard", typeof(RectTransform));
            viewGo.transform.SetParent(s.Root.transform, false);
            s.View = viewGo.AddComponent<BoardView>();
            s.View.DataSource = _source;
            s.Gens = viewGo.AddComponent<BoardGeneratorController>();
            CallPrivate(s.Gens, "Awake"); // EditMode 에서는 Awake·OnEnable 이 불리지 않는다
            CallPrivate(s.Gens, "OnEnable");

            s.Screen = s.Root.AddComponent<BoardScreenController>();
            s.Screen.Board = s.View;
            s.Screen.PlaytestLog = null;
            s.Screen.Connect();

            var panelGo = new GameObject("Inventory", typeof(RectTransform));
            panelGo.transform.SetParent(s.Root.transform, false);
            s.Panel = panelGo.AddComponent<VillageInventoryPanel>();
            s.Panel.Board = s.View;
            s.Panel.ConnectToBoard();

            var adsGo = new GameObject("AdPopups", typeof(RectTransform));
            adsGo.transform.SetParent(s.Root.transform, false);
            s.Ads = adsGo.AddComponent<AdPopupController>();
            s.Ads.Config = _config;
            s.Ads.GeneratorController = s.Gens;

            s.BootObject = new GameObject("GameSave");
            _cleanup.Add(s.BootObject);
            s.Boot = s.BootObject.AddComponent<GameSaveBootstrap>();
            s.Boot.Board = s.View;
            s.Boot.Screen = s.Screen;
            s.Boot.InventoryPanel = s.Panel;
            s.Boot.AdPopups = s.Ads;
            s.Boot.StartNextVillageWithoutLobby = startNextVillageWithoutLobby;
            s.Boot.Boot(new GameSaveService(storage), _db, () => GameTime.Now);
            return s;
        }

        /// <summary>앱 종료: 이 프레임 끝 저장(LateUpdate 와 같은 FlushNow) 뒤 화면을 모두 지운다.</summary>
        private void Quit(Session s, bool flush = true)
        {
            if (flush) Assert.IsTrue(s.Boot.FlushNow(), "저장 성공");
            Object.DestroyImmediate(s.BootObject);
            Object.DestroyImmediate(s.Root);
        }

        private static List<Vector2Int> CellsOf(BoardModel board, ItemRef item) =>
            board.Pieces().Where(p => p.Value.IsItem && p.Value.Item.Equals(item)).Select(p => p.Key).ToList();

        private static void Deliver(OrderService orders, BoardModel board, int orderNo)
        {
            foreach (var r in orders.GetRequirements(orders.Progress.GetOrder(orderNo)))
                for (int i = 0; i < r.Count; i++)
                {
                    Assert.IsTrue(board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
                    Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                }
            Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(orderNo), $"주문 {orderNo} 납품");
        }

        /// <summary>마을 1 튜토리얼: 시작 아이템 A:1 두 개를 머지(A:2) → 주문 1 납품 → 증강 요청이 열린다.</summary>
        private static void MergeAndDeliverTutorial(Session s)
        {
            var a1 = CellsOf(s.Board, new ItemRef("A", 1));
            Assert.AreEqual(2, a1.Count, "시작 아이템 A:1 ×2");
            Assert.AreEqual(BoardMoveResult.Merged, s.Board.Drop(a1[0], a1[1]), "머지");
            Assert.AreEqual(DeliverResult.Delivered, s.Screen.Orders.TryDeliver(1), "주문 1 납품");
            Assert.IsTrue(s.Screen.AugmentTriggers.HasPendingRequest, "주문 1 완료 → 증강 요청");
        }

        /// <summary>재실행 후 같아야 하는 값.</summary>
        private sealed class Snapshot
        {
            public List<BoardCellSave> Cells;
            public List<int> Completed, Open;
            public List<GeneratorState> Generators;
            public List<string> Augments, Pending;
            public int Rerolls;
            public int Energy, Gold;
            public List<string> Inventory;
        }

        private static Snapshot Take(Session s) => new Snapshot
        {
            Cells = GameSaveService.CaptureBoard(s.Board),
            Completed = s.Screen.Orders.Progress.CompletedOrderNos,
            Open = s.Screen.Orders.Progress.OpenOrderNos,
            Generators = s.Gens.Service.GeneratorIds.Select(id => s.Gens.Service.GetState(id)).ToList(),
            Augments = s.Screen.Augments.SelectedIds.ToList(),
            Pending = s.Screen.Augments.PendingCandidateIds.ToList(),
            Rerolls = s.Screen.Augments.RerollsLeft,
            Energy = s.Screen.Energy.Current,
            Gold = s.Screen.Gold.Amount,
            Inventory = s.Panel.Inventory.Items.Select(p => p.Item.ToString()).ToList(),
        };

        // ───────── 완료 기준 1: 보드·주문·생산기·복구율·증강·리롤·에너지·골드 ─────────

        [Test]
        public void Restart_RestoresBoardOrdersGeneratorsRestoreAugmentsRerollsEnergyGold()
        {
            var storage = new AtomicFileSaveStorage(SavePath);
            var s = Launch(storage);
            Assert.AreEqual(StartLocation.Village, s.Boot.Plan.Location);
            Assert.IsFalse(s.Boot.Plan.RestoreSavedVillage, "처음 실행 = 마을 1 새로 시작");
            Assert.AreEqual(Village1, s.View.VillageId);

            // 머지 + 납품 + 증강 선택
            MergeAndDeliverTutorial(s);
            var candidates = s.Screen.AugmentTriggers.OpenCurrent(new SeededRandom(11));
            Assert.Greater(candidates.Count, 0);
            Assert.AreEqual(AugmentSelectResult.Selected, s.Screen.AugmentTriggers.Choose(candidates[0].AugId));

            // 생산: 충전량을 다 써서 쿨타임에 들어간다
            // (capacity_up 증강은 다음 충전부터 적용되므로 지금 남은 생산량만큼 누른다)
            TestBoards.MakeRoom(s.Board); // 12-10 밀 바구니는 조각 2개, 보드는 거의 꽉 찬 채로 시작
            int capacity = s.Gens.Service.GetRemaining(WheatBasket);
            Assert.Greater(capacity, 0);
            for (int i = 0; i < capacity; i++)
                Assert.AreEqual(ProduceResult.Produced, s.Gens.Service.Tap(WheatBasket), $"생산 {i + 1}");
            Assert.IsTrue(s.Gens.Service.IsCoolingDown(WheatBasket));

            // 이동 (보드 배치) + 인벤토리 보관
            var item = s.Board.Pieces().First(p => p.Value.IsItem);
            Assert.IsTrue(s.Board.TryFindNearestEmpty(new Vector2Int(s.Board.Width - 1, s.Board.Height - 1), out var empty));
            Assert.AreEqual(BoardMoveResult.Moved, s.Board.Drop(item.Key, empty));
            var toStore = s.Board.Pieces().First(p => p.Value.IsItem).Value;
            Assert.AreEqual(TransferResult.Moved, InventoryTransfer.BoardToInventory(s.Board, toStore, s.Panel.Inventory));

            var before = Take(s);
            Assert.AreEqual(1, before.Augments.Count);
            Assert.AreEqual(1, before.Inventory.Count);
            Assert.AreEqual(_db.GetOrder(Village1, 1).Gold, before.Gold);
            Assert.AreEqual(_config.energyStartFirst + _db.GetOrder(Village1, 1).Energy - capacity, before.Energy);
            Quit(s);
            Assert.IsTrue(File.Exists(SavePath), "기기 파일에 저장");
            Assert.IsFalse(File.Exists(storage.TempPath), "다 쓴 임시 파일은 바꿔치기로 사라진다");

            // 재실행
            var r = Launch(new AtomicFileSaveStorage(SavePath));
            Assert.IsTrue(r.Save.LoadedFromStorage);
            Assert.AreEqual(StartLocation.Village, r.Boot.Plan.Location);
            Assert.IsTrue(r.Boot.Plan.RestoreSavedVillage, "저장된 마을 복원");
            var after = Take(r);

            CollectionAssert.AreEqual(before.Cells, after.Cells, "보드 칸별 아이템·생산기 배치");
            CollectionAssert.AreEqual(before.Completed, after.Completed, "완료 주문");
            CollectionAssert.AreEqual(before.Open, after.Open, "열린 주문");
            Assert.AreEqual(before.Generators.Count, after.Generators.Count);
            for (int i = 0; i < before.Generators.Count; i++)
            {
                Assert.AreEqual(before.Generators[i].genId, after.Generators[i].genId);
                Assert.AreEqual(before.Generators[i].remaining, after.Generators[i].remaining, "남은 생산량");
                Assert.AreEqual(before.Generators[i].cooldownEndGameSeconds, after.Generators[i].cooldownEndGameSeconds, "쿨타임 종료 시각");
                Assert.AreEqual(before.Generators[i].unlocked, after.Generators[i].unlocked, "해금");
            }
            CollectionAssert.AreEqual(before.Augments, after.Augments, "증강 목록");
            Assert.AreEqual(before.Rerolls, after.Rerolls, "남은 리롤");
            Assert.AreEqual(before.Energy, after.Energy, "에너지");
            Assert.AreEqual(before.Gold, after.Gold, "골드");
            CollectionAssert.AreEqual(before.Inventory, after.Inventory, "마을 인벤토리 내용물");
            Assert.IsFalse(r.Screen.AugmentTriggers.HasPendingRequest, "고른 증강 화면은 다시 열리지 않는다");
            Assert.AreEqual(ProduceResult.Cooldown, r.Gens.Service.Tap(WheatBasket), "쿨타임 그대로");
        }

        // ───────── 완료 기준 2: 증강 화면이 열린 상태 ─────────

        [Test]
        public void Restart_WithAugmentScreenOpen_ShowsSameThreeCandidatesInOrder_AndSameRerolls()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            MergeAndDeliverTutorial(s);
            var first = s.Screen.AugmentTriggers.OpenCurrent(new SeededRandom(3)).Select(a => a.AugId).ToList();
            Assert.AreEqual(_config.augmentCandidateCount, first.Count, "후보 3장");
            Assert.IsTrue(s.Screen.AugmentTriggers.TryReroll(new SeededRandom(5), out var rerolled), "리롤");
            var shown = rerolled.Select(a => a.AugId).ToList();
            Assert.AreEqual(3, shown.Count);
            int rerollsLeft = s.Screen.Augments.RerollsLeft;
            Assert.AreEqual(_config.rerollPerVillage - 1, rerollsLeft);
            Quit(s);

            var r = Launch(storage);
            Assert.IsTrue(r.Screen.AugmentTriggers.HasPendingRequest, "증강 화면 요청이 그대로 대기 중");
            CollectionAssert.AreEqual(shown, r.Screen.Augments.PendingCandidateIds.ToList(), "저장된 후보·순서");
            Assert.AreEqual(rerollsLeft, r.Screen.Augments.RerollsLeft, "남은 리롤");
            // 다른 난수를 줘도 다시 뽑지 않는다
            var reopened = r.Screen.AugmentTriggers.OpenCurrent(new SeededRandom(999)).Select(a => a.AugId).ToList();
            CollectionAssert.AreEqual(shown, reopened, "같은 후보 3장이 같은 순서로");
            Assert.IsFalse(r.Screen.AugmentTriggers.TryReroll(new SeededRandom(1), out _), "리롤을 다 썼으면 다시 할 수 없다");
        }

        // ───────── 완료 기준 3: 마지막 납품 직후 종료 → 로비, 보상 1회 ─────────

        [Test]
        public void Restart_RightAfterLastDelivery_StartsInLobby_RewardsGrantedOnce()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            int energyStart = s.Screen.Energy.Current;
            int guard = 0;
            while (!s.Screen.Orders.Progress.AllCompleted && guard++ < 50)
                Deliver(s.Screen.Orders, s.Board, s.Screen.Orders.Progress.PreferredOpenOrder.OrderNo);
            Assert.IsTrue(s.Screen.CompleteVillageFromHome(Village1), "섬 홈 해금 건물 (12-04)");
            Assert.IsTrue(s.Screen.IsAwaitingLeave, "완료 기록 후 데이터 삭제 전 (연출 중)");

            var orders = _db.GetOrders(Village1);
            int expectedGold = orders.Sum(o => o.Gold) + _db.GetVillage(Village1).StageGold;
            int expectedEnergy = energyStart + orders.Sum(o => o.Energy) + _db.GetVillage(Village1).StageEnergy;
            Assert.AreEqual(expectedGold, s.Screen.Gold.Amount);
            Assert.AreEqual(expectedEnergy, s.Screen.Energy.Current);
            Quit(s); // 연출 중 강제 종료 (마을 데이터 삭제 전)

            var lobby = Launch(storage, startNextVillageWithoutLobby: false);
            Assert.AreEqual(StartLocation.Lobby, lobby.Boot.Plan.Location, "로비에서 시작");
            Assert.AreEqual(Village1, lobby.Boot.Plan.CleanedVillageId, "남은 마을 1 데이터 정리");
            Assert.AreEqual(Village2, lobby.Boot.Plan.VillageId, "다음 마을 2");
            Assert.IsFalse(lobby.Save.Data.HasVillage, "마을 데이터 삭제");
            Assert.IsNull(lobby.View.Model, "마을 보드를 열지 않는다");
            Assert.IsNull(lobby.Screen.Orders);
            Assert.AreEqual(expectedGold, lobby.Screen.Gold.Amount, "골드 1회만 지급");
            Assert.AreEqual(expectedEnergy, lobby.Screen.Energy.Current, "에너지 1회만 지급");
            Assert.IsTrue(lobby.Boot.Progress.IsCompleted(Village1));
            Assert.IsFalse(lobby.Boot.Progress.HasPendingCleanup);
            Assert.IsTrue(lobby.Boot.Progress.CanEnter(Village2), "마을 2 해금");
            Quit(lobby);

            // 한 번 더 켜도 보상은 그대로, 로비 → 마을 2 입장
            var again = Launch(storage, startNextVillageWithoutLobby: false);
            Assert.AreEqual(StartLocation.Lobby, again.Boot.Plan.Location);
            Assert.IsNull(again.Boot.Plan.CleanedVillageId);
            Assert.AreEqual(expectedGold, again.Screen.Gold.Amount);
            Assert.AreEqual(expectedEnergy, again.Screen.Energy.Current);
            Assert.IsFalse(again.Boot.EnterVillage(Village1), "완료한 마을 재입장 불가");
            Assert.IsTrue(again.Boot.EnterVillage(Village2));
            Assert.AreEqual(Village2, again.Screen.Orders.VillageId);
            Assert.AreEqual(0, again.Screen.Orders.Progress.CompletedCount, "마을 2 는 처음 상태");
            Assert.AreEqual(expectedGold, again.Screen.Gold.Amount);
        }

        [Test]
        public void Restart_InLobbyWithoutLobbyScreen_StartsNextVillage()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            int guard = 0;
            while (!s.Screen.Orders.Progress.AllCompleted && guard++ < 50)
                Deliver(s.Screen.Orders, s.Board, s.Screen.Orders.Progress.PreferredOpenOrder.OrderNo);
            Assert.IsTrue(s.Screen.CompleteVillageFromHome(Village1));
            int gold = s.Screen.Gold.Amount;
            Quit(s);

            var r = Launch(storage); // 로비 화면 없음 → 다음 마을 바로 시작
            Assert.AreEqual(StartLocation.Lobby, r.Boot.Plan.Location);
            Assert.AreEqual(Village2, r.View.VillageId);
            Assert.IsNotNull(r.Screen.Orders);
            Assert.AreEqual(gold, r.Screen.Gold.Amount);
            Assert.AreEqual(Village2, r.Save.Data.village.villageId, "마을 2 상태 저장 시작");
        }

        // ───────── 완료 기준 4: 쓰는 도중 강제 종료 ─────────

        [Test]
        public void CrashWhileWritingTempFile_PreviousSaveLoads()
        {
            var storage = new CrashingFileStorage(SavePath);
            var save = new GameSaveService(storage);
            save.Data.gold = 100;
            Assert.IsTrue(save.Flush());
            int seq = save.Data.saveSeq;

            save.Data.gold = 999;
            storage.CrashNext = true;
            LogAssert.Expect(LogType.Error, new Regex("저장 실패"));
            Assert.IsFalse(save.Flush(), "쓰는 도중 꺼짐");
            Assert.IsTrue(save.IsDirty, "다음에 다시 쓴다");
            Assert.IsTrue(File.Exists(storage.TempPath), "반쯤 쓴 임시 파일이 남아 있다");
            Assert.IsFalse(GameSaveService.TryParse(File.ReadAllText(storage.TempPath), out _), "임시 파일은 깨져 있다");

            // 재실행: 직전 저장본(100)이 정상 로드된다
            var reloaded = new GameSaveService(new AtomicFileSaveStorage(SavePath));
            Assert.IsTrue(reloaded.LoadedFromStorage);
            Assert.AreEqual(100, reloaded.Data.gold);
            Assert.AreEqual(seq, reloaded.Data.saveSeq);

            // 남은 임시 파일이 있어도 다음 저장은 정상
            reloaded.Data.gold = 555;
            Assert.IsTrue(reloaded.Flush());
            Assert.AreEqual(555, new GameSaveService(new AtomicFileSaveStorage(SavePath)).Data.gold);
        }

        [Test]
        public void CorruptMainFile_FallsBackToBackup()
        {
            var storage = new AtomicFileSaveStorage(SavePath);
            var save = new GameSaveService(storage);
            save.Data.gold = 10;
            Assert.IsTrue(save.Flush());
            save.Data.gold = 20;
            Assert.IsTrue(save.Flush());
            Assert.IsTrue(File.Exists(storage.BackupPath), "바꿔치기 전 저장본을 백업으로 남긴다");

            string text = File.ReadAllText(SavePath);
            File.WriteAllText(SavePath, text.Substring(0, text.Length / 2)); // 본 파일이 깨짐 (디스크 오류 등)
            var reloaded = new GameSaveService(new AtomicFileSaveStorage(SavePath));
            Assert.IsTrue(reloaded.LoadedFromStorage);
            Assert.AreEqual(10, reloaded.Data.gold, "백업(직전 저장본) 로드");
        }

        [Test]
        public void NoSaveFile_StartsNewGame()
        {
            var save = new GameSaveService(new AtomicFileSaveStorage(SavePath));
            Assert.IsFalse(save.LoadedFromStorage);
            Assert.AreEqual(0, save.Data.gold);
            Assert.IsFalse(save.Data.HasVillage);
        }

        // ───────── 완료 기준 5: 광고 종류별 일일 횟수 ─────────

        [Test]
        public void AdDailyCounts_PersistAcrossRestart_PerType()
        {
            var storage = new MemorySaveStorage();
            var today = new DateTime(2026, 11, 29, 10, 0, 0);
            var save = new GameSaveService(storage);
            var limits = new AdDailyLimits(_config, () => today, save.AdStore);
            limits.Record(AdType.EnergyRefill);
            limits.Record(AdType.EnergyRefill);
            limits.Record(AdType.CooldownReset);
            for (int i = 0; i < 3; i++) limits.Record(AdType.DoubleReward);
            Assert.IsTrue(save.Flush());

            var save2 = new GameSaveService(storage);
            var limits2 = new AdDailyLimits(_config, () => today.AddHours(5), save2.AdStore);
            Assert.AreEqual(2, limits2.GetCount(AdType.EnergyRefill));
            Assert.AreEqual(1, limits2.GetCount(AdType.CooldownReset));
            Assert.AreEqual(3, limits2.GetCount(AdType.DoubleReward));
            Assert.AreEqual(_config.adDailyLimit - 2, limits2.GetRemaining(AdType.EnergyRefill));
            Assert.AreEqual("2026-11-29", limits2.Date);

            // 다음 날이면 0 부터 (날짜도 저장)
            var save3 = new GameSaveService(storage);
            var nextDay = new AdDailyLimits(_config, () => today.AddDays(1), save3.AdStore);
            Assert.AreEqual(0, nextDay.GetCount(AdType.EnergyRefill));
        }

        [Test]
        public void Bootstrap_ConnectsAdPopupsToSaveFile()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            Assert.AreSame(s.Save.AdStore, s.Ads.DailyStore);
            Assert.IsTrue(s.Ads.EnsureRewards());
            Assert.IsTrue(s.Ads.CanWatch(AdType.EnergyRefill));
            s.Save.AdStore.Save(new AdDailyState
            {
                date = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                energyRefill = _config.adDailyLimit,
            });
            Quit(s);

            var r = Launch(storage);
            Assert.IsTrue(r.Ads.EnsureRewards());
            Assert.IsFalse(r.Ads.CanWatch(AdType.EnergyRefill), "오늘 다 쓴 횟수가 재실행 후에도 유지");
            Assert.IsTrue(r.Ads.CanWatch(AdType.CooldownReset));
        }
    }
}
