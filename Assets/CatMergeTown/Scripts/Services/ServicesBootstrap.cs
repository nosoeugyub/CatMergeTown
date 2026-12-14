using CatMergeTown.Ads;
using CatMergeTown.Cloud;
using CatMergeTown.Economy;
using CatMergeTown.Timing;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly] // 게임 코드가 이 묶음을 직접 부르지 않아도 빌드에서 빠지지 않게

namespace CatMergeTown.Services
{
    /// <summary>안드로이드 기기에서 게임의 빈 자리에 실제 SDK 를 끼운다. 에디터는 지금까지처럼 가짜 광고·가짜 결제를 쓴다.</summary>
    internal static class ServicesBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            var config = ServicesConfig.Current;

            var ads = new AdMobAdService(config);
            AdServices.Factory = () => ads;
            ads.Initialize();

            if (!BuildFlavor.IsDevOrQa && config.CanVerifyReceipts)
            {
                var store = new GooglePlayStore(config.playLicenseKey);
                Payments.Store = store;
                store.Connect();
            }

            if (config.cloudSave) CloudBackends.Factory = () => new UnityCloudBackend(config.playGamesWebClientId);
        }
    }
}
