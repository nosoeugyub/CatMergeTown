
public interface IExperienceReceiver
{
    void AddExperience(double amount);
    bool CanReceiveExperience { get; }
}