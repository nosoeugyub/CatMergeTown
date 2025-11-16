using UnityEngine;
using DG.Tweening;
using static Utill_Eum;
using System.Collections;
using Cysharp.Threading.Tasks;
using ALBUSDEV.Sound;

public class MoneySpawner : MonoBehaviour
{
    private LargeNumber _money;
    private int _currentMeshIndex; // 현재 채워지고 있는 메쉬 인덱스

    [Header("Visual Settings")]
    [SerializeField] private Transform[] _targetMeshes;
    [SerializeField] private float _scaleIncrement = 12.5f; // 한 번에 올라가는 Y 스케일 양
    [SerializeField] private float _maxScaleY = 100f; // 메쉬의 최대 Y 스케일
    [SerializeField] private float _scaleAnimDuration = 0.3f;
    [SerializeField] private Ease _scaleEase = Ease.OutBack;

    [Header("Collection Settings")]
    [SerializeField] private float _collectInterval = 0.1f;
    private float _collectTimer;
    private bool _isPlayerOnTrigger;

    [SerializeField] private Transform _moneyParentTransform;

    int minMoneyObj = 1;
    int maxMoneyObj = 12;

    private void Awake()
    {
        _money = new LargeNumber(0);
        _currentMeshIndex = 0;
        InitializeMeshes();
    }

    private void Update()
    {
        if (_isPlayerOnTrigger)
        {
            _collectTimer += Time.deltaTime;

            if (_collectTimer >= _collectInterval)
            {
                _collectTimer = 0f;
                ClearMoney();
                ResetMeshScales();
            }
        }

        //if (Input.GetKeyDown(KeyCode.F))
        //{
        //    AddMoney(new LargeNumber(20));
        //    Debug.Log($":::: 현재 돈: {_money}, 메쉬 인덱스: {_currentMeshIndex}");
        //}
    }

    private void InitializeMeshes()
    {
        if (_targetMeshes == null || _targetMeshes.Length == 0)
        {
            Debug.LogWarning("Target meshes not assigned!");
            return;
        }

        foreach (var mesh in _targetMeshes)
        {
            if (mesh != null)
            {
                Vector3 scale = mesh.localScale;
                scale.y = 0f;
                mesh.localScale = scale;
                mesh.gameObject.SetActive(false);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            _isPlayerOnTrigger = true;
            _collectTimer = 0f;
            ClearMoney();
            ResetMeshScales();
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            _isPlayerOnTrigger = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            _isPlayerOnTrigger = false;
            _collectTimer = 0f;
        }
    }

    public void AddMoney(LargeNumber money)
    {
        // 금액은 계속 누적
        _money.Add(money);

        // 연출: 다음 메쉬로 이동
        ScaleUpCurrentMesh();
        _currentMeshIndex++;

        // 모든 메쉬를 다 채웠으면 처음부터 다시
        if (_currentMeshIndex >= _targetMeshes.Length)
        {
            _currentMeshIndex = 0;
        }
    }

    private void ScaleUpCurrentMesh()
    {
        if (_targetMeshes == null || _targetMeshes.Length == 0) return;
        if (_currentMeshIndex >= _targetMeshes.Length) return;

        Transform currentMesh = _targetMeshes[_currentMeshIndex];
        if (currentMesh == null) return;

        // 현재 스케일 가져오기
        float currentScaleY = currentMesh.localScale.y;
        float targetScaleY = currentScaleY + _scaleIncrement;

        // 최대 스케일 제한
        targetScaleY = Mathf.Min(targetScaleY, _maxScaleY);

        // 비활성화 상태면 활성화
        if (!currentMesh.gameObject.activeSelf)
        {
            currentMesh.gameObject.SetActive(true);
        }

        // DOTween으로 Y축 스케일 애니메이션
        currentMesh.DOKill();
        currentMesh.DOScaleY(targetScaleY, _scaleAnimDuration)
            .SetEase(_scaleEase);
    }

    private void ClearMoney()
    {
        if (_money.IsZero()) return;

        // 플레이어에게 돈 지급
        CurrencyManager.Instance.AddCurrency(CurrencyType.Money, _money);

        // 돈 초기화
        UIManager.Instance.SetPopUpUI(GamePlayData.Player.transform.position, _money);
        _money = new LargeNumber(0);
        _currentMeshIndex = 0;
        StartCoroutine(SendMoneyAnimCo());
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectMoney_v3);

        //// 모든 메쉬 스케일 다운
        //ResetMeshScales();

        IEnumerator SendMoneyAnimCo()
        {
            float timer = 0f;
            Vector3 position = transform.position;
            position.y += _moneyParentTransform.GetChild(0).localScale.y / 45f;

            float _money = 0f;
            for (int i = 0; i < _moneyParentTransform.childCount; i++)
            {
                _money += _moneyParentTransform.GetChild(i).localScale.y;
            }
            int increament = Mathf.RoundToInt(_scaleIncrement);
            if (increament == 0) increament = 1;
            int _realMoney = Mathf.Clamp((Mathf.RoundToInt(_money) / increament), minMoneyObj, maxMoneyObj);

            for (int i = 0; i < _realMoney; i++)
            {
                while (timer < 0.02f)
                {
                    timer += Time.deltaTime;
                    yield return null;
                }

                timer = 0f;
                GameObject gObj = ObjectPool.Instance.GetObjectFromPool("SpawnMoney");

                gObj.transform.gameObject.SetActive(true);
                gObj.transform.position = new Vector3(transform.position.x, position.y, transform.position.z);
                gObj.transform.localScale = new Vector3(1f, 4f, 1f);
                gObj.transform.MoveInRandomArc(GamePlayData.Player.transform, true).Forget();
            }
        }
    }

    private void ResetMeshScales()
    {
        if (_targetMeshes == null || _targetMeshes.Length == 0) return;

        foreach (var mesh in _targetMeshes)
        {
            if (mesh != null)
            {
                mesh.DOKill();

                // Y축 스케일을 0으로 애니메이션
                mesh.DOScaleY(0f, _scaleAnimDuration)
                    .SetEase(_scaleEase)
                    .OnComplete(() =>
                    {
                        // 애니메이션 끝나면 비활성화
                        if (mesh != null)
                            mesh.gameObject.SetActive(false);
                    });
            }
        }
    }

    private void OnDestroy()
    {
        if (_targetMeshes != null)
        {
            foreach (var mesh in _targetMeshes)
            {
                if (mesh != null)
                {
                    mesh.DOKill();
                }
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying) return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(transform.position, Vector3.one);
    }
}