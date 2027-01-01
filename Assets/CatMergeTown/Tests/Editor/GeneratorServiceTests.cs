using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-008 완료 기준: 생산기(M3) 생산·충전량·쿨타임·해금.
    /// 실제 데이터 테이블(마을 1)을 쓰고, 게임 시계는 GameTimeService(배율 1)에 가짜 기기 시계를 끼운다.
    /// </summary>
    public class GeneratorServiceTests
    {
        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
            public void Advance(double seconds) => UtcNowSeconds += seconds;
        }

        private const string Village1 = "V01";
        private const string WheatBasket = "wheat_basket";
        private const string ToolBox = "tool_box";

        private GameConfig _config;
        private TimeScaleConfig _timeConfig;
        private FakeClock _clock;
        private GameTimeService _time;
        private GameDatabase _db;
        private BoardModel _board;
        private EnergyService _energy;
        private MemoryGeneratorStateStore _store;
        private GeneratorService _gen;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _timeConfig = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _clock = new FakeClock();
            _time = new GameTimeService(_timeConfig, false, _clock, new MemoryTimeStateStore()); // 배율 1
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv")); // 12-04: 공구 상자 = 목공소(carp) 집 생산기
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));

            _board = TestBoards.Ready(_db);
            _energy = new EnergyService(_config, () => _time.Now, new MemoryEnergyStateStore()); // 첫 마을 20
            _store = new MemoryGeneratorStateStore();
            _gen = NewService();
        }

        [TearDown]
        public void TearDown()
        {
            _gen?.Dispose();
            Object.DestroyImmediate(_config);
            Object.DestroyImmediate(_timeConfig);
        }

        private GeneratorService NewService() =>
            new GeneratorService(_db, _board, _energy, () => _time.Now, Village1, _store);

        [Test]
        public void V01Only_GeneratorPacing_DoesNotIncreaseLaterVillageCapacity()
        {
            _config.firstVillageGeneratorCapacityBonus = 10;
            _config.firstVillageGeneratorCooldownSec = 60;
            Assert.AreEqual(20, _gen.GetCapacity(WheatBasket));
            Assert.AreEqual(60d, _gen.GetCooldownSec(WheatBasket));
            var later = new GeneratorService(_db, _board, _energy, () => _time.Now, "V02", new MemoryGeneratorStateStore());
            Assert.AreEqual(10, later.GetCapacity(WheatBasket));
            Assert.AreEqual(150d, later.GetCooldownSec(WheatBasket));
            later.Dispose();
        }

        private Vector2Int CellOf(string genId) =>
            _board.Pieces().First(p => p.Value.IsGenerator && p.Value.GenId == genId).Key;

        private int CountItems(ItemRef item) => _board.Pieces().Count(p => p.Value.IsItem && p.Value.Item.Equals(item));

        private void FillBoard()
        {
            foreach (var c in _board.AllCells().ToList())
                if (_board.IsEmpty(c)) _board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 3)), c);
            Assert.IsFalse(_board.HasEmptyCell);
        }

        private static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        // ───────── 데이터 ─────────

        [Test]
        public void Data_Generators_Capacity10_Cooldown150()
        {
            foreach (var g in _db.Generators)
            {
                Assert.AreEqual(10, _db.GetCapacity(g), g.GenId);
                Assert.AreEqual(150, _db.GetCooldownSec(g), g.GenId, "12-06 5단계: 180 → 150초");
            }
            Assert.AreEqual(ToolBox, _db.Homes.Get(Village1, "carp").GenId, "12-04: 공구 상자는 섬 홈 목공소를 고치면 생긴다");
            Assert.IsTrue(_db.GetOrders(Village1).All(o => string.IsNullOrEmpty(o.UnlockGen)), "주문으로 여는 생산기 없음");
        }

        [Test]
        public void Start_WheatBasketFull_ToolBoxLocked()
        {
            Assert.IsTrue(_gen.IsUnlocked(WheatBasket));
            Assert.AreEqual(10, _gen.GetRemaining(WheatBasket));
            Assert.IsTrue(_gen.Has(ToolBox));
            Assert.IsFalse(_gen.IsUnlocked(ToolBox));
        }

        // ───────── 완료 기준 1: 탭 → 에너지 1·생산량 1 감소, 가장 가까운 빈칸에 1단계 1개 ─────────

        [Test]
        public void Tap_SpendsEnergyAndCapacity_PlacesTier1AtNearestEmpty()
        {
            var genCell = CellOf(WheatBasket);
            Assert.IsTrue(_board.TryFindNearestEmpty(genCell, out var expected));
            int energy = _energy.Current;
            var wheat = new ItemRef("A", 1);
            int wheatBefore = CountItems(wheat);
            int piecesBefore = _board.Pieces().Count();

            Vector2Int producedAt = default;
            ItemRef producedItem = default;
            _gen.Produced += (id, cell, item) => { producedAt = cell; producedItem = item; };

            Assert.AreEqual(ProduceResult.Produced, _gen.Tap(WheatBasket));
            Assert.AreEqual(energy - 1, _energy.Current);
            Assert.AreEqual(9, _gen.GetRemaining(WheatBasket));
            Assert.AreEqual(wheatBefore + 1, CountItems(wheat));
            Assert.AreEqual(piecesBefore + 1, _board.Pieces().Count());
            Assert.AreEqual(expected, producedAt);
            Assert.AreEqual(wheat, producedItem);
            Assert.AreEqual(wheat, _board.Get(expected).Item);
        }

        [Test]
        public void Tap_PlacesAtNearestEmpty_WhenNeighborsFilled()
        {
            var genCell = CellOf(WheatBasket);
            // 바로 옆 칸이 모두 차면 거리 2 칸에 나온다.
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                _board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 4)), genCell + d);

            Vector2Int at = default;
            _gen.Produced += (id, cell, item) => at = cell;
            Assert.AreEqual(ProduceResult.Produced, _gen.Tap(WheatBasket));

            int min = _board.AllCells().Where(c => c != at && _board.IsEmpty(c)).Select(c => Manhattan(c, genCell)).DefaultIfEmpty(99).Min();
            Assert.LessOrEqual(Manhattan(at, genCell), min);
            Assert.AreEqual(2, Manhattan(at, genCell));
        }

        [Test]
        public void Tap_ViaBoardPiece_Works_ItemPieceIsInvalid()
        {
            var genPiece = _board.Get(CellOf(WheatBasket));
            Assert.AreEqual(ProduceResult.Produced, _gen.Tap(genPiece));

            var item = _board.Pieces().First(p => p.Value.IsItem).Value;
            Assert.AreEqual(ProduceResult.Invalid, _gen.Tap(item));
        }

        // ───────── 완료 기준 2: 빈칸 없음 → 생산 없음·차감 없음·"보드가 가득 찼어요" ─────────

        [Test]
        public void Tap_BoardFull_NoChange_ShowsBoardFullMessage()
        {
            FillBoard();
            int energy = _energy.Current;
            int pieces = _board.Pieces().Count();
            string message = null;
            _gen.BoardFull += m => message = m;

            Assert.AreEqual(ProduceResult.BoardFull, _gen.Tap(WheatBasket));
            Assert.AreEqual(energy, _energy.Current);
            Assert.AreEqual(10, _gen.GetRemaining(WheatBasket));
            Assert.AreEqual(pieces, _board.Pieces().Count());
            Assert.AreEqual("보드가 가득 찼어요", message);
        }

        // ───────── 완료 기준 3: 에너지 0 → 생산 없음·생산량 그대로 ─────────

        [Test]
        public void Tap_ZeroEnergy_NoProduction_CapacityUnchanged()
        {
            Assert.IsTrue(_energy.TrySpend(_energy.Current));
            Assert.AreEqual(0, _energy.Current);
            int pieces = _board.Pieces().Count();
            bool shortage = false;
            _gen.EnergyShortage += _ => shortage = true;

            Assert.AreEqual(ProduceResult.NoEnergy, _gen.Tap(WheatBasket));
            Assert.AreEqual(10, _gen.GetRemaining(WheatBasket));
            Assert.AreEqual(pieces, _board.Pieces().Count());
            Assert.AreEqual(0, _energy.Current);
            Assert.IsTrue(shortage);
        }

        // ───────── 완료 기준 4: 10회 → 쿨타임, 150초(배율 1) 뒤 10 (12-06 5단계: 180 → 150) ─────────

        [Test]
        public void TenProductions_EnterCooldown_RefillAfter150Sec()
        {
            for (int i = 0; i < 10; i++)
                Assert.AreEqual(ProduceResult.Produced, _gen.Tap(WheatBasket), $"{i + 1}회");

            Assert.AreEqual(0, _gen.GetRemaining(WheatBasket));
            Assert.IsTrue(_gen.IsCoolingDown(WheatBasket));
            Assert.AreEqual(150d, _gen.GetCooldownRemainingSec(WheatBasket), 1e-6);
            Assert.AreEqual(10, _energy.Current); // 20 - 10 (150초 이전엔 회복 반영 전 확인)

            _clock.Advance(149);
            Assert.IsTrue(_gen.IsCoolingDown(WheatBasket));
            Assert.AreEqual(0, _gen.GetRemaining(WheatBasket));
            Assert.AreEqual(1d, _gen.GetCooldownRemainingSec(WheatBasket), 1e-6);

            _clock.Advance(1);
            Assert.IsFalse(_gen.IsCoolingDown(WheatBasket));
            Assert.AreEqual(10, _gen.GetRemaining(WheatBasket));
            Assert.AreEqual(ProduceResult.Produced, _gen.Tap(WheatBasket));
            Assert.AreEqual(9, _gen.GetRemaining(WheatBasket));
        }

        [Test]
        public void Cooldown_ScaledTime_10x_FinishesIn15RealSeconds()
        {
            var timeStore = new MemoryTimeStateStore();
            var devTime = new GameTimeService(_timeConfig, true, _clock, timeStore);
            Assert.IsTrue(devTime.TrySetScale(10f));
            _gen.Dispose();
            _gen = new GeneratorService(_db, _board, _energy, () => devTime.Now, Village1, new MemoryGeneratorStateStore());

            for (int i = 0; i < 10; i++) _gen.Tap(WheatBasket);
            Assert.IsTrue(_gen.IsCoolingDown(WheatBasket));
            _clock.Advance(14.9);
            Assert.IsTrue(_gen.IsCoolingDown(WheatBasket));
            _clock.Advance(0.5); // 15.4초 × 10 = 154 게임 초 (부동소수 경계를 피한다)
            Assert.AreEqual(10, _gen.GetRemaining(WheatBasket));
        }

        // ───────── 완료 기준 5: 쿨타임 중 탭 → 남은 시간·광고 버튼 노출 이벤트 ─────────

        [Test]
        public void Tap_DuringCooldown_RaisesRemainingTimeAndAdButtonEvent()
        {
            for (int i = 0; i < 10; i++) _gen.Tap(WheatBasket);
            _clock.Advance(60);
            int energy = _energy.Current;
            int pieces = _board.Pieces().Count();

            GeneratorCooldownInfo? info = null;
            _gen.CooldownTapped += x => info = x;

            Assert.AreEqual(ProduceResult.Cooldown, _gen.Tap(WheatBasket));
            Assert.IsTrue(info.HasValue);
            Assert.AreEqual(WheatBasket, info.Value.GenId);
            Assert.AreEqual(90d, info.Value.RemainingSec, 1e-6);
            Assert.IsTrue(info.Value.ShowAdButton);
            Assert.AreEqual(energy, _energy.Current);
            Assert.AreEqual(pieces, _board.Pieces().Count());
        }

        [Test]
        public void RefillNow_DuringCooldown_RefillsImmediately()
        {
            for (int i = 0; i < 10; i++) _gen.Tap(WheatBasket);
            Assert.IsTrue(_gen.RefillNow(WheatBasket));
            Assert.AreEqual(10, _gen.GetRemaining(WheatBasket));
            Assert.IsFalse(_gen.IsCoolingDown(WheatBasket));
            Assert.IsFalse(_gen.RefillNow(WheatBasket)); // 쿨타임 아니면 false
        }

        [Test]
        public void FormatTime_MinutesSeconds()
        {
            Assert.AreEqual("3:00", BoardGeneratorController.FormatTime(180));
            Assert.AreEqual("2:01", BoardGeneratorController.FormatTime(120.2));
            Assert.AreEqual("0:00", BoardGeneratorController.FormatTime(-5));
        }

        // ───────── 완료 기준 6: 주문 3 완료 전 공구 상자 없음/사용 불가, 완료 직후 사용 가능 ─────────

        [Test]
        public void ToolBox_UnlocksOnlyAfterOrder3()
        {
            // 12-05: 잠긴 생산기도 처음부터 보드에 있다 (누르면 "목공소를 복구하세요")
            Assert.AreEqual(1, _board.Pieces().Count(p => p.Value.IsGenerator && p.Value.GenId == ToolBox), "잠긴 채로 보드에 있음");
            string lockedTap = null;
            _gen.LockedTapped += id => lockedTap = id;
            Assert.AreEqual(ProduceResult.Locked, _gen.Tap(ToolBox));
            Assert.AreEqual(ToolBox, lockedTap, "잠긴 생산기 탭 알림");

            Assert.IsNull(_gen.OnOrderCompleted(1));
            Assert.IsNull(_gen.OnOrderCompleted(2));
            Assert.IsNull(_gen.OnOrderCompleted(3), "12-04: 주문으로는 열리지 않는다");
            Assert.IsFalse(_gen.IsUnlocked(ToolBox));

            string unlocked = null;
            _gen.Unlocked += id => unlocked = id;
            Assert.IsTrue(_gen.Unlock(ToolBox), "섬 홈 목공소 수리");
            Assert.AreEqual(ToolBox, unlocked);
            Assert.IsTrue(_gen.IsUnlocked(ToolBox));
            Assert.AreEqual(1, _board.Pieces().Count(p => p.Value.IsGenerator && p.Value.GenId == ToolBox));
            Assert.AreEqual(10, _gen.GetRemaining(ToolBox));

            int energy = _energy.Current;
            ItemRef produced = default;
            _gen.Produced += (id, cell, item) => produced = item;
            Assert.AreEqual(ProduceResult.Produced, _gen.Tap(ToolBox));
            Assert.AreEqual(new ItemRef("B", 1), produced);
            Assert.AreEqual(energy - 1, _energy.Current);

            Assert.IsFalse(_gen.Unlock(ToolBox), "두 번 해금하지 않음");
            Assert.AreEqual(1, _board.Pieces().Count(p => p.Value.IsGenerator && p.Value.GenId == ToolBox));
        }

        [Test]
        public void ToolBox_OnBoardButLocked_CannotProduce()
        {
            // 12-05: 잠긴 생산기는 처음부터 보드에 있지만 섬 홈에서 고치기 전엔 사용 불가.
            int energy = _energy.Current;
            Assert.AreEqual(ProduceResult.Locked, _gen.Tap(ToolBox));
            Assert.AreEqual(energy, _energy.Current);

            _gen.Unlock(ToolBox); // 섬 홈 목공소 수리
            Assert.AreEqual(1, _board.Pieces().Count(p => p.Value.IsGenerator && p.Value.GenId == ToolBox), "중복 배치 없음");
            Assert.AreEqual(ProduceResult.Produced, _gen.Tap(ToolBox));
        }

        [Test]
        public void ToolBox_UnlockedWhileBoardFull_PlacedWhenCellFrees()
        {
            // 12-05: 잠긴 생산기도 처음부터 보드에 있으므로 보드가 가득 차도 해금하면 그 자리에서 바로 쓴다 (중복 배치 없음)
            FillBoard();
            _gen.Unlock(ToolBox); // 섬 홈 목공소 수리
            Assert.IsTrue(_gen.IsUnlocked(ToolBox));
            Assert.AreEqual(1, _board.Pieces().Count(p => p.Value.IsGenerator && p.Value.GenId == ToolBox));

            var anyItem = _board.Pieces().First(p => p.Value.IsItem).Key;
            _board.Remove(anyItem);
            Assert.AreEqual(1, _board.Pieces().Count(p => p.Value.IsGenerator && p.Value.GenId == ToolBox), "빈칸이 생겨도 하나만");
        }

        // ───────── 저장·복원 (§4 생산기별 남은 생산량·쿨타임 종료 시각) ─────────

        [Test]
        public void State_SavedAndRestored_CooldownContinuesWhileClosed()
        {
            for (int i = 0; i < 10; i++) _gen.Tap(WheatBasket);
            _gen.Unlock(ToolBox); // 섬 홈 목공소 수리
            _gen.Tap(ToolBox);
            _gen.Dispose();

            _clock.Advance(30 * 60); // 앱 30분 종료
            _gen = NewService();
            Assert.AreEqual(10, _gen.GetRemaining(WheatBasket));
            Assert.IsTrue(_gen.IsUnlocked(ToolBox));
            Assert.AreEqual(9, _gen.GetRemaining(ToolBox));
        }
    }
}
