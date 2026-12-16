using System.Globalization;
using Nova.Core.Equipment;

namespace Nova.Core.Astronomy;

/// <summary>A point on the skyline round a site: the top of a tree or roof, in degrees (azimuth from north through east).</summary>
public sealed record HorizonPoint(double Azimuth, double Altitude);

/// <summary>
/// A site's own horizon (trees, houses): points all the way round, joined by straight lines in azimuth and altitude,
/// so between two points the skyline runs evenly from one to the other (and from the last back round to the first).
/// </summary>
public static class LocalHorizon
{
    public const int MaxPoints = 720;
    public const double MaxMargin = 20;

    /// <summary>The skyline's altitude in a direction; 0 with no points.</summary>
    public static double AltitudeAt(IReadOnlyList<HorizonPoint> points, double azimuth)
    {
        if (points.Count == 0) return 0;
        if (points.Count == 1) return points[0].Altitude;
        azimuth = Wrap(azimuth);
        // Points are kept sorted by azimuth: find the pair either side, going round past 360° to the first.
        var after = 0;
        while (after < points.Count && points[after].Azimuth < azimuth) after++;
        var (a, b) = after == 0 || after == points.Count
            ? (points[^1], points[0])
            : (points[after - 1], points[after]);
        var span = Wrap(b.Azimuth - a.Azimuth);
        if (span < 1e-9) return Math.Max(a.Altitude, b.Altitude);
        var t = Wrap(azimuth - a.Azimuth) / span;
        return a.Altitude + (b.Altitude - a.Altitude) * t;
    }

    /// <summary>
    /// Points made tidy for keeping: azimuths 0–360, altitudes −5° to 90°, sorted, and points in the same direction
    /// (within 0.05°) merged into the higher one.
    /// </summary>
    public static List<HorizonPoint> Normalize(IEnumerable<HorizonPoint> points)
    {
        var tidy = new List<HorizonPoint>();
        foreach (var p in points.Where(p => double.IsFinite(p.Azimuth) && double.IsFinite(p.Altitude))
                     .Select(p => new HorizonPoint(Math.Round(Wrap(p.Azimuth), 2) % 360, Math.Round(Math.Clamp(p.Altitude, -5, 90), 2)))
                     .OrderBy(p => p.Azimuth))
        {
            if (tidy.Count > 0 && Math.Abs(tidy[^1].Azimuth - p.Azimuth) < 0.05)
                tidy[^1] = tidy[^1] with { Altitude = Math.Max(tidy[^1].Altitude, p.Altitude) };
            else tidy.Add(p);
        }
        if (tidy.Count > 1 && 360 - tidy[^1].Azimuth + tidy[0].Azimuth < 0.05)
        {
            tidy[0] = tidy[0] with { Altitude = Math.Max(tidy[0].Altitude, tidy[^1].Altitude) };
            tidy.RemoveAt(tidy.Count - 1);
        }
        if (tidy.Count > MaxPoints) throw new ArgumentException($"A horizon can have up to {MaxPoints} points");
        return tidy;
    }

    /// <summary>
    /// Reads a horizon file: one "azimuth altitude" pair a line, separated by spaces, tabs, a comma or a semicolon
    /// (N.I.N.A.'s .hrz and Stellarium's horizon lists are both like this). Lines starting with # or // and lines that
    /// aren't two numbers (a header, say) are skipped.
    /// </summary>
    public static List<HorizonPoint> Parse(string text)
    {
        var points = new List<HorizonPoint>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("//") || line.StartsWith(';')) continue;
            var parts = line.Split([' ', '\t', ',', ';'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var azimuth)) continue;
            if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var altitude)) continue;
            points.Add(new HorizonPoint(azimuth, altitude));
        }
        if (points.Count == 0)
            throw new ArgumentException("No horizon points found: the file should have an azimuth and an altitude (degrees) on each line");
        return Normalize(points);
    }

    /// <summary>Altitude and azimuth (degrees) of a J2000 position at a time and place, no refraction.</summary>
    public static (double Altitude, double Azimuth) AltAz(EquatorialCoordinates j2000, DateTime utc, GeoLocation site) =>
        Horizon.AltAz(Horizon.ToVector(Precession.J2000ToJNow(j2000, utc), utc, site));

    /// <summary>
    /// Azimuth (degrees from north through east) to go with <see cref="TargetVisibility.QuickAltitude"/>: the same
    /// shortcuts (no precession or refraction), for rating many objects quickly.
    /// </summary>
    public static double QuickAzimuth(EquatorialCoordinates j2000, double localSiderealDegrees, double latitude)
    {
        const double rad = Math.PI / 180;
        var hourAngle = (localSiderealDegrees - j2000.RaHours * 15) * rad;
        var (dec, lat) = (j2000.DecDegrees * rad, latitude * rad);
        var north = Math.Cos(lat) * Math.Sin(dec) - Math.Sin(lat) * Math.Cos(dec) * Math.Cos(hourAngle);
        var east = -Math.Cos(dec) * Math.Sin(hourAngle);
        return Wrap(Math.Atan2(east, north) / rad);
    }

    // Already 0–360 is left alone: adding and taking off 360 turns 154.9 into 154.89999….
    private static double Wrap(double degrees) => degrees is >= 0 and < 360 ? degrees : (degrees % 360 + 360) % 360;
}
