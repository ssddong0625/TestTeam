using System.Collections.Generic;
using FishNet.Connection;

public interface ISessionService
{
    string SessionId { get; }
    IReadOnlyList<SessionParticipant> Participants { get; }
    int RegisterParticipant(NetworkConnection connection, PlayerFishNetStateMachine player);
    void UnregisterParticipant(NetworkConnection connection);
    bool TryGetParticipant(NetworkConnection connection, out SessionParticipant participant);
}
