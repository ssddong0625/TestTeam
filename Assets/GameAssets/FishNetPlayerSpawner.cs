using UnityEngine;
using FishNet;
using FishNet.Object;
using FishNet.Connection;
using FishNet.Transporting;

public class FishNetPlayerSpawner : MonoBehaviour
{
    [Header("Assign in Inspector")]
    public NetworkObject playerPrefab;
    public Transform[] spawnPoints;

    private ISessionService _sessionService;

    private void Awake()
    {
        _sessionService = FindFirstObjectByType<LocalSessionService>();
        if (_sessionService == null)
        {
            GameObject sessionObject = new GameObject("LocalSessionService");
            _sessionService = sessionObject.AddComponent<LocalSessionService>();
        }

        TetherChainSystem.EnsureExists();
    }

    private void OnEnable()
    {
        if (InstanceFinder.ServerManager != null)
            InstanceFinder.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
    }

    private void OnDisable()
    {
        if (InstanceFinder.ServerManager != null)
            InstanceFinder.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
    }

    private void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped)
        {
            _sessionService?.UnregisterParticipant(conn);
            return;
        }

        if (args.ConnectionState != RemoteConnectionState.Started)
            return;

        if (conn.FirstObject != null)
            return;

        if (playerPrefab == null)
        {
            Debug.LogError("[Spawner] playerPrefab이 비어있어!");
            return;
        }

        Vector3 pos = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform spawnPoint = spawnPoints[Random.Range(0, spawnPoints.Length)];
            if (spawnPoint != null)
            {
                pos = spawnPoint.position;
                rot = spawnPoint.rotation;
            }
        }

        pos = ResolveGroundedSpawnPosition(pos, rot);

        NetworkObject playerObject = Instantiate(playerPrefab, pos, rot);
        InstanceFinder.ServerManager.Spawn(playerObject, conn);

        PlayerFishNetStateMachine stateMachine = playerObject.GetComponent<PlayerFishNetStateMachine>();
        if (stateMachine != null && _sessionService != null)
        {
            int order = _sessionService.RegisterParticipant(conn, stateMachine);
            stateMachine.SetSessionOrderServer(order);
            TetherChainSystem.EnsureExists().RegisterPlayer(stateMachine);
        }

        Debug.Log("[Spawner] Player Spawn 완료!");
    }

    private Vector3 ResolveGroundedSpawnPosition(Vector3 desiredPosition, Quaternion rotation)
    {
        Vector3 rayOrigin = desiredPosition + (Vector3.up * 5f);
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hitInfo, 20f, ~0, QueryTriggerInteraction.Ignore))
            return hitInfo.point + new Vector3(0f, 0.02f, 0f);

        return desiredPosition;
    }
}
