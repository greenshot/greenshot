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
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using Greenshot.Base.Hdr;
using Greenshot.Base.Native;
using Greenshot.Base.Native.DirectX;
using Xunit;

namespace Greenshot.Tests.Core;

/// <summary>
/// The HDR tone mapping (Direct2D HdrToneMap and WhiteLevelAdjustment) with known scRGB values on the WARP device:
/// no GPU or HDR monitor needed. scRGB 1.0 is 80 nits, with an SDR white level of 200 nits SDR white is 2.5.
/// </summary>
public class HdrToneMapperTests
{
    private const float SdrWhiteNits = 200f;
    private const float SdrWhite = SdrWhiteNits / 80f;

    // The linear value of sRGB 128
    private static readonly float Grey128 = (float)Math.Pow((128 / 255.0 + 0.055) / 1.055, 2.4);

    [Fact]
    public void SdrOnly_KeepsEveryColor()
    {
        using var bitmap = ToneMapOnWarp(SdrWhiteNits, 1000f,
            Rgba(SdrWhite, SdrWhite, SdrWhite),
            Rgba(Grey128 * SdrWhite, Grey128 * SdrWhite, Grey128 * SdrWhite),
            Rgba(0, 0, 0),
            Rgba(SdrWhite, 0, 0));

        Assert.Equal(Color.FromArgb(255, 255, 255, 255), bitmap.GetPixel(0, 0));
        Assert.InRange(bitmap.GetPixel(1, 0).R, 127, 129);
        Assert.Equal(Color.FromArgb(255, 0, 0, 0), bitmap.GetPixel(2, 0));
        Assert.Equal(Color.FromArgb(255, 255, 0, 0), bitmap.GetPixel(3, 0));
    }

    [Fact]
    public void MostlyHighlights_AreScaledWithTheirHue()
    {
        // Half of the frame is an orange highlight at 4 x SDR white: it becomes the white level, SDR white becomes grey
        using var bitmap = ToneMapOnWarp(SdrWhiteNits, 1000f,
            Rgba(SdrWhite, SdrWhite, SdrWhite),
            Rgba(4 * SdrWhite, 2 * SdrWhite, 0));

        Assert.InRange(bitmap.GetPixel(0, 0).R, 130, 145);
        var highlight = bitmap.GetPixel(1, 0);
        // Orange stays orange: not cut to yellow per channel
        Assert.InRange(highlight.R, 250, 255);
        Assert.InRange(highlight.G, 180, 196);
        Assert.InRange(highlight.B, 0, 5);
    }

    [Theory]
    [InlineData(800f, 0.5f, 800f)] // mostly highlights: the brightest pixel becomes white
    [InlineData(2000f, 0.5f, 1000f)] // brighter than the display: the display's peak becomes white
    [InlineData(800f, 0.01f, SdrWhiteNits)] // a small highlight on an SDR desktop: SDR white stays white
    [InlineData(SdrWhiteNits, 0.5f, SdrWhiteNits)] // SDR only
    [InlineData(800f, 0.06f, 500f)] // in between
    public void WhiteLevel_FollowsTheHighlights(float peakInNits, float highlightShare, float expectedWhiteLevel)
    {
        Assert.Equal(expectedWhiteLevel, HdrContent.WhiteLevelInNits(SdrWhiteNits, 1000f, peakInNits, highlightShare), 1);
    }

    [Fact]
    public void ImplausibleDisplayPeak_IsIgnored()
    {
        Assert.Equal(800f, HdrContent.WhiteLevelInNits(SdrWhiteNits, 100f, 800f, 0.5f), 1);
    }

    [Fact]
    public void BrighterInput_IsNeverDarker()
    {
        var values = new[] { 0f, 0.1f, 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 5f };
        using var bitmap = ToneMapOnWarp(SdrWhiteNits, 1000f, values.Select(value => Rgba(value * SdrWhite, value * SdrWhite, value * SdrWhite)).ToArray());

        Assert.Equal(0, bitmap.GetPixel(0, 0).R);
        for (int x = 1; x < values.Length; x++)
        {
            Assert.True(bitmap.GetPixel(x, 0).R >= bitmap.GetPixel(x - 1, 0).R, $"{values[x]} x SDR white became darker than {values[x - 1]} x SDR white");
        }
    }

