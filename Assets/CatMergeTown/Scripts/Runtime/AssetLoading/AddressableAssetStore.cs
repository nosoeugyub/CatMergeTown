using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.AssetLoading
{
    /// <summary>
    /// Addressables 에셋 저장소 (T-054): 미리 불러오기 · 캐시 · 해제.
    /// - 로딩 씬(시작 검증 단계 <see cref="CatMergeTown.Startup.AssetPreloadStep"/>)이 아이콘·사운드·배경 라벨을 미리 불러온다.
    /// - 미리 불러오기가 끝난 뒤 화면 코드는 <see cref="TryGet{T}"/> 로 바로(동기) 에셋을 얻는다.
    /// - 끝나기 전에 요청하면 없음(false)을 돌려준다 → 아이콘은 대체 아이콘, 소리는 무음으로 넘어간다 (오류 아님).
    /// 씬·프리팹·데이터 에셋은 Addressables 그룹의 에셋을 직접 참조하지 않고 주소(문자열)만 들고 있다.
    /// </summary>
    public sealed class AddressableAssetStore
    {
        public const string LogPrefix = "[CatMergeTown 에셋]";

        // ───────── 공용 저장소 ─────────

        private static AddressableAssetStore s_shared;

        /// <summary>
        /// 에디터에서 플레이하지 않을 때 쓸 저장소를 만드는 함수 (에디터 코드가 넣는다: AssetDatabase 로 바로 불러오는 저장소).
        /// 비어 있으면 플레이 전에는 공용 저장소가 없다(null).
        /// </summary>
        public static Func<AddressableAssetStore> EditorFactory;

        /// <summary>
        /// 게임 전체가 쓰는 저장소. 로딩 씬이 먼저 만들어 미리 불러오기를 시작한다.
        /// 로딩 씬 없이 메인 씬을 바로 연 경우(에디터) 처음 부를 때 Addressables 로 만들고 동기로 미리 불러온다.
        /// 테스트는 직접 넣고(set) 끝나면 null 로 되돌린다.
        /// </summary>
        public static AddressableAssetStore Shared
        {
            get
            {
                if (s_shared != null) return s_shared;
                if (Application.isPlaying)
                {
                    s_shared = new AddressableAssetStore(new AddressablesAssetLoader());
                    Debug.Log($"{LogPrefix} 로딩 씬을 거치지 않아 동기로 미리 불러온다");
                    s_shared.Preload(AssetLabels.Default).WaitForCompletion();
                }
                else if (EditorFactory != null)
                {
                    s_shared = EditorFactory();
                }
                return s_shared;
            }
            set => s_shared = value;
        }

        /// <summary>공용 저장소가 이미 있으면 그것 (새로 만들지 않는다).</summary>
        public static AddressableAssetStore SharedIfExists => s_shared;

        /// <summary>공용 저장소를 놓고 비운다 (플레이 끝·테스트 정리).</summary>
        public static void ResetShared()
        {
            s_shared?.ReleaseAll();
            s_shared = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            // 도메인 리로드를 끈 에디터에서 지난 플레이(또는 에디터용) 저장소가 남지 않게
            s_shared = null;
        }

        /// <summary>공용 저장소에서 찾는다 (없거나 아직이면 null).</summary>
        public static T Find<T>(string key) where T : Object
        {
            if (string.IsNullOrEmpty(key)) return null;
            var store = Shared;
            return store != null && store.TryGet<T>(key, out var asset) ? asset : null;
        }

        // ───────── 인스턴스 ─────────

        private readonly IAssetLoader _loader;
        private readonly Dictionary<Type, Dictionary<string, Object>> _cache = new Dictionary<Type, Dictionary<string, Object>>();
        private readonly Dictionary<string, IAssetLoadHandle> _handles = new Dictionary<string, IAssetLoadHandle>(StringComparer.Ordinal);
        private readonly HashSet<string> _harvested = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _errors = new List<string>();

        public AddressableAssetStore(IAssetLoader loader)
        {
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
        }

        /// <summary>모든 미리 불러오기가 끝났는가 (하나도 시작하지 않았으면 false).</summary>
        public bool IsPreloaded
        {
            get
            {
                Poll();
                return _handles.Count > 0 && _harvested.Count == _handles.Count;
            }
        }

        /// <summary>캐시에 든 에셋 수.</summary>
        public int CachedCount
        {
            get
            {
                Poll();
                int n = 0;
                foreach (var d in _cache.Values) n += d.Count;
                return n;
            }
        }

        public IReadOnlyList<string> Errors => _errors;

        /// <summary>라벨 묶음을 미리 불러오기 시작한다. 이미 불러온(또는 불러오는 중) 라벨은 다시 부르지 않는다.</summary>
        public AssetPreloadOperation Preload(IEnumerable<AssetPreloadRequest> requests)
        {
            var mine = new List<string>();
            if (requests != null)
            {
                foreach (var r in requests)
                {
                    if (string.IsNullOrEmpty(r.label)) continue;
                    string id = r.ToString();
                    if (!_handles.ContainsKey(id))
                    {
                        IAssetLoadHandle h;
                        try
                        {
                            h = _loader.LoadByLabel(r.label, r.AssetType);
                        }
                        catch (Exception e)
                        {
                            h = new FailedHandle($"'{r.label}' 불러오기 시작 실패: {e.Message}");
                        }
                        _handles.Add(id, h);
                    }
                    mine.Add(id);
                }
            }
            return new AssetPreloadOperation(this, mine);
        }

        /// <summary>캐시에서 바로 찾는다 (동기). 미리 불러오기 전이거나 없는 주소면 false.</summary>
        public bool TryGet<T>(string key, out T asset) where T : Object
        {
            asset = null;
            if (string.IsNullOrEmpty(key)) return false;
            Poll();
            if (_cache.TryGetValue(typeof(T), out var byKey) && byKey.TryGetValue(key, out var o) && o is T exact)
            {
                asset = exact;
                return true;
            }
            // 다른 형식으로 불러온 같은 주소 (예: Object 로 불러온 것)
            foreach (var d in _cache.Values)
                if (d.TryGetValue(key, out var any) && any is T t)
                {
                    asset = t;
                    return true;
                }
            return false;
        }

        /// <summary>모두 놓고 캐시를 비운다.</summary>
        public void ReleaseAll()
        {
            foreach (var h in _handles.Values)
            {
                try { h.Release(); }
                catch (Exception e) { Debug.LogWarning($"{LogPrefix} 해제 실패: {e.Message}"); }
            }
            _handles.Clear();
            _harvested.Clear();
            _cache.Clear();
        }

        internal bool IsDone(IEnumerable<string> ids, out float progress)
        {
            Poll();
            int count = 0, done = 0;
            float sum = 0f;
            foreach (var id in ids)
            {
                count++;
                if (!_handles.TryGetValue(id, out var h) || _harvested.Contains(id)) { done++; sum += 1f; continue; }
                sum += Mathf.Clamp01(h.PercentComplete);
            }
            progress = count == 0 ? 1f : sum / count;
            return done == count;
        }

        internal void Wait(IEnumerable<string> ids)
        {
            foreach (var id in ids)
                if (_handles.TryGetValue(id, out var h) && !h.IsDone)
                {
                    try { h.WaitForCompletion(); }
                    catch (Exception e) { _errors.Add($"{id}: {e.Message}"); }
                }
            Poll();
        }

        /// <summary>끝난 불러오기 결과를 캐시에 옮긴다.</summary>
        private void Poll()
        {
            if (_harvested.Count == _handles.Count) return;
            foreach (var kv in _handles)
            {
                if (_harvested.Contains(kv.Key) || !kv.Value.IsDone) continue;
                _harvested.Add(kv.Key);
                var h = kv.Value;
                if (!string.IsNullOrEmpty(h.Error))
                {
                    _errors.Add(h.Error);
                    Debug.LogWarning($"{LogPrefix} {h.Error}");
                }
                if (h.Results == null) continue;
                foreach (var r in h.Results)
                {
                    if (r.Value == null || string.IsNullOrEmpty(r.Key)) continue;
                    var type = r.Value.GetType();
                    if (!_cache.TryGetValue(type, out var byKey))
                        _cache.Add(type, byKey = new Dictionary<string, Object>(StringComparer.Ordinal));
                    if (!byKey.ContainsKey(r.Key)) byKey.Add(r.Key, r.Value);
                }
            }
        }

        private sealed class FailedHandle : IAssetLoadHandle
        {
            public FailedHandle(string error) { Error = error; }
            public bool IsDone => true;
            public float PercentComplete => 1f;
            public string Error { get; }
            public IReadOnlyList<KeyValuePair<string, Object>> Results => Array.Empty<KeyValuePair<string, Object>>();
            public void WaitForCompletion() { }
            public void Release() { }
        }
    }

    /// <summary>미리 불러오기 1번의 진행 상황.</summary>
    public sealed class AssetPreloadOperation
    {
        private readonly AddressableAssetStore _store;
        private readonly List<string> _ids;

        internal AssetPreloadOperation(AddressableAssetStore store, List<string> ids)
        {
            _store = store;
            _ids = ids;
        }

        public bool IsDone => _store.IsDone(_ids, out _);

        public float Progress
        {
            get
            {
                _store.IsDone(_ids, out float p);
                return p;
            }
        }

        /// <summary>끝날 때까지 기다린다 (동기).</summary>
        public AssetPreloadOperation WaitForCompletion()
        {
            _store.Wait(_ids);
            return this;
        }

        /// <summary>코루틴용: 끝날 때까지 한 프레임씩 기다린다.</summary>
        public IEnumerator Run(Action<float> progress = null)
        {
            while (!IsDone)
            {
                progress?.Invoke(Progress);
                yield return null;
            }
            progress?.Invoke(1f);
        }
    }
}
