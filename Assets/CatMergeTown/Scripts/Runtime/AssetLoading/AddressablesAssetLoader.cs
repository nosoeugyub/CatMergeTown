using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using Object = UnityEngine.Object;

namespace CatMergeTown.AssetLoading
{
    /// <summary>
    /// Addressables 로 라벨 단위 불러오기 (T-054).
    /// 1) LoadResourceLocationsAsync(라벨, 형식) 로 주소 목록을 얻고 2) LoadAssetsAsync&lt;T&gt;(위치 목록) 으로 에셋을 불러온다.
    /// 결과의 키 = 위치의 PrimaryKey = Addressables 주소 (= 파일 이름에서 확장자를 뺀 것, T-053 규칙).
    /// </summary>
    public sealed class AddressablesAssetLoader : IAssetLoader
    {
        public IAssetLoadHandle LoadByLabel(string label, Type assetType)
        {
            if (assetType == typeof(Sprite)) return new Handle<Sprite>(label);
            if (assetType == typeof(AudioClip)) return new Handle<AudioClip>(label);
            if (assetType == typeof(Texture2D)) return new Handle<Texture2D>(label);
            return new Handle<Object>(label);
        }

        private sealed class Handle<T> : IAssetLoadHandle where T : Object
        {
            private readonly string _label;
            private AsyncOperationHandle<IList<IResourceLocation>> _locations;
            private AsyncOperationHandle<IList<T>> _assets;
            private IList<IResourceLocation> _locationList;
            private bool _assetsStarted;
            private bool _released;
            private readonly List<KeyValuePair<string, Object>> _results = new List<KeyValuePair<string, Object>>();

            public Handle(string label)
            {
                _label = label;
                try
                {
                    _locations = Addressables.LoadResourceLocationsAsync(label, typeof(T));
                    _locations.Completed += OnLocations;
                }
                catch (Exception e)
                {
                    Error = $"'{label}' 위치 조회 실패: {e.Message}";
                    IsDone = true;
                }
            }

            public bool IsDone { get; private set; }
            public string Error { get; private set; }
            public IReadOnlyList<KeyValuePair<string, Object>> Results => _results;

            public float PercentComplete
            {
                get
                {
                    if (IsDone) return 1f;
                    float loc = _locations.IsValid() ? _locations.PercentComplete : 0f;
                    float assets = _assetsStarted && _assets.IsValid() ? _assets.PercentComplete : 0f;
                    return loc * 0.2f + assets * 0.8f;
                }
            }

            private void OnLocations(AsyncOperationHandle<IList<IResourceLocation>> h)
            {
                if (_assetsStarted || IsDone) return;
                _assetsStarted = true;
                if (h.Status != AsyncOperationStatus.Succeeded)
                {
                    Error = $"'{_label}' 위치 조회 실패: {h.OperationException?.Message}";
                    IsDone = true;
                    return;
                }
                _locationList = h.Result;
                if (_locationList == null || _locationList.Count == 0)
                {
                    IsDone = true; // 라벨에 에셋이 없음 (오류 아님)
                    return;
                }
                _assets = Addressables.LoadAssetsAsync<T>(_locationList, null, true);
                _assets.Completed += OnAssets;
            }

            private void OnAssets(AsyncOperationHandle<IList<T>> h)
            {
                if (IsDone) return;
                if (h.Status == AsyncOperationStatus.Succeeded && h.Result != null)
                {
                    // 결과 순서 = 위치 순서
                    for (int i = 0; i < h.Result.Count && i < _locationList.Count; i++)
                        if (h.Result[i] != null)
                            _results.Add(new KeyValuePair<string, Object>(_locationList[i].PrimaryKey, h.Result[i]));
                }
                else
                {
                    Error = $"'{_label}' 불러오기 실패: {h.OperationException?.Message}";
                }
                IsDone = true;
            }

            public void WaitForCompletion()
            {
                if (IsDone) return;
                if (_locations.IsValid() && !_locations.IsDone) _locations.WaitForCompletion();
                if (!_assetsStarted && _locations.IsValid() && _locations.IsDone) OnLocations(_locations);
                if (_assetsStarted && _assets.IsValid() && !_assets.IsDone) _assets.WaitForCompletion();
                if (!IsDone && _assets.IsValid() && _assets.IsDone) OnAssets(_assets);
                if (!IsDone)
                {
                    Error = Error ?? $"'{_label}' 동기 불러오기를 끝내지 못했다";
                    IsDone = true;
                }
            }

            public void Release()
            {
                if (_released) return;
                _released = true;
                if (_assets.IsValid()) Addressables.Release(_assets);
                if (_locations.IsValid()) Addressables.Release(_locations);
                _results.Clear();
            }
        }
    }
}
