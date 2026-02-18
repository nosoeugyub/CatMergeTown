using Cysharp.Threading.Tasks;
using System;
using System.Collections;
using System.Threading;
using UnityEngine;

// 역할: 폭발의 전체 생명주기(전조 -> 대기 -> 폭발)를 관리하는 '무기' 그 자체
public class ExplosiveDevice : MonoBehaviour
{
    public event Action OnExplosionFinished; // 폭발 완료 이벤트

    //[Header("Sequence Settings")]
    //public float fuseTime = 2.0f;
    //public bool destroyAfterExplosion = true;

    [Header("Modules")]
    [SerializeField] private ExplosionVisuals _visuals;
    [SerializeField] private ExplosionCaster _caster;

    private CancellationTokenSource _cancelSource;
    private bool _isActivated = false;
    private bool _isPaused = false;

    /// <summary>
    /// 시전자의 위치를 매개변수로 받습니다.
    /// </summary>
    /// <param name="owner"></param>
    public void Activate(Transform owner)
    {
        if (_isActivated) return;
        _isActivated = true;

        _cancelSource = new CancellationTokenSource();

        // 오브젝트가 파괴될 때(_cancelSource가 아니라 GameObject 자체가)를 대비해 링크드 토큰 생성
        var token = CancellationTokenSource.CreateLinkedTokenSource(
            _cancelSource.Token,
            this.GetCancellationTokenOnDestroy()
        ).Token;

        ExplosionSequence(token, owner).Forget();
    }
    public void Cancel()
    {
        if (!_isActivated) return;

        Debug.Log("폭탄 작동 취소!");

        // 1. 진행 중인 UniTask 강제 종료
        if (_cancelSource != null)
        {
            _cancelSource.Cancel();
            _cancelSource.Dispose();
            _cancelSource = null;
        }

        // 2. 시각 효과 정리 (장판 끄기)
        if (_visuals)
        {
            _visuals.HideWarning();
        }

        //// 3. 상태 초기화 (재사용 가능하도록)
        _isActivated = false;
        _isPaused = false;
    }

    public void SetExplosionDamage(float damage)
    {
        _caster.SetDamage(damage);
    }


    private async UniTaskVoid ExplosionSequence(CancellationToken token, Transform owner)
    {
        // 1. 전조 증상 시작
        _visuals.ShowWarning(owner, _caster.radius);

        float timer = 0f;

        try
        {
            // 2. 대기 루프
            while (timer < _visuals.warningDuration)
            {
                // 취소 요청이 들어왔는지 체크 (Cancel() 호출 시 여기서 예외 발생하며 점프)
                token.ThrowIfCancellationRequested();

                if (!_isPaused)
                {
                    timer += Time.deltaTime;
                }

                // 프레임 대기
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }
        }
        catch (OperationCanceledException)
        {
            // Cancel()이 호출되거나 오브젝트가 파괴되어 취소된 경우
            // 여기서 그냥 함수를 종료하면 됩니다.
            return;
        }

        // 3. 폭발 (취소되지 않고 끝까지 왔을 때만 실행)
        if (_visuals)
        {
            _visuals.HideWarning();
            _visuals.PlayExplosionEffect(owner.transform.position);
        }
        if (_caster) _caster.CastExplosion(owner.transform.position);

        OnExplosionFinished?.Invoke();
    }
}