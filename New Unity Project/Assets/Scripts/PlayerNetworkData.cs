using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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

    [SerializeField] float respawnDelay = 3f;

    [SerializeField] float spawnInvincibilityDelay = 3f;

    public NetworkVariable<float> RespawnTime = new NetworkVariable<float>(0f);

    public NetworkVariable<float> InvincibilityTimer = new NetworkVariable<float>(0f);

    private int playerCount;

    public override void OnNetworkSpawn()
    {
        Debug.Log($"Spawned {OwnerClientId} | " + $"Name: {PlayerName.Value} | " + $"Health: {Health.Value} | " + $"Score: {Score.Value}");

        playerInfoText = GetComponentInChildren<TMP_Text>();

        invincibilityBubble = transform.GetChild(0).GetChild(3).gameObject;

        healthBar = GetComponentInChildren<Slider>();

        GameObject spectatorview = GameObject.FindWithTag("Spectator");

        GameObject gameplayview = GameObject.FindWithTag("Gameplay");

        if(spectatorview == null)
        {
            Debug.LogError("No spectator view");
        }

        else
        {
            spectatorView = spectatorview.GetComponent<Canvas>();
        }

        if(gameplayview == null)
        {
            Debug.LogError("No gameplay view either");
        }

        else
        {
            gameplayView  = gameplayview.GetComponent<Canvas>();
        }

        //Sets all networked variables with a starting value
        PlayerName.OnValueChanged += OnNameChanged;
        Health.OnValueChanged += OnIntValueChanged;
        IsAlive.OnValueChanged += OnAliveChanged;
        IsReady.OnValueChanged += OnReadyChanged;
        IsPlaying.OnValueChanged += OnPlayingChanged;
        Score.OnValueChanged += OnIntValueChanged;
        FacingAngle.OnValueChanged += OnFacingAngleChanged;

        UpdatePlayerDisplay();

        ApplyFacingAngle(FacingAngle.Value);


        if (!IsOwner)
        {
            return;
        }

        //Starts the session and sets the player name 
        NetworkGameManager gameManager = FindFirstObjectByType<NetworkGameManager>();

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
        //Unsubscribes from the Network variables on the despawned player
        PlayerName.OnValueChanged -= OnNameChanged;
        Health.OnValueChanged -= OnIntValueChanged;
        IsAlive.OnValueChanged -= OnAliveChanged;
        IsReady.OnValueChanged -= OnReadyChanged;
        IsPlaying.OnValueChanged -= OnPlayingChanged;
        Score.OnValueChanged -= OnIntValueChanged;
        FacingAngle.OnValueChanged -= OnFacingAngleChanged;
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

        NetworkGameManager gameManager = FindFirstObjectByType<NetworkGameManager>();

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

    private void OnIntValueChanged(int previousValue, int newValue)
    {
        UpdatePlayerDisplay();

        NetworkGameManager gameManager = FindFirstObjectByType<NetworkGameManager>();

        if(gameManager == null)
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

        playerInfoText.text = $"{PlayerName.Value}\n" + $"Score: {Score.Value}\n" + readyStatus + status;

        healthBar.value = Health.Value;
    }

    private void UpdateServerPlayerRecord()
    {
        if (!IsServer)
        {
            return;
        }

        NetworkGameManager gameManager = FindFirstObjectByType<NetworkGameManager>();

        if (gameManager == null)
        {
            return;
        }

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

        if (!IsAlive.Value || justRespawned.Value == true)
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

        if(IsAlive.Value == true)
        {
            gameplayView.GetComponent<Canvas>().enabled = true;
            spectatorView.GetComponent<Canvas>().enabled = false;
        }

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

        IsAlive.Value = true;

        justRespawned.Value = true;

        InvincibilityTimer.Value = Time.time + spawnInvincibilityDelay;
    }

    private void UpdateInvincibilityTimer()
    {
        float timeTillNotInvincible = InvincibilityTimer.Value - Time.time;

        if (timeTillNotInvincible <= 0)
        {
            justRespawned.Value = false;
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
        //Debug.Log("Showing respawn counter");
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
        NetworkGameManager gameManager = FindFirstObjectByType<NetworkGameManager>();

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
        NetworkGameManager gameManager = FindFirstObjectByType<NetworkGameManager>();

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

        if (IsOwner && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            ToggleReadyRpc();
        }

        if (!IsServer)
        {
            return;
        }

        if (!IsAlive.Value && NetworkManager.ServerTime.Time >= RespawnTime.Value)
        {
            Respawn();
            ShowInvincibiltyRPC();
        }

        if (justRespawned.Value == true)
        {
            UpdateInvincibilityTimer();
        }
    }
}
