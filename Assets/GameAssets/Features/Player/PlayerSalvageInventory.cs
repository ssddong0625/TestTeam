using UnityEngine;

public class PlayerSalvageInventory : MonoBehaviour
{
    [SerializeField] private int _scrapCount;
    [SerializeField] private int _jetpackEfficiencyLevel;
    [SerializeField] private int _tetherLengthLevel;
    [SerializeField] private int _carryStrengthLevel;

    public int ScrapCount => _scrapCount;
    public int JetpackEfficiencyLevel => _jetpackEfficiencyLevel;
    public int TetherLengthLevel => _tetherLengthLevel;
    public int CarryStrengthLevel => _carryStrengthLevel;

    public void AddScrap(int amount)
    {
        if (amount > 0)
            _scrapCount += amount;
    }

    public bool SpendScrap(int amount)
    {
        if (amount <= 0)
            return true;

        if (_scrapCount < amount)
            return false;

        _scrapCount -= amount;
        return true;
    }

    public void ApplyUpgrade(PlayerUpgradeType upgradeType)
    {
        switch (upgradeType)
        {
            case PlayerUpgradeType.JetpackEfficiency:
                _jetpackEfficiencyLevel++;
                break;
            case PlayerUpgradeType.TetherLength:
                _tetherLengthLevel++;
                break;
            case PlayerUpgradeType.CarryStrength:
                _carryStrengthLevel++;
                break;
        }
    }

    public float GetJetpackFuelMultiplier()
    {
        return Mathf.Clamp(1f - (_jetpackEfficiencyLevel * 0.12f), 0.45f, 1f);
    }

    public float GetTetherLengthBonus()
    {
        return _tetherLengthLevel * 1.5f;
    }

    public float GetCarrySpeedMultiplier()
    {
        return 1f + (_carryStrengthLevel * 0.12f);
    }
}
