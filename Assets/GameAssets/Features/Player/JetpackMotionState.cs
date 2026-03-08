using UnityEngine;

[System.Serializable]
public struct JetpackMotionState
{
    public float Speed;
    public Vector3 Direction;
    public bool IsBoosting;
    public bool IsBrakingToReverse;
    public float BoostFuelMultiplier;

    public void Capture(Vector3 velocity, bool isBoosting, bool isBrakingToReverse, float boostFuelMultiplier)
    {
        Speed = velocity.magnitude;
        Direction = (Speed > 0.0001f) ? velocity / Speed : Vector3.zero;
        IsBoosting = isBoosting;
        IsBrakingToReverse = isBrakingToReverse;
        BoostFuelMultiplier = boostFuelMultiplier;
    }
}
