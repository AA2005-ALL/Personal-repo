using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
public class NetworkEnemy : NetworkBehaviour
{
    private int chaseSpeed = 30;
    private float startWaitTime = 4;
    private int walkSpeed = 20;
    private Rigidbody2D rb;

    [SerializeField] NetworkObject projectilePrefab;

    [SerializeField] NetworkObject muzzleFlashPrefab;

    [SerializeField] Transform firePoint;

    private AudioSource painNoise;

    [SerializeField] float fireInterval = 0.25f;
    public NetworkVariable<int> Health = new NetworkVariable<int>(30);

    public NetworkVariable<int> maxAmmoInClip = new NetworkVariable<int>(30);
    public NetworkVariable<int> ammoInClip = new NetworkVariable<int>(30);
    NetworkVariable<int> totalAmmoRemaining = new NetworkVariable<int>(120);

    NetworkVariable<float> m_WaitTime = new NetworkVariable<float>(4);

    NetworkVariable<int> currentSpeed = new NetworkVariable<int>(9);
    private float nextFireTime;
    public int currentWeapon;
    private int nextShotId;
    private Dictionary<int, PredictedProjectile> predictedShots = new Dictionary<int, PredictedProjectile>();

    private bool isPlayerInRange;

    private float viewRadius = 100;
    private float viewAngle = 90;

    [SerializeField] private LayerMask whatIsPlayer;
    [SerializeField] private LayerMask whatIsObstacle;

    [SerializeField] private GameObject[] patrolPoints;
    [SerializeField] private int patrolPointIndex;

    Vector3 target; 

    Vector2 direction;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        isPlayerInRange = false;
        patrolPoints = GameObject.FindGameObjectsWithTag("Patrol points");
        target = patrolPoints[Random.Range(0, patrolPoints.Length)].transform.position;
        painNoise = GetComponent<AudioSource>();
    }

    public override void OnNetworkSpawn()
    {
        Health.OnValueChanged += OnHealthchanged;
    }

    public override void OnNetworkDespawn()
    {
        Health.OnValueChanged -= OnHealthchanged;
    }

    private void OnHealthchanged(int previous, int current)
    {
        painNoise.Play();
    }

    private void FixedUpdate()
    {
        if (!IsServer)
        {
            return;
        }

        direction = ((Vector2)target - rb.position).normalized;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        //Applies an offset so the enemy is aiming properly as without it they aimed 90 degrees off.
        float offset = angle - 90;

        Quaternion rotationToTarget = Quaternion.Euler(0f, 0f, offset);

        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotationToTarget, 90);


        if(ammoInClip.Value == 0)
        {
            reloadRPC();
        }

        //Checks what the enemy can see at all times
        EnvironmentView();

        if(isPlayerInRange)
        {
            Chasing();
        }

        else 
        {
            Patrolling();
        }

        rb.MovePosition(rb.position + direction * currentSpeed.Value * Time.fixedDeltaTime);
    }

    [Rpc(SendTo.Server)]
    private void requestFireRpc(Vector3 spawnPosition, Quaternion spawnRotation, int ShotID)
    {
        if (Time.time < nextFireTime)
        {
            return;
        }

        if (ammoInClip.Value <= 0)
        {
            return;
        }

        int shotId = nextShotId;

        nextFireTime = Time.time + fireInterval;

        NetworkObject projectile = Instantiate(projectilePrefab, spawnPosition, spawnRotation);

        NetworkObject muzzleFlash = Instantiate(muzzleFlashPrefab, spawnPosition, spawnRotation);

        NetwrokProjectile projectileData = projectile.GetComponent<NetwrokProjectile>();
        projectileData.Initialise(NetworkObjectId, ShotID);

        projectile.Spawn();
        muzzleFlash.Spawn();

        ammoInClip.Value--;

        muzzleFlash.Despawn();
    }

    [Rpc(SendTo.Server)]
    private void reloadRPC()
    {
        if (ammoInClip.Value == 30)
        {
            return;
        }

        if (totalAmmoRemaining.Value <= 0)
        {
            totalAmmoRemaining.Value = 0;
            return;
        }

        int ammoToAddToClip = maxAmmoInClip.Value - ammoInClip.Value;

        totalAmmoRemaining.Value -= ammoToAddToClip;

        ammoInClip.Value = ammoInClip.Value + ammoToAddToClip;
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

    void EnvironmentView()
    {
        //Defines the range for whether a player can be seen or not 
        Collider2D[] playerInRange = Physics2D.OverlapCircleAll(transform.position, viewRadius, whatIsPlayer);

        for (int i = 0; i < playerInRange.Length; i++)
        { 
            Transform playerPos = playerInRange[i].transform;

            //Checks if player is withing the view angle 
            if (Vector2.Angle(transform.forward, direction) < viewAngle / 2)
            { 
                float distanceToPlayer = Vector3.Distance(transform.position, playerPos.position);

                //Checks that there are no obstacles between the enemy and player
                if (!Physics2D.Raycast(transform.position, direction, distanceToPlayer, whatIsObstacle))
                {
                    isPlayerInRange = true;
                }

                else
                {
                    isPlayerInRange = false;
                }
            }

            //Checks if the player is far enough away to be out of the enemies view radius
            if (Vector3.Distance(transform.position, playerPos.position) > viewRadius)
            { 
                isPlayerInRange = false;
            }
        }
    }

    private void Patrolling()
    {
        currentSpeed.Value = walkSpeed;

        target = patrolPoints[patrolPointIndex].transform.position;

        //Makes the enemy wait for a few second then gets them to start moving to their next patrol point
        if (Vector3.Distance(transform.position, patrolPoints[patrolPointIndex].transform.position) <= 1)
        {
             if (m_WaitTime.Value <= 0)
             {
                nextPatrolPoint();
                m_WaitTime.Value = startWaitTime;
             }
             else
             {
                m_WaitTime.Value -= Time.deltaTime;
             }
        }
    }


    public void nextPatrolPoint()
    {
        //Sets the patrolPointIndex to the the next point if the next point is not outwith the length of the index 
        patrolPointIndex = Random.Range(0, patrolPoints.Length);

        target = patrolPoints[patrolPointIndex].transform.position;
    }

    void Chasing()
    {
        currentSpeed.Value = chaseSpeed;

        PlayerNetworkData nearestPlayer = FindNearestPlayer();

        target = nearestPlayer.transform.position;

        //Gets the enemy to wait and if they don't see a player again in that time they go back to patrolling
        if (m_WaitTime.Value <= 0 && Vector3.Distance(transform.position, nearestPlayer.transform.position) >= 200f)
        {
           m_WaitTime.Value = startWaitTime;
        }

        //Shoots at the player if they are close enough
        if (Vector3.Distance(transform.position, nearestPlayer.transform.position) <= 80f)
        {
            int shotID = nextShotId++;

            requestFireRpc(firePoint.position, firePoint.rotation, shotID);
        }
    }

    public bool TakeDamage(int damage)
    {
        if (!IsServer)
        {
            return false;
        }

        Health.Value = Mathf.Max(0, Health.Value - damage);

        //Gets enemy ready to respawn once they die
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
}