using ALBUSDEV;
using Cinemachine;
using UnityEngine;

public class BattleManager : Singleton<BattleManager>
{
    //생성시킬 플레이어의 프리팹(혹은 해당 매니저에 프리팹을 넣어줘도 됨)
    [SerializeField] private GameObject player;

    [SerializeField] private Vector3 spawnPos = Vector3.zero;

    [SerializeField] private WaveInfo waveInfo;

    private WaveManager waveManager;

    [SerializeField] private Canvas textOnlyCanvas;


    public Camera mainCamera;
    //더미 시네머신 프리룩 카메라
    public CinemachineFreeLook freeLookCamera;

    protected override void OnDisable()
    {
        base.OnDisable();
    }


    private void Start()
    {
        player = ObjectPool.instance.GetObjectFromPool("AttackTestPlayer");
        player.gameObject.SetActive(true);
        player.transform.position = spawnPos;

        waveManager = new WaveManager(waveInfo, player.transform, this);

        freeLookCamera.LookAt = player.transform;
        freeLookCamera.Follow = player.transform;

        //전투시에는 커서잠금이 필요
        Cursor.lockState = CursorLockMode.Locked; 
    }

    private void Update()
    {
        //Debug.Log("시간 체크");
        waveManager.CheckCurrentTime(Time.deltaTime);
    }

    //텍스트 출력 호출 메서드( 호출할 내용, 호출한 위치)+추후 텍스트 자체를 잠시 띄우는 정도로 쓸 경우 타입도 받도록 해서 변주를 주면 좋음
    public void EnableText(string content, Vector3 calledPosition)
    {
        
        Vector3 calledScreenPosition = mainCamera.WorldToScreenPoint(calledPosition);

        if(calledScreenPosition.z < 0) return;

        //GameObject textObj = ObjectPool.Instance.GetObjectFromPool("DamageText");

        //textObj.transform.SetParent(textOnlyCanvas.transform);
        //textObj.
    }



}