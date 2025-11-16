using ALBUSDEV;
using DG.Tweening;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

[System.Serializable]
public class WorkerAttribute
{
    [SerializeField] private JuiceType _juiceType;
    [SerializeField] private WorkType _workType;
    [SerializeField] private Transform _workerSpawnTrf;
    [SerializeField] private Transform _workerLookTrf;

    public JuiceType WorkerJuiceType => _juiceType;
    public WorkType WorkerWorkType => _workType;
    public Transform WorkerSpawnTrf => _workerSpawnTrf;
    public Transform WorkerLookTrf => _workerLookTrf;

    public void RequestGenerateWorker()
    {
        WorkerManager.Instance.GenerateWorker(_juiceType, _workType, _workerSpawnTrf, _workerLookTrf);
    }
}

public class WorkerManager: Singleton<WorkerManager>
{
    private Dictionary<(JuiceType, WorkType), List<Worker>> _workerDatas = new();

    private void Start()
    {
        DOTween.useSafeMode = false;
    }

    public void GenerateWorker(JuiceType juiceType, WorkType workType, Transform workerSpawnPos, Transform workerSpawnLookPos)
    {
        var worker = GenerateWorker(juiceType, workType, 1);
        SetWorkerPositionAndRotation(worker.transform, workerSpawnPos.position, workerSpawnLookPos.position);
        GenerateSpawnParticle(worker.transform);
    }

    private void GenerateSpawnParticle(Transform targetTrf)
    {
        var particle = ObjectPool.instance.GetObjectFromPool("WorkerUpgradeParticle");

        particle.transform.SetParent(targetTrf);
        particle.transform.SetLocalPositionAndRotation(Utill_Standard.vector3zero, Quaternion.identity);
        particle.transform.localScale = Utill_Standard.vector3one;
        particle.SetActive(true);

        particle.GetComponent<ParticleSystem>().Play();


        _ = ObjectPool.instance.ReturnObjectToPool(particle, 2f);
    }

    private void SetWorkerPositionAndRotation(Transform worker, Vector3 spawnPos, Vector3 LookPos)
    {
        worker.position = spawnPos;
        worker.DOLookAt(LookPos, 0f, AxisConstraint.Y);
    }

    private GameObject GenerateWorker(JuiceType juiceType, WorkType workType, int count = 1)
    {
        var harvester = ObjectPool.instance.GetObjectFromPool($"{workType}Worker");
        harvester.SetActive(true);

        var worker = harvester.GetComponent<Worker>();
        worker.Initialize(juiceType, workType, count);
        AddWorker(juiceType, workType, worker);

        return harvester;
    }
    private void AddWorker(JuiceType juiceType, WorkType workType, Worker worker)
    {
        if (_workerDatas.ContainsKey((juiceType, workType)) == false)
        {
            _workerDatas.Add((juiceType, workType), new());
        }
    }
}