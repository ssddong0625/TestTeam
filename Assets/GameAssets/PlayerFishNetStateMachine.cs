using System;
using System.Reflection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public enum ImpactSourceType
{
    Debris = 0,
    Asteroid = 1,
    Projectile = 2
}

public enum ImpactMassClass
{
    Light = 0,
    Heavy = 1
}

public struct ImpactPayload
{
    public Vector3 Direction;
    public float Speed;
    public ImpactMassClass MassClass;
    public ImpactSourceType SourceType;
    public float LinearImpulse;
    public float AngularImpulse;
}

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputReader))]
[RequireComponent(typeof(PlayerSalvageInventory))]
public partial class PlayerFishNetStateMachine : NetworkBehaviour, ITetherParticipant
{
    [Header("Owner refs")]
    public Transform cameraTransform;

    [Header("View")]
    public Vector3 firstPersonCameraLocalPosition = Vector3.zero;
    public Vector3 thirdPersonCameraLocalPosition = new Vector3(0f, 1.6f, -3.25f);
    public Vector3 firstPersonCameraLocalEuler = Vector3.zero;
    public Vector3 thirdPersonCameraLocalEuler = new Vector3(12f, 0f, 0f);
    public float mouseXSensitivity = 3.5f;
    public float mouseYSensitivity = 3f;
    public float minCameraPitch = -75f;
    public float maxCameraPitch = 80f;

