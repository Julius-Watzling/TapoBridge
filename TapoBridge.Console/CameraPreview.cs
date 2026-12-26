using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.ExceptionServices;
using OpenCvSharp;
using System.Windows.Forms;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace TapoBridge;

internal static class CameraPreview
{
    // WinForms requires an STA thread. The capture is read only by the worker.
    public static bool Show(VideoCapture capture)
    {
        bool disconnected = false;
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var window = new PreviewWindow();
                disconnected = window.Run(capture);
            }
            catch (Exception ex)
            {
                error = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
        return disconnected;
    }

    internal static unsafe Bitmap ToBitmap(Mat frame)
    {
        using var converted = new Mat();
        Mat bgr = frame;
        if (frame.Type() == MatType.CV_8UC1)
        {
            Cv2.CvtColor(frame, converted, ColorConversionCodes.GRAY2BGR);
            bgr = converted;
        }
        else if (frame.Type() == MatType.CV_8UC4)
        {
            Cv2.CvtColor(frame, converted, ColorConversionCodes.BGRA2BGR);
            bgr = converted;
        }
        else if (frame.Type() != MatType.CV_8UC3)
        {
            throw new NotSupportedException($"Unsupported camera frame type: {frame.Type()}");
        }

        var bitmap = new Bitmap(bgr.Cols, bgr.Rows, PixelFormat.Format24bppRgb);
        try
        {
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                int rowBytes = checked(bgr.Cols * 3);
                int rows = bgr.Rows;
                for (int y = 0; y < rows; y++)
                {
                    Buffer.MemoryCopy((void*)bgr.Ptr(y), (byte*)data.Scan0 + y * data.Stride,
                        Math.Abs(data.Stride), rowBytes);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private sealed class PreviewWindow : Form
    {
        private readonly PreviewCanvas canvas = new() { Dock = DockStyle.Fill };
        private readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
        private readonly object gate = new();
        private Bitmap? pending;
        private Size lastSourceSize;
        private Task<bool>? reader;

        public PreviewWindow()
        {
            Text = "TapoBridge Camera Preview";
            StartPosition = FormStartPosition.Manual;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Left + area.Width / 4, area.Top + area.Height / 4);
            ClientSize = new Size(640, 360);
            KeyPreview = true;
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                    Close();
            };
            Controls.Add(canvas);
        }

        public bool Run(VideoCapture capture)
        {
            using var stop = new CancellationTokenSource();
            reader = Task.Run(() => ReadFrames(capture, stop.Token));
            timer.Tick += (_, _) => DisplayLatest();
            timer.Start();
            try
            {
                Application.Run(this);
            }
            finally
            {
                timer.Stop();
                stop.Cancel();
                try
                {
                    reader.GetAwaiter().GetResult();
                }
                finally
                {
                    lock (gate)
                    {
                        pending?.Dispose();
                        pending = null;
                    }
                    timer.Dispose();
                }
            }
            return reader.GetAwaiter().GetResult();
        }

        private bool ReadFrames(VideoCapture capture, CancellationToken stop)
        {
            using var frame = new Mat();
            while (!stop.IsCancellationRequested)
            {
                if (!capture.Read(frame) || frame.Empty())
                    return !stop.IsCancellationRequested;

                var bitmap = ToBitmap(frame);
                lock (gate)
                {
                    pending?.Dispose();
                    pending = bitmap;
                }
            }
            return false;
        }

        private void DisplayLatest()
        {
            Bitmap? next;
            lock (gate)
            {
                next = pending;
                pending = null;
            }
            if (next is not null)
            {
                if (next.Size != lastSourceSize)
                {
                    lastSourceSize = next.Size;
                    var area = Screen.FromControl(this).WorkingArea;
                    var border = new Size(Width - ClientSize.Width, Height - ClientSize.Height);
                    var limit = new Size(Math.Max(1, area.Width - border.Width - 32),
                                         Math.Max(1, area.Height - border.Height - 32));
                    var fitted = PreviewLayout.Fit(next.Size, limit, allowUpscale: false);
                    WindowState = FormWindowState.Normal;
                    ClientSize = fitted.Size;
                    Location = new Point(area.Left + (area.Width - Width) / 2,
                                         area.Top + (area.Height - Height) / 2);
                }
                canvas.SetImage(next);
            }
            if (reader?.IsCompleted == true)
                Close();
        }
    }

    internal sealed class PreviewCanvas : Control
    {
        private Bitmap? image;

        public PreviewCanvas()
        {
            DoubleBuffered = true;
            BackColor = Color.Black;
            ResizeRedraw = true;
        }

        public void SetImage(Bitmap next)
        {
            var previous = image;
            image = next;
            previous?.Dispose();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (image is null)
                return;
            var destination = PreviewLayout.Fit(image.Size, ClientSize);
            if (destination.IsEmpty)
                return;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            e.Graphics.DrawImage(image, destination);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                image?.Dispose();
            base.Dispose(disposing);
        }
    }
}
