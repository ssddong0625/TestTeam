using UnityEngine;

public class ZeroGDriftState : IPlayerState
{
    private readonly PlayerFishNetStateMachine _stateMachine;

    public ZeroGDriftState(PlayerFishNetStateMachine stateMachine)
    {
        _stateMachine = stateMachine;
    }

    public void Enter()
    {
        _stateMachine.PrepareDriftBody();
    }

    public void Tick(float dt)
    {
    }

    public void FixedTick(float fdt)
    {
        _stateMachine.ApplyZeroGDriftMovement(_stateMachine.GetServerInput(), 1f);
    }

    public void Exit()
    {
    }
}
