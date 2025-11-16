using ALBUSDEV;
using Cysharp.Threading.Tasks;
using DG.Tweening; // UniTask에서 DOTween을 await하려면 필요
using System;
using System.Collections;
using System.Collections.Generic; // List<T>를 위해 추가
using UnityEngine;
using UnityEngine.UI;

public static class Utill_Tween
{
    /// <summary>
    /// [월드 좌표 기준] 오브젝트를 특정 월드 위치로 점프시킵니다.
    /// </summary>
    public static IEnumerator AnimateWorldJump(GameObject itemToMove, Vector3 endPosition, float duration = 0.5f, float jumpPower = 1.0f, Action onComplete = null)
    {
        if (itemToMove == null) yield break;

        Sequence tween = itemToMove.transform.DOJump(endPosition, jumpPower, 1, duration)
          .SetEase(Ease.OutQuad);

        yield return tween.WaitForCompletion();
        onComplete?.Invoke();
    }

    /// <summary>
    /// [로컬 좌표 기준] 오브젝트를 부모를 기준으로 한 특정 로컬 위치로 점프시킵니다.
    /// </summary>
    public static IEnumerator AnimateLocalJump(GameObject itemToMove, Vector3 endLocalPosition, float duration = 0.5f, float jumpPower = 1.0f, Action onComplete = null)
    {
        if (itemToMove == null) yield break;

        Sequence tween = itemToMove.transform.DOLocalJump(endLocalPosition, jumpPower, 1, duration)
          .SetEase(Ease.OutQuad);

        yield return tween.WaitForCompletion();
        onComplete?.Invoke();
    }

    /// <summary>
    /// [수정] 연출이 끝난 후 실행될 onComplete 콜백(Action)을 받습니다.
    /// </summary>
    public static async UniTask FlyToMoneyIcon(int amount, Transform parentsPos, Transform startPos, Transform EndPos, string flyObjectKey , Action onComplete = null)
    {
        // FlyToTarget에게 onComplete 콜백을 그대로 전달합니다.
        await FlyToTarget(flyObjectKey, amount, parentsPos ,startPos, EndPos, false, onComplete);
    }

    private static async UniTask FlyToTarget(
     string flyObjectKey,
     int amount,
     Transform parentsPos,
     Transform startTrf,
     Transform endTrf,
     bool worldSpace = false,
          Action onComplete = null) // [수정] onComplete 콜백 파라미터 추가
    {
        float timer = 0f;
        int flyObjectCount = amount;

        if (flyObjectKey == "")
        {
            Debug.LogError($":::: 해당 재화 타입은 존재하지 않습니다({flyObjectKey})");
            return;
        }

        Vector3 startPos = startTrf.position;
        if (worldSpace == true)
        {
            startPos = Camera.main.WorldToScreenPoint(startTrf.position);
        }

        // 모든 애니메이션(UniTask) 작업을 저장할 리스트 생성
        var tasks = new List<UniTask>();

        for (int i = 0; i < flyObjectCount; i++)
        {
            // ( ... 기존 timer 대기 로직 ... )
            while (timer < 0.02f)
            {
                timer += Time.deltaTime;
                await UniTask.NextFrame();
            }
            timer = 0f;

            GameObject gObj = ObjectPool.Instance.GetObjectFromPool(Utill_String.UI_Money);
            gObj.transform.SetParent(parentsPos);
            var component = gObj.GetComponent<Image>();
            component.sprite = Utill_Standard.Get_SpriteNameIcon(flyObjectKey);
            gObj.transform.gameObject.SetActive(true);
            gObj.transform.localScale = Vector3.one * 1.25f;
            gObj.transform.position = startPos;

            // --- [핵심 수정] ---
            tasks.Add(gObj.transform.MoveInRandomArcUI(endTrf.transform, true));
        }
        // 생성된 모든 애니메이션(tasks)이 끝날 때까지 기다립니다.
        await UniTask.WhenAll(tasks);
        // 모든 애니메이션이 끝났으므로, onComplete 콜백을 실행합니다.
        onComplete?.Invoke();
    }


