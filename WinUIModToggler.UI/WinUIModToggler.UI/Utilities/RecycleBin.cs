using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WinUIModToggler.UI.Utilities;

internal static partial class RecycleBin
{
    private static readonly Guid FileOperationClass = new("3AD05575-8857-4850-9277-11B85BDB8E09");
    private static readonly Guid FileOperationInterface = new("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8");
    private static readonly Guid ShellItemInterface = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");

    private const uint InProcessServer = 1;
    private const uint OperationFlags = 0x00080000 | 0x0400 | 0x0010 | 0x0004; // Recycle, no error UI, no confirmation, silent.

    // IFileOperation vtable slots, including the three IUnknown methods.
    private const int SetOperationFlags = 5;
    private const int SetOwnerWindow = 9;
    private const int DeleteItem = 18;
    private const int PerformOperations = 21;
    private const int GetAnyOperationsAborted = 22;

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, nint bindContext, in Guid iid, out nint item);

    internal static unsafe void MoveFolder(string path, nint ownerWindow)
    {
        nint operation = 0;
        nint item = 0;
        void* callback = null;
        try
        {
            CheckResult(CoCreateInstance(FileOperationClass, 0, InProcessServer, FileOperationInterface, out operation));
            CheckResult(SHCreateItemFromParsingName(path, 0, ShellItemInterface, out item));
            var progress = new RecycleProgress();
            callback = ComInterfaceMarshaller<IRecycleProgress>.ConvertToUnmanaged(progress);
            var vtable = *(nint**)operation;
            CheckResult(((delegate* unmanaged[Stdcall]<nint, uint, int>)vtable[SetOperationFlags])(operation, OperationFlags));
            CheckResult(((delegate* unmanaged[Stdcall]<nint, nint, int>)vtable[SetOwnerWindow])(operation, ownerWindow));
            CheckResult(((delegate* unmanaged[Stdcall]<nint, nint, void*, int>)vtable[DeleteItem])(operation, item, callback));

            int result = ((delegate* unmanaged[Stdcall]<nint, int>)vtable[PerformOperations])(operation);
            if (progress.Refused)
                throw new IOException("Windows couldn't move this folder to the Recycle Bin.");
            CheckResult(result);
            CheckResult(progress.Result);
            int aborted = 0;
            CheckResult(((delegate* unmanaged[Stdcall]<nint, int*, int>)vtable[GetAnyOperationsAborted])(operation, &aborted));
            if (aborted != 0 || Path.Exists(path))
                throw new IOException("The profile folder wasn't moved to the Recycle Bin.");
        }
        finally
        {
            if (operation != 0)
                Marshal.Release(operation);
            if (item != 0)
                Marshal.Release(item);
            if (callback != null)
                ComInterfaceMarshaller<IRecycleProgress>.Free(callback);
        }
    }

    private static void CheckResult(int result)
    {
        if (result < 0)
        {
            var error = Marshal.GetExceptionForHR(result, new IntPtr(-1));
            throw new IOException(error?.Message ?? "The Recycle Bin operation failed.", error);
        }
    }
}

[GeneratedComInterface]
[Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2")]
internal partial interface IRecycleProgress
{
    [PreserveSig] int StartOperations();
    [PreserveSig] int FinishOperations(int result);
    [PreserveSig] int PreRenameItem(uint flags, nint item, nint name);
    [PreserveSig] int PostRenameItem(uint flags, nint item, nint name, int result, nint newItem);
    [PreserveSig] int PreMoveItem(uint flags, nint item, nint destination, nint name);
    [PreserveSig] int PostMoveItem(uint flags, nint item, nint destination, nint name, int result, nint newItem);
    [PreserveSig] int PreCopyItem(uint flags, nint item, nint destination, nint name);
    [PreserveSig] int PostCopyItem(uint flags, nint item, nint destination, nint name, int result, nint newItem);
    [PreserveSig] int PreDeleteItem(uint flags, nint item);
    [PreserveSig] int PostDeleteItem(uint flags, nint item, int result, nint newItem);
    [PreserveSig] int PreNewItem(uint flags, nint destination, nint name);
    [PreserveSig] int PostNewItem(uint flags, nint destination, nint name, nint template, uint attributes, int result, nint newItem);
    [PreserveSig] int UpdateProgress(uint total, uint completed);
    [PreserveSig] int ResetTimer();
    [PreserveSig] int PauseTimer();
    [PreserveSig] int ResumeTimer();
}

[GeneratedComClass]
internal sealed partial class RecycleProgress : IRecycleProgress
{
    private const uint RecycleIfPossible = 0x80;
    private const int Abort = unchecked((int)0x80004004);

    internal bool Refused { get; private set; }
    internal int Result { get; private set; }

    public int PreDeleteItem(uint flags, nint item)
    {
        // Cancel any delete that the shell cannot recycle.
        Refused |= (flags & RecycleIfPossible) == 0;
        return Refused ? Abort : 0;
    }

    public int PostDeleteItem(uint flags, nint item, int result, nint newItem)
    {
        if (result < 0)
            Result = result;
        return 0;
    }

    public int StartOperations() => 0;
    public int FinishOperations(int result) => 0;
    public int PreRenameItem(uint flags, nint item, nint name) => Abort;
    public int PostRenameItem(uint flags, nint item, nint name, int result, nint newItem) => 0;
    public int PreMoveItem(uint flags, nint item, nint destination, nint name) => Abort;
    public int PostMoveItem(uint flags, nint item, nint destination, nint name, int result, nint newItem) => 0;
    public int PreCopyItem(uint flags, nint item, nint destination, nint name) => Abort;
    public int PostCopyItem(uint flags, nint item, nint destination, nint name, int result, nint newItem) => 0;
    public int PreNewItem(uint flags, nint destination, nint name) => Abort;
    public int PostNewItem(uint flags, nint destination, nint name, nint template, uint attributes, int result, nint newItem) => 0;
    public int UpdateProgress(uint total, uint completed) => 0;
    public int ResetTimer() => 0;
    public int PauseTimer() => 0;
    public int ResumeTimer() => 0;
}
