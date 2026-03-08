using System.Collections.Generic;
using UnityEngine;

public class TetherDebugBootstrap : MonoBehaviour
{
    [SerializeField] private TetherDebugSettings _settings = new TetherDebugSettings();
    [SerializeField] private DummyStateProfile _profile = new DummyStateProfile
    {
        MirrorOwnerEnvironment = true,
        StartInShipGravity = true,
        StartJetpackActive = false
    };
    [SerializeField] private float _debugLaunchSpeed = 9f;

    private readonly List<DummyTetherPlayer> _spawnedDummies = new List<DummyTetherPlayer>(3);
    private PlayerFishNetStateMachine _owner;
    private bool _spawned;
    private bool _dummyDriveEnabled;

    private void Update()
    {
        if (!_spawned && _settings.enabled)
            TrySpawnDebugChain();

        if (!_spawned || _owner == null)
            return;

        if (Input.GetKeyDown(KeyCode.C) && _spawnedDummies.Count > 0)
        {
            DummyTetherPlayer lastDummy = _spawnedDummies[_spawnedDummies.Count - 1];
            if (lastDummy != null)
            {
                Vector3 launchDirection = _owner.transform.forward;
                lastDummy.LaunchDebug(launchDirection, _debugLaunchSpeed);
                Debug.Log("[TetherDebug] Launched last dummy with C.");
            }
        }

        if (Input.GetKeyDown(KeyCode.G))
        {
            _dummyDriveEnabled = !_dummyDriveEnabled;
            for (int i = 0; i < _spawnedDummies.Count; i++)
            {
                DummyTetherPlayer dummy = _spawnedDummies[i];
                if (dummy != null)
                    dummy.SetDebugDriveEnabled(_dummyDriveEnabled);
            }
        }
    }

    private void TrySpawnDebugChain()
    {
        PlayerFishNetStateMachine[] players = FindObjectsByType<PlayerFishNetStateMachine>(FindObjectsSortMode.None);
        if (players.Length != 1)
            return;

        _owner = FindOwnerPlayer(players);
        if (_owner == null)
            return;

        _profile.MirrorOwnerEnvironment = _settings.mirrorOwnerEnvironment;

        TetherChainSystem tetherSystem = TetherChainSystem.EnsureExists();
        tetherSystem.SetDebugVisible(_settings.showLinkDebug);
        tetherSystem.ConfigureDebugTether(_settings.debugLinkMaxLength, _settings.debugPullStrength, _settings.debugMaxAppliedAcceleration);
        tetherSystem.RegisterPlayer(_owner);

        SpawnDummies(_owner, tetherSystem);
        _spawned = true;
    }

    private PlayerFishNetStateMachine FindOwnerPlayer(PlayerFishNetStateMachine[] players)
    {
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && players[i].IsOwner)
                return players[i];
        }

        return players.Length > 0 ? players[0] : null;
    }

    private void SpawnDummies(PlayerFishNetStateMachine owner, TetherChainSystem tetherSystem)
    {
        _spawnedDummies.Clear();

        int dummyCount = Mathf.Clamp(_settings.dummyCount, 1, 3);
        for (int i = 0; i < dummyCount; i++)
        {
            Vector3 offset = i < _settings.spawnOffsets.Length
                ? _settings.spawnOffsets[i]
                : new Vector3(1.75f * (i + 1), 0f, 0f);

            Vector3 desiredPosition = owner.transform.position + owner.transform.TransformDirection(offset);
            Vector3 spawnPosition = ResolveGroundedSpawnPosition(desiredPosition);

            GameObject dummyObject = new GameObject($"DummyTetherPlayer_{i + 1}");
            dummyObject.transform.position = spawnPosition;
            dummyObject.transform.rotation = owner.transform.rotation;
            dummyObject.transform.localScale = owner.transform.localScale;
            dummyObject.layer = owner.gameObject.layer;

            DummyTetherPlayer dummy = dummyObject.AddComponent<DummyTetherPlayer>();
            dummy.Initialize(owner.SessionOrder + i + 1, owner.transform, _profile);
            dummy.SetDebugDriveDirection(GetDummyDriveDirection(owner, i));
            dummy.SetDebugDriveStrength(GetDummyDriveStrength(i));
            dummy.SetDebugDriveEnabled(_dummyDriveEnabled);
            tetherSystem.RegisterParticipant(dummy);
            _spawnedDummies.Add(dummy);
        }
    }

    private Vector3 GetDummyDriveDirection(PlayerFishNetStateMachine owner, int index)
    {
        Vector3 localDirection = index < _settings.debugDriveDirections.Length
            ? _settings.debugDriveDirections[index]
            : new Vector3((index % 2 == 0 ? 1f : -1f), 0f, 1f - (0.35f * index));

        localDirection.y = 0f;
        if (localDirection.sqrMagnitude < 0.0001f)
            localDirection = Vector3.forward;

        return owner.transform.TransformDirection(localDirection.normalized);
    }

    private float GetDummyDriveStrength(int index)
    {
        if (index < _settings.debugDriveStrengthMultipliers.Length)
            return _settings.debugDriveStrengthMultipliers[index];

        return 1f + (0.4f * index);
    }

    private Vector3 ResolveGroundedSpawnPosition(Vector3 desiredPosition)
    {
        Vector3 rayOrigin = desiredPosition + (Vector3.up * 5f);
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hitInfo, 20f, ~0, QueryTriggerInteraction.Ignore))
            return hitInfo.point + new Vector3(0f, 0.02f, 0f);

        return desiredPosition;
    }
}
