using UnityEngine;

public class LookAtMainCamera : MonoBehaviour
{
    [SerializeField] private Canvas _canvas;
    private Camera _camera;
    private Transform _canvasTrf;
    private Transform _cameraTrf;

    private void Awake()
    {
        // 카메라 캐싱, 없으면 로그 출력 후 종료
        if (_camera == null && !CameraCache.TryGetMain(out _camera))
        {
            Debug.LogError(":::: MainCamera is null");
            return;
        }
        _cameraTrf = _camera.transform;
        _canvasTrf = _canvas.transform;
    }

    private void OnEnable()
    {
        CameraCache.TryGetMain(out _camera);
        _cameraTrf = _camera.transform;
    }

    private void LateUpdate() // Update 대신 LateUpdate 사용
    {
        // 부모의 회전을 상쇄하고 카메라를 향하도록 설정
        if (_canvasTrf.parent != null)
        {
            // 부모의 역회전을 먼저 적용한 후 카메라 방향으로 회전
            Quaternion parentInverseRotation = Quaternion.Inverse(_canvasTrf.parent.rotation);
            Quaternion lookRotation = Quaternion.LookRotation(_cameraTrf.forward);
            _canvasTrf.localRotation = parentInverseRotation * lookRotation;
        }
        else
        {
            // 부모가 없으면 월드 회전으로 직접 설정
            _canvasTrf.rotation = Quaternion.LookRotation(_cameraTrf.forward);
        }
    }
}