/*
 * Greenshot - a free and open source screenshot tool
 * Copyright (C) 2007-2026 Thomas Braun, Jens Klingen, Robin Krom
 * 
 * For more information see: https://getgreenshot.org/
 * The Greenshot project is hosted on GitHub https://github.com/greenshot/greenshot
 * 
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Runtime.InteropServices;
using log4net;

namespace Greenshot.Base.Native.DirectX;

/// <summary>
/// Hands a Direct3D 11 texture to WPF without copying it through the CPU: the texture is created as a shared resource on the Direct3D 11
/// device, and opened as a Direct3D 9Ex surface, which is what WPF's D3DImage takes. Raw vtable calls like <see cref="HdrToneMapper"/>:
/// the few methods needed don't justify the full interface declarations.
/// </summary>
internal static class SharedFrameInterop
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(SharedFrameInterop));

    internal const int DXGI_FORMAT_B8G8R8A8_UNORM = 87;
    private const int D3D11_BIND_RENDER_TARGET = 0x20;
    private const int D3D11_BIND_SHADER_RESOURCE = 0x8;
    private const int D3D11_RESOURCE_MISC_SHARED = 0x2;

    private static readonly Guid IID_IDXGIResource = new Guid("035f3ab4-482e-4e50-b41f-8a7f8bd8960b");
    // IUnknown (3), IDXGIObject (4), IDXGIDeviceSubObject (1), then GetSharedHandle
    private const int VT_IDXGIResource_GetSharedHandle = 8;
    // IUnknown (3), ID3D11DeviceChild (4), then the 104 methods of ID3D11DeviceContext before Flush
    private const int VT_ID3D11DeviceContext_Flush = 111;
    private static readonly Guid IID_IDXGISurface2 = new Guid("aba496dd-b617-4cb8-a866-bc44d7eb1fa2");
    private static readonly Guid IID_ID3D11Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    // IUnknown (3), IDXGIObject (4), IDXGIDeviceSubObject (1), IDXGISurface (3), IDXGISurface1 (2), then GetResource
    private const int VT_IDXGISurface2_GetResource = 13;
    // IUnknown (3), then the first method of ID3D11DeviceChild
    private const int VT_ID3D11DeviceChild_GetDevice = 3;
    // IUnknown (3), then the 37 methods of ID3D11Device before GetImmediateContext
    private const int VT_ID3D11Device_GetImmediateContext = 40;

    private const uint D3D_SDK_VERSION = 32;
    private const int D3DDEVTYPE_HAL = 1;
    private const uint D3DCREATE_FPU_PRESERVE = 0x2;
    private const uint D3DCREATE_MULTITHREADED = 0x4;
    private const uint D3DCREATE_SOFTWARE_VERTEXPROCESSING = 0x20;
    private const uint D3DCREATE_HARDWARE_VERTEXPROCESSING = 0x40;
    private const int D3DSWAPEFFECT_DISCARD = 1;
    private const uint D3DUSAGE_RENDERTARGET = 1;
    private const int D3DFMT_A8R8G8B8 = 21;
    private const int D3DPOOL_DEFAULT = 0;
    // IDirect3D9 (17 after IUnknown) + GetAdapterModeCountEx, EnumAdapterModesEx, GetAdapterDisplayModeEx
    private const int VT_IDirect3D9Ex_CreateDeviceEx = 20;
    private const int VT_IDirect3DDevice9_CreateTexture = 23;
    private const int VT_IDirect3DTexture9_GetSurfaceLevel = 18;

    [StructLayout(LayoutKind.Sequential)]
    private struct D3DPRESENT_PARAMETERS
    {
        public uint BackBufferWidth;
        public uint BackBufferHeight;
        public int BackBufferFormat;
        public uint BackBufferCount;
        public int MultiSampleType;
        public uint MultiSampleQuality;
        public int SwapEffect;
        public IntPtr hDeviceWindow;
        public int Windowed;
        public int EnableAutoDepthStencil;
        public int AutoDepthStencilFormat;
        public uint Flags;
        public uint FullScreen_RefreshRateInHz;
        public uint PresentationInterval;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetSharedHandleDelegate(IntPtr self, out IntPtr sharedHandle);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void FlushDelegate(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetResourceDelegate(IntPtr self, ref Guid riid, out IntPtr parentResource, out uint subresourceIndex);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void GetDeviceDelegate(IntPtr self, out IntPtr device);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void GetImmediateContextDelegate(IntPtr self, out IntPtr context);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateDeviceExDelegate(IntPtr self, uint adapter, int deviceType, IntPtr focusWindow, uint behaviorFlags,
        ref D3DPRESENT_PARAMETERS presentationParameters, IntPtr fullscreenDisplayMode, out IntPtr device);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateTextureDelegate(IntPtr self, uint width, uint height, uint levels, uint usage, int format, int pool, out IntPtr texture, ref IntPtr sharedHandle);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetSurfaceLevelDelegate(IntPtr self, uint level, out IntPtr surface);

    [DllImport("d3d9.dll")]
    private static extern int Direct3DCreate9Ex(uint sdkVersion, out IntPtr direct3D9Ex);

    /// <summary>
    /// Create a texture on the Direct3D 11 device which a Direct3D 9Ex device can open (see <see cref="OpenSharedSurface"/>)
    /// </summary>
    /// <param name="device">The Direct3D 11 device</param>
    /// <param name="width">Width in pixels</param>
    /// <param name="height">Height in pixels</param>
    /// <param name="sharedHandle">The handle to open it with</param>
    /// <returns>The texture (B8G8R8A8_UNORM), released by the caller with Marshal.ReleaseComObject</returns>
    internal static ID3D11Texture2D CreateSharedTexture(ID3D11Device device, int width, int height, out IntPtr sharedHandle)
    {
        var desc = new D3D11_TEXTURE2D_DESC
        {
            Width = width,
            Height = height,
            MipLevels = 1,
            ArraySize = 1,
            Format = DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
            Usage = D3D11_USAGE.D3D11_USAGE_DEFAULT,
            BindFlags = D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE,
            CPUAccessFlags = 0,
            MiscFlags = D3D11_RESOURCE_MISC_SHARED
        };
        device.CreateTexture2D(ref desc, IntPtr.Zero, out var texture);
        try
        {
            IntPtr resource = QueryInterface(texture, IID_IDXGIResource);
            try
            {
                int hr = GetVtableDelegate<GetSharedHandleDelegate>(resource, VT_IDXGIResource_GetSharedHandle)(resource, out sharedHandle);
                Marshal.ThrowExceptionForHR(hr);
            }
            finally
            {
                Marshal.Release(resource);
            }
            return texture;
        }
        catch
        {
            Marshal.ReleaseComObject(texture);
            throw;
        }
    }

    /// <summary>
    /// Let the GPU run what the context recorded: another device (WPF's) reads the shared texture next
    /// </summary>
    internal static void Flush(ID3D11DeviceContext context)
    {
        IntPtr pContext = Marshal.GetComInterfaceForObject(context, typeof(ID3D11DeviceContext));
        try
        {
            GetVtableDelegate<FlushDelegate>(pContext, VT_ID3D11DeviceContext_Flush)(pContext);
        }
        finally
        {
            Marshal.Release(pContext);
        }
    }

    /// <summary>
    /// Create a Direct3D 9Ex device for opening shared textures, multithreaded (WPF renders on its own thread)
    /// </summary>
    /// <param name="window">A window for the device, it never presents to it (e.g. the desktop window)</param>
    /// <returns>IDirect3DDevice9Ex pointer, release with Marshal.Release</returns>
    internal static IntPtr CreateDirect3D9ExDevice(IntPtr window)
    {
        int hr = Direct3DCreate9Ex(D3D_SDK_VERSION, out IntPtr d3d9);
        Marshal.ThrowExceptionForHR(hr);
        try
        {
            var parameters = new D3DPRESENT_PARAMETERS
            {
                BackBufferWidth = 1,
                BackBufferHeight = 1,
                Windowed = 1,
                SwapEffect = D3DSWAPEFFECT_DISCARD,
                hDeviceWindow = window
            };
            var createDevice = GetVtableDelegate<CreateDeviceExDelegate>(d3d9, VT_IDirect3D9Ex_CreateDeviceEx);
            hr = createDevice(d3d9, 0, D3DDEVTYPE_HAL, window, D3DCREATE_HARDWARE_VERTEXPROCESSING | D3DCREATE_MULTITHREADED | D3DCREATE_FPU_PRESERVE,
                ref parameters, IntPtr.Zero, out IntPtr device);
            if (hr < 0)
            {
                Log.Info($"Creating the Direct3D 9Ex device with hardware vertex processing failed (0x{hr:X8}), trying software vertex processing.");
                hr = createDevice(d3d9, 0, D3DDEVTYPE_HAL, window, D3DCREATE_SOFTWARE_VERTEXPROCESSING | D3DCREATE_MULTITHREADED | D3DCREATE_FPU_PRESERVE,
                    ref parameters, IntPtr.Zero, out device);
            }
            Marshal.ThrowExceptionForHR(hr);
            return device;
        }
        finally
        {
            Marshal.Release(d3d9);
        }
    }

    /// <summary>
    /// Open a texture of <see cref="CreateSharedTexture"/> on the Direct3D 9Ex device, as the surface which D3DImage.SetBackBuffer takes
    /// </summary>
    /// <param name="device9Ex">IDirect3DDevice9Ex pointer</param>
    /// <param name="sharedHandle">The handle of the shared texture</param>
    /// <param name="width">Width of the texture</param>
    /// <param name="height">Height of the texture</param>
    /// <returns>IDirect3DSurface9 pointer, release with Marshal.Release</returns>
    internal static IntPtr OpenSharedSurface(IntPtr device9Ex, IntPtr sharedHandle, int width, int height)
    {
        IntPtr handle = sharedHandle;
        int hr = GetVtableDelegate<CreateTextureDelegate>(device9Ex, VT_IDirect3DDevice9_CreateTexture)(device9Ex, (uint)width, (uint)height, 1,
            D3DUSAGE_RENDERTARGET, D3DFMT_A8R8G8B8, D3DPOOL_DEFAULT, out IntPtr texture, ref handle);
        Marshal.ThrowExceptionForHR(hr);
        try
        {
            hr = GetVtableDelegate<GetSurfaceLevelDelegate>(texture, VT_IDirect3DTexture9_GetSurfaceLevel)(texture, 0, out IntPtr surface);
            Marshal.ThrowExceptionForHR(hr);
            return surface;
        }
        finally
        {
            // The surface keeps the texture
            Marshal.Release(texture);
        }
    }

    /// <summary>
    /// The texture behind a Direct3D surface of Windows.Media (a video frame which is on the graphics card), and which part of it
    /// the frame is: video frames are often slices of one texture array.
    /// </summary>
    /// <param name="access">The surface, as IDirect3DDxgiInterfaceAccess</param>
    /// <param name="subresource">The index of the frame in the texture</param>
    /// <returns>The texture, released by the caller with Marshal.ReleaseComObject</returns>
    internal static ID3D11Texture2D GetSurfaceTexture(IDirect3DDxgiInterfaceAccess access, out uint subresource)
    {
        var surfaceIid = IID_IDXGISurface2;
        IntPtr surface = access.GetInterface(ref surfaceIid);
        try
        {
            var textureIid = IID_ID3D11Texture2D;
            int hr = GetVtableDelegate<GetResourceDelegate>(surface, VT_IDXGISurface2_GetResource)(surface, ref textureIid, out IntPtr texture, out subresource);
            Marshal.ThrowExceptionForHR(hr);
            try
            {
                return (ID3D11Texture2D)Marshal.GetObjectForIUnknown(texture);
            }
            finally
            {
                Marshal.Release(texture);
            }
        }
        finally
        {
            Marshal.Release(surface);
        }
    }

    /// <summary>
    /// The device a texture belongs to, as a pointer
    /// </summary>
    /// <returns>ID3D11Device pointer, release it with Marshal.Release</returns>
    internal static IntPtr GetDevicePointer(ID3D11Texture2D texture)
    {
        IntPtr pTexture = Marshal.GetComInterfaceForObject(texture, typeof(ID3D11Texture2D));
        try
        {
            GetVtableDelegate<GetDeviceDelegate>(pTexture, VT_ID3D11DeviceChild_GetDevice)(pTexture, out IntPtr device);
            return device;
        }
        finally
        {
            Marshal.Release(pTexture);
        }
    }

    /// <summary>
    /// The device and its immediate context for a device pointer
    /// </summary>
    /// <param name="devicePointer">ID3D11Device pointer, it stays with the caller</param>
    /// <param name="device">The device, released by the caller with Marshal.ReleaseComObject</param>
    /// <param name="context">The immediate context, released by the caller with Marshal.ReleaseComObject</param>
    internal static void GetDevice(IntPtr devicePointer, out ID3D11Device device, out ID3D11DeviceContext context)
    {
        GetVtableDelegate<GetImmediateContextDelegate>(devicePointer, VT_ID3D11Device_GetImmediateContext)(devicePointer, out IntPtr pContext);
        try
        {
            device = (ID3D11Device)Marshal.GetObjectForIUnknown(devicePointer);
            context = (ID3D11DeviceContext)Marshal.GetObjectForIUnknown(pContext);
        }
        finally
        {
            Marshal.Release(pContext);
        }
    }

    private static IntPtr QueryInterface(object comObject, Guid iid)
    {
        IntPtr pUnknown = Marshal.GetIUnknownForObject(comObject);
        try
        {
            int hr = Marshal.QueryInterface(pUnknown, ref iid, out IntPtr pInterface);
            Marshal.ThrowExceptionForHR(hr);
            return pInterface;
        }
        finally
        {
            Marshal.Release(pUnknown);
        }
    }

    private static unsafe T GetVtableDelegate<T>(IntPtr comObject, int slot) where T : Delegate
    {
        IntPtr vtable = *(IntPtr*)comObject;
        IntPtr method = *((IntPtr*)vtable + slot);
        return Marshal.GetDelegateForFunctionPointer<T>(method);
    }
}