    [Fact]
    public void SingleBrightPixel_IsThePeak()
    {
        // A thin bright line or a small light: one pixel, in an odd column, must set the peak or it is cut off
        var pixels = Enumerable.Range(0, 9).Select(x => x == 5 ? Rgba(8 * SdrWhite, 8 * SdrWhite, 8 * SdrWhite) : Rgba(SdrWhite, SdrWhite, SdrWhite)).ToArray();
        var (peakInNits, highlightShare) = OnWarp(pixels, (texture, device, context) => HdrContent.Measure(texture, device, context, SdrWhiteNits, new Rectangle(0, 0, 9, 1)));

        Assert.Equal(8 * SdrWhiteNits, peakInNits, 1);
        Assert.Equal(1 / 9f, highlightShare, 3);
    }

    [Fact]
    public void Measure_OnlyTheArea()
    {
        // The highlight is outside the selected area: the area has none
        var pixels = Enumerable.Range(0, 9).Select(x => x == 1 ? Rgba(8 * SdrWhite, 8 * SdrWhite, 8 * SdrWhite) : Rgba(SdrWhite / 2, SdrWhite / 2, SdrWhite / 2)).ToArray();

        var (peakInNits, highlightShare) = OnWarp(pixels, (texture, device, context) => HdrContent.Measure(texture, device, context, SdrWhiteNits, new Rectangle(3, 0, 20, 1)));

        Assert.Equal(SdrWhiteNits / 2, peakInNits, 1);
        Assert.Equal(0f, highlightShare);
    }

    [Fact]
    public void Measure_OfTheHdrImage_IsTheMeasureOfTheTexture()
    {
        var pixels = Enumerable.Range(0, 9).Select(x => x % 3 == 0 ? Rgba(4 * SdrWhite, 2 * SdrWhite, SdrWhite) : Rgba(SdrWhite, SdrWhite, SdrWhite)).ToArray();

        var (fromTexture, fromImage) = OnWarp(pixels, (texture, device, context) =>
        {
            var area = new Rectangle(2, 0, 6, 1);
            using var hdrImage = WindowsGraphicsCaptureInterop.ReadHdrImage(texture, device, context, area, SdrWhiteNits, 400);
            return (HdrContent.Measure(texture, device, context, SdrWhiteNits, area), HdrContent.Measure(hdrImage, SdrWhiteNits));
        });

        Assert.Equal(fromTexture.PeakInNits, fromImage.PeakInNits, 1);
        Assert.Equal(fromTexture.HighlightShare, fromImage.HighlightShare, 4);
    }

    [Fact]
    public void ToneMapOfAnArea_IsThatPartOfTheWholeToneMap()
    {
        // Without highlights both use SDR white as white
        var pixels = Enumerable.Range(0, 9).Select(x => Rgba(x / 9f * SdrWhite, (9 - x) / 9f * SdrWhite, SdrWhite / 2)).ToArray();

        var (whole, part) = OnWarp(pixels, (texture, device, context) =>
        {
            var wholeBitmap = WindowsGraphicsCaptureInterop.ToneMapHdrTextureToBitmap(texture, device, context, SdrWhiteNits, 400);
            var sdrTexture = WindowsGraphicsCaptureInterop.ToneMapHdrTexture(texture, device, context, new Rectangle(3, 0, 4, 1), SdrWhiteNits, 400, null);
            try
            {
                return (wholeBitmap, WindowsGraphicsCaptureInterop.TransformTextureToBitmap(sdrTexture, device, context));
            }
            finally
            {
                Marshal.ReleaseComObject(sdrTexture);
            }
        });
        using (whole)
        using (part)
        {
            Assert.Equal(4, part.Width);
            for (int x = 0; x < 4; x++)
            {
                Assert.Equal(whole.GetPixel(x + 3, 0), part.GetPixel(x, 0));
            }
        }
    }

