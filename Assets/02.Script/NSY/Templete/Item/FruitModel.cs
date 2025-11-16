using UnityEngine;

public class FruitModel : MonoBehaviour
{
    private Transform _transform;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        _transform = transform;
    }

    // Update is called once per frame
    void Update()
    {
        if (_transform.position.y < 0f)
        {
            _transform.position = new Vector3(_transform.position.x, 0.26f, _transform.position.z);
        }
    }
}
