using UnityEngine;

public class PlayerInputReader : MonoBehaviour
{
    public PlayerInputPayload Read(Transform cameraTransform, Transform fallbackTransform)
    {
        PlayerInputPayload payload = default;
        payload.Move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        payload.LookDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        payload.JumpPressed = Input.GetKeyDown(KeyCode.Space) || Input.GetButtonDown("Jump");
        payload.AscendHeld = Input.GetKey(KeyCode.Q);
        payload.DescendHeld = Input.GetKey(KeyCode.E);
        payload.InteractPressed = Input.GetKeyDown(KeyCode.T);
        payload.BoostHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        payload.ToggleViewPressed = Input.GetKeyDown(KeyCode.V);
        payload.ToggleJetpackPressed = Input.GetKeyDown(KeyCode.J);
        payload.StopRotationPressed = Input.GetKeyDown(KeyCode.G);

        Transform yawSource = cameraTransform != null ? cameraTransform : fallbackTransform;
        payload.CameraYaw = yawSource != null ? yawSource.eulerAngles.y : 0f;
        return payload;
    }
}
