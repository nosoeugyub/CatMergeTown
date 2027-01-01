using System.Globalization;
using UnityEngine;

namespace CatMergeTown.Energy
{
    /// <summary>
    /// 에너지 저장 값 (메커닉 §5 저장 값: 에너지·회복 타이머 기준 시각).
    /// - energy: 현재 보유 에너지 (보상으로 상한을 넘을 수 있다)
    /// - regenProgressSec: 다음 1개 회복까지 쌓인 진행(초). 상한 이상이면 이 값이 그대로 보존된다(일시정지).
    /// - lastUpdateGameSeconds: 위 두 값을 마지막으로 확정한 게임 시각 (GameTime.Now, Unix 초) = 회복 타이머 기준 시각.
    /// </summary>
    public struct EnergyState
    {
        public int energy;
        public bool firstVillageRescueClaimed;
        public double regenProgressSec;
        public double lastUpdateGameSeconds;
    }

    public interface IEnergyStateStore
    {
        bool TryLoad(out EnergyState state);
        void Save(EnergyState state);
        void Clear();
    }

    /// <summary>기기 저장 (첫 테스트는 기기 저장만 쓴다).</summary>
    public sealed class PlayerPrefsEnergyStateStore : IEnergyStateStore
    {
        private const string KeyEnergy = "CatMergeTown.Energy.Value";
        private const string KeyFirstVillageRescue = "CatMergeTown.Energy.FirstVillageRescue.v1";
        private const string KeyProgress = "CatMergeTown.Energy.RegenProgress";
        private const string KeyLastUpdate = "CatMergeTown.Energy.LastUpdate";

        public bool TryLoad(out EnergyState state)
        {
            state = default;
            if (!PlayerPrefs.HasKey(KeyEnergy) || !PlayerPrefs.HasKey(KeyProgress) || !PlayerPrefs.HasKey(KeyLastUpdate))
                return false;

            var inv = CultureInfo.InvariantCulture;
            state.energy = PlayerPrefs.GetInt(KeyEnergy);
            state.firstVillageRescueClaimed = PlayerPrefs.GetInt(KeyFirstVillageRescue, 0) != 0;
            if (!double.TryParse(PlayerPrefs.GetString(KeyProgress), NumberStyles.Float, inv, out state.regenProgressSec)) return false;
            if (!double.TryParse(PlayerPrefs.GetString(KeyLastUpdate), NumberStyles.Float, inv, out state.lastUpdateGameSeconds)) return false;
            return true;
        }

        public void Save(EnergyState state)
        {
            var inv = CultureInfo.InvariantCulture;
            PlayerPrefs.SetInt(KeyEnergy, state.energy);
            PlayerPrefs.SetInt(KeyFirstVillageRescue, state.firstVillageRescueClaimed ? 1 : 0);
            PlayerPrefs.SetString(KeyProgress, state.regenProgressSec.ToString("R", inv));
            PlayerPrefs.SetString(KeyLastUpdate, state.lastUpdateGameSeconds.ToString("R", inv));
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(KeyEnergy);
            PlayerPrefs.DeleteKey(KeyFirstVillageRescue);
            PlayerPrefs.DeleteKey(KeyProgress);
            PlayerPrefs.DeleteKey(KeyLastUpdate);
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트·임시용).</summary>
    public sealed class MemoryEnergyStateStore : IEnergyStateStore
    {
        private bool _has;
        private EnergyState _state;

        public bool TryLoad(out EnergyState state)
        {
            state = _state;
            return _has;
        }

        public void Save(EnergyState state)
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
