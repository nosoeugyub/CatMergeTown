using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using static Utill_Eum;

// gauge 반환 로직 필요
public class JuiceMakerCraftDirector : MonoBehaviour
{
    private bool _isProcessing = false;

    [SerializeField] private JuiceMaker _juiceMaker;
    [SerializeField] private JuiceCraftProduction _production;      // 주스 제작 연출 컴포넌트
    [SerializeField] private JuiceMakeCondition _condition;         // 주스 제작 조건 컴포넌트
    [SerializeField] private Transform gaugeShowTrf;                // 게이지 위치

    public Queue<GameObject> _requestCollect;                      // 요청받은 주스 재료 리스트

    [Header("UI 및 제작 설정")]
    [Tooltip("연결할 게이지 UI")]
   public TaskGauge_JuiceMaker _gaugeUI;
    [Tooltip("주스 1개 제작에 필요한 과일 개수 (배율)")]
    [SerializeField] private int _requiredFruitCount;



    GameObject Guage;

    private void Awake()
    {
        if (_juiceMaker == null)
        {
            Debug.LogError($":::: juice maker is null");
        }

        if (_production == null)
        {
            Debug.LogError($":::: juice craft production is null");
        }
        _requestCollect = new();
    }


    // [🚀 3. 새로 추가된 함수]
    private void Start()
    {
        // 1. 게이지 UI가 비어있다면, 풀에서 '영구' 게이지를 생성합니다.
        if (_gaugeUI == null)
        {
            Guage = ObjectPool.Instance.GetObjectFromPool(PoolType.TaskGauge_JuiceMaker.ToString());

            // 2. 게이지 위치/스케일 설정
            Guage.transform.SetParent(gaugeShowTrf); // 부모를 게이지 위치로
            Vector3 vec = Utill_Standard.vector3zero;
            vec.y = 2.0f;
            Guage.transform.localPosition = vec;
            Guage.transform.localScale = Utill_Standard.vector3one * 0.02f;
            Guage.gameObject.SetActive(true);

            // 3. 컴포넌트 캐싱
            _gaugeUI = Guage.GetComponent<TaskGauge_JuiceMaker>();
            if (_gaugeUI == null)
            {
                Debug.LogError("TaskGauge_JuiceMaker 컴포넌트를 찾을 수 없습니다!");
                return;
            }
        }
        // 5. 게이지 UI에 이 기계의 레시피 정보를 알려줍니다. (예: "애플주스", "/ 3")
        if (!_juiceMaker.recipeJuiceData)
        {
            Debug.LogError($"{this.gameObject.name}:::: JuiceMaker에 recipeJuiceData가 없습니다!");
            return;
        }
        
        // 6. [🚀 수정] 딕셔너리를 안전하게 조회합니다.
        if (Utill_Standard._poolToCurrencyMap.TryGetValue(_juiceMaker.recipeJuiceData.prefabType, out CurrencyType juiceType))
        {
            _gaugeUI.SetupRecipeUI(juiceType, _juiceMaker.recipeJuiceData);
        }
        else
        {
            Debug.LogError($"_poolToCurrencyMap에 {_juiceMaker.recipeJuiceData.prefabType}이 없습니다!");
        }

        // 7. UI의 "현재 과일"을 0으로 초기화
        _gaugeUI.UpdateCurrentFruitCount(0);

        //8 과일 비율을 갱신
        _requiredFruitCount = _juiceMaker.recipeJuiceData.elementcount;


        //업그레이드 값 적용
        _juiceMaker._Upgradedata.GetUpgradeItem(Utill_Eum.UpgradeItemType.ProductSpeed);
        _juiceMaker._Upgradedata.GetUpgradeItem(Utill_Eum.UpgradeItemType.ProductPrice);
    }

    // 주스 제작중인지 여부를 판단합니다.
    public bool IsProcessing => _isProcessing;                      

    

