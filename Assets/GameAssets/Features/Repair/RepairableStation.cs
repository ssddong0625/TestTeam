using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class RepairableStation : NetworkBehaviour
{
    [SerializeField] private int _requiredScrap = 5;
    [SerializeField] private PlayerUpgradeType _completionReward = PlayerUpgradeType.None;

    private readonly SyncVar<int> _contributedScrap = new SyncVar<int>();
    private readonly SyncVar<bool> _isCompleted = new SyncVar<bool>();

    public RepairableStationState State => new RepairableStationState
    {
        RequiredScrap = _requiredScrap,
        ContributedScrap = _contributedScrap.Value,
        IsCompleted = _isCompleted.Value
    };

    [Server]
    public bool TryRepair(PlayerFishNetStateMachine player, int requestedScrap)
    {
        if (_isCompleted.Value || player == null || requestedScrap <= 0)
            return false;

        int missingScrap = _requiredScrap - _contributedScrap.Value;
        if (missingScrap <= 0)
            return false;

        int committedScrap = Mathf.Min(missingScrap, requestedScrap);
        if (!player.TrySpendScrap(committedScrap))
            return false;

        _contributedScrap.Value += committedScrap;
        if (_contributedScrap.Value >= _requiredScrap)
        {
            _isCompleted.Value = true;
            player.ApplyUpgrade(_completionReward);
        }

        return true;
    }
}
