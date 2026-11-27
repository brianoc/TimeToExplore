namespace TimeToExplore.Simulation
{
    /// <summary>
    /// Which way the burn–coast–burn profile's second fixed burn points: a
    /// <see cref="Brake"/> sheds speed into the target's frame, and an
    /// <see cref="Accelerate"/> adds it. The profile has only ever braked, so
    /// <see cref="Brake"/> is the default and the sense every successful plan
    /// carries. A coast that arrives slower than the target's frame needs an
    /// acceleration, and that is the one case the planner builds
    /// <see cref="Accelerate"/>: automatically, after the deceleration path
    /// refuses, never as a player choice and never as a route row.
    /// <para>
    /// The sense is measured from the settled thrust direction against the
    /// brake's start velocity, not assumed from the path that built it. The
    /// fixed direction is still the authority the arcs fly; this type is for the
    /// flight report and the diagnostics.
    /// </para>
    /// </summary>
    public enum SecondBurnSense
    {
        Brake,
        Accelerate
    }
}
