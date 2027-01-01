using System;
using UnityEngine;

namespace CatMergeTown.Services
{
    /// <summary>
    /// 바깥 서비스(광고·결제·서버 저장)의 공개 설정 값. Resources/CatMergeTown/services.json 에서 읽는다.
    /// 앱 안에 들어가도 되는 공개 값만 둔다. 비밀번호·서비스 계정 키·토큰은 절대 넣지 않는다.
    /// 비어 있는 값의 기능은 꺼진다 (광고만 예외: 구글 공개 테스트 광고를 쓴다).
    /// </summary>
    [Serializable]
    public sealed class ServicesConfig
    {
        public const string ResourcePath = "CatMergeTown/services";

        /// <summary>구글이 공개한 안드로이드 보상형 테스트 광고. 수익이 나지 않는다.</summary>
        public const string TestRewardedAdUnit = "ca-app-pub-3940256099942544/5224354917";

        // 애드몹 보상형 광고 단위 (자리마다 따로 두면 자리별 수익을 볼 수 있다)
        public string adUnitEnergy = "";
        public string adUnitCooldown = "";
        public string adUnitDouble = "";
        public string adUnitBubble = "";
        public string adUnitShopGift = "";

        /// <summary>플레이 콘솔 "수익 창출 설정"의 라이선스 공개 키(Base64 RSA). 영수증 서명 확인에 쓴다.</summary>
        public string playLicenseKey = "";

        /// <summary>유니티 클라우드 프로젝트를 연결하고 켰다. 꺼져 있으면 서버에 아무것도 보내지 않는다.</summary>
        public bool cloudSave;

        /// <summary>플레이 게임즈용 웹 클라이언트 ID (앱 ID 는 CmtPlayGames.androidlib 의 strings.xml).</summary>
        public string playGamesWebClientId = "";

        public string privacyPolicyUrl = "";
        // Deliberately empty until the revised, published youth ads notice is verified.
        public string closedNoAgePrivacyPolicyUrl = "";
        public bool HasClosedNoAgePrivacyPage => Uri.TryCreate(closedNoAgePrivacyPolicyUrl, UriKind.Absolute, out var closed)
            && closed.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(closed.Host);
        public string youthAdsPrivacyPolicyUrl = "";
        public bool HasYouthAdsPrivacyPage => HasPrivacyPage &&
            Uri.TryCreate(youthAdsPrivacyPolicyUrl, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host)
            && string.IsNullOrEmpty(uri.UserInfo);
        public string supportEmail = "";

        /// <summary>Public invitation to the official Discord community. Empty disables the button.</summary>
        public string discordInviteUrl = "";

        // Restrict external navigation to canonical HTTPS invite links. Reject arbitrary hosts,
        // credentials, ports, queries and fragments instead of forwarding untrusted text.
        public bool HasDiscordInvite =>
            !string.IsNullOrEmpty(discordInviteUrl) &&
            System.Text.RegularExpressions.Regex.IsMatch(discordInviteUrl,
                @"\Ahttps://(?:discord\.gg/|discord\.com/invite/)[A-Za-z0-9_-]{1,128}\z");

        public bool HasPrivacyPage =>
            Uri.TryCreate(privacyPolicyUrl, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host)
            && string.IsNullOrEmpty(uri.UserInfo);

        public bool HasSupportEmail =>
            !string.IsNullOrEmpty(supportEmail) && supportEmail.Length <= 254
            && System.Text.RegularExpressions.Regex.IsMatch(supportEmail,
                @"\A[A-Za-z0-9_+%-]+(?:\.[A-Za-z0-9_+%-]+)*@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+\z");

        private static ServicesConfig _current;

        public static ServicesConfig Current
        {
            get => _current ?? (_current = Parse(Resources.Load<TextAsset>(ResourcePath)?.text));
            set => _current = value;
        }

        public static ServicesConfig Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new ServicesConfig();
            try { return JsonUtility.FromJson<ServicesConfig>(json) ?? new ServicesConfig(); }
            catch (ArgumentException e)
            {
                Debug.LogError("[CatMergeTown] services.json 을 읽지 못했다: " + e.Message);
                return new ServicesConfig();
            }
        }

        public string AdUnit(Ads.AdType type)
        {
            string id = type == Ads.AdType.EnergyRefill ? adUnitEnergy
                : type == Ads.AdType.CooldownReset ? adUnitCooldown
                : type == Ads.AdType.DoubleReward ? adUnitDouble
                : type == Ads.AdType.ShopGift ? adUnitShopGift
                : adUnitBubble;
            return string.IsNullOrWhiteSpace(id) ? TestRewardedAdUnit : id.Trim();
        }

        public bool UsesTestAds(Ads.AdType type) => AdUnit(type) == TestRewardedAdUnit;

        /// <summary>스토어에 올리는 패키지 이름. 실제 광고는 이 패키지의 출시판에서만 나온다.</summary>
        public const string StorePackage = "com.nosoeugyub.catmergetown";

        /// <summary>
        /// 이 빌드가 쓸 광고 단위. 개발판과 QA 별도 패키지는 늘 구글 테스트 광고를 쓴다
        /// (테스트 중에 실제 광고를 누르면 애드몹 정책 위반으로 계정이 막힐 수 있다).
        /// </summary>
        public string AdUnitForBuild(Ads.AdType type, bool release, string packageName, bool alphaDemoAds = false) =>
            !alphaDemoAds && release && packageName == StorePackage ? AdUnit(type) : TestRewardedAdUnit;
        public bool CanVerifyReceipts => !string.IsNullOrWhiteSpace(playLicenseKey);
    }
}
