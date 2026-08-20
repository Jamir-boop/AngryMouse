using rattlepop.Screen;
using rattlepop.Util;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace rattlepop
{
    internal sealed class LaserOverlayWindow : Window
    {
        private readonly ScreenInfo _screen;
        private readonly LaserTrailState _trail;
        private readonly LaserTrailSurface _surface;
        private DpiScale _dpi = new DpiScale(1, 1);
        private bool _revealPending;
        private bool _pointerInputShieldEnabled;

        public LaserOverlayWindow(ScreenInfo screen, LaserTrailState trail)
        {
            _screen = screen;
            _trail = trail;
            _surface = new LaserTrailSurface(screen, trail) { ClipToBounds = true };
            _trail.FrameChanged += TrailOnFrameChanged;

            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Content = _surface;
            Focusable = false;
            ResizeMode = ResizeMode.NoResize;
            ShowActivated = false;
            ShowInTaskbar = false;
            Topmost = true;
            Opacity = 0;
            WindowStyle = WindowStyle.None;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WindowUtil.SetWindowStyles(
                this,
                WindowUtil.ExtendedWindowStyles.WS_EX_TOOLWINDOW |
                WindowUtil.ExtendedWindowStyles.WS_EX_TRANSPARENT |
                WindowUtil.ExtendedWindowStyles.WS_EX_NOACTIVATE);
            ApplyPointerInputShieldStyle();
            UpdateDpiAndBounds();
        }

        protected override void OnDpiChanged(DpiScale oldDpiScaleInfo, DpiScale newDpiScaleInfo)
        {
            base.OnDpiChanged(oldDpiScaleInfo, newDpiScaleInfo);
            _dpi = newDpiScaleInfo;
            _surface.SetDpi(_dpi);
            ApplyBounds();
        }

        protected override void OnClosed(EventArgs e)
        {
            _trail.FrameChanged -= TrailOnFrameChanged;
            _pointerInputShieldEnabled = false;
            base.OnClosed(e);
        }

        internal bool IsPointerInputShieldEnabled
        {
            get { return _pointerInputShieldEnabled; }
        }

        internal void SetPointerInputShieldEnabled(bool enabled)
        {
            if (_pointerInputShieldEnabled == enabled)
            {
                return;
            }

            _pointerInputShieldEnabled = enabled;
            ApplyPointerInputShieldStyle();
        }

        [Conditional("DEBUG")]
        internal static void RunDebugSelfCheck()
        {
            if (!ShouldUseClickThrough(false) || ShouldUseClickThrough(true))
            {
                throw new InvalidOperationException("Laser input-shield state self-check failed.");
            }
        }

        private static bool ShouldUseClickThrough(bool pointerInputShieldEnabled)
        {
            return !pointerInputShieldEnabled;
        }

        private void ApplyPointerInputShieldStyle()
        {
            WindowUtil.SetWindowStyle(
                this,
                WindowUtil.ExtendedWindowStyles.WS_EX_TRANSPARENT,
                ShouldUseClickThrough(_pointerInputShieldEnabled));
        }

        private void TrailOnFrameChanged(object sender, EventArgs e)
        {
            if (!_surface.HasVisibleSegment())
            {
                _revealPending = false;
                Opacity = 0;
                _surface.InvalidateVisual();
                return;
            }

            if (!IsVisible)
            {
                Show();
                UpdateDpiAndBounds();
                WindowUtil.SetTopmostNoActivate(this);
            }

            _surface.InvalidateVisual();
            if (Opacity == 0 && !_revealPending)
            {
                _revealPending = true;
                Dispatcher.BeginInvoke(
                    DispatcherPriority.Background,
                    new Action(() =>
                    {
                        _revealPending = false;
                        if (IsVisible && _surface.HasVisibleSegment())
                        {
                            Opacity = 1;
                        }
                    }));
            }
        }

        private void UpdateDpiAndBounds()
        {
            _dpi = VisualTreeHelper.GetDpi(this);
            _surface.SetDpi(_dpi);
            ApplyBounds();
        }

        private void ApplyBounds()
        {
            WindowUtil.SetWindowBounds(
                this,
                _screen.BoundX,
                _screen.BoundY,
                _screen.BoundWidth,
                _screen.BoundHeight);
        }
    }

    internal sealed class LaserTrailSurface : FrameworkElement
    {
        private const double MaximumWidth = 4;
        private const int PenSteps = 64;
        private static readonly Pen[] TrailPens = CreateTrailPens();

        private readonly ScreenInfo _screen;
        private readonly LaserTrailState _trail;
        private DpiScale _dpi = new DpiScale(1, 1);

        public LaserTrailSurface(ScreenInfo screen, LaserTrailState trail)
        {
            _screen = screen;
            _trail = trail;
            IsHitTestVisible = false;
        }

        public void SetDpi(DpiScale dpi)
        {
            _dpi = dpi;
        }

        public bool HasVisibleSegment()
        {
            var segments = _trail.Segments;
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (SegmentIntersectsBounds(
                    segment.Start,
                    segment.End,
                    segment.Width,
                    _screen.BoundX,
                    _screen.BoundY,
                    _screen.BoundX + _screen.BoundWidth,
                    _screen.BoundY + _screen.BoundHeight,
                    _dpi.DpiScaleX,
                    _dpi.DpiScaleY))
                {
                    return true;
                }
            }

            return false;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            base.OnRender(drawingContext);
            var segments = _trail.Segments;
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (!SegmentIntersectsBounds(
                    segment.Start,
                    segment.End,
                    segment.Width,
                    _screen.BoundX,
                    _screen.BoundY,
                    _screen.BoundX + _screen.BoundWidth,
                    _screen.BoundY + _screen.BoundHeight,
                    _dpi.DpiScaleX,
                    _dpi.DpiScaleY))
                {
                    continue;
                }

                // ponytail: native round segments replace Excalidraw's polygon corner geometry;
                // port that geometry only if visual testing finds unacceptable corner artifacts.
                drawingContext.DrawLine(
                    GetPen(segment.Width),
                    ToLocalPoint(segment.Start),
                    ToLocalPoint(segment.End));
            }
        }

        [Conditional("DEBUG")]
        internal static void RunDebugSelfCheck()
        {
            if (TrailPens.Length != PenSteps + 1 || TrailPens[0] != null)
            {
                throw new InvalidOperationException("Laser pen cache size self-check failed.");
            }

            for (var i = 1; i < TrailPens.Length; i++)
            {
                if (!TrailPens[i].IsFrozen || TrailPens[i].Thickness > MaximumWidth)
                {
                    throw new InvalidOperationException("Laser pen cache self-check failed.");
                }
            }

            var sameScreen = SegmentIntersectsBounds(
                new Point(10, 10), new Point(100, 100), MaximumWidth,
                0, 0, 1920, 1080, 1, 1);
            var crossesLeft = SegmentIntersectsBounds(
                new Point(1910, 100), new Point(1930, 100), MaximumWidth,
                0, 0, 1920, 1080, 1, 1);
            var crossesRight = SegmentIntersectsBounds(
                new Point(1910, 100), new Point(1930, 100), MaximumWidth,
                1920, 0, 3840, 1080, 1.25, 1.25);
            var offscreen = SegmentIntersectsBounds(
                new Point(2000, 100), new Point(2100, 100), MaximumWidth,
                0, 0, 1920, 1080, 1, 1);
            var negativeCoordinates = SegmentIntersectsBounds(
                new Point(-10, 100), new Point(10, 100), MaximumWidth,
                -1920, 0, 0, 1080, 1.5, 1.5);
            var dpiExpandedEdge = SegmentIntersectsBounds(
                new Point(-2, 100), new Point(-2, 200), MaximumWidth,
                0, 0, 1920, 1080, 1.5, 1.5);
            if (!sameScreen || !crossesLeft || !crossesRight || offscreen ||
                !negativeCoordinates || !dpiExpandedEdge)
            {
                throw new InvalidOperationException("Laser monitor intersection self-check failed.");
            }
        }

        private Point ToLocalPoint(Point point)
        {
            return new Point(
                (point.X - _screen.BoundX) / _dpi.DpiScaleX,
                (point.Y - _screen.BoundY) / _dpi.DpiScaleY);
        }

        private static Pen GetPen(double width)
        {
            var index = (int)Math.Ceiling(
                Math.Max(0, Math.Min(MaximumWidth, width)) / MaximumWidth * PenSteps);
            return TrailPens[Math.Max(1, index)];
        }

        private static Pen[] CreateTrailPens()
        {
            var brush = new SolidColorBrush(Color.FromRgb(255, 45, 45));
            brush.Freeze();
            var pens = new Pen[PenSteps + 1];
            for (var i = 1; i <= PenSteps; i++)
            {
                var pen = new Pen(brush, MaximumWidth * i / PenSteps)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                pen.Freeze();
                pens[i] = pen;
            }

            return pens;
        }

        private static bool SegmentIntersectsBounds(
            Point start,
            Point end,
            double width,
            double left,
            double top,
            double right,
            double bottom,
            double dpiX,
            double dpiY)
        {
            var radius = width / 2;
            left -= radius * dpiX;
            right += radius * dpiX;
            top -= radius * dpiY;
            bottom += radius * dpiY;

            var minimum = 0.0;
            var maximum = 1.0;
            var deltaX = end.X - start.X;
            var deltaY = end.Y - start.Y;
            return ClipLine(-deltaX, start.X - left, ref minimum, ref maximum) &&
                   ClipLine(deltaX, right - start.X, ref minimum, ref maximum) &&
                   ClipLine(-deltaY, start.Y - top, ref minimum, ref maximum) &&
                   ClipLine(deltaY, bottom - start.Y, ref minimum, ref maximum);
        }

        private static bool ClipLine(double direction, double distance, ref double minimum, ref double maximum)
        {
            if (direction == 0)
            {
                return distance >= 0;
            }

            var ratio = distance / direction;
            if (direction < 0)
            {
                if (ratio > maximum)
                {
                    return false;
                }

                minimum = Math.Max(minimum, ratio);
            }
            else
            {
                if (ratio < minimum)
                {
                    return false;
                }

                maximum = Math.Min(maximum, ratio);
            }

            return true;
        }
    }

    internal sealed class LaserTrailState : IDisposable
    {
        private const double MaximumWidth = 4;
        private const int DecayLength = 50;
        internal const int DefaultTrailDurationMilliseconds = 1000;
        internal const int MinimumTrailDurationMilliseconds = 250;
        internal const int MaximumTrailDurationMilliseconds = 3000;
        internal const int TrailDurationStepMilliseconds = 250;
        private const double SmoothingFactor = 0.6;

        private readonly List<LaserStroke> _strokes = new List<LaserStroke>();
        private readonly List<LaserSegment> _segments = new List<LaserSegment>();
        private readonly DispatcherTimer _renderTimer;
        private LaserStroke _activeStroke;
        private int _trailDurationMilliseconds;

        public LaserTrailState(int trailDurationMilliseconds = DefaultTrailDurationMilliseconds)
        {
            _trailDurationMilliseconds = NormalizeTrailDurationMilliseconds(trailDurationMilliseconds);
            _renderTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            _renderTimer.Tick += RenderTimerOnTick;
        }

        public event EventHandler FrameChanged;

        public List<LaserSegment> Segments
        {
            get { return _segments; }
        }

        public int TrailDurationMilliseconds
        {
            get { return _trailDurationMilliseconds; }
        }

        public static int NormalizeTrailDurationMilliseconds(int value)
        {
            var clamped = Math.Max(
                MinimumTrailDurationMilliseconds,
                Math.Min(MaximumTrailDurationMilliseconds, value));
            var steps = (int)Math.Round(
                (clamped - MinimumTrailDurationMilliseconds) / (double)TrailDurationStepMilliseconds,
                MidpointRounding.AwayFromZero);
            return MinimumTrailDurationMilliseconds + steps * TrailDurationStepMilliseconds;
        }

        public void SetTrailDurationMilliseconds(int value)
        {
            var normalized = NormalizeTrailDurationMilliseconds(value);
            if (_trailDurationMilliseconds == normalized)
            {
                return;
            }

            _trailDurationMilliseconds = normalized;
            var now = Stopwatch.GetTimestamp();
            PruneExpiredSamples(now);
            RefreshFrame(now);
        }

        public void StartStroke(int x, int y)
        {
            var now = Stopwatch.GetTimestamp();
            PruneExpiredSamples(now);
            _activeStroke = new LaserStroke(new Point(x, y), now);
            _strokes.Add(_activeStroke);
            RefreshFrame(now);
        }

        public void AddPoint(int x, int y)
        {
            if (_activeStroke == null)
            {
                return;
            }

            var now = Stopwatch.GetTimestamp();
            PruneExpiredSamples(now);
            if (!AddPointCore(new Point(x, y), now))
            {
                return;
            }

            if (!_renderTimer.IsEnabled)
            {
                RefreshFrame(now);
            }
        }

        public void EndStroke(int x, int y)
        {
            if (_activeStroke == null)
            {
                return;
            }

            var now = Stopwatch.GetTimestamp();
            PruneExpiredSamples(now);
            AddPointCore(new Point(x, y), now);
            if (_activeStroke.Samples.Count < 2)
            {
                _strokes.Remove(_activeStroke);
            }

            _activeStroke = null;
            if (!_renderTimer.IsEnabled)
            {
                RefreshFrame(now);
            }
        }

        public void Clear()
        {
            _activeStroke = null;
            _strokes.Clear();
            _segments.Clear();
            _renderTimer.Stop();
            FrameChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            Clear();
            _renderTimer.Tick -= RenderTimerOnTick;
        }

        [Conditional("DEBUG")]
        public static void RunDebugSelfCheck()
        {
            if (NormalizeTrailDurationMilliseconds(0) != MinimumTrailDurationMilliseconds ||
                NormalizeTrailDurationMilliseconds(251) != MinimumTrailDurationMilliseconds ||
                NormalizeTrailDurationMilliseconds(375) != MinimumTrailDurationMilliseconds + TrailDurationStepMilliseconds ||
                NormalizeTrailDurationMilliseconds(3000) != MaximumTrailDurationMilliseconds ||
                NormalizeTrailDurationMilliseconds(3001) != MaximumTrailDurationMilliseconds)
            {
                throw new InvalidOperationException("Laser duration normalization self-check failed.");
            }

            var smoothed = Smooth(new Point(0, 0), new Point(10, 20));
            if (Math.Abs(smoothed.X - 6) > 0.001 || Math.Abs(smoothed.Y - 12) > 0.001)
            {
                throw new InvalidOperationException("Laser smoothing self-check failed.");
            }

            var second = Stopwatch.Frequency;
            var halfSecond = second / 2;
            var halfLifeWidth = GetSegmentWidth(0, halfSecond, 59, 60, DefaultTrailDurationMilliseconds);
            var expectedHalfLifeWidth = MaximumWidth * 0.9375;
            if (Math.Abs(halfLifeWidth - expectedHalfLifeWidth) > 0.001 ||
                GetSegmentWidth(0, second / 4, 59, 60, MinimumTrailDurationMilliseconds) != 0 ||
                GetSegmentWidth(0, second, 59, 60, DefaultTrailDurationMilliseconds) != 0 ||
                GetSegmentWidth(0, second * 3, 59, 60, MaximumTrailDurationMilliseconds) != 0 ||
                GetSegmentWidth(0, 0, 10, 60, DefaultTrailDurationMilliseconds) != 0 ||
                GetSegmentWidth(0, 0, 11, 60, DefaultTrailDurationMilliseconds) <= 0 ||
                GetSegmentWidth(0, 0, 0, 60, DefaultTrailDurationMilliseconds) != 0)
            {
                throw new InvalidOperationException("Laser decay self-check failed.");
            }

            var state = new LaserTrailState();
            state.StartStroke(0, 0);
            if (state._segments.Count != 0 || state._renderTimer.IsEnabled)
            {
                throw new InvalidOperationException("One-point laser timer self-check failed.");
            }

            state.AddPoint(10, 10);
            if (state._segments.Count != 1 || !state._renderTimer.IsEnabled)
            {
                throw new InvalidOperationException("Visible laser timer self-check failed.");
            }

            state.SetTrailDurationMilliseconds(250);
            if (state.TrailDurationMilliseconds != MinimumTrailDurationMilliseconds ||
                state._segments.Count != 1 ||
                !state._renderTimer.IsEnabled)
            {
                throw new InvalidOperationException("Live laser duration self-check failed.");
            }

            state.Clear();
            if (state._renderTimer.IsEnabled || state._strokes.Count != 0 || state._segments.Count != 0)
            {
                throw new InvalidOperationException("Empty laser timer self-check failed.");
            }
            state.SetTrailDurationMilliseconds(DefaultTrailDurationMilliseconds);

            var firstStroke = new LaserStroke(new Point(0, 0), 0);
            firstStroke.Add(new Point(1, 1), 0);
            var secondStroke = new LaserStroke(new Point(10, 10), halfSecond);
            secondStroke.Add(new Point(11, 11), halfSecond);
            BuildSegments(
                new List<LaserStroke> { firstStroke, secondStroke },
                state._segments,
                second,
                state._trailDurationMilliseconds);
            if (state._segments.Count != 1)
            {
                throw new InvalidOperationException("Independent laser stroke expiry self-check failed.");
            }

            state._strokes.Clear();
            state._segments.Clear();
            state._activeStroke = new LaserStroke(new Point(0, 0), 0);
            state._activeStroke.Add(new Point(1, 1), 0);
            state._strokes.Add(state._activeStroke);
            state._renderTimer.Start();
            state.PruneExpiredSamples(second);
            state.RefreshFrame(second);
            if (state._segments.Count != 0 || state._renderTimer.IsEnabled)
            {
                throw new InvalidOperationException("Expired active laser timer self-check failed.");
            }

            state.Dispose();
        }

        private bool AddPointCore(Point point, long now)
        {
            var smoothed = Smooth(_activeStroke.LastPoint, point);
            if (smoothed == _activeStroke.LastPoint)
            {
                return false;
            }

            _activeStroke.Add(smoothed, now);
            return true;
        }

        private static Point Smooth(Point previous, Point point)
        {
            return new Point(
                previous.X + (point.X - previous.X) * SmoothingFactor,
                previous.Y + (point.Y - previous.Y) * SmoothingFactor);
        }

        private static double GetSegmentWidth(
            long timestamp,
            long now,
            int currentIndex,
            int totalLength,
            int trailDurationMilliseconds)
        {
            var elapsedMilliseconds = Math.Max(0, now - timestamp) * 1000.0 / Stopwatch.Frequency;
            var time = Math.Max(0, 1 - elapsedMilliseconds / Math.Max(1, trailDurationMilliseconds));
            var length = (DecayLength - Math.Min(DecayLength, totalLength - currentIndex)) / (double)DecayLength;
            return MaximumWidth * Math.Min(EaseOut(length), EaseOut(time));
        }

        private static double EaseOut(double value)
        {
            var inverse = 1 - Math.Max(0, Math.Min(1, value));
            var squared = inverse * inverse;
            return 1 - squared * squared;
        }

        private static void BuildSegments(
            List<LaserStroke> strokes,
            List<LaserSegment> segments,
            long now,
            int trailDurationMilliseconds)
        {
            segments.Clear();
            for (var strokeIndex = 0; strokeIndex < strokes.Count; strokeIndex++)
            {
                var stroke = strokes[strokeIndex];
                for (var i = 1; i < stroke.Samples.Count; i++)
                {
                    var width = GetSegmentWidth(
                        stroke.Samples[i].Timestamp,
                        now,
                        i,
                        stroke.Samples.Count,
                        trailDurationMilliseconds);
                    if (width > 0)
                    {
                        segments.Add(new LaserSegment(
                            stroke.Samples[i - 1].Point,
                            stroke.Samples[i].Point,
                            width));
                    }
                }
            }
        }

        private void RenderTimerOnTick(object sender, EventArgs e)
        {
            var now = Stopwatch.GetTimestamp();
            PruneExpiredSamples(now);
            RefreshFrame(now);
        }

        private void PruneExpiredSamples(long now)
        {
            var expiryTicks = Math.Max(
                1L,
                Stopwatch.Frequency * (long)_trailDurationMilliseconds / 1000L);
            for (var strokeIndex = _strokes.Count - 1; strokeIndex >= 0; strokeIndex--)
            {
                var stroke = _strokes[strokeIndex];
                while (stroke.Samples.Count > 0 && now - stroke.Samples[0].Timestamp >= expiryTicks)
                {
                    stroke.Samples.RemoveAt(0);
                }

                if (stroke != _activeStroke && stroke.Samples.Count < 2)
                {
                    _strokes.RemoveAt(strokeIndex);
                }
            }
        }

        private void RefreshFrame(long now)
        {
            BuildSegments(_strokes, _segments, now, _trailDurationMilliseconds);
            if (_segments.Count == 0)
            {
                _renderTimer.Stop();
            }
            else if (!_renderTimer.IsEnabled)
            {
                _renderTimer.Start();
            }

            FrameChanged?.Invoke(this, EventArgs.Empty);
        }

        private sealed class LaserStroke
        {
            public LaserStroke(Point point, long timestamp)
            {
                LastPoint = point;
                Samples.Add(new LaserSample(point, timestamp));
            }

            public readonly List<LaserSample> Samples = new List<LaserSample>();

            public Point LastPoint { get; private set; }

            public void Add(Point point, long timestamp)
            {
                LastPoint = point;
                Samples.Add(new LaserSample(point, timestamp));
            }
        }

        private sealed class LaserSample
        {
            public LaserSample(Point point, long timestamp)
            {
                Point = point;
                Timestamp = timestamp;
            }

            public Point Point { get; }

            public long Timestamp { get; }
        }
    }

    internal struct LaserSegment
    {
        public LaserSegment(Point start, Point end, double width)
        {
            Start = start;
            End = end;
            Width = width;
        }

        public Point Start { get; }

        public Point End { get; }

        public double Width { get; }
    }
}
