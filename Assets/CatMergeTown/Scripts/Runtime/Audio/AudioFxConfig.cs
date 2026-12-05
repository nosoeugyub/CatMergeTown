using System;
using System.Collections.Generic;
using CatMergeTown.AssetLoading;
using UnityEngine;

namespace CatMergeTown.Audio
{
    /// <summary>효과음을 내는 이벤트 (콘텐츠 §4 SFX: 머지, 생산, 납품, 복구 단계, 증강 선택, 버튼).</summary>
    public enum SfxEvent
    {
        Button = 0,
        Merge = 1,
        Produce = 2,
        Deliver = 3,
        RestoreStage = 4,
        AugmentSelect = 5,
    }

    /// <summary>배경음 (콘텐츠 §4 BGM: 로비, 마을 공용). None = 지금 곡 유지.</summary>
    public enum BgmTrack
    {
        None = 0,
        Lobby = 1,
        Village = 2,
    }

    /// <summary>화면 이펙트를 내는 이벤트 (메커닉 §5 연출, ART-13 이펙트).</summary>
    public enum FxEvent
    {
        /// <summary>머지 성공 — 결과 칸에 머지 팝.</summary>
        MergePop = 0,

        /// <summary>생산 — 아이템이 나온 칸.</summary>
        Produce = 1,

        /// <summary>납품 — 주민 반응 (대사 창 위).</summary>
        Deliver = 2,

        /// <summary>복구 단계 전환 — 대표 장소 위.</summary>
        RestoreStage = 3,

        /// <summary>잠긴 칸이 열림 — 먼지 (12-05, villages.csv unlock_fx = dust).</summary>
        CellUnlockDust = 4,

        /// <summary>잠긴 칸이 열림 — 낙엽 (unlock_fx = leaves).</summary>
        CellUnlockLeaves = 5,
    }

    /// <summary>
    /// 연출 이펙트·사운드 설정 (T-026). 이벤트별 효과음·BGM 2곡·이펙트 그림과 길이·크기를 여기서 읽는다.
    /// 에셋: Assets/CatMergeTown/Data/AudioFxConfig.asset (메뉴 CatMergeTown/Setup/Add Audio And Fx To Main Scene 이 만든다).
    /// </summary>
    [CreateAssetMenu(menuName = "CatMergeTown/Audio Fx Config", fileName = "AudioFxConfig")]
    public class AudioFxConfig : ScriptableObject
    {
        [Serializable]
        public class SfxEntry
        {
            public SfxEvent evt;

            [Tooltip("효과음 Addressables 주소 (= Art/Audio 파일 이름에서 확장자를 뺀 것, 예: sfx_merge). 클립을 직접 참조하지 않는다 (T-054)")]
            public string clipKey;

            [Range(0f, 1f)] public float volume = 1f;

            /// <summary>미리 불러온 클립 (에셋 저장소). 미리 불러오기 전이거나 없으면 null → 소리 없이 넘어간다.</summary>
            public AudioClip Clip => AddressableAssetStore.Find<AudioClip>(clipKey);
        }

        [Serializable]
        public class FxEntry
        {
            public FxEvent evt;

            [Tooltip("겹쳐 그릴 그림 (여러 장이면 한 자리에 함께 재생)")]
            public List<Sprite> sprites = new List<Sprite>();

            public Color tint = Color.white;

            [Tooltip("재생 길이 (초, 실제 시간)")]
            [Min(0f)] public float durationSec = 0.4f;

            [Tooltip("크기 = 기준 크기(보드 칸 한 변 또는 대상 영역 짧은 변) × 이 값")]
            [Min(0f)] public float sizeScale = 1f;

            [Tooltip("시작·끝 배율")]
            public float startScale = 0.6f;
            public float endScale = 1.3f;

            [Tooltip("재생 동안 회전 (도)")]
            public float spinDeg;

            [Tooltip("대상 영역 가운데 기준 위치 (기준 크기 비율, 보드 이펙트에는 쓰지 않음)")]
            public Vector2 offset;
        }

        [Header("효과음 (SFX)")]
        public List<SfxEntry> sfx = new List<SfxEntry>();

        [Tooltip("같은 프레임에 다른 효과음(납품·증강 선택 등)이 나면 버튼 효과음은 생략한다 (탭 1회 = 효과음 1회)")]
        public bool buttonSfxYieldsToEventSfx = true;

        [Tooltip("새로 생긴 버튼에 효과음을 붙이려고 화면을 다시 훑는 간격 (초)")]
        [Min(0.05f)] public float buttonScanIntervalSec = 0.5f;

        [Header("배경음 (BGM) — Addressables 주소 (예: bgm_lobby)")]
        public string lobbyBgmKey;
        public string villageBgmKey;
        [Range(0f, 1f)] public float bgmVolume = 0.6f;

        [Tooltip("곡을 바꿀 때 줄였다 키우는 시간 (초, 0 = 바로 교체)")]
        [Min(0f)] public float bgmFadeSec = 0.5f;

        [Header("이펙트")]
        public List<FxEntry> fx = new List<FxEntry>();

        public SfxEntry GetSfx(SfxEvent evt)
        {
            foreach (var e in sfx)
                if (e != null && e.evt == evt)
                    return e;
            return null;
        }

        public FxEntry GetFx(FxEvent evt)
        {
            foreach (var e in fx)
                if (e != null && e.evt == evt)
                    return e;
            return null;
        }

        /// <summary>곡의 Addressables 주소 (None 이면 null).</summary>
        public string GetBgmKey(BgmTrack track)
        {
            switch (track)
            {
                case BgmTrack.Lobby: return lobbyBgmKey;
                case BgmTrack.Village: return villageBgmKey;
                default: return null;
            }
        }

        /// <summary>미리 불러온 곡 (에셋 저장소). 미리 불러오기 전이거나 없으면 null.</summary>
        public AudioClip GetBgm(BgmTrack track) => AddressableAssetStore.Find<AudioClip>(GetBgmKey(track));

        public AudioClip LobbyBgm => GetBgm(BgmTrack.Lobby);
        public AudioClip VillageBgm => GetBgm(BgmTrack.Village);

        /// <summary>효과음·BGM 주소 전부 (빈 칸 제외).</summary>
        public IEnumerable<string> AllSoundKeys()
        {
            foreach (var e in sfx)
                if (e != null && !string.IsNullOrEmpty(e.clipKey)) yield return e.clipKey;
            if (!string.IsNullOrEmpty(lobbyBgmKey)) yield return lobbyBgmKey;
            if (!string.IsNullOrEmpty(villageBgmKey)) yield return villageBgmKey;
        }
    }
}
