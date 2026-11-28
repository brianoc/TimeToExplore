using UnityEngine;
using TimeToExplore.Core;

namespace TimeToExplore.Rendering
{
    /// <summary>
    /// A single renderable body. The transform holds the ship-relative render
    /// position; the child visual is scaled to the body's true radius unless
    /// the minimum-apparent-size aid kicks in.
    /// </summary>
    public class BodyView : MonoBehaviour
    {
        public BodyRuntime Body { get; private set; }
        public Renderer Renderer { get; private set; }

        /// <summary>The additive rim-glow shell, or null for an airless body.
        /// It is a child of the visual, scaled by the real atmosphere height,
        /// and is hidden below the atmosphere gate and when the camera is
        /// inside it.</summary>
        public Renderer AtmosphereRenderer { get; private set; }

        /// <summary>Radius of the drawn marker in Unity units, including the
        /// minimum-apparent-size aid. Used for mouse picking.</summary>
        public float VisualRadiusUnits =>
            _visual != null ? Mathf.Abs(_visual.localScale.x) * 0.5f : 0f;

        /// <summary>
        /// A body nearer than this to the render origin is the focused body.
        /// One metre in render units; the focused body sits at exactly zero,
        /// and even a station the ship holds 500 m astern sits 500 times
        /// further out.
        /// </summary>
        private const float OriginSnapUnits = 1e-6f;

        /// <summary>
        /// A change of this much in a body's origin distance in one frame is an
        /// origin cut, not travel: the marker aid snaps rather than easing the
        /// old frame's world size into the new one. Normal flight — even a
        /// high warp step — changes a body's distance by far less.
        /// </summary>
        private const float CutRatio = 64f;

        private float _lastDistanceUnits = -1f;

        private Transform _visual;
        private Material _material;
        private float _scaleFactor = 1f;
        private float _unitsPerMeter;
        private Texture2D _albedoTexture;
        private bool _albedoRequested;
        private bool _albedoApplied;
        private Material _atmosphereMaterial;
        private float _atmosphereShellScale = 1f;

        public void Initialise(BodyRuntime body, float unitsPerMeter, Transform parent)
        {
            Body = body;
            _unitsPerMeter = unitsPerMeter;
            name = body.Name;
            transform.SetParent(parent, false);

            PrimitiveType primitive = body.Data.IsStation ? PrimitiveType.Cube : PrimitiveType.Sphere;
            GameObject visualObject = GameObject.CreatePrimitive(primitive);
            visualObject.name = "Visual";
            _visual = visualObject.transform;
            _visual.SetParent(transform, false);

            Collider collider = visualObject.GetComponent<Collider>();
            if (collider != null)
            {
                // Views can also be built from an editor tool, so mirror Unity's
                // play/edit rule rather than logging an error in edit mode.
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }

            Renderer = visualObject.GetComponent<Renderer>();
            Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Renderer.receiveShadows = false;

            Shader shader = Shader.Find(RenderingShaders.ForBody(body.Data.IsStar));
            if (shader == null) shader = Shader.Find(RenderingShaders.Unlit);
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            _material = new Material(shader) { name = body.Name + " Material" };

            Color colour = ShaderColourFrom(body.Data);
            if (_material.HasProperty("_Color")) _material.SetColor("_Color", colour);
            Renderer.sharedMaterial = _material;

            BuildAtmosphereShell();
        }

        /// <summary>
        /// Build the tier-1 atmosphere: a second sphere at the real atmosphere
        /// height, drawn additively as a limb glow. It rides as a child of the
        /// visual, so it inherits the body's scale and spin and only its local
        /// scale is the height ratio. Started disabled; <see cref="Refresh"/>
        /// shows it once the body is close enough and the camera is outside it.
        /// </summary>
        private void BuildAtmosphereShell()
        {
            if (!Body.Data.HasAtmosphere) return;

            Shader shader = Shader.Find(RenderingShaders.Atmosphere);
            if (shader == null)
            {
                Debug.LogWarning(
                    $"Atmosphere shader '{RenderingShaders.Atmosphere}' was not found, " +
                    $"so '{Body.Id}' gets no shell.", this);
                return;
            }

            _atmosphereShellScale = BodyAppearance.AtmosphereScale(
                Body.RadiusM, Body.Data.atmosphere.heightM);

            GameObject shellObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shellObject.name = "Atmosphere";
            Transform shell = shellObject.transform;
            shell.SetParent(_visual, false);
            shell.localScale = Vector3.one * _atmosphereShellScale;

            Collider collider = shellObject.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }

