using ALBUSDEV.Sound;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ALBUSDEV
{
    public static class ExtensionMethods
    {
        public static string GetFullException(this System.Exception e)
        {
            return $"{e.Message} \n{e.StackTrace}";
        }

        public static bool isCancel = false;

        public static void ResetTransform(this Transform tf, Transform parent = null)
        {
            tf.parent = parent;
            tf.localPosition = Vector3.zero;
            tf.localRotation = Quaternion.identity;
            tf.localScale = Vector3.one;
            tf.parent = null;
        }

        public static async UniTask MoveObject(this Transform moveTf, Vector3 destPos, Transform _parent, bool pushToPool = false, float duration = 0.2f)
        {
            Vector3 startPos = moveTf.position;
            float distance = Vector3.Distance(startPos, destPos);
            float maxHeight = (distance > 1) ? distance * 0.5f : 1f; // 최대 높이를 거리의 반으로 설정
            Vector3 _pos = CalculateMidpoint(startPos, destPos, maxHeight);

            UniTaskCompletionSource completionSource = new UniTaskCompletionSource();
            Tween moveTween = moveTf.DOPath(new Vector3[] { startPos, _pos, destPos }, duration, PathType.CatmullRom, PathMode.Full3D).SetEase(Ease.Linear)
                .OnComplete(() =>
                {
                    //Trigger에 돈 넣는거
                    moveTf.position = destPos;
                    moveTf.SetParent(_parent);

                    completionSource.TrySetResult();
                });

            await completionSource.Task;

            if (pushToPool)
            {
                ObjectPool.Instance.ReturnObjectToPool(moveTf.gameObject);
            }

            Vector3 CalculateMidpoint(Vector3 start, Vector3 end, float height)
            {
                return (start + end) / 2 + Vector3.up * height;
            }
        }

        public static async UniTask PutIntoStorage(this Transform moveTf, Vector3 destPos, float duration = 0.2f)
        {
            Vector3 startPos = moveTf.position;
            float distance = Vector3.Distance(startPos, destPos);
            float maxHeight = 2f; // 최대 높이를 거리의 반으로 설정
            Vector3 _pos = CalculateMidpoint(startPos, destPos, maxHeight);

            UniTaskCompletionSource completionSource = new UniTaskCompletionSource();
            Tween moveTween = moveTf.DOPath(new Vector3[] { startPos, _pos, destPos }, duration, PathType.CatmullRom, PathMode.Full3D).SetEase(Ease.Linear)
                .OnComplete(() =>
                {
                    moveTf.position = destPos;

                    completionSource.TrySetResult();
                });

            await completionSource.Task;

            Vector3 CalculateMidpoint(Vector3 start, Vector3 end, float height)
            {
                return (start + end) / 2 + Vector3.up * height;
            }
        }

        public static void LookRotation(this Transform rotationTf, Transform target, float duration)
        {
            // 목표와 현재 객체 간의 방향 벡터를 계산하고 y축만 사용해서 회전할 수 있도록 조정
            Vector3 targetPosition = new Vector3(target.position.x, rotationTf.position.y, target.position.z);

            // 목표 방향을 계산
            float targetAngle = Mathf.Atan2(targetPosition.x - rotationTf.position.x, targetPosition.z - rotationTf.position.z) * Mathf.Rad2Deg;

            // 현재 회전 각도를 구합니다.
            float currentAngle = rotationTf.eulerAngles.y;

            // 현재 각도와 목표 각도 사이의 차이를 구합니다.
            float angleDifference = Mathf.DeltaAngle(currentAngle, targetAngle);

            // 회전 각도를 부드럽게 이동
            rotationTf.DORotate(new Vector3(0, currentAngle + angleDifference, 0), duration, RotateMode.FastBeyond360)
                .SetEase(Ease.InOutSine); // 부드러운 이징 함수 사용
        }

        public static void WaitGauge(Transform targetTrf, float duration, Action onCompleteAction = null)
        {
            GameObject gauge = ObjectPool.Instance.GetObjectFromPool("TaskGauge");
            TaskGauge gaugeComponent = ObjectPool.Instance.FindComponent<TaskGauge>(gauge);
            gauge.transform.parent = targetTrf;
            gauge.transform.localPosition = Vector3.up * 2.2f;
            gauge.transform.localRotation = Quaternion.identity;
            gauge.transform.localScale = Vector3.one;
            gauge.SetActive(true);
            gaugeComponent.Initialize(duration, onCompleteAction);
        }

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

            Vibration.Vibrate();
            ChaScaleAnim(destTrf);

            if (pushToPool)
            {
                ObjectPool.Instance.ReturnObjectToPool(moveTf.gameObject);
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

        static void ChaScaleAnim(Transform destTrf)
        {
            Sequence sequence = DOTween.Sequence()
                    //.Append(Player.Instance.transform.DOScale(1f * 1.1f, 0.1f))
                    .Join(destTrf.DOScale(1f * 1.2f, 0.1f))
                    //.Append(Player.Instance.transform.DOScale(1f, 0.1f))
                    .Join(destTrf.DOScale(1f, 0.1f));
        }


        public static string EncodeToBase64(this string txt)
        {
            return Convert.ToBase64String(Encoding.Unicode.GetBytes(txt));
        }

        public static string DecodeFromBase64(this string base64)
        {
            return Encoding.Unicode.GetString(Convert.FromBase64String(base64));
        }

        public const string DefaultFormatForDateTime = "yyyy/MM/dd HH:mm:ss";

        public static DateTime ToDateTime(this string s,
                                          string format = DefaultFormatForDateTime,
                                          IFormatProvider provider = null,
                                          System.Globalization.DateTimeStyles style = System.Globalization.DateTimeStyles.None)
        {
            if (null == provider)
                provider = new System.Globalization.CultureInfo("en-US");

            if (true == DateTime.TryParseExact(s, format, provider, style, out var date))
                return date;

            return DateTime.MinValue;
        }

        public static string DateTimeToString(this DateTime t)
        {
            return t.ToString(DefaultFormatForDateTime, new System.Globalization.CultureInfo("en-US"));
        }


        public static string FormatSecondsToTimeString(float seconds)
        {
            // 음수일 경우 0초로 처리
            if (seconds < 0f) seconds = 0f;

            // TimeSpan을 사용하여 시:분:초 계산
            TimeSpan time = TimeSpan.FromSeconds(seconds);

            // 형식에 맞춰 문자열 반환 (예: "1:02:05")
            return string.Format("{0}:{1:D2}:{2:D2}", (int)time.TotalHours, time.Minutes, time.Seconds);
        }

        public static (int, int, int) FormatSecondsToSet(float seconds)
        {
            // 음수일 경우 0초로 처리
            if (seconds < 0f) seconds = 0f;

            // TimeSpan을 사용하여 시:분:초 계산
            TimeSpan time = TimeSpan.FromSeconds(seconds);

            // 데이터를 세트로 반환
            return ((int)time.TotalHours, time.Minutes, time.Seconds);
        }
    }
}