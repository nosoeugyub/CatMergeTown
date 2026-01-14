using UnityEngine;
using UnityEngine.AI;
using static GlobalEnum;


public class HitFeedBack : MonoBehaviour, IHitEffectReceiver
{
    [Header("Anchors")]
    [SerializeField] private Transform headAnchor;
    [SerializeField] private Transform centerAnchor;

    [Header("KnockBack Settings")]
    [SerializeField] private Rigidbody rb;
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private float knockBackForce = 10f;
    [SerializeField] private float knockBackDuration = 0.5f;

    [Header("Flash Settings")]
    [SerializeField] private Renderer _renderer;
    [SerializeField] private Color flashColor = Color.white;
    [SerializeField] private float flashDuration = 0.1f;

    HitEffectPriority _currentPriority;

    // 내부 로직용 변수
    private MaterialPropertyBlock propertyBlock;
    private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");
    private Color originalEmissionColor;

    // 타이머 및 상태 플래그
    private float currentFlashTimer = 0f;
    private float currentKnockBackTimer = 0f;

    private bool isFlashing = false;
    private bool isKnockedBack = false;

    private void Awake()
    {
        // 컴포넌트 캐싱 (없으면 가져오기)
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (agent == null) agent = GetComponent<NavMeshAgent>();

        propertyBlock = new MaterialPropertyBlock();

        // 렌더러 및 색상 초기화
        if (_renderer != null)
        {
            _renderer.GetPropertyBlock(propertyBlock);
            if (propertyBlock.HasProperty(EmissionColorID))
            {
                originalEmissionColor = propertyBlock.GetColor(EmissionColorID);
            }
            else
            {
                originalEmissionColor = Color.black;
            }
        }
    }

    private void OnEnable()
    {
        ResetEffectState();
    }

    private void OnDisable()
    {
        ResetEffectState();
    }

    private void Update()
    {
        HandleFlashTimer();
        HandleKnockBackTimer();
    }

    //현재 피격 연출을 다시 출력해야할지 여부 결정(우선순위)
    private bool CanOverride(HitEffectPriority incoming)
    {
        return incoming >= _currentPriority;
    }

    // 외부에서 호출하는 피격 함수
    public void ApplyHitEffect(HitContext context)
    {
        ShowDamagePopUp(context.damage);

        //보여줄 이펙트의 우선도가 높을 시 넘어감
        if (!CanOverride(context.effectData.priority))
            return;

        knockBackForce = context.effectData.knockbackForce;
        knockBackDuration = context.effectData.knockbackDuration;


        // 1. 색상 효과 시작 (타이머 리셋)
        currentFlashTimer = flashDuration;
        if (!isFlashing)
        {
            ApplyFlashEffect();
            isFlashing = true;
        }

        // 2. 넉백 효과 시작 (타이머 리셋)
        currentKnockBackTimer = knockBackDuration;

        // 이미 넉백 중이라면 힘만 다시 가하고, 아니라면 상태 변경까지 수행
        if (!isKnockedBack)
        {
            ApplyKnockBack();
            isKnockedBack = true;
        }
        else
        {
            // 이미 넉백 상태라면 물리 힘만 다시 적용 (방향 갱신 등)
            ReApplyKnockBackForce();
        }

        //PopupTextPoolManager.Instance.SpawnText(da)


    }

    // --- 타이머 처리 로직 ---

    private void HandleFlashTimer()
    {
        if (isFlashing)
        {
            currentFlashTimer -= Time.deltaTime;

            // 진행률(0.0 ~ 1.0) 계산
            // 시간이 가득 차 있으면 1(FlashColor), 시간이 다 되면 0(OriginalColor)
            float lerpT = Mathf.Clamp01(currentFlashTimer / flashDuration);

            // 색상 보간: 원래 색(A)과 피격 색(B) 사이를 비율(T)만큼 섞음
            // * 1.5f는 기존 코드의 강도 유지
            Color targetFlashColor = flashColor * 1.5f;
            Color currentColor = Color.Lerp(originalEmissionColor, targetFlashColor, lerpT);

            // 매 프레임 색상 적용
            _renderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(EmissionColorID, currentColor);
            _renderer.SetPropertyBlock(propertyBlock);

            // 시간이 다 되면 종료 처리
            if (currentFlashTimer <= 0f)
            {
                FinishFlashEffect();
                isFlashing = false;
            }
        }
    }

