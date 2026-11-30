using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spatial;

namespace SpatialTests;

/// <summary>
/// Chaque algorithme doit donner exactement les mêmes résultats que la force brute,
/// sur toutes les sortes de scènes, y compris après que les objets ont bougé.
/// Un benchmark sur un algorithme faux ne vaut rien : ces tests passent avant tout.
/// </summary>
[TestFixture]
public class CorrectnessTests
{
    // ---------------------------------------------------------------
    // Cas de test : chaque algorithme (sauf la référence) x chaque type de scène
    // ---------------------------------------------------------------

    static IEnumerable<string> Candidates() => IndexCatalog.Names.Where(n => n != "BruteForce");

    static IEnumerable<TestCaseData> AllScenes()
    {
        foreach (string name in Candidates())
            foreach (Distribution d in Enum.GetValues(typeof(Distribution)))
                foreach (SizeMode s in Enum.GetValues(typeof(SizeMode)))
                    yield return new TestCaseData(name, d, s).SetName($"{name}_{d}_{s}");
    }

    static IEnumerable<TestCaseData> AllAlgorithms() =>
        Candidates().Select(n => new TestCaseData(n).SetName("{m}_" + n));

    static Scene MakeScene(Distribution d, SizeMode s, int count = 1500, ulong seed = 1) =>
        SceneGenerator.Generate(new SceneConfig { Count = count, Distribution = d, Sizes = s, Seed = seed });

    static (ISpatialIndex reference, ISpatialIndex candidate) BuildBoth(string name, Scene scene)
    {
        var reference = new BruteForce();
        var candidate = IndexCatalog.Create(name);
        reference.Build(scene.Entities, scene.Count);
        candidate.Build(scene.Entities, scene.Count);
        return (reference, candidate);
    }

    // ---------------------------------------------------------------
    // Tests principaux
    // ---------------------------------------------------------------

    [TestCaseSource(nameof(AllScenes))]
    public void SameResultsAsBruteForce(string name, Distribution d, SizeMode s)
    {
        Scene scene = MakeScene(d, s);
        var (reference, candidate) = BuildBoth(name, scene);
        AssertSameResults(scene, reference, candidate, seed: 123, queryCount: 200);
    }

    [TestCaseSource(nameof(AllScenes))]
    public void StillCorrectAfterMovement(string name, Distribution d, SizeMode s)
    {
        Scene scene = MakeScene(d, s, count: 800);
        var (reference, candidate) = BuildBoth(name, scene);

        for (int step = 1; step <= 30; step++)
        {
            Mover.Step(scene, 0.5f);
            reference.Update(scene.Entities, scene.Count);
            candidate.Update(scene.Entities, scene.Count);
            if (step % 10 == 0)
                AssertSameResults(scene, reference, candidate, seed: (ulong)step, queryCount: 40);
        }
    }

    // ---------------------------------------------------------------
    // Cas limites
    // ---------------------------------------------------------------

    [TestCaseSource(nameof(AllAlgorithms))]
    public void EmptyScene(string name)
    {
        var index = IndexCatalog.Create(name);
        index.Build(new Entity[0], 0);

        var results = new List<int> { 99 };
        var pairs = new List<Pair> { new Pair(1, 2) };

        index.QueryRect(new Aabb(new Vec2(0, 0), new Vec2(10, 10)), results);
        Assert.That(results, Is.Empty);
        index.QueryCircle(new Vec2(0, 0), 5, results);
        Assert.That(results, Is.Empty);
        index.KNearest(new Vec2(0, 0), 3, results);
        Assert.That(results, Is.Empty);
        index.FindAllPairs(pairs);
        Assert.That(pairs, Is.Empty);
    }

    [TestCaseSource(nameof(AllAlgorithms))]
    public void KLargerThanCount_ReturnsEverything(string name)
    {
        Scene scene = MakeScene(Distribution.Uniform, SizeMode.Homogeneous, count: 20);
        var (reference, candidate) = BuildBoth(name, scene);
        var expected = new List<int>();
        var actual = new List<int>();

        reference.KNearest(new Vec2(5, 5), 100, expected);
        candidate.KNearest(new Vec2(5, 5), 100, actual);

        Assert.That(actual.Count, Is.EqualTo(20));
        Assert.That(actual, Is.EqualTo(expected));
    }

    [TestCaseSource(nameof(AllAlgorithms))]
    public void AllObjectsAtTheSamePoint(string name)
    {
        // Pire cas : tout le monde au même endroit, tout le monde se touche
        var scene = new Scene { Count = 300, Entities = new Entity[300], Bounds = new Aabb(new Vec2(0, 0), new Vec2(100, 100)) };
        for (int i = 0; i < scene.Count; i++)
            scene.Entities[i] = new Entity { Id = i, Pos = new Vec2(50, 50), Radius = 1f };

        var (reference, candidate) = BuildBoth(name, scene);
        AssertSameResults(scene, reference, candidate, seed: 5, queryCount: 20);

        var pairs = new List<Pair>();
        candidate.FindAllPairs(pairs);
        Assert.That(pairs.Count, Is.EqualTo(300 * 299 / 2));
    }

    [TestCaseSource(nameof(AllAlgorithms))]
    public void OneHugeObject(string name)
    {
        // Un objet qui couvre tout le monde + des petits
        Scene scene = MakeScene(Distribution.Uniform, SizeMode.Homogeneous, count: 500);
        scene.Entities[0].Radius = scene.Bounds.Width;

        var (reference, candidate) = BuildBoth(name, scene);
        AssertSameResults(scene, reference, candidate, seed: 9, queryCount: 50);
    }

