using System;
using CatMergeTown.Ads;
using CatMergeTown.Economy;
using CatMergeTown.Energy;

namespace CatMergeTown.Villages
{
    /// <summary>
    /// 마을 완료 보상 화면의 값과 보상 2배 광고 흐름 (T-022, 메커닉 M6·M8, 볼륨 §2 UI "마을 완료").
    /// - 스테이지 보상(골드·에너지)은 M6 처리 순서 1 에서 이미 지급됐다 (VillageCompletionResult). 이 화면은 그 값을 보여 준다.
    /// - 보상 2배 광고를 끝까지 보면 스테이지 보상 × (adStageRewardMultiplier - 1) 을 더 준다 → 합계 배수배.
    /// - 중간에 닫거나 실패하면 보상·남은 횟수 변화 없음 (AdRewardService).
    /// - 추가 지급은 마을 1개당 1회 (VillageProgressService 에 기록·저장 → 다시 켜도 다시 받지 못한다).
    /// </summary>
    public sealed class VillageCompleteRewardModel
    {
        private readonly VillageProgressService _progress;
        private readonly AdRewardService _rewards;
        private readonly GoldWallet _gold;
        private readonly EnergyService _energy;

        public VillageCompletionResult Result { get; }

        /// <summary>보상 2배 처리가 끝났다 (결과 포함). 화면 갱신용.</summary>
        public event Action<AdWatchOutcome> DoubleRewardFinished;

        public VillageCompleteRewardModel(VillageCompletionResult result, VillageProgressService progress,
            AdRewardService rewards, GoldWallet gold, EnergyService energy)
        {
            Result = result;
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _rewards = rewards;
            _gold = gold;
            _energy = energy;
        }

        public string VillageId => Result.VillageId;

        /// <summary>처음 받은 스테이지 보상 (stage_gold_up 반영 값).</summary>
        public int BaseGold => Math.Max(0, Result.StageGoldGranted);

        public int BaseEnergy => Math.Max(0, Result.StageEnergyGranted);

        /// <summary>보상 2배 광고를 보면 더 받는 양 (받았든 아니든 같은 값).</summary>
        public int ExtraGold => _rewards != null ? _rewards.GetDoubleRewardExtra(BaseGold) : BaseGold;

        public int ExtraEnergy => _rewards != null ? _rewards.GetDoubleRewardExtra(BaseEnergy) : BaseEnergy;

        public bool IsDoubleClaimed => _progress.IsDoubleRewardClaimed(VillageId);

        /// <summary>지금까지 받은 스테이지 보상 합계.</summary>
        public int TotalGold => BaseGold + (IsDoubleClaimed ? ExtraGold : 0);

        public int TotalEnergy => BaseEnergy + (IsDoubleClaimed ? ExtraEnergy : 0);

        public int Multiplier => _rewards != null ? _rewards.StageRewardMultiplier : 2;

        /// <summary>보상 2배 광고 오늘 남은 횟수.</summary>
        public int RemainingAds => _rewards != null ? _rewards.GetRemaining(AdType.DoubleReward) : 0;

        public int DailyLimit => _rewards != null ? _rewards.Limits.Limit : 0;

        public bool IsWatching { get; private set; }

        private bool HasSomethingToDouble => ExtraGold > 0 || ExtraEnergy > 0;

        /// <summary>보상 2배 버튼을 켤지: 이 마을에서 아직 안 받았고, 오늘 남은 횟수가 있고, 광고 재생 중이 아니다.</summary>
        public bool CanWatchDouble =>
            _rewards != null && !IsWatching && !IsDoubleClaimed && HasSomethingToDouble &&
            _progress.IsCompleted(VillageId) && _rewards.CanWatch(AdType.DoubleReward);

        /// <summary>보상 2배 광고를 띄운다. done 은 정확히 한 번 불린다.</summary>
        public void WatchDouble(Action<AdWatchOutcome> done = null)
        {
            if (_rewards == null)
            {
                Finish(AdWatchOutcome.NotApplicable, done);
                return;
            }
            if (IsWatching)
            {
                Finish(AdWatchOutcome.Busy, done);
                return;
            }
            IsWatching = true;
            _rewards.WatchDoubleStageReward(BaseGold, BaseEnergy, _gold, _energy,
                outcome =>
                {
                    IsWatching = false;
                    Finish(outcome, done);
                },
                canApply: () => !IsDoubleClaimed && HasSomethingToDouble && _progress.IsCompleted(VillageId),
                granted: () => _progress.MarkDoubleRewardClaimed(VillageId));
        }

        private void Finish(AdWatchOutcome outcome, Action<AdWatchOutcome> done)
        {
            done?.Invoke(outcome);
            DoubleRewardFinished?.Invoke(outcome);
        }
    }
}
