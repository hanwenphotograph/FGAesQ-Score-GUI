using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Fgaesq.Desktop.Cleanup;

[SupportedOSPlatform("windows")]
internal sealed class WindowsRecycleBin : IDisposable
{
    private static readonly Guid RecycleBinFolder = new("B7534046-3ECB-4C18-BE4E-64CD4CB7D6AC");
    private static readonly Guid TransferHandler = new("D5E346A1-F753-4932-B403-4574800E2498");
    private static readonly Guid ShellItemId = typeof(IShellItem).GUID;
    private static readonly Guid TransferSourceId = typeof(ITransferSource).GUID;
    private readonly IShellItem destination;

    public WindowsRecycleBin() =>
        SHCreateItemInKnownFolder(in RecycleBinFolder, 0, null, in ShellItemId, out destination);

    public void Send(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new IOException("仅可清理普通照片文件");

        SHCreateItemFromParsingName(path, 0, in ShellItemId, out var source);
        try
        {
            source.GetParent(out var parent);
            try
            {
                parent.BindToHandler(0, in TransferHandler, in TransferSourceId, out var transfer);
                try
                {
                    // This Shell method recycles an item without falling back to permanent deletion.
                    transfer.RecycleItem(source, destination, 0, out var recycled);
                    if (recycled is null)
                        throw new IOException("Windows 未能将照片移入回收站");
                    Marshal.ReleaseComObject(recycled);
                }
                finally { Marshal.ReleaseComObject(transfer); }
            }
            finally { Marshal.ReleaseComObject(parent); }
        }
        finally { Marshal.ReleaseComObject(source); }
    }

    public void Dispose() => Marshal.ReleaseComObject(destination);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
    private static extern void SHCreateItemInKnownFolder(in Guid folder, uint flags, string? name, in Guid iid,
        out IShellItem item);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, nint context, in Guid iid, out IShellItem item);

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint context, in Guid handler, in Guid iid, out ITransferSource transfer);
        void GetParent(out IShellItem parent);
    }

    [ComImport, Guid("00ADB003-BDE9-45C6-8E29-D09F9353E108"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITransferSource
    {
        // Unused members preserve the native interface's vtable order.
        void Advise(nint sink, out uint cookie);
        void Unadvise(uint cookie);
        void SetProperties(nint properties);
        void OpenItem(IShellItem item, uint flags, in Guid iid, out nint result);
        void MoveItem(IShellItem source, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string name,
            uint flags, out IShellItem result);
        void RecycleItem(IShellItem source, IShellItem destination, uint flags, out IShellItem? recycled);
    }
}
