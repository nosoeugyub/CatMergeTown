using System;

namespace CatMergeTown.Ads
{
    /// <summary>
    /// 광고 SDK 경계 (M8). 실제 SDK 연동 시 이 인터페이스를 구현한 클래스로 바꿔 끼운다.
    /// 보상·횟수 처리는 AdRewardService 가 한다 — 광고 서비스는 "끝까지 봤는가"만 알려준다.
    /// </summary>
    public interface IAdService
    {
        /// <summary>지금 광고가 재생 중인가.</summary>
        bool IsShowing { get; }

        /// <summary>
        /// 광고를 띄운다. 띄웠으면 true 이고 끝나면 onFinished 가 정확히 한 번 불린다.
        /// 이미 재생 중이면 false (onFinished 는 불리지 않는다).
        /// </summary>
        bool Show(AdType type, Action<AdResult> onFinished);
    }

    /// <summary>
    /// 광고 개인정보 선택 다시 하기 (유럽 등 동의가 필요한 지역, 구글 UMP).
    /// 게임 코드는 광고 SDK 를 모르므로 SDK 코드(CatMergeTown.Services)가 두 칸을 채운다. 비어 있으면 버튼을 숨긴다.
    /// </summary>
    public static class YouthAdPolicy
    {
        // Must match the Android consent bridge; only the exact youth/ad-only
        // decision can select this route. Unknown states or extra flags fail closed.
        public const int YouthWithoutAds = 64;
        public const int YouthAdsOnly = 68;
        public static bool CanRequest(bool closedAlpha, bool approvedNotice, int decision) =>
            closedAlpha && approvedNotice && decision == YouthAdsOnly;
    }

    public static class ClosedQaAdPolicy
    {
        public const int OptionalAdsGranted = 132;
        public static bool CanRequest(bool closedQaBuild, bool reviewedNotice, int decision) =>
            closedQaBuild && reviewedNotice && decision == OptionalAdsGranted;
    }

    public static class AlphaPreviewPolicy
    {
        // Exact native decisions: teen, adult, or adult with analytics alone.
        // Unknown and ineligible results fail closed.
        public static bool CanPreview(bool alphaDemo, int decision) =>
            alphaDemo && (decision == 1 || decision == 2 || decision == 10);
    }

    public sealed class OptionalAdService : IAdService
    {
        public IAdService Inner { get; set; }
        // Optional local playback owns UI state but cannot make SDK or network requests.
        public FakeAdService AlphaPreview { get; set; }
        public bool IsAvailable => Inner != null;
        public bool IsShowing => (Inner?.IsShowing ?? false) || (AlphaPreview?.IsShowing ?? false);

        public bool Show(AdType type, Action<AdResult> onFinished)
        {
            var current = Inner;
            if (current == null)
            {
                onFinished?.Invoke(AdResult.Failed);
                return true;
            }
            if (IsShowing) return false;
            var preview = AlphaPreview;
            if (preview == null || ReferenceEquals(current, preview))
                return current.Show(type, onFinished);

            // Failures (e.g. UMP cannot request or no fill) can be exercised locally.
            // Never convert a user closing a real demo ad into a reward.
            return current.Show(type, result =>
            {
                if (result == AdResult.Failed && ReferenceEquals(Inner, current) && preview.Show(type, onFinished))
                    return;
                onFinished?.Invoke(result);
            });
        }
    }

    public static class AdPrivacy
    {
        /// <summary>이 이용자에게 개인정보 선택 버튼을 보여야 하는가 (동의 지역이면 true).</summary>
        public static Func<bool> IsRequired { get; set; }

        /// <summary>선택 창을 띄운다. 끝나면 인자로 오류 문구(없으면 null)를 넘긴다.</summary>
        public static Action<Action<string>> ShowOptions { get; set; }

        public static bool Required
        {
            get
            {
                try { return IsRequired != null && ShowOptions != null && IsRequired(); }
                catch { return false; }
            }
        }

        /// <summary>창을 띄웠으면 true. done 은 창이 닫힐 때 한 번 불린다.</summary>
        public static bool TryShow(Action<string> done = null)
        {
            if (!Required) return false;
            ShowOptions(error => done?.Invoke(error));
            return true;
        }

        public static void Clear()
        {
            IsRequired = null;
            ShowOptions = null;
        }
    }

    /// <summary>실제 광고를 만드는 자리. SDK 코드(CatMergeTown.Services)가 기기에서 채운다. 비어 있으면 가짜 광고.</summary>
    // Platform glue supplies the optional-data consent controls only on supported builds.
    public static class OptionalDataConsent
    {
        public static Action OpenWithdrawal { get; set; }
    }

    public static class AdServices
    {
        public static Func<IAdService> Factory { get; set; }
    }

    /// <summary>
    /// 가짜 광고 (SDK 연동 전 테스트용, M8 "가짜 광고(3초 대기 화면)").
    /// - Show 후 Tick 으로 흐른 시간이 Duration(GameConfig.fakeAdSeconds, 실제 초)에 닿으면 Completed.
    /// - 그 전에 Close 하면 Closed (보상 없음). Fail 은 실패를 흉내 낸다.
    /// 화면 표시는 AdPopupController 가 이 객체의 상태를 읽어서 그린다. 시간은 Unity 시간 배율과 무관한 실제 초로 넣는다.
    /// </summary>
    public sealed class FakeAdService : IAdService
    {
        private readonly Func<float> _durationSec;
        private Action<AdResult> _onFinished;

        /// <summary>광고 화면이 열렸다.</summary>
        public event Action<AdType> Started;

        /// <summary>광고 화면이 닫혔다 (결과 포함).</summary>
        public event Action<AdType, AdResult> Finished;

        /// <param name="durationSec">대기 시간(초). 보통 () => config.fakeAdSeconds</param>
        public FakeAdService(Func<float> durationSec)
        {
            _durationSec = durationSec ?? throw new ArgumentNullException(nameof(durationSec));
        }

        public bool IsShowing { get; private set; }
        public AdType CurrentType { get; private set; }
        public float Duration { get; private set; }
        public float Elapsed { get; private set; }
        public float RemainingSec => IsShowing ? Math.Max(0f, Duration - Elapsed) : 0f;

        public bool Show(AdType type, Action<AdResult> onFinished)
        {
            if (IsShowing) return false;
            IsShowing = true;
            CurrentType = type;
            Duration = Math.Max(0f, _durationSec());
            Elapsed = 0f;
            _onFinished = onFinished;
            Started?.Invoke(type);
            if (Duration <= 0f) Finish(AdResult.Completed);
            return true;
        }

        /// <summary>시간을 흘린다 (실제 초). Duration 에 닿으면 끝까지 본 것으로 처리한다.</summary>
        public void Tick(float deltaSec)
        {
            if (!IsShowing || deltaSec <= 0f) return;
            Elapsed += deltaSec;
            if (Elapsed >= Duration) Finish(AdResult.Completed);
        }

        /// <summary>닫기 버튼. 대기 시간 전에 닫으면 Closed (보상 없음).</summary>
        public void Close()
        {
            if (!IsShowing) return;
            Finish(Elapsed >= Duration ? AdResult.Completed : AdResult.Closed);
        }

        /// <summary>광고 실패를 흉내 낸다 (디버그·테스트).</summary>
        public void Fail()
        {
            if (!IsShowing) return;
            Finish(AdResult.Failed);
        }

        private void Finish(AdResult result)
        {
            var cb = _onFinished;
            var type = CurrentType;
            _onFinished = null;
            IsShowing = false;
            Finished?.Invoke(type, result);
            cb?.Invoke(result);
        }
    }
}
