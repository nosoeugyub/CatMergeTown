using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.AssetLoading;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 12-11 마을 활기 (PD 요청): 복구할수록 마을이 살아난다.
    /// - 갈매기가 하늘을 난다 (복구 1개부터, 4·8개에 한 마리씩 더)
    /// - 고친 배가 물결에 흔들리다 바다로 나갔다 돌아오고, 돌아올 때마다 다른 마을 동물이 내려 마을을 구경하고 돌아간다
    /// - 고친 집 굴뚝에서 연기가 오른다, 고친 부두 옆에서 물고기가 뛰고 물이 반짝인다
    /// - 주민은 복구가 늘수록 더 많이 거닌다
    /// 터치: 주민·방문객 = 폴짝 + 한마디, 고친 건물 = 통통 + 반짝, 배 = 통통 + 바로 출항, 갈매기 = 놀라 날아감, 물고기 = 반짝.
    /// 그림: 갈매기·물고기·연기·먼지·물빛은 Art/Effects (Addressables 라벨 fx), 반짝·별·펑은 LobbyLayout.fx*.
    /// 12-13 디테일 점검: 연기는 그림 속 굴뚝 구멍(VillageWalkways.Chimneys)에서만 나고, 주민·방문객은 건물에 묻히지 않는 길(VillageWalkways)로
    /// 가는 쪽을 보며 걷는다. 걷는 그림은 걸은 거리에 맞춰 넘겨 발이 미끄러지지 않는다. 그냥 옆으로 미는 거닐기는 없앴다.
    /// 12-11 2차: 방문객 걷기 8장(walk_Nxx)·배 물살(fx_wake)·꽃밭 나비(fx_butterfly)·부두 앉은 갈매기(fx_gull_sit)·말풍선(ui_bubble_speech).
    /// </summary>
    public partial class LobbyScreenView
    {
        public const string LifeLayerName = "VillageLife";
        public const string BoatTask = "boat", PierTask = "pier", GardenTask = "garden", FieldTask = "field";
        /// <summary>굴뚝 연기가 나는 건물 과제 (V01: 빵집 지붕·회관·목공소·모카 집·선장 집, V02: 사과 가게·바느질 가게·우체국·촌장 집, V03: 씨앗 가게·꽃잎 공방·시장 집, V04: 찻잎 창고·도자기 가마·우체국·촌장 집, V05: 모래 창고·등대지기 오두막·소금 창고, V06: 등불 공방·대장간·광부 여관·촌장 집, V07: 치즈 공방·아이스크림 가게·촌장 집, V08: 로스팅 공방·초콜릿 가게·카페, V09: 꽃잎 오두막·꿀빵집·찻집, V10: 눈꽃 오두막·썰매 공방). 자리는 VillageWalkways.Chimneys.</summary>
        public static readonly string[] ChimneyTasks = { "roof", "hall", "carp", "moka", "capt", "apple", "sew", "post", "chief", "seed", "press", "mayor", "tea", "kiln", "sand", "hut", "salt", "workshop", "forge", "inn", "dairy", "parlor", "roastery", "chocolatier", "cafe", "cottage", "bakery", "teahouse", "cabin" };

        /// <summary>복구 상태로 정한 마을 활기 (테스트 가능한 순수 계산).</summary>
        public struct LifeSpec
        {
            public int Gulls;          // 하늘의 갈매기 수
            public bool BoatSails;     // 배가 나갔다 돌아온다
            public int VisitorsMax;    // 배가 데려오는 방문객 동시 최대
            public bool FishJump;      // 부두 옆 물고기·물빛
            public int Smokes;         // 연기 나는 굴뚝 수
            public float ResidentWander; // 주민이 산책을 나가는 잦기 (0 = 제자리, 1 = 자주)
            public int Butterflies;    // 고친 꽃밭 위 나비 수
            public bool GullSits;      // 고친 부두 끝에 갈매기가 앉아 쉰다
        }

        public static LifeSpec LifeFor(ICollection<string> done, int total)
        {
            var s = new LifeSpec();
            int n = done != null ? done.Count : 0;
            if (n == 0) return s;
            s.Gulls = n < 4 ? 1 : n < 8 ? 2 : 3;
            s.BoatSails = done.Contains(BoatTask);
            s.VisitorsMax = s.BoatSails ? Mathf.Min(3, 1 + n / 4) : 0;
            s.FishJump = done.Contains(PierTask);
            s.GullSits = s.FishJump;
            s.Butterflies = done.Contains(GardenTask) || done.Contains(FieldTask) ? (n >= 8 ? 3 : 2) : 0;
            foreach (var c in ChimneyTasks) if (done.Contains(c)) s.Smokes++;
            s.ResidentWander = Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(n / (float)Mathf.Max(1, total)));
            return s;
        }

        /// <summary>주민·방문객이 터치되면 하는 말.</summary>
        // 12-14: 모든 주민이 "냥" 하던 공통 대사 → 주민별 ResidentTapLines (종 울음소리 + 역할 대사)
        public static string[] ResidentLines => ResidentTapLines.Fallback;
        public static string[] VisitorLines => ResidentTapLines.VisitorExtra;

        // ───────── 상태 ─────────

        private enum BoatPhase { Docked, Leaving, Away, Returning }

        private sealed class Puff
        {
            public RectTransform Rt;
            public Image Img;
            public Vector2 Pos, Vel;       // 지도 좌표, 지도 좌표/초
            public float Age, Life;
            public float Size0, Size1;     // 주민 키 배율
            public Color Color;
            public Sprite[] Frames;
            public bool FlipX;
            public float Fps = 6f;
            public float FadeIn;           // 처음 이만큼(0~1)은 서서히 나타난다
            public float Rot;              // 도 (물살 V 를 배가 온 쪽으로 연다)
        }

        private sealed class Butterfly
        {
            public RectTransform Rt;
            public Image Img;
            public float Phase, Speed = 1f, Excite;
            public Vector2 Prev;
        }

        private sealed class Gull
        {
            public RectTransform Rt;
            public Image Img;
            public float Age, Life, Wait, Phase;
            public Vector2 From, To;
            public bool Flee;
            public float FleeAge;
            public Vector2 FleeFrom;
        }

        private sealed class Visitor
        {
            public Standee St;
            public List<Vector2> Path = new List<Vector2>();
            public int Leg;
            public float Wait;
            public bool Returning, Gone;
        }

        /// <summary>섬 주민 산책: 자기 길(VillageWalkways)을 오가다 서서 쉰다.</summary>
        private sealed class Stroller
        {
            public Standee St;
            public Vector2[] Path;         // 지도 좌표. 0 = 서 있는 자리
            public int At, Goal;
            public float Wait;
        }

        private enum SeaKind { Flow, Glint, Bottle, Light }

        private sealed class SeaBit
        {
            public Image Img;
            public SeaKind Kind;
            public Vector2 At;
            public float Phase;
            public float Size; // Light: 지도 너비 비율
        }

        private sealed class VillageLife
        {
            public LobbyLayout.VillageArt Art;
            public Vector2 ArtMin, ArtSize;
            public LifeSpec Spec;
            public Image Boat;
            public BoatPhase Phase = BoatPhase.Docked;
            public float PhaseAge;
            public readonly List<Gull> Gulls = new List<Gull>();
            public readonly List<Visitor> Visitors = new List<Visitor>();
            public float FishTimer = 1.2f, SmokeTimer, WakeTimer;
            public int SmokeTurn;
            public readonly List<Stroller> Strollers = new List<Stroller>();
            public readonly List<Image> Glints = new List<Image>();
            public readonly List<SeaBit> Sea = new List<SeaBit>(); // A13: 처음부터 보이는 아래 바다 (물결·반짝임·병)
            public readonly List<SeaBit> Lights = new List<SeaBit>(); // A32: 고친 집 창문 불빛
            public readonly List<Butterfly> Butterflies = new List<Butterfly>();
            public Image SitGull;
            public float SitGullAway;      // 날아간 뒤 돌아오기까지 남은 초
            public Vector2 SitGullAt;
            public Vector2 ArtPoint(float u, float v) => ArtMin + Vector2.Scale(new Vector2(u, v), ArtSize);
        }

        private RectTransform _lifeLayer;
        private readonly List<VillageLife> _lives = new List<VillageLife>();
        private readonly List<Puff> _puffs = new List<Puff>();
        private readonly List<(RectTransform rt, float until, Standee follow)> _speech = new List<(RectTransform, float, Standee)>();
        private readonly Dictionary<Image, float> _bounce = new Dictionary<Image, float>();
        private float _lifeTime, _sortTimer;
        private string _lifeKey;

        public const float BoatDockSec = 14f, BoatSailSec = 5f, BoatAwaySec = 4f;

        /// <summary>방문객 수 (테스트·캡처용).</summary>
        public int VisitorCount { get { int n = 0; foreach (var l in _lives) foreach (var v in l.Visitors) if (!v.Gone) n++; return n; } }
        /// <summary>하늘의 갈매기 수 (테스트용).</summary>
        public int GullCount { get { int n = 0; foreach (var l in _lives) n += l.Gulls.Count; return n; } }
        /// <summary>꽃밭 나비 수 (테스트용).</summary>
        public int ButterflyCount { get { int n = 0; foreach (var l in _lives) n += l.Butterflies.Count; return n; } }
        /// <summary>부두에 앉아 있는 갈매기 수 (테스트용).</summary>
        public int SitGullCount { get { int n = 0; foreach (var l in _lives) if (l.SitGull != null && l.SitGull.gameObject.activeSelf) n++; return n; } }
        /// <summary>떠 있는 말풍선 수 (테스트용).</summary>
        public int SpeechCount => _speech.Count;

        private static void Kill(Component c)
        {
            if (c == null) return;
            if (Application.isPlaying) Destroy(c.gameObject);
            else DestroyImmediate(c.gameObject);
        }

        private static Sprite FxSprite(string key) => AddressableAssetStore.Find<Sprite>(key);

        private static Sprite[] FxFrames(string prefix, int count)
        {
            var list = new List<Sprite>();
            for (int i = 0; i < count; i++)
            {
                var s = FxSprite($"{prefix}_{i:00}");
                if (s != null) list.Add(s);
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        private float StandH => _mapContent != null ? _mapContent.sizeDelta.x * (layout != null ? layout.standeeHeight * layout.residentDisplayScale * layout.residentSizeFactor : 0.05f) : 50f;

        private RectTransform EnsureLifeLayer()
        {
            if (_lifeLayer != null) return _lifeLayer;
            _lifeLayer = AdUi.Stretch(LifeLayerName, _mapContent);
            return _lifeLayer;
        }

        // ───────── 만들기·갱신 ─────────

        /// <summary>복구 상태가 바뀌면(또는 처음) 마을마다 활기를 다시 정한다. RefreshVillageArts 가 부른다.</summary>
        private void RefreshLife()
        {
            if (_mapContent == null || layout == null || layout.villageArts == null) return;
            var key = new System.Text.StringBuilder();
            foreach (var a in layout.villageArts)
                if (a != null && !string.IsNullOrEmpty(a.villageId)) key.Append(a.villageId).Append(':').Append(LobbyQuestLayer.DoneCount(a.villageId)).Append(';');
            if (_lifeKey == key.ToString()) return;
            _lifeKey = key.ToString();
            EnsureLifeLayer();

            foreach (var a in layout.villageArts)
            {
                if (a == null || string.IsNullOrEmpty(a.villageId)) continue;
                var home = layout.GetHome(a.villageId);
                var done = new HashSet<string>();
                if (home != null && home.tasks != null)
                    foreach (var t in home.tasks) if (t != null && LobbyQuestLayer.IsDone(a.villageId, t.taskId)) done.Add(t.taskId);
                var life = _lives.Find(l => l.Art == a);
                if (life == null)
                {
                    var half = new Vector2(a.width, a.width * a.aspect) * 0.5f;
                    life = new VillageLife { Art = a, ArtMin = a.mapPosition - half, ArtSize = half * 2f };
                    _lives.Add(life);
                }
                life.Spec = LifeFor(done, home != null && home.tasks != null ? home.tasks.Count : 0);
                life.Boat = null;
                foreach (var (vid, o, img) in _villageObjects)
                    if (vid == a.villageId && o.taskId == BoatTask && life.Spec.BoatSails) life.Boat = img;
                while (life.Gulls.Count < life.Spec.Gulls) life.Gulls.Add(NewGull(life, life.Gulls.Count == 0 ? 0.35f : -1f));
                while (life.Gulls.Count > life.Spec.Gulls) { Kill(life.Gulls[life.Gulls.Count - 1].Rt); life.Gulls.RemoveAt(life.Gulls.Count - 1); }
                if (life.Sea.Count == 0) BuildSea(life);
                BuildWindowLights(life, done);
                if (life.Spec.FishJump && life.Glints.Count == 0) BuildGlints(life);
                foreach (var g in life.Glints) if (g != null) g.gameObject.SetActive(life.Spec.FishJump);
                while (life.Butterflies.Count < life.Spec.Butterflies)
                {
                    var bf = NewButterfly(life);
                    if (bf == null) break;
                    life.Butterflies.Add(bf);
                }
                while (life.Butterflies.Count > life.Spec.Butterflies) { Kill(life.Butterflies[life.Butterflies.Count - 1].Rt); life.Butterflies.RemoveAt(life.Butterflies.Count - 1); }
                if (life.Spec.GullSits && life.SitGull == null) BuildSitGull(life);
                if (!life.Spec.GullSits && life.SitGull != null) { Kill(life.SitGull); life.SitGull = null; }
            }

            EnsureStrollers();
        }

        /// <summary>주민 산책: 주민마다 자기 길을 오간다. 활기(RefreshLife)가 주민보다 먼저 만들어지므로 주민을 세운 뒤(BuildResidents)에도 부른다.</summary>
        private void EnsureStrollers()
        {
            foreach (var st in _standees)
            {
                if (st.VillageId == null || st.NpcId == null) continue;
                var life = _lives.Find(l => l.Art.villageId == st.VillageId);
                if (life == null || life.Strollers.Exists(x => x.St == st)) continue;
                var way = VillageWalkways.Get(st.VillageId);
                if (way == null || !way.Residents.TryGetValue(st.NpcId, out var uv) || uv.Length < 2) continue;
                var path = new Vector2[uv.Length];
                for (int i = 0; i < uv.Length; i++) path[i] = life.ArtPoint(uv[i].x, uv[i].y);
                st.LifeDriven = true;
                life.Strollers.Add(new Stroller { St = st, Path = path, Wait = 1.5f + 1.7f * life.Strollers.Count });
            }
        }

        private Gull NewGull(VillageLife life, float startProgress)
        {
            var rt = AdUi.Rect("Gull", _lifeLayer, life.ArtPoint(0.5f, 0.9f), life.ArtPoint(0.5f, 0.9f));
            var frames = FxFrames("fx_gull", 4);
            var img = CmtImage.CreateIconImage(rt, frames != null ? frames[0] : null, Color.clear); // 갈매기 (Art/Effects/fx_gull)
            img.raycastTarget = true;
            var g = new Gull { Rt = rt, Img = img, Phase = Random.value * 6f };
            LifeTap.Attach(rt.gameObject, this, () => TapGull(g));
            ResetGull(life, g, startProgress < 0f ? Random.Range(1f, 4f) : 0f);
            if (startProgress >= 0f) g.Age = g.Life * startProgress;
            return g;
        }

        private static void ResetGull(VillageLife life, Gull g, float wait)
        {
            bool right = Random.value < 0.5f;
            float y0 = Random.Range(0.62f, 0.95f), y1 = y0 + Random.Range(-0.08f, 0.08f);
            g.From = life.ArtPoint(right ? -0.08f : 1.08f, y0);
            g.To = life.ArtPoint(right ? 1.08f : -0.08f, y1);
            g.Age = 0f;
            g.Life = Random.Range(9f, 13f);
            g.Wait = wait;
            g.Flee = false;
        }

        private void BuildGlints(VillageLife life)
        {
            var sp = FxSprite("fx_water_glint");
            if (sp == null) return;
            foreach (var p in new[] { new Vector2(0.30f, 0.05f), new Vector2(0.72f, 0.04f), new Vector2(0.86f, 0.13f), new Vector2(0.38f, 0.14f) })
            {
                var at = life.ArtPoint(p.x, p.y);
                var rt = AdUi.Rect("Glint", _lifeLayer, at, at);
                var img = CmtImage.CreateIconImage(rt, sp, Color.clear); // 물빛 반짝 (Art/Effects/fx_water_glint)
                img.raycastTarget = false;
                life.Glints.Add(img);
            }
        }

        // A13 (12-12): 섬 아래 빈 바다에 받은 그림을 깐다 — 물결(fx_water_flow)·물빛(fx_water_glint)·떠다니는 병(lobby_bottle).
        // 부두가 있는 마을(바다에 닿은 마을)만. 자리는 마을 그림 비율 (v < 0 은 그림 아래 바다).
        internal static readonly Vector2[] SeaFlowAt = { new Vector2(0.33f, -0.04f), new Vector2(0.66f, -0.09f) };
        internal static readonly Vector2[] SeaGlintAt =
        {
            new Vector2(0.30f, 0.06f), new Vector2(0.47f, -0.05f), new Vector2(0.66f, 0.03f),
            new Vector2(0.36f, -0.12f), new Vector2(0.62f, -0.10f), new Vector2(0.55f, 0.06f),
        };
        internal static readonly Vector2 SeaBottleAt = new Vector2(0.62f, 0.05f);
        internal const string SeaFlowName = "SeaFlow", SeaGlintName = "SeaGlint", SeaBottleName = "SeaBottle";

        private void BuildSea(VillageLife life)
        {
            if (TaskRect(life, PierTask) == null) return;
            var flow = FxSprite("fx_water_flow");
            if (flow != null)
                for (int i = 0; i < SeaFlowAt.Length; i++) AddSea(life, SeaFlowName, flow, SeaKind.Flow, SeaFlowAt[i], i * 2.3f);
            var glint = FxSprite("fx_water_glint");
            if (glint != null)
                for (int i = 0; i < SeaGlintAt.Length; i++) AddSea(life, SeaGlintName, glint, SeaKind.Glint, SeaGlintAt[i], i * 1.37f);
            var bottle = FxSprite("lobby_bottle");
            if (bottle != null) AddSea(life, SeaBottleName, bottle, SeaKind.Bottle, SeaBottleAt, 0f);
        }

        private void AddSea(VillageLife life, string name, Sprite sp, SeaKind kind, Vector2 uv, float phase)
        {
            var at = life.ArtPoint(uv.x, uv.y);
            var rt = AdUi.Rect(name, _lifeLayer, at, at);
            var img = CmtImage.CreateIconImage(rt, sp, Color.clear);
            img.raycastTarget = false;
            if (kind == SeaKind.Flow) rt.SetAsFirstSibling(); // 물결은 맨 아래
            life.Sea.Add(new SeaBit { Img = img, Kind = kind, At = at, Phase = phase });
        }

        // A32 (12-12): 고친 집에 따뜻한 창문 불빛(fx_window_light)을 은은하게 켠다. 자리는 그 집 그림 칸 안 비율.
        internal static readonly Dictionary<string, Vector2> WindowLightAt = new Dictionary<string, Vector2>
        {
            { "roof", new Vector2(0.602f, 0.357f) }, { "hall", new Vector2(0.763f, 0.332f) }, { "carp", new Vector2(0.365f, 0.368f) },
            { "moka", new Vector2(0.737f, 0.420f) }, { "capt", new Vector2(0.705f, 0.334f) },
            { "apple", new Vector2(0.72f, 0.39f) }, { "sew", new Vector2(0.68f, 0.40f) }, { "post", new Vector2(0.717f, 0.368f) }, { "chief", new Vector2(0.716f, 0.327f) },
            { "seed", new Vector2(0.74f, 0.40f) }, { "press", new Vector2(0.683f, 0.40f) }, { "mayor", new Vector2(0.76f, 0.365f) }, { "mill", new Vector2(0.546f, 0.387f) },
        }; // 완성 집 캡처(1080x2400)에서 잰 창문 자리
        /// <summary>과제 이름이 앞 마을과 같은 집이 있는 마을은 여기 값만 쓴다 (12-13 마을 4: 우체국·촌장 집·물레방아 이름이 겹친다).</summary>
        internal static readonly Dictionary<string, Dictionary<string, Vector2>> VillageWindowLightAt = new Dictionary<string, Dictionary<string, Vector2>>
        {
            ["V04"] = new Dictionary<string, Vector2>
            {
                ["tea"] = new Vector2(0.603f, 0.422f), ["post"] = new Vector2(0.598f, 0.458f), ["chief"] = new Vector2(0.57f, 0.351f), ["mill"] = new Vector2(0.42f, 0.438f),
                ["kiln"] = new Vector2(0.431f, 0.258f), // 아궁이 불빛
            },
            ["V05"] = new Dictionary<string, Vector2>
            {
                ["sand"] = new Vector2(0.707f, 0.454f), ["hut"] = new Vector2(0.723f, 0.446f), ["salt"] = new Vector2(0.566f, 0.483f),
                ["light"] = new Vector2(0.499f, 0.744f), // 등대 렌즈 불빛
            },
            ["V06"] = new Dictionary<string, Vector2>
            {
                ["workshop"] = new Vector2(0.51f, 0.313f), ["forge"] = new Vector2(0.666f, 0.414f), ["inn"] = new Vector2(0.72f, 0.44f), ["chief"] = new Vector2(0.723f, 0.30f),
            },
            ["V07"] = new Dictionary<string, Vector2>
            {
                ["parlor"] = new Vector2(0.701f, 0.408f), ["dairy"] = new Vector2(0.456f, 0.389f), ["windmill"] = new Vector2(0.502f, 0.427f), // 촌장 집 창문은 트리에 가려 뺌
            },
        };
        internal const float WindowLightSize = 0.01526f; // 지도 너비 비율 (창문 약 2.4배). 마을 그림 너비가 달라도 집 크기는 같다
        internal const string WindowLightName = "WindowLight";

        private void BuildWindowLights(VillageLife life, HashSet<string> done)
        {
            foreach (var b in life.Lights) if (b.Img != null) Kill(b.Img.rectTransform);
            life.Lights.Clear();
            var sp = FxSprite("fx_window_light");
            if (sp == null) return;
            foreach (var kv in VillageWindowLightAt.TryGetValue(life.Art.villageId ?? "", out var own) ? own : WindowLightAt)
            {
                if (!done.Contains(kv.Key)) continue;
                var r = TaskRect(life, kv.Key);
                if (r == null) continue;
                var p = r.Value;
                var at = life.ArtPoint(p.xMin + p.width * kv.Value.x, p.yMin + p.height * kv.Value.y);
                var rt = AdUi.Rect(WindowLightName, _lifeLayer, at, at);
                var img = CmtImage.CreateIconImage(rt, sp, Color.clear);
                img.raycastTarget = false;
                life.Lights.Add(new SeaBit { Img = img, Kind = SeaKind.Light, At = at, Phase = life.Lights.Count * 1.7f, Size = WindowLightSize });
            }
        }

        private void TickSea(VillageLife life, float h)
        {
            foreach (var b in life.Lights)
            {
                if (b.Img == null) continue;
                float w = b.Size * _mapContent.sizeDelta.x;
                b.Img.rectTransform.sizeDelta = new Vector2(w, w);
                b.Img.color = new Color(1f, 1f, 1f, 0.55f + 0.15f * Mathf.Sin(_lifeTime * 2.1f + b.Phase) * Mathf.Sin(_lifeTime * 0.7f + b.Phase));
            }
            float t = _lifeTime;
            foreach (var b in life.Sea)
            {
                if (b.Img == null) continue;
                var rt = b.Img.rectTransform;
                switch (b.Kind)
                {
                    case SeaKind.Flow: // 천천히 옆으로 흐르며 숨 쉬듯
                    {
                        float dx = Mathf.Sin(t * 0.25f + b.Phase) * life.ArtSize.x * 0.015f;
                        rt.anchorMin = rt.anchorMax = b.At + new Vector2(dx, 0f);
                        rt.sizeDelta = new Vector2(h * 2.6f, h * 2.6f);
                        b.Img.color = new Color(1f, 1f, 1f, 0.4f + 0.25f * Mathf.Sin(t * 0.6f + b.Phase));
                        break;
                    }
                    case SeaKind.Glint:
                    {
                        float a = Mathf.Clamp01(Mathf.Sin(t * 1.4f + b.Phase * 1.9f) * 0.8f + 0.2f);
                        b.Img.color = new Color(1f, 1f, 1f, a);
                        rt.sizeDelta = new Vector2(h * 0.5f, h * 0.5f) * (0.8f + 0.2f * a);
                        break;
                    }
                    case SeaKind.Bottle: // 물 위에서 까딱
                    {
                        float bob = Mathf.Sin(t * 1.3f) * life.ArtSize.y * 0.004f;
                        rt.anchorMin = rt.anchorMax = b.At + new Vector2(0f, bob);
                        rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 0.9f) * 8f);
                        rt.sizeDelta = new Vector2(h * 0.6f, h * 0.6f);
                        b.Img.color = Color.white;
                        break;
                    }
                }
            }
        }

        private Rect? TaskRect(VillageLife life, string taskId)
        {
            foreach (var (vid, o, img) in _villageObjects)
                if (vid == life.Art.villageId && o != null && o.taskId == taskId) return o.rect;
            return null;
        }

        private Butterfly NewButterfly(VillageLife life)
        {
            var frames = FxFrames("fx_butterfly", 4);
            if (frames == null || (TaskRect(life, GardenTask) ?? TaskRect(life, FieldTask)) == null) return null;
            var rt = AdUi.Rect("Butterfly", _lifeLayer, life.ArtPoint(0.5f, 0.5f), life.ArtPoint(0.5f, 0.5f));
            var img = CmtImage.CreateIconImage(rt, frames[0], Color.clear); // 꽃밭 나비 (Art/Effects/fx_butterfly)
            img.raycastTarget = true;
            var b = new Butterfly { Rt = rt, Img = img, Phase = Random.value * 20f, Speed = Random.Range(0.8f, 1.2f) };
            LifeTap.Attach(rt.gameObject, this, () => TapButterfly(b));
            return b;
        }

        private void BuildSitGull(VillageLife life)
        {
            var sp = FxSprite("fx_gull_sit");
            var pier = TaskRect(life, PierTask);
            if (sp == null || pier == null) return;
            var p = pier.Value;
            life.SitGullAt = life.ArtPoint(p.center.x - p.width * 0.32f, p.yMin + p.height * 0.12f); // 부두 바다 쪽 왼쪽 끝 (방문객 길 밖)
            var rt = AdUi.Rect("GullSit", EnsureStandeeLayer(), life.SitGullAt, life.SitGullAt);
            rt.pivot = new Vector2(0.5f, 0.15f);
            life.SitGull = CmtImage.CreateIconImage(rt, sp, Color.clear); // 앉은 갈매기 (Art/Effects/fx_gull_sit)
            life.SitGull.raycastTarget = true;
            LifeTap.Attach(rt.gameObject, this, () => TapSitGull(life));
        }

        // ───────── 매 프레임 ─────────

        private void TickLife(float dt)
        {
            if (_mapContent == null || !IsShown || _lifeLayer == null) return;
            _lifeTime += dt;
            float h = StandH;
            foreach (var life in _lives)
            {
                bool visible = PinVisible(life.Art.villageId);
                TickGulls(life, dt, h, visible);
                foreach (var b in life.Sea) if (b.Img != null) b.Img.gameObject.SetActive(visible);
                foreach (var b in life.Lights) if (b.Img != null) b.Img.gameObject.SetActive(visible);
                if (!visible) continue;
                TickSea(life, h);
                TickBoat(life, dt);
                TickVisitors(life, dt);
                TickStrollers(life, dt);
                TickSmoke(life, dt);
                TickFish(life, dt);
                TickButterflies(life, dt, h);
                TickSitGull(life, dt, h);
                for (int i = 0; i < life.Glints.Count; i++)
                {
                    var g = life.Glints[i];
                    if (g == null || !g.gameObject.activeSelf) continue;
                    float a = Mathf.Clamp01(Mathf.Sin(_lifeTime * 1.7f + i * 1.9f) * 0.8f + 0.2f);
                    g.color = new Color(1f, 1f, 1f, a);
                    g.rectTransform.sizeDelta = new Vector2(h * 0.55f, h * 0.55f) * (0.8f + 0.2f * a);
                }
            }
            TickPuffs(dt, h);
            TickBounce();
            TickSpeech(h);
            _sortTimer -= dt;
            if (_sortTimer <= 0f && _standees.Exists(st => st.LifeDriven && st.Moving))
            {
                _sortTimer = 0.25f;
                SortDepth(); // 걸으면 앞뒤가 바뀐다
            }
        }

        private bool PinVisible(string vid) => Progress == null || GetPinState(vid) != LobbyPinState.Locked;

        private void TickGulls(VillageLife life, float dt, float h, bool visible)
        {
            var frames = FxFrames("fx_gull", 4);
            foreach (var g in life.Gulls)
            {
                if (g.Rt == null) continue;
                if (!visible) { g.Rt.gameObject.SetActive(false); continue; }
                if (g.Wait > 0f) { g.Wait -= dt; g.Rt.gameObject.SetActive(false); continue; }
                g.Rt.gameObject.SetActive(true);
                Vector2 pos;
                bool goingRight = g.To.x > g.From.x;
                if (g.Flee)
                {
                    g.FleeAge += dt;
                    pos = g.FleeFrom + new Vector2(goingRight ? 1f : -1f, 1.1f) * (life.ArtSize.x * 0.5f * g.FleeAge);
                    if (g.FleeAge > 1.6f) ResetGull(life, g, Random.Range(3f, 6f));
                }
                else
                {
                    g.Age += dt;
                    float p = g.Age / g.Life;
                    pos = Vector2.Lerp(g.From, g.To, p) + new Vector2(0f, Mathf.Sin(g.Age * 1.3f + g.Phase) * life.ArtSize.y * 0.015f);
                    if (p >= 1f) ResetGull(life, g, Random.Range(2f, 6f));
                }
                g.Rt.anchorMin = g.Rt.anchorMax = pos;
                g.Rt.sizeDelta = new Vector2(h * 0.75f, h * 0.75f);
                g.Rt.localScale = new Vector3(goingRight ? 1f : -1f, 1f, 1f); // 그림은 오른쪽을 본다
                if (frames != null)
                {
                    var f = frames[FrameIndex(_lifeTime, g.Phase, g.Flee ? 14f : 7f, frames.Length)];
                    if (g.Img.sprite != f) CmtImage.ApplyIcon(g.Img, f);
                }
                g.Rt.SetAsLastSibling(); // 하늘이라 맨 위
            }
        }

        /// <summary>배가 나가는 쪽 (마을 그림 비율). 기본 = 오른쪽 아래 바다, 마을 5 는 바다가 왼쪽이다.</summary>
        internal static Vector2 BoatOut(string villageId) => villageId == "V05" ? new Vector2(-0.16f, -0.07f) : new Vector2(0.34f, -0.18f);

        private void TickBoat(VillageLife life, float dt)
        {
            var boat = life.Boat;
            if (boat == null) return;
            life.PhaseAge += dt;
            var rt = boat.rectTransform;
            var outVec = Vector2.Scale(BoatOut(life.Art.villageId), life.ArtSize);
            var px = Vector2.Scale(outVec, _mapContent.sizeDelta);
            float k = 0f, alpha = 1f;
            switch (life.Phase)
            {
                case BoatPhase.Docked:
                    if (life.PhaseAge >= BoatDockSec) NextBoatPhase(life, BoatPhase.Leaving);
                    break;
                case BoatPhase.Leaving:
                    k = Mathf.SmoothStep(0f, 1f, life.PhaseAge / BoatSailSec);
                    alpha = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
                    if (life.PhaseAge >= BoatSailSec) NextBoatPhase(life, BoatPhase.Away);
                    break;
                case BoatPhase.Away:
                    k = 1f; alpha = 0f;
                    if (life.PhaseAge >= BoatAwaySec) NextBoatPhase(life, BoatPhase.Returning);
                    break;
                case BoatPhase.Returning:
                    k = 1f - Mathf.SmoothStep(0f, 1f, life.PhaseAge / BoatSailSec);
                    alpha = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
                    if (life.PhaseAge >= BoatSailSec)
                    {
                        NextBoatPhase(life, BoatPhase.Docked);
                        SpawnVisitor(life); // 배가 손님을 데려왔다
                    }
                    break;
            }
            float bob = Mathf.Sin(_lifeTime * 1.4f) * _mapContent.sizeDelta.y * life.ArtSize.y * 0.004f;
            rt.anchoredPosition = px * k + new Vector2(0f, bob);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_lifeTime * 1.1f) * 3f);
            boat.color = new Color(1f, 1f, 1f, alpha);
            boat.raycastTarget = alpha > 0.5f;
            // 물살: 움직이는 동안 배 꼬리에 V 물살 (fx_wake 4장, 없으면 물보라)
            bool moving = life.Phase == BoatPhase.Leaving || life.Phase == BoatPhase.Returning;
            life.WakeTimer -= dt;
            if (moving && alpha > 0.3f && life.WakeTimer <= 0f)
            {
                var foot = new Vector2((rt.anchorMin.x + rt.anchorMax.x) * 0.5f, rt.anchorMin.y) + new Vector2(px.x / _mapContent.sizeDelta.x, px.y / _mapContent.sizeDelta.y) * k;
                var wake = FxFrames("fx_wake", 4);
                if (wake != null)
                {
                    life.WakeTimer = 0.35f;
                    // 그림의 V 는 꼭짓점이 위(가운데에서 0.35칸)이고 아래로 열린다 → 꼭짓점을 배 밑에 두고 가는 쪽 반대로 열리게 돌린다. 배보다 아래층에 그린다
                    var map = _mapContent.sizeDelta;
                    var dir = (life.Phase == BoatPhase.Leaving ? px : -px).normalized;
                    var back = new Vector2(-dir.x / map.x, -dir.y / map.y) * (WakeTip * StandH);
                    var hull = foot + new Vector2(0f, (rt.anchorMax.y - rt.anchorMin.y) * 0.25f);
                    var p = AddPuff(null, wake, hull + back * WakeSize0, back * ((WakeSize1 - WakeSize0) / WakeSec), WakeSec, WakeSize0, WakeSize1, new Color(1f, 1f, 1f, 0.9f));
                    p.Fps = 4f / WakeSec;
                    p.Rot = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                    if (p.Rt != null) p.Rt.SetParent(EnsureWakeLayer(), false);
                }
                else
                {
                    life.WakeTimer = 0.2f;
                    AddPuff(layout != null ? layout.fxPoof : null, null, foot, new Vector2(0f, life.ArtSize.y * 0.01f), 0.9f, 0.25f, 0.6f, new Color(0.9f, 0.97f, 1f, 0.8f));
                }
            }
        }

        private const float WakeSec = 1.2f, WakeSize0 = 0.9f, WakeSize1 = 1.15f, WakeTip = 0.35f;
        private RectTransform _wakeLayer;

        /// <summary>배 물살 층: 건물·배·주민 층 바로 아래 (물살이 돛을 덮지 않게).</summary>
        private RectTransform EnsureWakeLayer()
        {
            if (_wakeLayer != null) return _wakeLayer;
            _wakeLayer = AdUi.Stretch("WakeLayer", _mapContent);
            if (_standeeLayer != null) _wakeLayer.SetSiblingIndex(_standeeLayer.GetSiblingIndex());
            return _wakeLayer;
        }

        private static void NextBoatPhase(VillageLife life, BoatPhase p)
        {
            life.Phase = p;
            life.PhaseAge = 0f;
        }

        /// <summary>배가 손님(다른 마을 동물)을 내려 준다: 부두 → 광장 → 구경 자리 → 잠시 구경 → 되돌아가 배에 탄다.</summary>
        private void SpawnVisitor(VillageLife life)
        {
            int alive = 0;
            foreach (var v in life.Visitors) if (!v.Gone) alive++;
            if (alive >= life.Spec.VisitorsMax || layout == null || layout.residents == null) return;
            // 아직 열리지 않은 마을의 동물 (이 섬에 없는 얼굴)
            var guests = layout.residents.FindAll(r => r != null && r.frames != null && r.frames.Count > 0 && r.frames[0] != null
                                                      && r.villageId != life.Art.villageId
                                                      && !life.Visitors.Exists(v => !v.Gone && v.St.Rt.name == "Visitor_" + r.npcId));
            if (guests.Exists(r => !PinVisible(r.villageId))) guests.RemoveAll(r => PinVisible(r.villageId)); // 아직 섬에 없는 얼굴부터
            if (guests.Count == 0) return;
            var g = guests[Random.Range(0, guests.Count)];
            var path = VisitorPath(life);
            if (path.Count < 2) return;

            var rt = AdUi.Rect("Visitor_" + g.npcId, EnsureStandeeLayer(), path[0], path[0]);
            rt.pivot = new Vector2(0.5f, layout.residentFootFrac);
            var img = CmtImage.CreateIconImage(rt, g.frames[0], Color.clear); // 방문객 (다른 마을 주민 동작 프레임)
            img.raycastTarget = true;
            var st = new Standee { Rt = rt, VillageId = null, NpcId = g.npcId, Img = img, Frames = g.frames,
                                   Phase = Random.value * 3f, LifeDriven = true, JumpStart = _lifeTime }; // 배에서 폴짝
            _standees.Add(st);
            var visitor = new Visitor { St = st, Path = path };
            life.Visitors.Add(visitor);
            LifeTap.Attach(rt.gameObject, this, () => TapStandee(st, ResidentTapLines.ForVisitor(st.NpcId)));
            AddPuff(layout.fxSparkle, null, path[0] + new Vector2(0f, life.ArtSize.y * 0.03f), Vector2.up * life.ArtSize.y * 0.02f, 0.6f, 0.5f, 0.8f, Color.white);
            SortDepth();
        }

        /// <summary>방문객 길 (VillageWalkways). 지금 다른 손님이 가지 않는 구경 자리를 고른다. 길이 없는 마을이면 빈 목록.</summary>
        private List<Vector2> VisitorPath(VillageLife life)
        {
            var path = new List<Vector2>();
            var way = VillageWalkways.Get(life.Art.villageId);
            if (way == null || way.VisitorTrunk.Length == 0 || way.VisitorSpots.Length == 0) return path;
            var free = new List<(int from, Vector2[] path)>();
            foreach (var s in way.VisitorSpots)
            {
                var end = s.path[s.path.Length - 1];
                var at = life.ArtPoint(end.x, end.y);
                if (!life.Visitors.Exists(v => !v.Gone && (v.Path[v.Path.Count - 1] - at).sqrMagnitude < 1e-8f)) free.Add(s);
            }
            if (free.Count == 0) return path;
            var spot = free[Random.Range(0, free.Count)];
            for (int i = 0; i <= spot.from; i++) path.Add(life.ArtPoint(way.VisitorTrunk[i].x, way.VisitorTrunk[i].y));
            foreach (var p in spot.path) path.Add(life.ArtPoint(p.x, p.y));
            return path;
        }

        /// <summary>걷기 8장 한 바퀴(두 걸음)에 나아가는 거리 ÷ 주민 키 — walk_2d.py 의 보폭에서 잰 값. 이만큼 가면 그림이 한 바퀴 돈다 → 발이 미끄러지지 않는다.</summary>
        public const float WalkCycleHeights = 0.17f;
        public const float StrollCyclesPerSec = 1.15f, VisitorCyclesPerSec = 1.5f;

        /// <summary>목표 쪽으로 한 프레임 걷는다: 가는 쪽을 보고, 걸은 거리만큼 걷기 그림을 넘기고, 먼지를 낸다. 닿으면 true.</summary>
        private bool WalkToward(VillageLife life, Standee st, Vector2 target, float cyclesPerSec, float dt)
        {
            var size = _mapContent.sizeDelta;
            var pos = st.Rt.anchorMin;
            var d = Vector2.Scale(target - pos, size); // 화면에서 같은 빠르기로 보이게 px 로 잰다
            float h = StandH * st.Depth;
            float step = h * WalkCycleHeights * cyclesPerSec * dt;
            st.Moving = true;
            if (Mathf.Abs(d.x) > h * 0.02f) st.Face = d.x > 0f ? 1f : -1f;
            bool there = d.magnitude <= step;
            pos = there ? target : pos + Vector2.Scale(d.normalized * step, new Vector2(1f / Mathf.Max(1f, size.x), 1f / Mathf.Max(1f, size.y)));
            st.WalkCycle += Mathf.Min(step, d.magnitude) / Mathf.Max(1f, h * WalkCycleHeights);
            st.Rt.anchorMin = st.Rt.anchorMax = pos;
            st.DustTimer -= dt;
            if (st.DustTimer <= 0f)
            {
                st.DustTimer = 0.5f / cyclesPerSec; // 발을 디딜 때마다
                var dust = FxFrames("fx_dust", 4);
                if (dust != null) AddPuff(null, dust, pos, Vector2.zero, 0.45f, 0.2f, 0.32f, new Color(1f, 1f, 1f, 0.6f));
            }
            return there;
        }

        private void TickStrollers(VillageLife life, float dt)
        {
            if (life.Spec.ResidentWander <= 0f) return;
            foreach (var s in life.Strollers)
            {
                var st = s.St;
                if (st.Rt == null || !st.Rt.gameObject.activeSelf) continue;
                bool talking = _speech.Exists(x => x.follow == st);
                if (s.Wait > 0f || talking)
                {
                    s.Wait -= dt;
                    st.Moving = false;
                    if (s.Wait > 0f || talking) continue;
                    if (s.At == s.Goal) s.Goal = (s.At + 1 + Random.Range(0, s.Path.Length - 1)) % s.Path.Length;
                }
                // 길의 점을 차례로 지난다 (0 ↔ 1 ↔ 2)
                int next = s.Goal > s.At ? s.At + 1 : s.At - 1;
                if (!WalkToward(life, st, s.Path[next], StrollCyclesPerSec, dt)) continue;
                s.At = next;
                if (s.At != s.Goal) continue;
                st.Moving = false;
                s.Wait = Random.Range(4f, 8f) / Mathf.Max(0.3f, life.Spec.ResidentWander);
            }
        }

        private void TickVisitors(VillageLife life, float dt)
        {
            for (int i = life.Visitors.Count - 1; i >= 0; i--)
            {
                var v = life.Visitors[i];
                if (v.Gone) { life.Visitors.RemoveAt(i); continue; }
                var st = v.St;
                if (v.Wait > 0f)
                {
                    v.Wait -= dt;
                    st.Moving = false;
                    continue;
                }
                int next = v.Returning ? v.Leg - 1 : v.Leg + 1;
                if (next < 0 || next >= v.Path.Count)
                {
                    if (!v.Returning) { v.Returning = true; v.Wait = Random.Range(4f, 7f); continue; } // 구경
                    // 배로 돌아왔다 → 사라진다 (배가 다음에 데려간다)
                    AddPuff(layout != null ? layout.fxPoof : null, null, st.Rt.anchorMin, Vector2.up * life.ArtSize.y * 0.02f, 0.7f, 0.6f, 0.9f, new Color(1f, 0.97f, 0.9f, 0.9f));
                    _standees.Remove(st);
                    Kill(st.Shadow);
                    Kill(st.Rt);
                    v.Gone = true;
                    continue;
                }
                if (WalkToward(life, st, v.Path[next], VisitorCyclesPerSec, dt)) v.Leg = next;
            }
        }

        private void TickSmoke(VillageLife life, float dt)
        {
            if (life.Spec.Smokes == 0) return;
            life.SmokeTimer -= dt;
            if (life.SmokeTimer > 0f) return;
            life.SmokeTimer = 0.55f;
            life.SmokeTurn++;
            var smoke = FxSprite("fx_smoke");
            var way = VillageWalkways.Get(life.Art.villageId);
            if (smoke == null || way == null) return;
            float h = StandH;
            int k = 0;
            foreach (var (vid, o, img) in _villageObjects)
            {
                if (vid != life.Art.villageId || o == null || !way.Chimneys.TryGetValue(o.taskId, out var caps) || !LobbyQuestLayer.IsDone(vid, o.taskId)) continue;
                foreach (var cap in caps)
                {
                    if ((k++ + life.SmokeTurn) % 2 != 0) continue; // 굴뚝마다 번갈아 — 한꺼번에 뿜지 않게
                    var at = life.ArtPoint(o.rect.xMin + o.rect.width * cap.x, o.rect.yMin + o.rect.height * cap.y);
                    // 연기 그림의 구름은 칸의 약 48% → 첫 크기가 굴뚝 구멍 너비가 되게
                    float s0 = cap.z * o.rect.width * life.ArtSize.x * _mapContent.sizeDelta.x / 0.48f / Mathf.Max(1f, h);
                    var p = AddPuff(smoke, null, at, new Vector2(life.ArtSize.x * Random.Range(0.003f, 0.007f), life.ArtSize.y * 0.018f), 3.2f, s0 * 0.8f, s0 * 2.1f, new Color(1f, 1f, 1f, 0.8f));
                    p.FadeIn = 0.12f;
                }
            }
        }

        private void TickFish(VillageLife life, float dt)
        {
            if (!life.Spec.FishJump) return;
            life.FishTimer -= dt;
            if (life.FishTimer > 0f) return;
            life.FishTimer = Random.Range(4f, 8f);
            SpawnFish(life);
        }

        private void SpawnFish(VillageLife life)
        {
            var fish = FxFrames("fx_fish", 4);
            if (fish == null) return;
            Rect pier = new Rect(0.43f, 0.07f, 0.1f, 0.19f);
            foreach (var (vid, o, img) in _villageObjects) if (vid == life.Art.villageId && o.taskId == PierTask) pier = o.rect;
            bool left = Random.value < 0.5f;
            var at = life.ArtPoint(left ? pier.xMin - Random.Range(0.04f, 0.12f) : pier.xMax + Random.Range(0.02f, 0.06f), pier.yMin + Random.Range(0.0f, 0.06f));
            var p = AddPuff(null, fish, at, Vector2.zero, 0.9f, 0.7f, 0.7f, Color.white);
            p.Fps = 4f / 0.9f;
            p.FlipX = !left;
            if (p.Rt != null)
            {
                p.Img.raycastTarget = true;
                LifeTap.Attach(p.Rt.gameObject, this, () => { Burst(p.Pos, 3); Haptics.Light(); });
            }
        }

        // ───────── 작은 조각 (연기·물보라·반짝) ─────────

        private Puff AddPuff(Sprite sprite, Sprite[] frames, Vector2 pos, Vector2 vel, float life, float s0, float s1, Color c)
        {
            var sp = frames != null ? frames[0] : sprite;
            var p = new Puff { Pos = pos, Vel = vel, Life = life, Size0 = s0, Size1 = s1, Color = c, Frames = frames };
            if (sp == null || _lifeLayer == null) return p;
            p.Rt = AdUi.Rect("Puff", _lifeLayer, pos, pos);
            p.Img = CmtImage.CreateIconImage(p.Rt, sp, Color.clear); // 연기·물보라·반짝 (Art/Effects)
            p.Img.raycastTarget = false;
            _puffs.Add(p);
            return p;
        }

        private void TickPuffs(float dt, float h)
        {
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                var p = _puffs[i];
                p.Age += dt;
                if (p.Rt == null || p.Age >= p.Life)
                {
                    Kill(p.Rt);
                    _puffs.RemoveAt(i);
                    continue;
                }
                float k = p.Age / p.Life;
                p.Pos += p.Vel * dt;
                p.Rt.anchorMin = p.Rt.anchorMax = p.Pos;
                float s = Mathf.Lerp(p.Size0, p.Size1, k) * h;
                p.Rt.sizeDelta = new Vector2(s, s);
                p.Rt.localScale = new Vector3(p.FlipX ? -1f : 1f, 1f, 1f);
                if (p.Rot != 0f) p.Rt.localRotation = Quaternion.Euler(0f, 0f, p.Rot);
                if (p.Frames != null)
                {
                    var f = p.Frames[Mathf.Min(p.Frames.Length - 1, Mathf.FloorToInt(p.Age * p.Fps))];
                    if (p.Img.sprite != f) CmtImage.ApplyIcon(p.Img, f);
                    p.Img.color = p.Color;
                }
                else p.Img.color = new Color(p.Color.r, p.Color.g, p.Color.b, p.Color.a * (1f - k * k) * (p.FadeIn > 0f ? Mathf.Clamp01(k / p.FadeIn) : 1f));
            }
        }

        private void Burst(Vector2 at, int n)
        {
            if (layout == null) return;
            for (int i = 0; i < n; i++)
            {
                var dir = Random.insideUnitCircle.normalized;
                AddPuff(i % 3 == 0 ? layout.fxStar : layout.fxSparkle, null, at, dir * 0.012f, Random.Range(0.6f, 0.9f), 0.35f, 0.15f, Color.white);
            }
        }

        // ───────── 터치 ─────────

        /// <summary>주민·방문객 터치: 폴짝 + 한마디 + 반짝.</summary>
        private void TapStandee(Standee st, string[] lines)
        {
            if (IsInputLocked || st == null || st.Rt == null) return;
            st.JumpStart = _lifeTime;
            Haptics.Light();
            Burst(st.Rt.anchorMin + new Vector2(0f, 0.01f), 3);
            Say(st, lines[Random.Range(0, lines.Length)]);
        }

        /// <summary>고친 건물 터치: 통통 + 반짝 (굴뚝 집이면 연기 한 번 더).</summary>
        private void TapObject(string vid, LobbyLayout.VillageObjectArt o, Image img)
        {
            if (IsInputLocked || img == null || !LobbyQuestLayer.IsDone(vid, o.taskId)) return;
            var life = _lives.Find(l => l.Art.villageId == vid);
            if (o.taskId == BoatTask && life != null && life.Boat == img)
            {
                if (life.Phase == BoatPhase.Docked) NextBoatPhase(life, BoatPhase.Leaving); // 뱃고동 → 바로 출항
            }
            _bounce[img] = _lifeTime;
            Haptics.Light();
            var r = img.rectTransform;
            var top = new Vector2((r.anchorMin.x + r.anchorMax.x) * 0.5f, Mathf.Lerp(r.anchorMin.y, r.anchorMax.y, 0.7f));
            Burst(top, 5);
            if (life != null && System.Array.IndexOf(ChimneyTasks, o.taskId) >= 0) life.SmokeTimer = 0f;
        }

        private void TapGull(Gull g)
        {
            if (IsInputLocked || g.Flee || g.Rt == null) return;
            g.Flee = true;
            g.FleeAge = 0f;
            g.FleeFrom = g.Rt.anchorMin;
            Haptics.Light();
            AddPuff(layout != null ? layout.fxPoof : null, null, g.FleeFrom, Vector2.zero, 0.5f, 0.4f, 0.8f, Color.white);
        }

        private void TapButterfly(Butterfly b)
        {
            if (IsInputLocked || b.Rt == null) return;
            b.Excite = 1.5f; // 1.5초 동안 빠르고 크게 돈다
            Haptics.Light();
            Burst(b.Rt.anchorMin, 2);
        }

        private void TapSitGull(VillageLife life)
        {
            if (IsInputLocked || life.SitGull == null || !life.SitGull.gameObject.activeSelf) return;
            Haptics.Light();
            AddPuff(layout != null ? layout.fxPoof : null, null, life.SitGullAt, Vector2.zero, 0.5f, 0.4f, 0.8f, Color.white);
            life.SitGull.gameObject.SetActive(false);
            life.SitGullAway = Random.Range(8f, 12f);
            // 하늘의 갈매기 하나가 그 자리에서 날아오른다
            var g = life.Gulls.Find(x => !x.Flee);
            if (g != null && g.Rt != null)
            {
                g.Wait = 0f;
                g.Flee = true;
                g.FleeAge = 0f;
                g.FleeFrom = life.SitGullAt;
            }
        }

        private void TickButterflies(VillageLife life, float dt, float h)
        {
            if (life.Butterflies.Count == 0) return;
            var frames = FxFrames("fx_butterfly", 4);
            var garden = TaskRect(life, GardenTask) ?? TaskRect(life, FieldTask); // 마을 1 꽃밭, 마을 3 꽃밭 언덕
            if (frames == null || garden == null) return;
            var gr = garden.Value;
            for (int i = 0; i < life.Butterflies.Count; i++)
            {
                var b = life.Butterflies[i];
                if (b.Rt == null) continue;
                b.Excite = Mathf.Max(0f, b.Excite - dt);
                b.Phase += dt * b.Speed * (1f + b.Excite * 1.5f);
                float t = b.Phase;
                // 꽃밭 위를 팔랑팔랑 (큰 고리 + 작은 출렁임)
                float u = 0.5f + Mathf.Sin(t * 0.7f + i * 2.1f) * (0.45f + b.Excite * 0.2f);
                float v = 0.75f + Mathf.Sin(t * 1.4f + i) * 0.25f + Mathf.Sin(t * 6f) * 0.06f;
                var pos = life.ArtPoint(gr.xMin + gr.width * u, gr.yMin + gr.height * v);
                float dx = pos.x - b.Prev.x;
                b.Prev = pos;
                b.Rt.anchorMin = b.Rt.anchorMax = pos;
                b.Rt.sizeDelta = new Vector2(h * 0.3f, h * 0.3f);
                if (Mathf.Abs(dx) > 1e-6f) b.Rt.localScale = new Vector3(dx >= 0f ? 1f : -1f, 1f, 1f);
                var f = frames[FrameIndex(_lifeTime, i * 0.37f, 12f * (1f + b.Excite), frames.Length)];
                if (b.Img.sprite != f) CmtImage.ApplyIcon(b.Img, f);
                b.Rt.SetAsLastSibling();
            }
        }

        private void TickSitGull(VillageLife life, float dt, float h)
        {
            var g = life.SitGull;
            if (g == null) return;
            var rt = g.rectTransform;
            rt.sizeDelta = new Vector2(h * 0.42f, h * 0.42f);
            if (!g.gameObject.activeSelf)
            {
                life.SitGullAway -= dt;
                if (life.SitGullAway > 0f) return;
                g.gameObject.SetActive(true); // 돌아와 앉는다
                AddPuff(layout != null ? layout.fxSparkle : null, null, life.SitGullAt, Vector2.zero, 0.5f, 0.3f, 0.5f, Color.white);
            }
            // 가끔 고개 까딱
            float nod = Mathf.Sin(_lifeTime * 0.9f) > 0.92f ? Mathf.Sin(_lifeTime * 12f) * 6f : 0f;
            rt.localRotation = Quaternion.Euler(0f, 0f, nod);
        }

        private void TickBounce()
        {
            var ended = new List<Image>();
            foreach (var kv in _bounce)
            {
                var img = kv.Key;
                if (img == null) { ended.Add(img); continue; }
                float p = (_lifeTime - kv.Value) / 0.45f;
                if (p >= 1f) { img.rectTransform.localScale = Vector3.one; ended.Add(img); continue; }
                float sy = 1f + Mathf.Sin(p * Mathf.PI * 2f) * 0.07f * (1f - p);
                img.rectTransform.localScale = new Vector3(2f - sy, sy, 1f);
            }
            foreach (var e in ended) _bounce.Remove(e);
        }

        private void Say(Standee st, string line)
        {
            for (int i = _speech.Count - 1; i >= 0; i--)
                if (_speech[i].follow == st) { Kill(_speech[i].rt); _speech.RemoveAt(i); }
            var rt = AdUi.Rect("Speech", EnsureLifeLayer(), st.Rt.anchorMin, st.Rt.anchorMin);
            rt.pivot = new Vector2(0.5f, 0f);
            var halves = BubbleHalves();
            const float bubbleH = 72f; // 꼬리 포함 높이 (그림 192x96 의 비율로 몸통·꼬리가 나뉜다)
            if (halves != null)
            {
                // 말풍선 그림을 꼬리 가운데에서 둘로 나눠, 꼬리에서 먼 쪽만 늘린다 (글이 길어도 꼬리 모양 그대로)
                for (int k = 0; k < 2; k++)
                {
                    var half = AdUi.Rect(k == 0 ? "BubbleL" : "BubbleR", rt, new Vector2(k * 0.5f, 0f), new Vector2(0.5f + k * 0.5f, 1f));
                    var img = CmtImage.CreateSlicedImage(half, halves[k], Color.clear); // 말풍선 (UI/ui_bubble_speech)
                    img.raycastTarget = false;
                    SliceFitHeight.Attach(img);
                }
            }
            else
            {
                var bg = CmtImage.CreateSlicedImage(rt, layout != null ? layout.panelSprite : null, new Color(1f, 0.98f, 0.92f, 0.97f)); // 말풍선 (크림 패널)
                bg.raycastTarget = false;
            }
            var textRt = AdUi.Stretch("Text", rt);
            if (halves != null) { textRt.anchorMin = new Vector2(0f, 0.2f); textRt.anchorMax = new Vector2(1f, 0.98f); } // 꼬리 위 몸통 안
            var t = AdUi.Text(textRt, line, 26, new Color(0.3f, 0.2f, 0.12f));
            t.fontStyle = FontStyles.Bold;
            t.raycastTarget = false;
            rt.sizeDelta = halves != null ? new Vector2(Mathf.Max(Mathf.Min(t.preferredWidth, 360f) + 56f, bubbleH * 2f), bubbleH)
                                          : new Vector2(Mathf.Min(t.preferredWidth, 360f) + 40f, 52f);
            _speech.Add((rt, _lifeTime + 1.8f, st));
        }

        private static Sprite[] _bubbleHalves;
        private static Sprite _bubbleSrc;

        /// <summary>ui_bubble_speech(192x96, 꼬리 가운데 아래)를 꼬리 가운데에서 둘로 자른 9-슬라이스 2장. 왼쪽 장은 왼쪽 끝 36px·꼬리 쪽 20px 을 고정하고 가운데만 늘린다.</summary>
        private static Sprite[] BubbleHalves()
        {
            var src = FxSprite("ui_bubble_speech");
            if (src == null) return null;
            if (_bubbleHalves != null && _bubbleSrc == src && _bubbleHalves[0] != null) return _bubbleHalves;
            Rect r;
            try { r = src.textureRect; } // 아틀라스에 빽빽하게 묶이면 못 자른다 → 크림 패널로
            catch (System.Exception) { return null; }
            float sc = r.width / 192f, hw = r.width * 0.5f;
            var pivot = new Vector2(0.5f, 0.5f);
            _bubbleHalves = new[]
            {
                Sprite.Create(src.texture, new Rect(r.x, r.y, hw, r.height), pivot, src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(36f * sc, 0f, 20f * sc, 0f)),
                Sprite.Create(src.texture, new Rect(r.x + hw, r.y, hw, r.height), pivot, src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(20f * sc, 0f, 36f * sc, 0f)),
            };
            _bubbleHalves[0].name = "ui_bubble_speech_L";
            _bubbleHalves[1].name = "ui_bubble_speech_R";
            _bubbleSrc = src;
            return _bubbleHalves;
        }

        private void TickSpeech(float h)
        {
            for (int i = _speech.Count - 1; i >= 0; i--)
            {
                var (rt, until, st) = _speech[i];
                if (rt == null || st == null || st.Rt == null || _lifeTime >= until)
                {
                    Kill(rt);
                    _speech.RemoveAt(i);
                    continue;
                }
                rt.anchorMin = rt.anchorMax = st.Rt.anchorMin;
                rt.anchoredPosition = st.Rt.anchoredPosition + new Vector2(0f, st.Rt.sizeDelta.y * 0.95f);
                rt.SetAsLastSibling();
            }
        }

        /// <summary>폴짝 높이 (터치 후 0.5초, 주민 키 비율).</summary>
        public static float JumpHeight(float sinceTap) => sinceTap < 0f || sinceTap > 0.5f ? 0f : Mathf.Sin(sinceTap / 0.5f * Mathf.PI) * 0.35f;

        /// <summary>복구 직후 축하: 고친 자리에서 반짝 + 그 마을 주민이 차례로 폴짝 (LobbyQuestLayer 가 부른다).</summary>
        public void PlayRestoreCelebration(string villageId, string taskId)
        {
            RefreshLife();
            var obj = GetVillageObject(villageId, taskId);
            if (obj != null) Burst(new Vector2((obj.anchorMin.x + obj.anchorMax.x) * 0.5f, Mathf.Lerp(obj.anchorMin.y, obj.anchorMax.y, 0.6f)), 8);
            int k = 0;
            foreach (var st in _standees)
                if (st.VillageId == villageId && st.Rt.gameObject.activeSelf) st.JumpStart = _lifeTime + 0.15f * k++;
        }

        /// <summary>테스트·캡처용: 시간을 흘린다 (Update 와 같은 일).</summary>
        public void TickLifeForTest(float seconds, float step = 0.1f)
        {
            RefreshLife();
            for (float t = 0f; t < seconds; t += step) TickLife(step);
        }

        /// <summary>테스트·캡처용: 배가 바로 손님을 데려온다.</summary>
        public void SpawnVisitorsForTest(int n, float walkSeconds)
        {
            RefreshLife();
            for (int i = 0; i < n; i++)
            {
                foreach (var life in _lives)
                    if (life.Spec.BoatSails) SpawnVisitor(life);
                TickLifeForTest(walkSeconds / (i + 1)); // 먼저 내린 손님이 더 멀리 가 있게
            }
        }

        /// <summary>섬 위 오브젝트·주민 터치 (끌기는 지도로 넘긴다: 누르는 동안만 받고 끌면 클릭이 취소된다).</summary>
        private sealed class LifeTap : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
        {
            public LobbyScreenView Owner;
            public System.Action OnTap;

            public static void Attach(GameObject go, LobbyScreenView owner, System.Action onTap)
            {
                var t = go.GetComponent<LifeTap>();
                if (t == null) t = go.AddComponent<LifeTap>();
                t.Owner = owner;
                t.OnTap = onTap;
            }

            public void OnPointerDown(PointerEventData e) => Owner?.StopInertia();

            public void OnPointerClick(PointerEventData e)
            {
                if (e.dragging) return;
                OnTap?.Invoke();
            }
        }

        /// <summary>걷는 중인 주민·방문객 (테스트용): 이름, 발 자리(지도 비율), 보는 쪽(+1 오른쪽), 그림 좌우(-1 이면 뒤집힘), 보이는 그림 이름.</summary>
        public List<(string name, Vector2 foot, bool moving, float face, float scaleX, string sprite)> WalkersForTest()
        {
            var list = new List<(string, Vector2, bool, float, float, string)>();
            foreach (var st in _standees)
                if (st.LifeDriven && st.Rt != null) list.Add((st.Rt.name, st.Rt.anchorMin, st.Moving, st.Face, st.Rt.localScale.x, st.Img != null && st.Img.sprite != null ? st.Img.sprite.name : ""));
            return list;
        }

        /// <summary>지금 떠 있는 연기의 처음 자리 확인용 (테스트): 갓 나온 연기의 지도 자리.</summary>
        public List<Vector2> FreshSmokeForTest()
        {
            var list = new List<Vector2>();
            foreach (var p in _puffs) if (p.FadeIn > 0f) list.Add(p.Pos - p.Vel * p.Age);
            return list;
        }

        /// <summary>터치 (테스트용): 이름으로 찾은 섬 위 오브젝트·주민의 터치 동작을 부른다. 없으면 false.</summary>
        public bool TapLifeForTest(string name)
        {
            foreach (var t in _mapContent.GetComponentsInChildren<LifeTap>(true))
                if (t.name == name) { t.OnTap?.Invoke(); return true; }
            return false;
        }
    }
}
