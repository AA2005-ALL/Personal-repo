using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

public class grenadeExplosion : NetworkBehaviour
{
    [SerializeField] float speed = 100f;

    [SerializeField] NetworkVariable<float> lifetime = new NetworkVariable<float>(5f);

    [SerializeField] NetworkObject explosionPrefab;

    NetworkVariable<float> despawnTime = new NetworkVariable<float>(1f);
    private Rigidbody2D rb;

    private AudioSource explosionSound;

    private float outerExplosionRadius = 80f;

    private int centralExplosionRadius = 60;

    private int innerExplosionRadius = 40;

    private int minimumDamageRadius = 13;

    private int maxExplosionDamage = 80;

    private int mediumExplosionDamage = 60;

    private int smallExplosionDamage = 40; 

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        explosionSound = GetComponent<AudioSource>();

        if(rb == null)
        {
            Debug.LogError("RB not found");
        }

        if(explosionSound == null)
        {
            Debug.LogError("Explosion sound not found");
        }
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            StartCoroutine(waitToExplode());
        }
    }

    public override void OnNetworkDespawn()
    {

    }


    private void FixedUpdate()
    {
        if (!IsServer)
        {
            return;
        }

        rb.MovePosition(rb.position + (Vector2)transform.up * speed * Time.fixedDeltaTime);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void playExplosionRPC()
    {
        explosionSound.Play();
    }

    IEnumerator waitToExplode()
    {
        yield return new WaitForSeconds(lifetime.Value);

        PlayerNetworkData[] players = FindObjectsByType<PlayerNetworkData>(FindObjectsSortMode.None);
        NetworkEnemy[] enemies = FindObjectsByType<NetworkEnemy>(FindObjectsSortMode.None);
        TankEnemy[] tankEnemies = FindObjectsByType<TankEnemy>(FindObjectsSortMode.None);

        //Player explosion damage
        for (int i = 0; i < players.Length; i++)
        {
            Debug.Log(players[i].transform.position + " This is the distance from this player to the explosion " + Vector3.Distance(transform.position, players[i].transform.position));

            if (Vector3.Distance(transform.position, players[i].transform.position) <= outerExplosionRadius && Vector3.Distance(transform.position, players[i].transform.position) > centralExplosionRadius)
            {
                Debug.Log("Dealing small explosion damage");
                players[i].TakeDamage(smallExplosionDamage);
            }

            if(Vector3.Distance(transform.position, players[i].transform.position) <= centralExplosionRadius && Vector3.Distance(transform.position, players[i].transform.position) > innerExplosionRadius)
            {
                Debug.Log("Dealing medium explosion damage");
                players[i].TakeDamage(mediumExplosionDamage);
            }

            if(Vector3.Distance(transform.position, players[i].transform.position) >= minimumDamageRadius && Vector3.Distance(transform.position, players[i].transform.position) <= innerExplosionRadius)
            {
                Debug.Log("Dealing maximum explosion damage");
                players[i].TakeDamage(maxExplosionDamage);
            }

            if (Vector3.Distance(transform.position, players[i].transform.position) > outerExplosionRadius)
            {
                Debug.Log("Dealing no explosion damage");
                //continue;
            }
        }

        //Enemy explosion damage
        for (int i = 0; i < enemies.Length; i++)
        {
            if (Vector3.Distance(transform.position, enemies[i].transform.position) <= outerExplosionRadius && Vector3.Distance(transform.position, enemies[i].transform.position) > centralExplosionRadius)
            {
                Debug.Log("Dealing small explosion damage to enemy");
                enemies[i].TakeDamage(smallExplosionDamage);
            }

            if (Vector3.Distance(transform.position, enemies[i].transform.position) <= centralExplosionRadius && Vector3.Distance(transform.position, enemies[i].transform.position) > innerExplosionRadius)
            {
                Debug.Log("Dealing medium explosion damage to enemy");
                enemies[i].TakeDamage(mediumExplosionDamage);
            }

            if (Vector3.Distance(transform.position, enemies[i].transform.position) >= minimumDamageRadius && Vector3.Distance(transform.position, enemies[i].transform.position) <= innerExplosionRadius)
            {
                Debug.Log("Dealing maximum explosion damage to enemy");
                enemies[i].TakeDamage(maxExplosionDamage);
            }

            if (Vector3.Distance(transform.position, enemies[i].transform.position) > outerExplosionRadius)
            {
                Debug.Log("Dealing no explosion damage to enemy");
            }
        }

        //Checks if any tank enemies exist before compiling this loop
        if (tankEnemies.Count() != 0)
        {
            //Tank enemy explosion damage
            for (int i = 0; i < tankEnemies.Length; i++)
            {
                if (Vector3.Distance(transform.position, tankEnemies[i].transform.position) <= outerExplosionRadius && Vector3.Distance(transform.position, tankEnemies[i].transform.position) > centralExplosionRadius)
                {
                    Debug.Log("Dealing small explosion damage to tank enemy");
                    tankEnemies[i].TakeDamage(smallExplosionDamage);
                }

                if (Vector3.Distance(transform.position, tankEnemies[i].transform.position) <= centralExplosionRadius && Vector3.Distance(transform.position, tankEnemies[i].transform.position) > innerExplosionRadius)
                {
                    Debug.Log("Dealing medium explosion damage to tank enemy");
                    tankEnemies[i].TakeDamage(mediumExplosionDamage);
                }

                if (Vector3.Distance(transform.position, tankEnemies[i].transform.position) >= minimumDamageRadius && Vector3.Distance(transform.position, tankEnemies[i].transform.position) <= innerExplosionRadius)
                {
                    Debug.Log("Dealing maximum explosion damage to tank enemy");
                    tankEnemies[i].TakeDamage(maxExplosionDamage);
                }

                if (Vector3.Distance(transform.position, tankEnemies[i].transform.position) > outerExplosionRadius)
                {
                    Debug.Log("Dealing no explosion damage to tank enemy");
                }
            }
        }

        //Creates explosion particles and players explosion sound
        NetworkObject explosion = Instantiate(explosionPrefab, transform.position, transform.rotation);
        playExplosionRPC();
        explosion.Spawn();

        yield return new WaitForSeconds(despawnTime.Value);

        //Despawns after explosion is complete
        explosion.Despawn();
        NetworkObject.Despawn();
    }
}
