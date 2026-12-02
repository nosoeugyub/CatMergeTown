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
    }
}
