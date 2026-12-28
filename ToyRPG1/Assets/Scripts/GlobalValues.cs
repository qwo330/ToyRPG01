public static class GlobalValues
{
    public const float Gravity = -9.8f;
    public const float GroundedForce = -2f;
    public const float IgnoreDistance = 0.001f;
    public const float DefaultTargetRange = 4f;
    
    public const float HorizontalRelocationThresholdSqr = 25f; // 5f * 5f
    public const float VerticalRelocationThreshold = 5f;
    public const float HorizontalMoveToleranceSqr = 0.0025f; // 0.05f * 0.05f
    public const float CommandRotationToleranceDegrees = 7f; // 5f ~ 10f
    public const float RotationAlignmentDotThreshold = 0.999f; // 0.998f ~ 0.9995f

    public const float ServerPositionToleranceSqr = 0.0025f; // 0.05f * 0.05f
    public const float ServerRotationToleranceDegrees = 7f;
}
