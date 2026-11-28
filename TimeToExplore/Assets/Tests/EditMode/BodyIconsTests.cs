using NUnit.Framework;
using TimeToExplore.Core;
using TimeToExplore.UI;
using UnityEngine;

namespace TimeToExplore.Tests.EditMode
{
    /// <summary>
    /// The planet icon rule and its geometry: which bodies wear a medallion,
    /// where it sits above the drawn disc, and that every catalogued planet
    /// actually has the sprites the HUD loads.
    /// </summary>
    [Category("presentation")]
    public class BodyIconsTests
    {
        private SolarSystemModel _model;

        private static readonly string[] PlanetIds =
        {
            "mercury", "venus", "earth", "mars", "jupiter", "saturn", "uranus", "neptune"
        };

        [SetUp]
        public void SetUp()
        {
            _model = CatalogueFixture.LoadModel();
        }

        [Test]
        public void TheSunAndEveryPlanetCarryAnIcon()
        {
            Assert.That(BodyIcons.HasIcon(_model.Get("sun")), Is.True, "sun");
            foreach (string id in PlanetIds)
                Assert.That(BodyIcons.HasIcon(_model.Get(id)), Is.True, id);
        }

        [Test]
        public void MoonsAsteroidsAndStationsKeepATextLabelOnly()
        {
            Assert.That(BodyIcons.HasIcon(_model.Get("moon")), Is.False, "moon");
            Assert.That(BodyIcons.HasIcon(_model.Get("phobos")), Is.False, "phobos");
            Assert.That(BodyIcons.HasIcon(_model.Get("ast_1")), Is.False, "ast_1 (Ceres)");
            Assert.That(BodyIcons.HasIcon(_model.Get("gateway")), Is.False, "gateway");
            Assert.That(BodyIcons.HasIcon(null), Is.False);
        }

        [Test]
        public void TheDiscKeyFollowsTheCatalogueId()
        {
            Assert.That(BodyIcons.DiscResource(_model.Get("mars")),
                Is.EqualTo("Icons/planet_mars"));
            Assert.That(BodyIcons.DiscResource(null), Is.Null);
        }

        [Test]
        public void AFarBodyCarriesItsMedallionAtItsCentre()
        {
            // A marker is a few pixels wide, so the planet sits inside the ring
            // rather than at its edge.
            Vector2 body = new Vector2(400f, 300f);

            foreach (float radius in new[] { 0f, 2.25f, 10f })
            {
                Vector2 centre = BodyIcons.Center(body, radius, 1f);
                Assert.That(centre.x, Is.EqualTo(body.x).Within(1e-3f), "x");
                Assert.That(centre.y, Is.EqualTo(body.y).Within(1e-3f),
                    $"a {radius} px disc should be centred in the medallion");
            }
        }

        [Test]
        public void ACloseBodyLiftsTheIconClearOfItsLimb()
        {
            Vector2 body = new Vector2(400f, 300f);
            const float radius = 80f;

            Vector2 centre = BodyIcons.Center(body, radius, 1f);

            Assert.That(centre.x, Is.EqualTo(body.x).Within(1e-3f));
            Assert.That(centre.y - body.y,
                Is.EqualTo(radius + BodyIcons.GapPixels + BodyIcons.SizePixels * 0.5f)
                    .Within(1e-3f),
                "a close planet's medallion must clear its limb");
        }

        [Test]
        public void TheLiftFromCentreToLimbIsContinuous()
        {
            Vector2 body = new Vector2(400f, 300f);
            float previous = -1f;

            for (float radius = 0f; radius <= 60f; radius += 2f)
            {
                float lift = BodyIcons.Center(body, radius, 1f).y - body.y;
                Assert.That(lift, Is.GreaterThanOrEqualTo(previous),
                    $"the lift went backwards at a {radius} px disc");
                Assert.That(lift, Is.LessThanOrEqualTo(
                        radius + BodyIcons.GapPixels + BodyIcons.SizePixels * 0.5f + 1e-3f),
                    $"the lift overshot at a {radius} px disc");
                previous = lift;
            }

            Assert.That(previous, Is.GreaterThan(0f), "the lift never engaged");
        }

        [Test]
        public void TheSelectedIconIsLarger()
        {
            Vector2 body = new Vector2(400f, 300f);
            Assert.That(BodyIcons.SelectedScale, Is.GreaterThan(1f));

            Vector2 plain = BodyIcons.Center(body, 80f, 1f);
            Vector2 selected = BodyIcons.Center(body, 80f, BodyIcons.SelectedScale);
            Assert.That(selected.y, Is.GreaterThan(plain.y));
        }

        [Test]
        public void EveryIconBodyHasASpriteAtTheSharedRingSize()
        {
            Sprite ring = Resources.Load<Sprite>(BodyIcons.RingResource);
            Assert.That(ring, Is.Not.Null,
                $"no sprite at Resources/{BodyIcons.RingResource}; run tools/generate_planet_icons.py");
            Assert.That(ring.texture.width, Is.EqualTo(ring.texture.height));
            Assert.That(ring.texture.width, Is.EqualTo(256));

            foreach (BodyRuntime body in _model.Ordered)
            {
                if (!BodyIcons.HasIcon(body)) continue;

                string key = BodyIcons.DiscResource(body);
                Sprite disc = Resources.Load<Sprite>(key);
                Assert.That(disc, Is.Not.Null,
                    $"no sprite at Resources/{key}; run tools/generate_planet_icons.py");
                Assert.That(disc.texture.width, Is.EqualTo(ring.texture.width), key);
                Assert.That(disc.texture.height, Is.EqualTo(ring.texture.height), key);
            }
        }
    }
}
