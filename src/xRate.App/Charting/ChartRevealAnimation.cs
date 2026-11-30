using System;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace xRate.App.Charting;

/// <summary>
/// Left-to-right drawing of the history chart (constants of prototypes/VisualProto/Controls/HistoryChart):
/// a Composition <see cref="InsetClip"/> on the curve layer opens over 750 ms, the area fades in alongside,
/// the reading layer fades in at the end (delay 500 ms, 250 ms). The right inset follows the current width
/// (<see cref="UpdateWidth"/>), so a resize during the reveal leaves no artifact. The clip is removed when the
/// animation ends or stops: no frozen clip is ever left on the layer. UI thread only.
/// </summary>
internal sealed class ChartRevealAnimation
{
    private static readonly TimeSpan RevealDuration = TimeSpan.FromMilliseconds(750);
    private static readonly TimeSpan ReadingFadeDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ReadingFadeDuration = TimeSpan.FromMilliseconds(250);

    /// <summary>Room left around the curve so the 2 px round caps are never cut.</summary>
    private const float Bleed = 2f;

    private const string ProgressKey = "Progress";
    private const string WidthKey = "Width";

    private readonly Visual _curve;
    private readonly Visual _area;
    private readonly Visual _reading;
    private readonly Compositor _compositor;
    private readonly CompositionPropertySet _props;
    private int _generation;

    /// <param name="curveLayer">Layer holding the line and the area (clipped).</param>
    /// <param name="area">Filled area, faded in during the reveal.</param>
    /// <param name="readingLayer">Hover line, dot and bubble, faded in at the end.</param>
    public ChartRevealAnimation(UIElement curveLayer, UIElement area, UIElement readingLayer)
    {
        ArgumentNullException.ThrowIfNull(curveLayer);
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(readingLayer);
        _curve = ElementCompositionPreview.GetElementVisual(curveLayer);
        _area = ElementCompositionPreview.GetElementVisual(area);
        _reading = ElementCompositionPreview.GetElementVisual(readingLayer);
        _compositor = _curve.Compositor;
        _props = _compositor.CreatePropertySet();
        _props.InsertScalar(ProgressKey, 1f);
        _props.InsertScalar(WidthKey, 0f);
    }

    /// <summary>A reveal is in progress.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Starts the reveal for a layer <paramref name="width"/> pixels wide (restarts it if running).</summary>
    public void Play(double width)
    {
        Stop();
        int generation = ++_generation;
        IsRunning = true;
        _props.InsertScalar(WidthKey, (float)width);
        _props.InsertScalar(ProgressKey, 0f);

        var clip = _compositor.CreateInsetClip(-Bleed, -Bleed, (float)width + Bleed, -Bleed);
        // Literal numbers (Bleed = 2): no culture-dependent formatting in the expression.
        var inset = _compositor.CreateExpressionAnimation("(1 - p.Progress) * (p.Width + 4) - 2");
        inset.SetReferenceParameter("p", _props);
        clip.StartAnimation(nameof(InsetClip.RightInset), inset);
        _curve.Clip = clip;

        var ease = _compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));
        var progress = _compositor.CreateScalarKeyFrameAnimation();
        progress.InsertKeyFrame(0f, 0f);
        progress.InsertKeyFrame(1f, 1f, ease);
        progress.Duration = RevealDuration;

        var areaFade = _compositor.CreateScalarKeyFrameAnimation();
        areaFade.InsertKeyFrame(0f, 0f);
        areaFade.InsertKeyFrame(1f, 1f);
        areaFade.Duration = RevealDuration;

        var readingFade = _compositor.CreateScalarKeyFrameAnimation();
        readingFade.InsertKeyFrame(0f, 0f);
        readingFade.InsertKeyFrame(1f, 1f);
        readingFade.DelayTime = ReadingFadeDelay;
        readingFade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        readingFade.Duration = ReadingFadeDuration;

        var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        _props.StartAnimation(ProgressKey, progress);
        _area.StartAnimation(nameof(Visual.Opacity), areaFade);
        _reading.StartAnimation(nameof(Visual.Opacity), readingFade);
        batch.End();
        batch.Completed += (_, _) =>
        {
            // A newer Play or a Stop owns the layer now.
            if (generation == _generation) Stop();
        };
    }

    /// <summary>New width of the curve layer: keeps the revealed fraction exact during a resize.</summary>
    public void UpdateWidth(double width)
    {
        if (IsRunning) _props.InsertScalar(WidthKey, (float)width);
    }

    /// <summary>Jumps to the final state: clip removed, layers fully opaque.</summary>
    public void Stop()
    {
        _generation++;
        IsRunning = false;
        _props.StopAnimation(ProgressKey);
        _props.InsertScalar(ProgressKey, 1f);
        if (_curve.Clip is { } clip)
        {
            clip.StopAnimation(nameof(InsetClip.RightInset));
            _curve.Clip = null;
        }
        _area.StopAnimation(nameof(Visual.Opacity));
        _area.Opacity = 1f;
        _reading.StopAnimation(nameof(Visual.Opacity));
        _reading.Opacity = 1f;
    }
}
