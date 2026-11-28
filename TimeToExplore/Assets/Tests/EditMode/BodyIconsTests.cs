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
        public void TheIconSitsClearOfTheDrawnDisc()
        {
            Vector2 body = new Vector2(400f, 300f);
            const float radius = 40f;

            Vector2 centre = BodyIcons.Center(body, radius, 1f);

            Assert.That(centre.x, Is.EqualTo(body.x).Within(1e-3f));
            Assert.That(centre.y - body.y,
                Is.EqualTo(radius + BodyIcons.GapPixels + BodyIcons.SizePixels * 0.5f)
                    .Within(1e-3f));
            Assert.That(centre.y - body.y,
                Is.GreaterThan(radius + BodyIcons.SizePixels * 0.5f),
                "the icon must not overlap the disc");
        }

        [Test]
        public void TheSelectedIconIsLarger()
        {
            Vector2 body = new Vector2(400f, 300f);
            Assert.That(BodyIcons.SelectedScale, Is.GreaterThan(1f));

            Vector2 plain = BodyIcons.Center(body, 0f, 1f);
            Vector2 selected = BodyIcons.Center(body, 0f, BodyIcons.SelectedScale);
            Assert.That(selected.y, Is.GreaterThan(plain.y));
        }

        [Test]
        public void APlanetNearAnEdgeKeepsItsWholeIconOnScreen()
        {
            Vector2 clamped = BodyIcons.Clamp(new Vector2(-20f, 1300f), 1f, 1920f, 1080f, 4f);
            float half = BodyIcons.SizePixels * 0.5f + 4f;

            Assert.That(clamped.x, Is.EqualTo(half).Within(1e-3f));
            Assert.That(clamped.y, Is.EqualTo(1080f - half).Within(1e-3f));
        }

        [Test]
        public void ASmallViewportDoesNotInvertTheClamp()
        {
            Vector2 clamped = BodyIcons.Clamp(new Vector2(10f, 10f), 1f, 20f, 20f, 4f);
            float half = BodyIcons.SizePixels * 0.5f + 4f;

            Assert.That(clamped.x, Is.EqualTo(half).Within(1e-3f));
            Assert.That(clamped.y, Is.EqualTo(half).Within(1e-3f));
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
