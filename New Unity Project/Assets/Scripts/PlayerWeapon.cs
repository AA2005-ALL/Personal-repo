using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using TMPro;


public class PlayerWeapon : NetworkBehaviour
{
    [SerializeField] NetworkObject projectilePrefab;
    [SerializeField] NetworkObject muzzleFlashPrefab;
    [SerializeField] NetworkObject grenadePrefab;

    [SerializeField] GameObject predictedProjectilePrefab;
    private PlayerNetworkData networkData;
    [SerializeField] Transform firePoint;
    [SerializeField] float fireInterval = 0.25f;

    [SerializeField] TMP_Text ammoDisplay;

    [SerializeField] TMP_Text grenadeCount;
    public NetworkVariable<int> maxAmmoInClip = new NetworkVariable<int>(30);
    public NetworkVariable<int> ammoInClip = new NetworkVariable<int>(30);

    public NetworkVariable<int> grenadeAmount = new NetworkVariable<int>(1);

    public NetworkVariable<int> maxGrenadeCount = new NetworkVariable<int>(2);
    public NetworkVariable<int> totalAmmoRemaining = new NetworkVariable<int>(120);

    public int damageDealt = 10;

    public PlayerInputs controls;
    private float nextFireTime;
    public NetworkVariable<int> currentWeapon = new NetworkVariable<int>(0);
    private int nextShotId;
    private Dictionary<int, PredictedProjectile> predictedShots = new Dictionary<int, PredictedProjectile>();

    private AudioSource reloadAudio;

    private void Awake()
    {
        controls = new PlayerInputs();
        networkData = GetComponent<PlayerNetworkData>();
        reloadAudio = GetComponent<AudioSource>();
        ammoDisplay = transform.GetChild(0).GetChild(1).GetComponent<TMP_Text>();
        grenadeCount = transform.GetChild(0).GetChild(2).GetComponent<TMP_Text>();
    }

    private void OnAmmoValueChanged(int previousValue, int newValue)
    {
        updateAmmoUI();
    }

 

    private void OnWeaponChanged(int previousWeapon, int newWeapon)
    {
        updateWeapon();
    }


    public PredictedProjectile FindPredictedShot(int shotId)
    {
        predictedShots.TryGetValue(shotId, out PredictedProjectile shot);
        return shot;
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            controls.Player.Enable();
        }

        ammoInClip.OnValueChanged += OnAmmoValueChanged;
        totalAmmoRemaining.OnValueChanged += OnAmmoValueChanged;
        maxAmmoInClip.OnValueChanged += OnAmmoValueChanged;
        currentWeapon.OnValueChanged += OnWeaponChanged;
        grenadeAmount.OnValueChanged += OnAmmoValueChanged;

        updateAmmoUI();
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            controls.Player.Disable();
        }

        ammoInClip.OnValueChanged -= OnAmmoValueChanged;
        totalAmmoRemaining.OnValueChanged -= OnAmmoValueChanged;
        maxAmmoInClip.OnValueChanged -= OnAmmoValueChanged;
        currentWeapon.OnValueChanged -= OnWeaponChanged;
        grenadeAmount.OnValueChanged -= OnAmmoValueChanged;
    }

    private void Update()
    {
        if (!IsOwner)
        {
            return;
        }

        if (!networkData.IsAlive.Value)
        {
            return;
        }

        //Ensures that a negative ammo remaining can't appear in UI
        if (totalAmmoRemaining.Value <= 0)
        {
            totalAmmoRemaining.Value = 0;
        }

        if (controls.Player.SwitchWeapon.WasPressedThisFrame())
        {
            SwitchWeaponRPC();
        }

        if (controls.Player.Fire.WasPressedThisFrame())
        {
            int shotId = nextShotId++;

            if (!IsServer)
            {
                GameObject predicted = Instantiate(predictedProjectilePrefab,firePoint.position, firePoint.rotation);
                predictedShots[shotId] = predicted.GetComponent<PredictedProjectile>();
            }

            requestFireRpc(firePoint.position, firePoint.rotation, shotId);
        }

        if (controls.Player.ThrowGrenade.WasPressedThisFrame())
        {
            throwGrenadeRPC();
        }

        if (controls.Player.Reload.WasPressedThisFrame())
        {
            reloadRPC();
        }
    }

    [Rpc(SendTo.Server)]
    private void requestFireRpc(Vector3 spawnPosition, Quaternion spawnRotation, int ShotID)
    {
        if (!networkData.IsAlive.Value)
        {
            return;
        }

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
        projectileData.InitialiseForPlayer(OwnerClientId, NetworkObjectId, ShotID);

        projectile.Spawn();
        muzzleFlash.Spawn();

        ammoInClip.Value--;

        updateAmmoUI();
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

        reloadAudio.Play();

        int ammoToAddToClip = maxAmmoInClip.Value - ammoInClip.Value;

        totalAmmoRemaining.Value -= ammoToAddToClip;

        ammoInClip.Value = ammoInClip.Value + ammoToAddToClip;

        updateAmmoUI();
    }

    [Rpc(SendTo.Server)]
    private void throwGrenadeRPC()
    {
        if (grenadeAmount.Value <= 0)
        {
            grenadeAmount.Value = 0;
            return;
        }

        else
        {
            grenadeAmount.Value--;

            NetworkObject grenade = Instantiate(grenadePrefab, firePoint.transform.position, firePoint.transform.rotation);
            grenade.Spawn();
        }
    }

    private void updateAmmoUI()
    {
        ammoDisplay.text = ammoInClip.Value.ToString() + "/" + totalAmmoRemaining.Value.ToString();
        grenadeCount.text = grenadeAmount.Value.ToString();
    }

    [Rpc(SendTo.Server)]
    private void SwitchWeaponRPC()
    {
        currentWeapon.Value = currentWeapon.Value == 0 ? 1 : 0;
        Debug.Log("This is the current weapon:" + currentWeapon.Value + " This is its damage: " + damageDealt);
    }

    private void updateWeapon()
    {
        if (currentWeapon.Value == 0)
        {
            damageDealt = 10;
            fireInterval = 0.25f;
        }

        else
        {
            damageDealt = 2;
            fireInterval = 0.1f;
        }
    }
}
