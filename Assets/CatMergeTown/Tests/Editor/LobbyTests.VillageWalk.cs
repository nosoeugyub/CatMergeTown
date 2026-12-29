using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Lobby;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-13 디테일 점검: 연기는 뚫린 굴뚝에서만 나고, 주민·방문객은 건물을 밟거나 건물에 묻히지 않는 길로 가는 쪽을 보며 걷는다.
    /// 자리는 실제 그림 픽셀로 확인한다 (부서진 그림·고친 그림 둘 다).
    /// </summary>
    public partial class LobbyTests
    {
        private const int MaskW = 700;

        /// <summary>배경 그림에 박혀 있어 사람보다 늘 뒤에 그려지는 물건 (칸, 아래 끝 = 바닥). 사람이 그 뒤에 서면 물건 위에 겹쳐 보인다.</summary>
        private static readonly Dictionary<string, float[][]> BakedProps = new Dictionary<string, float[][]>
        {
            ["V01"] = new[]
            {
                new[] { .058f, .185f, .155f, .42f }, new[] { .82f, .15f, 1f, .345f }, new[] { .045f, .43f, .135f, .545f }, // 등대·창고·우물
                new[] { .31f, .47f, .33f, .565f }, new[] { .627f, .475f, .645f, .565f }, new[] { .343f, .335f, .363f, .43f }, new[] { .59f, .335f, .61f, .43f }, // 가로등
                new[] { .195f, .255f, .395f, .30f }, new[] { .565f, .255f, .74f, .30f }, new[] { .505f, .235f, .555f, .28f }, // 울타리·상자
                new[] { .29f, .36f, .338f, .42f }, new[] { .553f, .35f, .573f, .42f }, new[] { .38f, .46f, .40f, .53f }, // 통·수레 손잡이
            },
            ["V02"] = new[]
            {
                new[] { .46f, .45f, .472f, .555f }, new[] { .563f, .385f, .578f, .49f }, new[] { .74f, .14f, .815f, .255f }, // 가로등·나무
                new[] { .375f, .24f, .41f, .275f }, new[] { .585f, .64f, .85f, .80f }, new[] { .805f, .38f, 1f, .55f }, // 덤불·과수원
            },
            ["V03"] = new[]
            {
                new[] { .483f, .513f, .497f, .597f }, new[] { .697f, .498f, .711f, .581f }, new[] { .619f, .39f, .633f, .473f }, // 가로등
                new[] { .554f, .453f, .63f, .514f }, new[] { .528f, .386f, .564f, .425f }, // 화단·긴 의자
                new[] { .445f, .538f, .473f, .574f }, new[] { .457f, .385f, .481f, .413f }, new[] { .59f, .601f, .626f, .638f }, new[] { .60f, .262f, .633f, .298f }, // 덤불
            },
            ["V04"] = new[]
            {
                new[] { 0.287f, 0.582f, 0.298f, 0.654f }, new[] { 0.481f, 0.576f, 0.493f, 0.649f }, new[] { 0.432f, 0.487f, 0.443f, 0.559f }, // 가로등
                new[] { 0.355f, 0.529f, 0.421f, 0.606f }, new[] { 0.417f, 0.479f, 0.448f, 0.513f }, new[] { 0.277f, 0.741f, 0.338f, 0.916f }, // 찻주전자·긴 의자·나무
                new[] { 0.31f, 0.661f, 0.333f, 0.688f }, new[] { 0.235f, 0.507f, 0.253f, 0.528f }, new[] { 0.441f, 0.715f, 0.479f, 0.743f }, new[] { 0.598f, 0.514f, 0.617f, 0.533f }, // 덤불·돌
            },
            ["V05"] = new[]
            {
                new[] { 0.566f, 0.519f, 0.579f, 0.611f }, new[] { 0.719f, 0.527f, 0.732f, 0.62f }, new[] { 0.702f, 0.39f, 0.714f, 0.482f }, // 가로등
                new[] { 0.622f, 0.454f, 0.684f, 0.577f }, new[] { 0.676f, 0.375f, 0.706f, 0.419f }, new[] { 0.215f, 0.279f, 0.243f, 0.406f }, new[] { 0.364f, 0.017f, 0.442f, 0.218f }, new[] { 0.251f, 0.0f, 0.364f, 0.141f }, // 닻·긴 의자·나무
                new[] { 0.778f, 0.523f, 0.799f, 0.555f }, new[] { 0.756f, 0.526f, 0.773f, 0.549f }, new[] { 0.196f, 0.596f, 0.222f, 0.617f }, new[] { 0.405f, 0.534f, 0.43f, 0.581f }, // 덤불·돌
            },
            ["V06"] = new[]
            {
                new[] { 0.318f, 0.335f, 0.329f, 0.447f }, new[] { 0.473f, 0.36f, 0.485f, 0.47f }, new[] { 0.47f, 0.18f, 0.482f, 0.29f }, // 가로등
                new[] { 0.378f, 0.258f, 0.448f, 0.395f }, new[] { 0.35f, 0.16f, 0.384f, 0.215f }, new[] { 0.18f, 0.045f, 0.238f, 0.17f }, // 수정 돌상·긴 의자·나무
                new[] { 0.295f, 0.385f, 0.322f, 0.425f }, new[] { 0.762f, 0.40f, 0.787f, 0.445f }, new[] { 0.765f, 0.28f, 0.79f, 0.32f }, // 작은 수정·덤불
            },
            ["V07"] = new[] // 가로등·눈꽃 돌상·긴 의자·눈 소나무·덤불
            {
                new[] { 0.243f, 0.548f, 0.257f, 0.648f }, new[] { 0.443f, 0.548f, 0.457f, 0.65f }, new[] { 0.44f, 0.406f, 0.454f, 0.506f }, new[] { 0.31f, 0.49f, 0.394f, 0.64f },
                new[] { 0.265f, 0.378f, 0.29f, 0.43f }, new[] { 0.056f, 0.53f, 0.12f, 0.665f }, new[] { 0.4f, 0.72f, 0.47f, 0.86f }, new[] { 0.447f, 0.636f, 0.49f, 0.74f },
                new[] { 0.895f, 0.507f, 0.965f, 0.643f }, new[] { 0.057f, 0.214f, 0.116f, 0.35f }, new[] { 0.526f, 0.27f, 0.58f, 0.38f }, new[] { 0.583f, 0.203f, 0.645f, 0.325f },
                new[] { 0.9f, 0.195f, 0.974f, 0.365f }, new[] { 0.297f, 0.024f, 0.353f, 0.14f }, new[] { 0.846f, 0.493f, 0.878f, 0.538f }, new[] { 0.656f, 0.172f, 0.691f, 0.214f },
            },
            ["V08"] = new[] { new[] { 0.565f, 0.47f, 0.585f, 0.56f }, new[] { 0.37f, 0.45f, 0.48f, 0.57f } }, // 가로등·호박 돌상
            ["V09"] = new[] // 가로등 둘·꿀 돌상·벌통
            {
                new[] { 0.375f, 0.50f, 0.395f, 0.59f }, new[] { 0.615f, 0.50f, 0.635f, 0.59f }, new[] { 0.46f, 0.44f, 0.55f, 0.51f }, new[] { 0.07f, 0.45f, 0.105f, 0.51f },
            },
            ["V10"] = new[] // 가로등 넷·트리·긴 의자·눈사람
            {
                new[] { 0.37f, 0.42f, 0.39f, 0.51f }, new[] { 0.58f, 0.40f, 0.60f, 0.51f }, new[] { 0.645f, 0.42f, 0.665f, 0.51f }, new[] { 0.91f, 0.42f, 0.93f, 0.51f },
                new[] { 0.455f, 0.38f, 0.515f, 0.50f }, new[] { 0.395f, 0.25f, 0.44f, 0.29f }, new[] { 0.79f, 0.45f, 0.83f, 0.52f },
            },
        };

        private static LobbyLayout ShippedLayout() => AssetDatabase.LoadAssetAtPath<LobbyLayout>("Assets/CatMergeTown/Data/LobbyLayout.asset");

        private static Texture2D LoadPng(Object sprite)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));
            return tex;
        }

        private static bool[] AlphaMask(Object sprite, int w, int h)
        {
            var tex = LoadPng(sprite);
            var px = tex.GetPixels32();
            var m = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    m[y * w + x] = px[(int)((y + 0.5f) / h * tex.height) * tex.width + (int)((x + 0.5f) / w * tex.width)].a > 128;
            Object.DestroyImmediate(tex);
            return m;
        }

        private static IEnumerable<(string who, Vector2[] path)> AllPaths(VillageWalkways.Village way)
        {
            foreach (var kv in way.Residents) yield return (kv.Key, kv.Value);
            foreach (var s in way.VisitorSpots) yield return ("방문객", way.VisitorTrunk.Take(s.from + 1).Concat(s.path).ToArray());
        }

        [TestCase("V01")]
        [TestCase("V02")]
        [TestCase("V03")]
        [TestCase("V04")]
        [TestCase("V05")]
        [TestCase("V06")]
        [TestCase("V07")]
        [TestCase("V08")]
        [TestCase("V09")]
        [TestCase("V10")]
        public void Walkways_NeverBuryPeopleInBuildings(string vid)
        {
            var layout = ShippedLayout();
            var art = layout.GetVillageArt(vid);
            var way = VillageWalkways.Get(vid);
            Assert.IsNotNull(way);
            int W = MaskW, H = Mathf.RoundToInt(MaskW * art.aspect);
            var rects = art.objects.Where(o => o.taskId != LobbyScreenView.PierTask).Select(o => o.rect).ToList();
            var masks = new List<(string id, Rect r, int x0, int y0, int w, int h, bool[] m)>();
            foreach (var o in art.objects)
            {
                if (o.taskId == LobbyScreenView.PierTask) continue; // 부두는 밟는 바닥
                int x0 = Mathf.RoundToInt(o.rect.xMin * W), y0 = Mathf.RoundToInt(o.rect.yMin * H), w = Mathf.RoundToInt(o.rect.width * W), h = Mathf.RoundToInt(o.rect.height * H);
                foreach (var (sp, st) in new[] { (o.broken, "부서진"), (o.repaired, "고친") })
                    if (sp != null) masks.Add(($"{st} {o.taskId}", o.rect, x0, y0, w, h, AlphaMask(sp, w, h)));
            }
            // 지도 좌표로 바꾼 칸에서 게임과 같은 앞뒤 규칙(SortKey)을 쓴다
            Rect ToMap(Rect r) { var a = art.ArtToMap(r.min); var b = art.ArtToMap(r.max); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }
            var mapRects = rects.Select(ToMap).ToList();
            float standW = layout.standeeHeight * layout.residentDisplayScale * layout.residentSizeFactor / art.width; // 주민 칸 높이 ÷ 마을 그림 너비
            var person = layout.residents.First(r => r.npcId == "N03").frames[0];
            var problems = new List<string>();
            foreach (var (who, path) in AllPaths(way))
                for (int i = 0; i < path.Length; i++)
                {
                    var a = path[i];
                    var b = path[Mathf.Min(i + 1, path.Length - 1)];
                    for (int t = 0; t < 12; t++)
                    {
                        var p = Vector2.Lerp(a, b, t / 12f);
                        float depth = LobbyScreenView.DepthScale(p.y, layout.residentDepthScale);
                        int side = Mathf.RoundToInt(standW * 0.85f * depth * W);
                        var body = PersonMask(person, side);
                        int total = body.Count(x => x);
                        int px = Mathf.RoundToInt(p.x * W - side * 0.5f), py = Mathf.RoundToInt(p.y * H - side * 25f / 512f);
                        float key = LobbyScreenView.SortKey(art.ArtToMap(p), mapRects);
                        foreach (var o in masks)
                        {
                            bool At(int x, int y) { x -= o.x0; y -= o.y0; return x >= 0 && y >= 0 && x < o.w && y < o.h && o.m[y * o.w + x]; }
                            bool onIt = false;
                            for (int dx = -6; dx <= 6; dx += 3) for (int dy = -2; dy <= 4; dy += 2) onIt |= At(Mathf.RoundToInt(p.x * W) + dx, Mathf.RoundToInt(p.y * H) + dy);
                            if (onIt) problems.Add($"{who} {p} 가 {o.id} 를 밟는다");
                            if (art.ArtToMap(o.r.min).y >= key) continue; // 건물이 뒤에 그려진다
                            int hidden = 0;
                            for (int y = 0; y < side; y++) for (int x = 0; x < side; x++) if (body[y * side + x] && At(px + x, py + y)) hidden++;
                            if (hidden > total * 0.06f) problems.Add($"{who} {p} 가 {o.id} 에 {100 * hidden / total}% 묻힌다");
                        }
                        foreach (var q in BakedProps[vid])
                            if (p.y > q[1] && p.y < q[3] && p.x * W + side * 0.27f > q[0] * W && p.x * W - side * 0.27f < q[2] * W) problems.Add($"{who} {p} 가 배경 물건 ({q[0]}, {q[1]}) 위에 겹친다");
                    }
                }
            Assert.IsEmpty(problems, string.Join("\n", problems.Distinct().Take(20)));
        }

        private static readonly Dictionary<int, bool[]> s_person = new Dictionary<int, bool[]>();
        private static bool[] PersonMask(Sprite sp, int side) => s_person.TryGetValue(side, out var m) ? m : s_person[side] = AlphaMask(sp, side, side);

        [Test]
        public void Residents_StandAtWalkwayStart()
        {
            var layout = ShippedLayout();
            foreach (var vid in VillageWalkways.All.Keys)
            {
                var art = layout.GetVillageArt(vid);
                foreach (var kv in VillageWalkways.Get(vid).Residents)
                {
                    var want = art.ArtToMap(kv.Value[0]);
                    var got = kv.Key == VillageWalkways.GuideId ? layout.guideMapPosition : layout.residents.First(r => r.npcId == kv.Key).mapPosition;
                    Assert.Less((want - got).magnitude, 1e-4f, $"{vid} {kv.Key}: 레이아웃 자리 = 산책길 첫 점");
                }
            }
        }

        [Test]
        public void Chimneys_AreOpen_WhereSmokeComesOut()
        {
            var layout = ShippedLayout();
            var tasks = new List<string>();
            foreach (var vid in VillageWalkways.All.Keys)
            {
                var art = layout.GetVillageArt(vid);
                foreach (var kv in VillageWalkways.Get(vid).Chimneys)
                {
                    tasks.Add(kv.Key);
                    var tex = LoadPng(art.objects.First(o => o.taskId == kv.Key).repaired);
                    foreach (var cap in kv.Value)
                    {
                        Color32 c = tex.GetPixel(Mathf.FloorToInt(cap.x * tex.width), Mathf.FloorToInt(cap.y * tex.height) - 1);
                        Assert.IsTrue(c.a > 200 && Mathf.Max(c.r, c.g, c.b) < 90, $"{vid} {kv.Key}: 연기 자리 ({cap.x:0.000}, {cap.y:0.000}) 가 검은 굴뚝 구멍이어야 한다 — 지금 색 {c}");
                    }
                    Object.DestroyImmediate(tex);
                }
            }
            CollectionAssert.AreEquivalent(LobbyScreenView.ChimneyTasks, tasks.Distinct(), "굴뚝 있는 건물 목록 = 굴뚝 자리 표");
        }

        [Test]
        public void Walkers_FaceWhereTheyGo_AndUseWalkFrames([Values(1, 2, 3, 4, 5, 6, 7, 8)] int seed)
        {
            var prevStore = HomeProgress.Store;
            HomeProgress.Store = new MemoryHomeProgressStore();
            Random.InitState(seed);
            try
            {
                var shipped = ShippedLayout();
                _layout.villageArts.Add(shipped.GetVillageArt(Village1));
                _layout.standeeHeight = shipped.standeeHeight; // 걸음 크기·돌아서는 기준이 키에 비례하므로 실제 게임 값으로
                _layout.residentDisplayScale = shipped.residentDisplayScale;
                _layout.residentSizeFactor = shipped.residentSizeFactor;
                _layout.residentDepthScale = shipped.residentDepthScale;
                _layout.homes.Add(shipped.GetHome(Village1));
                foreach (var r in shipped.residents) _layout.residents.Add(r);
                foreach (var t in shipped.GetHome(Village1).tasks) HomeProgress.MarkDone(Village1, t.taskId);
                var s = Launch(new MemorySaveStorage());
                CompleteVillage(s, Village1);
                var lobby = s.Lobby;
                lobby.RefreshVillageArts();
                lobby.SpawnVisitorsForTest(1, 0.2f);
                var art = shipped.GetVillageArt(Village1);

                var walked = new HashSet<string>();
                var last = lobby.WalkersForTest().ToDictionary(w => w.name, w => w.foot);
                for (int i = 0; i < 900; i++)
                {
                    lobby.TickLifeForTest(0.1f);
                    lobby.AnimateStandees(i * 0.1f);
                    foreach (var w in lobby.WalkersForTest())
                    {
                        if (last.TryGetValue(w.name, out var was) && w.moving && Mathf.Abs(w.foot.x - was.x) > 0.0002f)
                        {
                            Assert.AreEqual(Mathf.Sign(w.foot.x - was.x), w.face, $"{w.name} 은 가는 쪽을 본다 (씨앗 {seed}, {i}번째, {was.x:0.00000}, {was.y:0.00000} → {w.foot.x:0.00000}, {w.foot.y:0.00000})");
                            Assert.AreEqual(-w.face, Mathf.Sign(w.scaleX), $"{w.name}: 그림이 왼쪽을 보므로 오른쪽으로 갈 때만 뒤집는다");
                            Assert.That(Mathf.Abs(w.scaleX), Is.InRange(0.98f, 1.02f), "방향 전환 중 주민 원화 폭 유지");
                            StringAssert.StartsWith("walk_", w.sprite, $"{w.name} 은 걷기 그림을 쓴다 (서 있는 그림이 옆으로 밀리지 않는다)");
                            walked.Add(w.name);
                        }
                        last[w.name] = w.foot;
                    }
                }
                foreach (var id in new[] { "N01", "N02", "N03", "N04" }) CollectionAssert.Contains(walked, "Resident_" + id, "마을 1 주민은 모두 산책한다");
                Assert.IsTrue(walked.Any(n => n.StartsWith("Visitor_")), "방문객도 걷는다");

                var caps = new List<Vector2>();
                foreach (var kv in VillageWalkways.Get(Village1).Chimneys)
                {
                    var r = art.objects.First(o => o.taskId == kv.Key).rect;
                    foreach (var c in kv.Value) caps.Add(art.ArtToMap(new Vector2(r.xMin + r.width * c.x, r.yMin + r.height * c.y)));
                }
                var smoke = lobby.FreshSmokeForTest();
                Assert.IsNotEmpty(smoke, "고친 집 굴뚝에서 연기가 난다");
                foreach (var at in smoke) Assert.IsTrue(caps.Any(c => (c - at).magnitude < 1e-4f), $"연기 {at} 가 굴뚝 구멍에서 나온다");
            }
            finally { HomeProgress.Store = prevStore; }
        }
    }
}
