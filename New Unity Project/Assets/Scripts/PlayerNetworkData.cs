using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System;

public class PlayerNetworkData : NetworkBehaviour
{
    [SerializeField] TMP_Text playerInfoText;

    public NetworkVariable<FixedString64Bytes> PlayerName = new NetworkVariable<FixedString64Bytes>("Player");

    public NetworkVariable<float> FacingAngle = new NetworkVariable<float>(0f);

    [SerializeField] public Transform playerVisual;

    [SerializeField] GameObject invincibilityBubble;

    [SerializeField] Slider healthBar;

    [SerializeField] Canvas spectatorView;

    [SerializeField] Canvas gameplayView;

    public NetworkVariable<int> Health = new NetworkVariable<int>(100);

    public NetworkVariable<bool> IsAlive = new NetworkVariable<bool>(true);

    public NetworkVariable<bool> IsReady = new NetworkVariable<bool>(false);

    public NetworkVariable<bool> IsPlaying = new NetworkVariable<bool>(false);

    public NetworkVariable<int> Score = new NetworkVariable<int>(0);

    public NetworkVariable<bool> justRespawned = new NetworkVariable<bool>(false);

    private NetworkVariable<bool> usingUltAbility = new NetworkVariable<bool>(false);

    [SerializeField] float respawnDelay = 3f;

    [SerializeField] float spawnInvincibilityDelay = 3f;

    private float ultInvincibiltyDelay = 5f;

    public NetworkVariable<float> RespawnTime = new NetworkVariable<float>(0f);

    public NetworkVariable<float> InvincibilityTimer = new NetworkVariable<float>(0f);

    private NetworkVariable<float> ultCooldown = new NetworkVariable<float>(60f);

    private NetworkGameManager gameManager;

    private PlayerInputs controls;

    private void Awake()
    {
        controls = new PlayerInputs();
    }

    public override void OnNetworkSpawn()
    {
        Debug.Log($"Spawned {OwnerClientId} | " + $"Name: {PlayerName.Value} | " + $"Health: {Health.Value} | " + $"Score: {Score.Value}");

        playerInfoText = GetComponentInChildren<TMP_Text>();

        invincibilityBubble = transform.GetChild(0).GetChild(3).gameObject;

        healthBar = GetComponentInChildren<Slider>();

        gameManager = GameObject.FindWithTag("GameManager").GetComponent<NetworkGameManager>();

        if (IsOwner)
        {
            controls.Player.Enable();
        }

        GameObject spectatorview = GameObject.FindWithTag("Spectator");

        GameObject gameplayview = GameObject.FindWithTag("Gameplay");

        if(spectatorview == null)
        {
            Debug.LogError("No spectator view");
        }

        else
        {
            spectatorView = spectatorview.GetComponent<Canvas>();
            spectatorView.GetComponent<Canvas>().enabled = false;
        }

        if(gameplayview == null)
        {
            Debug.LogError("No gameplay view either");
        }

        else
        {
            gameplayView  = gameplayview.GetComponent<Canvas>();
            gameplayView.GetComponent<Canvas>().enabled = false;
        }

        if(gameManager == null)
        {
            Debug.LogError("No GameManager");
        }

        if(controls == null)
        {
            Debug.LogError("Controls are null");
        }

        //Subscribes to all networked variables with a starting value
        PlayerName.OnValueChanged += OnNameChanged;
        Health.OnValueChanged += OnIntValueChanged;
        IsAlive.OnValueChanged += OnAliveChanged;
        IsReady.OnValueChanged += OnReadyChanged;
        IsPlaying.OnValueChanged += OnPlayingChanged;
        Score.OnValueChanged += OnIntValueChanged;
        FacingAngle.OnValueChanged += OnFacingAngleChanged;
        ultCooldown.OnValueChanged += OnUltTimerChanged;

        UpdatePlayerDisplay();

        ApplyFacingAngle(FacingAngle.Value);


        if (!IsOwner)
        {
            return;
        }

        //Starts the session and sets the player name 

        string requestedName = gameManager.GetPlayerName();

        if (string.IsNullOrWhiteSpace(requestedName))
        {
            requestedName = $"Player {OwnerClientId}";
        }

        RegisterSessionRpc(new FixedString64Bytes(gameManager.GetSessionId()));

        SetPlayerNameRpc(new FixedString64Bytes(requestedName));
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            controls.Player.Disable();
        }

