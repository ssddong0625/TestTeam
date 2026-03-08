using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class ZeroGDebrisField : MonoBehaviour
{
    [Header("Pool")]
    [SerializeField] private int _poolSize = 100;
    [SerializeField] private int _asteroidCount = 3;
    [SerializeField] private int _randomSeed = 1337;
    [SerializeField] private float _activeLifetimeSeconds = 15f;

    [Header("Spawn Waves")]
    [SerializeField] private float _spawnIntervalSeconds = 1.25f;
    [SerializeField] private int _minBatchSize = 5;
    [SerializeField] private int _maxBatchSize = 10;

    [Header("Debris Motion")]
    [SerializeField] private float _debrisMinSpeed = 180f;
    [SerializeField] private float _debrisMaxSpeed = 540f;
    [SerializeField] private float _maxAngularSpeed = 180f;
    [SerializeField] private float _boundaryBounce = 0.95f;

    [Header("Asteroid Motion")]
    [SerializeField] private float _asteroidMinSpeed = 107f;
    [SerializeField] private float _asteroidMaxSpeed = 173f;

    [Header("Shape")]
    [SerializeField] private Vector3 _minScale = new Vector3(0.35f, 0.35f, 0.35f);
    [SerializeField] private Vector3 _maxScale = new Vector3(1.15f, 1.15f, 1.15f);
    [SerializeField] private Vector3 _asteroidMinScale = new Vector3(2.4f, 2.4f, 2.4f);
    [SerializeField] private Vector3 _asteroidMaxScale = new Vector3(4.8f, 4.8f, 4.8f);
    [SerializeField] private Material _overrideMaterial;
    [SerializeField] private Color _minColor = new Color(0.55f, 0.65f, 0.8f, 1f);
    [SerializeField] private Color _maxColor = new Color(0.95f, 0.95f, 1f, 1f);
    [SerializeField] private Color _asteroidColor = new Color(0.34f, 0.36f, 0.4f, 1f);

    private readonly List<ZeroGDebrisBody> _pool = new List<ZeroGDebrisBody>(128);
    private readonly List<ZeroGDebrisBody> _inactiveBodies = new List<ZeroGDebrisBody>(128);
    private readonly List<ZeroGDebrisBody> _activeBodies = new List<ZeroGDebrisBody>(128);
    private readonly List<Collider> _excludedGravityColliders = new List<Collider>(8);

    private BoxCollider _boundsCollider;
    private System.Random _random;
    private Material _sharedDebrisMaterial;
    private Material _sharedAsteroidMaterial;
    private float _nextSpawnTime;
    private int _spawnedAsteroidCount;

    private static readonly PrimitiveType[] SHAPES =
    {
        PrimitiveType.Cube,
        PrimitiveType.Sphere,
        PrimitiveType.Capsule
    };

    private void Reset()
    {
        BoxCollider boxCollider = GetComponent<BoxCollider>();
        boxCollider.isTrigger = true;
        boxCollider.size = new Vector3(40f, 20f, 40f);
    }

    private void Awake()
    {
        _boundsCollider = GetComponent<BoxCollider>();
        CacheExcludedGravityVolumes();
        _random = new System.Random(_randomSeed);
        _sharedDebrisMaterial = CreateSharedMaterial(_minColor, _maxColor);
        _sharedAsteroidMaterial = CreateSharedMaterial(_asteroidColor, _asteroidColor);
        EnsurePool();
        _nextSpawnTime = Time.time;
    }

    private void Update()
    {
        if (Time.time >= _nextSpawnTime)
        {
            SpawnBatch();
            _nextSpawnTime = Time.time + _spawnIntervalSeconds;
        }

        for (int i = _activeBodies.Count - 1; i >= 0; i--)
        {
            ZeroGDebrisBody debrisBody = _activeBodies[i];
            if (debrisBody == null)
            {
                _activeBodies.RemoveAt(i);
                continue;
            }

            if (debrisBody.ShouldReturnToPool(Time.time))
                ReturnToPool(debrisBody);
        }
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider boxCollider = GetComponent<BoxCollider>();
        if (boxCollider == null)
            return;

        Gizmos.color = new Color(0.25f, 0.8f, 1f, 0.2f);
        Matrix4x4 oldMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(boxCollider.center, boxCollider.size);
        Gizmos.color = new Color(0.25f, 0.8f, 1f, 0.85f);
        Gizmos.DrawWireCube(boxCollider.center, boxCollider.size);
        Gizmos.matrix = oldMatrix;
    }

    public void SimulateBody(ZeroGDebrisBody debrisBody)
    {
        if (debrisBody == null || !debrisBody.IsActiveFromPool || debrisBody.Body == null || _boundsCollider == null)
            return;

        Rigidbody body = debrisBody.Body;
        if (IsInsideExcludedGravityVolume(body.position))
        {
            RespawnInsidePlayableZeroG(body, debrisBody.IsAsteroid);
            return;
        }

        Vector3 localCenter = _boundsCollider.center;
        Vector3 halfSize = _boundsCollider.size * 0.5f;
        Vector3 localPosition = transform.InverseTransformPoint(body.position) - localCenter;
        Vector3 localVelocity = transform.InverseTransformDirection(body.velocity);
        bool bounced = false;

        if (localPosition.x < -halfSize.x || localPosition.x > halfSize.x)
        {
            localPosition.x = Mathf.Clamp(localPosition.x, -halfSize.x, halfSize.x);
            localVelocity.x = -localVelocity.x * _boundaryBounce;
            bounced = true;
        }

        if (localPosition.y < -halfSize.y || localPosition.y > halfSize.y)
        {
            localPosition.y = Mathf.Clamp(localPosition.y, -halfSize.y, halfSize.y);
            localVelocity.y = -localVelocity.y * _boundaryBounce;
            bounced = true;
        }

        if (localPosition.z < -halfSize.z || localPosition.z > halfSize.z)
        {
            localPosition.z = Mathf.Clamp(localPosition.z, -halfSize.z, halfSize.z);
            localVelocity.z = -localVelocity.z * _boundaryBounce;
            bounced = true;
        }

        if (!bounced)
            return;

        body.position = transform.TransformPoint(localPosition + localCenter);
        body.velocity = transform.TransformDirection(localVelocity);

        if (IsInsideExcludedGravityVolume(body.position))
            RespawnInsidePlayableZeroG(body, debrisBody.IsAsteroid);
    }

    private void EnsurePool()
    {
        if (_boundsCollider == null)
            return;

        _inactiveBodies.Clear();
        _activeBodies.Clear();

        for (int i = _pool.Count; i < _poolSize; i++)
        {
            bool isAsteroid = i >= (_poolSize - Mathf.Clamp(_asteroidCount, 0, _poolSize));
            ZeroGDebrisBody debrisBody = CreateDebris(i, isAsteroid);
            _pool.Add(debrisBody);
        }

        for (int i = 0; i < _pool.Count; i++)
        {
            ZeroGDebrisBody debrisBody = _pool[i];
            if (debrisBody == null)
                continue;

            ResetBodyForPool(debrisBody);
            _inactiveBodies.Add(debrisBody);
        }
    }

    private ZeroGDebrisBody CreateDebris(int index, bool isAsteroid)
    {
        PrimitiveType shape = isAsteroid ? PrimitiveType.Sphere : SHAPES[index % SHAPES.Length];
        GameObject debrisObject = GameObject.CreatePrimitive(shape);
        debrisObject.name = isAsteroid ? $"ZeroGAsteroid_{index:D3}" : $"ZeroGDebris_{index:D3}";
        debrisObject.transform.SetParent(transform, false);
        debrisObject.layer = gameObject.layer;

        Renderer rendererComponent = debrisObject.GetComponent<Renderer>();
        if (rendererComponent != null)
        {
            rendererComponent.sharedMaterial = isAsteroid ? _sharedAsteroidMaterial : _sharedDebrisMaterial;
            rendererComponent.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rendererComponent.receiveShadows = false;
        }

        Rigidbody body = debrisObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.drag = 0f;
        body.angularDrag = 0f;
        body.mass = isAsteroid ? 12f : 1f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.sleepThreshold = 0f;

        ZeroGDebrisBody debrisBody = debrisObject.AddComponent<ZeroGDebrisBody>();
        debrisBody.Initialize(this, isAsteroid);
        return debrisBody;
    }

    private void SpawnBatch()
    {
        if (_inactiveBodies.Count == 0)
            return;

        int batchSize = Mathf.Clamp(_random.Next(_minBatchSize, _maxBatchSize + 1), 1, _inactiveBodies.Count);
        for (int i = 0; i < batchSize && _inactiveBodies.Count > 0; i++)
        {
            ZeroGDebrisBody debrisBody = _inactiveBodies[_inactiveBodies.Count - 1];
            _inactiveBodies.RemoveAt(_inactiveBodies.Count - 1);
            ActivateBody(debrisBody);
            _activeBodies.Add(debrisBody);
        }
    }

    private void ActivateBody(ZeroGDebrisBody debrisBody)
    {
        Rigidbody body = debrisBody.Body;
        bool spawnAsAsteroid = debrisBody.IsAsteroid || _spawnedAsteroidCount < _asteroidCount;
        if (spawnAsAsteroid)
            _spawnedAsteroidCount = Mathf.Min(_spawnedAsteroidCount + 1, _asteroidCount);

        Transform debrisTransform = debrisBody.transform;
        Vector3 localPosition = GetRandomLocalPosition();
        debrisTransform.localPosition = localPosition;
        debrisTransform.localRotation = UnityEngine.Random.rotation;
        debrisTransform.localScale = spawnAsAsteroid ? GetRandomAsteroidScale() : GetRandomScale();
        debrisBody.SetAsteroid(spawnAsAsteroid);
        debrisBody.gameObject.SetActive(true);

        if (body != null)
        {
            body.useGravity = false;
            body.drag = 0f;
            body.angularDrag = 0f;
            body.mass = spawnAsAsteroid ? 12f : 1f;
            body.position = debrisTransform.position;
            body.rotation = debrisTransform.rotation;
            body.velocity = transform.TransformDirection(GetRandomVelocity(spawnAsAsteroid));
            body.angularVelocity = GetRandomDirection() * Mathf.Deg2Rad * RandomRange(0f, _maxAngularSpeed);
            body.WakeUp();
        }

        Renderer rendererComponent = debrisBody.GetComponent<Renderer>();
        if (rendererComponent != null)
            rendererComponent.sharedMaterial = spawnAsAsteroid ? _sharedAsteroidMaterial : _sharedDebrisMaterial;

        debrisBody.Activate(Time.time + _activeLifetimeSeconds);
    }

    private void ReturnToPool(ZeroGDebrisBody debrisBody)
    {
        _activeBodies.Remove(debrisBody);
        if (debrisBody.IsAsteroid && _spawnedAsteroidCount > 0)
            _spawnedAsteroidCount--;

        ResetBodyForPool(debrisBody);
        _inactiveBodies.Add(debrisBody);
    }

    private void ResetBodyForPool(ZeroGDebrisBody debrisBody)
    {
        if (debrisBody == null)
            return;

        Rigidbody body = debrisBody.Body;
        if (body != null)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
        }

        debrisBody.Deactivate();
        debrisBody.gameObject.SetActive(false);
    }

    private Vector3 GetRandomLocalPosition()
    {
        Vector3 halfSize = _boundsCollider.size * 0.5f;
        Vector3 center = _boundsCollider.center;

        for (int attempt = 0; attempt < 32; attempt++)
        {
            Vector3 localPosition = new Vector3(
                RandomRange(-halfSize.x, halfSize.x),
                RandomRange(-halfSize.y, halfSize.y),
                RandomRange(-halfSize.z, halfSize.z)) + center;

            if (!IsInsideExcludedGravityVolume(transform.TransformPoint(localPosition)))
                return localPosition;
        }

        return center + new Vector3(0f, halfSize.y * 0.75f, 0f);
    }

    private Vector3 GetRandomScale()
    {
        return new Vector3(
            RandomRange(_minScale.x, _maxScale.x),
            RandomRange(_minScale.y, _maxScale.y),
            RandomRange(_minScale.z, _maxScale.z));
    }

    private Vector3 GetRandomAsteroidScale()
    {
        float uniformScale = RandomRange(_asteroidMinScale.x, _asteroidMaxScale.x);
        return new Vector3(uniformScale, uniformScale, uniformScale);
    }

    private Vector3 GetRandomDirection()
    {
        Vector3 direction = new Vector3(
            RandomRange(-1f, 1f),
            RandomRange(-1f, 1f),
            RandomRange(-1f, 1f));

        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector3.forward;

        return direction.normalized;
    }

    private Vector3 GetRandomVelocity(bool isAsteroid)
    {
        float minSpeed = isAsteroid ? _asteroidMinSpeed : _debrisMinSpeed;
        float maxSpeed = isAsteroid ? _asteroidMaxSpeed : _debrisMaxSpeed;
        return GetRandomDirection() * RandomRange(minSpeed, maxSpeed);
    }

    private void RespawnInsidePlayableZeroG(Rigidbody body, bool isAsteroid)
    {
        Vector3 localPosition = GetRandomLocalPosition();
        body.position = transform.TransformPoint(localPosition);
        body.rotation = UnityEngine.Random.rotation;
        body.velocity = transform.TransformDirection(GetRandomVelocity(isAsteroid));
        body.angularVelocity = GetRandomDirection() * Mathf.Deg2Rad * RandomRange(0f, _maxAngularSpeed);
    }

    private void CacheExcludedGravityVolumes()
    {
        _excludedGravityColliders.Clear();
        ShipGravityVolumeFish[] gravityVolumes = FindObjectsByType<ShipGravityVolumeFish>(FindObjectsSortMode.None);
        for (int i = 0; i < gravityVolumes.Length; i++)
        {
            ShipGravityVolumeFish gravityVolume = gravityVolumes[i];
            if (gravityVolume == null || gravityVolume.gameObject == gameObject)
                continue;

            Collider colliderComponent = gravityVolume.GetComponent<Collider>();
            if (colliderComponent != null)
                _excludedGravityColliders.Add(colliderComponent);
        }
    }

    private bool IsInsideExcludedGravityVolume(Vector3 worldPosition)
    {
        for (int i = 0; i < _excludedGravityColliders.Count; i++)
        {
            Collider colliderComponent = _excludedGravityColliders[i];
            if (colliderComponent == null || !colliderComponent.enabled)
                continue;

            if (ContainsPoint(colliderComponent, worldPosition))
                return true;
        }

        return false;
    }

    private static bool ContainsPoint(Collider colliderComponent, Vector3 worldPosition)
    {
        if (colliderComponent is BoxCollider boxCollider)
        {
            Vector3 localPoint = boxCollider.transform.InverseTransformPoint(worldPosition) - boxCollider.center;
            Vector3 halfSize = boxCollider.size * 0.5f;
            return Mathf.Abs(localPoint.x) <= halfSize.x
                && Mathf.Abs(localPoint.y) <= halfSize.y
                && Mathf.Abs(localPoint.z) <= halfSize.z;
        }

        if (colliderComponent is SphereCollider sphereCollider)
        {
            Vector3 center = sphereCollider.transform.TransformPoint(sphereCollider.center);
            float maxScale = Mathf.Max(Mathf.Abs(sphereCollider.transform.lossyScale.x), Mathf.Abs(sphereCollider.transform.lossyScale.y), Mathf.Abs(sphereCollider.transform.lossyScale.z));
            float radius = sphereCollider.radius * maxScale;
            return (worldPosition - center).sqrMagnitude <= radius * radius;
        }

        Vector3 closestPoint = colliderComponent.ClosestPoint(worldPosition);
        return (closestPoint - worldPosition).sqrMagnitude < 0.0001f;
    }

    private Material CreateSharedMaterial(Color minColor, Color maxColor)
    {
        if (_overrideMaterial != null)
            return _overrideMaterial;

        Shader shader = FindSupportedShader();
        Material material = new Material(shader);
        material.color = minColor == maxColor ? minColor : Color.Lerp(minColor, maxColor, 0.5f);
        return material;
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

    private float RandomRange(float min, float max)
    {
        return min + ((float)_random.NextDouble() * (max - min));
    }
}
