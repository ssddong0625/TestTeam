using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class DummyTetherPlayer : MonoBehaviour, ITetherParticipant
{
    [SerializeField] private float _groundDrag;
    [SerializeField] private float _zeroGDrag;
    [SerializeField] private float _jetpackDrag;
    [SerializeField] private float _angularDrag = 10f;
    [SerializeField] private float _tetherLengthBonus;
    [SerializeField] private float _debugDriveSpeed = 6f;
    [SerializeField] private float _debugDriveAcceleration = 18f;
    [SerializeField] private Color _fallbackColor = new Color(0.95f, 0.65f, 0.2f, 1f);

    private Rigidbody _body;
    private Transform _anchor;
    private DummyStateProfile _profile;
    private bool _isInShipGravity;
    private bool _isJetpackActive;
    private bool _debugDriveEnabled;
    private Vector3 _debugDriveDirection = Vector3.forward;
    private float _debugDriveStrengthMultiplier = 1f;
    private int _sessionOrder;
    private static Material _sharedFallbackMaterial;

    public Transform Root => transform;
    public Rigidbody Body => _body;
    public int SessionOrder => _sessionOrder;
    public float TetherLengthBonus => _tetherLengthBonus;
    public bool InShipGravity => _isInShipGravity;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        capsule.height = 1.8f;
        capsule.radius = 0.35f;
        capsule.center = new Vector3(0f, 0.9f, 0f);

        _body.mass = 1f;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void FixedUpdate()
    {
        if (!_debugDriveEnabled || _body == null)
            return;

        Vector3 driveDirection = _debugDriveDirection.sqrMagnitude > 0.0001f ? _debugDriveDirection.normalized : transform.forward;
        float targetSpeed = _debugDriveSpeed * _debugDriveStrengthMultiplier;
        float acceleration = _debugDriveAcceleration * _debugDriveStrengthMultiplier;

        if (_isInShipGravity)
        {
            Vector3 targetVelocity = driveDirection * targetSpeed;
            Vector3 planarVelocity = new Vector3(_body.velocity.x, 0f, _body.velocity.z);
            Vector3 neededVelocity = targetVelocity - planarVelocity;
            Vector3 accel = Vector3.ClampMagnitude(neededVelocity / Mathf.Max(Time.fixedDeltaTime, 0.0001f), acceleration);
            _body.AddForce(accel, ForceMode.Acceleration);
        }
        else
        {
            _body.AddForce(driveDirection * acceleration, ForceMode.Acceleration);
            Vector3 velocity = _body.velocity;
            float maxSpeed = targetSpeed;
            if (velocity.sqrMagnitude > maxSpeed * maxSpeed)
                _body.velocity = velocity.normalized * maxSpeed;
        }
    }

    private void OnDestroy()
    {
        TetherChainSystem system = Object.FindFirstObjectByType<TetherChainSystem>();
        if (system != null)
            system.UnregisterParticipant(this);
    }

    public void Initialize(int order, Transform anchor, DummyStateProfile profile)
    {
        _sessionOrder = order;
        _anchor = anchor;
        _profile = profile;
        _isInShipGravity = profile.StartInShipGravity;
        _isJetpackActive = profile.StartJetpackActive;
        BuildFallbackVisual();
        ApplyEnvironment();
    }

    public void SetEnvironment(bool inShipGravity, bool jetpackActive)
    {
        _isInShipGravity = inShipGravity;
        _isJetpackActive = jetpackActive;
        ApplyEnvironment();
    }

    public void SetDebugDriveDirection(Vector3 direction)
    {
        _debugDriveDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }

    public void SetDebugDriveStrength(float strengthMultiplier)
    {
        _debugDriveStrengthMultiplier = Mathf.Max(0.1f, strengthMultiplier);
    }

    public void SetDebugDriveEnabled(bool enabled)
    {
        _debugDriveEnabled = enabled;
        if (_debugDriveEnabled || _body == null)
            return;

        if (_isInShipGravity)
            _body.velocity = new Vector3(0f, _body.velocity.y, 0f);
        else
            _body.velocity = Vector3.zero;
    }

    public void LaunchDebug(Vector3 direction, float speed)
    {
        if (_body == null || direction.sqrMagnitude < 0.0001f)
            return;

        Vector3 launchVelocity = direction.normalized * speed;
        _body.velocity = new Vector3(launchVelocity.x, _body.velocity.y, launchVelocity.z);
        if (!_isInShipGravity)
            _body.velocity = launchVelocity;
    }

    private void Update()
    {
        if (!_profile.MirrorOwnerEnvironment || _anchor == null)
            return;

        PlayerFishNetStateMachine owner = _anchor.GetComponent<PlayerFishNetStateMachine>();
        if (owner == null)
            return;

        bool nextInShipGravity = owner.InShipGravity;
        bool nextJetpackActive = owner.IsJetpackActive;
        if (nextInShipGravity != _isInShipGravity || nextJetpackActive != _isJetpackActive)
            SetEnvironment(nextInShipGravity, nextJetpackActive);
    }

    private void BuildFallbackVisual()
    {
        MeshRenderer rootRenderer = GetComponent<MeshRenderer>();
        if (rootRenderer != null)
            Destroy(rootRenderer);

        MeshFilter rootFilter = GetComponent<MeshFilter>();
        if (rootFilter != null)
            Destroy(rootFilter);

        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);

        GameObject visualObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visualObject.name = "DummyVisual";
        visualObject.layer = gameObject.layer;
        visualObject.transform.SetParent(transform, false);
        visualObject.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        visualObject.transform.localRotation = Quaternion.identity;
        visualObject.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);

        Collider visualCollider = visualObject.GetComponent<Collider>();
        if (visualCollider != null)
            Destroy(visualCollider);

        Renderer visualRenderer = visualObject.GetComponent<Renderer>();
        if (visualRenderer != null)
        {
            if (_sharedFallbackMaterial == null)
            {
                Shader shader = FindSupportedShader();
                _sharedFallbackMaterial = new Material(shader);
                _sharedFallbackMaterial.color = _fallbackColor;
            }

            visualRenderer.sharedMaterial = _sharedFallbackMaterial;
            visualRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            visualRenderer.receiveShadows = false;
        }
    }

    private void ApplyEnvironment()
    {
        if (_body == null)
            return;

        if (_isInShipGravity)
        {
            _body.useGravity = true;
            _body.drag = _groundDrag;
            _body.angularDrag = _angularDrag;
            _body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }
        else if (_isJetpackActive)
        {
            _body.useGravity = false;
            _body.drag = _jetpackDrag;
            _body.angularDrag = _angularDrag;
            _body.constraints = RigidbodyConstraints.None;
        }
        else
        {
            _body.useGravity = false;
            _body.drag = _zeroGDrag;
            _body.angularDrag = _angularDrag;
            _body.constraints = RigidbodyConstraints.None;
        }

        Vector3 euler = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
    }

    private static Shader FindSupportedShader()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        return shader;
    }
}
