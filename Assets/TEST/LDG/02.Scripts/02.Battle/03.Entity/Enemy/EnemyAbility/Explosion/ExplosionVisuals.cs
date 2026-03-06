using UnityEngine;
using System.Collections;

// 역할: 경고 표시(Telegraph) 및 폭발 이펙트 생성
public class ExplosionVisuals : MonoBehaviour
{
    [Header("Visual Settings")]
    [SerializeField] private TelegraphData telegraphData;   // 경고 장판 프리팹 이름
    public string explosionEffectName; // 폭발 이펙트 프리팹 이름
    public float warningDuration => telegraphData.duration;

    private TelegraphVisualizer _currentVisualizer;
    

    // 경고 장판 표시 시작
    public void ShowWarning(Transform owner, float radius)
    {
        GameObject obj = ObjectPool.Instance.GetObjectFromPool(telegraphData.effectPrefabName);
        if (obj != null)
        {
            _currentVisualizer = obj.GetComponent<TelegraphVisualizer>();
            if (_currentVisualizer != null)
            {
                obj.SetActive(true);

                Vector3 finalScale = telegraphData.baseScale;

                _currentVisualizer.Initialize(telegraphData, finalScale, telegraphData.rotationOffset, owner);
                obj.transform.position = owner.position;
                obj.transform.localScale = Vector3.one * radius; // 크기 조절 예시
            }
        }
    }

    // 경고 장판 끄기
    public void HideWarning()
    {
        if (_currentVisualizer != null && _currentVisualizer.gameObject.activeSelf)
        {
            _currentVisualizer.gameObject.SetActive(false);
            _currentVisualizer = null;
        }
    }

    // 쾅! 이펙트 생성
    public void PlayExplosionEffect(Vector3 position)
    {
        if (string.IsNullOrEmpty(explosionEffectName)) return;

        GameObject effect = ObjectPool.Instance.GetObjectFromPool(explosionEffectName);
        if (effect != null)
        {
            effect.transform.position = position;
            effect.transform.rotation = Quaternion.identity;
            effect.SetActive(true);
            // 파티클은 보통 Auto Deactivate 스크립트가 붙어있다고 가정
        }
    }
}