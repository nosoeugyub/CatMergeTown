using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-069~T-071: Art/README_ResourceSpec.md 규격표 값이 실제 리소스와 같은지 확인한다.
    /// (임포트 설정 일괄 도구·전체 검사는 T-072 SpriteImportSpecTests 에 있다.)
    /// </summary>
    public class ResourceSpecTests
    {
        private const string Art = "Assets/CatMergeTown/Art/";

        // 규격표 §3 — 원본 크기와 9-slice Border (L, B, R, T)
        private static readonly (string file, int w, int h, Vector4 border)[] UiFrames =
        {
            ("ui_btn_primary", 256, 128, new Vector4(56, 56, 56, 48)),
            ("ui_btn_secondary", 256, 128, new Vector4(56, 56, 56, 48)),
            ("ui_btn_disabled", 256, 128, new Vector4(56, 56, 56, 48)),
            ("ui_panel", 256, 256, new Vector4(64, 64, 64, 64)),
            ("ui_popup", 256, 256, new Vector4(64, 64, 64, 96)),
            ("ui_slot", 160, 160, new Vector4(48, 48, 48, 48)),
            ("ui_order_card", 256, 192, new Vector4(56, 56, 56, 56)),
            ("ui_hud_gold", 320, 96, new Vector4(104, 40, 48, 40)),
            ("ui_hud_energy", 320, 96, new Vector4(104, 40, 48, 40)),
            ("ui_hud_restore", 320, 96, new Vector4(104, 40, 48, 40)),
            ("ui_btn_close", 128, 128, Vector4.zero),
            ("ui_badge_timer", 128, 128, Vector4.zero),
        };

        private static Sprite LoadSprite(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assert.IsNotNull(s, path + " 를 스프라이트로 불러오지 못했다");
            return s;
        }

        [Test]
        public void UiFrames_MatchSpec_SizePpuBorderFullRect()
        {
            foreach (var (file, w, h, border) in UiFrames)
            {
                var path = Art + "UI/" + file + ".png";
                var s = LoadSprite(path);
                Assert.AreEqual(new Vector2(w, h), new Vector2(s.texture.width, s.texture.height), file + " 원본 크기");
                Assert.AreEqual(200f, s.pixelsPerUnit, file + " PPU (UI @2x)");
                Assert.AreEqual(border, s.border, file + " 9-slice Border");
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                var st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                Assert.AreEqual(SpriteMeshType.FullRect, st.spriteMeshType, file + " Mesh Type");
            }
        }

        [Test]
        public void NineSliceFrames_BorderFitsInside()
        {
            foreach (var (file, w, h, border) in UiFrames.Where(f => f.border != Vector4.zero))
            {
                Assert.Less(border.x + border.z, w, file + " 가로 Border 합이 폭보다 작아야 늘어날 가운데가 있다");
                Assert.Less(border.y + border.w, h, file + " 세로 Border 합이 높이보다 작아야 한다");
            }
        }

        [Test]
        public void Icons_Square512_ContentLongSide416()
        {
            var files = Directory.GetFiles(Art + "Items", "*.png")
                .Concat(Directory.GetFiles(Art + "Augments", "aug_*.png")).ToArray();
            Assert.Greater(files.Length, 40, "아이콘 파일 수");
            foreach (var f in files)
            {
                var path = f.Replace('\\', '/');
                var s = LoadSprite(path);
                Assert.AreEqual(512, s.texture.width, path);
                Assert.AreEqual(512, s.texture.height, path);
                Assert.AreEqual(100f, s.pixelsPerUnit, path + " PPU");
                // 규격표 §4: 그림 긴 변 416 (Tight 메쉬의 그림 경계로 확인, 반투명 가장자리 오차 ±6)
                var tex = new Texture2D(2, 2);
                tex.LoadImage(File.ReadAllBytes(path));
                int minX = 512, minY = 512, maxX = -1, maxY = -1;
                var px = tex.GetPixels32();
                for (int y = 0; y < 512; y++)
                for (int x = 0; x < 512; x++)
                {
                    if (px[y * 512 + x].a == 0) continue;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
                Object.DestroyImmediate(tex);
                int longSide = Mathf.Max(maxX - minX + 1, maxY - minY + 1);
                Assert.That(longSide, Is.InRange(410, 418), path + " 그림 긴 변");
            }
        }

        [Test]
        public void AugmentCards_336x480()
        {
            foreach (var f in Directory.GetFiles(Art + "Augments", "card_*.png"))
            {
                var s = LoadSprite(f.Replace('\\', '/'));
                Assert.AreEqual(new Vector2(336, 480), new Vector2(s.texture.width, s.texture.height), f);
            }
        }
    }
}
