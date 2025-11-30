using UnityEngine;

public class CustomerPickUpCondition : TriggerCondition
{
    [SerializeField] private DisplayStand _displayStand;
    [SerializeField] private LineController _lineController;
    [SerializeField] private itemdataaaaaaaaaaaaaaaaaaaaaaaaaa _itemData;

    public override bool IsMet(GameObject activator)
    {
        var frontCharacter = _lineController.GetFrontCharacters();

        if (frontCharacter.Count <= 0)
        {
            return false;
        }

        if (frontCharacter.Count <= 0 && frontCharacter[0].IsMove == true)
        {
            return false;
        }
        return _displayStand.CanAcceptJuice(_itemData);
    }
}
