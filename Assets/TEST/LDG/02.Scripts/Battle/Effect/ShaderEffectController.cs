using System.Collections;
using UnityEngine;

public class ShaderEffectController : MonoBehaviour, IWeaponEffect
{
    [Header("Settings")]
    [SerializeField] private string propertyName = "_EmissionPower";
    [SerializeField] private float startValue = 0f;

    // 인터페이스를 통해 제어되므로 직렬화 필드보다는 내부 변수로 관리하거나,
    // 기본값(Default)으로만 활용합니다.
    [SerializeField] private float targetValue = 2.0f;
    
    [SerializeField] private float duration = 0.5f;
    [SerializeField] private float lifeTime = 0.5f;




    // 전달받은 크기 값을 저장할 변수(현재는 x,y만 변환)
    private Vector3 _targetScale;




    private Renderer _renderer;
    private MaterialPropertyBlock _propBlock;
    private int _propertyID;
    private Coroutine _currentCoroutine;

    void Awake()
    {
        _renderer = GetComponent<Renderer>();
        _propBlock = new MaterialPropertyBlock();
        _propertyID = Shader.PropertyToID(propertyName);

        // 초기값 적용
        ApplyValue(startValue);
    }

    // --- 인터페이스 구현부 ---

    public void InitEffect(float duration, float value)
    {
        this.duration = duration;
        this._targetScale = Vector3.one * value;
        _targetScale = new Vector3(_targetScale.x, _targetScale.y, transform.localScale.z);
        transform.localScale = _targetScale;
    }

    public void PlayEffect()
    {
        if (_currentCoroutine != null) StopCoroutine(_currentCoroutine);
        _currentCoroutine = StartCoroutine(AnimateProperty());
    }

    public void StopEffect()
    {
        if (_currentCoroutine != null) StopCoroutine(_currentCoroutine);
        ApplyValue(startValue); // 멈출 때는 초기값으로 복귀
        _currentCoroutine = null;
    }


    private void ApplyValue(float value)
    {
        if (_renderer == null) return;
        _renderer.GetPropertyBlock(_propBlock);
        _propBlock.SetFloat(_propertyID, value);
        _renderer.SetPropertyBlock(_propBlock);
    }

    private IEnumerator AnimateProperty()
    {
        float timer = 0f;

        // 1. Start -> Target (밝아짐)
        while (timer < lifeTime)
        {
            timer += Time.deltaTime;
            float t = timer / lifeTime;
            float currentValue = Mathf.Lerp(startValue, targetValue, t);

            ApplyValue(currentValue);
            yield return null;
        }

        // 2. 유지 (필요하다면) 혹은 즉시 복귀 로직
        // 여기서는 예시로 duration만큼 기다렸다가 꺼지는 로직 유지
        yield return new WaitForSeconds(duration);

        // 3. Reset (꺼짐)
        ApplyValue(startValue);
        _currentCoroutine = null;
    }
}
