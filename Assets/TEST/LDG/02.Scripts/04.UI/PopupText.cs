using Cysharp.Threading.Tasks;
using System.Threading;
using TMPro;
using UnityEngine;

using static Utill_Standard;


public class PopupText : MonoBehaviour
{
    // 텍스트 풀 매니저에서 전달받을 변수들
    private Camera _cachedCamera;
    private Vector3 _spawnWorldPos; // 몬스터의 기준 위치

    // 컴포넌트
    private TMP_Text popup;
    private RectTransform _rectTransform;

    // --- [메이플 스타일 설정] ---
    [Header("Animation Settings")]
    [SerializeField] private float lifeTime = 0.8f;      // 텍스트 생존 시간

    // [변경] 계속 위로 떠오르는 Speed 대신, 초반에 살짝 튀어오르는 높이 곡선 사용
    [SerializeField]
    private AnimationCurve heightCurve = new AnimationCurve(
        new Keyframe(0f, 0f),      // 시작점
        new Keyframe(0.2f, 0.3f),  // 0.2초에 살짝 위로 튐 (Pop)
        new Keyframe(0.4f, 0f),    // 다시 원래 스택 위치로 돌아옴 (Settle)
        new Keyframe(1.0f, 0f)     // 유지
    );

    // 통통 튀는 스케일 곡선
    [SerializeField]
    private AnimationCurve scaleCurve = new AnimationCurve(
        new Keyframe(0f, 0.5f),
        new Keyframe(0.15f, 1.3f), // 1.5 -> 1.3 살짝 조정 (너무 크면 겹침)
        new Keyframe(0.3f, 1.0f),
        new Keyframe(1.0f, 1.0f)
    );

    // 여러 발 맞았을 때 겹치지 않게 하는 간격 (Y축 간격을 확실히 줌)
    private readonly Vector3 stackOffsetGap = new Vector3(0.05f, 0.7f, 0f);

    private Vector3 _currentStackOffset; // 이 텍스트 고유의 오프셋

    private void Awake()
    {
        popup = GetComponent<TMP_Text>();
        _rectTransform = GetComponent<RectTransform>();
        popup.text = null;
    }

    public void Show(string content, Vector3 worldPos, Color color, Camera cam, int hitIndex = -1)
    {
        _cachedCamera = cam;
        _spawnWorldPos = worldPos;

        popup.text = content;
        popup.color = color;
        popup.alpha = 1f;
        popup.enabled = true;

        if(hitIndex > -1)
        {
            // 인덱스에 따른 위치 오프셋 계산 (차곡차곡 쌓이는 위치)
            int cycleIndex = hitIndex % 10; //나머지연산이라 0 => 10, 1=> 9, 2=>8 이렇게 배치가 됩니다
            _currentStackOffset = new Vector3(cycleIndex * stackOffsetGap.x, cycleIndex * stackOffsetGap.y, 0);
        }
        else
        {
            _currentStackOffset = vector3zero; //데미지가 아닌 다른 방식의 텍스트는 다른 연출이 필요할듯함
        }
            
        // 가장 최근 데미지가 맨 앞에 보이도록 설정
        _rectTransform.SetAsLastSibling();

        ProcessAnimation(this.GetCancellationTokenOnDestroy()).Forget();
    }

    private void Hide()
    {
        // 초기화 로직
    }

    private async UniTaskVoid ProcessAnimation(CancellationToken token)
    {
        float timer = 0f;

        // 초기 설정
        _rectTransform.localScale = Vector3.one * scaleCurve.Evaluate(0);

        while (timer < lifeTime)
        {
            if (token.IsCancellationRequested) return;

            timer += Time.deltaTime;
            float progress = timer / lifeTime;

            // 1. [위치 계산] - 흐르지 않고 고정된 스택 위치에 꽂힘
            // _spawnWorldPos(몬스터) + _currentStackOffset(내 자리) + heightCurve(등장 연출)
            Vector3 finalWorldPos = _spawnWorldPos + _currentStackOffset;

            // 높이 곡선을 적용하여 "툭" 튀어올랐다 제자리에 착지하는 느낌 구현
            // 지속적으로 상승하는 floatSpeed * progress 로직은 제거함
            finalWorldPos.y += heightCurve.Evaluate(progress);

            Vector3 screenPos = _cachedCamera.WorldToScreenPoint(finalWorldPos);

            if (screenPos.z < 0)
            {
                ReturnToPool();
                return;
            }

            _rectTransform.position = screenPos;

            // 2. [스케일 애니메이션]
            float currentScale = scaleCurve.Evaluate(progress);
            _rectTransform.localScale = Vector3.one * currentScale;

            // 3. [알파값 페이드 아웃]
            if (progress > 0.7f)
            {
                float fadeProgress = (progress - 0.7f) / 0.3f;
                popup.alpha = Mathf.Lerp(1f, 0f, fadeProgress);
            }
            else
            {
                popup.alpha = 1f;
            }

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        ReturnToPool();
    }

    private void ReturnToPool()
    {
        Hide();
        PopupTextPoolManager.Instance.ReturnToPool(this);
    }
}