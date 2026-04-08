using System.Collections.Generic;
using UnityEngine;

public class EnemyRegistry : MonoBehaviour
{
    private static EnemyRegistry instance;

    [SerializeField] private bool dontDestroyOnLoad;

    private readonly List<Enemy> enemies = new List<Enemy>();

    public static EnemyRegistry Instance
    {
        get
        {
            if (instance == null)
                instance = FindObjectOfType<EnemyRegistry>();

            return instance;
        }
    }

    public int Count
    {
        get
        {
            PruneNullEntries();
            return enemies.Count;
        }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogWarning("Multiple EnemyRegistry instances detected. Destroying duplicate.", this);
            Destroy(this);
            return;
        }

        instance = this;
        if (dontDestroyOnLoad)
            DontDestroyOnLoad(gameObject);
    }

    public void Register(Enemy enemy)
    {
        if (enemy == null)
            return;

        if (!enemies.Contains(enemy))
            enemies.Add(enemy);
    }

    public void Unregister(Enemy enemy)
    {
        if (enemy == null)
            return;

        enemies.Remove(enemy);
    }

    public Enemy GetNearest(Vector3 position)
    {
        PruneNullEntries();

        Enemy bestEnemy = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy == null || !enemy.isActiveAndEnabled)
                continue;

            Vector3 toEnemy = enemy.transform.position - position;
            toEnemy.y = 0f;

            float sqrDistance = toEnemy.sqrMagnitude;
            if (sqrDistance < 0.001f || sqrDistance >= bestDistance)
                continue;

            bestDistance = sqrDistance;
            bestEnemy = enemy;
        }

        return bestEnemy;
    }

    public void ClearAll()
    {
        PruneNullEntries();
        Enemy[] snapshot = enemies.ToArray();
        enemies.Clear();

        for (int i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i] != null)
                Destroy(snapshot[i].gameObject);
        }
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    void PruneNullEntries()
    {
        enemies.RemoveAll(enemy => enemy == null);
    }
}