    [Header("Ground check (Ship interior)")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.25f;
    public LayerMask groundMask;

    [Header("Shared")]
    public float turnSpeed = 12f;
    public float angularDrag = 10f;
    public float reverseThreshold = 0.35f;
    public float reverseBrakeAcceleration = 22f;
    public float repairDamping = 15f;
    public float draggedDamping = 8f;
    public float brakeDamping = 10f;
    public float impactTumbleDuration = 0.45f;
    public float impactTumbleAngularSpeed = 2.75f;
    public float impactCooldownSeconds = 0.18f;
    public float impactRecoverySeconds = 0.7f;
    public float impactControlPenalty = 0.45f;
    public float debrisImpactImpulse = 4.5f;
    public float asteroidImpactImpulse = 10f;
    public float debrisAngularImpulse = 2.5f;
    public float asteroidAngularImpulse = 4f;
    public float impactShakeDuration = 0.22f;
    public float impactShakeMagnitude = 0.12f;

    [Header("Ship (Gravity ON) movement")]
    public float groundMaxSpeed = 6f;
    public float groundAcceleration = 20f;
    public float jumpImpulse = 6f;
    public float groundDrag = 0f;
    public float groundStrafeSpeedMultiplier = 0.82f;
    public float groundBackwardSpeedMultiplier = 0.72f;
    public float groundDiagonalTurnBias = 0.35f;

    [Header("Space (ZeroG drift)")]
    public float zeroGMaxSpeed = 6f;
    public float driftAccel = 6f;
    public float zeroGReverseAccelerationMultiplier = 1.6f;
    public float zeroGDamping = 0f;
    public float zeroGDrag = 0f;

    [Header("Jetpack (ZeroG)")]
    public float jetpackMaxSpeed = 10f;
    public float jetpackPlanarAccel = 18f;
    public float jetpackVerticalAccel = 7f;
    public float jetpackDamping = 0f;
    public float jetpackDrag = 0f;
    public float jetpackBoostAccelerationMultiplier = 1.65f;
    public float jetpackBoostSpeedMultiplier = 1.45f;

    [Header("Fuel")]
    public float maxFuel = 100f;
    public float boostFuelBurnPerSecond = 14f;
    public bool startWithJetpackEquipped = true;

    [Header("Jetpack activation")]
    public JetpackActivationRules jetpackActivationRules = new JetpackActivationRules
    {
        CanToggleInZeroGOnly = true,
        ForceDisableOnShipEnter = true,
        RequiresEquippedJetpack = true
    };

    [HideInInspector] public Rigidbody rb;
    [HideInInspector] public bool isGrounded;

    private Collider _bodyCollider;

    private readonly SyncVar<bool> _inShipGravity = new SyncVar<bool>();
    private readonly SyncVar<bool> _hasJetpackEquipped = new SyncVar<bool>();
    private readonly SyncVar<bool> _jetpackToggleOn = new SyncVar<bool>();
    private readonly SyncVar<bool> _isCarrying = new SyncVar<bool>();
    private readonly SyncVar<bool> _isRepairing = new SyncVar<bool>();
    private readonly SyncVar<bool> _isDragged = new SyncVar<bool>();
    private readonly SyncVar<float> _fuel = new SyncVar<float>();
    private readonly SyncVar<byte> _gameplayState = new SyncVar<byte>();
    private readonly SyncVar<int> _sessionOrder = new SyncVar<int>();

    private PlayerInputPayload _serverInput;
    private bool _jumpQueued;
    private bool _stopRotationQueued;
    private bool _isFreeSpinning;
    private Vector3 _freeSpinAxis = Vector3.right;
    private float _freeSpinAngularSpeed;
    private PlayerNetworkState _networkState;
    private JetpackMotionState _jetpackMotionState;

    private PlayerInputReader _inputReader;
    private PlayerSalvageInventory _inventory;
    private Renderer[] _cachedRenderers;
    private bool _isThirdPersonView;
    private float _cameraYaw;
    private float _cameraPitch;
    private Component _virtualCamera;
    private float _spawnBoundaryProtectionUntil;
    private float _interactQueuedUntil;
    private float _impactRecoveryUntil;
    private float _lastImpactAt = -999f;
    private float _impactFlashUntil;
    private float _impactShakeUntil;
    private float _impactShakeStrength;
    private Vector3 _lastImpactDirection = Vector3.forward;
    private ImpactSourceType _lastImpactSourceType;
    private ShipGravityVolumeFish _localGravityTransitionVolume;
    private ShipGravityVolumeFish _serverGravityTransitionVolume;
    private bool _localGravityTransitionTargetInside;
    private bool _serverGravityTransitionTargetInside;
    private ShipGravityVolumeFish _localAuthorizedGravityTransitionVolume;
    private ShipGravityVolumeFish _serverAuthorizedGravityTransitionVolume;
    private bool _localAuthorizedGravityTransitionTargetInside;
    private bool _serverAuthorizedGravityTransitionTargetInside;

    private IPlayerState _current;
    private GroundStateShip _ground;
    private ZeroGDriftState _drift;
    private JetpackMoveState _jetpack;
    private CarryState _carry;
    private RepairState _repair;
    private DraggedState _dragged;

    public Transform Root => transform;
    public Rigidbody Body => rb;
    public float TetherLengthBonus => GetTetherLengthBonus();
    public bool InShipGravity => _inShipGravity.Value;
    public bool HasJetpackEquipped => _hasJetpackEquipped.Value;
    public bool JetpackToggleOn => _jetpackToggleOn.Value;
    public bool IsJetpackActive => !InShipGravity && JetpackToggleOn && (!jetpackActivationRules.RequiresEquippedJetpack || HasJetpackEquipped) && _fuel.Value > 0.001f;
    public bool IsCarrying => _isCarrying.Value;
    public bool IsRepairing => _isRepairing.Value;
    public bool IsDragged => _isDragged.Value;
    public int SessionOrder => _sessionOrder.Value;
    public float Fuel => _fuel.Value;
    public bool IsFreeSpinning => _isFreeSpinning;
    public PlayerGameplayState GameplayState => (PlayerGameplayState)_gameplayState.Value;
    public bool IsSpawnBoundaryProtected => Time.time < _spawnBoundaryProtectionUntil;
    public bool CanReceiveImpact => Time.time >= (_lastImpactAt + impactCooldownSeconds) && rb != null && !rb.isKinematic;
    public float ImpactRecoveryUntil => _impactRecoveryUntil;
    public float LastImpactAt => _lastImpactAt;

    private void Awake()
    {
        _spawnBoundaryProtectionUntil = Time.time + 2f;

        rb = GetComponent<Rigidbody>();
        _bodyCollider = GetComponent<Collider>();

        _inputReader = GetComponent<PlayerInputReader>();
        if (_inputReader == null)
            _inputReader = gameObject.AddComponent<PlayerInputReader>();

        SoundManager.EnsureExists();

        _inventory = GetComponent<PlayerSalvageInventory>();
        if (_inventory == null)
            _inventory = gameObject.AddComponent<PlayerSalvageInventory>();

        _cachedRenderers = GetComponentsInChildren<Renderer>(true);

        if (cameraTransform != null)
        {
            _virtualCamera = GetOrAddComponentByName(cameraTransform.gameObject, "Cinemachine.CinemachineVirtualCamera");

        }

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.maxAngularVelocity = 3f;
        _cameraYaw = transform.eulerAngles.y;

        _ground = new GroundStateShip(this);
        _drift = new ZeroGDriftState(this);
        _jetpack = new JetpackMoveState(this);
        _carry = new CarryState(this);
        _repair = new RepairState(this);
        _dragged = new DraggedState(this);

        _inShipGravity.OnChange += (_, __, asServer) => { if (asServer) EvaluateStateServer(); };
        _hasJetpackEquipped.OnChange += (_, __, asServer) => { if (asServer) EvaluateStateServer(); };
        _jetpackToggleOn.OnChange += (_, __, asServer) => { if (asServer) EvaluateStateServer(); };
        _isCarrying.OnChange += (_, __, asServer) => { if (asServer) EvaluateStateServer(); };
        _isRepairing.OnChange += (_, __, asServer) => { if (asServer) EvaluateStateServer(); };
        _isDragged.OnChange += (_, __, asServer) => { if (asServer) EvaluateStateServer(); };
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        _spawnBoundaryProtectionUntil = Mathf.Max(_spawnBoundaryProtectionUntil, Time.time + 2f);

        ConfigureVirtualCamera(IsOwner);
        UpdateOwnerVisualMode();

        if (IsOwner)
        {
            _cameraYaw = transform.eulerAngles.y;
            _cameraPitch = 0f;
            SetCursorLock(true);
            ApplyCameraView();
        }

        if (!IsServerInitialized)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

public override void OnStartServer()
    {
        base.OnStartServer();

        rb.isKinematic = false;
        _hasJetpackEquipped.Value = startWithJetpackEquipped;
        _jetpackToggleOn.Value = false;
        _fuel.Value = maxFuel;
        _inShipGravity.Value = DetectCurrentInShipGravity();
        EvaluateStateServer();
        UpdateNetworkState();
    }

    public override void OnStopServer()
    {
        base.OnStopServer();

        TetherChainSystem tetherSystem = UnityEngine.Object.FindFirstObjectByType<TetherChainSystem>();
        if (tetherSystem != null)
            tetherSystem.UnregisterPlayer(this);
    }

    private void Update()
    {
        if (IsOwner)
        {
            PlayerInputPayload input = _inputReader.Read(cameraTransform, transform);
            UpdateOwnerCameraLook(ref input);

            if (input.ToggleViewPressed)
            {
                _isThirdPersonView = !_isThirdPersonView;
                ApplyCameraView();
                UpdateOwnerVisualMode();
            }

            if (input.InteractPressed)
                _interactQueuedUntil = Time.time + 0.2f;

            if (_localGravityTransitionVolume != null && Time.time <= _interactQueuedUntil)
            {
                input.DescendHeld = false;
                ShipGravityVolumeFish transitionVolume = _localGravityTransitionVolume;
                bool targetInsideShip = _localGravityTransitionTargetInside;
                transitionVolume.AuthorizeLocal(this, targetInsideShip);
                transitionVolume.MoveAcrossBoundary(this, targetInsideShip);
                SetGravityTransitionCandidateLocal(transitionVolume, targetInsideShip, false);
                TryUseGravityTransitionServerRpc(targetInsideShip);
                _interactQueuedUntil = 0f;
            }

            if (input.ToggleJetpackPressed)
                ToggleJetpackServerRpc();

            SubmitInputServerRpc(input);
        }

        if (!IsServerInitialized)
            return;

        UpdateGrounded();
        _current?.Tick(Time.deltaTime);
        UpdateNetworkState();
    }

    private void FixedUpdate()
    {
        if (!IsServerInitialized)
            return;

        if (_stopRotationQueued && !InShipGravity)
        {
            StopAllRotation();
            _stopRotationQueued = false;
            _serverInput.StopRotationPressed = false;
        }

        if (_isFreeSpinning && !InShipGravity && rb != null)
        {
            rb.constraints = RigidbodyConstraints.None;
            rb.angularDrag = 0f;
            if (rb.angularVelocity.sqrMagnitude < 0.01f && _freeSpinAxis.sqrMagnitude > 0.001f && _freeSpinAngularSpeed > 0.001f)
                rb.angularVelocity = _freeSpinAxis * _freeSpinAngularSpeed;
        }

        _current?.FixedTick(Time.fixedDeltaTime);
        UpdateNetworkState();
    }
    [ServerRpc(RequireOwnership = true)]
    private void SubmitInputServerRpc(PlayerInputPayload input)
    {
        _serverInput = input;
        if (input.JumpPressed)
            _jumpQueued = true;
        if (input.StopRotationPressed)
            _stopRotationQueued = true;
    }

    [ServerRpc(RequireOwnership = true)]
    private void TryUseGravityTransitionServerRpc(bool targetInsideShip)
    {
        if (_serverGravityTransitionVolume != null)
        {
            ShipGravityVolumeFish transitionVolume = _serverGravityTransitionVolume;
            transitionVolume.MoveAcrossBoundary(this, targetInsideShip);
            SetGravityTransitionCandidateServer(transitionVolume, _serverGravityTransitionTargetInside, false);
        }

        SetInShipGravityServer(targetInsideShip);
    }

    [ServerRpc(RequireOwnership = true)]
    private void ToggleJetpackServerRpc()
    {
        if (jetpackActivationRules.RequiresEquippedJetpack && !_hasJetpackEquipped.Value)
            return;

        bool isActuallyInShipGravity = DetectCurrentInShipGravity();
        if (_inShipGravity.Value != isActuallyInShipGravity)
            _inShipGravity.Value = isActuallyInShipGravity;

        if (jetpackActivationRules.CanToggleInZeroGOnly && isActuallyInShipGravity)
        {
            if (_jetpackToggleOn.Value)
                _jetpackToggleOn.Value = false;

            EvaluateStateServer();
            return;
        }

        if (_fuel.Value <= 0.001f)
            return;

        _jetpackToggleOn.Value = !_jetpackToggleOn.Value;
        EvaluateStateServer();
    }

    public PlayerInputPayload GetServerInput()
    {
        PlayerInputPayload payload = _serverInput;
        payload.JumpPressed = payload.JumpPressed || _jumpQueued;
        return payload;
    }

    public PlayerNetworkState GetNetworkStateSnapshot()
    {
        return _networkState;
    }

    public JetpackMotionState GetJetpackMotionState()
    {
        return _jetpackMotionState;
    }

    [Server]
    public void SetSessionOrderServer(int sessionOrder)
    {
        _sessionOrder.Value = sessionOrder;
        UpdateNetworkState();
    }

    public void SetGravityTransitionCandidateLocal(ShipGravityVolumeFish volume, bool targetInsideShip, bool active)
    {
        if (!IsOwner)
            return;

        if (!active)
        {
            if (_localGravityTransitionVolume == volume)
            {
                _localGravityTransitionVolume = null;
                _localGravityTransitionTargetInside = false;
            }

            return;
        }

        _localGravityTransitionVolume = volume;
        _localGravityTransitionTargetInside = targetInsideShip;
    }

    private bool DetectCurrentInShipGravity()
    {
        ShipGravityVolumeFish[] gravityVolumes = FindObjectsByType<ShipGravityVolumeFish>(FindObjectsSortMode.None);
        Vector3 checkPosition = _bodyCollider != null ? _bodyCollider.bounds.center : transform.position;

        for (int i = 0; i < gravityVolumes.Length; i++)
        {
            ShipGravityVolumeFish gravityVolume = gravityVolumes[i];
            if (gravityVolume == null)
                continue;

            Collider volumeCollider = gravityVolume.GetComponent<Collider>();
            if (volumeCollider == null)
                continue;

            if (volumeCollider.ClosestPoint(checkPosition) == checkPosition)
                return true;
        }

        return false;
    }

    [Server]
    public void SetGravityTransitionCandidateServer(ShipGravityVolumeFish volume, bool targetInsideShip, bool active)
    {
        if (!active)
        {
            if (_serverGravityTransitionVolume == volume)
            {
                _serverGravityTransitionVolume = null;
                _serverGravityTransitionTargetInside = false;
            }

            return;
        }

        _serverGravityTransitionVolume = volume;
        _serverGravityTransitionTargetInside = targetInsideShip;
    }

    [Server]
    public void SetInShipGravityServer(bool insideShip)
    {
        if (_inShipGravity.Value == insideShip)
            return;

        _inShipGravity.Value = insideShip;
        if (insideShip)
        {
            _freeSpinAngularSpeed = 0f;
            _freeSpinAxis = Vector3.right;
            _isFreeSpinning = false;
            if (rb != null)
            {
                Vector3 angularVelocity = rb.angularVelocity;
                rb.angularVelocity = new Vector3(0f, angularVelocity.y, 0f);
            }
        }

        if (insideShip)
        {
            if (jetpackActivationRules.ForceDisableOnShipEnter)
                _jetpackToggleOn.Value = false;
        }
        else if (_hasJetpackEquipped.Value && _fuel.Value > 0.001f)
        {
            _jetpackToggleOn.Value = true;
        }

        EvaluateStateServer();
    }

    [Server]
    public void SetJetpackEquippedServer(bool equipped)
    {
        _hasJetpackEquipped.Value = equipped;
        if (!equipped)
            _jetpackToggleOn.Value = false;

        EvaluateStateServer();
    }

    [Server]
    public void SetCarryingServer(bool carrying)
    {
        _isCarrying.Value = carrying;
        EvaluateStateServer();
    }

    [Server]
    public void SetRepairingServer(bool repairing)
    {
        _isRepairing.Value = repairing;
        EvaluateStateServer();
    }

    [Server]
    public void SetDraggedServer(bool dragged)
    {
        _isDragged.Value = dragged;
        EvaluateStateServer();
    }

    [Server]
    public bool TryCollectScrap(int amount)
    {
        if (amount <= 0)
            return false;

        _inventory.AddScrap(amount);
        UpdateNetworkState();
        return true;
    }

    [Server]
    public bool TrySpendScrap(int amount)
    {
        bool spent = _inventory.SpendScrap(amount);
        if (spent)
            UpdateNetworkState();
        return spent;
    }

    [Server]
    public void ApplyUpgrade(PlayerUpgradeType upgradeType)
    {
        _inventory.ApplyUpgrade(upgradeType);
        UpdateNetworkState();
    }

    [Server]
    public void RefillFuelServer(float amount)
    {
        if (amount <= 0f)
            return;

        _fuel.Value = Mathf.Min(maxFuel, _fuel.Value + amount);
        UpdateNetworkState();
    }

    public float GetTetherLengthBonus()
    {
        return _inventory != null ? _inventory.GetTetherLengthBonus() : 0f;
    }

    public float GetCarryMoveMultiplier()
    {
        float inventoryMultiplier = _inventory != null ? _inventory.GetCarrySpeedMultiplier() : 1f;
        return Mathf.Clamp(0.65f * inventoryMultiplier, 0.45f, 0.95f);
    }

    public void PrepareGroundBody()
    {
        rb.useGravity = true;
        rb.drag = groundDrag;
        rb.angularDrag = angularDrag;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        Vector3 angularVelocity = rb.angularVelocity;
        rb.angularVelocity = new Vector3(0f, angularVelocity.y, 0f);
        _freeSpinAngularSpeed = 0f;
        _freeSpinAxis = Vector3.right;
        _isFreeSpinning = false;
        RemoveRollPitch();
    }

    public void PrepareDriftBody()
    {
        rb.useGravity = false;
        rb.drag = zeroGDrag;
        rb.angularDrag = angularDrag;
        rb.constraints = RigidbodyConstraints.None;
        RemoveRollPitch();
    }

    public void PrepareJetpackBody()
    {
        rb.useGravity = false;
        rb.drag = jetpackDrag;
        rb.angularDrag = angularDrag;
        rb.constraints = RigidbodyConstraints.None;
        RemoveRollPitch();
    }

    public void ConfigureBodyForCurrentEnvironment()
    {
        if (InShipGravity)
            PrepareGroundBody();
        else if (IsJetpackActive)
            PrepareJetpackBody();
        else
            PrepareDriftBody();
    }

    public void ApplyGroundMovement(PlayerInputPayload input, float fdt, float speedMultiplier, bool allowJump)
    {
        float impactMultiplier = GetImpactControlMultiplier();
        Vector3 forward = GetPlanarForwardFromYaw(input.CameraYaw);
        Vector3 right = GetPlanarRightFromYaw(input.CameraYaw);

        float lateralInput = input.Move.x;
        float forwardInput = input.Move.y;
        float strafeSpeed = groundMaxSpeed * groundStrafeSpeedMultiplier * speedMultiplier * impactMultiplier;
        float forwardSpeed = groundMaxSpeed * speedMultiplier * impactMultiplier;
        float backwardSpeed = groundMaxSpeed * groundBackwardSpeedMultiplier * speedMultiplier * impactMultiplier;

        Vector3 targetVelocity =
            (right * (lateralInput * strafeSpeed)) +
            (forward * (forwardInput >= 0f ? forwardInput * forwardSpeed : forwardInput * backwardSpeed));

        if (targetVelocity.sqrMagnitude > forwardSpeed * forwardSpeed)
            targetVelocity = targetVelocity.normalized * forwardSpeed;

        Vector3 velocity = rb.velocity;
        Vector3 planarVelocity = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 delta = targetVelocity - planarVelocity;
        Vector3 accel = delta * (groundAcceleration * impactMultiplier);
        rb.AddForce(accel, ForceMode.Acceleration);

        if (allowJump && input.JumpPressed && isGrounded)
        {
            Vector3 nextVelocity = rb.velocity;
            if (nextVelocity.y < 0f)
                nextVelocity.y = 0f;
            rb.velocity = nextVelocity;
            rb.AddForce(Vector3.up * jumpImpulse, ForceMode.Impulse);
            _jumpQueued = false;
            _serverInput.JumpPressed = false;
        }

        bool shouldTurn = forwardInput > 0.01f;
        if (shouldTurn)
        {
            Vector3 faceDir = forward + (right * (lateralInput * groundDiagonalTurnBias));
            if (faceDir.sqrMagnitude > 0.0001f)
            {
                faceDir.Normalize();
                Quaternion targetRot = Quaternion.LookRotation(faceDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * fdt);
            }
        }

        RemoveRollPitch();
        _jetpackMotionState.Capture(rb.velocity, false, false, 1f);
    }

    public void ApplyZeroGDriftMovement(PlayerInputPayload input, float accelMultiplier)
    {
        float impactMultiplier = GetImpactControlMultiplier();
        Vector3 forward = GetPlanarForwardFromYaw(input.CameraYaw);
        Vector3 right = GetPlanarRightFromYaw(input.CameraYaw);

        float reverseMultiplier = input.Move.y < -0.01f ? zeroGReverseAccelerationMultiplier : 1f;
        Vector3 planarDir = (right * input.Move.x) + (forward * input.Move.y);
        if (planarDir.sqrMagnitude > 1f)
            planarDir.Normalize();

        rb.AddForce(planarDir * (driftAccel * accelMultiplier * reverseMultiplier * impactMultiplier), ForceMode.Acceleration);

        Vector3 velocity = rb.velocity;
        Vector3 planarVelocity = new Vector3(velocity.x, 0f, velocity.z);
        float maxPlanarSpeed = zeroGMaxSpeed * accelMultiplier * Mathf.Lerp(0.85f, 1f, impactMultiplier);
        if (planarVelocity.sqrMagnitude > maxPlanarSpeed * maxPlanarSpeed)
            planarVelocity = planarVelocity.normalized * maxPlanarSpeed;

        rb.velocity = new Vector3(planarVelocity.x, velocity.y, planarVelocity.z);

        bool shouldRotate = !IsFreeSpinning && input.Move.y > -0.01f && planarDir.sqrMagnitude > 0.001f;
        if (shouldRotate)
        {
            Quaternion targetRot = Quaternion.LookRotation(planarDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.fixedDeltaTime);
        }

        RemoveRollPitch();
        _jetpackMotionState.Capture(rb.velocity, false, false, 1f);
    }
    public void ApplyJetpackMovement(PlayerInputPayload input, float fdt, float accelMultiplier, bool allowBoost)
    {
        float impactMultiplier = GetImpactControlMultiplier();
        Vector3 forward = GetPlanarForwardFromYaw(input.CameraYaw);
        Vector3 right = GetPlanarRightFromYaw(input.CameraYaw);
        Vector3 velocity = rb.velocity;
        Vector3 planarVelocity = new Vector3(velocity.x, 0f, velocity.z);
        float forwardSpeed = Vector3.Dot(planarVelocity, forward);

        bool isBrakingToReverse = input.Move.y < -0.01f && forwardSpeed > reverseThreshold;
        float forwardInput = isBrakingToReverse ? 0f : input.Move.y;

        Vector3 planarDir = (right * input.Move.x) + (forward * forwardInput);
        if (planarDir.sqrMagnitude > 1f)
            planarDir.Normalize();

        if (isBrakingToReverse && planarVelocity.sqrMagnitude > 0.0001f)
            rb.AddForce(-planarVelocity.normalized * reverseBrakeAcceleration * accelMultiplier * impactMultiplier, ForceMode.Acceleration);

        bool isBoosting = allowBoost && input.BoostHeld && ConsumeBoostFuel(fdt);
        float accelBoostMultiplier = isBoosting ? jetpackBoostAccelerationMultiplier : 1f;
        float maxSpeedMultiplier = isBoosting ? jetpackBoostSpeedMultiplier : 1f;

        float verticalInput = 0f;
        if (input.AscendHeld) verticalInput += 1f;
        if (input.DescendHeld) verticalInput -= 1f;

        Vector3 planarAccel = planarDir * (jetpackPlanarAccel * accelMultiplier * accelBoostMultiplier * impactMultiplier);
        rb.AddForce(planarAccel, ForceMode.Acceleration);

        if (Mathf.Abs(verticalInput) > 0.001f)
            rb.AddForce(Vector3.up * (verticalInput * jetpackVerticalAccel * accelMultiplier * impactMultiplier), ForceMode.Acceleration);

        Vector3 nextVelocity = rb.velocity;
        Vector3 nextPlanarVelocity = new Vector3(nextVelocity.x, 0f, nextVelocity.z);
        float maxPlanarSpeed = jetpackMaxSpeed * accelMultiplier * maxSpeedMultiplier * Mathf.Lerp(0.85f, 1f, impactMultiplier);
        if (nextPlanarVelocity.sqrMagnitude > maxPlanarSpeed * maxPlanarSpeed)
            nextPlanarVelocity = nextPlanarVelocity.normalized * maxPlanarSpeed;

        float maxVerticalSpeed = jetpackMaxSpeed * accelMultiplier * Mathf.Lerp(0.9f, 1f, impactMultiplier);
        float nextVerticalSpeed = Mathf.Clamp(nextVelocity.y, -maxVerticalSpeed, maxVerticalSpeed);
        rb.velocity = new Vector3(nextPlanarVelocity.x, nextVerticalSpeed, nextPlanarVelocity.z);

        bool shouldRotate = !IsFreeSpinning && input.Move.y > -0.01f && planarDir.sqrMagnitude > 0.001f;
        if (shouldRotate)
        {
            Quaternion targetRot = Quaternion.LookRotation(planarDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * fdt);
        }

        RemoveRollPitch();
        _jetpackMotionState.Capture(rb.velocity, isBoosting, isBrakingToReverse, isBoosting ? jetpackBoostAccelerationMultiplier : 1f);

        if (_fuel.Value <= 0.001f && _jetpackToggleOn.Value)
        {
            _jetpackToggleOn.Value = false;
            EvaluateStateServer();
        }
    }
    private bool ConsumeBoostFuel(float dt)
    {
        if (_fuel.Value <= 0f)
            return false;

        float multiplier = _inventory != null ? _inventory.GetJetpackFuelMultiplier() : 1f;
        float cost = boostFuelBurnPerSecond * dt * multiplier;
        _fuel.Value = Mathf.Max(0f, _fuel.Value - cost);
        return _fuel.Value > 0f;
    }

    public float GetImpactControlMultiplier()
    {
        if (Time.time >= _impactRecoveryUntil)
            return 1f;

        float duration = Mathf.Max(impactRecoverySeconds, 0.01f);
        float normalized = Mathf.Clamp01((_impactRecoveryUntil - Time.time) / duration);
        return Mathf.Lerp(1f, impactControlPenalty, normalized);
    }

    private void UpdateGrounded()
    {
        Vector3 origin;
        float radius;

        if (groundCheck != null)
        {
            origin = groundCheck.position;
            radius = groundCheckRadius;
        }
        else if (_bodyCollider != null)
        {
            Bounds bounds = _bodyCollider.bounds;
            radius = Mathf.Max(0.08f, Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f);
            origin = bounds.center + (Vector3.down * ((bounds.extents.y - radius) + 0.05f));
        }
        else
        {
            origin = transform.position + (Vector3.down * 0.9f);
            radius = groundCheckRadius;
        }

        isGrounded = Physics.CheckSphere(origin, radius, groundMask, QueryTriggerInteraction.Ignore);
    }

    private void SwitchState(IPlayerState next, PlayerGameplayState gameplayState)
    {
        if (_current == next)
        {
            _gameplayState.Value = (byte)gameplayState;
            return;
        }

        _current?.Exit();
        _current = next;
        _gameplayState.Value = (byte)gameplayState;
        _current?.Enter();
    }

    [Server]
    private void EvaluateStateServer()
    {
        if (_isDragged.Value)
        {
            SwitchState(_dragged, PlayerGameplayState.Dragged);
            return;
        }

        if (_isRepairing.Value)
        {
            SwitchState(_repair, PlayerGameplayState.Repair);
            return;
        }

        if (_isCarrying.Value)
        {
            SwitchState(_carry, PlayerGameplayState.Carry);
            return;
        }

        if (_inShipGravity.Value)
        {
            SwitchState(_ground, PlayerGameplayState.GroundMove);
            return;
        }

        if (IsJetpackActive)
        {
            SwitchState(_jetpack, PlayerGameplayState.JetpackMove);
            return;
        }

        SwitchState(_drift, PlayerGameplayState.ZeroGDrift);
    }

    private void UpdateNetworkState()
    {
        _networkState = new PlayerNetworkState
        {
            GameplayState = GameplayState,
            InShipGravity = _inShipGravity.Value,
            HasJetpackEquipped = _hasJetpackEquipped.Value,
            JetpackToggleOn = _jetpackToggleOn.Value,
            IsCarrying = _isCarrying.Value,
            IsRepairing = _isRepairing.Value,
            IsDragged = _isDragged.Value,
            Fuel = _fuel.Value,
            ScrapCount = _inventory != null ? _inventory.ScrapCount : 0,
            SessionOrder = _sessionOrder.Value
        };
    }

    [Server]
    public void ApplyImpact(ImpactPayload payload)
    {
        if (!CanReceiveImpact)
            return;

        Vector3 impactDirection = payload.Direction.sqrMagnitude > 0.001f ? payload.Direction.normalized : transform.forward;
        float linearImpulse = Mathf.Max(0f, payload.LinearImpulse);
        float angularImpulse = Mathf.Max(0f, payload.AngularImpulse);

        _lastImpactAt = Time.time;
        _impactRecoveryUntil = Time.time + impactRecoverySeconds;
        _lastImpactDirection = impactDirection;
        _lastImpactSourceType = payload.SourceType;

        if (_isRepairing.Value)
            _isRepairing.Value = false;

        ApplyImpactPhysics(impactDirection, linearImpulse, angularImpulse);
        EvaluateStateServer();
        RpcPlayImpactFeedback(impactDirection, linearImpulse, (int)payload.SourceType);
    }

    public void ApplyImpactRotation(Vector3 impactDirection)
    {
        ImpactPayload payload = new ImpactPayload
        {
            Direction = impactDirection,
            Speed = impactDirection.magnitude,
            MassClass = ImpactMassClass.Light,
            SourceType = ImpactSourceType.Debris,
            LinearImpulse = debrisImpactImpulse,
            AngularImpulse = debrisAngularImpulse
        };
        ApplyImpact(payload);
    }

    [Server]
    private void ApplyImpactPhysics(Vector3 impactDirection, float linearImpulse, float angularImpulse)
    {
        if (rb == null || rb.isKinematic)
            return;

        if (InShipGravity)
        {
            Vector3 planarDirection = Vector3.ProjectOnPlane(impactDirection, Vector3.up);
            if (planarDirection.sqrMagnitude < 0.001f)
                planarDirection = transform.forward;

            rb.AddForce(planarDirection.normalized * linearImpulse, ForceMode.Impulse);
            Quaternion planarRotation = Quaternion.LookRotation(planarDirection.normalized, Vector3.up);
            rb.MoveRotation(planarRotation);
            return;
        }

        rb.AddForce(impactDirection * linearImpulse, ForceMode.Impulse);

        Vector3 upReference = Vector3.Cross(transform.right, impactDirection);
        if (upReference.sqrMagnitude < 0.001f)
            upReference = Vector3.Cross(transform.up, impactDirection);
        if (upReference.sqrMagnitude < 0.001f)
            upReference = Vector3.up;

        Quaternion tumbleRotation = Quaternion.LookRotation(impactDirection, upReference.normalized);
        rb.MoveRotation(tumbleRotation);

        Vector3 tumbleAxis = Vector3.Cross(transform.forward, impactDirection);
        if (tumbleAxis.sqrMagnitude < 0.001f)
            tumbleAxis = Vector3.Cross(transform.up, impactDirection);
        if (tumbleAxis.sqrMagnitude < 0.001f)
            tumbleAxis = transform.right;

        _freeSpinAxis = tumbleAxis.normalized;
        _freeSpinAngularSpeed = angularImpulse;
        rb.angularVelocity = _freeSpinAxis * angularImpulse;
        _isFreeSpinning = true;
    }

    [ObserversRpc]
    private void RpcPlayImpactFeedback(Vector3 impactDirection, float linearImpulse, int sourceTypeRaw)
    {
        _lastImpactDirection = impactDirection.sqrMagnitude > 0.001f ? impactDirection.normalized : transform.forward;
        _lastImpactSourceType = (ImpactSourceType)sourceTypeRaw;
        _impactFlashUntil = Time.time + 0.18f;
        _impactShakeUntil = Time.time + impactShakeDuration;
        _impactShakeStrength = Mathf.Clamp01(linearImpulse / Mathf.Max(asteroidImpactImpulse, 0.01f));
        PlayImpactAudio(_lastImpactSourceType);
    }

    private void PlayImpactAudio(ImpactSourceType sourceType)
    {
        if (!IsOwner)
            return;

        SoundManager soundManager = SoundManager.EnsureExists();
        if (soundManager == null)
            return;

        soundManager.PlayImpact(sourceType);
    }

    public void StopAllRotation()
    {
        if (rb == null)
            return;

        rb.angularVelocity = Vector3.zero;
        _freeSpinAngularSpeed = 0f;
        _freeSpinAxis = Vector3.right;
        _isFreeSpinning = false;

        if (InShipGravity)
            return;

        Vector3 planarForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (planarForward.sqrMagnitude < 0.001f)
            planarForward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
        if (planarForward.sqrMagnitude < 0.001f)
            planarForward = Vector3.forward;

        Quaternion stabilizedRotation = Quaternion.LookRotation(planarForward.normalized, Vector3.up);
        rb.MoveRotation(stabilizedRotation);
    }

    public void RemoveRollPitch()
    {
        if (!InShipGravity)
            return;

        Vector3 euler = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
    }
    public Vector3 GetPlanarForwardFromYaw(float yaw)
    {
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 forward = rotation * Vector3.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
    }

    public Vector3 GetPlanarRightFromYaw(float yaw)
    {
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 right = rotation * Vector3.right;
        right.y = 0f;
        return right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;
    }

    private void ApplyCameraView()
    {
        if (cameraTransform == null)
            return;

        float localYawOffset = Mathf.DeltaAngle(transform.eulerAngles.y, _cameraYaw);
        Vector3 headLocalPoint = firstPersonCameraLocalPosition;

        Vector3 shakeOffset = GetImpactCameraShakeOffset();

        if (!_isThirdPersonView)
        {
            cameraTransform.localPosition = headLocalPoint + shakeOffset;
            cameraTransform.localRotation = Quaternion.Euler(firstPersonCameraLocalEuler.x + _cameraPitch, firstPersonCameraLocalEuler.y + localYawOffset, firstPersonCameraLocalEuler.z);
            return;
        }

        Quaternion orbitRotation = Quaternion.Euler(thirdPersonCameraLocalEuler.x + _cameraPitch, thirdPersonCameraLocalEuler.y + localYawOffset, thirdPersonCameraLocalEuler.z);
        Vector3 orbitLocalOffset = orbitRotation * thirdPersonCameraLocalPosition;
        Vector3 cameraLocalPosition = headLocalPoint + orbitLocalOffset + shakeOffset;
        Vector3 lookDirection = headLocalPoint - cameraLocalPosition;
        if (lookDirection.sqrMagnitude < 0.0001f)
            lookDirection = orbitRotation * Vector3.forward;

        cameraTransform.localPosition = cameraLocalPosition;
        cameraTransform.localRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
    }

    private void UpdateOwnerCameraLook(ref PlayerInputPayload input)
    {
        _cameraYaw += input.LookDelta.x * mouseXSensitivity;
        _cameraPitch = Mathf.Clamp(_cameraPitch - (input.LookDelta.y * mouseYSensitivity), minCameraPitch, maxCameraPitch);

        if (!IsFreeSpinning)
        {
            Vector3 euler = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(euler.x, _cameraYaw, euler.z);
        }

        input.CameraYaw = _cameraYaw;
        ApplyCameraView();
        UpdateOwnerVisualMode();
    }

    private void ConfigureVirtualCamera(bool owner)
    {
        if (_virtualCamera == null)
            return;

        if (_virtualCamera is Behaviour behaviour)
            behaviour.enabled = owner;

        SetMemberValue(_virtualCamera, "Priority", owner ? 20 : 0);
        SetMemberValue(_virtualCamera, "m_Priority", owner ? 20 : 0);
    }

    private void UpdateOwnerVisualMode()
    {
        if (!IsOwner || _cachedRenderers == null)
            return;

        bool showOwnerBody = _isThirdPersonView;
        for (int i = 0; i < _cachedRenderers.Length; i++)
        {
            Renderer rendererComponent = _cachedRenderers[i];
            if (rendererComponent == null)
                continue;

            if (cameraTransform != null && rendererComponent.transform == cameraTransform)
                continue;

            rendererComponent.enabled = showOwnerBody;
        }
    }


    private Vector3 GetImpactCameraShakeOffset()
    {
        if (!IsOwner || Time.time >= _impactShakeUntil)
            return Vector3.zero;

        float normalized = Mathf.Clamp01((_impactShakeUntil - Time.time) / Mathf.Max(impactShakeDuration, 0.01f));
        float amplitude = impactShakeMagnitude * _impactShakeStrength * normalized;
        return new Vector3(UnityEngine.Random.Range(-amplitude, amplitude), UnityEngine.Random.Range(-amplitude, amplitude), 0f);
    }


    private void OnGUI()
    {
        if (!IsOwner)
            return;

        if (Time.time < _impactFlashUntil)
        {
            float normalized = Mathf.Clamp01((_impactFlashUntil - Time.time) / 0.18f);
            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 0.35f, 0.2f, 0.16f * normalized);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previousColor;

            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 impact = new Vector2(_lastImpactDirection.x, -_lastImpactDirection.z);
            if (impact.sqrMagnitude > 0.001f)
            {
                impact.Normalize();
                Rect hitRect = new Rect(center.x + (impact.x * 96f) - 70f, center.y + (impact.y * 96f) - 14f, 140f, 28f);
                GUI.color = new Color(1f, 0.85f, 0.35f, 0.9f * normalized);
                GUI.Box(hitRect, _lastImpactSourceType == ImpactSourceType.Asteroid ? "ASTEROID IMPACT" : "IMPACT");
                GUI.color = previousColor;
            }
        }

        if (_localGravityTransitionVolume == null)
            return;

        string actionText = _localGravityTransitionTargetInside ? "T - Enter Ship" : "T - Exit Ship";
        Rect boxRect = new Rect((Screen.width * 0.5f) - 150f, Screen.height - 96f, 300f, 40f);
        GUI.Box(boxRect, actionText);
    }
    private static Component GetOrAddComponentByName(GameObject target, string typeName)
    {
        Type componentType = FindTypeByName(typeName);
        if (componentType == null)
            return null;

        Component existing = target.GetComponent(componentType);
        return existing != null ? existing : target.AddComponent(componentType);
    }

    private static Type FindTypeByName(string fullName)
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type foundType = assemblies[i].GetType(fullName);
            if (foundType != null)
                return foundType;
        }

        return null;
    }

    private static void SetMemberValue(object target, string memberName, object value)
    {
        if (target == null)
            return;

        Type targetType = target.GetType();
        PropertyInfo property = targetType.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (property != null && property.CanWrite)
        {
            property.SetValue(target, value);
            return;
        }

        FieldInfo field = targetType.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field != null)
            field.SetValue(target, value);
    }
    private void SetCursorLock(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}

