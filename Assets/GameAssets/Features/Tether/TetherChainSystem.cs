using System.Collections.Generic;
using UnityEngine;

public class TetherChainSystem : MonoBehaviour
{
    private static TetherChainSystem _instance;
    private static Material _sharedLineMaterial;

    [SerializeField] private float _baseMaxLength = 8f;
    [SerializeField] private float _pullStrength = 30f;
    [SerializeField] private float _maxAppliedAcceleration = 18f;
    [SerializeField] private float _hardSnapStrength = 0.65f;
    [SerializeField] private bool _showLinkDebug = true;
    [SerializeField] private float _lineWidth = 0.08f;
    [SerializeField] private Color _slackColor = new Color(0.3f, 0.95f, 1f, 0.95f);
    [SerializeField] private Color _tensionColor = new Color(1f, 0.35f, 0.2f, 0.95f);

    private readonly List<ITetherParticipant> _participants = new List<ITetherParticipant>(4);
    private readonly List<TetherLinkState> _linkStates = new List<TetherLinkState>(3);
    private readonly List<LineRenderer> _lineRenderers = new List<LineRenderer>(3);

    public static TetherChainSystem EnsureExists()
    {
        if (_instance != null)
            return _instance;

        TetherChainSystem existing = Object.FindFirstObjectByType<TetherChainSystem>();
        if (existing != null)
        {
            _instance = existing;
            EnsureDebugBootstrapExists();
            return _instance;
        }

        GameObject systemObject = new GameObject("TetherChainSystem");
        _instance = systemObject.AddComponent<TetherChainSystem>();
        DontDestroyOnLoad(systemObject);
        EnsureDebugBootstrapExists();
        return _instance;
    }

