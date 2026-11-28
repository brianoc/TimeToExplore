using System.Collections.Generic;
using UnityEngine;

namespace TimeToExplore.Rendering
{
    /// <summary>
    /// Clips a world-space polyline to the part the camera can see. A
    /// <see cref="LineRenderer"/> billboards its strip toward the view, so a
    /// segment with one end behind the camera has no consistent screen-space
    /// width: Unity still emits its quad, and the projected result can be a
    /// huge triangle that fills the frame. That is what a route did when the
    /// player zoomed in past its near end and the ship, the route's first
    /// vertex, fell behind the camera.
    ///
    /// The clip keeps the longest contiguous run in front of the near plane and
    /// interpolates the crossing point, so the drawn polyline never has a
    /// vertex behind the camera. It is a geometry correction, separate from the
    /// apparent-width rule in <see cref="LineWidth"/>. When the camera plane
    /// cuts a closed loop, it is walked from its deepest hidden vertex instead,
    /// so the run that survives the seam is the whole visible arc.
    /// </summary>
    public static class LineCameraClip
    {
        /// <summary>
        /// Write the visible part of an open polyline into
        /// <paramref name="visible"/> and return its count. Use this for a line
        /// with real ends; a closed loop takes the overload below.
        /// </summary>
        public static int Clip(IReadOnlyList<Vector3> points, Camera camera,
            List<Vector3> run, List<Vector3> visible)
        {
            return Clip(points, camera, run, visible, false);
        }

        /// <summary>
        /// Write the visible part of <paramref name="points"/> into
        /// <paramref name="visible"/> and return its count. The two scratch
        /// lists let the caller reuse storage per frame; the longer of the
        /// visible runs wins, because a line that leaves the view and re-enters
        /// it cannot be drawn as one <see cref="LineRenderer"/> polyline.
        ///
        /// A closed loop (an orbit) is different. Its last point repeats its
        /// first, so the seam where the list starts is arbitrary geometry
        /// rather than the end of the line. When the camera plane cuts the
        /// loop, the visible part wraps that seam and the longest-run rule
        /// would throw away a piece that is really on screen. A convex loop
        /// crosses a plane at most twice, so starting the walk at the vertex
        /// deepest behind the near plane always leaves the visible part as one
        /// contiguous run, and the seam falls in the hidden part.
        /// </summary>
        public static int Clip(IReadOnlyList<Vector3> points, Camera camera,
            List<Vector3> run, List<Vector3> visible, bool closed)
        {
            if (visible == null)
            {
                if (run != null) run.Clear();
                return 0;
            }

            visible.Clear();
            if (run != null) run.Clear();
            if (points == null || points.Count == 0) return 0;

            if (camera == null)
            {
                for (int i = 0; i < points.Count; i++) visible.Add(points[i]);
                return visible.Count;
            }

            Vector3 origin = camera.transform.position;
            Vector3 forward = camera.transform.forward;
            float near = Mathf.Max(camera.nearClipPlane, 1e-4f);
            List<Vector3> current = run ?? new List<Vector3>();

            // A closed loop repeats its first point last, so walk the distinct
            // vertices and then onto the start again for the closing segment.
            int vertices = closed ? points.Count - 1 : points.Count;
            if (vertices <= 0) return 0;

            int start = closed ? DeepestIndex(points, vertices, origin, forward) : 0;
            int lastStep = closed ? vertices : vertices - 1;

            Vector3 previous = default;
            float previousDepth = default;

            for (int step = 0; step <= lastStep; step++)
            {
                int index = closed ? (start + step) % vertices : step;
                Vector3 point = points[index];
                float depth = Vector3.Dot(point - origin, forward);
                bool inside = depth >= near;

                if (step == 0)
                {
                    if (inside) current.Add(point);
                }
                else if (inside && previousDepth >= near)
                {
                    current.Add(point);
                }
                else if (inside)
                {
                    current.Add(Crossing(previous, point, previousDepth, depth, near, forward, origin));
                    current.Add(point);
                }
                else if (previousDepth >= near)
                {
                    current.Add(Crossing(previous, point, previousDepth, depth, near, forward, origin));
                    KeepLongest(current, visible);
                    current.Clear();
                }

                previous = point;
                previousDepth = depth;
            }

            KeepLongest(current, visible);
            return visible.Count;
        }

        private static int DeepestIndex(IReadOnlyList<Vector3> points, int count,
            Vector3 origin, Vector3 forward)
        {
            int deepest = 0;
            float deepestDepth = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                float depth = Vector3.Dot(points[i] - origin, forward);
                if (depth < deepestDepth)
                {
                    deepestDepth = depth;
                    deepest = i;
                }
            }

            return deepest;
        }

        private static Vector3 Crossing(Vector3 from, Vector3 to, float fromDepth,
            float toDepth, float near, Vector3 forward, Vector3 origin)
        {
            float span = fromDepth - toDepth;
            float t = Mathf.Abs(span) > 1e-9f
                ? Mathf.Clamp01((fromDepth - near) / span)
                : 0f;
            Vector3 point = Vector3.Lerp(from, to, t);

            // Put the crossing exactly on the plane; the interpolation and the
            // dot product disagree by float noise at these depths.
            float depth = Vector3.Dot(point - origin, forward);
            return point + forward * (near - depth);
        }

        private static void KeepLongest(List<Vector3> candidate, List<Vector3> best)
        {
            if (candidate == null || best == null || candidate == best) return;
            if (candidate.Count <= best.Count) return;

            best.Clear();
            best.AddRange(candidate);
        }
    }
}
