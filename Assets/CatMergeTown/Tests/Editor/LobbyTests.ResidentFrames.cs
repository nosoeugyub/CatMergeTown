using System.Collections.Generic;
using System.IO;
using UnityEditor;
using CatMergeTown.Lobby;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-03 섬 주민 3D 동작: Blender 로 렌더한 프레임(Art/Characters/Anim)을 차례로 돌려 보여 준다.
    /// 프레임을 바꿔도 큰 지도 캔버스를 다시 그리지 않도록 주민·나비는 자체 캔버스 층에 있다.
    /// </summary>
    public partial class LobbyTests
    {
        private Sprite NewFrame(string name)
        {
            var tex = new Texture2D(4, 4);
            var sp = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            sp.name = name;
            _cleanup.Add(tex);
            _cleanup.Add(sp);
            return sp;
        }

        [Test]
        public void IslandResidents_PlayRenderedFrames_InOwnCanvas()
        {
            var frames = new List<Sprite> { NewFrame("f0"), NewFrame("f1"), NewFrame("f2") };
            _layout.residentFps = 10f;
            _layout.residentFootFrac = 0.1f;
            _layout.residents.Add(new LobbyLayout.Resident { npcId = "N01", villageId = Village1, mapPosition = Pin1, frames = frames });
            _layout.residents.Add(new LobbyLayout.Resident { npcId = "N02", villageId = Village1, mapPosition = Pin1, sprite = NewFrame("still") });

            var s = Launch(new MemorySaveStorage());
            CompleteVillage(s, Village1);
            Assert.IsTrue(s.Lobby.IsShown);

            var layer = s.Lobby.StandeeLayer;
            Assert.IsNotNull(layer, "주민 층");
            Assert.AreSame(s.Lobby.MapRect, layer.parent, "지도 내용 아래 (같은 좌표)");
            Assert.IsNotNull(layer.GetComponent<Canvas>(), "자체 캔버스");

            var animated = layer.Find("Resident_N01");
            var still = layer.Find("Resident_N02");
            Assert.IsNotNull(animated, "동작 주민이 층 안에 있다");
            Assert.IsNotNull(still, "스탠딩 주민도 층 안에 있다");
            Assert.AreEqual(0.1f, ((RectTransform)animated).pivot.y, 1e-4f, "발끝 = 그림 아래 10%");
            Assert.AreEqual(0f, ((RectTransform)still).pivot.y, 1e-4f, "스탠딩 그림은 그대로 바닥 기준");

            var img = animated.GetComponent<Image>();
            var seen = new HashSet<Sprite>();
            for (float t = 0f; t < 0.3f; t += 0.1f)
            {
                s.Lobby.AnimateStandees(t + 0.001f);
                seen.Add(img.sprite);
            }
            Assert.AreEqual(3, seen.Count, "0.3초 동안 10fps 로 세 장 모두 보인다");
            s.Lobby.AnimateStandees(1.234f);
            Assert.AreEqual(Vector3.one, animated.localScale, "동작 프레임 주민은 숨쉬기 크기 변화 없음 (그림이 움직인다)");
            Assert.AreSame(_layout.residents[1].sprite, still.GetComponent<Image>().sprite, "프레임 없는 주민은 한 장 그대로");
        }

        [TestCase(-1f, 1f)]
        [TestCase(1f, -1f)]
        public void ResidentFacingScale_TurnsWithoutHorizontalSquash(float face, float expected)
        {
            var scale = LobbyScreenView.ResidentFacingScale(face, 1f);
            Assert.AreEqual(expected, scale.x, 1e-4f);
            Assert.AreEqual(1f, scale.y, 1e-4f);
            Assert.AreEqual(1f, scale.z, 1e-4f);
        }

        [Test]
        public void ShippedWalkFrames_ImportAsCompleteSpriteSequences()
        {
            const string folder = "Assets/CatMergeTown/Art/Characters/Anim";
            var directories = Directory.GetDirectories(folder);
            Assert.GreaterOrEqual(directories.Length, 41);
            foreach (var directory in directories)
            {
                string id = Path.GetFileName(directory);
                for (int i = 0; i < 8; i++)
                {
                    string path = $"{folder}/{id}/walk_{id}_{i:00}.png";
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    Assert.IsNotNull(sprite, path);
                    Assert.AreEqual(512f, sprite.rect.width, 0.5f, path);
                    Assert.AreEqual(512f, sprite.rect.height, 0.5f, path);
                }
                for (int i = 0; i < 12; i++)
                {
                    string path = $"{folder}/{id}/anim_{id}_{i:00}.png";
                    Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Sprite>(path), path);
                }
            }
        }

        [Test]
        public void FrameIndex_Loops_AndOffsetsByPhase()
        {
            Assert.AreEqual(0, LobbyScreenView.FrameIndex(0f, 0f, 10f, 12));
            Assert.AreEqual(5, LobbyScreenView.FrameIndex(0.55f, 0f, 10f, 12));
            Assert.AreEqual(0, LobbyScreenView.FrameIndex(1.2f, 0f, 10f, 12), "12장 = 1.2초 한 바퀴");
            Assert.AreEqual(3, LobbyScreenView.FrameIndex(0f, 0.31f, 10f, 12), "주민마다 어긋남");
            Assert.AreEqual(0, LobbyScreenView.FrameIndex(5f, 0f, 10f, 0), "프레임 없음");
            Assert.That(LobbyScreenView.FrameIndex(-0.35f, 0f, 10f, 12), Is.InRange(0, 11), "음수 시간도 범위 안");
        }
    }
}