    [Fact]
    public void CopyTextureToBitmap_OnlyThePart_AtTheTargetLocation()
    {
        var pixels = Enumerable.Range(0, 9).Select(x => Rgba(x / 9f * SdrWhite, 0, 0)).ToArray();

        var (whole, target) = OnWarp(pixels, (texture, device, context) =>
        {
            var wholeBitmap = WindowsGraphicsCaptureInterop.ToneMapHdrTextureToBitmap(texture, device, context, SdrWhiteNits, 400);
            var sdrTexture = WindowsGraphicsCaptureInterop.ToneMapHdrTexture(texture, device, context, new Rectangle(0, 0, 9, 1), SdrWhiteNits, 400, null);
            try
            {
                var targetBitmap = new Bitmap(6, 1, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                WindowsGraphicsCaptureInterop.CopyTextureToBitmap(sdrTexture, device, context, new Rectangle(5, 0, 3, 1), targetBitmap, new Point(2, 0));
                return (wholeBitmap, targetBitmap);
            }
            finally
            {
                Marshal.ReleaseComObject(sdrTexture);
            }
        });
        using (whole)
        using (target)
        {
            for (int x = 0; x < 3; x++)
            {
                Assert.Equal(whole.GetPixel(x + 5, 0), target.GetPixel(x + 2, 0));
            }
        }
    }

    [Fact]
    public void ToneMapInto_ReusedTargetAndSharedTexture_LikeANewTexture()
    {
        // The way of a live capture: one target for every frame, copied into the texture which WPF opens
        var pixels = Enumerable.Range(0, 9).Select(x => Rgba(x / 3f * SdrWhite, x / 9f * SdrWhite, 0)).ToArray();

        var (expected, shared) = OnWarp(pixels, (texture, device, context) =>
        {
            var expectedBitmap = WindowsGraphicsCaptureInterop.ToneMapHdrTextureToBitmap(texture, device, context, SdrWhiteNits, 400);
            var (peakInNits, highlightShare) = HdrContent.Measure(texture, device, context, SdrWhiteNits, new Rectangle(0, 0, 9, 1));
            float whiteLevel = HdrContent.WhiteLevelInNits(SdrWhiteNits, 400, peakInNits, highlightShare);
            var sdrTarget = HdrToneMapper.CreateSdrTarget(device, 9, 1);
            var sharedTexture = SharedFrameInterop.CreateSharedTexture(device, 9, 1, out var sharedHandle);
            try
            {
                Assert.NotEqual(IntPtr.Zero, sharedHandle);
                using var toneMapper = new HdrToneMapper(device);
                // Twice into the same target, as for two frames
                toneMapper.ToneMapInto(texture, sdrTarget, whiteLevel, peakInNits, new Rectangle(0, 0, 9, 1));
                toneMapper.ToneMapInto(texture, sdrTarget, whiteLevel, peakInNits, new Rectangle(0, 0, 9, 1));
                context.CopyResource(sharedTexture, sdrTarget);
                SharedFrameInterop.Flush(context);
                return (expectedBitmap, WindowsGraphicsCaptureInterop.TransformTextureToBitmap(sharedTexture, device, context));
            }
            finally
            {
                Marshal.ReleaseComObject(sharedTexture);
                Marshal.ReleaseComObject(sdrTarget);
            }
        });
        using (expected)
        using (shared)
        {
            for (int x = 0; x < 9; x++)
            {
                Assert.Equal(expected.GetPixel(x, 0), shared.GetPixel(x, 0));
            }
        }
    }

    [Fact]
    public void UnknownDisplayPeak_StillToneMaps()
    {
        using var bitmap = ToneMapOnWarp(SdrWhiteNits, 0, Rgba(SdrWhite, SdrWhite, SdrWhite), Rgba(10 * SdrWhite, 10 * SdrWhite, 10 * SdrWhite));

        Assert.True(bitmap.GetPixel(1, 0).R >= bitmap.GetPixel(0, 0).R);
    }

    /// <summary>
    /// The way a captured frame goes: FP16 texture, Direct2D effects, 8-bit texture, bitmap
    /// </summary>
    private static Bitmap ToneMapOnWarp(float sdrWhiteLevelInNits, float displayPeakInNits, params float[][] pixels)
    {
        return OnWarp(pixels, (texture, device, context) => WindowsGraphicsCaptureInterop.ToneMapHdrTextureToBitmap(texture, device, context, sdrWhiteLevelInNits, displayPeakInNits));
    }

    /// <summary>
    /// Calls the function with a one row FP16 texture of the pixels on the WARP device
    /// </summary>
    private static T OnWarp<T>(float[][] pixels, Func<ID3D11Texture2D, ID3D11Device, ID3D11DeviceContext, T> function)
    {
        int hr = WindowsGraphicsCaptureInterop.CreateD3D11Device(WindowsGraphicsCaptureInterop.WarpDriverType, out var device, out var context);
        Assert.Equal(0, hr);
        var halfs = ToHalfs(pixels);
        var handle = GCHandle.Alloc(halfs, GCHandleType.Pinned);
        var initialData = new D3D11_SUBRESOURCE_DATA { SysMem = handle.AddrOfPinnedObject(), SysMemPitch = pixels.Length * 8 };
        var initialDataHandle = GCHandle.Alloc(initialData, GCHandleType.Pinned);
        ID3D11Texture2D texture = null;
        try
        {
            var desc = new D3D11_TEXTURE2D_DESC
            {
                Width = pixels.Length,
                Height = 1,
                MipLevels = 1,
                ArraySize = 1,
                Format = 10, // DXGI_FORMAT_R16G16B16A16_FLOAT
                SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                Usage = D3D11_USAGE.D3D11_USAGE_DEFAULT,
                BindFlags = 0x8, // D3D11_BIND_SHADER_RESOURCE
                CPUAccessFlags = 0,
                MiscFlags = 0
            };
            device.CreateTexture2D(ref desc, initialDataHandle.AddrOfPinnedObject(), out texture);
            return function(texture, device, context);
        }
        finally
        {
            if (texture != null) Marshal.ReleaseComObject(texture);
            initialDataHandle.Free();
            handle.Free();
            Marshal.ReleaseComObject(context);
            Marshal.ReleaseComObject(device);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3D11_SUBRESOURCE_DATA
    {
        public IntPtr SysMem;
        public int SysMemPitch;
        public int SysMemSlicePitch;
    }

    private static float[] Rgba(float r, float g, float b, float a = 1) => new[] { r, g, b, a };

    private static ushort[] ToHalfs(params float[][] pixels)
    {
        var halfs = new ushort[pixels.Length * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            for (int channel = 0; channel < 4; channel++)
            {
                halfs[i * 4 + channel] = ToHalf(pixels[i][channel]);
            }
        }
        return halfs;
    }

    /// <summary>
    /// Float to IEEE 754 half, rounded, good enough for the test values (no subnormals)
    /// </summary>
    private static ushort ToHalf(float value)
    {
        uint bits = BitConverter.ToUInt32(BitConverter.GetBytes(value), 0);
        uint sign = (bits >> 16) & 0x8000u;
        if (float.IsNaN(value))
        {
            return (ushort)(sign | 0x7E00u);
        }
        int exponent = (int)((bits >> 23) & 0xFF) - 127 + 15;
        uint mantissa = bits & 0x7FFFFFu;
        if (exponent <= 0)
        {
            return (ushort)sign;
        }
        if (exponent >= 31)
        {
            return (ushort)(sign | 0x7C00u);
        }
        uint half = sign | ((uint)exponent << 10) | (mantissa >> 13);
        if ((mantissa & 0x1000u) != 0)
        {
            half++;
        }
        return (ushort)half;
    }
}
