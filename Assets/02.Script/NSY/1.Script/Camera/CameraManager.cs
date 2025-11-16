using ALBUSDEV;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cinemachine;

public class CameraManager : Singleton<CameraManager>
{
    private enum CameraMoveState
    {
        None,           // 카메라 비활성화 상태
        MoveToTarget,   // 타겟 이동/복귀 카메라 활성화
        Wait,           // 대기 카메라 활성화
        Routine,        // 다수의 타겟 이동 카메라 활성화
        Dance,          // 춤 카메라 활성화

        // 줌 관련은 카메라 활성화가 아니고, PlayerFollowCam의 FollowOffset을 수정중인 상태임.
        ZoomOut,
        ZoomIn,
        ZoomReset,
    }

    // 카메라 설정, virtual camera(player사이드, move사이드 카메라 획득)
    public CameraSettings CameraSettings { get; set; }

    // 실질적으로 동작하는 virtual camera
    private CinemachineVirtualCamera _playerFollowCam;  // 플레이어만 바라봄
    private CinemachineVirtualCamera _moveCam;          // 이동 시 사용됨

    private GameObject _playerFollowCamObject;                  // PlayerCam의 줌 관련 기능을 위한 오브젝트
    private CinemachineTransposer _playerFollowCamTransposer;   // PlayerCame의 Transposer 값을 가져와야함

    private GameObject _moveCamObject;  // 특정 카메라 무빙에 사용되는 MoveCam 오브젝트

    private CameraMoveState _state; // 카메라가 중첩되어 사용되지 않도록 막기 위한 카메라 이동 상태

    public bool IsCameraReady => _state == CameraMoveState.None;    // 카메라 사용 가능 여부(None이면 사용 가능하다는 뜻)

    private Queue<IEnumerator> _cameraMoveQueue = new Queue<IEnumerator>(); // 카메라 무빙 입력을 큐로 처리하여 무빙 대기할 수 있도록 처리
    private bool _isRunningQueue = false; // queue가 실행되고 있는지 여부
    private bool _isZoomedOut;            // 줌아웃이 실행되고 있는지 여부

    // 줌인, 줌아웃 도중 다른 줌을 막기위한 변수
    public bool IsZoomProcessing { get; private set; } = false;

    private Vector3 _originalFollowOffset;
    private Vector3 _fullyZoomedOutOffset;
    [SerializeField] private float zoomOutDistance = 10f;
    [SerializeField] private float fullZoomDuration = 0.5f; // 전체 줌아웃 시간 (시작→끝)
    [SerializeField] private float fullResetDuration = 0.5f; // 전체 리셋 시간 (끝→시작)
    [SerializeField] private bool IsNeedHoldingMoveCam;
    void Start()
    {
        // CameraSetting 클래스로부터 캐싱된 virtual Camera 전달받음
        _playerFollowCam = CameraSettings.playerFollowCam;
        _moveCam = CameraSettings.moveCam;

        // 카메라 무빙에 필요한 변수들 설정
        _playerFollowCamObject = _playerFollowCam.gameObject;
        _moveCamObject = _moveCam.gameObject;
        _moveCam.LookAt = null;
        _playerFollowCamTransposer = _playerFollowCam.GetCinemachineComponent<CinemachineTransposer>();
        _originalFollowOffset = _playerFollowCamTransposer.m_FollowOffset;
        _fullyZoomedOutOffset = _originalFollowOffset + (-_playerFollowCam.transform.forward * zoomOutDistance);

        // 카메라 초기 상태는 None
        SetState(CameraMoveState.None);

        // PlayerCam 켜고 moveCam 끄기
        if (!IsNeedHoldingMoveCam)
            SetPlayerCamActive(true);
    }
    private void OnApplicationFocus(bool focus) // 앱이 백그라운드에서 돌아왔을때 카메라 복구
    {
        if (focus) ZoomReset();
    }
    // 카메라 이동 상태 설정
    private void SetState(CameraMoveState state)
    {
        _state = state;

        // 예외) 춤추기 중이면 연출 처리안함(PlayerMove가 섞이는 문제 발생했음)
        if (state == CameraMoveState.Dance) return;

        // 카메라 활성화 상태에 따라 다음 두가지가 처리됨
        bool isNone = _state == CameraMoveState.None;
        //_ = Player.Instance.PlayerMove(isNone);
        //if (ProductionManager.Instance.Arrow2DImage != null) ProductionManager.Instance.Arrow2DImage.enabled = isNone;
    }

