
using Cinemachine;
using UnityEngine;

public class FreeLookCamera : MonoBehaviour
{
	private CinemachineFreeLook freeLookCamera;

	private Vector2 cameraMove = Utill_Standard.vector2one;



	private void Awake()
	{
		freeLookCamera = GetComponent<CinemachineFreeLook>();

		freeLookCamera.m_XAxis.m_InputAxisName = "";
		freeLookCamera.m_YAxis.m_InputAxisName = "";

    }


    private void Start()
	{
		
	}

	public void SetCameraMove(Vector2 move)
	{
        cameraMove = move;
    }

}	