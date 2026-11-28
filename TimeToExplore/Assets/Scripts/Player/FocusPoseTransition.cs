using UnityEngine;

namespace TimeToExplore.Player
{
    /// <summary>
    /// The two tweens a focus uses: the camera position and the camera
    /// rotation, both driven by one smoothstep.
    ///
    /// The position is an offset from the render origin. Its distance from the
    /// origin interpolates geometrically, so a dive between a wide map view and
    /// a body's four-radius frame covers several orders of magnitude without
    /// stalling at the far end and snapping in at the last moment. The bearing
    /// turns along the shortest arc, and the rotation is a direct slerp, so a
    /// target already on screen is eased to the centre rather than cut there.
    ///
    /// Plain C#, so the endpoints, the easing, and the rotation are verified in
    /// EditMode without a scene.
    /// </summary>
    public sealed class FocusPoseTransition
    {
        public const float DefaultDurationSeconds = 1f;

        public float DurationSeconds = DefaultDurationSeconds;
        public bool IsActive { get; private set; }
        public float Progress { get; private set; }
        public float EasedProgress { get; private set; }

        public Vector3 StartOffsetUnits { get; private set; }
        public Vector3 EndOffsetUnits { get; private set; }
        public Quaternion StartRotation { get; private set; } = Quaternion.identity;
        public Quaternion EndRotation { get; private set; } = Quaternion.identity;

        private float _elapsedSeconds;
        private float _startDistance;
        private float _endDistance;
        private Vector3 _startDirection;
        private Vector3 _endDirection;
        private Quaternion _directionTurn = Quaternion.identity;

        public void Begin(Vector3 startOffsetUnits, Quaternion startRotation,
            Vector3 endOffsetUnits, Quaternion endRotation)
        {
            StartOffsetUnits = startOffsetUnits;
            StartRotation = startRotation;
            EndOffsetUnits = endOffsetUnits;
            EndRotation = endRotation;

            _startDistance = startOffsetUnits.magnitude;
            _endDistance = endOffsetUnits.magnitude;
            if (_startDistance > 1e-6f && _endDistance > 1e-6f)
            {
                _startDirection = startOffsetUnits / _startDistance;
                _endDirection = endOffsetUnits / _endDistance;
                _directionTurn = Quaternion.FromToRotation(_startDirection, _endDirection);
            }

            _elapsedSeconds = 0f;
            Progress = 0f;
            EasedProgress = 0f;
            IsActive = true;
        }

        /// <summary>
        /// Advance the clock. Returns true on the step that reaches the end,
        /// at which point <see cref="IsActive"/> is already false and the
        /// caller should snap to the exact endpoints.
        /// </summary>
        public bool Advance(float deltaTime)
        {
            if (!IsActive) return false;

            _elapsedSeconds += Mathf.Max(0f, deltaTime);
            float duration = Mathf.Max(DurationSeconds, 0f);
            Progress = duration <= 0f ? 1f : Mathf.Clamp01(_elapsedSeconds / duration);
            EasedProgress = Ease(Progress);

            if (Progress < 1f) return false;
            IsActive = false;
            return true;
        }

        /// <summary>The camera offset from the render origin on this step.</summary>
        public Vector3 OffsetUnitsAt
        {
            get
            {
                if (_startDistance <= 1e-6f || _endDistance <= 1e-6f)
                    return Vector3.Lerp(StartOffsetUnits, EndOffsetUnits, EasedProgress);

                Vector3 direction =
                    Quaternion.Slerp(Quaternion.identity, _directionTurn, EasedProgress) *
                    _startDirection;
                float distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(_startDistance),
                    Mathf.Log(_endDistance), EasedProgress));
                return direction * distance;
            }
        }

        /// <summary>The camera rotation on this step: a direct slerp.</summary>
        public Quaternion RotationAt =>
            Quaternion.Slerp(StartRotation, EndRotation, EasedProgress);

        /// <summary>Smoothstep: zero velocity at both ends, no overshoot.</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public void Cancel()
        {
            IsActive = false;
        }
    }
}
