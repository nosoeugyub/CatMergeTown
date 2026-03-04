
namespace Battle
{
    //상호작용 가능한 객체를 위한 인터페이스
    public interface IInteractable
    {
        abstract bool autoInteract { get; } // 자동 상호작용 여부 (예: 아이템 줍기 등)

        abstract void Interact(object sender);
    }
}

