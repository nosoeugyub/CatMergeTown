using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Generators
{
    /// <summary>"새 기능" 안내를 띄운 기록. 마을을 옮겨도 남는다.</summary>
    [Serializable]
    public sealed class FeatureNoticeState
    {
        /// <summary>"새 기능" 안내를 이미 띄운 마을 (12-10 3-2 기능 해금 표). 마을마다 한 번만.</summary>
        public List<string> featureNoticeVillages = new List<string>();

        public FeatureNoticeState Clone() => new FeatureNoticeState
        {
            featureNoticeVillages = new List<string>(featureNoticeVillages ?? new List<string>()),
        };
    }

    public interface IFeatureNoticeStore
    {
        bool TryLoad(out FeatureNoticeState state);
        void Save(FeatureNoticeState state);
        void Clear();
    }

    /// <summary>기기 저장 (마을 진행과 같은 방식, JSON 1개 키).</summary>
    public sealed class PlayerPrefsFeatureNoticeStore : IFeatureNoticeStore
    {
        /// <summary>예전 저장(생산기 이사 목록과 한 키)을 그대로 이어 읽으려고 키 이름은 바꾸지 않는다.</summary>
        public const string Key = "CatMergeTown.GeneratorHousing";

        public bool TryLoad(out FeatureNoticeState state)
        {
            state = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            try
            {
                state = JsonUtility.FromJson<FeatureNoticeState>(PlayerPrefs.GetString(Key));
                return state != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public void Save(FeatureNoticeState state)
        {
            if (state == null) return;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트·에디터용).</summary>
    public sealed class MemoryFeatureNoticeStore : IFeatureNoticeStore
    {
        private FeatureNoticeState _saved;

        public bool TryLoad(out FeatureNoticeState state)
        {
            state = _saved?.Clone();
            return state != null;
        }

        public void Save(FeatureNoticeState state)
        {
            if (state != null) _saved = state.Clone();
        }

        public void Clear() => _saved = null;
    }
}
