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
    public static bool Show(
        VideoCapture capture,
        Func<float, float, Task>? moveCamera = null,
        Func<Task>? stopCamera = null,
        string controlStatus = "PTZ unavailable")
    {
        bool disconnected = false;
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var window = new PreviewWindow(moveCamera, stopCamera, controlStatus);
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
        private readonly Button upButton;
        private readonly Button leftButton;
        private readonly Button rightButton;
        private readonly Button downButton;
        private readonly Label centerPoint;
        private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
        private readonly System.Windows.Forms.Timer movementTimer = new() { Interval = 250 };
        private readonly object gate = new();
        private readonly Func<float, float, Task>? moveCamera;
        private readonly Func<Task>? stopCamera;
        private readonly HashSet<Keys> pressedDirections = new();
        private Bitmap? pending;
        private Size lastSourceSize;
        private Task<bool>? reader;
        private bool movementRequestPending;
        private bool movementUpdateQueued;
        private bool closingAfterStop;

        public PreviewWindow(
            Func<float, float, Task>? moveCamera,
            Func<Task>? stopCamera,
            string controlStatus)
        {
            this.moveCamera = moveCamera;
            this.stopCamera = stopCamera;
            StartPosition = FormStartPosition.Manual;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Left + area.Width / 4, area.Top + area.Height / 4);
            ClientSize = new Size(640, 360);
            KeyPreview = true;
            Text = $"TapoBridge Camera Preview - Hold arrow keys or on-screen arrows to move, ESC to disconnect ({controlStatus})";
            upButton = CreateDirectionButton(Keys.Up, "↑");
            leftButton = CreateDirectionButton(Keys.Left, "←");
            centerPoint = CreateCenterPoint();
            rightButton = CreateDirectionButton(Keys.Right, "→");
            downButton = CreateDirectionButton(Keys.Down, "↓");
            Resize += (_, _) => PositionDirectionPad();
            Shown += (_, _) => Activate();
            KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Close();
                    return;
                }

                if (IsDirectionKey(e.KeyCode))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    pressedDirections.Add(e.KeyCode);
                    await UpdateCameraMovement();
                }
            };
            KeyUp += async (_, e) =>
            {
                if (IsDirectionKey(e.KeyCode))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    pressedDirections.Remove(e.KeyCode);
                    await UpdateCameraMovement();
                }
            };
            movementTimer.Tick += async (_, _) => await UpdateCameraMovement();
            Deactivate += async (_, _) =>
            {
                pressedDirections.Clear();
                await UpdateCameraMovement();
            };
            FormClosing += async (_, e) =>
            {
                if (closingAfterStop)
                    return;

                e.Cancel = true;
                closingAfterStop = true;
                movementTimer.Stop();
                pressedDirections.Clear();
                movementUpdateQueued = false;

                while (movementRequestPending)
                    await Task.Delay(25);

                if (stopCamera is not null)
                    await stopCamera();

                Close();
            };
            Controls.Add(canvas);
            canvas.Controls.Add(centerPoint);
            Controls.Add(upButton);
            Controls.Add(leftButton);
            Controls.Add(rightButton);
            Controls.Add(downButton);
            PositionDirectionPad();
            upButton.BringToFront();
            leftButton.BringToFront();
            centerPoint.BringToFront();
            rightButton.BringToFront();
            downButton.BringToFront();
        }

        private void PositionDirectionPad()
        {
            const int cellSize = 64;
            int left = Math.Max(8, ClientSize.Width - cellSize * 3 - 16);
            int top = Math.Max(8, ClientSize.Height - cellSize * 3 - 16);

            upButton.Location = new Point(left + cellSize, top);
            leftButton.Location = new Point(left, top + cellSize);
            centerPoint.Location = new Point(left + cellSize, top + cellSize);
            rightButton.Location = new Point(left + cellSize * 2, top + cellSize);
            downButton.Location = new Point(left + cellSize, top + cellSize * 2);
        }

        private Button CreateDirectionButton(Keys direction, string symbol)
        {
            var button = new Button
            {
                BackColor = Color.Black,
                Enabled = moveCamera is not null,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Symbol", 28, FontStyle.Bold),
                ForeColor = Color.White,
                Size = new Size(60, 60),
                Text = symbol,
                UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderColor = Color.Black;
            button.FlatAppearance.BorderSize = 2;
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(50, 50, 50);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 30, 30);
            button.MouseDown += async (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    pressedDirections.Add(direction);
                    await UpdateCameraMovement();
                }
            };
            button.MouseUp += async (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    pressedDirections.Remove(direction);
                    await UpdateCameraMovement();
                }
            };
            return button;
        }

        private static Label CreateCenterPoint()
        {
            return new Label
            {
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.LimeGreen,
                Size = new Size(60, 60),
                Text = "●",
                TextAlign = ContentAlignment.MiddleCenter
            };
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
                    movementTimer.Dispose();
                }
            }
            return reader.GetAwaiter().GetResult();
        }

        private async Task UpdateCameraMovement()
        {
            if (moveCamera is null)
                return;

            if (movementRequestPending)
            {
                movementUpdateQueued = true;
                return;
            }

            movementRequestPending = true;
            try
            {
                do
                {
                    movementUpdateQueued = false;
                    float pan = (pressedDirections.Contains(Keys.Right) ? 1 : 0)
                        - (pressedDirections.Contains(Keys.Left) ? 1 : 0);
                    float tilt = (pressedDirections.Contains(Keys.Up) ? 1 : 0)
                        - (pressedDirections.Contains(Keys.Down) ? 1 : 0);

                    if (pan == 0 && tilt == 0)
                    {
                        movementTimer.Stop();
                        if (stopCamera is not null)
                            await stopCamera();
                    }
                    else
                    {
                        movementTimer.Start();
                        await moveCamera(pan * 0.5f, tilt * 0.5f);
                    }
                }
                while (movementUpdateQueued);
            }
            finally
            {
                movementRequestPending = false;
            }
        }

        private static bool IsDirectionKey(Keys key)
        {
            return key is Keys.Left or Keys.Right or Keys.Up or Keys.Down;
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
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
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
