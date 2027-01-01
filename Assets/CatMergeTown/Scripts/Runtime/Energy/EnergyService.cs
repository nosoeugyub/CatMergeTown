using System;
using CatMergeTown.Data;
using CatMergeTown.Timing;

namespace CatMergeTown.Energy
{
    /// <summary>
    /// 메커닉 M4 에너지.
    /// - 자연 회복: energy_regen_sec 마다 1, 상한 energy_max 까지.
    /// - 상한 이상: 자연 회복 일시정지. 쌓인 진행(남은 시간)은 보존하고, 상한 미만이 되면 이어서 센다.
    ///   (자연 회복으로 상한에 막 닿은 순간에는 새 주기가 0 에서 시작된 상태로 멈춘다.)
    /// - 보상 지급: 상한을 넘어 보유 가능, 깎지 않는다.
    /// - 앱 종료 중: 게임 시계(GameTime.Now, 기기 시계 기준)로 계산하므로 꺼져 있던 시간도 반영된다.
    /// 수치는 GameConfig 에서 매번 읽는다 (값을 복사해 두지 않는다).
    /// </summary>
    public sealed class EnergyService
    {
        private readonly GameConfig _config;
        private readonly Func<double> _now;
        private readonly IEnergyStateStore _store;

        private EnergyState _state;

        /// <summary>에너지 값이 바뀌면 새 값을 알린다 (소비·지급·자연 회복).</summary>
        public event Action<int> Changed;

        /// <param name="config">M4 수치 (energy_max, energy_regen_sec, energy_start_first)</param>
        /// <param name="now">게임 시각(Unix 초). 보통 () => GameTime.Now</param>
        /// <param name="store">저장소. 저장 값이 없으면 첫 마을 시작 상태(energy_start_first)로 만든다.</param>
        public EnergyService(GameConfig config, Func<double> now, IEnergyStateStore store)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            _now = now ?? throw new ArgumentNullException(nameof(now));
            _store = store ?? throw new ArgumentNullException(nameof(store));

            if (_store.TryLoad(out var saved))
            {
                _state = saved;
                if (_state.energy < 0) _state.energy = 0;
                if (_state.regenProgressSec < 0d) _state.regenProgressSec = 0d;
            }
            else
            {
                ResetForFirstVillage();
            }
        }

        /// <summary>게임 시계(GameTime)와 기기 저장소를 쓰는 기본 서비스.</summary>
        public static EnergyService CreateDefault(GameConfig config)
        {
            return new EnergyService(config, () => GameTime.Now, new PlayerPrefsEnergyStateStore());
        }

        // One-time V01 starter gift; no ad, purchase or cooldown dependency.
        public int FirstVillageRescueEnergy => Math.Max(0, _config.firstVillageRescueEnergy);
        public bool TryGrantFirstVillageRescue(string villageId)
        {
            if (villageId != "V01" || FirstVillageRescueEnergy <= 0) return false;
            Refresh();
            if (_state.energy != 0 || _state.firstVillageRescueClaimed) return false;
            _state.firstVillageRescueClaimed = true;
            _state.energy = FirstVillageRescueEnergy;
            Persist(); // Claim + balance in the same persisted state, before exposing the reward.
            Changed?.Invoke(_state.energy);
            return true;
        }

        public int Max => _config.energyMax;
        public double RegenIntervalSec => _config.energyRegenSec;

        /// <summary>현재 에너지 (조회 시 경과 시간만큼 회복을 반영한다).</summary>
        public int Current
        {
            get
            {
                Refresh();
                return _state.energy;
            }
        }

        /// <summary>에너지가 상한 이상이라 자연 회복이 멈춰 있는가.</summary>
        public bool IsRegenPaused
        {
            get
            {
                Refresh();
                return _state.energy >= Max;
            }
        }

        /// <summary>
        /// 다음 1개 회복까지 남은 시간(게임 초). 일시정지 중이면 보존된 남은 시간을 돌려준다
        /// (HUD 는 IsRegenPaused 일 때 표시하지 않으면 된다).
        /// </summary>
        public double SecondsUntilNextRegen
        {
            get
            {
                Refresh();
                return Math.Max(0d, RegenIntervalSec - _state.regenProgressSec);
            }
        }

        /// <summary>저장할 현재 상태 (경과 반영 후).</summary>
        public EnergyState Snapshot
        {
            get
            {
                Refresh();
                return _state;
            }
        }

        /// <summary>첫 마을 시작: 에너지를 energy_start_first 로 두고 회복 타이머를 처음부터 시작한다.</summary>
        public void ResetForFirstVillage()
        {
            _state = new EnergyState
            {
                energy = Math.Max(0, _config.energyStartFirst),
                regenProgressSec = 0d,
                lastUpdateGameSeconds = _now(),
            };
            Persist();
            Changed?.Invoke(_state.energy);
        }

        /// <summary>
        /// 에너지 소비. 보유량이 모자라거나 amount 가 1 미만이면 false, 값은 바뀌지 않는다.
        /// 상한 이상에서 상한 미만으로 내려가면 보존된 남은 시간부터 회복을 이어서 센다.
        /// </summary>
        public bool TrySpend(int amount = 1)
        {
            if (amount <= 0) return false;
            Refresh();
            if (_state.energy < amount) return false;

            _state.energy -= amount;
            Persist();
            Changed?.Invoke(_state.energy);
            return true;
        }

        /// <summary>보상 지급 (주문·스테이지·광고). 상한을 넘어도 깎지 않는다. amount 가 1 미만이면 무시.</summary>
        public void Grant(int amount)
        {
            if (amount <= 0) return;
            Refresh();
            _state.energy += amount;
            Persist();
            Changed?.Invoke(_state.energy);
        }

        /// <summary>마지막 확정 시각부터 지금까지의 자연 회복을 반영한다.</summary>
        public void Refresh()
        {
            double now = _now();
            double dt = now - _state.lastUpdateGameSeconds;
            _state.lastUpdateGameSeconds = Math.Max(now, _state.lastUpdateGameSeconds); // 시계가 뒤로 가도 되돌리지 않음
            if (dt <= 0d) return;

            int max = Max;
            if (_state.energy >= max) return; // 일시정지: 진행 보존

            double interval = Math.Max(1d, RegenIntervalSec);
            double progress = _state.regenProgressSec + dt;
            long gained = (long)Math.Floor(progress / interval);
            if (gained <= 0)
            {
                _state.regenProgressSec = progress;
                return;
            }

            int need = max - _state.energy;
            if (gained >= need)
            {
                _state.energy = max;
                _state.regenProgressSec = 0d; // 상한에 닿은 순간 새 주기 0 에서 멈춤
            }
            else
            {
                _state.energy += (int)gained;
                _state.regenProgressSec = progress - gained * interval;
            }

            Persist();
            Changed?.Invoke(_state.energy);
        }

        private void Persist()
        {
            _store.Save(_state);
        }
    }
}
