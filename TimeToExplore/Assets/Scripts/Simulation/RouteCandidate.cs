using System;

namespace TimeToExplore.Simulation
{
    /// <summary>Which of the route list's rows a plan belongs to. The list is
    /// fastest, cheapest, powered, sprint, next window; the accelerating second
    /// burn is a variant of a build, not a row.</summary>
    public enum RouteKind
    {
        /// <summary>The planner's <see cref="TripPlanner.PlanFastest"/>
        /// result: the nav computer's minimum trip time.</summary>
        Fastest,

        /// <summary>The lowest delta-v trip in the measured window: a certified
        /// plan at the window's slow end. Built on selection, never by the
        /// plot.</summary>
        Cheapest,

        /// <summary>The brachistochrone with a coast at the current default
        /// plan's trip time: accelerate along the line of sight, coast, brake,
        /// then the existing capture. Built on selection, never by the
        /// plot.</summary>
        Powered,

        /// <summary>The nav minimum: the full-blast zero-coast crossing where one
        /// wins, or the coast floor where none beats it. Built on selection, never
        /// by the plot.</summary>
        Sprint,

        /// <summary>The date the short-way geometry returns. Display only: a
        /// future departure is deferred, so this row is never selected or
        /// flown.</summary>
        NextWindow
    }

    /// <summary>Which physical family a route row belongs to. The family is part
    /// of the candidate's cache geometry, so a coast plan and a powered plan at
    /// the same duration are never read as each other. <see cref="Sprint"/> is
    /// the minimum-time member of the powered family: one plan per geometry, not
    /// one per duration.</summary>
    public enum RouteFamily
    {
        /// <summary>The burn–coast–burn profile the planner has always
        /// flown.</summary>
        Coast,

        /// <summary>The accelerate/coast/decelerate crossing, built at a fixed
        /// trip time.</summary>
        Powered,

        /// <summary>The powered crossing at its minimum time. Its plan is keyed
        /// by the family alone; the slider's duration is ignored.</summary>
        Sprint
    }

    /// <summary>
    /// Which way around the Sun a candidate's coast sweeps: the prograde short
    /// way the planner flies today, or the long way. The long-way branch was
    /// measured and rejected at the solar-clearance floor
    /// ([the prototype](/technical/planning-performance.md#the-long-way-prototype-measured-and-rejected-2026-11-28)),
    /// so every shipped candidate is <see cref="ShortWay"/>; the slot stays on
    /// the candidate and in the caches so a long-way plan or seed can never be
    /// read as a short-way one.
    /// </summary>
    public enum CoastBranch
    {
        ShortWay,
        LongWay
    }

