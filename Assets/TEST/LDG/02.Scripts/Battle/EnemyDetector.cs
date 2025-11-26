using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

//플레이어 주위로 적이 감지되는지 아닌지를 체크합니다.
[RequireComponent(typeof(SphereCollider))]
public class EnemyDetector : MonoBehaviour
{
    [SerializeField] private List<AttackArea> areaList;
    public IReadOnlyList<AttackArea> AreaList => areaList;


    private SphereCollider sphereCollider;

    public event Action<Enemy> onEnemyDetected;
    public event Action<Enemy> onEnemyDisappear;



    private void Awake()
    {
        sphereCollider = GetComponent<SphereCollider>();
    }

    public void Initiaize()
    {
        //sphereCollider.radius = 8;
        sphereCollider.isTrigger = true;
    }

    public void OnTriggerEnter(Collider other)
    {
        Enemy enemy = other.GetComponent<Enemy>();

        if (enemy != null)
        {
            Debug.Log("인보크");
            onEnemyDetected?.Invoke(enemy);
        }
    }

    public void OnTriggerExit(Collider other)
    {
        Enemy enemy = other.GetComponent<Enemy>();

        if (enemy != null)
        {
            onEnemyDisappear?.Invoke(enemy);
        }
    }

}