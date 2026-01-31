using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// y값을 제외한 x,z 위치를 이용해 해당 위치의 평면이 있는지 체크해주는 클래스
/// </summary>
public class GroundChecker
{
    private int groundLayer;
    //private float maxCheckDistance = 500f;


    public void SetGroundLayer(int layer)
    {
        groundLayer = layer;
    }

   
    //제한된 범위는 따로 설정하지 않음 (추후 추가예정)
    public bool TryGetGroundPosition(Vector3 currentSpawnPos, out Vector3 groundPos)
    {
        NavMeshHit hit;

        if(NavMesh.SamplePosition(currentSpawnPos, out hit, 30f, NavMesh.AllAreas))
        {
            groundPos = hit.position;
            return true;
        }



        //RaycastHit hit;
        //Vector3 rayStartPoint = new Vector3(currentSpawnPos.x, 100f, currentSpawnPos.z);

        ////레이캐스트로 현재 위치에서 y축으로 레이를 발사
        //if (Physics.Raycast(rayStartPoint, Vector3.down, out hit, groundLayer))
        //{
        //    groundPos = hit.point;
        //    return true;
        //}

        ////에러처리
        Debug.LogError("바닥을 감지할 수 없음!");
        groundPos = Vector3.zero;
        return false;
    }
}