            _atmosphereMaterial = new Material(shader)
            {
                name = Body.Name + " Atmosphere Material",
            };

            // Do not convert the colour: Unity converts a material colour
            // property from sRGB to linear on submit. The catalogue has three
            // channels, so the shell is fully opaque in its own blend weight.
            AtmosphereData atmosphere = Body.Data.atmosphere;
            if (atmosphere.color != null && atmosphere.color.Length >= 3)
            {
                _atmosphereMaterial.SetColor("_Color", new Color(
                    atmosphere.color[0], atmosphere.color[1], atmosphere.color[2], 1f));
            }
            _atmosphereMaterial.SetFloat("_Intensity", atmosphere.intensity);

            AtmosphereRenderer = shellObject.GetComponent<Renderer>();
            AtmosphereRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            AtmosphereRenderer.receiveShadows = false;
            AtmosphereRenderer.sharedMaterial = _atmosphereMaterial;
            AtmosphereRenderer.enabled = false;
        }

        /// <summary>
        /// The body's colour as the catalogue authored it. Do not convert it:
        /// Unity converts a material colour property from sRGB to linear when
        /// the project uses linear colour space, so converting here would
        /// convert twice and leave the body dark and over-saturated. The
        /// catalogue stays the one sRGB source of truth.
        /// </summary>
        public static Color ShaderColourFrom(BodyData data)
        {
            if (data.color == null || data.color.Length < 3)
                return new Color(0.7f, 0.7f, 0.7f);
            return new Color(data.color[0], data.color[1], data.color[2]);
        }

