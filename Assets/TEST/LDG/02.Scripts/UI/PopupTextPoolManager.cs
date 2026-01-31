using ALBUSDEV;
using System.Collections.Generic;
using UnityEngine;


/// <summary>
/// 데미지, 획득골드, 경험치 등에 대한 텍스트 풀을 관리하는 매니저 입니다.
/// </summary>
public class PopupTextPoolManager : Singleton<PopupTextPoolManager>
{
    [Header("Settings")]
    [SerializeField] private GameObject textPrefab;
    [SerializeField] private int initialPoolSize = 100;
    [SerializeField] private Transform poolContainer; // 분리된 Canvas의 자식 Transform
    [SerializeField] private float heightOffset = 0.5f; //높이 오프셋


    private Camera mainCamera;//스크린 좌표 변환을 위한 메인 카메라

    private Queue<PopupText> _poolQueue = new Queue<PopupText>();

    private void Start()
    {
        mainCamera = Camera.main;

        // 미리 오브젝트 생성 (Warm Start)
        for (int i = 0; i < initialPoolSize; i++)
        {
            CreateNewTextItem();
        }
    }

    private PopupText CreateNewTextItem()
    {
        PopupText text = Instantiate(textPrefab, poolContainer).GetComponent<PopupText>();
        text.gameObject.SetActive(true); // 오브젝트 자체는 켜두되, 내용은 Hide()로 숨겨짐
        _poolQueue.Enqueue(text);
        return text;
    }

    public void SpawnText(string content, Vector3 worldPos, Color color)
    {
        Vector3 viewportPos = mainCamera.WorldToViewportPoint(worldPos);

        if (IsVisible(viewportPos))
        {
            PopupText text;

            if (_poolQueue.Count > 0)
            {
                text = _poolQueue.Dequeue();
            }
            else
            {
                // 풀이 모자라면 새로 생성 (혹은 최대 개수 제한 로직 추가 가능)
                text = CreateNewTextItem();
                text = _poolQueue.Dequeue();
            }

            text.Show(content, worldPos, color, mainCamera);
        }
    }

    public void SpawnText(string content, Vector3 worldPos, Color color, int stackCount)
    {
        Vector3 viewportPos = mainCamera.WorldToViewportPoint(worldPos);

        if (IsVisible(viewportPos))
        {
            PopupText text;

            if (_poolQueue.Count > 0)
            {
                text = _poolQueue.Dequeue();
            }
            else
            {
                // 풀이 모자라면 새로 생성 (혹은 최대 개수 제한 로직 추가 가능)
                text = CreateNewTextItem();
                text = _poolQueue.Dequeue();
            }

            text.Show(content, worldPos, color, mainCamera, stackCount);
        }
    }



    //호출한 위치가 카메라 기준으로 비춰지는지 안 비춰지는지 검사합니다.(의미없는 생성 방지)
    private bool IsVisible(Vector3 viewPos)
    {
        if(viewPos.z <0) return false;

        return true;
    }

    public void ReturnToPool(PopupText text)
    {
        _poolQueue.Enqueue(text);
    }


}