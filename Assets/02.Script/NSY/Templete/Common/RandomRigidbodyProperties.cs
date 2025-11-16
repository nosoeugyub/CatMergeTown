using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class RandomRigidbodyProperties : MonoBehaviour
{
    private Rigidbody rb;

    [Header("기본값")]
    public float baseMass = 2f;
    public float baseDrag = 1f;
    public float baseAngularDrag = 1f;

    [Header("랜덤 범위 (±비율)")]
    [Range(0f, 0.5f)] public float variation = 0.2f;
    // 예: 0.2면 ±20% 랜덤

    private void OnEnable()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();

        // 랜덤 비율 계산 (예: 0.9~1.1)
        float massFactor = Random.Range(1f - variation, 1f + variation);
        float dragFactor = Random.Range(1f - variation, 1f + variation);
        float angularFactor = Random.Range(1f - variation, 1f + variation);

        rb.mass = baseMass * massFactor;
        rb.drag = baseDrag * dragFactor;
        rb.angularDrag = baseAngularDrag * angularFactor;
    }

    private void Update()
    {
        if (this.transform.parent != null)
        {
            this.transform.localPosition = Utill_Standard.vector3zero;
        }
    }
}
