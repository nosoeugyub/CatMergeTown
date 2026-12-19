using System;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;

namespace CatMergeTown.Ads
{
    /// <summary>
    /// 메커닉 M8 보상형 광고: 횟수 확인 → 광고 재생 → 끝까지 봤을 때만 보상 지급과 횟수 +1.
    /// - 중간에 닫거나 실패하면 보상과 남은 횟수가 바뀌지 않는다.
    /// - 보상량은 GameConfig(adEnergyReward, adStageRewardMultiplier)에서 매번 읽는다.
    /// - 에너지 보상은 EnergyService.Grant 라 상한(energy_max)을 넘어도 유지된다 (M4).
    /// 각 Watch 메서드의 done 콜백은 정확히 한 번 불린다 (광고를 못 띄우면 즉시).
    /// </summary>
    public sealed class AdRewardService
    {
        private readonly GameConfig _config;
        private readonly IAdService _ads;

        public AdDailyLimits Limits { get; }

        /// <summary>보상을 줬다 (효과음·저장 연결용).</summary>
        public event Action<AdType> Rewarded;

        /// <summary>볼 광고가 없거나 틀지 못했다 (안내 문구용).</summary>
        public event Action<AdType> Unavailable;

        public AdRewardService(GameConfig config, IAdService ads, AdDailyLimits limits)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            _ads = ads ?? throw new ArgumentNullException(nameof(ads));
            Limits = limits ?? throw new ArgumentNullException(nameof(limits));
        }

        public IAdService Ads => _ads;

        public int EnergyReward => Math.Max(0, _config.adEnergyReward);
        public int StageRewardMultiplier => Math.Max(1, _config.adStageRewardMultiplier);

        /// <summary>이 종류 광고 버튼을 켤지 (오늘 남은 횟수가 있고 다른 광고가 재생 중이 아님).</summary>
        private bool AdsAvailable => !(_ads is OptionalAdService optional) || optional.IsAvailable;

        public bool CanWatch(AdType type) => AdsAvailable && Limits.CanWatch(type) && !_ads.IsShowing;

        public int GetRemaining(AdType type) => Limits.GetRemaining(type);

        /// <summary>에너지 충전 광고: 끝까지 보면 에너지 +adEnergyReward (상한을 넘어도 유지).</summary>
        public void WatchEnergy(EnergyService energy, Action<AdWatchOutcome> done = null)
        {
            if (energy == null) throw new ArgumentNullException(nameof(energy));
            Watch(AdType.EnergyRefill, null, () =>
            {
                energy.Grant(EnergyReward);
                return true;
            }, done);
        }

        /// <summary>
        /// 쿨타임 초기화 광고: 끝까지 보면 그 생산기만 생산량이 즉시 가득 찬다.
        /// 쿨타임 중이 아니면 광고를 띄우지 않는다(NotApplicable). 시청 중 쿨타임이 자연히 끝났으면 횟수를 쓰지 않는다.
        /// </summary>
        public void WatchCooldownReset(GeneratorService generators, string genId, Action<AdWatchOutcome> done = null)
        {
            if (generators == null) throw new ArgumentNullException(nameof(generators));
            Watch(AdType.CooldownReset, () => generators.IsCoolingDown(genId), () => generators.RefillNow(genId), done);
        }

        /// <summary>
        /// 보상 2배 광고 (마을 완료 보상 화면): 이미 한 번 받은 스테이지 보상에 (배수-1)배를 더 준다 → 합계 배수배.
        /// canApply 가 false 면 광고를 띄우지 않는다 (예: 이 마을은 이미 2배를 받았다). granted 는 추가 지급 직후 불린다
        /// (같은 처리 안에서 "받음" 기록 → 한 번에 저장).
        /// </summary>
        public void WatchDoubleStageReward(int stageGold, int stageEnergy, GoldWallet gold, EnergyService energy,
            Action<AdWatchOutcome> done = null, Func<bool> canApply = null, Action granted = null)
        {
            Watch(AdType.DoubleReward, canApply, () =>
            {
                if (canApply != null && !canApply()) return false; // 시청 중 이미 받음 → 횟수도 쓰지 않는다
                int extra = StageRewardMultiplier - 1;
                if (extra > 0)
                {
                    gold?.Add(Math.Max(0, stageGold) * extra);
                    energy?.Grant(Math.Max(0, stageEnergy) * extra);
                }
                granted?.Invoke();
                return true;
            }, done);
        }

        /// <summary>보상 2배 광고로 더 받는 양 = 스테이지 보상 × (배수 - 1).</summary>
        public int GetDoubleRewardExtra(int stageAmount) => Math.Max(0, stageAmount) * (StageRewardMultiplier - 1);

        /// <summary>
        /// 공통 흐름. canApply 가 false 면 광고를 띄우지 않는다. apply 가 false 를 돌려주면(보상 대상이 사라짐) 횟수를 쓰지 않는다.
        /// </summary>
        public void Watch(AdType type, Func<bool> canApply, Func<bool> apply, Action<AdWatchOutcome> done)
        {
            if (apply == null) throw new ArgumentNullException(nameof(apply));
            if (!AdsAvailable)
            {
                Unavailable?.Invoke(type);
                done?.Invoke(AdWatchOutcome.Cancelled);
                return;
            }
            if (_ads.IsShowing)
            {
                done?.Invoke(AdWatchOutcome.Busy);
                return;
            }
            if (!Limits.CanWatch(type))
            {
                done?.Invoke(AdWatchOutcome.LimitReached);
                return;
            }
            if (canApply != null && !canApply())
            {
                done?.Invoke(AdWatchOutcome.NotApplicable);
                return;
            }

            var offers = DevOffers.Current;
            bool skip = offers != null && offers.CanSkip(type);
            bool finished = false;
            void Finish(AdResult result)
            {
                if (finished) return;
                finished = true;
                Telemetry.GameEvents.Log("ad_watch", ("ad_type", type.ToString()), ("result", skip ? "pass" : result.ToString()));
                offers?.Log(skip ? "ad_skipped_by_pass" : result == AdResult.Completed ? "ad_completed" :
                    result == AdResult.Closed ? "ad_cancelled" : "ad_failed",type.ToString());
                if (result != AdResult.Completed)
                {
                    if (result == AdResult.Failed) Unavailable?.Invoke(type);
                    done?.Invoke(AdWatchOutcome.Cancelled);
                    return;
                }
                if (!apply())
                {
                    done?.Invoke(AdWatchOutcome.NotApplicable);
                    return;
                }
                Limits.Record(type);
                if (!skip) offers?.AdCompleted();
                offers?.Log("reward_granted",type.ToString(),skip ? "skip" : "watch");
                Rewarded?.Invoke(type);
                done?.Invoke(AdWatchOutcome.Rewarded);
            }
            if (skip) Finish(AdResult.Completed);
            else
            {
                offers?.Log("ad_request",type.ToString());
                if (!_ads.Show(type,Finish) && !finished)
                {
                    finished=true;
                    offers?.Log("ad_failed",type.ToString());
                    done?.Invoke(AdWatchOutcome.Busy);
                }
            }
        }
    }
}