    // 카메라 무빙 큐(Enqueue)
    private void EnqueueCameraRoutine(IEnumerator routine)
    {
        _cameraMoveQueue.Enqueue(routine);

        // 만약 큐가 활성화되어있지 않다면, 바로 Run
        if (!_isRunningQueue) StartCoroutine(RunCameraQueue());
    }

    // 무빙 큐 Dequeue처리
    private IEnumerator RunCameraQueue()
    {
        _isRunningQueue = true;

        while (_cameraMoveQueue.Count > 0)
        {
            if (!IsCameraReady) // 카메라가 활성화 중이라면 다시 검사
            {
                yield return null;
                continue;
            }

            var next = _cameraMoveQueue.Dequeue();
            yield return StartCoroutine(next);
        }

        _isRunningQueue = false;
    }


    // 카메라 무빙::정해진 시간동안 지켜보고 돌아오기
    // Cor_MoveCam 참조, (Facility Upgrade - TicketOffice, Area Unlock 등에 사용됨)
    public void MoveCamToTarget(Transform target, float duration = 1.5f, Action onCompleteAction = null)
    {
        EnqueueCameraRoutine(Cor_MoveCam(target, duration, onCompleteAction));
    }

    private IEnumerator Cor_MoveCam(Transform target, float duration, Action onCompleteAction)
    {
        SetState(CameraMoveState.MoveToTarget);

        ConfigureMoveCamTarget(target);
        SetPlayerCamActive(false);

        yield return new WaitForSeconds(duration);

        SetPlayerCamActive(true);
        onCompleteAction?.Invoke();
    }


    // 카메라 무빙::PlayerCam의 Follow Offset을 유지한 상태로 정해진 시간동안 지켜보고 돌아오기
    // Cor_MoveCamAddOffset 참조, (Tutorial, Worker Unlock/Upgrade 등에 사용됨)
    public void MoveCamToTargetAddOffset(Transform target, float moveDuration = 1.5f, float holdDuration = 1f, Action onCompleteAction = null)
    {
        EnqueueCameraRoutine(Cor_MoveCamAddOffset(target, moveDuration, holdDuration, onCompleteAction));
    }

    private IEnumerator Cor_MoveCamAddOffset(Transform target, float moveDuration, float holdDuration, Action onCompleteAction)
    {
        SetState(CameraMoveState.MoveToTarget);

        ConfigureMoveCamTarget(null);
        _moveCam.transform.SetPositionAndRotation(_playerFollowCam.transform.position, _playerFollowCam.transform.rotation);
        SetPlayerCamActive(false);

        Vector3 offset = _playerFollowCamTransposer.m_FollowOffset;
        Vector3 targetPos = target.position + offset;

        Vector3 startPos = _moveCam.transform.position;
        float elapsed = 0f;

        while (elapsed < moveDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / moveDuration);
            t = t < 0.5f ? 2 * t * t : -1 + (4 - 2 * t) * t;

            Vector3 dynamicTargetPos = target.position + offset;
            _moveCam.transform.position = Vector3.Lerp(startPos, dynamicTargetPos, t);

            yield return null;
        }

        _moveCam.transform.position = target.position + offset;

        float holdElapsed = 0f;
        while (holdElapsed < holdDuration)
        {
            holdElapsed += Time.deltaTime;
            _moveCam.transform.position = target.position + offset;
            yield return null;
        }

