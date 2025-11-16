using ALBUSDEV;
using UnityEngine;
using UnityEngine.UI;

public class WorkerTriggerImageSetter : TriggerImageSetter
{
    [SerializeField] private HireWorkerAction _reference;

    protected override string GetKey()
    {
        if (TryGetComponent(out HireWorkerAction reference) == false)
        {
            Debug.LogError($":::: reference component is null");
            return null;
        }

        string key = "";
        switch (reference.WorkType)
        {
            case WorkType.Harvest: key = "HarvestWorker"; break;
            case WorkType.Transport: key = "TransportWorker"; break;
            case WorkType.Display: key = "DisplayWorker"; break;
            case WorkType.Sales: key = "Cashier"; break;
            default:
                Debug.LogError($":::: {reference.WorkType} error");
                return null;
        }

        return key;
    }
}

public abstract class TriggerImageSetter: MonoBehaviour
{
    protected const string PREFIX = "Picto_";
    [SerializeField] protected Image _imageIcon;

    private void Awake()
    {
        if (_imageIcon == null)
        {
            Debug.LogError($":::: {this.gameObject.name} object is not set - image icon");
            return;
        }

        string key = GetKey();
        if (string.IsNullOrEmpty(key))
        {
            Debug.LogError($":::: key is null");
            return;
        }

        _imageIcon.sprite = ResourcesPoolingManager.Instance.GetSprite($"{PREFIX}{key}");
    }

    protected abstract string GetKey();
}