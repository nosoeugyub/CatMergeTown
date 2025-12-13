using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;
using UnityEngine.AI;

//공격 당한 몬스터에게 적용할 피격 효과에 대한 기능을 담고 있습니다.
public class HitFeedBack : MonoBehaviour
{
    //KnockBack 관련
    
    [SerializeField] private Rigidbody rb;
    [SerializeField] private NavMeshAgent agent; //넉백시 잠시 비활성화
    [SerializeField] private float knockBackForce = 10f;
    [SerializeField] private float knockBackDuration = 0.5f; //지금은 일단 직접 적어주는데 나중에 적에 스테이터스에서 가져와서 사용해야 함

    //Color 관련
    [SerializeField] private Renderer _renderer; //색변환을 시킬 렌더러
    [SerializeField] private Color flashColor = Color.white; //어떤 색으로 변환 시킬 건지
    [SerializeField] private float flashDuration = 0.1f; //색 변환시킬 시간

    private MaterialPropertyBlock propertyBlock; //메테리얼 자체 변경이 아닌 추가 데이터만 다르게 설정하기 위한 MPB

    private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");
    private Color originalEmissionColor;

    private bool isEffect = false; //이펙트가 적용중이라면 true 아니라면 false

    private CancellationTokenSource canceltokenSource; //작업 취소 토큰소스


    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        agent = GetComponent<NavMeshAgent>();
        propertyBlock = new MaterialPropertyBlock();

        _renderer.GetPropertyBlock(propertyBlock);

        if(propertyBlock.HasProperty(EmissionColorID))
        {
            originalEmissionColor = propertyBlock.GetColor(EmissionColorID);
        }
        else
        {
            originalEmissionColor = Color.black;
        }

    }

    private void OnEnable()
    {
        ResetEffectState();
    }

    private void OnDisable()
    {
        StopEffectState();
    }

    public void OnHit()
    {
        StopEffectState();
        canceltokenSource = new CancellationTokenSource();
        HitEffect().Forget();
    }

    //색상 변환
    private void ApplyFlashEffect()
    {
        _renderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(EmissionColorID, flashColor * 3);
        _renderer.SetPropertyBlock(propertyBlock);
    }
    private void FinishFlashEffect()
    {
        //색 원상복구
        propertyBlock.SetColor(EmissionColorID, Color.black);
        _renderer.SetPropertyBlock(propertyBlock);
    }
    

    //넉백
    private void ApplyKnockBack()
    {
        agent.enabled = false;
        rb.velocity = Vector3.zero;
        rb.isKinematic = false;
        Vector3 knockbackDir = -transform.forward;
        rb.AddForce(knockbackDir * knockBackForce, ForceMode.Impulse);
    }

    private void RemoveKnockBack()
    {
        //Debug.Log("효과 종료");
        rb.velocity = Vector3.zero;
        rb.isKinematic = true;

        //네비매쉬 활성화 전 위치 보정
        NavMeshHit hit;
        if(NavMesh.SamplePosition(transform.position, out hit, 1f, NavMesh.AllAreas))
        {
            //Debug.Log("효과 발동");
            transform.position = hit.position;
            agent.enabled = true;
            agent.Warp(hit.position);
        }
    }


    private async UniTaskVoid HitEffect()
    {
        isEffect = true;

        //색변환
        ApplyFlashEffect();

        //넉백(현재 바라보고 있는 방향의 역방향으로 밀침)
        ApplyKnockBack();


        UniTask colorTask = UniTask.Delay(TimeSpan.FromSeconds(flashDuration), cancellationToken: canceltokenSource.Token).ContinueWith(() => FinishFlashEffect());
        UniTask knockbackTask = UniTask.Delay(TimeSpan.FromSeconds(knockBackDuration), cancellationToken: canceltokenSource.Token);

        await UniTask.WhenAll(colorTask, knockbackTask);

        //넉백 상태 해제
        RemoveKnockBack();

        isEffect = false;

        
    }

    // 상태를 초기화하는 메서드 분리
    private void ResetEffectState()
    {
        if(canceltokenSource != null)
        {
            canceltokenSource.Cancel();
            canceltokenSource.Dispose(); //혹여나 토큰소스가 null상태가 아니라면 해제
            canceltokenSource = null;
        }
           

        canceltokenSource = new CancellationTokenSource(); //토큰 다시 생성

        // 플래그 초기화
        isEffect = false;

        // 2. 물리/NavMesh 상태 강제 복구 (풀링 문제 해결의 핵심)
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.isKinematic = true; // NavMesh가 다시 제어하도록
        }

        if (agent != null)
        {
            agent.enabled = true;
            // 안전하게 현재 위치로 워프 (NavMesh 위에 있다면)
            if (agent.isOnNavMesh)
            {
                agent.Warp(transform.position);
            }
        }


        // 색상 강제 원상복구
        // (Renderer가 null이 아닌지 체크는 Awake 이후 실행 보장된다면 생략 가능하지만 안전을 위해)
        if (_renderer != null && propertyBlock != null)
        {
            propertyBlock.SetColor(EmissionColorID, originalEmissionColor);
            _renderer.SetPropertyBlock(propertyBlock);
        }
    }

    //비활성화 될시 적용된 토큰소스를 제거 및 색을 원래대로 원상 복구 시켜줍니다.
    private void StopEffectState()
    {
        if (canceltokenSource != null)
        {
            canceltokenSource.Cancel();
            canceltokenSource.Dispose();
            canceltokenSource = null;
        }

        isEffect = false;

        if (_renderer != null && propertyBlock != null)
        {
            propertyBlock.SetColor(EmissionColorID, originalEmissionColor);
            _renderer.SetPropertyBlock(propertyBlock);
        }

    }
}



