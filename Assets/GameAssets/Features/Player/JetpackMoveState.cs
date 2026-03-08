using UnityEngine;

public class JetpackMoveState : IPlayerState
{
    private readonly PlayerFishNetStateMachine _stateMachine;

    public JetpackMoveState(PlayerFishNetStateMachine stateMachine)
    {
        _stateMachine = stateMachine;
    }

    public void Enter()
    {
        _stateMachine.PrepareJetpackBody();
        Debug.Log("[Jetpack] Jetpack mode entered.");
    }

    public void Tick(float dt)
    {
    }

    public void FixedTick(float fdt)
    {
        _stateMachine.ApplyJetpackMovement(_stateMachine.GetServerInput(), fdt, 1f, true);
    }

    public void Exit()
    {
    }
}
