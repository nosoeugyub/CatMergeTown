# Korea Alpha: youth rewarded-ad verification

This plan applies to the closed test only. The old Alpha mock build is not this test.
Enable the signed candidate only after reviewing and publishing the revised youth
privacy notice. In the isolated checkout, set the reviewed HTTPS notice in
ServicesConfig's youthAdsPrivacyPolicyUrl, then use -AlphaDemo -YouthDemo;
the ordinary release invocation does not enable the youth network path.
Never promote a demo-ID artifact.

## Run on a private Android test device with synthetic age choices

- Upgrade a v0.1(2) install with an existing 13–18 decision. Confirm it shows a neutral
  age recheck without exposing old birth-date information. Do not tell actual
  testers to misstate their age.
- Age 12: cannot enter. Age 13: basic game only, no ad consent or SDK startup.
- Age 14 and 18: opt out and verify no ads, Analytics or Crashlytics initialization.
  Opt in using a fresh test install and verify the test ad label and a Google sample
  rewarded unit; confirm age treatment Teen and G content before the request.
- Close before completion: no reward. Complete: reward once. A sustained no-fill or
  offline state must not grant a reward or present an offline substitute as an ad.
- Withdraw in Settings while keeping progress. Reopen the app: verify ads are off
  and Firebase Analytics and Crashlytics remain uninitialized.
- Age 19: adult ad and analytics choices remain independent.
- Compare the merged Android manifest with the prior Alpha: no MobileAdsInitProvider
  or FirebaseInitProvider; delayed app measurement and Firebase collection off.
  Where practical verify startup and network behavior on-device, not solely in code.

## Before any production work

Use new explicit consent for production instead of reusing demo opt-in.
Production youth remains disabled. A future live youth unit must be verified outside
all mediation groups; sample units are Google-only but DisableMediationInitialization
alone does not guarantee future non-mediated delivery. Reuse the same pre-init Teen
treatment and G cap, no youth analytics or crash collection, and opt-out behavior.
An SDK call may process data even if ads are not personalized or are demos. Do not
claim advertising identifiers are absent without verification. Align privacy notice
and Data Safety with IP/approximate location, ad interactions, diagnostics,
permitted device identifiers, third-party processing and consent withdrawal as
actually verified. Age 13 stays ad-free until a separate lawful, verified path exists.