        SetPlayerCamActive(true);
        onCompleteAction?.Invoke();
    }

    // 카메라 무빙:: 무한 대기(ReleaseWaitCam 호출 전까지)
    // Cor_SetCamToWaitTarget 참조, (Facility Upgrade에 사용됨)
    public void SetCamToWaitTarget(Transform target, Action onCompleteAction = null)
    {
        EnqueueCameraRoutine(Cor_SetCamToWaitTarget(target, onCompleteAction));
    }

    private IEnumerator Cor_SetCamToWaitTarget(Transform target, Action onCompleteAction)
    {
        SetState(CameraMoveState.Wait);

        ConfigureMoveCamTarget(target);
        SetPlayerCamActive(false);
        onCompleteAction?.Invoke();

        yield return null;
    }

    // 카메라 무빙:: 무한대기(SetCamToWaitTarget) 해제
    public void ReleaseWaitCam(Action onCompleteAction = null)
    {
        if (_state != CameraMoveState.Wait) return;

        SetPlayerCamActive(true);
        onCompleteAction?.Invoke();
    }

    // 카메라 무빙:: 지정된 경로 순회
    // Cor_MoveCamPath 참조, (Maintenance Icon 기능, Lock Trigger 포인팅 기능 등에 사용)
    public void MoveCamAlongPath(Transform[] pathPoints, float moveDuration = 1f, float holdDuration = 1f, Action onCompleteAction = null)
    {
        EnqueueCameraRoutine(Cor_MoveCamPath(pathPoints, moveDuration, holdDuration, onCompleteAction));
    }

    private IEnumerator Cor_MoveCamPath(Transform[] pathPoints, float moveDuration, float holdDuration, Action onCompleteAction)
    {
        if (pathPoints == null || pathPoints.Length == 0)
        {
            Debug.LogWarning("경로 포인트가 없습니다.");
            yield break;
        }

        if (_state != CameraMoveState.None) yield break;

        SetState(CameraMoveState.Routine);

        SetPlayerCamActive(false);
        ConfigureMoveCamTarget(null);

        Transform camTransform = _moveCam.transform;

        if (pathPoints.Length == 1)
        {
            camTransform.position = pathPoints[0].position;
            camTransform.rotation = pathPoints[0].rotation;
            yield return new WaitForSeconds(holdDuration);
        }
        else
        {
            for (int i = 0; i < pathPoints.Length; i++)
            {
                Vector3 targetPos = pathPoints[i].position;
                Quaternion targetRot = pathPoints[i].rotation;

                if (i > 0)
                {
                    Vector3 startPos = camTransform.position;
                    Quaternion startRot = camTransform.rotation;
                    float t = 0f;

                    while (t < 1f)
                    {
                        t += Time.deltaTime / moveDuration;
                        camTransform.position = Vector3.Lerp(startPos, targetPos, t);
                        camTransform.rotation = Quaternion.Slerp(startRot, targetRot, t);
                        yield return null;
                    }
                }
                else
                {
                    camTransform.position = targetPos;
                    camTransform.rotation = targetRot;
                }

                yield return new WaitForSeconds(holdDuration);
            }
        }

        SetPlayerCamActive(true);
        onCompleteAction?.Invoke();
    }

    // 카메라 줌 인/아웃을 두트윈으로 처리
    private IEnumerator ZoomYOffset(CinemachineTransposer transposer, float fromY, float toY, float duration)
    {
        bool isDone = false;

        DOVirtual.Float(fromY, toY, duration, y =>
        {
            var offset = transposer.m_FollowOffset;
            offset.y = y;
            transposer.m_FollowOffset = offset;
        }).OnComplete(() => isDone = true);

        yield return new WaitUntil(() => isDone);
    }

    // 타겟 설정
    private void ConfigureMoveCamTarget(Transform target)
    {
        _moveCam.Follow = target;
    }

    // PlayerCam, MoveCam을 토글시킴. 만약 PlayerCam이 켜졌다면 카메라 이동이 비활성화되었다는 뜻이므로, State를 None으로 설정함
    private void SetPlayerCamActive(bool isOn)
    {
        _playerFollowCamObject.SetActive(isOn);
        _moveCamObject.SetActive(!isOn);

        //if (ProductionManager.Instance.Arrow2DImage)
        //{
        //    ProductionManager.Instance.Arrow2DImage.enabled = isOn;
        //}
        if (isOn) StartCoroutine(Cor_DelaySetState());
    }

    // 지정된 초 이후 카메라 이동 상태를 비활성화로 업데이트
    private IEnumerator Cor_DelaySetState()
    {
        yield return new WaitForSeconds(1f);
        SetState(CameraMoveState.None);
    }

    public void ZoomOut() => ZoomOutPlayerFollowCam();
    public void ZoomReset() => ResetZoomPlayerFollowCam();

    public void ZoomOutPlayerFollowCam()
    {
        IsZoomProcessing = true;
        EnqueueCameraRoutine(Cor_ZoomOutPlayerFollowCam());
    }

    private IEnumerator Cor_ZoomOutPlayerFollowCam()
    {
        IsZoomProcessing = true;
        SetState(CameraMoveState.ZoomOut);

        Vector3 startOffset = _playerFollowCamTransposer.m_FollowOffset;
        Vector3 targetOffset = _fullyZoomedOutOffset;

        // 현재 위치와 목표 위치 사이의 거리를 계산
        float totalDistance = Vector3.Distance(_originalFollowOffset, _fullyZoomedOutOffset);
        float remainingDistance = Vector3.Distance(startOffset, targetOffset);

        // 남은 거리에 비례하여 시간 계산
        float adjustedDuration = fullZoomDuration * (remainingDistance / totalDistance);

        // 최소 시간 보장
        adjustedDuration = Mathf.Max(adjustedDuration, 0.1f);

        float elapsed = 0f;
        while (elapsed < adjustedDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / adjustedDuration);

            // EaseInOut 계산식
            t = t < 0.5f ? 2 * t * t : -1 + (4 - 2 * t) * t;
            _playerFollowCamTransposer.m_FollowOffset = Vector3.Lerp(startOffset, targetOffset, t);
            yield return null;
        }

        _playerFollowCamTransposer.m_FollowOffset = targetOffset;
        SetState(CameraMoveState.None);
        IsZoomProcessing = false;
    }

    public void ResetZoomPlayerFollowCam()
    {
        IsZoomProcessing = true;
        EnqueueCameraRoutine(Cor_ResetZoomPlayerFollowCam());
    }

    private IEnumerator Cor_ResetZoomPlayerFollowCam()
    {
        IsZoomProcessing = true;
        SetState(CameraMoveState.ZoomReset);

        Vector3 startOffset = _playerFollowCamTransposer.m_FollowOffset;
        Vector3 targetOffset = _originalFollowOffset;

        // 현재 위치와 목표 위치 사이의 거리를 계산
        float totalDistance = Vector3.Distance(_fullyZoomedOutOffset, _originalFollowOffset);
        float remainingDistance = Vector3.Distance(startOffset, targetOffset);

        // 남은 거리에 비례하여 시간 계산
        float adjustedDuration = fullResetDuration * (remainingDistance / totalDistance);

        // 최소 시간 보장
        adjustedDuration = Mathf.Max(adjustedDuration, 0.1f);

        float elapsed = 0f;
        while (elapsed < adjustedDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / adjustedDuration);

            // EaseInOut 계산식
            t = t < 0.5f ? 2 * t * t : -1 + (4 - 2 * t) * t;
            _playerFollowCamTransposer.m_FollowOffset = Vector3.Lerp(startOffset, targetOffset, t);
            yield return null;
        }

        _playerFollowCamTransposer.m_FollowOffset = targetOffset;
        SetState(CameraMoveState.None);
        IsZoomProcessing = false;
    }

    public void DirectMoveCamToPostion(Vector3 position, Vector3 rotation, float setFov, float reutrnFov = 37f, float delay = 1f)
    {
        EnqueueCameraRoutine(Cor_MoveCamDirectPos(position, Quaternion.Euler(rotation), setFov, reutrnFov, delay));
    }

    private IEnumerator Cor_MoveCamDirectPos(Vector3 position, Quaternion rotation, float startFov, float endFov, float delay)
    {
        _moveCam.m_Lens.FieldOfView = startFov;
        _moveCamObject.transform.SetPositionAndRotation(position, rotation); // 시작 위치 지정

        SetPlayerCamActive(false);

        yield return new WaitForSeconds(delay);

        _moveCam.m_Lens.FieldOfView = endFov;

        SetPlayerCamActive(true);

        IsNeedHoldingMoveCam = false;
    }

    //private void Update()
    //{
    //    if (Input.GetKeyDown(KeyCode.Q))
    //    {
    //        var trigger = TriggerManager.instance.GetTriggerSystem(Utill_Eum.missionClearCondition_Target.Coconut, Utill_Eum.MissionClearConditionType.ZoneOpen);
    //        //MoveCamToTarget(trigger.transform);
    //        MoveCamToTargetAddOffset(trigger.transform);
    //    }
    //}
}
