using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.AssetLoading
{
    /// <summary>
    /// 라벨 단위로 에셋을 불러오는 쪽 (T-054). 실제 게임은 <see cref="AddressablesAssetLoader"/>,
    /// EditMode 테스트·에디터(플레이 전)는 가짜/에디터 로더를 넣는다.
    /// </summary>
    public interface IAssetLoader
    {
        /// <summary>label 이 붙은 에셋 전부를 assetType 으로 불러오기 시작한다.</summary>
        IAssetLoadHandle LoadByLabel(string label, Type assetType);
    }

    /// <summary>불러오기 1건 (라벨 1개). 끝나면 Results 에 (주소, 에셋) 이 들어 있다.</summary>
    public interface IAssetLoadHandle
    {
        bool IsDone { get; }

        /// <summary>0~1.</summary>
        float PercentComplete { get; }

        /// <summary>실패 사유 (성공이면 null). 실패해도 IsDone 은 true 가 된다.</summary>
        string Error { get; }

        /// <summary>(주소, 에셋). IsDone 전에는 비어 있다.</summary>
        IReadOnlyList<KeyValuePair<string, Object>> Results { get; }

        /// <summary>끝날 때까지 기다린다 (메인 씬을 바로 연 경우의 동기 미리 불러오기용).</summary>
        void WaitForCompletion();

        /// <summary>불러온 에셋을 놓는다.</summary>
        void Release();
    }

    /// <summary>미리 불러올 묶음 1개 = Addressables 라벨 + 불러올 형식.</summary>
    [Serializable]
    public struct AssetPreloadRequest
    {
        public string label;
        public string typeName;

        public AssetPreloadRequest(string label, Type type)
        {
            this.label = label;
            typeName = type != null ? type.Name : null;
        }

        /// <summary>typeName → 형식 (Sprite·AudioClip·Texture2D, 그 밖은 Object).</summary>
        public Type AssetType
        {
            get
            {
                switch (typeName)
                {
                    case nameof(Sprite): return typeof(Sprite);
                    case nameof(AudioClip): return typeof(AudioClip);
                    case nameof(Texture2D): return typeof(Texture2D);
                    default: return typeof(Object);
                }
            }
        }

        public override string ToString() => $"{label}:{typeName}";
    }

    /// <summary>
    /// 미리 불러올 라벨 목록 (T-054). 라벨은 Addressables 그룹 구성(T-053, CatMergeTownAddressablesSetup.Rules)과 같은 이름이다.
    /// 아이콘(아이템·생산기)·사운드(BGM·SFX)·마을 배경(보드 배경·복구 장면)만 Addressables 로 불러온다.
    /// </summary>
    public static class AssetLabels
    {
        public const string Item = "item";
        public const string Generator = "generator";
        public const string Sound = "sound";
        public const string BoardBackground = "board_bg";
        public const string Restore = "restore";
        public const string Badge = "badge"; // 12-11 보드 칸 배지 (자물쇠·망치·퍼즐) + 다이아 아이콘·HUD 막대
        public const string Fx = "fx"; // 12-11 마을 활기 (갈매기·물고기·연기·먼지·물빛, Art/Effects)

        public static readonly AssetPreloadRequest[] Default =
        {
            new AssetPreloadRequest(Item, typeof(Sprite)),
            new AssetPreloadRequest(Generator, typeof(Sprite)),
            new AssetPreloadRequest(Sound, typeof(AudioClip)),
            new AssetPreloadRequest(BoardBackground, typeof(Sprite)),
            new AssetPreloadRequest(Restore, typeof(Sprite)),
            new AssetPreloadRequest(Badge, typeof(Sprite)),
            new AssetPreloadRequest(Fx, typeof(Sprite)),
        };
    }
}