    /// <summary>
    /// 주스 제작 요청을 받는 메서드
    /// </summary>
    /// <param name="fruit">주스 제작에 사용될 재료</param>
    public void RequestCraft(GameObject fruit)
    {
        if (_requestCollect.Contains(fruit)) return;

        // 1. 과일을 버퍼(큐)에 추가합니다.
        _requestCollect.Enqueue(fruit);

        // 2. [🚀 핵심] 게이지 UI의 '현재 과일' 개수를 갱신합니다. (예: 1/3, 2/3)
        int currentBufferCount = _requestCollect.Count;
        _gaugeUI.UpdateCurrentFruitCount(currentBufferCount);

        // 3. 제작 루프가 돌고 있지 않고, 과일이 충분히 모였는지 확인합니다.
        if (!_isProcessing && currentBufferCount >= _requiredFruitCount)
        {
            // 4. 제작을 시작합니다.
            StartCraft();
        }
    }

    /// <summary>
    /// 주스 제작 시작
    /// </summary>
    /// <param name="elapsedTime">주스 1회 제작에 소요되는 시간</param>
    private void StartCraft()
    {
        if (_isProcessing) return;
        _isProcessing = true;

        _juiceMaker.UpdateProcessingState(true);

        if (cor_Crafting != null)
        {
            StopCoroutine(cor_Crafting);
        }
        // [🚀 수정] elapsedTime 파라미터 제거
        cor_Crafting = StartCoroutine(Crafting());
    }

    private Coroutine cor_Crafting;

    /// <summary>
    /// 주스 제작을 담당하는 코루틴 (배율 적용 버전)
    /// </summary>
    private IEnumerator Crafting()
    {
        // 💡 1. 큐에 재료가 '필요한 만큼' 남아있는 동안 무한 반복
        while (_requestCollect.Count >= _requiredFruitCount)
        {
            // --- [A] 제작 조건 대기 ---
            while (true)
            {
                if (_condition.IsConditionCheck() == true) break;
                yield return null;
            }

            UpgradeItem item = _juiceMaker._Upgradedata.GetUpgradeItem(Utill_Eum.UpgradeItemType.ProductSpeed);
            float elapsedTime = (float)item.CurrentValue;

            GameObject lastDequeuedFruit = null;
            for (int i = 0; i < _requiredFruitCount; i++)
            {
                // 큐에서 과일 하나 꺼냄
                GameObject fruit = _requestCollect.Dequeue();

                // 마지막 과일이 아니라면 즉시 풀로 반환 (연출에 사용되지 않음)
                if (i < _requiredFruitCount - 1)
                {
                    if (fruit != null)
                    {
                        // 혹시 모를 오류 방지를 위해 비활성화 후 반환
                        fruit.SetActive(false);
                        ObjectPool.Instance.ReturnObjectToPool(fruit);
                    }
                }
                else
                {
                    // 마지막 과일은 연출(Production)을 위해 저장해둠
                    lastDequeuedFruit = fruit;
                }
            }

            // --- [C] 버퍼 UI 갱신 (위치 이동) ---
            // [❌ DELETED] _gaugeUI.UpdateCurrentFruitCount(_requestCollect.Count); // 👈 이 라인을 삭제합니다.

            // --- [D] 게이지 실행 ---
            bool craftComplete = false;
            // [!] UI는 "3 / 3"인 상태로 타이머가 먼저 시작됩니다.
            yield return _gaugeUI.Initialize(
                _juiceMaker.recipeJuiceData.itemName,
                elapsedTime,
                () => {
                  
                    craftComplete = true; 
                },
                gaugeShowTrf,
                2f
            );

            // 게이지가 콜백을 호출할 때까지 1프레임 대기
            yield return new WaitUntil(() => craftComplete == true);

            // --- [C-2] 버퍼 UI 갱신 (새로운 위치) ---
            // [!] 타이머가 끝난 *후에* UI의 숫자를 갱신합니다. (예: "0 / 3")
            _gaugeUI.UpdateCurrentFruitCount(_requestCollect.Count);

            // --- [E] 제작 완료 처리 ---
            _production.StartProduction(lastDequeuedFruit);
            _production.StopProduction(() =>
            {
                _juiceMaker.AddJuice();
                _gaugeUI.UpdateTotalJuiceCount(new LargeNumber(_juiceMaker.totalJuiceCount));
                // _gaugeUI.UpdateTotalJuiceCount(new LargeNumber(_juiceMaker.totalJuiceCount));
            });

            yield return null;
        }

        // --- [F] 루프 종료 (큐에 재료가 부족함) ---
        _isProcessing = false;
        _juiceMaker.UpdateProcessingState(false);
        cor_Crafting = null;
    }

}
