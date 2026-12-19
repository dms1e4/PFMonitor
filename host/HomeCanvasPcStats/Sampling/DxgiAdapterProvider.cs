using System.Runtime.InteropServices;
using HomeCanvasPcStats.Core.Sampling;

namespace HomeCanvasPcStats.Sampling;

/// <summary>Enumerazione degli adattatori DXGI per nome, LUID, tipo software e memoria dedicata.</summary>
public sealed class DxgiAdapterProvider : IGpuAdapterProvider
{
    private const int DxgiErrorNotFound = unchecked((int)0x887A0002);
    private const uint DxgiAdapterFlagSoftware = 0x2;

    public IReadOnlyList<GpuAdapterInfo> Read()
    {
        var iid = typeof(IDXGIFactory1).GUID;
        int hr = CreateDXGIFactory1(ref iid, out var factory);
        if (hr != 0)
            Marshal.ThrowExceptionForHR(hr);

        var adapters = new List<GpuAdapterInfo>();
        try
        {
            for (uint index = 0; ; index++)
            {
                int enumHr = factory.EnumAdapters1(index, out var adapter);
                if (enumHr == DxgiErrorNotFound)
                    break;
                if (enumHr != 0)
                    Marshal.ThrowExceptionForHR(enumHr);

                try
                {
                    int descHr = adapter.GetDesc1(out var desc);
                    if (descHr != 0)
                        Marshal.ThrowExceptionForHR(descHr);

                    var luid = new GpuLuid(
                        unchecked((uint)desc.LuidHighPart),
                        desc.LuidLowPart);
                    var info = new GpuAdapterInfo(
                        desc.Description ?? string.Empty,
                        luid,
                        (desc.Flags & DxgiAdapterFlagSoftware) != 0,
                        (ulong)desc.DedicatedVideoMemory);
                    adapters.Add(info);
                }
                finally
                {
                    Marshal.ReleaseComObject(adapter);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }

        return adapters;
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IDXGIFactory1 factory);

    [ComImport]
    [Guid("770aae78-f26f-4dba-a829-253c83d1b387")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIFactory1
    {
        // IDXGIObject
        [PreserveSig] int SetPrivateData(ref Guid name, uint dataSize, IntPtr data);
        [PreserveSig] int SetPrivateDataInterface(ref Guid name, IntPtr data);
        [PreserveSig] int GetPrivateData(ref Guid name, ref uint dataSize, IntPtr data);
        [PreserveSig] int GetParent(ref Guid riid, out IntPtr parent);

        // IDXGIFactory
        [PreserveSig] int EnumAdapters(uint adapter, out IntPtr ppAdapter);
        [PreserveSig] int MakeWindowAssociation(IntPtr windowHandle, uint flags);
        [PreserveSig] int GetWindowAssociation(out IntPtr windowHandle);
        [PreserveSig] int CreateSwapChain(IntPtr device, IntPtr desc, out IntPtr swapChain);
        [PreserveSig] int CreateSoftwareAdapter(IntPtr module, out IntPtr adapter);

        // IDXGIFactory1
        [PreserveSig]
        int EnumAdapters1(uint adapter, [MarshalAs(UnmanagedType.Interface)] out IDXGIAdapter1 ppAdapter);
        [PreserveSig] int IsCurrent();
    }

    [ComImport]
    [Guid("29038f61-3839-4626-91fd-086879011a05")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIAdapter1
    {
        // IDXGIObject
        [PreserveSig] int SetPrivateData(ref Guid name, uint dataSize, IntPtr data);
        [PreserveSig] int SetPrivateDataInterface(ref Guid name, IntPtr data);
        [PreserveSig] int GetPrivateData(ref Guid name, ref uint dataSize, IntPtr data);
        [PreserveSig] int GetParent(ref Guid riid, out IntPtr parent);

        // IDXGIAdapter
        [PreserveSig] int EnumOutputs(uint output, out IntPtr outputInterface);
        [PreserveSig] int GetDesc(out DXGI_ADAPTER_DESC desc);
        [PreserveSig] int CheckInterfaceSupport(ref Guid interfaceName, out long umdVersion);

        // IDXGIAdapter1
        [PreserveSig] int GetDesc1(out DXGI_ADAPTER_DESC1 desc);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DXGI_ADAPTER_DESC
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public uint LuidLowPart;
        public int LuidHighPart;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public uint LuidLowPart;
        public int LuidHighPart;
        public uint Flags;
    }
}
