using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using PassVault.Core.Config;
using SkiaSharp;
using SkiaSharp.Skottie;

namespace PassVault.Linux;

/// <summary>
/// Plays an unlock drawing. "wait" goes round, "open" and "fail" play once, and otherwise it stands still on the first
/// picture of "wait". Skottie draws straight onto the window's own canvas, so it is as sharp as the screen, with a graphics
/// card or without. It asks for its next picture only while it draws one: out of sight, it costs nothing.
/// </summary>
public sealed class Film : Control
{
    private readonly Stopwatch _clock = new();   // stopped is standing still
    private UnlockDrawing? _drawing;
    private Animation? _film;   // never disposed by hand: the thread that draws may still be using it
    private string _part = "wait";
    private TimeSpan _shown;
    private TaskCompletionSource _skip = new();

    /// <summary>Whether it never moves. Null is what the settings and the desktop say; the settings screen tries both.</summary>
    public bool? Still { get; set; }

    public void Load(UnlockDrawing drawing) => (_drawing, _film) = (drawing, Animation.Parse(drawing.Json));

    /// <summary>
    /// "wait" goes round until something else is played. "open" and "fail" are over after their second, and at once when
    /// nothing is to move. A clock ends them and not the last picture: a window that nobody sees draws none.
    /// </summary>
    public async Task Play(string part)
    {
        if (_drawing is null || (Still ?? Program.Still)) return;
        var mine = _skip = new();
        _part = part;
        _clock.Restart();
        InvalidateVisual();
        if (part == "wait") return;
        await Task.WhenAny(mine.Task, Task.Delay(_drawing.Length(part)));
        if (part == "fail" && _skip == mine) Rest();   // unless something else plays by now
    }

    /// <summary>Ends "open" now. "fail" holds nobody up: it plays on while the PIN is typed again.</summary>
    public void Skip()
    {
        if (_part == "open") _skip.TrySetResult();
    }

    public void Rest()
    {
        _part = "wait";
        _clock.Reset();
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (_film is null) return;
        _shown = _clock.Elapsed;
        context.Custom(new Picture(new Rect(Bounds.Size), _film, _drawing!.Frame(_part, _shown)));
        if (_clock.IsRunning && (_part == "wait" || _shown < _drawing.Length(_part))) Next();
    }

    /// <summary>Once more with the screen's next picture. "wait" only 30 times a second: it looks the same, and is half the work.</summary>
    private void Next() => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ =>
    {
        if (_part == "wait" && _clock.Elapsed - _shown < TimeSpan.FromMilliseconds(30)) Next();
        else InvalidateVisual();
    });

    private sealed class Picture(Rect bounds, Animation film, double frame) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public bool HitTest(Point p) => false;
        public bool Equals(ICustomDrawOperation? other) => false;
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            using var lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()?.Lease();
            if (lease is null) return;
            var canvas = lease.SkCanvas;
            var all = new SKRect(0, 0, (float)bounds.Width, (float)bounds.Height);

            canvas.SaveLayer(all, null);   // on a sheet of its own: what fades below must not fade the window behind it
            film.SeekFrame(frame);
            film.Render(canvas, all);
            // The floor in it runs out softly at the sides and at the front, as in the Windows app.
            Fade(new(all.Width, 0));
            Fade(new(0, all.Height));
            canvas.Restore();

            void Fade(SKPoint to)
            {
                using var shade = SKShader.CreateLinearGradient(new(0, 0), to, [SKColors.Transparent, SKColors.Black, SKColors.Black, SKColors.Transparent],
                    [0, 0.08f, 0.92f, 1], SKShaderTileMode.Clamp);
                using var paint = new SKPaint { Shader = shade, BlendMode = SKBlendMode.DstIn };
                canvas.DrawRect(all, paint);
            }
        }
    }
}
