using Unity.Netcode;
using UnityEngine;
public class TankEnemy : NetworkBehaviour
{
    private float moveSpeed = 10f;
    private Rigidbody2D rb;

    public NetworkVariable<int> Health = new NetworkVariable<int>(130);

    private NetworkVariable<float> attackCooldown = new NetworkVariable<float>(3.0f);

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {
        if (!IsServer)
        {
            return;
        }

        attackCooldown.Value -= Time.fixedDeltaTime;

        PlayerNetworkData target = FindNearestPlayer();

        if (target == null)
        {
            return;
        }

        Vector2 direction = ((Vector2)target.transform.position - rb.position).normalized;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        float offset = angle - 90;

        Quaternion rotationToTarget = Quaternion.Euler(0f, 0f, offset);

        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotationToTarget, 90);

        float attackingDistance = 20f;

        if (Vector3.Distance(transform.position, target.transform.position) <= attackingDistance && attackCooldown.Value <= 0)
        {
            Attack();
        }

        rb.MovePosition(rb.position + direction * moveSpeed * Time.fixedDeltaTime);
    }

    private PlayerNetworkData FindNearestPlayer()
    {
        PlayerNetworkData nearest = null;

        float nearestDistance = float.MaxValue;

        foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
        {
            if (client.PlayerObject == null)
            {
                continue;
            }

            PlayerNetworkData player = client.PlayerObject.GetComponent<PlayerNetworkData>();

            if (player == null || !player.IsAlive.Value)
            {
                continue;
            }

            float distance = Vector2.Distance(transform.position, player.transform.position);

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = player;
            }
        }

        return nearest;
    }

    public bool TakeDamage(int damage)
    {
        if (!IsServer || Health.Value <= 0)
        {
            return false;
        }

        Health.Value = Mathf.Max(0, Health.Value - damage);

        if (Health.Value == 0)
        {
            NetworkGameManager gameManager = FindFirstObjectByType<NetworkGameManager>();

            if (gameManager != null)
            {
                gameManager.ScheduleEnemyRespawn();
            }

            NetworkObject.Despawn(true);

            return true;
        }

        return false;
    }

    private void Attack()
    {
        Debug.Log("Can attack");
        PlayerNetworkData target = FindNearestPlayer();

        target.TakeDamage(40);

        attackCooldown.Value = 3.0f;
    }
}