    /// <summary>
    /// One route a plot can offer: which row it is, the departure it is dated
    /// at, the coast branch, the second-burn sense and the family that built it.
    /// The candidate is the cache's geometry: a window, a plan or a pin seed
    /// built for one candidate is never read by another, even when the
    /// departure date, target, burn level and arrival style match.
    /// </summary>
    public readonly struct RouteCandidate : IEquatable<RouteCandidate>
    {
        public RouteCandidate(RouteKind kind, string label, double departureJulianDate,
            CoastBranch branch, SecondBurnSense secondBurn,
            RouteFamily family = RouteFamily.Coast)
        {
            Kind = kind;
            Label = label;
            DepartureJulianDate = departureJulianDate;
            Branch = branch;
            SecondBurn = secondBurn;
            Family = family;
        }

        public RouteKind Kind { get; }

        /// <summary>The row's label, the same words the route list shows.</summary>
        public string Label { get; }

        /// <summary>The date the trip departs, or <c>NaN</c> for a next-window
        /// candidate: its departure is in the future and is deferred, so the
        /// candidate names the window's date instead of a departure.</summary>
        public double DepartureJulianDate { get; }

        public CoastBranch Branch { get; }

        /// <summary>Which way the candidate's second burn points. Every route
        /// row asks for <see cref="SecondBurnSense.Brake"/>; the planner's
        /// accelerating variant is an automatic fallback inside one candidate,
        /// not another row.</summary>
        public SecondBurnSense SecondBurn { get; }

        /// <summary>Which physical family built the candidate. The powered and
        /// sprint rows are <see cref="RouteFamily.Powered"/> and
        /// <see cref="RouteFamily.Sprint"/>; every other row is the coast.</summary>
        public RouteFamily Family { get; }

        /// <summary>The candidate's cache geometry: the branch, the second-burn
        /// sense and the family, without the row's kind or date.</summary>
        internal RouteGeometry Geometry => new RouteGeometry(Branch, SecondBurn, Family);

        /// <summary>The row's label. The five are fixed words, so a caller that
        /// only holds a <see cref="RouteKind"/> can name it.</summary>
        public static string LabelFor(RouteKind kind)
        {
            switch (kind)
            {
                case RouteKind.Fastest: return "Fastest";
                case RouteKind.Cheapest: return "Cheapest";
                case RouteKind.Powered: return "Powered";
                case RouteKind.Sprint: return "Sprint";
                case RouteKind.NextWindow: return "Next window";
                default: return kind.ToString();
            }
        }

        public bool Equals(RouteCandidate other) =>
            Kind == other.Kind
            && string.Equals(Label, other.Label, StringComparison.Ordinal)
            && DepartureJulianDate.Equals(other.DepartureJulianDate)
            && Branch == other.Branch
            && SecondBurn == other.SecondBurn
            && Family == other.Family;

        public override bool Equals(object obj) =>
            obj is RouteCandidate other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Kind;
                hash = hash * 397 ^ (Label != null ? Label.GetHashCode() : 0);
                hash = hash * 397 ^ DepartureJulianDate.GetHashCode();
                hash = hash * 397 ^ (int)Branch;
                hash = hash * 397 ^ (int)SecondBurn;
                hash = hash * 397 ^ (int)Family;
                return hash;
            }
        }

        public override string ToString() => $"{Label} at {DepartureJulianDate:F5}";
    }

    /// <summary>
    /// One row of the route list, as the HUD reads it. The row exists whether
    /// or not its plan does: the cheapest, powered and sprint rows are on the
    /// list from the plot but carry no plan until the player selects one, and
    /// the next-window row carries the date and the refusal that produced it
    /// and is never selectable. <see cref="Plan"/> is the route's own plan at
    /// the duration that defines it — the fastest row's is the window's
    /// <see cref="TripPlanner.PlanFastest"/> plan, not the plotted start trip.
    /// </summary>
    public sealed class RouteOption
    {
        internal RouteOption(RouteCandidate candidate, TrajectoryPlan plan,
            bool selectable, CoastRefusal refusal, double nextWindowJulianDate)
        {
            Candidate = candidate;
            Plan = plan;
            IsSelectable = selectable;
            Refusal = refusal;
            NextWindowJulianDate = nextWindowJulianDate;
        }

        public RouteCandidate Candidate { get; }

        public RouteKind Kind => Candidate.Kind;

        public string Label => Candidate.Label;

        /// <summary>The route's plan, or null while it has not been built. The
        /// cheapest, powered and sprint rows are unbuilt until the player
        /// selects one.</summary>
        public TrajectoryPlan Plan { get; internal set; }

        /// <summary>Fill the row's plan once a build delivers it. The session
        /// calls this on the main thread when it publishes the plan.</summary>
        internal void SetPlan(TrajectoryPlan plan) => Plan = plan;

        public bool IsBuilt => Plan != null;

        /// <summary>True when selecting the row can publish a plan. The fastest,
        /// cheapest, powered and sprint rows are selectable on a route that
        /// plotted; the next-window row never is, because its departure is in
        /// the future and that design is deferred.</summary>
        public bool IsSelectable { get; }

        /// <summary>The refusal class the row reports. The fastest row carries
        /// its own build's class, the next-window row the class of the refused
        /// fastest plan it waits on (or <see cref="CoastRefusal.None"/> when
        /// there is no window), and an unbuilt cheapest, powered or sprint row
        /// <see cref="CoastRefusal.None"/>.</summary>
        public CoastRefusal Refusal { get; }

        /// <summary>The date the next short-way window arrives, or <c>NaN</c>
        /// on a row that has no window. Display only: it never promises a
        /// plan.</summary>
        public double NextWindowJulianDate { get; }

        public override string ToString() =>
            $"{Label}: {(Plan == null ? "unbuilt" : Plan.ToString())}";
    }

    /// <summary>
    /// The part of a <see cref="RouteCandidate"/> the caches key on. The
    /// departure date, target, burn level and arrival style are already in the
    /// window key; the branch, the second-burn sense and the family complete it,
    /// so a long-way plan or seed can never be read by a short-way build, an
    /// accelerating plan can never seed a braking one, and a coast plan is never
    /// read as a powered or sprint one at the same duration.
    /// </summary>
    internal readonly struct RouteGeometry : IEquatable<RouteGeometry>
    {
        public RouteGeometry(CoastBranch branch, SecondBurnSense secondBurn,
            RouteFamily family = RouteFamily.Coast)
        {
            Branch = branch;
            SecondBurn = secondBurn;
            Family = family;
        }

        public CoastBranch Branch { get; }
        public SecondBurnSense SecondBurn { get; }

        /// <summary>Which family the window or plan was built for.</summary>
        public RouteFamily Family { get; }

        /// <summary>The geometry every coast route row asks for today: the short
        /// way, braking.</summary>
        public static RouteGeometry ShortWayBrake =>
            new RouteGeometry(CoastBranch.ShortWay, SecondBurnSense.Brake);

        public RouteGeometry WithSense(SecondBurnSense sense) =>
            new RouteGeometry(Branch, sense, Family);

        public bool Equals(RouteGeometry other) =>
            Branch == other.Branch && SecondBurn == other.SecondBurn
            && Family == other.Family;

        public override bool Equals(object obj) =>
            obj is RouteGeometry other && Equals(other);

        public override int GetHashCode() =>
            ((int)Branch * 397 ^ (int)SecondBurn) * 397 ^ (int)Family;

        public override string ToString() => $"{Branch}/{SecondBurn}/{Family}";
    }
}
