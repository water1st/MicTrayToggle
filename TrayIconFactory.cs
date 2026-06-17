using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MicTrayToggle;

internal static class TrayIconFactory
{
    public static Icon Create(MicrophoneStatus status)
    {
        Size size = SystemInformation.SmallIconSize;
        int width = Math.Max(size.Width, 16);
        int height = Math.Max(size.Height, 16);

        using Bitmap bitmap = new(width, height, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.Transparent);

        Color accent = status switch
        {
            MicrophoneStatus.On => Color.FromArgb(34, 151, 84),
            MicrophoneStatus.Off => Color.FromArgb(202, 48, 48),
            _ => Color.FromArgb(103, 112, 123)
        };

        float scale = Math.Min(width, height) / 16f;
        using SolidBrush accentBrush = new(accent);
        using SolidBrush whiteBrush = new(Color.White);
        using Pen whitePen = new(Color.White, Math.Max(1.4f, 1.7f * scale));
        using Pen slashPen = new(Color.White, Math.Max(1.8f, 2.1f * scale));

        graphics.FillEllipse(accentBrush, 0.5f * scale, 0.5f * scale, width - scale, height - scale);

        RectangleF capsule = new(6f * scale, 3f * scale, 4f * scale, 7f * scale);
        graphics.FillRoundedRectangle(whiteBrush, capsule, 2f * scale);
        graphics.DrawLine(whitePen, 8f * scale, 10f * scale, 8f * scale, 12.4f * scale);
        graphics.DrawLine(whitePen, 5.7f * scale, 12.5f * scale, 10.3f * scale, 12.5f * scale);
        graphics.DrawArc(whitePen, 4.6f * scale, 6.7f * scale, 6.8f * scale, 5.3f * scale, 0, 180);

        if (status == MicrophoneStatus.Off)
        {
            graphics.DrawLine(slashPen, 4.2f * scale, 12.2f * scale, 11.8f * scale, 3.8f * scale);
        }

        IntPtr handle = bitmap.GetHicon();
        try
        {
            using Icon icon = Icon.FromHandle(handle);
            return (Icon)icon.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
