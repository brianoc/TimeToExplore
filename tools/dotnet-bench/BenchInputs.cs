using System;
using TimeToExplore.Core;
using TimeToExplore.Simulation;

namespace TimeToExplore.DotnetBench
{
    /// <summary>
    /// The departure state every bench route starts from: the station's own
    /// state for the Gateway anchor, or the conic parking orbit for a planet,
    /// with the orbit's phase prograde to the planet's own flight.
    ///
    /// <c>tools/bench.sh</c>'s editor routes and the matrix's cells share it,
    /// so the two instruments cannot drift apart.
    /// </summary>
    internal static class BenchInputs
    {
        internal static ShipState DepartureState(SolarSystemModel model, string bodyId,
            double julianDate)
        {
            BodyRuntime body = model.Get(bodyId)
                ?? throw new ArgumentException($"No body '{bodyId}'.");
            model.ComputeState(body, julianDate, out Vector3d bodyPosition,
                out Vector3d bodyVelocity);

            if (body.Data.IsStation)
                return new ShipState(julianDate, bodyPosition, bodyVelocity);

            double radius = ParkingOrbit.ConicRadiusM(body);
            double speed = TwoBody.CircularSpeedMps(body.Gm, radius);

            Vector3d planeVelocity = bodyVelocity
                - body.PoleEcliptic * Vector3d.Dot(bodyVelocity, body.PoleEcliptic);
            Vector3d tangent = planeVelocity.SqrMagnitude > 1.0
                ? planeVelocity.Normalized
                : body.EquatorY;
            Vector3d radial = Vector3d.Cross(tangent, body.PoleEcliptic).Normalized;

            return new ShipState(julianDate,
                bodyPosition + radial * radius,
                bodyVelocity + tangent * speed);
        }
    }
}
