
public interface IExperienceReceiver
{
    void AddExperience(int amount);
    bool CanReceiveExperience { get; }
}