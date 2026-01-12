//using Cysharp.Threading.Tasks;
//using System;
//using System.Threading;
//using UnityEngine;
//using UnityEngine.AI;
//using DG.Tweening;

////공격 당한 몬스터에게 적용할 피격 효과에 대한 기능을 담고 있습니다.
//public class HitFeedBack : MonoBehaviour
//{
//    //KnockBack 관련

//    [SerializeField] private Rigidbody rb;
//    [SerializeField] private NavMeshAgent agent; //넉백시 잠시 비활성화
//    [SerializeField] private float knockBackForce = 10f;
//    [SerializeField] private float knockBackDuration = 0.5f; //지금은 일단 직접 적어주는데 나중에 적에 스테이터스에서 가져와서 사용해야 함

//    //Color 관련
//    [SerializeField] private Renderer _renderer; //색변환을 시킬 렌더러
//    [SerializeField] private Color flashColor = Color.white; //어떤 색으로 변환 시킬 건지
//    [SerializeField] private float flashDuration = 0.1f; //색 변환시킬 시간

//    private MaterialPropertyBlock propertyBlock; //메테리얼 자체 변경이 아닌 추가 데이터만 다르게 설정하기 위한 MPB

//    private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");
//    private Color originalEmissionColor;

//    private bool isEffect = false; //이펙트가 적용중이라면 true 아니라면 false

//    private CancellationTokenSource canceltokenSource; //작업 취소 토큰소스


//    private void Awake()
//    {
//        rb = GetComponent<Rigidbody>();
//        agent = GetComponent<NavMeshAgent>();
//        propertyBlock = new MaterialPropertyBlock();

//        _renderer.GetPropertyBlock(propertyBlock);

//        if(propertyBlock.HasProperty(EmissionColorID))
//        {
//            originalEmissionColor = propertyBlock.GetColor(EmissionColorID);
//        }
//        else
//        {
//            originalEmissionColor = Color.black;
//        }

//    }

//    private void OnEnable()
//    {
//        ResetEffectState();
//    }

//    private void OnDisable()
//    {
//        StopEffectState();
//    }

//    public void OnHit()
//    {
//        StopEffectState();
//        canceltokenSource = new CancellationTokenSource();
//        HitEffect().Forget();
//    }

//    //색상 변환
//    private void ApplyFlashEffect()
//    {
//        _renderer.GetPropertyBlock(propertyBlock);
//        propertyBlock.SetColor(EmissionColorID, flashColor * 1.5f);
//        _renderer.SetPropertyBlock(propertyBlock);
//    }
//    private void FinishFlashEffect()
//    {
//        //색 원상복구
//        propertyBlock.SetColor(EmissionColorID, Color.black);
//        _renderer.SetPropertyBlock(propertyBlock);
//    }


//    //넉백
//    private void ApplyKnockBack()
//    {
//        agent.enabled = false;
//        rb.velocity = Vector3.zero;
//        rb.isKinematic = false;
//        Vector3 knockbackDir = -transform.forward;
//        rb.AddForce(knockbackDir * knockBackForce, ForceMode.Impulse);
//    }

//    private void RemoveKnockBack()
//    {
//        //Debug.Log("효과 종료");
//        rb.velocity = Vector3.zero;
//        rb.isKinematic = true;

//        //네비매쉬 활성화 전 위치 보정
//        NavMeshHit hit;
//        if(NavMesh.SamplePosition(transform.position, out hit, 1f, NavMesh.AllAreas))
//        {
//            //Debug.Log("효과 발동");
//            transform.position = hit.position;
//            agent.enabled = true;
//            agent.Warp(hit.position);
//        }
//    }


//    private async UniTaskVoid HitEffect()
//    {
//        isEffect = true;

//        //색변환
//        ApplyFlashEffect();

//        //넉백(현재 바라보고 있는 방향의 역방향으로 밀침)
//        ApplyKnockBack();


//        UniTask colorTask = UniTask.Delay(TimeSpan.FromSeconds(flashDuration), cancellationToken: canceltokenSource.Token).ContinueWith(() => FinishFlashEffect());
//        UniTask knockbackTask = UniTask.Delay(TimeSpan.FromSeconds(knockBackDuration), cancellationToken: canceltokenSource.Token);

//        await UniTask.WhenAll(colorTask, knockbackTask);

//        //넉백 상태 해제
//        RemoveKnockBack();

//        isEffect = false;


//    }

//    // 상태를 초기화하는 메서드 분리
//    private void ResetEffectState()
//    {
//        if(canceltokenSource != null)
//        {
//            canceltokenSource.Cancel();
//            canceltokenSource.Dispose(); //혹여나 토큰소스가 null상태가 아니라면 해제
//            canceltokenSource = null;
//        }


//        canceltokenSource = new CancellationTokenSource(); //토큰 다시 생성

//        // 플래그 초기화
//        isEffect = false;

//        // 2. 물리/NavMesh 상태 강제 복구 (풀링 문제 해결의 핵심)
//        if (rb != null)
//        {
//            rb.velocity = Vector3.zero;
//            rb.isKinematic = true; // NavMesh가 다시 제어하도록
//        }

//        if (agent != null)
//        {
//            agent.enabled = true;
//            // 안전하게 현재 위치로 워프 (NavMesh 위에 있다면)
//            if (agent.isOnNavMesh)
//            {
//                agent.Warp(transform.position);
//            }
//        }


//        // 색상 강제 원상복구
//        // (Renderer가 null이 아닌지 체크는 Awake 이후 실행 보장된다면 생략 가능하지만 안전을 위해)
//        if (_renderer != null && propertyBlock != null)
//        {
//            propertyBlock.SetColor(EmissionColorID, originalEmissionColor);
//            _renderer.SetPropertyBlock(propertyBlock);
//        }
//    }

//    //비활성화 될시 적용된 토큰소스를 제거 및 색을 원래대로 원상 복구 시켜줍니다.
//    private void StopEffectState()
//    {
//        if (canceltokenSource != null)
//        {
//            canceltokenSource.Cancel();
//            canceltokenSource.Dispose();
//            canceltokenSource = null;
//        }

//        isEffect = false;

//        if (_renderer != null && propertyBlock != null)
//        {
//            propertyBlock.SetColor(EmissionColorID, originalEmissionColor);
//            _renderer.SetPropertyBlock(propertyBlock);
//        }

//    }
//}


using UnityEngine;
using UnityEngine.AI;

public class HitFeedBack : MonoBehaviour
{
    [Header("KnockBack Settings")]
    [SerializeField] private Rigidbody rb;
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private float knockBackForce = 10f;
    [SerializeField] private float knockBackDuration = 0.5f;

    [Header("Flash Settings")]
    [SerializeField] private Renderer _renderer;
    [SerializeField] private Color flashColor = Color.white;
    [SerializeField] private float flashDuration = 0.1f;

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

    // 외부에서 호출하는 피격 함수
    public void OnHit()
    {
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
}
