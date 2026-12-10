using Xmip.Abi.Module;

namespace Xmip.Operate;

/// <summary>
/// What a section 11 call answered: a status the runtime refused with, in its
/// words.
/// </summary>
internal static class EventAnswer
{
    // What the runtime refused, in its status's words; nothing on XMIP_OK.
    internal static void Refused(XmipStatus status, string what)
    {
        if (status == XmipStatus.Ok)
        {
            return;
        }

        throw status is XmipStatus.Invalid or XmipStatus.Malformed
            ? new ArgumentException($"The runtime refused {what}: {RuntimeWords.Explain(status)}")
            : new InvalidOperationException($"The runtime answered {what} with {status}: " +
                RuntimeWords.Explain(status));
    }
}
