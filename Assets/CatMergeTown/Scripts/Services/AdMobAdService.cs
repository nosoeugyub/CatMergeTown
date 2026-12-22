using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace CatMergeTown.Services
{
    /// <summary>
    /// 실제 보상형 광고 (애드몹 미디에이션). 어느 광고 회사 것이 나올지는 애드몹 콘솔의 미디에이션 그룹이 정한다.
    /// 자리마다 광고 1개를 미리 받아 두고, 보여 준 뒤 새로 받는다.
    /// </summary>
    public sealed class AdMobAdService : IAdService
    {
        private const double ExpireSec = 55 * 60; // 애드몹 광고는 받은 지 1시간 뒤 못 쓴다

        private sealed class Slot
        {
            public RewardedAd Ad;
            public bool Loading;
            public double LoadedAt;
        }

        private readonly ServicesConfig _config;
        private readonly bool _youthRestricted;
        private bool _youthTreatmentConfirmed;
        private readonly Dictionary<AdType, Slot> _slots = new Dictionary<AdType, Slot>();
        private bool _starting, _ready, _stopped;

        public bool IsShowing { get; private set; }

        public AdMobAdService(ServicesConfig config, bool youthRestricted = false)
        {
            _config = config;
            _youthRestricted = youthRestricted;
            foreach (AdType t in Enum.GetValues(typeof(AdType))) _slots[t] = new Slot();
        }

        public void Stop()
        {
            _stopped = true;
            foreach (var slot in _slots.Values)
            {
                slot.Ad?.Destroy();
                slot.Ad = null;
            }
            AdPrivacy.Clear();
        }

        public void Initialize()
        {
            if (_stopped) return;
            bool closed = CatMergeTown.Timing.BuildFlavor.HasClosedNoAgeAds;
            if (_youthRestricted && !(closed ? _config.HasClosedNoAgePrivacyPage :
                CatMergeTown.Timing.BuildFlavor.HasAlphaYouthAds && _config.HasYouthAdsPrivacyPage)) return;
            if (closed && !_youthRestricted) return;
            if (CatMergeTown.Timing.BuildFlavor.HasAlphaDemoAds)
                MobileAds.DisableMediationInitialization();
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            var requestConfig = new RequestConfiguration
            {
                MaxAdContentRating = _youthRestricted ? MaxAdContentRating.G : MaxAdContentRating.PG
            };
            if (_youthRestricted)
            {
                var treatment = closed ? AgeRestrictedTreatment.Child : AgeRestrictedTreatment.Teen;
                requestConfig.AgeRestrictedTreatment = treatment;
                if (closed) requestConfig.PublisherFirstPartyIdEnabled = false;
                // Confirm that the installed Android SDK actually received the teen treatment
                // before any consent SDK call, initialization, or ad request.
                try
                {
                    MobileAds.SetRequestConfiguration(requestConfig);
                    var readback = MobileAds.GetRequestConfiguration();
                    _youthTreatmentConfirmed = readback?.AgeRestrictedTreatment == treatment &&
                        (!closed || readback.MaxAdContentRating?.Value == MaxAdContentRating.G.Value);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[CMT-ADS] Youth treatment unavailable: " + e.GetType().Name);
                    _youthTreatmentConfirmed = false;
                }
                if (!_youthTreatmentConfirmed) return;
            }
            else MobileAds.SetRequestConfiguration(requestConfig);
            // 설정 화면의 [광고 개인정보 설정] 버튼 (동의 지역에서만 보인다)
            AdPrivacy.IsRequired = () =>
                !_youthRestricted && ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
            AdPrivacy.ShowOptions = done => ConsentForm.ShowPrivacyOptionsForm(error =>
            {
                if (error != null) Debug.LogWarning("[CMT-ADS] 개인정보 선택 창 실패: " + error.Message);
                StartAds(); // 새로 동의했으면 이제 광고를 받는다
                done?.Invoke(error?.Message);
            });
            // 유럽 등 동의가 필요한 지역에서만 동의 창이 뜬다. 한국은 바로 지나간다.
            ConsentInformation.Update(new ConsentRequestParameters { TagForUnderAgeOfConsent = _youthRestricted }, error =>
            {
                if (error != null)
                {
                    Debug.LogWarning("[CMT-ADS] 동의 확인 실패: " + error.Message);
                    if (!_youthRestricted) StartAds(); // Youth never relies on cached UMP state after an update error.
                    return;
                }
                if (_stopped) return;
                if (_youthRestricted) StartAds(); // No UMP prompt for youth; native ad-only opt-in already passed.
                else ConsentForm.LoadAndShowConsentFormIfRequired(_ => StartAds());
            });
        }

        private void StartAds()
        {
            if (_stopped || _starting || _ready || !ConsentInformation.CanRequestAds() ||
                (_youthRestricted && !_youthTreatmentConfirmed)) return;
            _starting = true;
            MobileAds.Initialize(status =>
            {
                if (_stopped) return;
                if (CatMergeTown.Timing.BuildFlavor.HasClosedNoAgeAds && !ConfirmClosedQaPublisherIdOff())
                {
                    Debug.LogWarning("[CMT-ADS] Closed QA publisher first-party ID opt-out not confirmed; no ad loads.");
                    return;
                }
                _ready = true;
                foreach (var pair in status.getAdapterStatusMap())
                    Debug.Log($"[CMT-ADS] {pair.Key}: {pair.Value.InitializationState}");
                foreach (AdType type in Enum.GetValues(typeof(AdType))) Load(type, null);
            });
        }

        private static bool ConfirmClosedQaPublisherIdOff()
        {
            // The Android SDK requires initialize() to precede this persistence confirmation.
            // The request configuration already set it false before init; no loads occur here.
            try
            {
                using (var mobileAds = new AndroidJavaClass("com.google.android.gms.ads.MobileAds"))
                    return mobileAds.CallStatic<bool>("putPublisherFirstPartyIdEnabled", false);
            }
            catch (Exception) { return false; }
        }

        public bool Show(AdType type, Action<AdResult> onFinished)
        {
            if (_stopped || IsShowing) return false;
            IsShowing = true;
            var slot = _slots[type];
            if (IsUsable(slot)) Present(type, slot, onFinished);
            else if (!_ready)
            {
                Initialize(); // 켤 때 인터넷이 없었으면 다시 시작해 둔다
                Finish(AdResult.Failed, onFinished);
            }
            else Load(type, ok => // 미리 받지 못했으면 지금 받아 본다
            {
                if (ok && IsUsable(slot)) Present(type, slot, onFinished);
                else Finish(AdResult.Failed, onFinished);
            });
            return true;
        }

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private static bool IsUsable(Slot s) => s.Ad != null && s.Ad.CanShowAd() && Now - s.LoadedAt < ExpireSec;

        private void Finish(AdResult result, Action<AdResult> onFinished)
        {
            IsShowing = false;
            onFinished?.Invoke(result);
        }

        private void Present(AdType type, Slot slot, Action<AdResult> onFinished)
        {
            var ad = slot.Ad;
            slot.Ad = null;
            bool rewarded = false, done = false;
            void End(AdResult result)
            {
                if (done) return;
                done = true;
                ad.Destroy();
                Finish(result, onFinished);
                Load(type, null);
            }
            ad.OnAdFullScreenContentClosed += () => End(!_stopped && rewarded ? AdResult.Completed : AdResult.Closed);
            ad.OnAdFullScreenContentFailed += error =>
            {
                Debug.LogWarning($"[CMT-ADS] {type} 재생 실패: {error.GetMessage()}");
                End(AdResult.Failed);
            };
            ad.Show(_ => rewarded = true);
        }

        private void Load(AdType type, Action<bool> done)
        {
            var slot = _slots[type];
            if (_stopped || slot.Loading)
            {
                done?.Invoke(false);
                return;
            }
            slot.Loading = true;
            slot.Ad?.Destroy();
            slot.Ad = null;
            string unit = _config.AdUnitForBuild(type, CatMergeTown.Timing.BuildFlavor.HasReleaseDefine,
                Application.identifier, _youthRestricted || CatMergeTown.Timing.BuildFlavor.HasAlphaDemoAds);
            RewardedAd.Load(unit, new AdRequest(), (ad, error) =>
            {
                slot.Loading = false;
                if (_stopped)
                {
                    ad?.Destroy();
                    done?.Invoke(false);
                    return;
                }
                if (error != null || ad == null)
                {
                    Debug.LogWarning($"[CMT-ADS] {type} 받기 실패: {error?.GetMessage()}");
                    done?.Invoke(false);
                    return;
                }
                slot.Ad = ad;
                slot.LoadedAt = Now;
                done?.Invoke(true);
            });
        }
    }
}
