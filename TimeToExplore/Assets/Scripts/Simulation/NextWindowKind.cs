namespace TimeToExplore.Simulation
{
    /// <summary>
    /// What a refused plan's <see cref="TrajectoryPlan.NextWindowJulianDate"/>
    /// means, when it carries one. A plan the drive can fly, or one refused for
    /// a reason a later window cannot fix, carries <see cref="None"/> and a
    /// <c>NaN</c> date.
    /// <para>
    /// <see cref="ShortWayGeometry"/> is the geometry scan's answer: the short
    /// arc is prograde again at that arrival date, but the date was beyond the
    /// floor search's growth cap or the seeded search still refused. The date is
    /// for the HUD and for the next-window route candidate; it never promises a
    /// plan.
    /// </para>
    /// </summary>
    public enum NextWindowKind
    {
        None,
        ShortWayGeometry
    }
}
