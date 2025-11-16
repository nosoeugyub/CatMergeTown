using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TaskGauge : MonoBehaviour
{
    public Canvas _canvas;       // 게이지를 표시할 Canvas
     public Image _gaugeImage;    // 게이지 이미지 (fillAmount로 채움)

    public Camera _camera;                        // 메인 카메라 참조
    private Coroutine _coroutine;                  // 코루틴 핸들

    /// <summary>
    /// 게이지 초기화 및 시작
    /// </summary>
    /// <param name="second">게이지가 채워지는 시간 (초)</param>
    /// <param name="onComplete">게이지 완료 시 호출될 액션</param>
    public Coroutine Initialize(float second, Action onComplete, Transform paret = null, float yOffset = 3f)
    {
        //Debug.Log($":::: TaskGauge호출됨");
        // 카메라 캐싱, 없으면 로그 출력 후 종료
        if (_camera == null && !CameraCache.TryGetMain(out _camera))
        {
            Debug.LogError(":::: MainCamera is null");
            return null;
        }

        if (paret != null)
        {
            this.transform.SetParent(paret, false);
            this.transform.SetLocalPositionAndRotation(Vector3.up * yOffset, Quaternion.identity);
        }

        // 기존 코루틴이 있으면 중지
        if (_coroutine != null)
        {
            StopCoroutine(_coroutine);
            _coroutine = null;
        }
        StartOfGuage();

        // 게이지 업데이트 코루틴 시작
        _coroutine = StartCoroutine(Cor_UpdateCanvasRotation(second, onComplete));
        return _coroutine;
    }



    /// <summary>
    /// [🚀 신규] 게이지를 멈추고 fillAmount를 0으로 초기화합니다.
    /// </summary>
    public void ResetGauge()
    {
        // 1. 기존 코루틴이 있으면 중지
        if (_coroutine != null)
        {
            StopCoroutine(_coroutine);
            _coroutine = null;
        }

        // 2. 게이지 fillAmount를 0으로 리셋
        if (_gaugeImage != null)
        {
            _gaugeImage.fillAmount = 0f;
        }
    }


    /// <summary>
    /// 게이지 fillAmount를 시간에 맞춰 업데이트하고, Canvas가 카메라를 바라보도록 회전
    /// </summary>
    /// <param name="time">총 시간</param>
    private IEnumerator Cor_UpdateCanvasRotation(float time, Action OnComplete)
    {

        if (_camera == null || _canvas == null || _gaugeImage == null)
        {
            Debug.LogError(":::: camera or canvas or gaugeImage is null");
            yield break;
        }

        float elapsed = 0f;
        Transform canvasTransform = _canvas.transform;  // Transform 캐싱
        Transform cameraTransform = _camera.transform;  // Transform 캐싱

        while (elapsed < time)
        {
            elapsed += Time.deltaTime;
            _gaugeImage.fillAmount = Mathf.Clamp01(elapsed / time);  // 0~1로 클램프

            // 카메라 방향으로 Canvas 회전
            canvasTransform.rotation = Quaternion.LookRotation(cameraTransform.forward);

            yield return null;  // 다음 프레임까지 대기
        }

        // 마지막 보정
        _gaugeImage.fillAmount = 1f;
        OnComplete?.Invoke();  // 완료 콜백 호출

        EndOfGauge();
    }

    private void StartOfGuage()
    {
        this.gameObject.SetActive(true);
    }

    /// <summary>
    /// 게이지 완료 시 호출, 게임오브젝트 비활성화
    /// </summary>
    private void EndOfGauge()
    {
        
    }
}
