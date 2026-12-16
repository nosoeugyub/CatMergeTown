using System;
using System.Collections.Generic;
using CatMergeTown.Data;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Save;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 타이틀·로비 화면 (T-021) 을 메인 씬에 넣고, 화면 배치 에셋(LobbyLayout)을 만든다.
    /// 메뉴: CatMergeTown/Setup/Add Title And Lobby To Main Scene
    /// - 캔버스 바로 아래 전체 화면 오브젝트 2개: Lobby(LobbyScreenView), Title(TitleScreenView). 화면은 플레이 시 코드가 만든다.
    /// - LobbyLayout: Art/Lobby 지도·핀(T-037), 나비 스탠딩(T-034), 버튼(T-038) 을 연결하고 마을 핀 위치를 넣는다.
    /// 에디터를 열 때 한 번 자동으로 확인한다 (기기 저장 셋업 다음).
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownLobbySceneSetup
    {
        public const string LobbyObjectName = "Lobby";
        public const string TitleObjectName = "Title";
        public const string LayoutPath = CatMergeTownDataAssets.DataFolder + "/LobbyLayout.asset";

        private const string AutoSessionKey = "CatMergeTown.LobbySceneChecked";
        private const string ArtRoot = "Assets/CatMergeTown/Art/";

        // 로비 지도 = 강으로 나뉜 5지역·20마을 섬 (12-02 5차: Tools/Blender/island_iso.py → Art/Lobby/lobby_world.jpg 8192, 끌어서 둘러본다).
        // 섬 전체를 V01 아이소 마을과 같은 카메라·밀도·화풍으로 렌더한다. 마을 핀·주민 자리·V02 그림 자리는 렌더가 함께 쓴 lobby_world.json 을 따른다.
        // 예전 지도: island_b.py/island_crayon.py (V01·V02 자리를 비우고 디오라마를 얹던 방식), 그 전 손그림 Lobby/lobby_map.
        private const string MapArt = "Lobby/lobby_world";
        private const string MapInfoPath = ArtRoot + "Lobby/lobby_world.json";
        private static readonly (string id, Vector2 pos)[] DefaultPins =
        {
            ("V01", new Vector2(0.5715f, 0.3049f)), // island_b.py 8192 렌더 lobby_pins.txt 와 같게 (빌드 전 다시 연결해도 안 밀리게)
            ("V02", new Vector2(0.4506f, 0.3031f)),
        };

        // 12-02 3차: V01 은 가십하버식 아이소메트릭 마을 (Tools/Blender/village01_iso.py) — 배경 1장 + 복구 오브젝트(파손/복구). V02 도 같은 방식 (12-03, village02_iso.py, 둘 다 island_iso.py 가 렌더).
        // layout.json 이 오브젝트 자리·퀘스트 말풍선 자리·주민 생활 지점을 함께 준다. 없으면 예전 디오라마로 돌아간다.
        private static readonly (string id, string folder, Vector2 center, float width)[] IsoVillages =
        {
            ("V01", "Restore/V01_iso", new Vector2(0.5715f, 0.3049f), 0.12f),
            ("V02", "Restore/V02_iso", new Vector2(0.4506f, 0.3031f), 0.12f),
            ("V03", "Restore/V03_iso", new Vector2(0.75597f, 0.21598f), 0.24975f), // 12-13 (village03_iso.py → join_village_map.py)
            ("V04", "Restore/V04_iso", new Vector2(0.46492f, 0.25568f), 0.28241f), // 12-13 (village04_iso.py → join_village_map.py)
            ("V05", "Restore/V05_iso", new Vector2(0.15706f, 0.40452f), 0.29874f), // 12-13 (village05_iso.py → join_village_map.py)
            ("V06", "Restore/V06_iso", new Vector2(0.42745f, 0.4205f), 0.26512f), // 12-13 (village06_iso.py → join_village_map.py)
            ("V07", "Restore/V07_iso", new Vector2(0.64838f, 0.40717f), 0.21901f), // 12-13 (village07_iso.py → join_village_map.py)
            ("V08", "Restore/V08_iso", new Vector2(0.8184f, 0.40421f), 0.14793f), // 12-14 (village08_iso.py → join_village_map.py)
            ("V09", "Restore/V09_iso", new Vector2(0.18251f, 0.54246f), 0.18635f), // 12-14 (village09_iso.py → join_village_map.py)
            ("V10", "Restore/V10_iso", new Vector2(0.38807f, 0.54644f), 0.2094f), // 12-14 (village10_iso.py → join_village_map.py)
        };

        [Serializable] private sealed class IsoLayout { public int[] size; public float[] mapCenter; public float mapWidth; public float charWidthFrac; public IsoObject[] objects; public IsoResident[] residents; }
        [Serializable] private sealed class MapInfo { public IsoResident[] pinList; public IsoResident[] spotList; }

        private static MapInfo LoadMapInfo()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(MapInfoPath);
            return json == null ? null : JsonUtility.FromJson<MapInfo>(json.text);
        }
        [Serializable] private sealed class IsoObject { public string id; public float[] rect; public float[] quest; }
        [Serializable] private sealed class IsoResident { public string id; public float x; public float y; }

        /// <summary>
        /// 섬 위 캐릭터 키(standeeHeight, 지도 너비 비율)를 마을 그림에 맞춘다: 캐릭터 ≈ 문 높이 (가십하버·트래블타운 비율, 건물 ≈ 캐릭터 2.5~3배).
        /// 마을 그림 너비는 이웃 마을 핀 간격(0.05~0.12) 때문에 키울 수 없어서, 캐릭터 쪽을 맞추고 지도 배율로 화면 크기를 보탠다.
        /// </summary>
        public static float IsoStandeeHeight(float villageWidth, float charWidthFrac, float fallback) =>
            charWidthFrac > 0f ? Mathf.Clamp(villageWidth * charWidthFrac * StandeePadding, 0.004f, 0.05f) : fallback;

        /// <summary>캐릭터 그림 위아래 투명 여백만큼 키를 보탠다 (보이는 몸 ≈ 문 높이가 되게, 12-02 빌드 화면 확인).</summary>
        public const float StandeePadding = 1.3f;

        /// <summary>섬 위 캐릭터 키가 화면 너비에서 차지할 비율 (12-02 빌드 화면에서 맞춘 크기: 540 화면에 약 68px).</summary>
        public const float StandeeScreenFrac = 0.126f;

        /// <summary>지도 배율 = 캐릭터가 화면에서 StandeeScreenFrac 크기로 보이게 (지도 = 화면 너비 × 배율).</summary>
        public static float IsoMapZoomFor(float standeeHeight) => Mathf.Clamp(StandeeScreenFrac / Mathf.Max(standeeHeight, 1e-4f), 4f, 20f);

        /// <summary>아이소 마을 그림을 연결한다. 그림·layout.json 이 없으면 false (디오라마를 쓴다).</summary>
        private static bool ApplyIsoVillage(LobbyLayout layout, string villageId, string folder, Vector2 center, float width, bool relink)
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(ArtRoot + folder + "/layout.json");
            var bg = Load(folder + "/bg");
            if (json == null || bg == null) return false;
            var va = layout.GetVillageArt(villageId);
            // layout.json 이 그림과 한 묶음(렌더 결과)이라 매번 그대로 다시 적용한다 (그림만 바뀌고 자리가 옛값으로 남지 않게)
            var data = JsonUtility.FromJson<IsoLayout>(json.text);
            if (data == null || data.size == null || data.size.Length < 2 || data.objects == null) return false;

            // 섬 전체 지도(island_iso.py)에서 잘라낸 그림이면 자리·크기도 layout.json 이 준다 (지도와 정확히 겹치게)
            if (data.mapCenter != null && data.mapCenter.Length >= 2 && data.mapWidth > 0f)
            {
                center = new Vector2(data.mapCenter[0], data.mapCenter[1]);
                width = data.mapWidth;
                var pin = layout.GetPin(villageId);
                if (pin != null) pin.mapPosition = center;
            }
            if (va == null) layout.villageArts.Add(va = new LobbyLayout.VillageArt { villageId = villageId });
            va.stages.Clear();
            va.stages.Add(bg);
            va.mapPosition = center;
            va.width = width;
            layout.standeeHeight = IsoStandeeHeight(width, data.charWidthFrac, layout.standeeHeight);
            layout.mapZoom = IsoMapZoomFor(layout.standeeHeight);
            va.aspect = data.size[1] / (float)data.size[0];
            if (va.objects == null) va.objects = new List<LobbyLayout.VillageObjectArt>();
            va.objects.Clear();
            var home = layout.GetHome(villageId);
            foreach (var o in data.objects)
            {
                if (o == null || string.IsNullOrEmpty(o.id) || o.rect == null || o.rect.Length < 4) continue;
                va.objects.Add(new LobbyLayout.VillageObjectArt
                {
                    taskId = o.id,
                    broken = Load(folder + "/" + o.id + "_0"),
                    repaired = Load(folder + "/" + o.id + "_1"),
                    rect = Rect.MinMaxRect(o.rect[0], o.rect[1], o.rect[2], o.rect[3]),
                });
                if (home?.tasks == null || o.quest == null || o.quest.Length < 2) continue;
                foreach (var t in home.tasks)
                    if (t != null && t.taskId == o.id) t.mapPosition = va.ArtToMap(new Vector2(o.quest[0], o.quest[1]));
            }
            // 주민은 자기 건물 문 앞에 가만히 선다 (id = npcId, GUIDE = 섬 위 나비)
            if (data.residents != null)
            {
                foreach (var sp in data.residents)
                {
                    if (sp == null || string.IsNullOrEmpty(sp.id)) continue;
                    var pos = va.ArtToMap(new Vector2(sp.x, sp.y));
                    if (sp.id == "GUIDE") { layout.guideMapPosition = pos; continue; }
                    if (layout.residents == null) continue;
                    foreach (var r in layout.residents)
                        if (r != null && r.npcId == sp.id && r.villageId == villageId) r.mapPosition = pos;
                }
            }
            // 12-13: 서 있는 자리는 그림 픽셀로 확인한 산책길의 첫 점이 이긴다 (렌더가 준 자리는 건물·우물에 겹치는 곳이 있었다)
            var way = VillageWalkways.Get(villageId);
            if (way != null)
                foreach (var kv in way.Residents)
                {
                    var pos = va.ArtToMap(kv.Value[0]);
                    if (kv.Key == VillageWalkways.GuideId) { layout.guideMapPosition = pos; continue; }
                    if (layout.residents == null) continue;
                    foreach (var r in layout.residents)
                        if (r != null && r.npcId == kv.Key && r.villageId == villageId) r.mapPosition = pos;
                }
            return true;
        }

        // 기기 저장 셋업(delayCall 5번) 다음에 실행한다.
        static CatMergeTownLobbySceneSetup()
        {
            EditorApplication.delayCall += () =>
                EditorApplication.delayCall += () =>
                    EditorApplication.delayCall += () =>
                        EditorApplication.delayCall += () =>
                            EditorApplication.delayCall += () =>
                                EditorApplication.delayCall += () =>
                                {
                                    if (SessionState.GetBool(AutoSessionKey, false)) return;
                                    SessionState.SetBool(AutoSessionKey, true);
                                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null) return;
                                    EnsureInMainScene();
                                };
        }

        public static void EnsureInMainScene()
        {
            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (wasOpen && scene.isDirty) return;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);

            bool has = false;
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponentInChildren<LobbyScreenView>(true) != null) has = true;

            if (!has && AddToScene(scene, EnsureLayout(false)) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 타이틀·로비 화면을 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Title And Lobby To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var lobby = AddToScene(scene, EnsureLayout(true));
            if (lobby == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = lobby.gameObject;
            Debug.Log($"[CatMergeTown] 타이틀·로비 화면 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>LobbyLayout 에셋을 만들거나 연다. relink 이거나 비어 있으면 그림·핀 위치를 다시 채운다.</summary>
        public static LobbyLayout EnsureLayout(bool relink)
        {
            var layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(LayoutPath);
            if (layout == null)
            {
                layout = ScriptableObject.CreateInstance<LobbyLayout>();
                AssetDatabase.CreateAsset(layout, LayoutPath);
                relink = true;
            }

            if (relink || layout.mapSprite == null) layout.mapSprite = Load(MapArt);
            if (relink || layout.pinOpen == null) layout.pinOpen = Load("Lobby/pin_now");
            if (relink || layout.pinCompleted == null) layout.pinCompleted = Load("Lobby/pin_done");
            if (relink || layout.pinLocked == null) layout.pinLocked = Load("Lobby/pin_lock");
            if (relink || layout.guideSprite == null) layout.guideSprite = Load("Characters/N09_나비_기본");
            if (relink || layout.buttonSprite == null) layout.buttonSprite = Load("UI/ui_btn_primary");
            if (relink || layout.fxPoof == null) layout.fxPoof = Load("Effects/fx_poof");
            if (relink || layout.fxSparkle == null) layout.fxSparkle = Load("Effects/fx_sparkle");
            if (relink || layout.fxStar == null) layout.fxStar = Load("Effects/fx_star");

            var map = LoadMapInfo();
            if (map?.pinList != null && map.pinList.Length > 0)
            {
                // 렌더 결과(lobby_world.json)와 지도 그림은 한 묶음 → 매번 그대로 적용
                foreach (var p in map.pinList)
                {
                    if (p == null || string.IsNullOrEmpty(p.id)) continue;
                    var pin = layout.GetPin(p.id);
                    var pos = new Vector2(p.x, p.y);
                    if (pin == null) layout.pins.Add(new LobbyLayout.VillagePin { villageId = p.id, mapPosition = pos });
                    else pin.mapPosition = pos;
                }
            }
            else
            {
                foreach (var (id, pos) in DefaultPins)
                {
                    var pin = layout.GetPin(id);
                    if (pin == null) layout.pins.Add(new LobbyLayout.VillagePin { villageId = id, mapPosition = pos });
                    else if (relink) pin.mapPosition = pos;
                }
            }
            // V02 등 지도 위 주민 자리 (자기 집 문 앞)
            if (map?.spotList != null && layout.residents != null)
                foreach (var sp in map.spotList)
                    foreach (var r in layout.residents)
                        if (sp != null && r != null && r.npcId == sp.id) r.mapPosition = new Vector2(sp.x, sp.y);

            // 12-02: 주민은 돌아다니지 않고 자기 건물 앞에 가만히 서는 게 기본
            if (layout.residents != null)
                foreach (var r in layout.residents)
                    if (r != null) r.wander = 0f;

            // 12-03: 원화를 움직인 동작 프레임 (Tools/Art/animate_2d.py → Art/Characters/Anim/Nxx/anim_Nxx_00.png …)
            layout.residentFootFrac = AnimFootFrac;
            if (layout.residents != null)
                foreach (var r in layout.residents)
                    if (r != null) r.frames = LoadFrames(r.npcId);
            layout.guideFrames = LoadFrames(GuideNpcId);
            ApplyHomeTable(layout);

            foreach (var (id, folder, center, width) in IsoVillages)
                ApplyIsoVillage(layout, id, folder, center, width, relink);

            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssets();
            return layout;
        }

        /// <summary>캔버스 아래에 Lobby·Title 오브젝트를 만들고 참조를 맞춘다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static LobbyScreenView AddToScene(Scene scene, LobbyLayout layout)
        {
            BoardScreenController screen = null;
            GameSaveBootstrap boot = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (screen == null) screen = go.GetComponentInChildren<BoardScreenController>(true);
                if (boot == null) boot = go.GetComponentInChildren<GameSaveBootstrap>(true);
            }
            if (boot == null) boot = CatMergeTownSaveSetup.AddToScene(scene);
            if (boot == null || boot.Screen == null)
            {
                Debug.LogError("[CatMergeTown] 보드 화면·기기 저장(GameSave)이 없어 로비를 넣지 못했다");
                return null;
            }
            if (screen == null) screen = boot.Screen;

            var safeRoot = screen.transform;
            var canvas = safeRoot.parent != null ? safeRoot.parent : safeRoot;
            var source = CatMergeTownDataAssets.EnsureAssets();

            var lobbyRt = FindOrCreate(canvas, LobbyObjectName);
            var lobby = lobbyRt.GetComponent<LobbyScreenView>();
            if (lobby == null) lobby = lobbyRt.gameObject.AddComponent<LobbyScreenView>();
            lobby.Boot = boot;
            lobby.Screen = screen;
            lobby.Layout = layout;
            lobby.Config = source != null ? source.config : null;
            EditorUtility.SetDirty(lobby);

            var titleRt = FindOrCreate(canvas, TitleObjectName);
            var title = titleRt.GetComponent<TitleScreenView>();
            if (title == null) title = titleRt.gameObject.AddComponent<TitleScreenView>();
            title.Layout = layout;
            // T-066: 시작 버튼은 만들지 않는다 (화면 아무 곳 터치). 예전에 저장된 버튼이 있으면 지운다.
            CatMergeTownSceneAssembler.RemoveStartButtons(titleRt);
            EditorUtility.SetDirty(title);

            // 그리는 순서는 각 화면의 Canvas sortingOrder 가 정한다 (로비 50 < 타이틀 100). 계층에서도 맨 뒤에 둔다.
            lobbyRt.SetAsLastSibling();
            titleRt.SetAsLastSibling();

            // 로비 화면이 LobbyRequested 를 받으므로 "로비 없이 다음 마을 바로 시작" 임시 동작은 끈다.
            boot.StartNextVillageWithoutLobby = false;
            EditorUtility.SetDirty(boot);
            return lobby;
        }

        private static RectTransform FindOrCreate(Transform parent, string name)
        {
            var existing = parent.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        public const string HomesCsvPath = "Assets/CatMergeTown/Data/Tables/homes.csv";

        /// <summary>
        /// 12-04: 섬 홈 과제의 비용·선행 과제·역할을 homes.csv 에서 옮긴다 (스페셜 = role chest, 해금 건물 = role unlock).
        /// 12-03 의 SpecialTasks 상수를 대신한다. 표에 없는 과제는 그대로 둔다.
        /// </summary>
        public static HomeTable LoadHomeTable()
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>(HomesCsvPath);
            return HomeTable.FromCsv(null, text != null ? text.text : null);
        }

        public static void ApplyHomeTable(LobbyLayout layout) => ApplyHomeTable(layout, LoadHomeTable());

        /// <summary>homes.csv(비용·스페셜·해금·선행)를 LobbyLayout.asset 에 다시 넣는다. 배치: -executeMethod CatMergeTown.Editor.CatMergeTownLobbySceneSetup.ApplyHomeTableToAsset</summary>
        [MenuItem("CatMergeTown/Data/Apply homes.csv to LobbyLayout")]
        public static void ApplyHomeTableToAsset()
        {
            var layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(LayoutPath);
            if (layout == null) { Debug.LogError("[CMT] LobbyLayout 없음: " + LayoutPath); return; }
            ApplyHomeTable(layout);
            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssets();
            Debug.Log("[CMT] homes.csv → LobbyLayout.asset 적용");
        }

        public static void ApplyHomeTable(LobbyLayout layout, HomeTable table)
        {
            if (layout?.homes == null || table == null) return;
            foreach (var home in layout.homes)
            {
                if (home?.tasks == null) continue;
                foreach (var t in home.tasks)
                {
                    var row = t != null ? table.Get(home.villageId, t.taskId) : null;
                    if (row == null) continue;
                    t.cost = row.Cost;
                    t.special = row.Role == HomeTaskRole.Chest;
                    t.unlockNext = row.Role == HomeTaskRole.Unlock;
                    t.requires = new List<string>(row.Requires);
                }
            }
        }

        public const string GuideNpcId = "N09";
        /// <summary>512 정사각 원화(발끝 y=487)를 0.85:1 스탠딩 칸에 비율 유지로 넣었을 때 칸 아래에서 발끝까지 비율.</summary>
        public const float AnimFootFrac = 0.075f + 0.85f * (512f - 487f) / 512f;
        public const string AnimFolder = ArtRoot + "Characters/Anim";

        /// <summary>주민 동작 프레임 (Art/Characters/Anim/&lt;id&gt;/anim_&lt;id&gt;_NN.png, 번호 순). 없으면 빈 목록 → 스탠딩 한 장.</summary>
        public static List<Sprite> LoadFrames(string npcId)
        {
            var list = new List<Sprite>();
            string folder = AnimFolder + "/" + npcId;
            if (string.IsNullOrEmpty(npcId) || !AssetDatabase.IsValidFolder(folder)) return list;
            var paths = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (System.IO.Path.GetFileName(p).StartsWith("anim_" + npcId + "_")) paths.Add(p);
            }
            paths.Sort(StringComparer.Ordinal);
            // 반복 프레임은 순서와 재생 길이를 보존하고 같은 스프라이트를 공유한다.
            var frames = new Dictionary<string, Sprite>();
            using (var hash = System.Security.Cryptography.SHA256.Create())
            foreach (var p in paths)
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (s == null) continue;
                string digest = Convert.ToBase64String(hash.ComputeHash(System.IO.File.ReadAllBytes(p)));
                if (frames.TryGetValue(digest, out var first) && first.rect == s.rect &&
                    first.pivot == s.pivot && first.pixelsPerUnit == s.pixelsPerUnit)
                    list.Add(first);
                else
                {
                    frames[digest] = s;
                    list.Add(s);
                }
            }
            return list;
        }

        /// <summary>
        /// 그림 불러오기 (.png, 없으면 .jpg). 섬 지도(lobby_world)는 8192 라 .jpg 다.
        /// .png 만 찾으면 빌드 전 씬 조립(EnsureLayout(true))이 지도 참조를 비워 폰에서 지도가 안 보인다.
        /// </summary>
        public static Sprite Load(string relativeNoExt)
        {
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relativeNoExt + ext);
                if (s != null) return s;
            }
            Debug.LogError($"[CatMergeTown] 로비 그림 없음: {ArtRoot}{relativeNoExt}(.png/.jpg)");
            return null;
        }
    }
}
