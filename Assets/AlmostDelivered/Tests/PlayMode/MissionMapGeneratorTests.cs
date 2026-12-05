using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AlmostDelivered.MapGeneration;
using AlmostDelivered.Gameplay.Payload;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class MissionMapGeneratorTests
    {
        private readonly List<Object> created = new List<Object>();
        private MissionMapTheme theme;
        private MissionMapGenerator generator;

        [SetUp]
        public void SetUp()
        {
            var terrain = Primitive("Test Terrain", PrimitiveType.Quad, false);
            var hill = Primitive("Test Hill", PrimitiveType.Sphere, true);
            var blocker = Primitive("Test Blocker", PrimitiveType.Cube, true);
            var foliage = Primitive("Test Foliage", PrimitiveType.Quad, false);
            theme = ScriptableObject.CreateInstance<MissionMapTheme>();
            created.Add(theme);
            theme.Configure(
                new[] { new MissionMapPiece(terrain, new Vector2(1.5f, 1.5f)) },
                new[] { new MissionMapPiece(hill, new Vector2(3f, 3f)) },
                new[] { new MissionMapPiece(blocker, new Vector2(2f, 2f)) },
                new[] { new MissionMapPiece(foliage, new Vector2(1f, 1f)) });

            var root = new GameObject("Map Generator Test");
            created.Add(root);
            generator = root.AddComponent<MissionMapGenerator>();
            generator.Configure(theme, new Vector2(12f, 10f), 8, 4, 6, 10, ProtectedZones(), false, 600);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var item in created.Where(item => item != null))
            {
                Object.Destroy(item);
            }

            created.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ExplicitSeedReproducesLayout()
        {
            generator.Generate(1117);
            var first = Snapshot(generator.GeneratedRoot);
            generator.Generate(1117);
            yield return null;
            var second = Snapshot(generator.GeneratedRoot);

            Assert.That(generator.LastSeed, Is.EqualTo(1117));
            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void OuterBoundaryExtendsGroundAndBlocksThePlayableEdge()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            created.Add(floor);
            floor.name = "Mission Floor";
            var playable = new Rect(-12f, -10f, 24f, 20f);
            generator.ConfigureOuterBoundary(playable, floor.GetComponent<Renderer>());
            generator.Generate(11);

            Assert.That(generator.VisualBoundary.width, Is.EqualTo(104f));
            Assert.That(floor.transform.localScale.x, Is.EqualTo(104f));
            Assert.That(floor.transform.localScale.z, Is.EqualTo(100f));
            var west = generator.GeneratedRoot.Find("West impassable ridge");
            Assert.That(west, Is.Not.Null);
            Assert.That(west.GetComponent<Collider>().enabled, Is.True);
            Assert.That(west.position.x, Is.LessThan(playable.xMin));
        }

        [UnityTest]
        public IEnumerator ExtractionSiteAlternatesBetweenFortAndGraveyardAndKeepsCoverClear()
        {
            var bounds = Rect.MinMaxRect(-80f, -80f, 80f, 80f);
            generator.Configure(theme, new Vector2(80f, 80f), 0, 0, 24, 0,
                System.Array.Empty<MissionMapProtectedZone>(), false);
            foreach (var seed in new[] { 42, 43 })
            {
                var route = PayloadRoutePlanner.Generate(seed, bounds, 5, 3f);
                generator.ConfigureExtractionSite(seed, bounds, route);
                generator.Generate(seed, route.CorridorExclusions);
                yield return null;
                Assert.That(generator.ExtractionSite, Is.Not.Null);
                Assert.That(generator.ExtractionSite.Find("Weathered Extraction Ground")
                    .GetComponent<Renderer>().bounds.size.x, Is.GreaterThan(10f));
                Assert.That(generator.ExtractionTheme,
                    Is.EqualTo(seed % 2 == 0 ? ExtractionSiteTheme.RuinedFort : ExtractionSiteTheme.Graveyard));
                Assert.That(generator.ExtractionSite.GetComponentsInChildren<BoxCollider>().Length,
                    Is.GreaterThan(4));
                var center = new Vector2(generator.ExtractionPosition.x, generator.ExtractionPosition.z);
                foreach (var piece in generator.GeneratedRoot.GetComponentsInChildren<MissionMapPieceInstance>())
                    if (piece.Category == MissionMapPieceCategory.BlockingObstacle)
                        Assert.That(Overlaps(piece.Position, piece.Footprint, center,
                            Vector2.one * MissionMapGenerator.ExtractionExclusionSize),
                            Is.False, piece.name);
            }
        }

        [UnityTest]
        public IEnumerator DifferentSeedsVaryLayout()
        {
            generator.Generate(31);
            var first = Snapshot(generator.GeneratedRoot);
            generator.Generate(47);
            yield return null;
            var second = Snapshot(generator.GeneratedRoot);

            Assert.That(second, Is.Not.EqualTo(first));
        }

        [UnityTest]
        public IEnumerator RegenerationReplacesOldGeneratedRoot()
        {
            generator.Generate(5);
            var firstRoot = generator.GeneratedRoot;

            generator.Generate(6);
            yield return null;

            Assert.That(firstRoot == null, Is.True);
            Assert.That(generator.GeneratedRoot, Is.Not.Null);
            Assert.That(generator.transform.Cast<Transform>().Count(child => child.name == MissionMapGenerator.GeneratedRootName), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator GeneratedPiecesAvoidProtectedRegions()
        {
            var protectedZones = ProtectedZones();
            generator.Generate(90210);
            yield return null;

            var pieces = generator.GeneratedRoot.GetComponentsInChildren<MissionMapPieceInstance>();
            Assert.That(pieces.Length, Is.GreaterThan(6));
            foreach (var piece in pieces)
            {
                foreach (var zone in protectedZones)
                {
                    Assert.That(Overlaps(piece.Position, piece.Footprint, zone.Center, zone.Size), Is.False, piece.name);
                }
            }
        }

        [UnityTest]
        public IEnumerator ExtraRouteExclusionsBlockObstaclesButNotTerrainDetails()
        {
            var routeZone = new MapExclusionZone(Vector2.zero, new Vector2(24f, 20f));

            generator.Generate(444, new[] { routeZone });
            yield return null;

            var pieces = generator.GeneratedRoot.GetComponentsInChildren<MissionMapPieceInstance>();
            var terrain = pieces.Where(piece => piece.Category == MissionMapPieceCategory.TerrainDetail).ToArray();
            var blockers = pieces.Where(piece => piece.Category == MissionMapPieceCategory.BlockingObstacle).ToArray();
            Assert.That(terrain, Is.Not.Empty);
            Assert.That(blockers, Is.Empty);
        }

        [UnityTest]
        public IEnumerator ExtraExclusionsRemainDeterministicForSameSeed()
        {
            var routeZones = new[]
            {
                new MapExclusionZone(new Vector2(3f, 0f), new Vector2(4f, 12f))
            };

            generator.Generate(9191, routeZones);
            var first = Snapshot(generator.GeneratedRoot);
            generator.Generate(9191, routeZones);
            yield return null;
            var second = Snapshot(generator.GeneratedRoot);

            Assert.That(second, Is.EqualTo(first));
        }

        [UnityTest]
        public IEnumerator ExistingGenerateOverloadStillCreatesBothCategories()
        {
            generator.Generate(8181);
            yield return null;

            var pieces = generator.GeneratedRoot.GetComponentsInChildren<MissionMapPieceInstance>();
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.TerrainDetail), Is.True);
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.BlockingObstacle), Is.True);
        }

        [UnityTest]
        public IEnumerator ExtendedCategoriesAreGeneratedDeterministically()
        {
            generator.Generate(1117);
            var first = Snapshot(generator.GeneratedRoot);
            var firstCategories = generator.GeneratedRoot.GetComponentsInChildren<MissionMapPieceInstance>()
                .Select(piece => piece.Category)
                .Distinct()
                .ToArray();

            generator.Generate(1117);
            yield return null;
            var second = Snapshot(generator.GeneratedRoot);

            Assert.That(firstCategories, Does.Contain(MissionMapPieceCategory.TerrainDetail));
            Assert.That(firstCategories, Does.Contain(MissionMapPieceCategory.TraversableTerrain));
            Assert.That(firstCategories, Does.Contain(MissionMapPieceCategory.BlockingObstacle));
            Assert.That(firstCategories, Does.Contain(MissionMapPieceCategory.Foliage));
            Assert.That(second, Is.EqualTo(first));
        }

        [UnityTest]
        public IEnumerator RouteExclusionsProtectAllPhysicalAndVisualEnvironment()
        {
            var wholeMap = new MapExclusionZone(Vector2.zero, new Vector2(24f, 20f));

            generator.Generate(444, new[] { wholeMap });
            yield return null;

            var pieces = generator.GeneratedRoot.GetComponentsInChildren<MissionMapPieceInstance>();
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.TerrainDetail), Is.True);
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.TraversableTerrain), Is.False);
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.BlockingObstacle), Is.False);
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.Foliage), Is.False);
        }

        [UnityTest]
        public IEnumerator BlockersAndFoliageAvoidGeneratedHills()
        {
            generator.Generate(7717);
            yield return null;

            var pieces = generator.GeneratedRoot.GetComponentsInChildren<MissionMapPieceInstance>();
            var hills = pieces.Where(piece => piece.Category == MissionMapPieceCategory.TraversableTerrain).ToArray();
            var laterPieces = pieces.Where(piece =>
                piece.Category == MissionMapPieceCategory.BlockingObstacle ||
                piece.Category == MissionMapPieceCategory.Foliage).ToArray();

            Assert.That(hills, Is.Not.Empty);
            Assert.That(laterPieces, Is.Not.Empty);
            foreach (var hill in hills)
            {
                foreach (var laterPiece in laterPieces)
                {
                    Assert.That(
                        Overlaps(hill.Position, hill.Footprint, laterPiece.Position, laterPiece.Footprint),
                        Is.False,
                        $"{laterPiece.name} overlaps {hill.name}");
                }
            }
        }

        [UnityTest]
        public IEnumerator EmptyExtendedCatalogsRemainSafe()
        {
            var sparseTheme = ScriptableObject.CreateInstance<MissionMapTheme>();
            created.Add(sparseTheme);
            sparseTheme.Configure(
                new[] { new MissionMapPiece(Primitive("Sparse Terrain", PrimitiveType.Quad, false), Vector2.one) },
                null,
                new[] { new MissionMapPiece(Primitive("Sparse Blocker", PrimitiveType.Cube, true), Vector2.one) },
                null);
            generator.Configure(sparseTheme, new Vector2(8f, 8f), 3, 5, 3, 5, System.Array.Empty<MissionMapProtectedZone>(), false, 200);

            generator.Generate(8080);
            yield return null;

            var pieces = generator.GeneratedRoot.GetComponentsInChildren<MissionMapPieceInstance>();
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.TerrainDetail), Is.True);
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.BlockingObstacle), Is.True);
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.TraversableTerrain), Is.False);
            Assert.That(pieces.Any(piece => piece.Category == MissionMapPieceCategory.Foliage), Is.False);
        }

        private GameObject Primitive(string name, PrimitiveType type, bool keepCollider)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.SetActive(false);
            if (!keepCollider)
            {
                Object.DestroyImmediate(primitive.GetComponent<Collider>());
            }

            created.Add(primitive);
            return primitive;
        }

        private static MissionMapProtectedZone[] ProtectedZones()
        {
            return new[]
            {
                new MissionMapProtectedZone(Vector2.zero, new Vector2(5f, 5f)),
                new MissionMapProtectedZone(new Vector2(-7f, 6f), new Vector2(3f, 3f))
            };
        }

        private static string Snapshot(Transform root)
        {
            return string.Join("|", root.GetComponentsInChildren<MissionMapPieceInstance>()
                .Select(piece => $"{piece.Category}:{piece.PieceIndex}:{piece.Position.x:F4},{piece.Position.y:F4}:{piece.QuarterTurns}"));
        }

        private static bool Overlaps(Vector2 firstCenter, Vector2 firstSize, Vector2 secondCenter, Vector2 secondSize)
        {
            return Mathf.Abs(firstCenter.x - secondCenter.x) < (firstSize.x + secondSize.x) * .5f &&
                   Mathf.Abs(firstCenter.y - secondCenter.y) < (firstSize.y + secondSize.y) * .5f;
        }
    }
}
