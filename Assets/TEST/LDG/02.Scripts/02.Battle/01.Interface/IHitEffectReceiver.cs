
using UnityEngine;
using static GlobalEnum;


public interface IHitEffectReceiver
{
    //void ApplyKnockback(KnockbackData data); //지금은 넉백 관련 기능만 가지고 있지만 추가적으로 플래쉬 색깔도 조정 가능
    void ApplyHitEffect(HitContext context); //현재는 넉백, 팝업 텍스트만 관리


}


[System.Serializable]
public struct HitEffectData
{
    // ===== 우선순위 및 타입 =====
    public HitEffectPriority priority;
    public HitParticleType particleType; // 이전에 논의한 파티클 타입
    public float effectScale;            // 크기 조절용

    // ===== 넉백 =====
    public float knockbackForce;
    public float knockbackDuration;

    // ===== 데미지 팝업 =====
    public bool showDamagePopup;
    public float popupLifetime;
    public Vector2 popupRandomOffset;

    // ===== 플래쉬 (필요 시 주석 해제하여 사용) =====
    public Color flashColor;
    public float flashDuration;

    // --- Static Default Property ---
    // 코드 내에서 "HitEffectData.Default"라고 치면 아래 설정값이 즉시 반환됩니다.
    public static HitEffectData Default => new HitEffectData
    {
        priority = HitEffectPriority.Low,
        particleType = HitParticleType.Default,
        effectScale = 1f,

        knockbackForce = 1f,
        knockbackDuration = 0.1f,

        showDamagePopup = true,
        popupLifetime = 0.6f,
        popupRandomOffset = new Vector2(0.2f, 0.1f),

        flashColor = Color.white,
        flashDuration = 0.05f
    };
}
