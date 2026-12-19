using System.Globalization;
using Xmip.Abi.Operate;

namespace Xmip.Surface;

// Payload size and throughput, shared by every .NET operator surface.
public static partial class English
{
    /// <summary>Bytes in decimal units: 1 KB is 1,000 B. A missing
    /// measurement is a dash, never zero.</summary>
    public static string ByteSize(double? bytes)
    {
        return bytes is { } value
            ? Words.Text(TextForm.ByteSize, value.ToString("R", CultureInfo.InvariantCulture))
            : "–";
    }

    /// <summary>A byte rate, or an explicit wait before two publications
    /// provide an interval.</summary>
    public static string ByteRate(double? perSecond) => perSecond is null
        ? "rate pending" : Words.Text(TextForm.ByteRate,
            perSecond.Value.ToString("R", CultureInfo.InvariantCulture));
}
