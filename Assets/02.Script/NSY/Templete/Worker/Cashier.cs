using UnityEngine;

public class Cashier : Worker
{

    public static bool _isActivateLine = false;
    protected override void PostInitialize()
    {
        var counter = CraftManager.Instance.GetSalesCounter();
        if (_isActivateLine == false)
        {
            _isActivateLine = true;
            counter.CanvasOff();
        }
        else
        {
            counter.CanvasOff();
            counter.ActivateLine();
        }
        Idle();
        //Move(this.transform.position, () => { });
    }

    public void Sales()
    {
        EquipTool(Utill_Eum.EquipmentType.CounterTyping);
        ChangeAnimationState(Utill_Eum.CharacterAnimState.CounterTyping);
    }

    public void Idle()
    {
        UnequipTool();
        ChangeAnimationState(Utill_Eum.CharacterAnimState.CounterTyping);
    }
}