    public IReadOnlyList<TetherLinkState> LinkStates => _linkStates;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
    }

    public void SetDebugVisible(bool visible)
    {
        _showLinkDebug = visible;
        for (int i = 0; i < _lineRenderers.Count; i++)
        {
            if (_lineRenderers[i] != null)
                _lineRenderers[i].enabled = visible;
        }
    }

    public void ConfigureDebugTether(float maxLength, float pullStrength, float maxAppliedAcceleration)
    {
        _baseMaxLength = Mathf.Max(0.5f, maxLength);
        _pullStrength = Mathf.Max(1f, pullStrength);
        _maxAppliedAcceleration = Mathf.Max(1f, maxAppliedAcceleration);
        RebuildLinkStates();
    }

    public void RegisterParticipant(ITetherParticipant participant)
    {
        if (participant == null || _participants.Contains(participant))
            return;

        _participants.Add(participant);
        SortParticipants();
        RebuildLinkStates();
    }

    public void UnregisterParticipant(ITetherParticipant participant)
    {
        if (participant == null)
            return;

        if (_participants.Remove(participant))
            RebuildLinkStates();
    }

    public void RegisterPlayer(PlayerFishNetStateMachine player)
    {
        RegisterParticipant(player);
    }

    public void UnregisterPlayer(PlayerFishNetStateMachine player)
    {
        UnregisterParticipant(player);
    }

    private void FixedUpdate()
    {
        CleanupParticipants();

        if (_participants.Count < 2)
        {
            UpdateLineRenderers();
            return;
        }

        for (int i = 0; i < _participants.Count - 1; i++)
        {
            ITetherParticipant a = _participants[i];
            ITetherParticipant b = _participants[i + 1];

            if (a == null || b == null || a.Body == null || b.Body == null || a.Root == null || b.Root == null)
                continue;

            Vector3 delta = b.Root.position - a.Root.position;
            float distance = delta.magnitude;
            float maxLength = GetLinkMaxLength(a, b);
            bool forcingPull = distance > maxLength;

            TetherLinkState linkState = new TetherLinkState
            {
                PlayerAOrder = a.SessionOrder,
                PlayerBOrder = b.SessionOrder,
                MaxLength = maxLength,
                CurrentDistance = distance,
                TensionRatio = maxLength > 0.001f ? distance / maxLength : 0f,
                IsForcingPull = forcingPull,
                IsBrokenOrDisabled = false
            };

            if (i < _linkStates.Count)
                _linkStates[i] = linkState;

            if (!forcingPull || distance < 0.001f)
                continue;

            Vector3 direction = delta / distance;
            float overshoot = distance - maxLength;
            float accelMagnitude = Mathf.Min(overshoot * _pullStrength, _maxAppliedAcceleration);
            Vector3 accel = direction * accelMagnitude;

            a.Body.AddForce(accel, ForceMode.Acceleration);
            b.Body.AddForce(-accel, ForceMode.Acceleration);

            Vector3 snapOffset = direction * (overshoot * _hardSnapStrength * 0.5f);
            if (!a.Body.isKinematic)
                a.Body.MovePosition(a.Body.position + snapOffset);
            if (!b.Body.isKinematic)
                b.Body.MovePosition(b.Body.position - snapOffset);
        }

        UpdateLineRenderers();
    }

    private void OnGUI()
    {
        if (!_showLinkDebug || _linkStates.Count == 0)
            return;

        GUILayout.BeginArea(new Rect(12f, 12f, 360f, 220f), GUI.skin.box);
        GUILayout.Label($"Tether Debug participants {_participants.Count}");
        for (int i = 0; i < _linkStates.Count; i++)
        {
            TetherLinkState state = _linkStates[i];
            GUILayout.Label($"{state.PlayerAOrder}-{state.PlayerBOrder} dist {state.CurrentDistance:F2}/{state.MaxLength:F2} tension {state.TensionRatio:F2} pull {state.IsForcingPull}");
        }
        GUILayout.EndArea();
    }

    private float GetLinkMaxLength(ITetherParticipant a, ITetherParticipant b)
    {
        float bonus = a.TetherLengthBonus + b.TetherLengthBonus;
        return _baseMaxLength + (bonus * 0.5f);
    }

    private void SortParticipants()
    {
        _participants.Sort((left, right) => left.SessionOrder.CompareTo(right.SessionOrder));
    }

    private void RebuildLinkStates()
    {
        SortParticipants();
        _linkStates.Clear();

        for (int i = 0; i < _participants.Count - 1; i++)
        {
            ITetherParticipant a = _participants[i];
            ITetherParticipant b = _participants[i + 1];
            _linkStates.Add(new TetherLinkState
            {
                PlayerAOrder = a != null ? a.SessionOrder : -1,
                PlayerBOrder = b != null ? b.SessionOrder : -1,
                MaxLength = a != null && b != null ? GetLinkMaxLength(a, b) : _baseMaxLength
            });
        }

        EnsureLineRendererCount(_linkStates.Count);
        UpdateLineRenderers();
    }

    private void EnsureLineRendererCount(int count)
    {
        while (_lineRenderers.Count < count)
        {
            GameObject lineObject = new GameObject($"TetherLine_{_lineRenderers.Count}");
            lineObject.transform.SetParent(transform, false);

            LineRenderer lineRenderer = lineObject.AddComponent<LineRenderer>();
            lineRenderer.positionCount = 2;
            lineRenderer.startWidth = _lineWidth;
            lineRenderer.endWidth = _lineWidth;
            lineRenderer.useWorldSpace = true;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.material = GetSharedLineMaterial();
            lineRenderer.enabled = _showLinkDebug;
            _lineRenderers.Add(lineRenderer);
        }

        for (int i = 0; i < _lineRenderers.Count; i++)
        {
            bool active = i < count;
            if (_lineRenderers[i] != null)
                _lineRenderers[i].gameObject.SetActive(active);
        }
    }

    private void UpdateLineRenderers()
    {
        EnsureLineRendererCount(_linkStates.Count);

        for (int i = 0; i < _linkStates.Count; i++)
        {
            if (i >= _participants.Count - 1)
                break;

            ITetherParticipant a = _participants[i];
            ITetherParticipant b = _participants[i + 1];
            LineRenderer lineRenderer = _lineRenderers[i];
            if (a == null || b == null || a.Root == null || b.Root == null || lineRenderer == null)
                continue;

            Vector3 start = a.Root.position + (Vector3.up * 0.9f);
            Vector3 end = b.Root.position + (Vector3.up * 0.9f);
            lineRenderer.SetPosition(0, start);
            lineRenderer.SetPosition(1, end);

            TetherLinkState state = _linkStates[i];
            Color lineColor = Color.Lerp(_slackColor, _tensionColor, Mathf.Clamp01(state.TensionRatio));
            lineRenderer.startColor = lineColor;
            lineRenderer.endColor = lineColor;
            lineRenderer.enabled = _showLinkDebug;
        }
    }

    private static void EnsureDebugBootstrapExists()
    {
        if (Object.FindFirstObjectByType<TetherDebugBootstrap>() != null)
            return;

        GameObject bootstrapObject = new GameObject("TetherDebugBootstrap");
        Object.DontDestroyOnLoad(bootstrapObject);
        bootstrapObject.AddComponent<TetherDebugBootstrap>();
    }

    private void CleanupParticipants()
    {
        bool removed = false;
        for (int i = _participants.Count - 1; i >= 0; i--)
        {
            ITetherParticipant participant = _participants[i];
            if (participant == null || participant.Root == null || participant.Body == null)
            {
                _participants.RemoveAt(i);
                removed = true;
            }
        }

        if (removed)
            RebuildLinkStates();
    }

    private static Material GetSharedLineMaterial()
    {
        if (_sharedLineMaterial != null)
            return _sharedLineMaterial;

        Shader lineShader = Shader.Find("Sprites/Default");
        if (lineShader == null)
            return null;

        _sharedLineMaterial = new Material(lineShader)
        {
            name = "TetherLineMaterial"
        };
        return _sharedLineMaterial;
    }
}
