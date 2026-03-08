using UnityEngine;

public class RepairState : IPlayerState
{
    private readonly PlayerFishNetStateMachine _stateMachine;

    public RepairState(PlayerFishNetStateMachine stateMachine)
    {
        _stateMachine = stateMachine;
    }

    public void Enter()
    {
        _stateMachine.ConfigureBodyForCurrentEnvironment();
    }

    public void Tick(float dt)
    {
    }

    public void FixedTick(float fdt)
    {
        Rigidbody rb = _stateMachine.rb;
        rb.AddForce(-rb.velocity * _stateMachine.repairDamping, ForceMode.Acceleration);
    }

    public void Exit()
    {
    }
}
