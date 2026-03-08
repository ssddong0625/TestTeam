using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class ZeroGDebrisBody : MonoBehaviour
{
    private ZeroGDebrisField _field;
    private Rigidbody _body;
    private bool _isAsteroid;
    private bool _isActiveFromPool;
    private float _returnToPoolAt;

    public Rigidbody Body => _body;
    public bool IsAsteroid => _isAsteroid;
    public bool IsActiveFromPool => _isActiveFromPool;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
    }

    public void Initialize(ZeroGDebrisField field, bool isAsteroid)
    {
        _field = field;
        _isAsteroid = isAsteroid;
        if (_body == null)
            _body = GetComponent<Rigidbody>();
    }

    public void SetAsteroid(bool isAsteroid)
    {
        _isAsteroid = isAsteroid;
    }

    public void Activate(float returnToPoolAt)
    {
        _isActiveFromPool = true;
        _returnToPoolAt = returnToPoolAt;
    }

    public void Deactivate()
    {
        _isActiveFromPool = false;
        _returnToPoolAt = 0f;
    }

    public bool ShouldReturnToPool(float currentTime)
    {
        return _isActiveFromPool && currentTime >= _returnToPoolAt;
    }

    private void FixedUpdate()
    {
        if (_field != null && _isActiveFromPool)
            _field.SimulateBody(this);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!_isActiveFromPool)
            return;

        PlayerFishNetStateMachine player = collision.collider.GetComponentInParent<PlayerFishNetStateMachine>();
        if (player == null || !player.IsServerInitialized)
            return;

        Vector3 impactVelocity = _body != null && _body.velocity.sqrMagnitude > 0.001f
            ? _body.velocity
            : collision.relativeVelocity;
        float speed = impactVelocity.magnitude;
        if (speed <= 0.01f)
            return;

        Vector3 direction = impactVelocity.normalized;
        ImpactPayload payload = new ImpactPayload
        {
            Direction = direction,
            Speed = speed,
            MassClass = _isAsteroid ? ImpactMassClass.Heavy : ImpactMassClass.Light,
            SourceType = _isAsteroid ? ImpactSourceType.Asteroid : ImpactSourceType.Debris,
            LinearImpulse = _isAsteroid
                ? Mathf.Clamp(speed * 0.22f, player.asteroidImpactImpulse * 0.7f, player.asteroidImpactImpulse)
                : Mathf.Clamp(speed * 0.045f, player.debrisImpactImpulse * 0.45f, player.debrisImpactImpulse),
            AngularImpulse = _isAsteroid
                ? Mathf.Clamp(speed * 0.03f, player.debrisAngularImpulse, player.asteroidAngularImpulse)
                : Mathf.Clamp(speed * 0.015f, player.debrisAngularImpulse * 0.45f, player.debrisAngularImpulse)
        };

        player.ApplyImpact(payload);
    }
}
