using System;
using UnityEngine;
using UnityEngine.AI;

public enum WorkType
{
    Harvest,
    Transport,
    Display,
    Sales
}


public class WorkerInformation : MonoBehaviour
{
    //[SerializeField] private EmployeeType _employType;

}


public interface IWorkerStatus
{
    IReadOnlyStatus Speed { get; }
    IReadOnlyStatus Tasking { get; }
}


public interface IReadOnlyStatus
{
    float Value { get; }
}

public class Status : IReadOnlyStatus
{
    private float _value;
    public float Value => _value;

    public event Action<float> OnValueChanged;

    public void SetValue(float value)
    {
        if (_value != value)
        {
            _value = value;
            OnValueChanged?.Invoke(_value);
        }
    }

    public Status(float initialValue = 0f)
    {
        _value = initialValue;
    }
}

public class WorkerStatus : IWorkerStatus
{
    private readonly Status _speed;
    private readonly Status _tasking;

    public IReadOnlyStatus Speed => _speed;
    public IReadOnlyStatus Tasking => _tasking;

    // 내부에서만 수정 가능하도록
    public Status SpeedInternal => _speed;
    public Status TaskingInternal => _tasking;

    public WorkerStatus(float initialSpeed = 1f, float initialTasking = 1f)
    {
        _speed = new Status(initialSpeed);
        _tasking = new Status(initialTasking);
    }
}

public class WorkerMovement
{
    private NavMeshAgent _agent;


}