    /// <summary>
    /// (사용자 정의) 베지어 곡선 이동 함수
    /// </summary>
    public static async UniTask MoveInRandomArcUI(this Transform moveTf, Transform destTrf, bool pushToPool = false)
    {
        Vector3 startPos = moveTf.position;
        float m_speed = 1.5f; // 미사일 속도.
        float m_distanceFromStart = 50f; // 시작 지점을 기준으로 얼마나 꺾일지.

        Vector3[] m_points = new Vector3[4];
        float m_timerMax = 0;
        float m_timerCurrent = 0;

        // 끝에 도착할 시간을 랜덤으로 줌.
        m_timerMax = UnityEngine.Random.Range(0.8f, 1.5f);

        // 시작 지점.
        m_points[0] = startPos;

        // 시작 지점을 기준으로 랜덤 포인트 지정.
        m_points[1] = startPos +
      (m_distanceFromStart * UnityEngine.Random.Range(-4f, 4f) * moveTf.right) + // X (좌, 우 전체)
            (m_distanceFromStart * UnityEngine.Random.Range(-4f, 4f) * moveTf.up) + // Y (아래쪽 조금, 위쪽 전체)
            (Vector3.zero);

        m_points[2] = destTrf.position;

        moveTf.position = startPos;

        while (m_timerCurrent <= m_timerMax)
        {
            if (moveTf == null || destTrf == null)
            {
                ObjectPool.Instance.ReturnObjectToPool(moveTf.gameObject);
                return;
            }
            // 도착 지점.
            m_points[3] = (destTrf.position);

            // 경과 시간 계산.
            m_timerCurrent += Time.deltaTime * m_speed;

            // 베지어 곡선으로 X,Y,Z 좌표 얻기.
            moveTf.position = new Vector3(
        CubicBezierCurve(m_timerCurrent, m_timerMax, m_points[0].x, m_points[1].x, m_points[2].x, m_points[3].x),
        CubicBezierCurve(m_timerCurrent, m_timerMax, m_points[0].y, m_points[1].y, m_points[2].y, m_points[3].y),
        CubicBezierCurve(m_timerCurrent, m_timerMax, m_points[0].z, m_points[1].z, m_points[2].z, m_points[3].z)
      );

            await UniTask.NextFrame();
        }

        // Vibration.Vibrate();
        ChaScaleAnim(destTrf);

        if (pushToPool)
        {
            ObjectPool.Instance.ReturnObjectToPool(moveTf.gameObject);
        }
    }

    /// <summary>
    /// [신규] 3차 베지어 곡선 계산 (MoveInRandomArcUI가 사용)
    /// </summary>
    private static float CubicBezierCurve(float t, float maxT, float p0, float p1, float p2, float p3)
    {
        float u = 1.0f - (t / maxT);
        float tt = (t / maxT) * (t / maxT);
        float uu = u * u;
        float uuu = uu * u;
        float ttt = tt * (t / maxT);

        float p = uuu * p0; // (1-t)^3 * P0
        p += 3.0f * uu * (t / maxT) * p1; // 3 * (1-t)^2 * t * P1
        p += 3.0f * u * tt * p2; // 3 * (1-t) * t^2 * P2
        p += ttt * p3; // t^3 * P3

        return p;
    }

    /// <summary>
    /// [신규] 도착 시 타겟 스케일 애니메이션 (MoveInRandomArcUI가 사용)
    /// </summary>
    private static void ChaScaleAnim(Transform destTrf)
    {
        if (destTrf == null) return;

        // 이전에 실행 중인 Tween 모두 중단
        destTrf.DOKill();

        // 원래 크기로 리셋 (혹시 커져 있으면)
        destTrf.localScale = Vector3.one;

        // 새로운 펀치 트윈 시작
        destTrf.DOPunchScale(Vector3.one * 0.2f, 0.2f, 10, 1)
            .SetEase(Ease.OutQuad)
            .OnComplete(() => {
                destTrf.localScale = Vector3.one;
            });
    }
}

