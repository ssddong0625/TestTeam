using UnityEngine;

[System.Serializable]
public class TetherDebugSettings
{
    public bool enabled = true;
    [Range(1, 3)] public int dummyCount = 3;
    public Vector3[] spawnOffsets = new[]
    {
        new Vector3(1.75f, 0f, 0f),
        new Vector3(3.5f, 0f, 0f),
        new Vector3(5.25f, 0f, 0f)
    };
    public Vector3[] debugDriveDirections = new[]
    {
        new Vector3(1f, 0f, 1f),
        new Vector3(-1f, 0f, 0.35f),
        new Vector3(0.25f, 0f, -1f)
    };
    public float[] debugDriveStrengthMultipliers = new[]
    {
        1.4f,
        0.85f,
        2.2f
    };
    public float debugLinkMaxLength = 2.25f;
    public float debugPullStrength = 85f;
    public float debugMaxAppliedAcceleration = 60f;
    public bool mirrorOwnerEnvironment = true;
    public bool showLinkDebug = true;
}
