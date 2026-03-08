using UnityEngine;

public class DraggedState : IPlayerState
{
    private readonly PlayerFishNetStateMachine _stateMachine;

    public DraggedState(PlayerFishNetStateMachine stateMachine)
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
        rb.AddForce(-rb.velocity * _stateMachine.draggedDamping, ForceMode.Acceleration);
    }

    public void Exit()
    {
    }
}
