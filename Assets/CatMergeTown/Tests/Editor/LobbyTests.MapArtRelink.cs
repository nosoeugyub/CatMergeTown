using CatMergeTown.Editor;
using CatMergeTown.Lobby;
using NUnit.Framework;
using UnityEditor;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 빌드 전 씬 조립(EnsureLayout(true))이 섬 지도 참조를 비우면 폰(Jenkins APK)에서 지도가 단색 바탕으로만 보인다.
    /// 섬 지도는 8192 라 .jpg 이므로 그림 불러오기가 .jpg 도 찾아야 한다.
    /// </summary>
    public partial class LobbyTests
    {
        [Test]
        public void LobbySetup_LoadsJpgMapArt_SoRelinkKeepsIslandMap()
        {
            var map = CatMergeTownLobbySceneSetup.Load("Lobby/lobby_world");
            Assert.IsNotNull(map, "다시 연결할 때 섬 지도(lobby_world.jpg)를 찾아야 한다");

            var layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(CatMergeTownLobbySceneSetup.LayoutPath);
            Assert.IsNotNull(layout);
            Assert.AreEqual(layout.mapSprite, map, "다시 연결해도 지금 저장된 섬 지도와 같은 그림");
        }

        /// <summary>임포트 규칙이 지도를 2048 로 줄이면 마을 그림 밖이 모자이크처럼 깨진다 (지도는 화면 너비의 약 10배로 확대).</summary>
        [Test]
        public void IslandMap_IsImportedAtFullResolution()
        {
            const string path = "Assets/CatMergeTown/Art/Lobby/lobby_world.jpg";
            Assert.AreEqual(8192, SpriteImportPolicy.RuleFor(path).MaxTextureSize);
            Assert.AreEqual(8192, AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(path).width, "실제 들어온 크기");
            Assert.AreEqual(2048, SpriteImportPolicy.RuleFor("Assets/CatMergeTown/Art/Lobby/other.png").MaxTextureSize, "다른 로비 그림은 그대로");
        }
    }
}
