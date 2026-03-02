using UnityEngine;
using DG.Tweening;
using System.Collections.Generic;
using System.Linq;

public class UIEffectManager : MonoBehaviour
{
    [Header("Canvas Settings")]
    [SerializeField] private Canvas mainCanvas; // 메인 캔버스 주입


    [SerializeField] private List<UIEffectBase> effects = new List<UIEffectBase>();
    [Header("Effect Prefabs (fallback when list is empty)")]
    [SerializeField] private List<UIEffectBase> effectPrefabs = new List<UIEffectBase>();
    private List<UIEffectBase> _shuffledQueue = new List<UIEffectBase>();
    private int _currentIndex = 0;
    private bool _isPlaying = false;

    private void Awake()
    {
        TryInitializeEffects();
    }

    private void TryInitializeEffects()
    {
        if (effects != null && effects.Count > 0) return;
        if (effectPrefabs == null || effectPrefabs.Count == 0)
        {
            Debug.LogWarning("[UIEffectManager] effectPrefabs도 비어있어 생성할 수 없습니다.");
            return;
        }

        effects = new List<UIEffectBase>();
        foreach (var prefab in effectPrefabs)
        {
            if (prefab == null) continue;
            UIEffectBase instance = Instantiate(prefab, mainCanvas.transform);
            instance.gameObject.SetActive(false);
            effects.Add(instance);
        }

        Debug.Log($"[UIEffectManager] Effect {effects.Count}개 생성 완료");
    }

    public void PlayRewardEffect()
    {
        if (effects == null || effects.Count == 0) return;
        if (_isPlaying) return;

        _isPlaying = true;
        _currentIndex = 0;
        ShuffleEffects();
        PlayNext();
    }

    private void PlayNext()
    {
        if (_currentIndex >= _shuffledQueue.Count)
        {
            // 한 사이클 끝 → 다시 셔플 후 처음부터
            ShuffleEffects();
            _currentIndex = 0;
        }

        UIEffectBase effect = _shuffledQueue[_currentIndex];
        _currentIndex++;

        effect.gameObject.SetActive(true);
        effect.Prepare();

        Sequence seq = effect.GetEffectSequence();
        seq.OnComplete(() => PlayNext());
    }

    /// <summary>
    /// 외부에서 효과 재생을 중단할 때 호출
    /// </summary>
    public void StopRewardEffect()
    {
        DOTween.KillAll();

        // 현재 활성화된 effect가 있으면 모두 비활성화
        foreach (var effect in effects)
        {
            if (effect != null && effect.gameObject.activeSelf)
                effect.gameObject.SetActive(false);
        }

        _isPlaying = false;
        _currentIndex = 0;
    }

    private void ShuffleEffects()
    {
        _shuffledQueue = effects.OrderBy(_ => Random.value).ToList();
    }
}