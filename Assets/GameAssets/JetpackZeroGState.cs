using UnityEngine;

public class JetpackZeroGState : IPlayerState
{
    private readonly PlayerFishNetStateMachine sm;
    public JetpackZeroGState(PlayerFishNetStateMachine sm) => this.sm = sm;

    public void Enter()
    {
        sm.rb.useGravity = false;
        sm.rb.drag = sm.jetpackDrag;
        sm.rb.angularDrag = sm.angularDrag;

        var e = sm.transform.eulerAngles;
        sm.transform.rotation = Quaternion.Euler(0f, e.y, 0f);
    }

    public void Tick(float dt) { }

    public void FixedTick(float fdt)
    {
        var input = sm.GetServerInput();

        Vector3 f = sm.GetPlanarForwardFromYaw(input.CameraYaw);
        Vector3 r = sm.GetPlanarRightFromYaw(input.CameraYaw);

        Vector3 planarDir = (r * input.Move.x + f * input.Move.y);
        if (planarDir.sqrMagnitude > 1f) planarDir.Normalize();

        float vertical = 0f;
        if (input.AscendHeld) vertical += 1f;
        if (input.DescendHeld) vertical -= 1f;

        Vector3 accel =
            planarDir * sm.jetpackPlanarAccel +
            Vector3.up * (vertical * sm.jetpackVerticalAccel);

        sm.rb.AddForce(accel, ForceMode.Acceleration);

        // 입력 없으면 감속
        bool noInput = planarDir.sqrMagnitude < 0.0001f && Mathf.Abs(vertical) < 0.01f;
        if (noInput)
            sm.rb.AddForce(-sm.rb.velocity * sm.jetpackDamping, ForceMode.Acceleration);

        // 브레이크
        if (input.BrakeHeld)
            sm.rb.AddForce(-sm.rb.velocity * sm.brakeDamping, ForceMode.Acceleration);

        // 최고속 제한
        Vector3 v = sm.rb.velocity;
        if (v.magnitude > sm.jetpackMaxSpeed)
            sm.rb.velocity = v.normalized * sm.jetpackMaxSpeed;

        // 회전: S면 회전 금지(백워킹)
        Vector3 faceDir;
        if (input.Move.y < 0f)
            faceDir = f;
        else
            faceDir = (planarDir.sqrMagnitude > 0.001f) ? planarDir : f;

        if (faceDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(faceDir, Vector3.up);
            sm.transform.rotation = Quaternion.Slerp(sm.transform.rotation, targetRot, sm.turnSpeed * fdt);
        }

        var e = sm.transform.eulerAngles;
        sm.transform.rotation = Quaternion.Euler(0f, e.y, 0f);
    }

    public void Exit() { }
}