using MindMesh.Core.Models;

namespace MindMesh.Core.Physics;

/// <summary>
/// Deterministic 2D force-directed graph layout engine featuring Coulomb repulsion,
/// Hooke spring attraction, center gravity, velocity damping, pinned anchors, and hit-testing.
/// </summary>
public sealed class ForceGraphEngine
{
    public ForceGraphConfig Config { get; }

    public ForceGraphEngine(ForceGraphConfig? config = null)
    {
        Config = config ?? new ForceGraphConfig();
    }

    /// <summary>
    /// Deterministically seeds initial coordinates on a golden-angle spiral for unpositioned nodes
    /// (or all nodes when forceReset is true).
    /// </summary>
    public void InitializeLayout(
        IList<NoteNode> notes,
        int seed = 42,
        double baseRadius = 210.0,
        bool forceReset = false)
    {
        if (notes.Count == 0)
        {
            return;
        }

        var rng = new Random(seed);
        const double goldenAngle = 2.399963229728653;

        for (var i = 0; i < notes.Count; i++)
        {
            var node = notes[i];
            if (!forceReset && node.HasExplicitPosition &&
                double.IsFinite(node.X) && double.IsFinite(node.Y))
            {
                continue;
            }

            if (notes.Count == 1)
            {
                node.X = 0.0;
                node.Y = 0.0;
            }
            else
            {
                var fraction = Math.Sqrt((i + 0.5) / notes.Count);
                var radius = baseRadius * (0.32 + (0.85 * fraction));
                var angle = (i * goldenAngle) + ((rng.NextDouble() - 0.5) * 0.25);

                node.X = Math.Cos(angle) * radius;
                node.Y = Math.Sin(angle) * radius;
            }

            node.Vx = 0.0;
            node.Vy = 0.0;
            node.HasExplicitPosition = true;
        }
    }

    /// <summary>
    /// Advances the physical simulation by one step and returns the total kinetic energy.
    /// </summary>
    public double Step(
        IList<NoteNode> notes,
        IReadOnlyList<GraphEdge> edges,
        double dt = 1.0,
        string? draggedNodeId = null)
    {
        var count = notes.Count;
        if (count == 0)
        {
            return 0.0;
        }

        var safeDt = Math.Clamp(dt, 0.05, 2.0);
        var forcesX = new double[count];
        var forcesY = new double[count];
        var indexById = new Dictionary<string, int>(count, StringComparer.Ordinal);

        for (var i = 0; i < count; i++)
        {
            var node = notes[i];
            if (!double.IsFinite(node.X) || !double.IsFinite(node.Y))
            {
                node.X = 0.0;
                node.Y = 0.0;
            }

            if (!double.IsFinite(node.Vx) || !double.IsFinite(node.Vy))
            {
                node.Vx = 0.0;
                node.Vy = 0.0;
            }

            indexById[node.Id] = i;
        }

        // 1. Coulomb pairwise repulsion between all node pairs
        for (var i = 0; i < count; i++)
        {
            var a = notes[i];
            for (var j = i + 1; j < count; j++)
            {
                var b = notes[j];
                var dx = a.X - b.X;
                var dy = a.Y - b.Y;
                var distSq = (dx * dx) + (dy * dy);

                double ux;
                double uy;
                double dist;

                if (distSq < 1e-6)
                {
                    var angle = ((i + 1) * 2.399963229728653) + ((j + 1) * 0.73);
                    ux = Math.Cos(angle);
                    uy = Math.Sin(angle);
                    dist = Config.MinDistance;
                }
                else
                {
                    dist = Math.Sqrt(distSq);
                    ux = dx / dist;
                    uy = dy / dist;
                }

                var effectiveDist = Math.Max(dist, Config.MinDistance);
                var magnitude = Math.Min(
                    Config.MaxForce,
                    Config.RepulsionStrength / (effectiveDist * effectiveDist));

                var fx = ux * magnitude;
                var fy = uy * magnitude;

                forcesX[i] += fx;
                forcesY[i] += fy;
                forcesX[j] -= fx;
                forcesY[j] -= fy;
            }
        }

        // 2. Hooke spring attraction along explicit wiki-links and semantic tag edges
        foreach (var edge in edges)
        {
            if (!indexById.TryGetValue(edge.SourceId, out var srcIdx) ||
                !indexById.TryGetValue(edge.TargetId, out var tgtIdx) ||
                srcIdx == tgtIdx)
            {
                continue;
            }

            var src = notes[srcIdx];
            var tgt = notes[tgtIdx];
            var dx = tgt.X - src.X;
            var dy = tgt.Y - src.Y;
            var dist = Math.Sqrt((dx * dx) + (dy * dy));

            if (dist < 1e-4)
            {
                continue;
            }

            var idealLength = edge.Kind == EdgeKind.WikiLink
                ? Config.IdealWikiEdgeLength
                : Config.IdealTagEdgeLength;

            var kindFactor = edge.Kind == EdgeKind.SharedTag
                ? Config.SharedTagSpringFactor
                : 1.0;

            var displacement = dist - idealLength;
            var springForce = Math.Clamp(
                displacement * Config.SpringStiffness * edge.Weight * kindFactor,
                -Config.MaxForce,
                Config.MaxForce);

            var fx = (dx / dist) * springForce;
            var fy = (dy / dist) * springForce;

            forcesX[srcIdx] += fx;
            forcesY[srcIdx] += fy;
            forcesX[tgtIdx] -= fx;
            forcesY[tgtIdx] -= fy;
        }

        // 3. Gentle center gravity + velocity integration + damping + bounds clamping
        var totalEnergy = 0.0;
        var maxR = Math.Max(100.0, Config.BoundsRadius);

        for (var i = 0; i < count; i++)
        {
            var node = notes[i];
            var isAnchored = node.Pinned ||
                             (!string.IsNullOrEmpty(draggedNodeId) &&
                              string.Equals(node.Id, draggedNodeId, StringComparison.Ordinal));

            if (isAnchored)
            {
                node.Vx = 0.0;
                node.Vy = 0.0;
                continue;
            }

            var fx = forcesX[i] - (node.X * Config.CenterGravity);
            var fy = forcesY[i] - (node.Y * Config.CenterGravity);

            fx = Math.Clamp(fx, -Config.MaxForce, Config.MaxForce);
            fy = Math.Clamp(fy, -Config.MaxForce, Config.MaxForce);

            var vx = (node.Vx + (fx * safeDt)) * Config.Damping;
            var vy = (node.Vy + (fy * safeDt)) * Config.Damping;

            var speedSq = (vx * vx) + (vy * vy);
            var maxSpeedSq = Config.MaxSpeed * Config.MaxSpeed;
            if (speedSq > maxSpeedSq)
            {
                var scale = Config.MaxSpeed / Math.Sqrt(speedSq);
                vx *= scale;
                vy *= scale;
                speedSq = maxSpeedSq;
            }

            var nextX = node.X + (vx * safeDt);
            var nextY = node.Y + (vy * safeDt);

            var radiusSq = (nextX * nextX) + (nextY * nextY);
            if (radiusSq > maxR * maxR)
            {
                var radius = Math.Sqrt(radiusSq);
                var clampScale = maxR / radius;
                nextX *= clampScale;
                nextY *= clampScale;
                vx *= 0.4;
                vy *= 0.4;
            }

            if (!double.IsFinite(nextX) || !double.IsFinite(nextY))
            {
                nextX = 0.0;
                nextY = 0.0;
                vx = 0.0;
                vy = 0.0;
            }

            node.Vx = vx;
            node.Vy = vy;
            node.X = nextX;
            node.Y = nextY;
            node.HasExplicitPosition = true;

            totalEnergy += 0.5 * speedSq;
        }

        return totalEnergy;
    }

