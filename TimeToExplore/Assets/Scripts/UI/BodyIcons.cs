using UnityEngine;
using TimeToExplore.Core;

namespace TimeToExplore.UI
{
    /// <summary>
    /// Which bodies wear a planet icon on the HUD, and where the icon sits.
    ///
    /// A planet or the Sun gets a gold medallion above its marker at every
    /// distance. Moons, asteroids, and stations keep a text label only: the
    /// catalogue's small bodies are numerous and their names are the useful
    /// thing, while a planet's medallion is what makes it findable in a wide
    /// field. The icon is a fixed on-screen size, so it never grows with the
    /// body and never crowds a close pass.
    ///
    /// Pure C#, so the rule and the geometry are tested without a HUD or a
    /// camera. See [Planet icons](/technical/planet-icons.md).
    /// </summary>
    public static class BodyIcons
    {
        /// <summary>On-screen size of the medallion, in reference pixels.</summary>
        public const float SizePixels = 36f;

        /// <summary>The clear space between the body's drawn disc and the icon.</summary>
        public const float GapPixels = 8f;

        /// <summary>The selected body's icon grows by this factor.</summary>
        public const float SelectedScale = 1.15f;

        /// <summary>The shared gold ring sprite.</summary>
        public const string RingResource = "Icons/planet_ring";

        /// <summary>Prefix of the per-body disc sprite, followed by the body id.</summary>
        public const string DiscResourcePrefix = "Icons/planet_";

        /// <summary>
        /// True for a body that carries an icon: the star and the planets.
        /// </summary>
        public static bool HasIcon(BodyRuntime body)
        {
            if (body == null) return false;
            return body.Kind == "star" || body.Kind == "planet";
        }

        /// <summary>The disc sprite's resource key for a body.</summary>
        public static string DiscResource(BodyRuntime body) =>
            body == null ? null : DiscResourcePrefix + body.Id;

        /// <summary>
        /// The icon's centre in screen pixels. At a distance the medallion is
        /// centred on the body, so the planet sits inside the ring the way the
        /// reference drawing showed. Once the drawn disc grows past the
        /// medallion it slides up to clear the limb, because a badge parked on
        /// a close planet hides the thing it marks.
        /// </summary>
        public static Vector2 Center(Vector2 bodyScreen, float bodyRadiusPixels, float scale)
        {
            float half = SizePixels * scale * 0.5f;
            float clearOfLimb = bodyRadiusPixels + GapPixels + half;
            float lift = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(half * 0.8f, half * 1.6f, bodyRadiusPixels));
            return new Vector2(bodyScreen.x, bodyScreen.y + clearOfLimb * lift);
        }
    }
}
