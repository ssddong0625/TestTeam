using UnityEngine;

public class GroundStateShip : IPlayerState
{
    private readonly PlayerFishNetStateMachine _stateMachine;

    public GroundStateShip(PlayerFishNetStateMachine stateMachine)
    {
        _stateMachine = stateMachine;
    }

    public void Enter()
    {
        _stateMachine.PrepareGroundBody();
    }

    public void Tick(float dt)
    {
    }

    public void FixedTick(float fdt)
    {
        _stateMachine.ApplyGroundMovement(_stateMachine.GetServerInput(), fdt, 1f, true);
    }

    public void Exit()
    {
    }
}
