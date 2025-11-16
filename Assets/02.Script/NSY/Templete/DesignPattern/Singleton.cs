using UnityEngine;
using UnityEngine.SceneManagement;

namespace ALBUSDEV
{
    public abstract class Singleton<T> : MonoBehaviour where T : UnityEngine.Component
    {
        protected static T instance;

        public static T Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindObjectOfType<T>();
                    if (instance == null)
                    {
                        GameObject singletonObject = new GameObject(typeof(T).Name);
                        instance = singletonObject.AddComponent<T>();
                        //DontDestroyOnLoad(singletonObject);
                    }
                }

                return instance;
            }
        }

        protected virtual void Awake()
        {
            if (instance == null)
            {
                instance = this as T;
                //DontDestroyOnLoad(gameObject);
            }
            //else if (instance != this)
            //{
            //    Destroy(gameObject); // 이미 다른 인스턴스가 존재하면 이 객체를 파괴
            //}
        }

        protected virtual void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        protected virtual void OnDestroy()
        {
            if (instance == this)
            {
                instance = null; 
            }
        }

        protected virtual void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (instance != null && instance.gameObject != gameObject)
            {
                Destroy(gameObject);
            }
        }
    }
}
