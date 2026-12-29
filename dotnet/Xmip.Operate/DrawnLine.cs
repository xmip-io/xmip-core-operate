using System.Text.Json.Serialization;

namespace Xmip.Operate;

/// <summary>A box of a drawing, or a point where it has no size.</summary>
/// <param name="X">Its center, across.</param>
/// <param name="Y">Its center, downward.</param>
/// <param name="HalfWidth">Half its width.</param>
/// <param name="HalfHeight">Half its height.</param>
/// <param name="Outside">Whether it stands outside the frame, as a Party
/// does.</param>
/// <param name="Crossed">Whether no line goes round it: a frame's
/// edge.</param>
public sealed record DrawnBox(
    double X, double Y, double HalfWidth, double HalfHeight, bool Outside, bool Crossed);

/// <summary>The way a line is asked to take.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DrawnWay>))]
public enum DrawnWay
{
    /// <summary>Round what stands between its ends.</summary>
    [JsonStringEnumMemberName("around")]
    Around,

    /// <summary>Straight, whatever stands between them.</summary>
    [JsonStringEnumMemberName("straight")]
    Straight,

    /// <summary>One curve that leaves and arrives straight down.</summary>
    [JsonStringEnumMemberName("down")]
    Down,
}

/// <summary>A line of a drawing, asked for.</summary>
/// <param name="From">The box it leaves, by its place among the
/// boxes.</param>
/// <param name="To">The box it arrives at.</param>
/// <param name="Way">The way it takes.</param>
/// <param name="At">The points wanted on it, each a share of its length from
/// 0 to 1.</param>
public sealed record DrawnAsk(int From, int To, DrawnWay Way, IReadOnlyList<double> At);

/// <summary>A line as it is drawn.</summary>
/// <param name="Path">An SVG path's <c>d</c>.</param>
/// <param name="Points">The points asked for on it, each across and
/// downward.</param>
/// <param name="Reach">The left, top, right and bottom it reaches.</param>
public sealed record DrawnLine(
    string Path, IReadOnlyList<IReadOnlyList<double>> Points, IReadOnlyList<double> Reach);

// Section 32's drawing asked, and its lines.
internal sealed record DrawingWire(IReadOnlyList<DrawnBox> Boxes, IReadOnlyList<DrawnAsk> Lines);

internal sealed record DrawnLinesWire(IReadOnlyList<DrawnLine> Lines);
