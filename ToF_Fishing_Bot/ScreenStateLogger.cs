// Adapté de https://stackoverflow.com/a/44871508/1862452
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using SharpDX;
using SharpDX.Direct3D11;
using SharpDX.DXGI;

namespace ToF_Fishing_Bot;

public sealed class ScreenStateLogger
{
    volatile bool running;
    public event EventHandler<Bitmap>? ScreenRefreshed;
    public event Action<Exception>? Failed;

    public void Start()
    {
        running = true;
        Task.Run(() =>
        {
            try { Capture(); }
            catch (Exception ex) { if (running) Failed?.Invoke(ex); }
        });
    }

    public void Stop() => running = false;

    void Capture()
    {
        using var factory = new Factory1();
        for (int i = 0; i < factory.GetAdapterCount1(); i++)
        {
            using var adapter = factory.GetAdapter1(i);
            for (int j = 0; j < adapter.GetOutputCount(); j++)
            {
                using var output = adapter.GetOutput(j);
                var bounds = output.Description.DesktopBounds;
                if (!output.Description.IsAttachedToDesktop || bounds.Left != 0 || bounds.Top != 0) continue;
                using var device = new SharpDX.Direct3D11.Device(adapter);
                using var source = output.QueryInterface<Output1>();
                using var duplicate = source.DuplicateOutput(device);
                using var texture = new Texture2D(device, new Texture2DDescription
                {
                    CpuAccessFlags = CpuAccessFlags.Read, Format = Format.B8G8R8A8_UNorm,
                    Width = bounds.Right, Height = bounds.Bottom, MipLevels = 1, ArraySize = 1,
                    SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Staging
                });
                using var bitmap = new Bitmap(bounds.Right, bounds.Bottom, PixelFormat.Format32bppArgb);
                while (running)
                {
                    var result = duplicate.TryAcquireNextFrame(50, out _, out var resource);
                    if (result.Code == SharpDX.DXGI.ResultCode.WaitTimeout.Result.Code) continue;
                    result.CheckError();
                    try
                    {
                        using (resource)
                        using (var frame = resource.QueryInterface<Texture2D>())
                            device.ImmediateContext.CopyResource(frame, texture);
                        Copy(device.ImmediateContext, texture, bitmap);
                    }
                    finally { duplicate.ReleaseFrame(); }
                    if (running) ScreenRefreshed?.Invoke(this, bitmap);
                }
                return;
            }
        }
        throw new InvalidOperationException("Écran principal introuvable.");
    }

    static void Copy(DeviceContext context, Texture2D texture, Bitmap bitmap)
    {
        var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try
        {
            var map = context.MapSubresource(texture, 0, MapMode.Read, SharpDX.Direct3D11.MapFlags.None);
            try
            {
                for (int y = 0; y < bitmap.Height; y++)
                    Utilities.CopyMemory(data.Scan0 + y * data.Stride, map.DataPointer + y * map.RowPitch, bitmap.Width * 4);
            }
            finally { context.UnmapSubresource(texture, 0); }
        }
        finally { bitmap.UnlockBits(data); }
    }
}
