using System.Runtime.InteropServices;
using Microsoft.Windows.Widgets.Providers;
using WinRT;

namespace GrafanaWidget;

[ComImport]
[Guid("00000001-0000-0000-C000-000000000046")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject);

    [PreserveSig]
    int LockServer(bool fLock);
}

/// <summary>
/// COM class factory the Widgets host uses to obtain our <see cref="IWidgetProvider"/>.
/// </summary>
[ComVisible(true)]
internal sealed class WidgetProviderFactory<T> : IClassFactory
    where T : IWidgetProvider, new()
{
    private const int ClassENoAggregation = unchecked((int)0x80040110);
    private const int ENoInterface = unchecked((int)0x80004002);
    private static readonly Guid IUnknownIid = new("00000000-0000-0000-C000-000000000046");

    public int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject)
    {
        ppvObject = IntPtr.Zero;
        if (pUnkOuter != IntPtr.Zero)
        {
            return ClassENoAggregation;
        }

        if (riid != typeof(T).GUID && riid != IUnknownIid)
        {
            return ENoInterface;
        }

        ppvObject = MarshalInspectable<IWidgetProvider>.FromManaged(new T());
        return 0;
    }

    public int LockServer(bool fLock) => 0;
}

internal static class ComServer
{
    private const uint ClsCtxLocalServer = 0x4;
    private const uint RegClsMultipleUse = 0x1;

    [DllImport("ole32.dll")]
    private static extern int CoRegisterClassObject(
        [MarshalAs(UnmanagedType.LPStruct)] Guid rclsid,
        [MarshalAs(UnmanagedType.IUnknown)] object pUnk,
        uint dwClsContext,
        uint flags,
        out uint lpdwRegister);

    [DllImport("ole32.dll")]
    private static extern int CoRevokeClassObject(uint dwRegister);

    public static uint Register(Guid clsid, object factory)
    {
        Marshal.ThrowExceptionForHR(
            CoRegisterClassObject(clsid, factory, ClsCtxLocalServer, RegClsMultipleUse, out var cookie));
        return cookie;
    }

    public static void Revoke(uint cookie) => CoRevokeClassObject(cookie);
}
