using System.Collections.Generic;
using UnityEngine;

//플레이어 주위로 적이 감지되는지 아닌지를 체크합니다.
[RequireComponent (typeof(SphereCollider))]
public class EnemySensor : MonoBehaviour
{
    private AttackAreaDirector _areaDirector;

    [SerializeField] private List<AttackArea> areaList;

    private SphereCollider sphereCollider;

    private void Awake()
    {
        sphereCollider = GetComponent<SphereCollider>();
    }

    private void Start()
    {
        SetArea();
    }

    public void Initiaize(AttackAreaDirector _areaDirector)
    {
        this._areaDirector = _areaDirector;
        sphereCollider.radius = 16;
        sphereCollider.isTrigger = true;
    }

    public void SetArea()
    {
        _areaDirector.SetArea(areaList);
    }

    public void OnTriggerEnter(Collider other)
    {
        Enemy enemy = other.GetComponent<Enemy>();

        if (enemy != null)
        {
           foreach(var enemyArea in _areaDirector.attackArea)
            {
                if(enemyArea.Value.maxAttackers > enemyArea.Value.CurrentCount)
                {
                    enemyArea.Value.EnterArea(enemy);
                    break;
                }
            }
        }
    }

}