using UnityEngine;

public abstract class MonoSingleton<T> : MonoBehaviour where T : MonoSingleton<T>
{
    protected static T _instance;

    public static void ResetSingletonForPlayMode()
    {
        _instance = null;
    }

    public static T Instance
    {
        get
        {
            if (_instance == null)
                _instance = FindObjectOfType<T>();
            return _instance;
        }
    }

    public static bool HasInstance => _instance != null;

    protected virtual void Awake()
    {
        if (_instance != null && _instance != this)
        {
            OnDuplicateDetected();
            return;
        }

        _instance = (T)this;
        OnSingletonAwake();
    }

    protected virtual void OnDestroy()
    {
        if (_instance == this)
            _instance = null;

        OnSingletonDestroy();
    }

    protected virtual void OnSingletonAwake() { }
    protected virtual void OnSingletonDestroy() { }

    protected virtual void OnDuplicateDetected()
    {
        Destroy(gameObject);
    }

    protected static T FindOrCreate(string objectName)
    {
        if (_instance != null)
            return _instance;

        _instance = FindObjectOfType<T>();
        if (_instance != null)
            return _instance;

        GameObject go = new GameObject(string.IsNullOrEmpty(objectName) ? typeof(T).Name : objectName);
        _instance = go.AddComponent<T>();
        return _instance;
    }
}
