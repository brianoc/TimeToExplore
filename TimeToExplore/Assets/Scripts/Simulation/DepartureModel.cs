namespace TimeToExplore.Simulation
{
    /// <summary>
    /// Which departure the planner flies out of the parking orbit. The route
    /// list offers the two departures as rows, and a row forces one of them;
    /// the planner keeps a model, not a row, so the trip time, arrival style
    /// and burn level still come from the controls.
    /// <para>
    /// <see cref="Auto"/> is the shipped rule and the default: the ballistic
    /// break first, and the prograde spiral only when the break cannot lift
    /// the ship because the drive is weaker than the local gravity at the
    /// parking radius ([the spiral departure](/simulation/spiral-departure.md)).
    /// </para>
    /// </summary>
    public enum DepartureModel
    {
        /// <summary>The shipped rule: ballistic, with the spiral as the
        /// fallback on a body the break cannot lift.</summary>
        Auto,

        /// <summary>The break and the escape conic only. The spiral is never
        /// built, so a body the break cannot lift refuses with the drive's own
        /// class rather than changing the departure.</summary>
        Ballistic,

        /// <summary>The prograde spiral first at every body, whether or not
        /// the break could lift the ship. A spiral that cannot be built
        /// refuses; the builder does not fall back to the break.</summary>
        Spiral
    }
}
