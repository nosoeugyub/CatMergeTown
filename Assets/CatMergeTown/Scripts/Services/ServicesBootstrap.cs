using System;
using System.Collections;
using CatMergeTown.Ads;
using CatMergeTown.Cloud;
using CatMergeTown.Economy;
using CatMergeTown.Telemetry;
using CatMergeTown.Timing;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace CatMergeTown.Services
{
    internal static class ServicesBootstrap
    {
        // These flags are emitted only by the native consent flow. Unknown values fail closed.
        private const int Adult = 2, Ads = 4, Analytics = 8;
        private static IAdService LocalAlphaPreview(OptionalAdService ads, int result) =>
            AlphaPreviewPolicy.CanPreview(BuildFlavor.HasAlphaDemoAds && !BuildFlavor.HasAlphaYouthAds && !BuildFlavor.HasClosedNoAgeAds, result)
                ? ads.AlphaPreview : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            var config = ServicesConfig.Current;
            var ads = new OptionalAdService
            {
                AlphaPreview = BuildFlavor.HasAlphaDemoAds && !BuildFlavor.HasAlphaYouthAds && !BuildFlavor.HasClosedNoAgeAds ? new FakeAdService(() => 3f) : null
            };
            AdServices.Factory = () => ads; // Never fall back to the editor's fake ads on Android.
            AdPrivacy.Clear();
            OptionalDataConsent.OpenWithdrawal = null;

            // Keep the adapter instance stable for UI created before the Android dialog completes.
            var owner = new GameObject("Android privacy startup");
            UnityEngine.Object.DontDestroyOnLoad(owner);
            owner.AddComponent<AndroidPrivacyStartup>().StartCoroutine(ResolvePrivacy(config, ads, owner));

            if (ShopService.GameIapEnabled && !BuildFlavor.IsDevOrQa && config.CanVerifyReceipts)
            {
                var store = new GooglePlayStore(config.playLicenseKey);
                Payments.Store = store;
                store.Connect();
            }

            if (config.cloudSave) CloudBackends.Factory = () => new UnityCloudBackend(config.playGamesWebClientId);
        }

        private static IEnumerator ResolvePrivacy(ServicesConfig config, OptionalAdService ads, GameObject owner)
        {
            AndroidJavaClass bridge = null;
            try
            {
                bridge = new AndroidJavaClass("com.nosoeugyub.catmergetown.firebase.CmtPrivacy");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (BuildFlavor.HasClosedNoAgeAds)
                        bridge.CallStatic("startClosedNoAge", activity, config.HasClosedNoAgePrivacyPage ? config.closedNoAgePrivacyPolicyUrl : "");
                    else
                        bridge.CallStatic("start", activity, config.HasPrivacyPage ? config.privacyPolicyUrl : "",
                            BuildFlavor.HasAlphaYouthAds && config.HasYouthAdsPrivacyPage ? config.youthAdsPrivacyPolicyUrl : "");
                }
            }
            catch (Exception)
            {
                bridge?.Dispose();
                bridge = null;
            }
            if (bridge == null)
            {
                UnityEngine.Object.Destroy(owner);
                yield break;
            }
            using (bridge)
            {
                int result = 0;
                for (;;)
                {
                    try { result = bridge.CallStatic<int>("getDecision"); }
                    catch (Exception) { result = -2; }
                    if (result != 0) break;
                    yield return null;
                }
                ads.Inner = LocalAlphaPreview(ads, result);
                bool validAdult = result == Adult || result == (Adult | Ads) ||
                                  result == (Adult | Analytics) || result == (Adult | Ads | Analytics);
                bool youthConsent = YouthAdPolicy.CanRequest(BuildFlavor.HasAlphaYouthAds, config.HasYouthAdsPrivacyPage, result);
                bool closedConsent = ClosedQaAdPolicy.CanRequest(BuildFlavor.HasClosedNoAgeAds, config.HasClosedNoAgePrivacyPage, result);
                if (BuildFlavor.HasClosedNoAgeAds ? closedConsent : ((validAdult && config.HasPrivacyPage) || youthConsent))
                {
                    FirebaseSink events = null;
                    AdMobAdService service = null;
                    if (!BuildFlavor.HasClosedNoAgeAds && validAdult && (result & Analytics) != 0)
                    {
                        events = FirebaseSink.TryStart();
                        if (events != null)
                        {
                            GameEvents.Sink = events;
                            GameEvents.SetUserProperty("build", BuildFlavor.IsDevOrQa ? "dev" : "release");
                        }
                    }
                    if ((result & Ads) != 0)
                    {
                        service = new AdMobAdService(config, youthRestricted: youthConsent || closedConsent);
                        ads.Inner = service;
                        service.Initialize();
                    }
                    if ((result & (Ads | Analytics)) != 0)
                    {
                        OptionalDataConsent.OpenWithdrawal = () =>
                        {
                            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                                bridge.CallStatic("openWithdrawal", activity);
                        };
                        var authorizedResult = result;
                        while (result == authorizedResult)
                        {
                            yield return new WaitForSecondsRealtime(0.25f);
                            try { result = bridge.CallStatic<int>("getDecision"); }
                            catch (Exception) { break; }
                        }
                        OptionalDataConsent.OpenWithdrawal = null;
                        ads.Inner = LocalAlphaPreview(ads, result);
                        service?.Stop();
                        if (events != null)
                        {
                            GameEvents.Sink = null;
                            try { events.Stop(); }
                            catch (Exception e) { Debug.LogWarning("[CMT-PRIVACY] " + e.GetType().Name); }
                        }
                    }
                }
            }
            UnityEngine.Object.Destroy(owner);
        }
    }
}
