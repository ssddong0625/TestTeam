using UnityEngine;

public class CarryState : IPlayerState
{
    private readonly PlayerFishNetStateMachine _stateMachine;

    public CarryState(PlayerFishNetStateMachine stateMachine)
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
        PlayerInputPayload input = _stateMachine.GetServerInput();
        float carryMultiplier = _stateMachine.GetCarryMoveMultiplier();

        if (_stateMachine.InShipGravity)
        {
            _stateMachine.ApplyGroundMovement(input, fdt, carryMultiplier, true);
        }
        else if (_stateMachine.IsJetpackActive)
        {
            _stateMachine.ApplyJetpackMovement(input, fdt, carryMultiplier, false);
        }
        else
        {
            _stateMachine.ApplyZeroGDriftMovement(input, carryMultiplier);
        }
    }

    public void Exit()
    {
    }
}
