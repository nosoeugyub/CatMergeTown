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
    private AttackAreaDirector attackAreaDirector;


    //더미 시네머신 프리룩 카메라
    //public CinemachineFreeLook freeLookCamera;

    protected override void OnDisable()
    {
        attackAreaDirector.StopDirecting();
        base.OnDisable();
    }


    private void Start()
    {
        player = ObjectPool.instance.GetObjectFromPool("Chibi_Cat_02");
        player.gameObject.SetActive(true);
        player.transform.position = spawnPos;

        //지금 당장은 플레이어 내부에 해당 컴포넌트가 존재한다고 가정
        EnemyDetector enemyDectector = player.GetComponentInChildren<EnemyDetector>();
        enemyDectector.Initiaize();

        attackAreaDirector = new AttackAreaDirector(enemyDectector);
        attackAreaDirector.StartDirecting();



        waveManager = new WaveManager(waveInfo, player.transform, this);

        //freeLookCamera.LookAt = player.transform;
        //freeLookCamera.Follow = player.transform;

        //전투시에는 커서잠금이 필요
        Cursor.lockState = CursorLockMode.Locked; 
    }

    private void Update()
    {
        //Debug.Log("시간 체크");
        waveManager.CheckCurrentTime(Time.deltaTime);
    }

}