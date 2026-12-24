namespace Seamkeep.Core
{
    /// <summary>
    /// High-level grounded platforming & traversal states for the SEAMKEEP hero doll.
    /// </summary>
    public enum SeamLocomotionState
    {
        Grounded = 0,
        Braking = 1,
        Jumping = 2,
        Falling = 3,
        Landing = 4,
        LedgeClimbing = 5,
        Pushing = 6,
        LowHopping = 7
    }
}
