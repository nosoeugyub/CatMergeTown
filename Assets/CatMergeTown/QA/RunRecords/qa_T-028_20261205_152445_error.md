# T-028 자동 플레이 실행 기록 — 실행 오류

- 실행 방식: Unity 배치 실행 시 자동 실행 · Unity 2022.3.62f3 · 배치 모드=True
- 설정 출처: GameConfig=Assets/CatMergeTown/Data/GameConfig.asset, TimeScaleConfig=Assets/CatMergeTown/Resources/CatMergeTown/TimeScaleConfig.asset
- 입력 지문(fingerprint): 73760a9610c30f34
- 실행 시각(UTC): 2026-12-05 15:24:45

```
System.InvalidOperationException: V01 A1+A4 시드 1: 만들 수 있는 열린 주문이 없다 (생산기 잠김)
  at CatMergeTown.Playtest.QaAcceptanceScenarios.Efficiency (CatMergeTown.Data.GameDatabase db, CatMergeTown.Timing.TimeScaleConfig time, System.String villageId, System.Collections.Generic.IList`1[T] picks, System.Int32 seeds) [0x00063] in D:\Git\IdleRaising-\_art_wt\Assets\CatMergeTown\Scripts\Runtime\Playtest\QaAcceptanceScenarios.cs:87 
  at CatMergeTown.Playtest.QaAcceptanceScenarios.RunAll (CatMergeTown.Data.GameDatabase db, CatMergeTown.Timing.TimeScaleConfig time) [0x0005c] in D:\Git\IdleRaising-\_art_wt\Assets\CatMergeTown\Scripts\Runtime\Playtest\QaAcceptanceScenarios.cs:103 
  at CatMergeTown.EditorTools.CatMergeTownQaMenu.RunTo (System.String dir, System.String trigger, System.String fingerprint) [0x00155] in D:\Git\IdleRaising-\_art_wt\Assets\CatMergeTown\Scripts\Editor\CatMergeTownQaMenu.cs:92 
```
