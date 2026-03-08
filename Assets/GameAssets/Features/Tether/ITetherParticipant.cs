using UnityEngine;

public interface ITetherParticipant
{
    Transform Root { get; }
    Rigidbody Body { get; }
    int SessionOrder { get; }
    float TetherLengthBonus { get; }
}
