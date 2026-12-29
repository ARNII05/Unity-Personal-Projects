using UnityEngine;

public class EnemyManager : MonoBehaviour
{
    private static EnemyManager instance;

    public static EnemyManager Instance => instance;

    [SerializeField] private Wolf wolf;
    [SerializeField] private Owl owl;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    public Wolf Wolf => wolf;
    public Owl Owl => owl;

    public EnemyType SelectMainEnemy(EnemyType selectedEnemy)
    {
        if (selectedEnemy != EnemyType.None)
            return selectedEnemy;

        return Random.Range(0, 2) == 0
            ? EnemyType.Wolf
            : EnemyType.Owl;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public void InitializeMainEnemy(EnemyType enemyType)
    {
        switch (enemyType)
        {
            case EnemyType.Wolf:
                wolf.Init();
                break;

            case EnemyType.Owl:
                owl.Init();
                break;

            default:
                Debug.LogError("Main enemy is None");
                break;
        }
    }
}