    private void HandleKnockBackTimer()
    {
        if (isKnockedBack)
        {
            currentKnockBackTimer -= Time.deltaTime;

            if (currentKnockBackTimer <= 0f)
            {
                RemoveKnockBack();
                isKnockedBack = false;
            }
        }
    }

    // --- 효과 적용/해제 세부 로직 ---

    private void ApplyFlashEffect()
    {
        if (_renderer == null) return;

        _renderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(EmissionColorID, flashColor * 1.5f); // 발광 강도 조절
        _renderer.SetPropertyBlock(propertyBlock);
    }

    private void FinishFlashEffect()
    {
        if (_renderer == null) return;

        _renderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(EmissionColorID, originalEmissionColor); // 원래 색 복구
        _renderer.SetPropertyBlock(propertyBlock);
    }

    private void ApplyKnockBack()
    {
        if (agent != null) agent.enabled = false; // NavMeshAgent 끄기

        if (rb != null)
        {
            rb.isKinematic = false; // 물리 연산 켜기
            rb.velocity = Vector3.zero; // 기존 속도 초기화

            Vector3 knockbackDir = -transform.forward; // 뒤로 밀려남
            rb.AddForce(knockbackDir * knockBackForce, ForceMode.Impulse);
        }
    }

    // 연속 피격 시 힘을 다시 주는 함수
    private void ReApplyKnockBackForce()
    {
        if (rb != null && !rb.isKinematic)
        {
            rb.velocity = Vector3.zero; // 속도 초기화 후 다시 밀기 (선택 사항)
            Vector3 knockbackDir = -transform.forward;
            rb.AddForce(knockbackDir * knockBackForce, ForceMode.Impulse);
        }
    }

    private void RemoveKnockBack()
    {
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.isKinematic = true; // 물리 연산 끄기
        }

        // NavMesh 위로 복귀
        if (agent != null)
        {
            NavMeshHit hit;
            // 가장 가까운 NavMesh 위치 찾기
            if (NavMesh.SamplePosition(transform.position, out hit, 2.0f, NavMesh.AllAreas))
            {
                transform.position = hit.position; // 위치 보정
                agent.enabled = true;
                agent.Warp(hit.position);
            }
            else
            {
                // NavMesh를 못 찾았을 경우에 대한 예외 처리 (원래 위치로 돌리거나 그냥 활성화)
                agent.enabled = true;
            }
        }
    }

    // 상태 강제 초기화 (풀링 시 재사용을 위해 필수)
    private void ResetEffectState()
    {
        isFlashing = false;
        isKnockedBack = false;
        currentFlashTimer = 0f;
        currentKnockBackTimer = 0f;

        // 색상 복구
        if (_renderer != null)
        {
            _renderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(EmissionColorID, originalEmissionColor);
            _renderer.SetPropertyBlock(propertyBlock);
        }

        // 물리 상태 복구
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.velocity = Vector3.zero;
            }
            rb.isKinematic = true;
        }

        // Agent 복구
        if (agent != null)
        {
            agent.enabled = true;
            // 비활성화 상태였다가 켜질 때 위치가 튀는 것을 방지하기 위해 Warp 체크
            if (agent.isOnNavMesh)
            {
                agent.Warp(transform.position);
            }
        }
    }

    private void ShowDamagePopUp(int damage)
    {
        PopupTextPoolManager.Instance.SpawnText(damage.ToString(), GetAnchorPosition(HitAnchorType.Head), Color.white);
    }

    private Vector3 GetAnchorPosition(HitAnchorType type)
    {
        if (type == HitAnchorType.Head && headAnchor != null)
            return headAnchor.position;

        if (centerAnchor != null)
            return centerAnchor.position;

        // fallback
        return transform.position;
    }

}
