using System.Collections.Generic;
using UnityEngine;


//적이 여러마리일 경우 공격을 마구잡이로 하는 문제로 인해 공격권이 지급된 적만 공격을 할 수 있고
//플레이어 주위를 감싸도록 하는 시스템입니다.

//기존 위치와의 거리가 많이 차이나는 경우 완전 리셋 시키고 추적 후 다시 슬롯 설정
public class AttackSlotSystem : MonoBehaviour
{
    private Transform player; //플레이어를 기준으로 공격 슬롯이 적용됨
    private Vector3 latestPlayerPosition;

    private const float slotRadius = 3f; //초기 레이어의 반지름 레이어가 늘어날 수록 4(3+1)씩 증가됨 (1은 오프셋)
    private const float radiusOffset = 1f; //증가오프셋
    private const int maxSlotCount = 12; //1열당 생성될 최대 슬롯량

    private int currentSlotLayerSize = 0;
    private Dictionary<int, List<Slot>> slots = new Dictionary<int, List<Slot>>();

    private int currentEnemyCount =0; 

    public void InitSlotSystem(Transform player)
    {
        this.player = player;
        latestPlayerPosition = player.transform.position;
        CreateAttackSlotLayer();
    }

    private void Update()
    {
        UpdateSlotSystem();
    }

    private void UpdateSlotSystem()
    {
        //(적의 수 >= 레이어의 수 * 최대 슬롯량)일 경우 추가 슬롯 생성
        if (currentEnemyCount >= currentSlotLayerSize * maxSlotCount)
        {
            CreateWaitSlotLayer();
        }

        //만약 플레이어의 이전 위치와 현재 위치의 거리 차가 10? 이상일 경우 리셋
        float checkDistance = (player.transform.position - latestPlayerPosition).sqrMagnitude;

        if (checkDistance > 10)
        {
            ResetAll();
            currentEnemyCount = 0;

        }
    }

    private void CreateAttackSlotLayer()
    {
        for (int slotCount = 0; slotCount < maxSlotCount; slotCount++)
        {
            AttackSlot slot = new AttackSlot(currentSlotLayerSize, slotCount, maxSlotCount, player, slotRadius);
            slots[currentSlotLayerSize].Add(slot);
        }
        currentSlotLayerSize++;
    }

    private void CreateWaitSlotLayer()
    { 
        for (int slotCount = 0; slotCount < maxSlotCount; slotCount++)
        {
            WaitSlot slot = new WaitSlot(currentSlotLayerSize, slotCount, maxSlotCount, player, (slotRadius + radiusOffset) * (currentSlotLayerSize+1));

            int index = slotCount;

            // 현재 index가 범위를 넘어가는 것도 방지
            index = index % maxSlotCount;

            // 다음 인덱스 계산 (순환 처리)
            int nextIndex = (index + 1) % maxSlotCount;

            //이전 레이어 슬롯의 자식 슬롯으로 설정
            slots[currentSlotLayerSize][index].AddSlot(slot);
            slots[currentSlotLayerSize][nextIndex].AddSlot(slot);

            slots[currentSlotLayerSize].Add(slot);
        }
        currentSlotLayerSize++;
    }

    private void ResetAll()
    {
        foreach(var slotLayer in  slots)
        {
            foreach(var slot in slotLayer.Value)
            {
                slot.ResetSlot();
            }
        }

        currentEnemyCount = 0;

    }

}


//슬롯의 기반 클래스 슬롯 내 들어가있는 적, 입장 퇴장 메서드 하위(트리) 슬롯에 비었다고 전달
public abstract class Slot
{
    private int slotIndex;
    public int SlotIndex { get { return slotIndex; } }

    private Enemy _enemy;

    private Vector3 currentPos; //슬롯의 위치
    public Vector3 CurrentPos => currentPos;
    
    private bool isEmpty = true;
    protected bool canAttack = false;

    private List<Slot> childSlots = new List<Slot>();

    public Slot(int currentSlotLayerSize, int slotIndex, int maxSlotCount, Transform target, float radius)
    {
        this.slotIndex = slotIndex;

        float angle = 360 / maxSlotCount;
        float currentAngle = angle * slotIndex;

        //지그재그 배치를 위해 짝수로 설정
        if(currentSlotLayerSize % 2 == 0)
        {
            currentAngle /= 2; 
        }

        float radian = currentAngle * Mathf.Deg2Rad; //라디안으로 변환

        currentPos = target.position + new Vector3(Mathf.Sin(radian) * radius, 0, Mathf.Cos(radian) * radius);
    }

    protected Slot(int slotIndex)
    {
        this.slotIndex = slotIndex;
    }

    public virtual void Enter(Enemy enemy)
    {
        isEmpty = false;
        _enemy = enemy;
    }

    public virtual void Exit()
    {
        _enemy = null;
        isEmpty = true;

        if (childSlots.Count > 0)
        {
            foreach (var slot in childSlots)
            {
                if (!slot.isEmpty)
                {
                    slot.Notify(this);
                }
            }
        }
    }

    public void AddSlot(Slot slot)
    {
        childSlots.Add(slot);
    }

    private void Notify(Slot slot)
    {
        if(slot.isEmpty)
        {
            slot.Enter(_enemy);
            Exit();
        }
        
    }

    //거리차이가 많이 날 경우 아예 기존에 슬롯에 있던 인원을 리셋
    public void ResetSlot()
    {
        _enemy = null;
    }


}

//공격가능 슬롯
public class AttackSlot : Slot
{
    public AttackSlot(int currentSlotLayerSize, int slotIndex, int maxSlotCount, Transform target, float radius) : base(currentSlotLayerSize, slotIndex, maxSlotCount, target, radius)
    {
    }

    public override void Enter(Enemy enemy)
    {
        base.Enter(enemy);
        canAttack = true;
    }

    public override void Exit()
    {
        canAttack = false;
        base.Exit();
    }



}

//공격 대기 슬롯
public class WaitSlot : Slot
{
    public WaitSlot(int currentSlotLayerSize, int slotIndex, int maxSlotCount, Transform target, float radius) : base(currentSlotLayerSize, slotIndex, maxSlotCount, target, radius)
    {
    }

    public override void Enter(Enemy enemy)
    {
        base.Enter(enemy);
        canAttack = false;
    }
}


