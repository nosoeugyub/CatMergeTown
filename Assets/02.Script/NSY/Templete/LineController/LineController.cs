using DG.Tweening;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 여러 줄(Line)을 관리하는 매니저
/// </summary>
public class LineController : MonoBehaviour
{
    [Tooltip("각 줄의 경로를 정의하는 배열. 배열 크기 = 줄 개수")]
    [SerializeField] private LinePathData[] linePaths;

    [SerializeField] private float spacing = 1.5f;
    [SerializeField] private int maxWaitingCount = 5;

    private int _currentWaitingCount;
    public int CurrentWaitingCount => _currentWaitingCount;

    public bool IsMaxCustomer => maxWaitingCount <= _currentWaitingCount;

    private List<Line<CustomerController>> _lines = new();

    // ★ 실제 줄 개수
    public int LineCount => linePaths != null ? linePaths.Length : 0;

    private void Awake()
    {
        if (linePaths == null || linePaths.Length == 0)
        {
            Debug.LogError("linePaths가 설정되지 않았습니다!");
            return;
        }

        //Debug.Log($"<color=yellow>===== LineController 초기화 =====</color>");
        //Debug.Log($"<color=yellow>전체 줄 개수: {linePaths.Length}</color>");

        for (int i = 0; i < linePaths.Length; i++)
        {
            if (linePaths[i].pathPoints == null || linePaths[i].pathPoints.Length == 0)
            {
                //Debug.LogError($"줄 {i}의 경로 포인트가 설정되지 않았습니다!");
                continue;
            }

            string pathInfo = string.Join(" → ", System.Array.ConvertAll(linePaths[i].pathPoints, p => p != null ? p.name : "NULL"));
            //Debug.Log($"<color=cyan>줄 {i}: {linePaths[i].pathPoints.Length}개 포인트</color>");
            //Debug.Log($"<color=cyan>  경로: {pathInfo}</color>");

            // ★ frontLookAtTarget 포함하여 Line 생성
            string targetInfo = linePaths[i].frontLookAtTarget != null ? linePaths[i].frontLookAtTarget.name : "없음";
            //Debug.Log($"<color=cyan>  맨 앞 타겟: {targetInfo}</color>");

            _lines.Add(new Line<CustomerController>(
                linePaths[i].pathPoints,
                spacing,
                linePaths[i].frontLookAtTarget  // ★ 타겟 전달
            ));
        }

        //Debug.Log($"<color=lime>생성된 Line 객체: {_lines.Count}개</color>");
    }

    public void Join(CustomerController character)
    {
        if (character == null) return;

        if (_lines.Count == 0)
        {
            //Debug.LogError("생성된 줄이 없습니다!");
            return;
        }

        // 가장 사람이 적은 줄 선택
        Line<CustomerController> targetLine = _lines[0];
        for (int i = 1; i < _lines.Count; i++)
        {
            if (_lines[i].JoinCount < targetLine.JoinCount)
                targetLine = _lines[i];
        }

        _currentWaitingCount += 1;
        targetLine.Join(character);
    }

    public void Leave(CustomerController character)
    {
        foreach (var line in _lines)
        {
            if (line.Contains(character))
            {
                line.Leave(character);
                _currentWaitingCount -= 1;
                return;
            }
        }

        //Debug.LogWarning("캐릭터가 어떤 줄에도 없습니다.");
    }

    public List<CustomerController> GetFrontCharacters()
    {
        List<CustomerController> fronts = new();
        foreach (var line in _lines)
        {
            var front = line.GetFrontCharacter();
            if (front != null) fronts.Add(front);
        }
        return fronts;
    }

    public bool ContainsCustomer(CustomerController customer)
    {
        foreach (var line in _lines)
        {
            if (line.Contains(customer))
                return true;
        }
        return false;
    }

