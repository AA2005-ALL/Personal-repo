using System;
using Unity.Netcode;
using UnityEngine;

public class grenadePickup : NetworkBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {

    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.gameObject.CompareTag("Player"))
        {
            PlayerWeapon playerGrenades = other.gameObject.GetComponent<PlayerWeapon>();

            if (playerGrenades.grenadeAmount.Value <= playerGrenades.maxGrenadeCount.Value)
            {
                playerGrenades.grenadeAmount.Value++;
                NetworkObject.Despawn();
            }

            if (!IsServer)
            {
                return;
            }

            NetworkObject.Despawn();
        }
    }
}
