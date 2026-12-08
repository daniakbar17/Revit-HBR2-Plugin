using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Geometry;

/// <summary>
/// Tracks 2D view-plane rectangles that are already occupied by annotations,
/// dimensions or concrete host outlines. All coordinates and distances use
/// Revit internal units (model feet), measured in the active view plane.
/// </summary>
public sealed class OccupiedMap2D
{
    private const double Epsilon = 1e-9;

    private readonly List<Rect2D> _obstacles = new();
    private readonly List<Rect2D> _hostZones = new();

    public IReadOnlyList<Rect2D> Obstacles => _obstacles;

    public IReadOnlyList<Rect2D> HostZones => _hostZones;

    public void AddObstacle(Rect2D rect)
    {
        if (rect.IsValid)
        {
            _obstacles.Add(rect);
        }
    }

    public void AddHostZone(Rect2D rect)
    {
        if (rect.IsValid)
        {
            _hostZones.Add(rect);
        }
    }

    /// <summary>
    /// Returns <c>true</c> when <paramref name="candidate"/> overlaps any known
    /// obstacle (or host zone, when requested) using at least <paramref name="gap"/>.
    /// </summary>
    public bool HasCollision(Rect2D candidate, double gap, bool checkHostZones = false)
    {
        if (!candidate.IsValid)
        {
            return false;
        }

        double effectiveGap = Math.Max(0.0, gap);

        foreach (Rect2D obstacle in _obstacles)
        {
            if (candidate.Intersects(obstacle, effectiveGap))
            {
                return true;
            }
        }

        if (checkHostZones)
        {
            foreach (Rect2D zone in _hostZones)
            {
                if (candidate.Intersects(zone, effectiveGap))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Finds a collision-free center for an axis-aligned annotation box near a
    /// rail position. For <see cref="RailSide.Top"/> and <see cref="RailSide.Bottom"/>
    /// the search runs laterally along U and steps outward in V; for
    /// <see cref="RailSide.Left"/> and <see cref="RailSide.Right"/> it runs along V
    /// and steps outward in U.
    /// </summary>
    /// <returns>
    /// The first clean position, or <c>(desiredU, desiredV)</c> when every
    /// candidate position is blocked.
    /// </returns>
    public (double U, double V) FindRailPosition(
        double desiredU,
        double desiredV,
        double width,
        double height,
        RailSide side,
        double gap,
        double tierStep,
        bool avoidHostZones = true,
        int maxTiers = 6,
        int maxLateralSteps = 24)
    {
        double boxWidth = Math.Max(0.0, width);
        double boxHeight = Math.Max(0.0, height);
        double effectiveGap = Math.Max(0.0, gap);
        double tier = Math.Abs(tierStep) > Epsilon
            ? Math.Abs(tierStep)
            : Math.Max(Epsilon, Math.Max(boxWidth, boxHeight) + effectiveGap);

        bool horizontalRail = side is RailSide.Top or RailSide.Bottom;
        double lateralStep = horizontalRail
            ? boxWidth + effectiveGap
            : boxHeight + effectiveGap;

        if (lateralStep <= Epsilon)
        {
            lateralStep = tier;
        }

        int tierCount = Math.Max(1, maxTiers);
        int lateralCount = Math.Max(1, maxLateralSteps);

        for (int tierIndex = 0; tierIndex < tierCount; tierIndex++)
        {
            double tierU = desiredU;
            double tierV = desiredV;

            if (horizontalRail)
            {
                tierV += (side == RailSide.Top ? 1.0 : -1.0) * tier * tierIndex;
            }
            else
            {
                tierU += (side == RailSide.Right ? 1.0 : -1.0) * tier * tierIndex;
            }

            for (int lateralIndex = 0; lateralIndex < lateralCount; lateralIndex++)
            {
                // 0, +1, -1, +2, -2, ...
                double lateralOffset = lateralIndex == 0
                    ? 0.0
                    : ((lateralIndex + 1) / 2) * (lateralIndex % 2 == 1 ? 1.0 : -1.0) * lateralStep;

                double u = horizontalRail ? tierU + lateralOffset : tierU;
                double v = horizontalRail ? tierV : tierV + lateralOffset;

                Rect2D probe = Rect2D.FromCenter(u, v, boxWidth, boxHeight);
                if (!HasCollision(probe, effectiveGap, avoidHostZones))
                {
                    return (u, v);
                }
            }
        }

        return (desiredU, desiredV);
    }

    /// <summary>
    /// Finds a collision-free center near an anchor point by expanding rings of
    /// eight directions. Used by plan/deck tags that must stay close to their
    /// rebar instead of moving to a host rail.
    /// </summary>
    /// <returns>
    /// The first clean position, or the final probe of the outermost ring when
    /// every candidate is blocked.
    /// </returns>
    public (double U, double V) FindLocalOffsetPosition(
        double anchorU,
        double anchorV,
        double width,
        double height,
        double initialOffset,
        double gap,
        double tierStep,
        bool avoidHostZones = false)
    {
        double boxWidth = Math.Max(0.0, width);
        double boxHeight = Math.Max(0.0, height);
        double effectiveGap = Math.Max(0.0, gap);
        double startRadius = Math.Max(0.0, initialOffset);
        double ringStep = Math.Abs(tierStep) > Epsilon
            ? Math.Abs(tierStep)
            : Math.Max(Epsilon, Math.Max(boxWidth, boxHeight) + effectiveGap);

        const int maxRings = 12;
        const double diagonal = 0.7071067811865476;

        (double U, double V)[] directions =
        [
            (1.0, 0.0),
            (-1.0, 0.0),
            (0.0, 1.0),
            (0.0, -1.0),
            (diagonal, diagonal),
            (diagonal, -diagonal),
            (-diagonal, diagonal),
            (-diagonal, -diagonal)
        ];

        (double U, double V) farthest = (anchorU + startRadius, anchorV);

        for (int ring = 0; ring <= maxRings; ring++)
        {
            double radius = startRadius + (ring * ringStep);

            foreach ((double dirU, double dirV) in directions)
            {
                double u = anchorU + (dirU * radius);
                double v = anchorV + (dirV * radius);

                Rect2D probe = Rect2D.FromCenter(u, v, boxWidth, boxHeight);
                if (!HasCollision(probe, effectiveGap, avoidHostZones))
                {
                    return (u, v);
                }

                farthest = (u, v);
            }
        }

        return farthest;
    }
}
