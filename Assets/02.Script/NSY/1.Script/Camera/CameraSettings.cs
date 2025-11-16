using Cinemachine;
using UnityEngine;

public class CameraSettings : MonoBehaviour
{
    public CinemachineVirtualCamera playerFollowCam;
    public CinemachineVirtualCamera moveCam;

    private void Awake()
    {
        CameraManager.Instance.CameraSettings = this;
    }
}
