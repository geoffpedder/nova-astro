using System.Globalization;
using Nova.Core.Equipment;

namespace Nova.Core.Astronomy;

/// <summary>A point on the skyline round a site: the top of a tree or roof, in degrees (azimuth from north through east).</summary>
/// <param name="HandleAz">
/// The point's curve handle, towards the next point (degrees of azimuth, 0 or more); the handle towards the point before
/// is the same turned round. Both 0 (the usual): straight lines either side.
/// </param>
/// <param name="HandleAlt">The handle's rise in altitude (degrees) towards the next point.</param>
public sealed record HorizonPoint(double Azimuth, double Altitude, double HandleAz = 0, double HandleAlt = 0)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Curved => HandleAz != 0 || HandleAlt != 0;
}

/// <summary>
/// A name put on the sky round a site ("House", "Big oak", "Street light") to help find your way: shown on the charts
/// where it's placed, wherever that is. It doesn't change the horizon.
/// </summary>
public sealed record HorizonLabel(string Text, double Azimuth, double Altitude);

/// <summary>
/// A site's own horizon (trees, houses): points all the way round, joined in azimuth and altitude (from the last back
/// round to the first). Between two points the skyline runs straight, or as a cubic Bézier curve where a point has a
/// handle; the handles are shortened where they'd overlap, so the curve never doubles back in azimuth and there's
/// always one altitude for each direction. The web page's horizonAltitude does the same.
/// </summary>
public static class LocalHorizon
{
    public const int MaxPoints = 720;
    public const double MaxMargin = 20;
    public const int MaxLabels = 100;
    public const int MaxLabelLength = 40;

    /// <summary>Labels made tidy for keeping: text trimmed (empty ones dropped), azimuths 0–360, altitudes −5° to 90°, by azimuth.</summary>
    public static List<HorizonLabel> NormalizeLabels(IEnumerable<HorizonLabel>? labels)
    {
        var tidy = (labels ?? [])
            .Where(l => !string.IsNullOrWhiteSpace(l.Text) && double.IsFinite(l.Azimuth) && double.IsFinite(l.Altitude))
            .Select(l => new HorizonLabel(l.Text.Trim(), Math.Round(Wrap(l.Azimuth), 1) % 360, Math.Round(Math.Clamp(l.Altitude, -5, 90), 1)))
            .OrderBy(l => l.Azimuth)
            .ToList();
        if (tidy.Count > MaxLabels) throw new ArgumentException($"A horizon can have up to {MaxLabels} labels");
        if (tidy.FirstOrDefault(l => l.Text.Length > MaxLabelLength) is { } longOne)
            throw new ArgumentException($"Labels can be up to {MaxLabelLength} characters (\"{longOne.Text[..20]}…\" is longer)");
        return tidy;
    }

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
        var along = Wrap(azimuth - a.Azimuth);
        if (!a.Curved && !b.Curved) return a.Altitude + (b.Altitude - a.Altitude) * along / span;
        return Curve(a, b, span, along);
    }

    /// <summary>
    /// The altitude <paramref name="along"/> degrees past <paramref name="a"/> on the Bézier from a to b: control points
    /// a, a + a's handle, b − b's handle, b, the handles scaled down together if their azimuths add up to more than the
    /// span. Azimuth then only ever increases along the curve, so it's found by halving.
    /// </summary>
    private static double Curve(HorizonPoint a, HorizonPoint b, double span, double along)
    {
        var (outAz, outAlt, inAz, inAlt) = (Math.Max(0, a.HandleAz), a.HandleAlt, Math.Max(0, b.HandleAz), b.HandleAlt);
        var scale = outAz + inAz > span ? span / (outAz + inAz) : 1;
        double x1 = outAz * scale, x2 = span - inAz * scale;
        double y0 = a.Altitude, y1 = a.Altitude + outAlt * scale, y2 = b.Altitude - inAlt * scale, y3 = b.Altitude;
        static double Bezier(double p0, double p1, double p2, double p3, double t)
        {
            var u = 1 - t;
            return u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3;
        }
        double lo = 0, hi = 1;
        for (var i = 0; i < 40; i++)
        {
            var mid = (lo + hi) / 2;
            if (Bezier(0, x1, x2, span, mid) < along) lo = mid;
            else hi = mid;
        }
        return Bezier(y0, y1, y2, y3, (lo + hi) / 2);
    }

    /// <summary>
    /// Points made tidy for keeping: azimuths 0–360, altitudes −5° to 90°, sorted, and points in the same direction
    /// (within 0.05°) merged into the higher one.
    /// </summary>
    public static List<HorizonPoint> Normalize(IEnumerable<HorizonPoint> points)
    {
        var tidy = new List<HorizonPoint>();
        foreach (var p in points.Where(p => double.IsFinite(p.Azimuth) && double.IsFinite(p.Altitude))
                     .Select(p => new HorizonPoint(Math.Round(Wrap(p.Azimuth), 2) % 360, Math.Round(Math.Clamp(p.Altitude, -5, 90), 2),
                         double.IsFinite(p.HandleAz) ? Math.Round(Math.Clamp(p.HandleAz, 0, 180), 2) : 0,
                         double.IsFinite(p.HandleAlt) ? Math.Round(Math.Clamp(p.HandleAlt, -90, 90), 2) : 0))
                     .OrderBy(p => p.Azimuth))
        {
            if (tidy.Count > 0 && Math.Abs(tidy[^1].Azimuth - p.Azimuth) < 0.05)
            {
                if (p.Altitude > tidy[^1].Altitude) tidy[^1] = p with { Azimuth = tidy[^1].Azimuth };
            }
            else tidy.Add(p);
        }
        if (tidy.Count > 1 && 360 - tidy[^1].Azimuth + tidy[0].Azimuth < 0.05)
        {
            if (tidy[^1].Altitude > tidy[0].Altitude) tidy[0] = tidy[^1] with { Azimuth = tidy[0].Azimuth };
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