        //Unsubscribes from the Network variables on the despawned player
        PlayerName.OnValueChanged -= OnNameChanged;
        Health.OnValueChanged -= OnIntValueChanged;
        IsAlive.OnValueChanged -= OnAliveChanged;
        IsReady.OnValueChanged -= OnReadyChanged;
        IsPlaying.OnValueChanged -= OnPlayingChanged;
        Score.OnValueChanged -= OnIntValueChanged;
        FacingAngle.OnValueChanged -= OnFacingAngleChanged;
        ultCooldown.OnValueChanged -= OnUltTimerChanged;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowInvincibiltyRPC()
    {
        invincibilityBubble.SetActive(true);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void HideInvincibiltyRPC()
    {
        invincibilityBubble.SetActive(false);
    }

    private void OnNameChanged(FixedString64Bytes previousValue, FixedString64Bytes newValue)
    {
        UpdatePlayerDisplay();

        if (gameManager == null)
        {
            Debug.LogError("Can't find game manager");
            return;
        }

        else
        {
            gameManager.UpdateLeaderboard();
        }
    }

    private void OnPlayingChanged(bool previousValue, bool newValue)
    {
        UpdatePlayerDisplay();
    }

    private void OnUltTimerChanged(float previous, float current)
    {
         UpdatePlayerDisplay();
    }

    private void OnIntValueChanged(int previousValue, int newValue)
    {
        UpdatePlayerDisplay();

        if (gameManager == null)
        {
            Debug.LogError("Can't find game manager");
            return;
        }

        else
        {
            gameManager.UpdateLeaderboard();
        }
    }

    private void OnFacingAngleChanged(float oldAngle, float newAngle)
    {
        //The owner already rotates immediately in PlayerController.

        if (IsOwner)
        {
            return;
        }

        ApplyFacingAngle(newAngle);
    }

    private void OnReadyChanged(bool oldValue, bool newValue)
    {
        UpdatePlayerDisplay();
    }

    private void ApplyFacingAngle(float angle)
    {
        if (playerVisual == null)
        {
            return;
        }

        playerVisual.localRotation =
        Quaternion.Euler(0f, 0f, angle);
    }

    private void UpdatePlayerDisplay()
    {
        if (playerInfoText == null)
        {
            return;
        }

        string status = "";

        if (!IsAlive.Value)
        {
            status = "\nDEAD";
        }

        string readyStatus = IsPlaying.Value ? "PLAYING" : (IsReady.Value ? "READY" : "NOT READY");

        if(ultCooldown.Value > 0)
        {
            playerInfoText.text = $"{PlayerName.Value}\n" + $"Score: {Score.Value}\n" + $"Ult ready in: {Math.Round(ultCooldown.Value)}\n" + readyStatus + status;
        }

        //Ensures players don't see a negative ult cooldown 
        else
        {
            playerInfoText.text = $"{PlayerName.Value}\n" + $"Score: {Score.Value}\n" + "Ult ready in: 0\n" + readyStatus + status;
        }

        healthBar.value = Health.Value;
    }

    private void UpdateServerPlayerRecord()
    {
        if (!IsServer)
        {
            return;
        }

        if (gameManager == null)
        {
            return;
        }

        //Keeps the server up to date with each players name and score
        gameManager.UpdatePlayerRecord(OwnerClientId,PlayerName.Value.ToString(), Score.Value);
    }

    private void OnAliveChanged(bool previousValue, bool newValue)
    {
        UpdatePlayerDisplay();
        UpdateAliveDisplay();

        if (!newValue)
        {
            UnityEngine.Debug.Log($"{PlayerName.Value} is now dead on this client.");
        }
    }

    [Rpc(SendTo.Server)]
    private void SetPlayerNameRpc(FixedString64Bytes newName)
    {
        string value = newName.ToString().Trim();

        if (string.IsNullOrEmpty(value))
        {
            value = $"Player {OwnerClientId}";
        }

        if (value.Length > 16)
        {
            value = value.Substring(0, 16);
        }

        PlayerName.Value = new FixedString64Bytes(value);
        UpdateServerPlayerRecord();
    }

    [Rpc(SendTo.Server)]
    public void SetFacingAngleRpc(float angle)
    {
        FacingAngle.Value = angle;
    }

    public bool TakeDamage(int damage)
    {
        if (!IsServer)
        {
            return false;
        }

        //Doesn't alow damage to be taken if player has been given invincibilty 
        if (!IsAlive.Value || justRespawned.Value == true || usingUltAbility.Value == true)
        {
            return false;
        }

        Health.Value = Mathf.Max(Health.Value - damage, 0);

        if (Health.Value == 0)
        {
            IsAlive.Value = false;
            RespawnTime.Value = (float)NetworkManager.ServerTime.Time + respawnDelay;
            Debug.Log($"{PlayerName.Value} has died.");
            return true;
        }

        return false;
    }

    public void AddScore(int amount)
    {
        if (!IsServer)
            return;

        Score.Value += amount;
        UpdateServerPlayerRecord();
    }

    //Used to recall a disconnected players score
    public void RestoreScore(int score)
    {
        if (!IsServer)
        {
            return;
        }

        Score.Value = score;
    }

    private void UpdateAliveDisplay()
    {
        if (playerVisual != null)
        {
            playerVisual.gameObject.SetActive(IsAlive.Value);
        }

        if(!IsOwner)
        {
            return;
        }

        //Puts player back into gameplay view
        if(IsAlive.Value == true)
        {
            gameplayView.GetComponent<Canvas>().enabled = true;
            spectatorView.GetComponent<Canvas>().enabled = false;
        }

        //Puts player in spectator view
        else
        {
            gameplayView.GetComponent<Canvas>().enabled = false;
            spectatorView.GetComponent<Canvas>().enabled = true;
        }
    }

    [Rpc(SendTo.Owner)]
    private void TeleportPlayerRpc(Vector3 position)
    {
        transform.position = position;
    }

    private void Respawn()
    {
        SpawnManager spawnManager = FindFirstObjectByType<SpawnManager>();

        if (spawnManager == null)
        {
            return;
        }

        Transform spawnPoint = spawnManager.GetRandomSpawnPoint();

        if (spawnPoint == null)
        {
            return;
        }

        TeleportPlayerRpc(spawnPoint.position);

        Health.Value = 100;

        //Gives players temporary respawn invincibilty 
        IsAlive.Value = true;

        justRespawned.Value = true;

        InvincibilityTimer.Value = Time.time + spawnInvincibilityDelay;
    }

    private void UpdateInvincibilityTimer()
    {
        //This variable changes based on if the player has just respawned or if they're using their shield 
        float timeTillNotInvincible = InvincibilityTimer.Value - Time.time;

        //Lets everyone know how long this player is invincible for
        if (IsAlive.Value == true)
        {
            playerInfoText.text = "Invincible for: " + Math.Round(timeTillNotInvincible).ToString();
        }

        //Resets invincibility values
        if (timeTillNotInvincible <= 0)
        {
            justRespawned.Value = false;
            usingUltAbility.Value = false;
            ultCooldown.Value = 60;
            HideInvincibiltyRPC();
            InvincibilityTimer.Value = 0;
        }
    }

    public void SetPlaying()
    {
        if (!IsServer)
        {
            Debug.LogWarning("IsPlaying is never true");
            return;
        }

        IsPlaying.Value = true;
    }

    private void UpdateRespawnDisplay()
    {
        if (playerInfoText == null)
        {
            return;
        }

        if (IsAlive.Value)
        {
            return;
        }

        float remainingTime = RespawnTime.Value - (float)NetworkManager.ServerTime.Time;
        int secondsRemaining = Mathf.CeilToInt(remainingTime);
        secondsRemaining = Mathf.Max(secondsRemaining, 0);
        playerInfoText.text = $"{PlayerName.Value}\n" + $"Score: {Score.Value}\n" + $"DEAD\n" + $"Respawning in {secondsRemaining}...";
    }

    [Rpc(SendTo.Server)]
    private void RegisterSessionRpc(FixedString64Bytes sessionId)
    {
        if (gameManager == null)
        {
            Debug.LogError("Missing game manager");
            return;
        }

        gameManager.RegisterPlayerSession(OwnerClientId, sessionId.ToString());
    }

    [Rpc(SendTo.Server)]
    private void ToggleReadyRpc()
    {
        if (gameManager == null || gameManager.MatchStarted)
        {
            return;
        }

        IsReady.Value = !IsReady.Value;

        if (gameManager != null)
        {
            gameManager.CheckAllPlayersReady();
        }
    }

    private void Update()
    {
        if (!IsAlive.Value)
        {
            UpdateRespawnDisplay();
        }

        //Readies the player up
        if (IsOwner && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            ToggleReadyRpc();
        }

        //Ensures players can't just wait the cooldown time then start the game with their ability straight away
        if (gameManager.MatchStarted)
        {
            ultCooldown.Value -= Time.deltaTime;
        }

        if (!IsServer)
        {
            return;
        }

        //Activates players shield ability 
        if (ultCooldown.Value <= 0 && controls.Player.useUlt.WasPressedThisFrame())
        {
            usingUltAbility.Value = true;
            ShowInvincibiltyRPC();
            InvincibilityTimer.Value = Time.time + ultInvincibiltyDelay;
            UpdateInvincibilityTimer();
        }

        if (!IsAlive.Value && NetworkManager.ServerTime.Time >= RespawnTime.Value)
        {
            Respawn();
            ShowInvincibiltyRPC();
        }

        //Makes player invincible if they have just respawned or if they're using their shield
        if (justRespawned.Value == true || usingUltAbility.Value == true)
        {
            UpdateInvincibilityTimer();
        }
    }
}