    /// <summary>
    /// Runs multiple simulation steps sequentially and returns the final kinetic energy.
    /// </summary>
    public double RunSteps(
        IList<NoteNode> notes,
        IReadOnlyList<GraphEdge> edges,
        int steps,
        double dt = 1.0)
    {
        var energy = 0.0;
        for (var i = 0; i < steps; i++)
        {
            energy = Step(notes, edges, dt);
        }

        return energy;
    }

    /// <summary>
    /// Computes visual node radius in world coordinates scaled by graph connectivity degree.
    /// </summary>
    public double ComputeNodeRadius(int degree)
    {
        var clampedDegree = Math.Max(0, degree);
        return Math.Min(
            Config.MaxNodeRadius,
            Config.BaseNodeRadius + (clampedDegree * Config.DegreeRadiusScale));
    }

    /// <summary>
    /// Performs camera-aware hit-testing in screen coordinates and returns the matching node, if any.
    /// </summary>
    public NoteNode? HitTest(
        double screenX,
        double screenY,
        double viewportWidth,
        double viewportHeight,
        CameraTransform camera,
        IReadOnlyList<NoteNode> notes,
        IReadOnlyDictionary<string, int>? degreeMap = null,
        double extraHitPaddingPixels = 6.0)
    {
        if (notes.Count == 0)
        {
            return null;
        }

        var (worldX, worldY) = camera.ScreenToWorld(screenX, screenY, viewportWidth, viewportHeight);
        var worldPadding = extraHitPaddingPixels / Math.Max(camera.Zoom, 0.2);

        NoteNode? bestMatch = null;
        var bestDistSq = double.MaxValue;

        for (var i = notes.Count - 1; i >= 0; i--)
        {
            var node = notes[i];
            var degree = degreeMap is not null && degreeMap.TryGetValue(node.Id, out var d) ? d : 0;
            var hitRadius = ComputeNodeRadius(degree) + worldPadding;

            var dx = worldX - node.X;
            var dy = worldY - node.Y;
            var distSq = (dx * dx) + (dy * dy);

            if (distSq <= hitRadius * hitRadius && distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestMatch = node;
            }
        }

        return bestMatch;
    }
}
