using System.Collections.Generic;
using UnityEngine;

public class EnemyRegistry : MonoSingleton<EnemyRegistry>
{
    [SerializeField] private bool dontDestroyOnLoad;

    private readonly List<Enemy> enemies = new List<Enemy>();

    public int Count
    {
        get
        {
            PruneNullEntries();
            return enemies.Count;
        }
    }

    protected override void OnSingletonAwake()
    {
        if (dontDestroyOnLoad)
            DontDestroyOnLoad(gameObject);
    }

    protected override void OnDuplicateDetected()
    {
        Debug.LogWarning("Multiple EnemyRegistry instances detected. Destroying duplicate.", this);
        Destroy(this);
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
                snapshot[i].ReturnToPool();
        }
    }

    void PruneNullEntries()
    {
        enemies.RemoveAll(enemy => enemy == null);
    }
}
