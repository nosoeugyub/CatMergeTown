
using ALBUSDEV;
using Cinemachine;
using UnityEngine;

public class BattleManager : Singleton<BattleManager>
{
    //생성시킬 플레이어의 프리팹(혹은 해당 매니저에 프리팹을 넣어줘도 됨)
    private GameObject player;

    [SerializeField] private WaveInfo waveInfo;
    private WaveManager waveManager;
    private AttackAreaDirector attackAreaDirector;




    //더미 시네머신 프리룩 카메라
    //public CinemachineFreeLook freeLookCamera;


    private void Start()
    {
        attackAreaDirector = new AttackAreaDirector();
        attackAreaDirector.StartDirecting();

        player = ObjectPool.instance.GetObjectFromPool("Chibi_Cat_02");
        player.gameObject.SetActive(true);
        player.transform.position = new Vector3(135, 10, 65);

        //지금 당장은 플레이어 내부에 해당 컴포넌트가 존재한다고 가정
        EnemySensor enemySensor = player.GetComponentInChildren<EnemySensor>();
        enemySensor.Initiaize(attackAreaDirector);



        waveManager = new WaveManager(waveInfo, player.transform, this);

        //freeLookCamera.LookAt = player.transform;
        //freeLookCamera.Follow = player.transform;

        //전투시에는 커서잠금이 필요
        Cursor.lockState = CursorLockMode.Locked; 
    }

    private void Update()
    {
        Debug.Log("시간 체크");
        waveManager.CheckCurrentTime(Time.deltaTime);
    }

}