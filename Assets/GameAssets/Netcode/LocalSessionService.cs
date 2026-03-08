using System.Collections.Generic;
using FishNet.Connection;
using UnityEngine;

public class LocalSessionService : MonoBehaviour, ISessionService
{
    private readonly List<SessionParticipant> _participants = new List<SessionParticipant>(4);

    [SerializeField] private string _sessionId = "local-session";

    public string SessionId => _sessionId;
    public IReadOnlyList<SessionParticipant> Participants => _participants;

    public int RegisterParticipant(NetworkConnection connection, PlayerFishNetStateMachine player)
    {
        int connectionId = connection.ClientId;

        for (int i = 0; i < _participants.Count; i++)
        {
            if (_participants[i].ConnectionId != connectionId)
                continue;

            SessionParticipant existing = _participants[i];
            existing.Player = player;
            _participants[i] = existing;
            return existing.SessionOrder;
        }

        int order = _participants.Count;
        _participants.Add(new SessionParticipant
        {
            ConnectionId = connectionId,
            SessionOrder = order,
            ReconnectToken = "local-" + connectionId,
            Player = player
        });
        return order;
    }

    public void UnregisterParticipant(NetworkConnection connection)
    {
        int connectionId = connection.ClientId;
        for (int i = _participants.Count - 1; i >= 0; i--)
        {
            if (_participants[i].ConnectionId == connectionId)
                _participants.RemoveAt(i);
        }
    }

    public bool TryGetParticipant(NetworkConnection connection, out SessionParticipant participant)
    {
        int connectionId = connection.ClientId;
        for (int i = 0; i < _participants.Count; i++)
        {
            if (_participants[i].ConnectionId == connectionId)
            {
                participant = _participants[i];
                return true;
            }
        }

        participant = default;
        return false;
    }
}
