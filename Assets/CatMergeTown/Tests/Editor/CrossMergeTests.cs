using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Hud;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-09 이종머지 (마을 8부터, 기획 초안 그대로): 레시피 두 아이템(서로 다른 체인, 단계 정확히) → 특제품 1개,
    /// 특제품은 다시 머지 안 됨, 봉인 칸은 같은 아이템으로만 열림, 레시피 표 검증, 처음 발견 기록.
    /// </summary>
    public class CrossMergeTests
    {
        private const string Recipes =
            "recipe_id,village_id,in_a,in_b,out,name\n" +
            "R01,V08,A:3,B:2,R:1,빵 도마 세트\n" +
            "R02,V08,A:4,B:3,R:2,식빵 배달 상자\n";

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        private static BoardModel NewBoard()
        {
            var rules = new MergeRules(chain => chain == "R" ? 2 : 6) { Recipes = RecipeTable.FromCsv(null, Recipes) };
            return new BoardModel(5, 5) { MergeRules = rules };
        }

        private static void Put(BoardModel b, string chain, int tier, Vector2Int cell) =>
            Assert.IsTrue(b.TryPlace(BoardPiece.CreateItem(new ItemRef(chain, tier)), cell));

        [SetUp]
        public void SetUp() => RecipeDiscovery.ResetForTests();

        [TearDown]
        public void TearDown() => RecipeDiscovery.ResetForTests();

        [Test]
        public void RecipePair_MakesSpecial_AtDropCell_InEitherOrder()
        {
            var b = NewBoard();
            MergeEvent? seen = null;
            b.Merged += e => seen = e;
            Put(b, "A", 3, V(0, 0));
            Put(b, "B", 2, V(1, 0));
            Assert.AreEqual(BoardMoveResult.Merged, b.Drop(V(0, 0), V(1, 0)));
            Assert.IsNull(b.Get(V(0, 0)), "재료 2칸 → 1칸");
            Assert.AreEqual(new ItemRef("R", 1), b.Get(V(1, 0)).Item, "놓은 칸에 특제품");
            Assert.IsTrue(seen.Value.IsCross);

            Put(b, "B", 3, V(2, 0));
            Put(b, "A", 4, V(3, 0));
            Assert.AreEqual(BoardMoveResult.Merged, b.Drop(V(2, 0), V(3, 0)), "재료 순서는 상관없다");
            Assert.AreEqual(new ItemRef("R", 2), b.Get(V(3, 0)).Item);
        }

        [Test]
        public void WrongTier_OrNoRecipe_JustSwaps()
        {
            var b = NewBoard();
            Put(b, "A", 4, V(0, 0));
            Put(b, "B", 2, V(1, 0));
            Assert.AreEqual(BoardMoveResult.Swapped, b.Drop(V(0, 0), V(1, 0)), "단계가 정확히 맞아야 한다 (상위 단계 대신 불가)");
            Assert.AreEqual(MergeBlockReason.DifferentChain,
                b.MergeRules.Check(BoardPiece.CreateItem(new ItemRef("A", 1)), BoardPiece.CreateItem(new ItemRef("B", 1)), out _));
        }

        [Test]
        public void SpecialItems_DoNotMergeAgain()
        {
            var b = NewBoard();
            Put(b, "R", 1, V(0, 0));
            Put(b, "R", 1, V(1, 0));
            Assert.AreEqual(BoardMoveResult.Swapped, b.Drop(V(0, 0), V(1, 0)));
            Assert.AreEqual(MergeBlockReason.Special,
                b.MergeRules.Check(b.Get(V(0, 0)), b.Get(V(1, 0)), out _));
        }

        [Test]
        public void SealedCell_OpensOnlyWithSameItem_NotRecipePartner()
        {
            var b = NewBoard();
            Assert.IsTrue(b.Seal(V(2, 2), new ItemRef("B", 2)));
            Put(b, "A", 3, V(0, 0));
            Assert.AreEqual(BoardMoveResult.Returned, b.Drop(V(0, 0), V(2, 2)), "레시피 짝으로는 봉인 칸이 안 열린다");
            Assert.IsTrue(b.IsLocked(V(2, 2)));
            Put(b, "B", 2, V(1, 0));
            Assert.AreEqual(BoardMoveResult.Merged, b.Drop(V(1, 0), V(2, 2)));
            Assert.AreEqual(new ItemRef("B", 3), b.Get(V(2, 2)).Item);
        }

        [Test]
        public void RecipeTable_Validates()
        {
            var t = RecipeTable.FromCsv(null,
                "recipe_id,village_id,in_a,in_b,out,name\n" +
                "R01,V08,A:3,A:2,R:1,같은 체인\n" +
                "R02,V08,A:3,B:2,C:5,결과가 R 이 아님\n" +
                "R03,V08,B:2,A:3,R:3,순서만 다른 같은 조합\n" +
                "R04,V08,A:1,B:1,R:3,같은 결과물\n");
            string all = string.Join("\n", t.Issues);
            StringAssert.Contains("같은 체인", all);
            StringAssert.Contains("특제품 체인", all);
            StringAssert.Contains("같은 재료 조합", all);
            StringAssert.Contains("결과물 'R:3'", all);
            var ok = RecipeTable.FromCsv(null, Recipes);
            CollectionAssert.IsEmpty(ok.Issues);
            Assert.AreEqual("R02", ok.FindByOutput(new ItemRef("R", 2)).RecipeId);
            CollectionAssert.AreEquivalent(new[] { new ItemRef("B", 2) }, ok.PartnersOf(new ItemRef("A", 3)).ToList());
        }

        [Test]
        public void Discovery_FirstTimeOnly()
        {
            var t = RecipeTable.FromCsv(null, Recipes);
            int fired = 0;
            RecipeDiscovery.Discovered += _ => fired++;
            Assert.IsTrue(RecipeDiscovery.OnCrossMerge(t.Rows[0]));
            Assert.IsFalse(RecipeDiscovery.OnCrossMerge(t.Rows[0]), "두 번째부터는 팝업 없음");
            Assert.AreEqual(1, fired);
            Assert.IsTrue(RecipeDiscovery.IsFound("R01"));
            Assert.IsFalse(RecipeDiscovery.IsFound("R02"));
        }

        [Test]
        public void DiscoveryPopup_UsesSharedPanelAndActionArt()
        {
            var go = new GameObject("SkinnedPopup", typeof(RectTransform));
            try
            {
                Sprite Art(string id) => UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/CatMergeTown/Art/UI/" + id + ".png");
                var panel = Art("ui_popup");
                var button = Art("ui_btn_primary");
                Assert.IsNotNull(panel);
                Assert.IsNotNull(button);
                var skin = go.AddComponent<CatMergeTown.Ads.AdPopupController>();
                skin.SetArt(panel, button, null, null, null);
                var popup = go.AddComponent<RecipeDiscoveryPopup>();
                popup.Open(null, RecipeTable.FromCsv(null, Recipes).Rows[0]);
                var frame = go.transform.Find(RecipeDiscoveryPopup.RootName + "/Panel");
                Assert.AreSame(panel, frame.GetComponent<UnityEngine.UI.Image>().sprite);
                Assert.AreSame(button, frame.Find("OkButton").GetComponent<UnityEngine.UI.Image>().sprite);
                frame.Find("OkButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsFalse(popup.IsOpen);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void UpgradePieceAndLockTiles_HaveDedicatedArt()
        {
            var gear = CatMergeTown.Data.IconService.UpgradePiece;
            Assert.IsNotNull(gear);
            Assert.AreEqual(256f, gear.rect.width);
            foreach (bool sealedCell in new[] { true, false })
            {
                var key = BoardView.CoverKey(sealedCell);
                var tile = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/CatMergeTown/Art/Backgrounds/" + key + ".png");
                Assert.IsNotNull(tile, key);
                Assert.AreEqual(new Vector2(256f, 256f), tile.rect.size);
            }
        }

        [Test]
        public void DiscoveryPopup_ShowsFormula()
        {
            var go = new GameObject("PopupHost", typeof(RectTransform));
            try
            {
                var popup = go.AddComponent<RecipeDiscoveryPopup>();
                popup.Open(null, RecipeTable.FromCsv(null, Recipes).Rows[0]);
                Assert.IsTrue(popup.IsOpen);
                Assert.AreEqual("A:3 + B:2 → R:1", popup.FormulaText);
                popup.Close();
                Assert.IsFalse(popup.IsOpen);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
