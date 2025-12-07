using Cysharp.Threading.Tasks;
using System.Threading;
using TMPro;
using UnityEngine;

public class PopupText : MonoBehaviour
{
    //텍스트 풀 매니저에서 전달받을 변수들
    private Camera _cachedCamera; // 매니저에게 받아올 카메라
    private Vector3 _spawnWorldPos; // 텍스트가 생성된 실제 월드 좌표

    //TMP텍스트 + RectTransform
    private TMP_Text popup;
    private string content;

    private RectTransform _rectTransform;

    //출력될 시간(타이머)
    private float currentTime = 0f;
    private const float lifeTime = 1f; //출력될 시간 서서히 페이드 아웃됨

    //위로 흐르는 속도
    private const float flowSpeed = 2f;

    private void Awake()
    {
        popup = GetComponent<TMP_Text>();
        popup.text = null;
        _rectTransform = GetComponent<RectTransform>();
    }

    //어떤 텍스트를 어디에 띄울 건지에 대한 정보를 받습니다.
    public void Show(string content, Vector3 worldPos, Color color, Camera cam)
    {
        _cachedCamera = cam;
        _spawnWorldPos = worldPos; // 몬스터 머리 위 좌표 저장
        
        popup.text = content;
        popup.color = color;
        popup.alpha = 1f;
        popup.enabled = true; // 렌더링 켜기

        ProcessAnimation(this.GetCancellationTokenOnDestroy()).Forget();
    }

private void Hide()
    {
        //popup.text = null;
    }

    private async UniTaskVoid ProcessAnimation(CancellationToken token)
    {
        float currentTime = 0f;
        Vector3 offset = Vector3.zero;

        while (currentTime < lifeTime)
        {
            // 토큰 취소 요청 확인 (안전장치)
            if (token.IsCancellationRequested) return;

            currentTime += Time.deltaTime;

            Vector3 currentWorldPos = _spawnWorldPos + offset;
            Vector3 screenPos = _cachedCamera.WorldToScreenPoint(currentWorldPos);

            //현재 카메라상에서 스크린에 띄워지는지 안띄워지는 지 체크 후 위치 동기화 또는 종료시킴
            if (screenPos.z < 0)
            {
                ReturnToPool();
                return;
            }
            else
            {
                _rectTransform.anchoredPosition = screenPos; // 위치 적용
            }

            offset.y += flowSpeed * Time.deltaTime;

            // 알파값 조정 (Lerp)
            popup.alpha = Mathf.Lerp(1, 0, currentTime / lifeTime);

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        // 시간이 다 되면 반환
        ReturnToPool();
    }







    private void ReturnToPool()
    {
        Hide();
        PopupTextPoolManager.Instance.ReturnToPool(this);
    }


}