        public void Refresh(Camera camera, Vector3d originM, double julianDate,
            bool trueScale, float minAngularSize)
        {
            Vector3 relative = ((Body.PositionM - originM) * _unitsPerMeter).ToUnity();
            transform.localPosition = relative;

            double displayRadius = Body.RadiusM * _unitsPerMeter;
            float distance = relative.magnitude;
            float cameraDistance = camera != null
                ? (relative - camera.transform.position).magnitude
                : distance;

            // The marker aid reads the body's distance from the render origin,
            // which is the ship in the ordinary frame. A focused body sits at
            // the origin, so it reads the camera distance instead: during the
            // focus dive the camera is still far away, and the aid must keep
            // the target a visible marker until its true disc is that size.
            // The detail gates read the camera distance too: in a focused
            // frame the body *is* the origin, so its origin distance is zero
            // while the camera sits four radii away, and the planet must still
            // sample its map and draw its atmosphere.
            float markerDistance = distance < OriginSnapUnits ? cameraDistance : distance;
            float markerAngularSize =
                (float)(displayRadius / Mathf.Max(markerDistance, 1e-6f));
            float viewAngularSize = (float)(displayRadius / Mathf.Max(cameraDistance, 1e-6f));

            // The detail gate reads the true angular radius, not the marker the
            // minimum-size aid may have inflated. Load the map on the first
            // frame the gate opens, and only touch the material when the state
            // changes, so a distant marker costs no material churn.
            bool wantsAlbedo = BodyAppearance.UsesAlbedo(viewAngularSize) &&
                               !string.IsNullOrEmpty(Body.Data.albedoTexture);
            if (wantsAlbedo && !_albedoRequested) LoadAlbedo();
            ApplyAlbedo(wantsAlbedo && _albedoTexture != null);

            // The atmosphere gate opens at a much larger disc than the marker
            // aid ever inflates. The shell is also hidden when the camera is
            // inside it: an additive rim seen from within would fill the view.
            if (AtmosphereRenderer != null)
            {
                bool showAtmosphere =
                    BodyAppearance.UsesAtmosphere(viewAngularSize) &&
                    cameraDistance > (float)(displayRadius * _atmosphereShellScale) * 1.001f;
                if (AtmosphereRenderer.enabled != showAtmosphere)
                    AtmosphereRenderer.enabled = showAtmosphere;
            }

            float targetFactor = TargetScaleFactor(markerAngularSize, minAngularSize, trueScale);

            // The aid belongs to the ship frame, where a distant body is a
            // marker. Two things break that frame: a body at the render origin
            // (the focused subject, which reads the camera distance instead)
            // and an origin cut that changes a body's distance by orders of
            // magnitude in one frame (focus in or out, a teleport, an extreme
            // warp step). Easing across either carries the old frame's world
            // size into the new one, so both snap to this frame's factor
            // instead.
            bool originCut = _lastDistanceUnits > 0f && distance > 0f &&
                             (distance > _lastDistanceUnits * CutRatio ||
                              distance * CutRatio < _lastDistanceUnits);
            _lastDistanceUnits = distance;

            if (distance < OriginSnapUnits || originCut)
                _scaleFactor = targetFactor;
            else
                _scaleFactor = Mathf.Lerp(_scaleFactor, targetFactor,
                    1f - Mathf.Exp(-8f * Time.deltaTime));

            float fullSize = (float)(displayRadius * 2.0 * _scaleFactor);
            _visual.localScale = Vector3.one * Mathf.Max(fullSize, 1e-7f);

            if (!Body.Data.IsStation)
            {
                float spin = (float)(Body.SpinAngleRadians(julianDate) * OrbitMath.Rad2Deg);
                float tilt = (float)Body.Data.axialTiltDeg;
                _visual.localRotation =
                    Quaternion.AngleAxis(tilt, Vector3.forward) *
                    Quaternion.AngleAxis(spin, Vector3.up);
            }
            else
            {
                float spin = (float)(Body.SpinAngleRadians(julianDate) * OrbitMath.Rad2Deg);
                _visual.localRotation = Quaternion.Euler(15f, spin, 0f);
            }
        }

        public float DistanceTo(Vector3d pointM) => (float)(Body.PositionM - pointM).Magnitude;

        /// <summary>
        /// Load the map named by the catalogue on the first close pass. Doing
        /// it in <c>Initialise</c> would pay for every 2K map at startup, for
        /// bodies the player may never approach. A missing map warns once and
        /// leaves the body a flat marker.
        /// </summary>
        private void LoadAlbedo()
        {
            _albedoRequested = true;

            string key = Body.Data.albedoTexture;
            _albedoTexture = Resources.Load<Texture2D>(key);
            if (_albedoTexture == null)
            {
                Debug.LogWarning(
                    $"Body '{Body.Id}' names albedo texture '{key}', but Resources holds none.",
                    this);
                return;
            }

            if (_material.HasProperty("_MainTex"))
                _material.SetTexture("_MainTex", _albedoTexture);
        }

        /// <summary>
        /// Toggle the shader's marker-versus-map switch, writing only when the
        /// state changes so a frame with no crossing does no work.
        /// </summary>
        private void ApplyAlbedo(bool active)
        {
            if (active == _albedoApplied) return;

            _albedoApplied = active;
            if (_material.HasProperty("_HasAlbedo"))
                _material.SetFloat("_HasAlbedo", active ? 1f : 0f);
        }

        /// <summary>
        /// How much the true radius must grow to reach the minimum apparent
        /// size. A zero minimum means the neighbourhood aid has faded out, so
        /// the body stays at its true radius. Pure so the aid and the
        /// true-scale override are testable in edit mode, where the smoothed
        /// scale does not move in one call.
        /// </summary>
        public static float TargetScaleFactor(float angularRadius, float minAngularSize,
            bool trueScale)
        {
            if (trueScale) return 1f;
            if (angularRadius >= minAngularSize) return 1f;
            return minAngularSize / Mathf.Max(angularRadius, 1e-9f);
        }
    }
}
