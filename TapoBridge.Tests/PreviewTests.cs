using System.Drawing;
using System.Runtime.ExceptionServices;
using OpenCvSharp;
using TapoBridge;
using Xunit;
using Size = System.Drawing.Size;
using Rectangle = System.Drawing.Rectangle;
using Point = System.Drawing.Point;

namespace TapoBridge.Tests;

public class PreviewTests
{
    [Theory]
    [InlineData(1920, 1080, 800, 600, 0, 75, 800, 450)]
    [InlineData(1080, 1920, 800, 600, 231, 0, 338, 600)]
    [InlineData(4000, 1000, 1000, 800, 0, 275, 1000, 250)]
    [InlineData(640, 480, 1280, 960, 0, 0, 1280, 960)]
    [InlineData(1920, 1080, 1, 1, 0, 0, 1, 1)]
    public void FitsAndCentersWithoutCropping(int iw, int ih, int aw, int ah,
        int x, int y, int width, int height)
    {
        Assert.Equal(new Rectangle(x, y, width, height),
            PreviewLayout.Fit(new Size(iw, ih), new Size(aw, ah)));
    }

    [Fact]
    public void InitialSizeDoesNotUpscale()
    {
        Assert.Equal(new Rectangle(320, 180, 640, 360),
            PreviewLayout.Fit(new Size(640, 360), new Size(1280, 720), false));
    }

    [Theory]
    [InlineData(0, 10, 100, 100)]
    [InlineData(10, -1, 100, 100)]
    [InlineData(10, 10, 0, 100)]
    [InlineData(10, 10, 100, -1)]
    public void InvalidSizesReturnEmpty(int iw, int ih, int aw, int ah)
    {
        Assert.Equal(Rectangle.Empty, PreviewLayout.Fit(new Size(iw, ih), new Size(aw, ah)));
    }

    [Fact]
    public void ConvertsNonContiguousBgrFrame()
    {
        using var parent = new Mat(4, 7, MatType.CV_8UC3, new Scalar(12, 34, 56));
        using var roi = new Mat(parent, new Rect(1, 1, 3, 2));
        using var bitmap = CameraPreview.ToBitmap(roi);
        Assert.Equal(new Size(3, 2), bitmap.Size);
        Assert.Equal(Color.FromArgb(56, 34, 12).ToArgb(), bitmap.GetPixel(2, 1).ToArgb());
    }

    [Fact]
    public void ConvertsGrayscaleAndBgraFrames()
    {
        using var gray = new Mat(2, 3, MatType.CV_8UC1, new Scalar(90));
        using var bgra = new Mat(2, 3, MatType.CV_8UC4, new Scalar(10, 20, 30, 255));
        using var grayBitmap = CameraPreview.ToBitmap(gray);
        using var colorBitmap = CameraPreview.ToBitmap(bgra);
        Assert.Equal(Color.FromArgb(90, 90, 90).ToArgb(), grayBitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.FromArgb(30, 20, 10).ToArgb(), colorBitmap.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public void CanvasPreservesAspectRatioWhenResized()
    {
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var canvas = new CameraPreview.PreviewCanvas();
                var image = new Bitmap(100, 50);
                using (var graphics = Graphics.FromImage(image))
                    graphics.Clear(Color.Red);
                canvas.SetImage(image);

                foreach (var size in new[] { new Size(100, 100), new Size(200, 50) })
                {
                    canvas.Size = size;
                    canvas.CreateControl();
                    using var rendered = new Bitmap(size.Width, size.Height);
                    canvas.DrawToBitmap(rendered, new Rectangle(Point.Empty, size));
                    Assert.Equal(Color.Red.ToArgb(),
                        rendered.GetPixel(size.Width / 2, size.Height / 2).ToArgb());
                    Assert.Equal(Color.Black.ToArgb(), rendered.GetPixel(0, 0).ToArgb());
                }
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
    }
}
