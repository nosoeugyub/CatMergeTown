
using UnityEngine;
using static GlobalEnum;


public interface IHitEffectReceiver
{
    //void ApplyKnockback(KnockbackData data); //지금은 넉백 관련 기능만 가지고 있지만 추가적으로 플래쉬 색깔도 조정 가능
    void ApplyHitEffect(HitContext context); //현재는 넉백, 팝업 텍스트만 관리


}




[System.Serializable]
public class HitEffectData
{
    // ===== 우선순위 =====
    public HitEffectPriority priority = HitEffectPriority.Low;

    // ===== 넉백 =====
    public float knockbackForce;
    public float knockbackDuration;

    // ===== 데미지 팝업 =====
    public bool showDamagePopup = true;
    public float popupLifetime = 0.6f;
    public Vector2 popupRandomOffset = new Vector2(0.2f, 0.1f);

    //// ===== 플래쉬 =====
    //public bool useFlash;
    //public Color flashColor;
    //public float flashDuration;

    //// ===== 카메라 (확장용) =====
    //public bool useCameraShake;
    //public float cameraShakeIntensity;
    //public float cameraShakeDuration;

    // ===== 기본 최소 연출 =====
    public HitEffectData()
    {
        priority = HitEffectPriority.Low;

        knockbackForce = 1f;
        knockbackDuration = 0.1f;

        //useFlash = false;
        //flashColor = Color.white;
        //flashDuration = 0.05f;

        //useCameraShake = false;
        //cameraShakeIntensity = 0.1f;
        //cameraShakeDuration = 0.1f;
    }
}
