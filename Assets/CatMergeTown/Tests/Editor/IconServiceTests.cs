using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-045 완료 기준: items.csv / generators.csv sprite 칸 → IconService 로 아이콘을 찾는다.
    /// 못 찾으면 대체 아이콘 + 경고 1번. 화면 코드에는 아이콘 경로가 없다.
    /// </summary>
    public class IconServiceTests
    {
        private static readonly string[] Chains = { "A", "B", "C", "D" };

        private GameConfig _config;
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static GameDatabase LoadProjectDatabase()
        {
            var source = CatMergeTownDataAssets.EnsureAssets();
            Assert.IsNotNull(source, "GameDataSource.asset 없음");
            Assert.IsNotNull(source.icons, "GameDataSource.icons (IconCatalog) 가 연결되지 않았다");
            var db = GameDatabase.Load(source);
            Assert.IsNotNull(db.Icons);
            return db;
        }

        [Test]
        public void Items_AllRows_FindSprite_NoNull_NoFallback()
        {
            var db = LoadProjectDatabase();

            // 기획 범위: 4개 체인 × 1~5단계는 반드시 있다
            foreach (var chain in Chains)
                for (int tier = 1; tier <= 5; tier++)
                    Assert.IsTrue(db.HasItem(new ItemRef(chain, tier)), $"items.csv 에 {chain}:{tier} 행이 없다");

            foreach (var row in db.Items)
            {
                Assert.IsFalse(string.IsNullOrEmpty(row.Sprite), $"items.csv {row.Ref} sprite 칸이 비었다");
                var sprite = db.Icons.GetItemIcon(row.Ref);
                Assert.IsNotNull(sprite, $"{row.Ref} 아이콘 null");
                Assert.IsFalse(db.Icons.IsFallback(sprite), $"{row.Ref} '{row.Sprite}' 를 찾지 못했다 (대체 아이콘)");
                Assert.AreEqual(row.Sprite, sprite.name);
            }
            Assert.AreEqual(0, db.Icons.WarningCount);
        }

        [Test]
        public void Generators_All6_FindSprite()
        {
            var db = LoadProjectDatabase();
            var expected = new[] { "wheat_basket", "tool_box", "fruit_basket", "yarn", "seed_pouch", "sand_sieve", "cacao_basket" }; // 12-14 마을 8 카카오 바구니
            CollectionAssert.AreEquivalent(expected, db.Generators.Select(g => g.GenId).ToArray());

            foreach (var gen in db.Generators)
            {
                Assert.IsFalse(string.IsNullOrEmpty(gen.Sprite), $"generators.csv {gen.GenId} sprite 칸이 비었다");
                var sprite = db.Icons.GetGeneratorIcon(gen.GenId);
                Assert.IsNotNull(sprite, $"{gen.GenId} 아이콘 null");
                Assert.IsFalse(db.Icons.IsFallback(sprite), $"{gen.GenId} '{gen.Sprite}' 를 찾지 못했다 (대체 아이콘)");
                Assert.AreEqual(gen.Sprite, sprite.name);
            }
            Assert.AreEqual(0, db.Icons.WarningCount);
        }

        [Test]
        public void MissingSpriteKey_ReturnsFallback_AndWarnsOnce()
        {
            var tex = new Texture2D(4, 4);
            _cleanup.Add(tex);
            var known = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            known.name = "item_A1_test";
            _cleanup.Add(known);
            var catalog = ScriptableObject.CreateInstance<IconCatalog>();
            _cleanup.Add(catalog);
            catalog.sprites.Add(known);

            var db = GameDatabase.FromCsv(_config,
                "chain_id,tier,name,sprite\nA,1,밀,item_A1_test\nA,2,밀가루,no_such_sprite\n",
                "gen_id,chain_id,capacity,cooldown_sec,name,sprite\nwheat_basket,A,10,180,밀 바구니,no_such_gen\n",
                null, null, null);
            var icons = new IconService(db, catalog);

            Assert.AreSame(known, icons.GetItemIcon(new ItemRef("A", 1)));

            LogAssert.Expect(LogType.Warning, new Regex(Regex.Escape(IconService.LogPrefix) + ".*A:2.*no_such_sprite"));
            var first = icons.GetItemIcon(new ItemRef("A", 2));
            var second = icons.GetItemIcon(new ItemRef("A", 2));
            LogAssert.NoUnexpectedReceived();

            Assert.IsNotNull(first);
            Assert.AreSame(icons.Fallback, first);
            Assert.AreSame(first, second);
            Assert.IsTrue(icons.IsFallback(first));
            Assert.AreEqual(1, icons.WarningCount);

            // 생산기도 같은 규칙
            LogAssert.Expect(LogType.Warning, new Regex(Regex.Escape(IconService.LogPrefix) + ".*wheat_basket.*no_such_gen"));
            Assert.AreSame(icons.Fallback, icons.GetGeneratorIcon("wheat_basket"));
            Assert.AreSame(icons.Fallback, icons.GetGeneratorIcon("wheat_basket"));
            LogAssert.NoUnexpectedReceived();
            Assert.AreEqual(2, icons.WarningCount);
        }

        [Test]
        public void BoardView_UsesIconService_ForItemsAndGenerators()
        {
            var db = LoadProjectDatabase();
            var model = BoardSetup.CreateStartBoard(db, new List<DataIssue>());
            var go = new GameObject("IconBoardTest", typeof(RectTransform));
            _cleanup.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(700f, 900f);
            var view = go.AddComponent<BoardView>();
            view.Bind(db, model);

            foreach (var kv in model.Pieces())
            {
                var piece = kv.Value;
                var expected = piece.IsGenerator ? db.Icons.GetGeneratorIcon(piece.GenId) : db.Icons.GetItemIcon(piece.Item);
                var img = view.PieceViews[piece.Id].GetComponent<Image>();
                Assert.AreSame(expected, img.sprite, $"{piece} 아이콘");
                Assert.IsFalse(db.Icons.IsFallback(img.sprite), $"{piece} 대체 아이콘");
            }
        }

        [Test]
        public void UiCode_HasNoHardcodedIconPaths()
        {
            var root = Path.Combine(Application.dataPath, "CatMergeTown", "Scripts", "Runtime");
            var uiDirs = new[] { "Board", "Hud", "Inventory" };
            var forbidden = new Regex(@"Art/Items|Resources\.Load<Sprite>|""(item|gen)_[A-Z]|\.png""");
            var hits = new List<string>();
            foreach (var dir in uiDirs)
                foreach (var file in Directory.GetFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories))
                {
                    var lines = File.ReadAllLines(file);
                    for (int i = 0; i < lines.Length; i++)
                        if (forbidden.IsMatch(lines[i]))
                            hits.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
                }
            Assert.IsEmpty(hits, "아이콘 경로를 직접 적은 곳:\n" + string.Join("\n", hits));
        }
    }
}
