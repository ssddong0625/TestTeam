using UnityEngine;

public struct PlayerInputPayload
{
    public Vector2 Move;
    public Vector2 LookDelta;
    public bool JumpPressed;
    public bool AscendHeld;
    public bool DescendHeld;
    public bool InteractPressed;
    public bool BoostHeld;
    public bool ToggleViewPressed;
    public bool ToggleJetpackPressed;
    public bool StopRotationPressed;
    public float CameraYaw;

    public bool BrakeHeld
    {
        get => BoostHeld;
        set => BoostHeld = value;
    }
}
