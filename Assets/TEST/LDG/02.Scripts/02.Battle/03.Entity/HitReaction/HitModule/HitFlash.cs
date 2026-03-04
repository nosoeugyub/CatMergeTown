using UnityEngine;

public class HitFlash : MonoBehaviour
{
    [SerializeField] private Renderer _renderer;
    [SerializeField] private Color defaultFlashColor = Color.white;

    // 내부 변수
    private MaterialPropertyBlock _propBlock;
    private static readonly int EmissionColorID = Shader.PropertyToID("_Emissive_Color"); // 일반적으로 "_EmissionColor"이지만, 툰쉐이더상에서는 해당 이름으로 설정되어 변경
    private Color _originalEmissionColor;
    private float _timer;
    private float _duration;
    private bool _isPlaying;
    private Color _targetColor;

    private void Awake()
    {
        _propBlock = new MaterialPropertyBlock();
        if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();

        if (_renderer != null)
        {
            _renderer.GetPropertyBlock(_propBlock);
            if (_propBlock.HasProperty(EmissionColorID))
                _originalEmissionColor = _propBlock.GetColor(EmissionColorID);
            else
                _originalEmissionColor = Color.black;
        }
    }

    private void OnDisable() => ResetVisuals();

    public void Play(HitEffectData data)
    {
        if (_renderer == null) return;

        // 데이터가 없으면 기본값 사용 (확장성을 위해)
        _duration = data.flashDuration > 0 ? data.flashDuration : 0.2f;
        _timer = _duration;
        _targetColor = defaultFlashColor * 1.5f; // 강도

        _isPlaying = true;
        UpdateColor(1f); // 시작하자마자 적용
    }

    private void Update()
    {
        if (!_isPlaying) return;

        _timer -= Time.deltaTime;
        float t = Mathf.Clamp01(_timer / _duration);

        UpdateColor(t);

        if (_timer <= 0f)
        {
            ResetVisuals();
        }
    }

    private void UpdateColor(float t)
    {
        if (_renderer == null) return;

        Color color = Color.Lerp(_originalEmissionColor, _targetColor, t);

        _renderer.GetPropertyBlock(_propBlock);
        _propBlock.SetColor(EmissionColorID, color);
        _renderer.SetPropertyBlock(_propBlock);
    }

    private void ResetVisuals()
    {
        _isPlaying = false;
        if (_renderer == null) return;

        _renderer.GetPropertyBlock(_propBlock);
        _propBlock.SetColor(EmissionColorID, _originalEmissionColor);
        _renderer.SetPropertyBlock(_propBlock);
    }
}