using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-072: 스프라이트 임포트 규격 검사. 기대값은 Art/README_ResourceSpec.md 규격표에서 옮겨 적었다.
    /// 파일 이름은 바꾸지 않는다(11-29 결정)는 원칙에 따라, 종류는 이름 접두사가 아니라 규격표 §3 의 파일 목록과 폴더로 정한다.
    /// </summary>
    public class SpriteImportSpecTests
    {
        private const string Art = "Assets/CatMergeTown/Art/";

        [Test]
        public void AndroidImport_UsesCompactFramesAndCompressedBackground()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) Assert.Ignore("Android only");
            var frames = CatMergeTownLobbySceneSetup.LoadFrames("N02");
            Assert.AreEqual(Directory.GetFiles(Art + "Characters/Anim/N02", "anim_N02_*.png").Length, frames.Count);
            Assert.IsNotEmpty(frames);
            Assert.LessOrEqual(frames[0].texture.width, 256);
            Assert.AreEqual(TextureFormat.ASTC_6x6, frames[0].texture.format);
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Restore/V01_iso/bg.png");
            Assert.AreEqual(TextureFormat.ASTC_8x8, bg.format);
            var audio = (AudioImporter)AssetImporter.GetAtPath(Art + "Audio/bgm_lobby.wav");
            Assert.LessOrEqual(audio.GetOverrideSampleSettings("Android").quality, 0.56f);
        }

        // 규격표 §2 — 폴더별 PPU (검사 대상 폴더)
        private static readonly (string folder, float ppu, SpriteMeshType mesh, int maxSize)[] FolderSpec =
        {
            ("UI", 200f, SpriteMeshType.FullRect, 2048),
            ("Items", 100f, SpriteMeshType.Tight, 2048),
            ("Backgrounds", 100f, SpriteMeshType.Tight, 4096),
        };

        // 규격표 §3 — 9-slice 종류(버튼·패널·팝업·카드·슬롯·HUD 바). 기존 파일 이름 그대로.
        private static readonly string[] NineSliceFrames =
        {
            "UI/ui_btn_primary", "UI/ui_btn_secondary", "UI/ui_btn_disabled",
            "UI/ui_panel", "UI/ui_popup", "UI/ui_order_card", "UI/ui_slot",
            "UI/ui_hud_gold", "UI/ui_hud_energy", "UI/ui_hud_restore",
        };

        // 규격표 §3 — UI 폴더의 단독 아이콘 (128x128)
        private static readonly string[] UiSingleIcons = { "UI/ui_btn_close", "UI/ui_badge_timer" };

        // 규격표 §6 — 새 파일의 아이콘 접두사 (앞으로 들어올 파일도 잡는다)
        private static readonly string[] IconPrefixes = { "icon_", "item_", "ui_icon_", "gen_" };

        private static string[] PngsIn(string folder) =>
            Directory.GetFiles(Art + folder, "*.png").Select(f => f.Replace('\\', '/')).OrderBy(f => f).ToArray();

        private static TextureImporter Importer(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(ti, path + " TextureImporter 없음");
            return ti;
        }

        private static TextureImporterSettings Settings(TextureImporter ti)
        {
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            return st;
        }

        [Test]
        public void PolicyTable_MatchesResourceSpec()
        {
            foreach (var (folder, ppu, mesh, maxSize) in FolderSpec)
            {
                var rule = SpriteImportPolicy.RuleFor(Art + folder + "/x.png");
                Assert.AreEqual(folder, rule.Folder, folder + " 규칙이 없다");
                Assert.AreEqual(ppu, rule.PixelsPerUnit, folder + " PPU");
                Assert.AreEqual(mesh, rule.MeshType, folder + " Mesh Type");
                Assert.AreEqual(maxSize, rule.MaxTextureSize, folder + " 최대 크기");
            }
            Assert.IsNull(SpriteImportPolicy.RuleFor("Assets/02.Script/Prototype/x.png"), "Art 밖은 건드리지 않는다");
        }

        [Test]
        public void UiItemsBackgrounds_AreSprite_WithSpecPpu()
        {
            int n = 0;
            foreach (var (folder, ppu, mesh, _) in FolderSpec)
            {
                foreach (var path in PngsIn(folder))
                {
                    var ti = Importer(path);
                    Assert.AreEqual(TextureImporterType.Sprite, ti.textureType, path + " Texture Type");
                    Assert.AreEqual(SpriteImportMode.Single, ti.spriteImportMode, path + " Sprite Mode");
                    Assert.AreEqual(ppu, ti.spritePixelsPerUnit, path + " PPU");
                    var st = Settings(ti);
                    Assert.AreEqual(mesh, st.spriteMeshType, path + " Mesh Type");
                    Assert.AreEqual(folder == "Items", st.mipmapEnabled, path + " Mipmap (작게 줄여 그리는 아이콘만 켬)");
                    Assert.AreEqual(FilterMode.Bilinear, st.filterMode, path + " Filter");
                    var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    Assert.IsNotNull(s, path + " 스프라이트로 불러오지 못했다");
                    Assert.AreEqual(ppu, s.pixelsPerUnit, path + " 스프라이트 PPU");
                    n++;
                }
            }
            Assert.Greater(n, 60, "검사한 파일 수 (UI 12 + Items 48 + Backgrounds 2)");
        }

        [Test]
        public void NineSliceFrames_HaveBorder_AndFullRect()
        {
            foreach (var f in NineSliceFrames)
            {
                var path = Art + f + ".png";
                var ti = Importer(path);
                Assert.AreNotEqual(Vector4.zero, ti.spriteBorder, path + " 9-slice Border 가 비어 있다");
                Assert.AreEqual(SpriteMeshType.FullRect, Settings(ti).spriteMeshType, path + " Mesh Type");
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(s, path);
                Assert.AreNotEqual(Vector4.zero, s.border, path + " 스프라이트 Border");
            }
        }

        [Test]
        public void AnySpriteWithBorder_IsFullRect()
        {
            // 이름과 상관없이 Border 가 있는 스프라이트는 Full Rect 여야 Sliced 로 제대로 늘어난다.
            foreach (var path in SpriteImportPolicy.AllTexturePaths())
            {
                var ti = Importer(path);
                if (ti.spriteBorder == Vector4.zero) continue;
                Assert.AreEqual(SpriteMeshType.FullRect, Settings(ti).spriteMeshType, path + " Border 가 있는데 Full Rect 가 아니다");
            }
        }

        [Test]
        public void Icons_AreSquare()
        {
            var icons = new HashSet<string>();
            icons.UnionWith(PngsIn("Items"));
            icons.UnionWith(UiSingleIcons.Select(f => Art + f + ".png"));
            icons.UnionWith(SpriteImportPolicy.AllTexturePaths()
                .Where(p => IconPrefixes.Any(pre => Path.GetFileName(p).StartsWith(pre, System.StringComparison.Ordinal))));
            Assert.Greater(icons.Count, 40, "아이콘 파일 수");

            foreach (var path in icons.OrderBy(p => p))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.IsNotNull(tex, path);
                Assert.AreEqual(tex.width, tex.height, path + $" 가로세로가 다르다 ({tex.width}x{tex.height})");
            }
        }

        [Test]
        public void ApplyTool_SecondRun_ChangesNoMeta()
        {
            // 첫 실행: 아직 규칙에 맞지 않던 파일이 있으면 고친다 (도구 본래 동작).
            SpriteImportPolicy.ApplyAll();

            var paths = SpriteImportPolicy.AllTexturePaths();
            Assert.Greater(paths.Count, 0);
            var before = paths.ToDictionary(p => p, p => File.ReadAllText(p + ".meta"));

            int changed = SpriteImportPolicy.ApplyAll();
            Assert.AreEqual(0, changed, "두 번째 실행에서 고친 파일이 있다");
            foreach (var p in paths)
            {
                Assert.AreEqual(before[p], File.ReadAllText(p + ".meta"), p + ".meta 가 두 번째 실행에서 바뀌었다");
                Assert.IsTrue(SpriteImportPolicy.IsConform(Importer(p)), p + " 가 규칙에 맞지 않는다");
            }
        }
    }
}
