using UnityEngine;
using UnityEngine.SceneManagement;

public static class CameraCache
{
    private static Camera _mainCamera;

    static CameraCache()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            _mainCamera = null;
        };
    }

    public static Camera Main
    {
        get
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }
            return _mainCamera;
        }
    }

    // 안전한 사용을 위한 헬퍼
    public static bool TryGetMain(out Camera camera)
    {
        camera = Main;
        return camera != null;
    }
}