using System.Text.Json;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>Section 32 of <c>include/xmip_operate.h</c>: the lines of a map,
/// drawn by the one rule the designer draws its lines by too. A surface says
/// what stands where; the runtime says the way each line takes.</summary>
/// <remarks>Pure: one instance serves a whole process from any thread, a
/// remote build's too.</remarks>
public sealed class RuntimeDrawing
{
    // A map's lines are this long together, nearly always.
    private const int Room = 16 * 1024;

    internal RuntimeDrawing()
    {
    }

    /// <summary>The symbols this binds, each of which a runtime exports, its
    /// remote build too.</summary>
    public static IReadOnlyList<string> Entrypoints { get; } = [OperateAbi.DrawnLinesEntrypoint];

    /// <summary>Every line of one drawing, in the order asked.</summary>
    /// <exception cref="InvalidOperationException">A line ends at a box that
    /// is not among <paramref name="boxes"/>, or a number is none.</exception>
    public IReadOnlyList<DrawnLine> Lines(
        IReadOnlyList<DrawnBox> boxes, IReadOnlyList<DrawnAsk> lines)
    {
        string drawing = JsonSerializer.Serialize(
            new DrawingWire(boxes, lines), OperateJson.Default.DrawingWire);

        return NativeAnswer.Ask(
            drawing,
            Room,
            static (state, into, out length) => RuntimeExports.DrawnLines(
                state, string.Empty, into, (nuint)into.Length, out length),
            static (_, status, answer) => status == XmipStatus.Ok
                ? OperateJson.Read(answer, OperateJson.Default.DrawnLinesWire).Lines
                : throw new InvalidOperationException(
                    NativeAnswer.Refused(status, System.Text.Encoding.UTF8.GetString(answer))));
    }
}
