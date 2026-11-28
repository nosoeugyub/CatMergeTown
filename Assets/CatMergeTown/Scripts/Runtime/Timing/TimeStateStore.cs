using System.Globalization;
using UnityEngine;

namespace CatMergeTown.Timing
{
    /// <summary>
    /// 개발·QA 빌드에서 게임 시계 기준점과 배율을 기기에 남긴다.
    /// (배율이 바뀔 때만 기준점이 바뀌므로 그때만 저장한다. 앱이 꺼진 동안에도 같은 배율로 흐른다.)
    /// </summary>
    public struct TimeState
    {
        public double anchorRealSeconds;
        public double anchorGameSeconds;
        public float scale;
    }

    public interface ITimeStateStore
    {
        bool TryLoad(out TimeState state);
        void Save(TimeState state);
        void Clear();
    }

    public sealed class PlayerPrefsTimeStateStore : ITimeStateStore
    {
        private const string KeyAnchorReal = "CatMergeTown.Time.AnchorReal";
        private const string KeyAnchorGame = "CatMergeTown.Time.AnchorGame";
        private const string KeyScale = "CatMergeTown.Time.Scale";

        public bool TryLoad(out TimeState state)
        {
            state = default;
            if (!PlayerPrefs.HasKey(KeyAnchorReal) || !PlayerPrefs.HasKey(KeyAnchorGame) || !PlayerPrefs.HasKey(KeyScale))
                return false;

            var inv = CultureInfo.InvariantCulture;
            if (!double.TryParse(PlayerPrefs.GetString(KeyAnchorReal), NumberStyles.Float, inv, out state.anchorRealSeconds)) return false;
            if (!double.TryParse(PlayerPrefs.GetString(KeyAnchorGame), NumberStyles.Float, inv, out state.anchorGameSeconds)) return false;
            state.scale = PlayerPrefs.GetFloat(KeyScale);
            return true;
        }

        public void Save(TimeState state)
        {
            var inv = CultureInfo.InvariantCulture;
            PlayerPrefs.SetString(KeyAnchorReal, state.anchorRealSeconds.ToString("R", inv));
            PlayerPrefs.SetString(KeyAnchorGame, state.anchorGameSeconds.ToString("R", inv));
            PlayerPrefs.SetFloat(KeyScale, state.scale);
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(KeyAnchorReal);
            PlayerPrefs.DeleteKey(KeyAnchorGame);
            PlayerPrefs.DeleteKey(KeyScale);
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트·임시용).</summary>
    public sealed class MemoryTimeStateStore : ITimeStateStore
    {
        private bool _has;
        private TimeState _state;

        public bool TryLoad(out TimeState state)
        {
            state = _state;
            return _has;
        }

        public void Save(TimeState state)
        {
            _state = state;
            _has = true;
        }

        public void Clear()
        {
            _has = false;
            _state = default;
        }
    }
}
