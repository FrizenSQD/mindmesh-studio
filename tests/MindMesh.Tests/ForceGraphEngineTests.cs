using MindMesh.Core.Models;
using MindMesh.Core.Physics;

namespace MindMesh.Tests;

internal static class ForceGraphEngineTests
{
    public static IEnumerable<TestCase> GetTests() =>
    [
        new("ForceGraphEngine", nameof(InitializeLayout_IsDeterministicAndPreservesExplicitPositions), InitializeLayout_IsDeterministicAndPreservesExplicitPositions),
        new("ForceGraphEngine", nameof(Step_CoulombRepulsionPushesCloseAndCoincidentNodesApart), Step_CoulombRepulsionPushesCloseAndCoincidentNodesApart),
        new("ForceGraphEngine", nameof(Step_HookeSpringAttractsDistantLinkedNodesCloser), Step_HookeSpringAttractsDistantLinkedNodesCloser),
        new("ForceGraphEngine", nameof(Step_PinnedAndDraggedNodesRemainStationary), Step_PinnedAndDraggedNodesRemainStationary),
        new("ForceGraphEngine", nameof(RunSteps_ConvergesToLowKineticEnergyWithinBounds), RunSteps_ConvergesToLowKineticEnergyWithinBounds),
        new("ForceGraphEngine", nameof(HitTestAndCameraTransform_MapsCoordinatesAndDetectsNodes), HitTestAndCameraTransform_MapsCoordinatesAndDetectsNodes)
    ];

    private static void InitializeLayout_IsDeterministicAndPreservesExplicitPositions()
    {
        var engine = new ForceGraphEngine();
        var setA = new List<NoteNode>
        {
            new() { Id = "a", Title = "A", X = 123.0, Y = -45.0, HasExplicitPosition = true },
            new() { Id = "b", Title = "B" },
            new() { Id = "c", Title = "C" }
        };
        var setB = new List<NoteNode>
        {
            new() { Id = "a", Title = "A", X = 123.0, Y = -45.0, HasExplicitPosition = true },
            new() { Id = "b", Title = "B" },
            new() { Id = "c", Title = "C" }
        };

        engine.InitializeLayout(setA, seed: 2026, baseRadius: 200.0, forceReset: false);
        engine.InitializeLayout(setB, seed: 2026, baseRadius: 200.0, forceReset: false);

        // Node A had explicit position, so it remains untouched.
        Assert.Close(123.0, setA[0].X);
        Assert.Close(-45.0, setA[0].Y);

        // Unpositioned nodes match deterministically across runs with the same seed.
        Assert.Close(setA[1].X, setB[1].X);
        Assert.Close(setA[1].Y, setB[1].Y);
        Assert.Close(setA[2].X, setB[2].X);
        Assert.Close(setA[2].Y, setB[2].Y);

        // forceReset overrides explicit position.
        engine.InitializeLayout(setA, seed: 2026, baseRadius: 200.0, forceReset: true);
        Assert.NotEqual(123.0, setA[0].X);
    }

    private static void Step_CoulombRepulsionPushesCloseAndCoincidentNodesApart()
    {
        var engine = new ForceGraphEngine();
        var a = new NoteNode { Id = "a", X = 0.0, Y = 0.0, HasExplicitPosition = true };
        var b = new NoteNode { Id = "b", X = 0.0, Y = 0.0, HasExplicitPosition = true };
        var notes = new List<NoteNode> { a, b };

        engine.RunSteps(notes, [], steps: 15, dt: 0.9);

        var dist = Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        Assert.True(double.IsFinite(a.X) && double.IsFinite(b.X), "Coordinates must remain finite.");
        Assert.True(dist > 40.0, $"Expected coincident nodes to repel apart, actual distance was {dist:F2}.");
    }

    private static void Step_HookeSpringAttractsDistantLinkedNodesCloser()
    {
        var config = new ForceGraphConfig
        {
            RepulsionStrength = 500.0,
            CenterGravity = 0.0,
            SpringStiffness = 0.08,
            IdealWikiEdgeLength = 120.0
        };
        var engine = new ForceGraphEngine(config);

        var a = new NoteNode { Id = "a", X = -350.0, Y = 0.0, HasExplicitPosition = true };
        var b = new NoteNode { Id = "b", X = 350.0, Y = 0.0, HasExplicitPosition = true };
        var notes = new List<NoteNode> { a, b };
        var edges = new List<GraphEdge> { new("a", "b", EdgeKind.WikiLink) };

        var initialDist = Math.Abs(b.X - a.X);
        engine.RunSteps(notes, edges, steps: 25, dt: 0.9);
        var afterDist = Math.Abs(b.X - a.X);

        Assert.True(afterDist < initialDist * 0.75, $"Expected spring attraction to reduce distance from {initialDist:F1}, got {afterDist:F1}.");
    }

