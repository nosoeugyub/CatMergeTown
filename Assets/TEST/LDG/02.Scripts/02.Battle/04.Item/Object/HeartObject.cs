
public class HeartObject : InteractObject
{
    private float healAmount = 0.5f; // 체력 회복량 (예: 최대 체력의 50%)
    public override bool autoInteract => true;
    public override void Interact(object sender)
    {
        base.Interact(sender);

        IDamageable damageable = sender as IDamageable;
        if (damageable != null)
        {
            // 체력 회복
            damageable.TakeHeal(healAmount);
        }

        ReturnToPool();
    }
}