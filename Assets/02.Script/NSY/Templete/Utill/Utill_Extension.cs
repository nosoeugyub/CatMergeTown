using Cysharp.Threading.Tasks;
using DG.Tweening;
using System;
using UnityEngine;

public static class Utill_Extension
{

    private static bool _isProduction = false;
    public static async UniTask Production(Transform sourceTransform, Transform targetTransform, Vector3 startHeight, Vector3 moneySize, float duration = 0.1f)
    {
        if (_isProduction) return;
        _isProduction = true;
        // 연출
        //var pool = ObjectPoolManager.Instance.GetPool<Transform>(PoolType.Money);
        var pool = ObjectPool.Instance.GetObjectFromPool(PoolType.MoneyObject.ToString());
        
        pool.transform.SetParent(targetTransform);
        pool.transform.SetLocalPositionAndRotation(startHeight, Quaternion.Euler(Vector3.up * 90f));
        
        pool.transform.localScale = moneySize;
        pool.SetActive(true);

        Vector3 destination = sourceTransform.position;
        DOVirtual.DelayedCall(duration * 0.75f, () => { _isProduction = false; });
        await pool.transform.MoveObject(destination, duration, () => ObjectPool.Instance.ReturnObjectToPool(pool));
    }

    public static async UniTask MoveObject(this Transform moveTf, Vector3 destPos, float duration, Action onComplete)
    {
        Vector3 startPos = moveTf.position;
        float distance = Vector3.Distance(startPos, destPos);
        float maxHeight = (distance > 1) ? distance * 0.5f : 1f; // 최대 높이를 거리의 반으로 설정
        Vector3 _pos = CalculateMidpoint(startPos, destPos, maxHeight);

        UniTaskCompletionSource completionSource = new UniTaskCompletionSource();
        Tween moveTween = moveTf.DOPath(new Vector3[] { startPos, _pos, destPos }, duration, PathType.CatmullRom, PathMode.Full3D).SetEase(Ease.Linear)
            .OnComplete(() =>
            {
                moveTf.position = destPos;
                completionSource.TrySetResult();
            });

        await completionSource.Task;

        onComplete?.Invoke();

        Vector3 CalculateMidpoint(Vector3 start, Vector3 end, float height)
        {
            return (start + end) / 2 + Vector3.up * height;
        }
    }

    public static async UniTask MoveInRandomArc(this Transform moveTf, Transform destPos, bool pushToPool = false)
    {
        Vector3 startPos = moveTf.position;
        float m_speed = 2; // 미사일 속도.
        float m_distanceFromStart = 4f; // 시작 지점을 기준으로 얼마나 꺾일지.
        float m_distanceFromEnd = 1f; // 도착 지점을 기준으로 얼마나 꺾일지.

        Vector3[] m_points = new Vector3[4];
        float m_timerMax = 0;
        float m_timerCurrent = 0;

        // 끝에 도착할 시간을 랜덤으로 줌.
        m_timerMax = UnityEngine.Random.Range(0.8f, 1.0f);

        // 시작 지점.
        m_points[0] = startPos;

        // 시작 지점을 기준으로 랜덤 포인트 지정.
        m_points[1] = startPos +
            (m_distanceFromStart * UnityEngine.Random.Range(-0.25f, 0.25f) * moveTf.right) + // X (좌, 우 전체)
            (m_distanceFromStart * UnityEngine.Random.Range(0.5f, 0.75f) * moveTf.up) + // Y (아래쪽 조금, 위쪽 전체)
            (m_distanceFromStart * UnityEngine.Random.Range(-0.25f, 0.25f) * moveTf.forward); // Z (뒤 쪽만)

        // 도착 지점을 기준으로 랜덤 포인트 지정.
        m_points[2] = (destPos.position + (Vector3.up * 0.5f)) +
            (m_distanceFromEnd * UnityEngine.Random.Range(-0.25f, 0.25f) * moveTf.right) + // X (좌, 우 전체)
            (m_distanceFromEnd * UnityEngine.Random.Range(0.25f, 1f) * moveTf.up) + // Y (위, 아래 전체)
            (m_distanceFromEnd * UnityEngine.Random.Range(-0.25f, 0.25f) * moveTf.forward); // Z (앞 쪽만)


        moveTf.position = startPos;

        while (m_timerCurrent <= m_timerMax)
        {
            if (moveTf == null || destPos == null)
            {
                ObjectPool.Instance.ReturnObjectToPool(moveTf.gameObject);
                return;
            }
            // 도착 지점.
            m_points[3] = (destPos.position + (Vector3.up * 0.5f));

            // 경과 시간 계산.
            m_timerCurrent += Time.deltaTime * m_speed;

            // 베지어 곡선으로 X,Y,Z 좌표 얻기.
            moveTf.position = new Vector3(
                CubicBezierCurve(m_timerCurrent, m_timerMax, m_points[0].x, m_points[1].x, m_points[2].x, m_points[3].x),
                CubicBezierCurve(m_timerCurrent, m_timerMax, m_points[0].y, m_points[1].y, m_points[2].y, m_points[3].y),
                CubicBezierCurve(m_timerCurrent, m_timerMax, m_points[0].z, m_points[1].z, m_points[2].z, m_points[3].z)
            );

            Vector3 direction = new Vector3(
                CubicBezierCurveDerivative(m_points[0].x, m_points[1].x, m_points[2].x, m_points[3].x, m_timerCurrent),
                CubicBezierCurveDerivative(m_points[0].y, m_points[1].y, m_points[2].y, m_points[3].y, m_timerCurrent),
                CubicBezierCurveDerivative(m_points[0].z, m_points[1].z, m_points[2].z, m_points[3].z, m_timerCurrent)
            ).normalized;

            moveTf.rotation = Quaternion.LookRotation(direction);

            await UniTask.NextFrame();
        }

        Vibration.Vibrate();

        if (pushToPool)
        {
            ObjectPool.Instance.ReturnObjectToPool(moveTf.gameObject);
        }

        float CubicBezierCurveDerivative(float a, float b, float c, float d, float t)
        {
            return 3f * (1f - t) * (1f - t) * (b - a) +
                   6f * (1f - t) * t * (c - b) +
                   3f * t * t * (d - c);
        }
    }

    static float CubicBezierCurve(float m_timerCurrent, float m_timerMax, float a, float b, float c, float d)
    {
        float t = m_timerCurrent / m_timerMax; // (현재 경과 시간 / 최대 시간)

        float ab = Mathf.Lerp(a, b, t);
        float bc = Mathf.Lerp(b, c, t);
        float cd = Mathf.Lerp(c, d, t);

        float abbc = Mathf.Lerp(ab, bc, t);
        float bccd = Mathf.Lerp(bc, cd, t);

        return Mathf.Lerp(abbc, bccd, t);
    }
}