    private static void Step_PinnedAndDraggedNodesRemainStationary()
    {
        var engine = new ForceGraphEngine();
        var pinned = new NoteNode { Id = "pinned", X = 42.0, Y = -18.0, Vx = 9.0, Vy = -5.0, Pinned = true, HasExplicitPosition = true };
        var dragged = new NoteNode { Id = "dragged", X = 60.0, Y = -10.0, Vx = 4.0, Vy = 3.0, HasExplicitPosition = true };
        var free = new NoteNode { Id = "free", X = 50.0, Y = -14.0, HasExplicitPosition = true };
        var notes = new List<NoteNode> { pinned, dragged, free };
        var edges = new List<GraphEdge> { new("pinned", "free", EdgeKind.WikiLink) };

        for (var i = 0; i < 10; i++)
        {
            engine.Step(notes, edges, dt: 1.0, draggedNodeId: "dragged");
        }

        Assert.Close(42.0, pinned.X);
        Assert.Close(-18.0, pinned.Y);
        Assert.Close(0.0, pinned.Vx);
        Assert.Close(0.0, pinned.Vy);

        Assert.Close(60.0, dragged.X);
        Assert.Close(-10.0, dragged.Y);
        Assert.Close(0.0, dragged.Vx);
        Assert.Close(0.0, dragged.Vy);

        var freeMoved = Math.Abs(free.X - 50.0) + Math.Abs(free.Y + 14.0);
        Assert.True(freeMoved > 1.0, "Free node should move under forces.");
    }

    private static void RunSteps_ConvergesToLowKineticEnergyWithinBounds()
    {
        var engine = new ForceGraphEngine();
        var notes = Enumerable.Range(0, 8)
            .Select(i => new NoteNode { Id = $"n{i}", Title = $"Node {i}" })
            .ToList();
        var edges = new List<GraphEdge>();
        for (var i = 1; i < notes.Count; i++)
        {
            edges.Add(new GraphEdge("n0", $"n{i}", EdgeKind.WikiLink));
        }

        engine.InitializeLayout(notes, seed: 7, baseRadius: 120.0, forceReset: true);
        var earlyEnergy = engine.RunSteps(notes, edges, steps: 3, dt: 0.9);
        var settledEnergy = engine.RunSteps(notes, edges, steps: 220, dt: 0.9);

        Assert.True(settledEnergy < earlyEnergy, $"Expected energy to settle ({settledEnergy:F4} < {earlyEnergy:F4}).");
        Assert.True(settledEnergy < 5.0, $"Expected low final kinetic energy, got {settledEnergy:F4}.");

        foreach (var node in notes)
        {
            var r = Math.Sqrt((node.X * node.X) + (node.Y * node.Y));
            Assert.True(double.IsFinite(r) && r <= engine.Config.BoundsRadius + 1e-3,
                $"Node {node.Id} escaped bounds: radius={r:F2}.");
        }
    }

    private static void HitTestAndCameraTransform_MapsCoordinatesAndDetectsNodes()
    {
        var camera = new CameraTransform { CenterX = 50.0, CenterY = -20.0, Zoom = 1.5 };
        const double vw = 800.0;
        const double vh = 600.0;

        var (sx, sy) = camera.WorldToScreen(110.0, 40.0, vw, vh);
        var (wx, wy) = camera.ScreenToWorld(sx, sy, vw, vh);
        Assert.Close(110.0, wx, 1e-6);
        Assert.Close(40.0, wy, 1e-6);

        // ZoomAt keeps the world point under cursor stationary on screen.
        var (beforeWx, beforeWy) = camera.ScreenToWorld(250.0, 180.0, vw, vh);
        camera.ZoomAt(250.0, 180.0, 1.35, vw, vh);
        var (afterWx, afterWy) = camera.ScreenToWorld(250.0, 180.0, vw, vh);
        Assert.Close(beforeWx, afterWx, 1e-5);
        Assert.Close(beforeWy, afterWy, 1e-5);

        camera.PanByScreenDelta(30.0, -15.0);
        Assert.True(double.IsFinite(camera.CenterX) && double.IsFinite(camera.CenterY));

        var engine = new ForceGraphEngine();
        var n1 = new NoteNode { Id = "hub", X = 100.0, Y = 50.0, HasExplicitPosition = true };
        var n2 = new NoteNode { Id = "far", X = -300.0, Y = -220.0, HasExplicitPosition = true };
        var notes = new[] { n1, n2 };
        var degrees = new Dictionary<string, int> { ["hub"] = 6, ["far"] = 1 };

        camera.FitToNodes(notes, vw, vh);
        var (hubScreenX, hubScreenY) = camera.WorldToScreen(n1.X, n1.Y, vw, vh);

        var hit = engine.HitTest(hubScreenX + 5.0, hubScreenY - 4.0, vw, vh, camera, notes, degrees);
        Assert.NotNull(hit);
        Assert.Equal("hub", hit!.Id);

        var miss = engine.HitTest(10.0, 10.0, vw, vh, camera, notes, degrees);
        Assert.Null(miss);

        Assert.True(engine.ComputeNodeRadius(6) > engine.ComputeNodeRadius(1));
    }
}
