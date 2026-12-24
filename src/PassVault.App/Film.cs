using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PassVault.Core.Config;
using SkiaSharp;
using SkiaSharp.Skottie;

namespace PassVault.App;

/// <summary>
/// Plays an unlock drawing. "wait" goes round, "open" and "fail" play once, and otherwise it stands still on the first
/// picture of "wait". Skia draws straight into the bitmap shown here. It is not even loaded until there is a drawing.
/// </summary>
public sealed class Film : FrameworkElement
{
    private readonly Stopwatch _clock = new();
    private UnlockDrawing? _drawing;
    private Animation? _film;
    private string _part = "";   // "" is standing still
    private TaskCompletionSource _skip = new();
    private WriteableBitmap? _paper;
    private double _shown = -1;
    private bool _running;

    /// <summary>It never moves. The settings screen tries both.</summary>
    public bool Still { get; set; } = App.Still;

    // Nothing is drawn while nobody can see it. A window that closes hides what is in it, so this lets go of it as well.
    public Film() => IsVisibleChanged += (_, _) => Run(IsVisible);

    /// <summary>218 by 150, and where there is less room as big as that allows.</summary>
    protected override Size MeasureOverride(Size room)
    {
        double part = Math.Min(1, Math.Min(room.Width / 218, room.Height / 150));
        return new(218 * part, 150 * part);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info) => Run(IsVisible);   // once more, at the new size

    /// <summary>Not on the window's thread: Skia's first time takes a tenth of a second.</summary>
    public async Task Load(UnlockDrawing drawing)
    {
        _drawing = drawing;
        var film = await Task.Run(() =>
        {
            // Skia's file from this app's folder, or none at all. Left to itself, Windows looks for a missing one in
            // every folder on the PATH, and took the copy another program has there.
            NativeLibrary.Load("libSkiaSharp", typeof(SKSurface).Assembly, DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories);
            return Animation.Parse(drawing.Json);
        });
        if (_drawing != drawing) return;   // the next one was picked on the settings screen by now
        (_film, _shown) = (film, -1);
        Run(IsVisible);
    }

    /// <summary>
    /// "wait" goes round until the next Play. "open" and "fail" are over after their second, and at once when there is
    /// nothing to see. A clock ends them and not the last picture: a right PIN must not hang on drawing.
    /// </summary>
    public async Task Play(string part)
    {
        var mine = _skip = new();
        _part = part;
        _clock.Restart();
        Run(IsVisible);
        if (part == "wait" || !_running) return;
        await Task.WhenAny(mine.Task, Task.Delay(Still ? TimeSpan.Zero : _drawing!.Length(part)));
        if (part == "fail" && _skip == mine) Rest();   // unless something else plays by now
    }

    /// <summary>Ends "open" now. "fail" holds nobody up: it plays on while the PIN is typed again.</summary>
    public void Skip()
    {
        if (_part == "open") _skip.TrySetResult();
    }

    /// <summary>Back to standing still.</summary>
    public void Rest()
    {
        _part = "";
        Run(IsVisible);
    }

    private void Run(bool on)
    {
        on &= _film is not null;
        if (on == _running) return;
        _running = on;
        if (on) CompositionTarget.Rendering += Tick; else CompositionTarget.Rendering -= Tick;
    }

    private void Tick(object? sender, EventArgs e)
    {
        bool still = Still || _part == "";
        Draw(!still ? Math.Floor(_drawing!.Frame(_part, _clock.Elapsed))
            : _part == "open" ? _drawing!.Frame("open", _drawing.Length("open")) : _drawing!.Frame("wait", TimeSpan.Zero));
        if (still) Run(false);
    }

    private void Draw(double frame)
    {
        // A pixel of the drawing for every pixel of the screen, whatever Windows' scale and the text size make of its size.
        var source = PresentationSource.FromVisual(this)!;
        double scale = source.CompositionTarget.TransformToDevice.M11 * TransformToAncestor(source.RootVisual).TransformBounds(new Rect(0, 0, 1, 1)).Width;
        var (w, h) = ((int)Math.Round(ActualWidth * scale), (int)Math.Round(ActualHeight * scale));
        if (w == 0 || h == 0) return;   // a very long message leaves no room at all
        if (w != _paper?.PixelWidth || h != _paper.PixelHeight) { _paper = new(w, h, 96, 96, PixelFormats.Pbgra32, null); InvalidateVisual(); }
        else if (frame == _shown) return;

        _paper.Lock();
        using (var skia = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), _paper.BackBuffer, _paper.BackBufferStride))
        {
            skia.Canvas.Clear();
            _film!.SeekFrame(_shown = frame);
            _film.Render(skia.Canvas, new SKRect(0, 0, w, h));

            // It stands on the bare window, so the floor in it runs out softly at the sides and at the front.
            Fade(new(w, 0));
            Fade(new(0, h));

            void Fade(SKPoint to)
            {
                using var shade = SKShader.CreateLinearGradient(new(0, 0), to, [SKColors.Transparent, SKColors.Black, SKColors.Black, SKColors.Transparent],
                    [0, 0.08f, 0.92f, 1], SKShaderTileMode.Clamp);
                using var paint = new SKPaint { Shader = shade, BlendMode = SKBlendMode.DstIn };
                skia.Canvas.DrawRect(0, 0, w, h, paint);
            }
        }
        _paper.AddDirtyRect(new(0, 0, w, h));
        _paper.Unlock();
    }

    protected override void OnRender(DrawingContext on) => on.DrawImage(_paper, new Rect(RenderSize));
}