    public CustomerController GetFrontCharacterOfLine(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= _lines.Count) return null;
        return _lines[lineIndex].GetFrontCharacter();
    }

    // ★ 디버그용: 경로 시각화
    private void OnDrawGizmos()
    {
        if (linePaths == null) return;

        for (int i = 0; i < linePaths.Length; i++)
        {
            if (linePaths[i].pathPoints == null || linePaths[i].pathPoints.Length == 0) continue;

            Gizmos.color = GetLineColor(i);

            // 경로 선 그리기
            for (int j = 0; j < linePaths[i].pathPoints.Length - 1; j++)
            {
                if (linePaths[i].pathPoints[j] == null || linePaths[i].pathPoints[j + 1] == null) continue;

                Vector3 start = linePaths[i].pathPoints[j].position;
                Vector3 end = linePaths[i].pathPoints[j + 1].position;

                Gizmos.DrawLine(start, end);
                Gizmos.DrawWireSphere(start, 0.2f);
            }

            // 마지막 포인트
            if (linePaths[i].pathPoints.Length > 0)
            {
                var lastPoint = linePaths[i].pathPoints[linePaths[i].pathPoints.Length - 1];
                if (lastPoint != null)
                {
                    Gizmos.DrawWireSphere(lastPoint.position, 0.3f);

                    // 연장 방향 표시 (경로 초과 시 어디로 갈지)
                    if (linePaths[i].pathPoints.Length >= 2)
                    {
                        var prevPoint = linePaths[i].pathPoints[linePaths[i].pathPoints.Length - 2];
                        if (prevPoint != null)
                        {
                            Vector3 direction = (lastPoint.position - prevPoint.position).normalized;
                            Gizmos.DrawLine(lastPoint.position, lastPoint.position + direction * 2f);
                        }
                    }
                }
            }
        }
    }

    private Color GetLineColor(int index)
    {
        Color[] colors = { Color.red, Color.green, Color.blue, Color.yellow, Color.cyan, Color.magenta };
        return colors[index % colors.Length];
    }

    /// <summary>
    /// 특정 손님이 속한 줄의 퇴장 경로를 반환
    /// </summary>
    public Transform[] GetExitPath(CustomerController customer)
    {
        for (int i = 0; i < _lines.Count; i++)
        {
            if (_lines[i].Contains(customer))
            {
                return linePaths[i].exitPathPoints;
            }
        }

        Debug.LogWarning($"{customer.name}이(가) 어떤 줄에도 속하지 않습니다.");
        return null;
    }

    /// <summary>
    /// 줄 인덱스로 퇴장 경로 반환
    /// </summary>
    public Transform[] GetExitPathByIndex(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= linePaths.Length)
        {
            Debug.LogWarning($"잘못된 줄 인덱스: {lineIndex}");
            return null;
        }

        return linePaths[lineIndex].exitPathPoints;
    }
}

/// <summary>
/// 줄의 경로 데이터
/// </summary>
[System.Serializable]
public class LinePathData
{
    [Tooltip("맨 앞 손님이 바라볼 타겟 (비어있으면 경로 반대 방향)")]
    public Transform frontLookAtTarget;

    [Tooltip("줄의 경로를 정의하는 Transform 배열 (최소 2개 필요)")]
    public Transform[] pathPoints;

    [Tooltip("이 줄에서 나갈 때 사용할 경로")]
    public Transform[] exitPathPoints;
}

/// <summary>
/// 한 줄(Line) 클래스 - 경로 기반
/// </summary>
public class Line<T> where T : Character
{
    private List<T> _line = new();
    private Transform[] _pathTransforms;
    private float _spacing;

    // ★ 맨 앞 사람이 바라볼 타겟
    private Transform _frontLookAtTarget;

    public int JoinCount => _line.Count;

    public Line(Transform[] pathTransforms, float spacing, Transform frontLookAtTarget = null)
    {
        _pathTransforms = pathTransforms;
        _spacing = spacing;
        _frontLookAtTarget = frontLookAtTarget;
    }

    public void Join(T character)
    {
        if (_line.Contains(character))
        {
            //Debug.LogError("이미 줄에 서 있습니다.");
            return;
        }

        if (character is CustomerController customer)
        {
            customer.SetQueueJoinTime(Time.time);
        }

        _line.Add(character);
        MoveToQueuePosition(character, _line.Count - 1);
    }

