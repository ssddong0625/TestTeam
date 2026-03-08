[System.Serializable]
public struct PlayerNetworkState
{
    public PlayerGameplayState GameplayState;
    public bool InShipGravity;
    public bool HasJetpackEquipped;
    public bool JetpackToggleOn;
    public bool IsCarrying;
    public bool IsRepairing;
    public bool IsDragged;
    public float Fuel;
    public int ScrapCount;
    public int SessionOrder;
}
