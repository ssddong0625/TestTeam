[System.Serializable]
public struct TetherLinkState
{
    public int PlayerAOrder;
    public int PlayerBOrder;
    public float MaxLength;
    public float CurrentDistance;
    public float TensionRatio;
    public bool IsForcingPull;
    public bool IsBrokenOrDisabled;
}
