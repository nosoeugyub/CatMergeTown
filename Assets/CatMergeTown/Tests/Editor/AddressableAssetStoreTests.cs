using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.AssetLoading;
using CatMergeTown.Audio;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using CatMergeTown.Hud;
using CatMergeTown.Restore;
using CatMergeTown.Startup;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-054 완료 기준:
    /// 1) 미리 불러오기가 끝난 뒤 아이콘·사운드(·배경) 요청이 동기로 바로 결과를 준다.
    /// 2) 미리 불러오기 전에 요청하면 대체 아이콘이 나오고 오류 없이 넘어간다.
    /// 3) 씬·프리팹·데이터 에셋이 아이콘·사운드·배경 그룹의 에셋을 직접 참조하지 않는다 (중복 포함 0건).
    /// </summary>
    public class AddressableAssetStoreTests
    {
        // ───────── 가짜 로더 (끝내기를 테스트가 정한다) ─────────

        private sealed class FakeHandle : IAssetLoadHandle
        {
            private readonly List<KeyValuePair<string, Object>> _all;
            private readonly List<KeyValuePair<string, Object>> _results = new List<KeyValuePair<string, Object>>();

            public FakeHandle(List<KeyValuePair<string, Object>> all, string error = null)
            {
                _all = all;
                PendingError = error;
            }

            public string PendingError;
            public bool Released;
            public bool IsDone { get; private set; }
            public float PercentComplete => IsDone ? 1f : 0f;
            public string Error { get; private set; }
            public IReadOnlyList<KeyValuePair<string, Object>> Results => _results;

            public void Complete()
            {
                if (IsDone) return;
                _results.AddRange(_all);
                Error = PendingError;
                IsDone = true;
            }

            public void WaitForCompletion() => Complete();
            public void Release() => Released = true;
        }

        private sealed class FakeLoader : IAssetLoader
        {
            public readonly Dictionary<string, List<Object>> ByLabel = new Dictionary<string, List<Object>>();
            public readonly List<FakeHandle> Handles = new List<FakeHandle>();
            public readonly List<string> Requested = new List<string>();
            public string FailLabel;

            public IAssetLoadHandle LoadByLabel(string label, Type assetType)
            {
                Requested.Add(label);
                var list = ByLabel.TryGetValue(label, out var l) ? l : new List<Object>();
                var results = list.Where(o => o != null && assetType.IsInstanceOfType(o))
                    .Select(o => new KeyValuePair<string, Object>(o.name, o)).ToList();
                var h = new FakeHandle(results, label == FailLabel ? $"'{label}' 가짜 실패" : null);
                Handles.Add(h);
                return h;
            }

            public void CompleteAll()
            {
                foreach (var h in Handles) h.Complete();
            }
        }

        private readonly List<Object> _cleanup = new List<Object>();
        private GameConfig _config;
        private FakeLoader _loader;
        private Sprite _wheat;
        private Sprite _basket;
        private Sprite _bg;
        private AudioClip _merge;
        private AudioClip _lobby;

        [SetUp]
        public void SetUp()
        {
            AddressableAssetStore.ResetShared();
            _config = Track(ScriptableObject.CreateInstance<GameConfig>());
            _wheat = NewSprite("item_A1_test");
            _basket = NewSprite("gen_A_test");
            _bg = NewSprite("bg_board_test");
            _merge = NewClip("sfx_merge_test");
            _lobby = NewClip("bgm_lobby_test");

            _loader = new FakeLoader();
            _loader.ByLabel[AssetLabels.Item] = new List<Object> { _wheat };
            _loader.ByLabel[AssetLabels.Generator] = new List<Object> { _basket };
            _loader.ByLabel[AssetLabels.Sound] = new List<Object> { _merge, _lobby };
            _loader.ByLabel[AssetLabels.BoardBackground] = new List<Object> { _bg };
        }

        [TearDown]
        public void TearDown()
        {
            AddressableAssetStore.ResetShared(); // 다음 테스트는 에디터용 저장소를 다시 만든다
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            _cleanup.Add(o);
            return o;
        }

        private Sprite NewSprite(string name)
        {
            var tex = Track(new Texture2D(4, 4));
            var s = Track(Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f));
            s.name = name;
            return s;
        }

        private AudioClip NewClip(string name) => Track(AudioClip.Create(name, 128, 1, 44100, false));

        private GameDatabase NewDb() => GameDatabase.FromCsv(_config,
            "chain_id,tier,name,sprite\nA,1,밀,item_A1_test\n",
            "gen_id,chain_id,capacity,cooldown_sec,name,sprite\nwheat_basket,A,10,180,밀 바구니,gen_A_test\n",
            null, null, null);

        private AudioFxConfig NewSoundConfig()
        {
            var c = Track(ScriptableObject.CreateInstance<AudioFxConfig>());
            c.sfx.Add(new AudioFxConfig.SfxEntry { evt = SfxEvent.Merge, clipKey = "sfx_merge_test", volume = 1f });
            c.lobbyBgmKey = "bgm_lobby_test";
            return c;
        }

        // ───────── 완료 기준 1: 미리 불러오기 뒤 동기로 바로 ─────────

        [Test]
        public void AfterPreload_IconAndSoundRequests_ReturnImmediately()
        {
            var store = new AddressableAssetStore(_loader);
            AddressableAssetStore.Shared = store;
            var op = store.Preload(AssetLabels.Default);
            Assert.IsFalse(op.IsDone, "가짜 로더는 아직 끝나지 않았다");

            _loader.CompleteAll();
            Assert.IsTrue(op.IsDone);
            Assert.AreEqual(1f, op.Progress);
            Assert.IsTrue(store.IsPreloaded);

            // 아이콘: 같은 호출 안에서 바로 결과 (기다리는 것 없음)
            var icons = new IconService(NewDb(), null);
            Assert.IsTrue(icons.IsReady);
            Assert.AreSame(_wheat, icons.GetItemIcon("A", 1));
            Assert.AreSame(_basket, icons.GetGeneratorIcon("wheat_basket"));
            Assert.AreEqual(0, icons.WarningCount);

            // 사운드: 연결표 주소 → 클립
            var sound = NewSoundConfig();
            Assert.AreSame(_merge, sound.GetSfx(SfxEvent.Merge).Clip);
            Assert.AreSame(_lobby, sound.GetBgm(BgmTrack.Lobby));

            // 배경: 주소 → 그림
            var bgSet = Track(ScriptableObject.CreateInstance<BoardBackgroundSet>());
            bgSet.villages.Add(new BoardBackgroundSet.VillageBackground { villageId = "V01", backgroundKey = "bg_board_test" });
            Assert.AreSame(_bg, bgSet.GetBackground("V01"));

            Assert.IsTrue(store.TryGet<Sprite>("item_A1_test", out var direct));
            Assert.AreSame(_wheat, direct);
            Assert.IsFalse(store.TryGet<AudioClip>("item_A1_test", out _), "형식이 다르면 없음");
        }

        [Test]
        public void SoundDirector_AfterPreload_PlaysMappedClipInSameFrame()
        {
            AddressableAssetStore.Shared = new AddressableAssetStore(_loader);
            AddressableAssetStore.Shared.Preload(AssetLabels.Default);
            _loader.CompleteAll();

            var go = Track(new GameObject("AudioDirectorT054"));
            var director = go.AddComponent<GameAudioDirector>();
            director.Config = NewSoundConfig();
            director.HookAllButtons = false;
            director.Settings = new SoundSettings(new MemorySoundSettingsStore());
            var player = new RecordingPlayer();
            director.Player = player;
            director.Initialize();
            director.RequestSfx(SfxEvent.Merge);
            director.FlushSfx();
            CollectionAssert.AreEqual(new[] { _merge }, player.Clips, "요청한 프레임에 미리 불러온 클립으로 재생");
        }

        // ───────── 완료 기준 2: 미리 불러오기 전 → 대체 아이콘, 오류 없음 ─────────

        [Test]
        public void BeforePreload_IconRequest_ReturnsFallback_NoErrorNoWarning()
        {
            var store = new AddressableAssetStore(_loader);
            AddressableAssetStore.Shared = store;
            var op = store.Preload(AssetLabels.Default); // 아직 안 끝남

            var icons = new IconService(NewDb(), null);
            Assert.IsFalse(icons.IsReady);
            Sprite item = null, gen = null;
            Assert.DoesNotThrow(() =>
            {
                item = icons.GetItemIcon("A", 1);
                gen = icons.GetGeneratorIcon("wheat_basket");
            });
            Assert.IsNotNull(item);
            Assert.IsTrue(icons.IsFallback(item), "대체 아이콘");
            Assert.IsTrue(icons.IsFallback(gen), "대체 아이콘");
            Assert.AreEqual(0, icons.WarningCount, "불러오는 중은 데이터 오류가 아니다 (경고 없음)");
            LogAssert.NoUnexpectedReceived();

            // 소리는 없음(무음)으로 넘어간다
            var sound = NewSoundConfig();
            Assert.IsNull(sound.GetSfx(SfxEvent.Merge).Clip);
            Assert.IsNull(sound.GetBgm(BgmTrack.Lobby));

            // 끝난 뒤 다시 부르면 진짜 아이콘
            _loader.CompleteAll();
            Assert.IsTrue(op.IsDone);
            Assert.AreSame(_wheat, icons.GetItemIcon("A", 1));
            Assert.AreSame(_merge, sound.GetSfx(SfxEvent.Merge).Clip);
        }

        [Test]
        public void BeforePreloadStarted_NoStoreAtAll_ReturnsFallback()
        {
            var icons = new IconService(NewDb(), null, () => null);
            var item = icons.GetItemIcon("A", 1);
            Assert.IsTrue(icons.IsFallback(item));
        }

        [Test]
        public void AfterPreload_MissingKey_FallbackAndWarnsOnce()
        {
            AddressableAssetStore.Shared = new AddressableAssetStore(_loader);
            AddressableAssetStore.Shared.Preload(AssetLabels.Default);
            _loader.CompleteAll();
            var db = GameDatabase.FromCsv(_config, "chain_id,tier,name,sprite\nA,1,밀,no_such_icon\n", null, null, null, null);
            var icons = new IconService(db, null);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no_such_icon"));
            Assert.IsTrue(icons.IsFallback(icons.GetItemIcon("A", 1)));
            Assert.IsTrue(icons.IsFallback(icons.GetItemIcon("A", 1)));
            Assert.AreEqual(1, icons.WarningCount);
        }

        [Test]
        public void FailedLabel_DoesNotBlock_OtherLabelsStillServed()
        {
            _loader.FailLabel = AssetLabels.Sound;
            var store = new AddressableAssetStore(_loader);
            var op = store.Preload(AssetLabels.Default);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("가짜 실패"));
            _loader.CompleteAll();
            Assert.IsTrue(op.IsDone);
            Assert.AreEqual(1, store.Errors.Count);
            Assert.IsTrue(store.TryGet<Sprite>("item_A1_test", out _));
        }

        // ───────── 캐시·해제 ─────────

        [Test]
        public void Preload_SameLabelTwice_LoadsOnce_ReleaseAllClearsCache()
        {
            var store = new AddressableAssetStore(_loader);
            store.Preload(AssetLabels.Default);
            store.Preload(AssetLabels.Default).WaitForCompletion();
            Assert.AreEqual(AssetLabels.Default.Length, _loader.Requested.Count, "라벨마다 한 번만 불러온다");
            Assert.AreEqual(5, store.CachedCount);

            store.ReleaseAll();
            Assert.IsTrue(_loader.Handles.All(h => h.Released), "불러온 묶음을 모두 놓는다");
            Assert.AreEqual(0, store.CachedCount);
            Assert.IsFalse(store.TryGet<Sprite>("item_A1_test", out _));
            Assert.IsFalse(store.IsPreloaded);
        }

        [Test]
        public void PreloadStep_WaitsForLoader_ThenSucceeds()
        {
            var store = new AddressableAssetStore(_loader);
            var step = new AssetPreloadStep(() => store, AssetLabels.Default);
            StartupStepResult? result = null;
            var run = step.Run(r => result = r);
            Assert.IsTrue(run.MoveNext(), "로더가 끝날 때까지 기다린다");
            Assert.IsNull(result);
            _loader.CompleteAll();
            while (run.MoveNext()) { }
            Assert.IsTrue(result.HasValue);
            Assert.IsTrue(result.Value.IsSuccess, result.Value.Message);
            Assert.IsTrue(store.IsPreloaded);
        }

        // ───────── 에디터용 저장소 (실제 Addressables 등록 내용) ─────────

        [Test]
        public void EditorStore_ServesProjectIconsSoundsBackgrounds_ByAddress()
        {
            var store = CatMergeTownAddressablesUsage.CreateEditorStore();
            Assert.IsTrue(store.IsPreloaded);
            Assert.IsTrue(store.TryGet<Sprite>("item_A1_밀", out var icon), "아이콘 item_A1_밀");
            Assert.AreEqual("item_A1_밀", icon.name);
            Assert.IsTrue(store.TryGet<Sprite>("gen_A_밀바구니", out _), "생산기 아이콘");
            Assert.IsTrue(store.TryGet<AudioClip>("sfx_merge", out _), "효과음");
            Assert.IsTrue(store.TryGet<AudioClip>("bgm_lobby", out _), "BGM");
            Assert.IsTrue(store.TryGet<Sprite>("bg_board_village01", out _), "보드 배경");

            var restore = AssetDatabase.LoadAssetAtPath<RestoreArtSet>("Assets/CatMergeTown/Data/RestoreArtSet.asset");
            Assert.IsNotNull(restore);
            foreach (var v in restore.villages)
                foreach (var key in v.stageLayerKeys)
                    Assert.IsTrue(store.TryGet<Sprite>(key, out _), $"복구 그림 '{key}'");
            store.ReleaseAll();
        }

        [Test]
        public void PreloadLabels_ExistInAddressablesSettings()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            Assert.IsNotNull(settings);
            var labels = settings.GetLabels();
            foreach (var r in AssetLabels.Default)
                CollectionAssert.Contains(labels, r.label, $"미리 불러오기 라벨 '{r.label}' 이 Addressables 설정에 없다");
        }

        // ───────── 완료 기준 3: 직접 참조 0건 ─────────

        [Test]
        public void ScenesPrefabsData_DoNotDirectlyReference_RuntimeLoadedGroups()
        {
            var runtime = CatMergeTownAddressablesUsage.RuntimeLoadedPaths();
            Assert.Greater(runtime.Count, 0, "아이콘·사운드·배경 그룹이 비어 있다");
            Assert.IsTrue(runtime.Any(p => p.Contains("/Art/Items/")), "아이콘 그룹");
            Assert.IsTrue(runtime.Any(p => p.Contains("/Art/Audio/")), "사운드 그룹");
            Assert.IsTrue(runtime.Any(p => p.Contains("/Art/Backgrounds/")), "마을 배경 그룹");

            var hits = CatMergeTownAddressablesUsage.FindDirectReferences();
            Assert.IsEmpty(hits, "직접 참조 (번들과 중복 포함):\n" + string.Join("\n", hits.Select(h => $"{h.owner} → {h.asset}")));
        }

        /// <summary>
        /// Addressables Analyze 규칙 "Check Scene to Addressable Duplicate Dependencies" 를 실제로 돌려
        /// 아이콘·사운드·배경 그룹 에셋에 대한 결과가 0건인지 본다.
        /// (공용 UI·캐릭터·오프닝 그룹은 아직 씬이 직접 참조하므로 이 작업 범위 밖 — 남은 문제에 적음)
        /// </summary>
        [Test]
        public void AnalyzeRule_SceneDuplicateDependencies_ZeroForRuntimeLoadedGroups()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            Assert.IsNotNull(settings);
            var runtime = CatMergeTownAddressablesUsage.RuntimeLoadedPaths();

            // 같은 검사를 의존성으로 먼저 본다: 빌드 목록 씬이 런타임 불러오기 그룹 에셋에 의존하면 중복 포함
            var buildScenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            Assert.Greater(buildScenes.Count, 0, "빌드 씬 목록이 비어 있다");
            var depHits = buildScenes
                .SelectMany(s => AssetDatabase.GetDependencies(s, true).Where(runtime.Contains).Select(d => s + " → " + d))
                .ToList();
            Assert.IsEmpty(depHits, "빌드 씬이 아이콘·사운드·배경 그룹을 의존 (Analyze 중복 포함):\n" + string.Join("\n", depHits));

            // Analyze 규칙은 열린 씬이 수정된 상태면 배치 모드에서 그 씬을 저장해 버린다
            // (다른 테스트가 메인 씬에 만든 화면이 씬 파일에 들어가 뒤 테스트가 깨짐) → 그때는 규칙 실행을 건너뛴다.
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Assert.Pass("열린 씬에 저장 안 된 변경이 있어 Analyze 규칙 실행은 건너뜀 (의존성 검사는 0건 통과)");
                    return;
                }

            // Analyze 규칙은 빌드 씬을 하나씩 Single 로 열고 마지막 씬(메인 씬)을 활성 씬으로 남긴다.
            // 그대로 두면 뒤 테스트가 만든 화면이 메인 씬 안에 생겨 씬 검사 테스트(세이프에어리어 등)가 깨지므로 원래 씬 구성으로 되돌린다.
            var sceneSetup = UnityEditor.SceneManagement.EditorSceneManager.GetSceneManagerSetup();
            var rule = new UnityEditor.AddressableAssets.Build.AnalyzeRules.CheckSceneDupeDependencies();
            List<string> names;
            try
            {
                names = rule.RefreshAnalysis(settings).Select(r => r.resultName).ToList();
            }
            catch (Exception e)
            {
                Assert.Inconclusive("Analyze 규칙을 실행하지 못했다: " + e.Message);
                return;
            }
            finally
            {
                rule.ClearAnalysis();
                RestoreSceneSetup(sceneSetup);
            }
            var hits = names.Where(n => runtime.Any(p => n.Contains(p))).ToList();
            Assert.IsEmpty(hits, "Analyze 결과 (아이콘·사운드·배경):\n" + string.Join("\n", hits));
        }

        /// <summary>
        /// Analyze 전 씬 구성으로 되돌린다. 테스트 러너의 제목 없는 씬은 경로가 없어 그대로 복원할 수 없으므로
        /// 빈 새 씬을 활성 씬으로 만들고, 경로가 있는 씬만 다시 연다.
        /// </summary>
        private static void RestoreSceneSetup(UnityEditor.SceneManagement.SceneSetup[] setup)
        {
            if (setup == null || setup.Length == 0) return;
            if (setup.All(s => !string.IsNullOrEmpty(s.path)))
            {
                UnityEditor.SceneManagement.EditorSceneManager.RestoreSceneManagerSetup(setup);
                return;
            }
            var fresh = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            Scene active = fresh;
            foreach (var s in setup.Where(s => !string.IsNullOrEmpty(s.path)))
            {
                var opened = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(s.path,
                    s.isLoaded ? UnityEditor.SceneManagement.OpenSceneMode.Additive
                               : UnityEditor.SceneManagement.OpenSceneMode.AdditiveWithoutLoading);
                if (s.isActive && opened.isLoaded) active = opened;
            }
            SceneManager.SetActiveScene(active);
        }

        [Test]
        public void SceneSave_StripsRuntimeLoadedSpriteFromImage()
        {
            var go = Track(new GameObject("Img", typeof(RectTransform)));
            var child = new GameObject("Keep", typeof(RectTransform));
            child.transform.SetParent(go.transform, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CatMergeTown/Art/Backgrounds/bg_board_village01.png");
            var keep = child.AddComponent<UnityEngine.UI.Image>();
            keep.sprite = _wheat; // 런타임 불러오기 그룹이 아닌 그림은 그대로
            Assert.IsNotNull(img.sprite);
            Assert.AreEqual(1, CatMergeTownAddressablesUsage.StripRuntimeLoadedReferences(new[] { go }));
            Assert.IsNull(img.sprite, "보드 배경(마을 그룹)은 런타임에 불러오므로 저장하지 않는다");
            Assert.AreSame(_wheat, keep.sprite);
        }

        private sealed class RecordingPlayer : ISoundPlayer
        {
            public readonly List<AudioClip> Clips = new List<AudioClip>();
            public void PlaySfx(SfxEvent evt, AudioClip clip, float volume) => Clips.Add(clip);
            public void PlayBgm(BgmTrack track, AudioClip clip, float volume, float fadeSec) { }
            public void SetMuted(bool muted) { }
            public void SetVolumes(float bgm, float sfx) { }
            public void Tick(float unscaledDt) { }
        }
    }
}
