using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Windows11ContextMenuManager.Core;

public static partial class ShellResources
{
    private const uint ClsCtxLocalServer = 0x4;
    private static readonly Guid IidExplorerCommand = new("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9");

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial int SHLoadIndirectString(
        string pszSource,
        char* pszOutBuf,
        uint cchOutBuf,
        nint ppvReserved);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(
        in Guid rclsid,
        nint pUnkOuter,
        uint dwClsContext,
        in Guid riid,
        out nint ppv);

    public static unsafe string? LoadIndirectString(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return null;

        const int bufferSize = 512;
        var buffer = stackalloc char[bufferSize];
        var hr = SHLoadIndirectString(source, buffer, bufferSize, nint.Zero);
        if (hr != 0)
            return null;

        var text = new string(buffer);
        return CleanDisplayText(text);
    }

    public static unsafe string? TryGetExplorerCommandTitle(string clsidText)
    {
        if (!Guid.TryParse(clsidText, out var clsid))
            return null;

        var hr = CoCreateInstance(
            in clsid,
            nint.Zero,
            ClsCtxLocalServer,
            in IidExplorerCommand,
            out var commandPtr);
        if (hr != 0 || commandPtr == nint.Zero)
            return null;

        try
        {
            var vtable = *(nint**)commandPtr;
            var getTitle = (delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)vtable[3];
            nint titlePtr = nint.Zero;
            var titleHr = getTitle(commandPtr, nint.Zero, &titlePtr);
            if (titleHr != 0 || titlePtr == nint.Zero)
                return null;

            try
            {
                var raw = Marshal.PtrToStringUni(titlePtr);
                return CleanDisplayText(raw);
            }
            finally
            {
                Marshal.FreeCoTaskMem(titlePtr);
            }
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            Marshal.Release(commandPtr);
        }
    }

    internal static string? CleanDisplayText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var cleaned = ParenthesizedAcceleratorRegex().Replace(text, "");
        cleaned = cleaned
            .Replace("&&", "\0")
            .Replace("&", "")
            .Replace("\0", "&")
            .Replace("\u200B", "")
            .Trim();

        return string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
    }

    [GeneratedRegex(@"\(&[A-Za-z0-9]\)")]
    private static partial Regex ParenthesizedAcceleratorRegex();
}
