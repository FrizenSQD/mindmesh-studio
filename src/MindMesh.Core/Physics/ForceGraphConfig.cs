namespace MindMesh.Core.Physics;

/// <summary>
/// Tuning parameters for the 2D force-directed knowledge graph physics simulation.
/// </summary>
public sealed class ForceGraphConfig
{
    public double RepulsionStrength { get; set; } = 32000.0;

    public double SpringStiffness { get; set; } = 0.048;

    public double IdealWikiEdgeLength { get; set; } = 165.0;

    public double IdealTagEdgeLength { get; set; } = 235.0;

    public double SharedTagSpringFactor { get; set; } = 0.35;

    public double CenterGravity { get; set; } = 0.016;

    public double Damping { get; set; } = 0.84;

    public double MaxForce { get; set; } = 420.0;

    public double MaxSpeed { get; set; } = 28.0;

    public double MinDistance { get; set; } = 14.0;

    public double BoundsRadius { get; set; } = 1400.0;

    public double BaseNodeRadius { get; set; } = 16.0;

    public double DegreeRadiusScale { get; set; } = 2.1;

    public double MaxNodeRadius { get; set; } = 38.0;
}
