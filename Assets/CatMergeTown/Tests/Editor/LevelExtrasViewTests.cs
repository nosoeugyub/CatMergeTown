using System.Collections.Generic;
using System.IO;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Extras;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>12-03 미션 칩 자리: 보드 격자 바로 아래 (예전엔 보드 영역 위로 튀어나가 주문 카드 진행 숫자를 가렸다).</summary>
    public class LevelExtrasViewTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        [TestCase(1000f, 1300f)]
        [TestCase(1000f, 1000f)]
        public void MissionChip_SitsBelowGrid_NotAboveBoard(float w, float h)
        {
            var config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(config);
            var db = GameDatabase.FromCsv(config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            db.Extras = LevelExtras.FromCsv(db, ReadTable(LevelExtras.MissionsTable),
                ReadTable(LevelExtras.BubblesTable), ReadTable(LevelExtras.TempGeneratorsTable));
            var model = BoardSetup.CreateStartBoard(db);
            model.MergeRules = new MergeRules(db);

            var canvasGo = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            _cleanup.Add(canvasGo);
            var boardGo = new GameObject("Board", typeof(RectTransform));
            boardGo.transform.SetParent(canvasGo.transform, false);
            ((RectTransform)boardGo.transform).sizeDelta = new Vector2(w, h);
            var board = boardGo.AddComponent<BoardView>();
            board.Bind(db, model);

            var service = new LevelExtrasService(db, "V01", model, null, new GoldWallet(), null, () => 1000d);
            var view = canvasGo.AddComponent<LevelExtrasView>();
            view.Bind(service, board, null);

            var chip = view.MissionChip;
            Assert.IsNotNull(chip);
            var grid = board.Layout.GridSize;
            float chipTop = chip.anchoredPosition.y + (1f - chip.pivot.y) * chip.sizeDelta.y;
            Assert.LessOrEqual(chipTop, -grid.y * 0.5f, "칩은 격자 아래에 있다 (조각을 덮지 않는다)");
            Assert.Less(chipTop, h * 0.5f, "칩이 보드 영역 위로 나가지 않는다 (주문 카드를 가리지 않는다)");
            Assert.LessOrEqual(chip.sizeDelta.x, grid.x, "칩 너비는 격자 너비 이내");
            Assert.AreEqual(LevelExtrasView.ChipHeight, chip.sizeDelta.y, 0.01f);
        }
    }
}