    [Test]
    public void UniformGrid_IsCorrectForAnyCellSize([Values(0.3f, 2f, 15f, 5000f)] float cellSize)
    {
        Scene scene = MakeScene(Distribution.Clustered, SizeMode.Variable, count: 1000);
        var reference = new BruteForce();
        var grid = new UniformGrid(cellSize);
        reference.Build(scene.Entities, scene.Count);
        grid.Build(scene.Entities, scene.Count);
        AssertSameResults(scene, reference, grid, seed: 77, queryCount: 100);
    }

    [TestCase(1, 16)]   // découpe dès 2 objets : arbre très profond
    [TestCase(4, 3)]    // profondeur limitée : beaucoup d'objets par feuille
    [TestCase(32, 16)]  // grosses feuilles
    [TestCase(8, 0)]    // un seul nœud : se comporte comme la force brute
    public void Quadtree_IsCorrectForAnySettings(int capacity, int maxDepth)
    {
        Scene scene = MakeScene(Distribution.Clustered, SizeMode.Variable, count: 1000);
        var reference = new BruteForce();
        var tree = new Quadtree(capacity, maxDepth);
        reference.Build(scene.Entities, scene.Count);
        tree.Build(scene.Entities, scene.Count);
        AssertSameResults(scene, reference, tree, seed: 78, queryCount: 100);
    }

    // ---------------------------------------------------------------
    // La référence elle-même, et les outils
    // ---------------------------------------------------------------

    [Test]
    public void BruteForce_MatchesNaiveLinqComputation()
    {
        Scene scene = MakeScene(Distribution.Clustered, SizeMode.Variable, count: 400);
        var brute = new BruteForce();
        brute.Build(scene.Entities, scene.Count);
        var point = new Vec2(30, 40);

        var knn = new List<int>();
        brute.KNearest(point, 15, knn);
        var expectedKnn = scene.Entities
            .OrderBy(e => Vec2.DistanceSquared(point, e.Pos)).ThenBy(e => e.Id)
            .Take(15).Select(e => e.Id).ToList();
        Assert.That(knn, Is.EqualTo(expectedKnn));

        var pairs = new List<Pair>();
        brute.FindAllPairs(pairs);
        var expectedPairs =
            (from a in scene.Entities
             from b in scene.Entities
             where a.Id < b.Id
             let r = a.Radius + b.Radius
             where Vec2.DistanceSquared(a.Pos, b.Pos) <= r * r
             select new Pair(a.Id, b.Id)).ToList();
        Assert.That(pairs.OrderBy(p => p), Is.EqualTo(expectedPairs.OrderBy(p => p)));
    }

    [Test]
    public void SameSeed_GivesSameScene()
    {
        var config = new SceneConfig { Count = 200, Distribution = Distribution.Uniform, Seed = 2024 };
        Scene a = SceneGenerator.Generate(config);
        Scene b = SceneGenerator.Generate(config);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.That(b.Entities[i].Pos.X, Is.EqualTo(a.Entities[i].Pos.X));
            Assert.That(b.Entities[i].Pos.Y, Is.EqualTo(a.Entities[i].Pos.Y));
            Assert.That(b.Entities[i].Radius, Is.EqualTo(a.Entities[i].Radius));
        }
    }

    [Test]
    public void Pair_IsAlwaysOrdered()
    {
        Assert.That(new Pair(7, 3), Is.EqualTo(new Pair(3, 7)));
        Assert.That(new Pair(7, 3).A, Is.EqualTo(3));
    }

    // ---------------------------------------------------------------
    // Comparaison complète de deux structures sur une scène
    // ---------------------------------------------------------------

    static void AssertSameResults(Scene scene, ISpatialIndex reference, ISpatialIndex candidate, ulong seed, int queryCount)
    {
        var rng = new Rng(seed);
        float w = scene.Bounds.Width;
        var expected = new List<int>();
        var actual = new List<int>();

        for (int q = 0; q < queryCount; q++)
        {
            // Des requêtes partout, y compris un peu en dehors du monde
            var c = new Vec2(rng.Range(-0.1f * w, 1.1f * w), rng.Range(-0.1f * w, 1.1f * w));

            float half = rng.Range(0f, 0.15f * w);
            var rect = new Aabb(new Vec2(c.X - half, c.Y - half * 0.5f), new Vec2(c.X + half, c.Y + half * 0.5f));
            reference.QueryRect(rect, expected);
            candidate.QueryRect(rect, actual);
            AssertSameSet(expected, actual, $"QueryRect n°{q} {rect}");

            float radius = rng.Range(0f, 0.1f * w);
            reference.QueryCircle(c, radius, expected);
            candidate.QueryCircle(c, radius, actual);
            AssertSameSet(expected, actual, $"QueryCircle n°{q} centre {c} rayon {radius}");

            int k = rng.Range(1, 31);
            reference.KNearest(c, k, expected);
            candidate.KNearest(c, k, actual);
            Assert.That(actual, Is.EqualTo(expected), $"KNearest n°{q} k={k} point {c} (l'ordre compte)");
        }

        var expectedPairs = new List<Pair>();
        var actualPairs = new List<Pair>();
        reference.FindAllPairs(expectedPairs);
        candidate.FindAllPairs(actualPairs);
        Assert.That(actualPairs.Distinct().Count(), Is.EqualTo(actualPairs.Count), "FindAllPairs : paires en double");
        Assert.That(actualPairs.OrderBy(p => p).ToList(), Is.EqualTo(expectedPairs.OrderBy(p => p).ToList()), "FindAllPairs");
    }

    static void AssertSameSet(List<int> expected, List<int> actual, string context)
    {
        Assert.That(actual.Distinct().Count(), Is.EqualTo(actual.Count), context + " : résultats en double");
        Assert.That(actual.OrderBy(x => x).ToList(), Is.EqualTo(expected.OrderBy(x => x).ToList()), context);
    }
}