    public void Leave(T character)
    {
        if (!_line.Contains(character))
        {
            //Debug.LogError("줄에 존재하지 않습니다.");
            return;
        }

        _line.Remove(character);
        RearrangeLine();
    }

    public bool Contains(T character) => _line.Contains(character);

    private void RearrangeLine()
    {
        for (int i = 0; i < _line.Count; i++)
        {
            MoveToQueuePosition(_line[i], i);
        }
    }

    private void MoveToQueuePosition(T character, int index)
    {
        if (character == null) return;

        var pathData = CalculatePathPosition(index);
        Vector3 targetPos = pathData.position;

        if (character is CustomerController customer)
        {
            customer.Move(targetPos, () =>
            {
                // ★ 맨 앞 사람 (index 0)
                if (index == 0)
                {
                    if (_frontLookAtTarget != null)
                    {
                        customer.transform.DOLookAt(_frontLookAtTarget.position, 0.1f, AxisConstraint.Y);
                    }
                    else
                    {
                        // 타겟 없으면 경로 반대 방향
                        Vector3 lookAtPos = customer.transform.position - pathData.direction;
                        customer.transform.DOLookAt(lookAtPos, 0.1f, AxisConstraint.Y);
                    }
                }
                // ★ 나머지는 모두 바로 앞사람 바라봄
                else if (index > 0 && index <= _line.Count && _line[index - 1] != null)
                {
                    Vector3 lookAtPos = customer.transform.position - pathData.direction;
                    customer.transform.DOLookAt(lookAtPos, 0.1f, AxisConstraint.Y);
                    //T frontPerson = _line[index - 1];
                    //customer.transform.DOLookAt(frontPerson.transform.position, 0.1f, AxisConstraint.Y);
                }
            });
        }
    }


    private (Vector3 position, Vector3 direction) CalculatePathPosition(int index)
    {
        if (_pathTransforms == null || _pathTransforms.Length == 0)
        {
            //Debug.LogError("경로가 설정되지 않았습니다!");
            return (Vector3.zero, Vector3.forward);
        }

        if (_pathTransforms.Length == 1)
        {
            return (_pathTransforms[0].position, _pathTransforms[0].forward);
        }

        float targetDistance = index * _spacing;
        float accumulatedDistance = 0f;
        Vector3 direction;

        for (int i = 0; i < _pathTransforms.Length - 1; i++)
        {
            if (_pathTransforms[i] == null || _pathTransforms[i + 1] == null)
            {
                //Debug.LogWarning($"경로 포인트 {i} 또는 {i + 1}이 null입니다.");
                continue;
            }

            Vector3 segmentStart = _pathTransforms[i].position;
            Vector3 segmentEnd = _pathTransforms[i + 1].position;
            float segmentLength = Vector3.Distance(segmentStart, segmentEnd);

            if (accumulatedDistance + segmentLength >= targetDistance)
            {
                float distanceInSegment = targetDistance - accumulatedDistance;
                float t = segmentLength > 0 ? distanceInSegment / segmentLength : 0;

                Vector3 position = Vector3.Lerp(segmentStart, segmentEnd, t);
                direction = segmentLength > 0 ? (segmentEnd - segmentStart).normalized : Vector3.forward;

                return (position, direction);
            }

            accumulatedDistance += segmentLength;
        }

        int lastIndex = _pathTransforms.Length - 1;
        Vector3 lastPos = _pathTransforms[lastIndex].position;

        if (lastIndex > 0 && _pathTransforms[lastIndex - 1] != null)
        {
            Vector3 prevPos = _pathTransforms[lastIndex - 1].position;
            direction = (lastPos - prevPos).normalized;
        }
        else
        {
            direction = _pathTransforms[lastIndex].forward;
        }

        float overflow = targetDistance - accumulatedDistance;
        Vector3 extendedPosition = lastPos + direction * overflow;

        return (extendedPosition, direction);
    }

    public T GetFrontCharacter()
    {
        if (_line.Count == 0) return null;
        return _line[0];
    }
}