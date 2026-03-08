using FishNet.Object;

public partial class PlayerFishNetStateMachine
{
    public void AuthorizeGravityTransitionLocal(ShipGravityVolumeFish volume, bool targetInsideShip)
    {
        if (!IsOwner)
            return;

        _localAuthorizedGravityTransitionVolume = volume;
        _localAuthorizedGravityTransitionTargetInside = targetInsideShip;
    }

    public bool ConsumeGravityTransitionAuthorizationLocal(ShipGravityVolumeFish volume, bool targetInsideShip)
    {
        if (_localAuthorizedGravityTransitionVolume != volume || _localAuthorizedGravityTransitionTargetInside != targetInsideShip)
            return false;

        _localAuthorizedGravityTransitionVolume = null;
        _localAuthorizedGravityTransitionTargetInside = false;
        _localGravityTransitionVolume = null;
        _localGravityTransitionTargetInside = false;
        return true;
    }

    [Server]
    public void AuthorizeGravityTransitionServer(ShipGravityVolumeFish volume, bool targetInsideShip)
    {
        _serverAuthorizedGravityTransitionVolume = volume;
        _serverAuthorizedGravityTransitionTargetInside = targetInsideShip;
    }

    [Server]
    public bool ConsumeGravityTransitionAuthorizationServer(ShipGravityVolumeFish volume, bool targetInsideShip)
    {
        if (_serverAuthorizedGravityTransitionVolume != volume || _serverAuthorizedGravityTransitionTargetInside != targetInsideShip)
            return false;

        _serverAuthorizedGravityTransitionVolume = null;
        _serverAuthorizedGravityTransitionTargetInside = false;
        _serverGravityTransitionVolume = null;
        _serverGravityTransitionTargetInside = false;
        return true;
    }
}
