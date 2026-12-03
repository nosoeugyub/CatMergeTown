using CatMergeTown.Lobby;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>12-03: 섬 지도 두 손가락 확대·축소 — 배율 범위, 지도가 화면을 덮는 최소 크기, 손가락 중심 고정.</summary>
    public partial class LobbyTests
    {
        private static Vector2 ScreenOf(RectTransform rt, Vector2 local) =>
            RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(local));

        [Test]
        public void IslandMap_PinchZoom_ScalesMap_WithinLimits()
        {
            var s = Launch(new MemorySaveStorage());
            OpenIslandHome(s, NotchSafeArea);
            var lobby = s.Lobby;
            var map = lobby.MapRect;
            var viewport = (RectTransform)map.parent;
            var center = ScreenOf(viewport, viewport.rect.center);
            float w0 = map.sizeDelta.x;
            Assert.AreEqual(1f, lobby.UserZoom);

            lobby.ZoomBy(1.5f, center);
            Assert.AreEqual(1.5f, lobby.UserZoom, 1e-4f);
            float aspect = map.sizeDelta.y / map.sizeDelta.x;
            var expect = LobbyScreenView.MapSizeFor(viewport.rect.size, lobby.EffectiveZoom, aspect);
            Assert.Greater(map.sizeDelta.x, w0, "확대하면 지도가 커진다");
            Assert.AreEqual(expect.x, map.sizeDelta.x, 1f, "지도 너비 = 화면 너비 × (기본 배율 × 손가락 배율)");

            lobby.ZoomBy(10f, center);
            Assert.AreEqual(LobbyScreenView.MaxUserZoom, lobby.UserZoom, 1e-4f, "최대 배율에서 멈춘다");

            lobby.ZoomBy(0.001f, center);
            Assert.AreEqual(LobbyScreenView.MinUserZoom, lobby.UserZoom, 1e-4f, "최소 배율에서 멈춘다");
            Assert.GreaterOrEqual(map.sizeDelta.x, viewport.rect.width - 0.5f, "지도는 화면보다 작아지지 않는다");
            Assert.GreaterOrEqual(map.sizeDelta.y, viewport.rect.height - 0.5f);

            lobby.ResetZoom();
            Assert.AreEqual(w0, map.sizeDelta.x, 1f);
        }

        [Test]
        public void IslandMap_PinchZoom_KeepsPointUnderFingers()
        {
            var s = Launch(new MemorySaveStorage());
            OpenIslandHome(s, NotchSafeArea);
            var lobby = s.Lobby;
            var map = lobby.MapRect;
            var viewport = (RectTransform)map.parent;
            lobby.FocusCamera(new Vector2(0.5f, 0.5f));

            // 화면 가운데에서 조금 오른쪽 위 지점을 손가락 중심으로 확대
            var focusLocal = viewport.rect.center + new Vector2(120f, 200f);
            var focus = ScreenOf(viewport, focusLocal);
            Vector2 MapPointUnder(Vector2 screen)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(map, screen, null, out var local);
                var r = map.rect;
                return new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
            }
            var before = MapPointUnder(focus);
            lobby.ZoomBy(1.4f, focus);
            var after = MapPointUnder(focus);
            Assert.AreEqual(before.x, after.x, 0.002f, "손가락 아래 지도 지점이 그대로 (x)");
            Assert.AreEqual(before.y, after.y, 0.002f, "손가락 아래 지도 지점이 그대로 (y)");
        }

        [Test]
        public void PinchFactor_IsDistanceRatio()
        {
            Assert.AreEqual(2f, LobbyScreenView.PinchFactor(Vector2.zero, new Vector2(100, 0), Vector2.zero, new Vector2(200, 0)), 1e-4f);
            Assert.AreEqual(0.5f, LobbyScreenView.PinchFactor(Vector2.zero, new Vector2(0, 200), Vector2.zero, new Vector2(0, 100)), 1e-4f);
            Assert.AreEqual(1f, LobbyScreenView.PinchFactor(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(5, 0)), "손가락이 겹쳐 있으면 1");
        }
    }
}
