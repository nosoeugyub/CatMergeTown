
using ALBUSDEV;
using UnityEngine;

public class BattleManager : Singleton<BattleManager>
{
    //생성시킬 플레이어의 프리팹(혹은 해당 매니저에 프리팹을 넣어줘도 됨)
    [SerializeField] private GameObject player;
    [SerializeField] private WaveInfo waveInfo;
    private WaveManager waveManager;

    private void Start()
    {
        player = ObjectPool.instance.GetObjectFromPool("Chibi_Cat_02");
        player.gameObject.SetActive(true);
        waveManager = new WaveManager(waveInfo, player.transform);

        waveManager.Callevent();

    }



}