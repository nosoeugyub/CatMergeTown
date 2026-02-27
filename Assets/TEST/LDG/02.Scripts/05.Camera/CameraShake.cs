using Cinemachine;
using System.Collections.Generic;
using UnityEngine;
using static GlobalEnum;

public class CameraShake : MonoBehaviour
{
    private CinemachineImpulseSource impulseSource;

    [Header("Settings")]
    [SerializeField] private float maxRange = 20f; // 흔들림 감지 최대 거리

    // FreeLook Rig(Dist 4.4) & FOV 60에 최적화된 우선순위별 최대 강도(Cap)
    private Dictionary<ShakePriority, float> priorityCaps = new Dictionary<ShakePriority, float>
    {
        { ShakePriority.Low, 0.15f },           // 일반 타격 (매우 미세)
        { ShakePriority.Medium, 0.5f },        // 주요 스킬 (확실한 피드백)
        { ShakePriority.High, 1.2f },          // 피격 및 대형 폭발 (위기감)
        { ShakePriority.Environmental, 2.5f }   // 환경 연출 (화면 전체 흔들림)
    };

    private ShakePriority currentPriority = ShakePriority.None;
    private float currentIntensity = 0f;
    private float currentDuration = 0f;

    private void Awake()
    {
        if (impulseSource == null)
            impulseSource = GetComponent<CinemachineImpulseSource>();
    }

    private void OnEnable()
    {
        BattleEventBus.Instance.Subscribe<CameraShakeEvent>(RequestShake);
    }

    private void OnDisable()
    {
        BattleEventBus.Instance.Unsubscribe<CameraShakeEvent>(RequestShake);
    }

    private void Update()
    {
        if (currentDuration > 0f)
        {
            currentDuration -= Time.deltaTime;
            if (currentDuration <= 0f)
            {
                ResetShakeState();
            }
        }
    }

    private void RequestShake(CameraShakeEvent shakeEvent)
    {
        float finalIntensity = shakeEvent.intensity;

        // 1. 거리 체크 및 감쇄 (환경 이벤트 제외)
        if (shakeEvent.priority != ShakePriority.Environmental)
        {
            float sqrDist = (transform.position - shakeEvent.senderPos).sqrMagnitude;
            float maxRangeSq = maxRange * maxRange;

            if (sqrDist > maxRangeSq) return;

            // 선형 감쇄 계산
            float distancePercent = Mathf.Sqrt(sqrDist) / maxRange;
            float attenuation = Mathf.Clamp01(1f - distancePercent);
            finalIntensity *= attenuation;

            if (finalIntensity < 0.01f) return;
        }

        // 2. 글로벌 강도 설정 적용 (옵션 메뉴 연동)
        float globalMultiplier = PlayerPrefs.GetFloat("GlobalShakeMultiplier", 1f);
        finalIntensity *= globalMultiplier;

        // 3. 우선순위 및 중첩 로직
        if (shakeEvent.priority > currentPriority)
        {
            // 더 높은 우선순위: 즉시 교체
            ApplyShake(shakeEvent.priority, finalIntensity, shakeEvent.duration);
        }
        else if (shakeEvent.priority == currentPriority && currentPriority != ShakePriority.None)
        {
            // 동일 우선순위: 가중치 중첩 (기존 강도 + 새 강도의 25%)
            float stackedIntensity = currentIntensity + (finalIntensity * 0.25f);

            // 해당 우선순위의 하드 캡 적용
            float cappedIntensity = Mathf.Min(stackedIntensity, priorityCaps[shakeEvent.priority]);

            // 지속 시간은 둘 중 긴 것을 선택하여 갱신
            float newDuration = Mathf.Max(currentDuration, shakeEvent.duration);

            ApplyShake(currentPriority, cappedIntensity, newDuration);
        }
    }

    private void ApplyShake(ShakePriority priority, float intensity, float duration)
    {
        // 최후의 보루: 전체 시스템의 안전을 위해 하드 캡 재확인
        float cap = priorityCaps.ContainsKey(priority) ? priorityCaps[priority] : 0.5f;
        intensity = Mathf.Min(intensity, cap);

        currentPriority = priority;
        currentIntensity = intensity;
        currentDuration = duration;

        GenerateImpulse(intensity, duration);
    }

    private void GenerateImpulse(float intensity, float duration)
    {
        if (impulseSource == null) return;

        // 뱀서류 타격감 최적화: 수직(Down) 방향으로 힘을 실어 묵직함 표현
        // 방향성이 들어가야 '정직한' 흔들림에서 벗어납니다.
        impulseSource.m_ImpulseDefinition.m_AmplitudeGain = intensity;
        impulseSource.m_ImpulseDefinition.m_TimeEnvelope.m_SustainTime = duration;

        // 단순히 흔드는 게 아니라 하단으로 찍히는 충격파 발생
        impulseSource.GenerateImpulseWithVelocity(Vector3.down * intensity);
    }

    private void ResetShakeState()
    {
        currentPriority = ShakePriority.None;
        currentIntensity = 0f;
        currentDuration = 0f;
    }

    public void StopShake()
    {
        // 시네머신 리스너가 감지하는 모든 신호 즉시 중지
        ResetShakeState();
        // 참고: 시네머신 임펄스 자체를 즉시 멈추려면 카메라의 Listener를 제어해야 할 수도 있습니다.
    }
}