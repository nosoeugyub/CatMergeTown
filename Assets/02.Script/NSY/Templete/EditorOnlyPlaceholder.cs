using UnityEngine;

[ExecuteAlways]
public class EditorOnlyPlaceholder : MonoBehaviour
{
#if UNITY_EDITOR
    private Transform _parent;
#endif

    private void Awake()
    {
        if (Application.isPlaying)
        {
            Destroy(gameObject);
            return;
        }

#if UNITY_EDITOR
        _parent = transform.parent;
#endif
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (!Application.isPlaying)
            LockTransform();
    }

    private void LockTransform()
    {
        if (_parent != null && transform.parent != _parent)
            transform.SetParent(_parent);

        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
    }
#endif
}
