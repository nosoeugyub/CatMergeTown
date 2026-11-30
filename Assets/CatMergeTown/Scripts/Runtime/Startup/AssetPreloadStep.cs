using System;
using System.Collections;
using System.Collections.Generic;
using CatMergeTown.AssetLoading;
using UnityEngine;

namespace CatMergeTown.Startup
{
    /// <summary>
    /// 시작 검증 마지막 단계 (T-054): 아이콘·사운드·배경을 Addressables 로 미리 불러온다.
    /// 끝나면 화면 코드가 <see cref="AddressableAssetStore.TryGet{T}"/> 로 바로 에셋을 얻는다.
    /// 일부 라벨을 못 불러와도 시작은 막지 않는다 (그 에셋은 대체 아이콘·무음으로 넘어간다) → 항상 성공, 사유는 메시지와 경고 로그로 남긴다.
    /// </summary>
    public sealed class AssetPreloadStep : IStartupStep
    {
        private readonly Func<AddressableAssetStore> _store;
        private readonly IReadOnlyList<AssetPreloadRequest> _requests;
        private readonly float _weight;

        public AssetPreloadStep(Func<AddressableAssetStore> store, IReadOnlyList<AssetPreloadRequest> requests, float weight = 1f)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _requests = requests ?? AssetLabels.Default;
            _weight = weight;
        }

        /// <summary>기본: 공용 저장소(플레이 중이면 Addressables 로 새로 만든다)에 기본 라벨 목록.</summary>
        public AssetPreloadStep() : this(DefaultStore, AssetLabels.Default) { }

        public string Name => "에셋 미리 불러오기";
        public float Weight => _weight;

        /// <summary>플레이 중: 공용 저장소가 없으면 Addressables 저장소를 만들어 공용으로 둔다 (동기 불러오기를 하지 않게 먼저 넣는다).</summary>
        public static AddressableAssetStore DefaultStore()
        {
            if (Application.isPlaying && AddressableAssetStore.SharedIfExists == null)
                AddressableAssetStore.Shared = new AddressableAssetStore(new AddressablesAssetLoader());
            return AddressableAssetStore.Shared;
        }

        public IEnumerator Run(Action<StartupStepResult> complete)
        {
            AddressableAssetStore store;
            AssetPreloadOperation op;
            try
            {
                store = _store();
                if (store == null)
                {
                    complete(StartupStepResult.Success("에셋 저장소가 없어 건너뜀"));
                    yield break;
                }
                op = store.Preload(_requests);
            }
            catch (Exception e)
            {
                complete(StartupStepResult.Success($"미리 불러오기 시작 실패, 대체 에셋으로 진행: {e.Message}"));
                yield break;
            }

            while (!op.IsDone) yield return null;

            string msg = $"에셋 {store.CachedCount}개 미리 불러옴";
            if (store.Errors.Count > 0) msg += $" (실패 {store.Errors.Count}건: {string.Join(" / ", store.Errors)})";
            complete(StartupStepResult.Success(msg));
        }
    }
}
