using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace GameTranslator
{
    /// <summary>
    /// Ultra-lightweight 60fps per-pixel-alpha launch animation (<1 MB transient RAM, 0 KB after completion):
    /// 1. Shows the white Apple squircle + Gemini gradient A⇄译 icon centered on screen
    /// 2. Smoothly fades out the white background and center A⇄译 emblem
    /// 3. Smoothly flies the two Gemini-gradient L-shaped half-brackets outward to the screen corners
    /// 4. Hands off seamlessly to the live HUD & virtual frame and disposes itself completely
    /// </summary>
    public sealed class SplashAnimator : IDisposable
    {
        private sealed class PerPixelLayerForm : Form
        {
            public PerPixelLayerForm(int w, int h)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                TopMost = true;
                StartPosition = FormStartPosition.Manual;
                Size = new Size(w, h);
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                                | NativeMethods.WS_EX_TRANSPARENT
                                | NativeMethods.WS_EX_TOOLWINDOW
                                | NativeMethods.WS_EX_NOACTIVATE
                                | NativeMethods.WS_EX_TOPMOST;
                    return cp;
                }
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
            }

            public void PushBitmap(Bitmap bmp, int screenX, int screenY, byte globalAlpha)
            {
                if (IsDisposed || !IsHandleCreated || bmp == null) return;
                IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
                IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
                IntPtr hBitmap = IntPtr.Zero;
                IntPtr oldBitmap = IntPtr.Zero;
                try
                {
                    hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                    oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                    NativeMethods.POINT dstPt = new NativeMethods.POINT();
                    dstPt.x = screenX;
                    dstPt.y = screenY;
                    NativeMethods.SIZE size = new NativeMethods.SIZE(bmp.Width, bmp.Height);
                    NativeMethods.POINT srcPt = new NativeMethods.POINT();
                    srcPt.x = 0;
                    srcPt.y = 0;

                    NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                    blend.BlendOp = NativeMethods.AC_SRC_OVER;
                    blend.BlendFlags = 0;
                    blend.SourceConstantAlpha = globalAlpha;
                    blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

                    NativeMethods.UpdateLayeredWindow(
                        Handle,
                        screenDc,
                        ref dstPt,
                        ref size,
                        memDc,
                        ref srcPt,
                        0,
                        ref blend,
                        NativeMethods.ULW_ALPHA
                    );
                }
                finally
                {
                    if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBitmap);
                    if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
                    NativeMethods.DeleteDC(memDc);
                    NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        private const int CardWinSize = 264;
        private const int IconSize = 200;
        private const int BracketWinSize = 144;

        private readonly PerPixelLayerForm _cardLayer;
        private readonly PerPixelLayerForm _tlLayer;
        private readonly PerPixelLayerForm _brLayer;
        private readonly Timer _timer;
        private readonly Stopwatch _clock;
        private readonly Rectangle _screen;

        private readonly Action _onHandoff;
        private readonly Action _onFinished;
        private bool _handoffFired;
        private bool _disposed;

        // Cached static center card bitmap (re-rendered only when scaling during intro/outro)
        private Bitmap _baseCardBmp;

        // Icon center origin on screen
        private readonly int _iconLeft;
        private readonly int _iconTop;

        public SplashAnimator(Action onHandoff, Action onFinished)
        {
            _onHandoff = onHandoff;
            _onFinished = onFinished;
            _screen = Screen.PrimaryScreen.Bounds;

            _iconLeft = _screen.Left + (_screen.Width - IconSize) / 2;
            _iconTop = _screen.Top + (_screen.Height - IconSize) / 2;

            _baseCardBmp = RenderCenterCardWithoutBrackets(CardWinSize, IconSize);

            _cardLayer = new PerPixelLayerForm(CardWinSize, CardWinSize);
            _tlLayer = new PerPixelLayerForm(BracketWinSize, BracketWinSize);
            _brLayer = new PerPixelLayerForm(BracketWinSize, BracketWinSize);

            _clock = new Stopwatch();
            _timer = new Timer();
            _timer.Interval = 16; // ~60 fps
            _timer.Tick += OnFrameTick;
        }

        public void Start()
        {
            if (_disposed) return;

            _cardLayer.Show();
            _tlLayer.Show();
            _brLayer.Show();

            // Render initial transparent frame before starting clock
            RenderFrame(0.0);
            _clock.Start();
            _timer.Start();
        }

        private void OnFrameTick(object sender, EventArgs e)
        {
            if (_disposed) return;
            double ms = _clock.Elapsed.TotalMilliseconds;

            if (ms >= 1700.0)
            {
                if (!_handoffFired)
                {
                    _handoffFired = true;
                    if (_onHandoff != null) _onHandoff();
                }
                Action done = _onFinished;
                Dispose();
                if (done != null) done();
                return;
            }

            RenderFrame(ms);
        }

        private void RenderFrame(double ms)
        {
            // Timeline (total 1700ms):
            //   0   - 320ms : Icon & brackets fade/pop in smoothly at center
            //   320 - 660ms : Crisp hero hold
            //   660 - 1020ms: White squircle + center A⇄译 fade out (dissolve!)
            //   760 - 1440ms: Two Gemini L-brackets glide smoothly out to top-left & bottom-right screen corners
            //   1380ms      : Handoff trigger (show HUD & live virtual frame seamlessly)
            //   1440 - 1700ms: Corner splash brackets gently dissolve into live screen corners

            double introT = Clamp01(ms / 320.0);
            double introEase = EaseOutCubic(introT);

            double cardFadeOutT = Clamp01((ms - 660.0) / 360.0);
            double cardFadeOutEase = EaseInOutCubic(cardFadeOutT);

            double flyT = Clamp01((ms - 760.0) / 680.0);
            double flyEase = EaseOutQuint(flyT);

            double endFadeT = Clamp01((ms - 1440.0) / 260.0);
            double endFadeEase = EaseInOutCubic(endFadeT);

            if (!_handoffFired && ms >= 1360.0)
            {
                _handoffFired = true;
                if (_onHandoff != null) _onHandoff();
            }

            // 1. Center white card + A⇄译 layer
            double cardAlphaF = introEase * (1.0 - cardFadeOutEase);
            byte cardAlpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(cardAlphaF * 255.0)));
            int cardX = _iconLeft - (CardWinSize - IconSize) / 2;
            int cardY = _iconTop - (CardWinSize - IconSize) / 2;

            if (cardAlpha > 0)
            {
                // Subtle scale pop on intro (0.90 -> 1.0) and gentle breathe-in on dissolve (1.0 -> 0.94)
                double cardScale = (0.90 + 0.10 * introEase) * (1.0 - 0.06 * cardFadeOutEase);
                if (Math.Abs(cardScale - 1.0) < 0.004)
                {
                    _cardLayer.PushBitmap(_baseCardBmp, cardX, cardY, cardAlpha);
                }
                else
                {
                    using (Bitmap scaled = RenderScaledCenterBitmap(_baseCardBmp, cardScale))
                    {
                        _cardLayer.PushBitmap(scaled, cardX, cardY, cardAlpha);
                    }
                }
            }
            else if (_cardLayer.Visible)
            {
                _cardLayer.Hide();
            }

            // 2. Two Gemini-gradient L-shaped half-brackets
            double bracketAlphaF = introEase * (1.0 - endFadeEase);
            byte bracketAlpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(bracketAlphaF * 255.0)));

            // Exact pixel geometry matching the 200px icon's brackets at rest (scale 200/1024)
            double iconInset = 200.0 * (136.0 / 1024.0); // ~26.6px from icon edge
            double startStroke = 8.6;
            double endStroke = 3.8;
            float stroke = (float)Lerp(startStroke, endStroke, flyEase);

            double startArmH = 86.0;
            double startArmV = 62.5;
            double endArmH = 44.0;
            double endArmV = 44.0;
            float armH = (float)Lerp(startArmH, endArmH, flyEase);
            float armV = (float)Lerp(startArmV, endArmV, flyEase);
            float cornerR = (float)Lerp(16.8, 8.0, flyEase);

            // Follow intro scale gently before takeoff
            double restScale = 0.90 + 0.10 * introEase;
            double tlStartX = _iconLeft + IconSize * 0.5 - (IconSize * 0.5 - iconInset) * restScale;
            double tlStartY = _iconTop + IconSize * 0.5 - (IconSize * 0.5 - iconInset) * restScale;
            double tlEndX = _screen.Left + 10.0;
            double tlEndY = _screen.Top + 10.0;

            int tlCornerX = (int)Math.Round(Lerp(tlStartX, tlEndX, flyEase));
            int tlCornerY = (int)Math.Round(Lerp(tlStartY, tlEndY, flyEase));

            double brStartX = _iconLeft + IconSize * 0.5 + (IconSize * 0.5 - iconInset) * restScale;
            double brStartY = _iconTop + IconSize * 0.5 + (IconSize * 0.5 - iconInset) * restScale;
            double brEndX = _screen.Right - 10.0;
            double brEndY = _screen.Bottom - 10.0;

            int brCornerX = (int)Math.Round(Lerp(brStartX, brEndX, flyEase));
            int brCornerY = (int)Math.Round(Lerp(brStartY, brEndY, flyEase));

            const int pad = 16; // room for rounded caps & soft glow inside BracketWinSize

            using (Bitmap tlBmp = RenderTopLeftBracket(BracketWinSize, pad, armH, armV, cornerR, stroke))
            {
                _tlLayer.PushBitmap(tlBmp, tlCornerX - pad, tlCornerY - pad, bracketAlpha);
            }

            using (Bitmap brBmp = RenderBottomRightBracket(BracketWinSize, pad, armH, armV, cornerR, stroke))
            {
                _brLayer.PushBitmap(brBmp, brCornerX - (BracketWinSize - pad), brCornerY - (BracketWinSize - pad), bracketAlpha);
            }
        }

        private static Bitmap RenderScaledCenterBitmap(Bitmap source, double scale)
        {
            int size = source.Width;
            Bitmap dst = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float newW = (float)(size * scale);
                float offset = (size - newW) * 0.5f;
                g.DrawImage(source, new RectangleF(offset, offset, newW, newW));
            }
            return dst;
        }

        /// <summary>
        /// Renders the pure-white luminous Apple squircle + subtle Gemini radial pearl glow +
        /// center Gemini-gradient "A ⇄ 译" emblem (WITHOUT the two L-brackets, which live on their own layers!).
        /// </summary>
        private static Bitmap RenderCenterCardWithoutBrackets(int canvasSize, int iconSize)
        {
            Bitmap bmp = new Bitmap(canvasSize, canvasSize, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                float origin = (canvasSize - iconSize) * 0.5f;
                RectangleF cardRect = new RectangleF(origin, origin, iconSize, iconSize);
                float radius = iconSize * (232f / 1024f); // Apple squircle ratio

                // 1. Plush soft diffused ambient drop shadow
                int[] alphas = new int[] { 7, 13, 21, 30 };
                float[] spreads = new float[] { 12f, 8f, 4.5f, 1.8f };
                float[] yOffs = new float[] { 10f, 6.5f, 3.8f, 1.8f };
                for (int i = 0; i < alphas.Length; i++)
                {
                    float sp = spreads[i];
                    RectangleF sr = new RectangleF(
                        cardRect.X - sp * 0.5f,
                        cardRect.Y + yOffs[i],
                        cardRect.Width + sp,
                        cardRect.Height + sp * 0.55f
                    );
                    using (GraphicsPath spath = AppleDraw.CreateRoundedRectPath(sr, radius + sp * 0.35f))
                    using (SolidBrush sbr = new SolidBrush(Color.FromArgb(alphas[i], 38, 48, 86)))
                    {
                        g.FillPath(sbr, spath);
                    }
                }

                // 2. White-to-pearl Apple squircle body + whisper Gemini ambient glow
                using (GraphicsPath cardPath = AppleDraw.CreateRoundedRectPath(cardRect, radius))
                {
                    using (LinearGradientBrush bg = new LinearGradientBrush(
                        new PointF(cardRect.Left, cardRect.Top),
                        new PointF(cardRect.Right, cardRect.Bottom),
                        Color.White,
                        Color.FromArgb(247, 245, 253)))
                    {
                        g.FillPath(bg, cardPath);
                    }

                    Region prevClip = g.Clip;
                    g.SetClip(cardPath, CombineMode.Intersect);
                    DrawRadialTint(g, cardRect.Left + iconSize * 0.28f, cardRect.Top + iconSize * 0.28f, iconSize * 0.58f, Color.FromArgb(28, 59, 130, 246));
                    DrawRadialTint(g, cardRect.Left + iconSize * 0.74f, cardRect.Top + iconSize * 0.74f, iconSize * 0.58f, Color.FromArgb(26, 236, 72, 153));
                    g.Clip = prevClip;

                    using (Pen rimPen = new Pen(Color.FromArgb(220, 224, 238), 3.0f))
                    {
                        g.DrawPath(rimPen, cardPath);
                    }
                }

                // 3. Center Gemini-gradient "A" (upper-left) & "译" (lower-right) + two curved swap arrows
                using (LinearGradientBrush gradA = new LinearGradientBrush(
                    new PointF(cardRect.Left + 46, cardRect.Top + 44),
                    new PointF(cardRect.Left + 104, cardRect.Top + 108),
                    Color.FromArgb(28, 126, 255),
                    Color.FromArgb(147, 113, 235)))
                using (Font fA = new Font("Segoe UI", 34f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.DrawString("A", fA, gradA, cardRect.Left + 52f, cardRect.Top + 47f);
                }

                using (LinearGradientBrush gradYi = new LinearGradientBrush(
                    new PointF(cardRect.Left + 92, cardRect.Top + 94),
                    new PointF(cardRect.Left + 154, cardRect.Top + 156),
                    Color.FromArgb(139, 110, 239),
                    Color.FromArgb(222, 100, 119)))
                using (Font fYi = new Font(AppleDraw.UiFontFamily, 34f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.DrawString("译", fYi, gradYi, cardRect.Left + 99f, cardRect.Top + 98f);
                }

                // Top-right clockwise curved arrow (A -> 译)
                using (LinearGradientBrush gTop = new LinearGradientBrush(
                    new PointF(cardRect.Left + 98, cardRect.Top + 56),
                    new PointF(cardRect.Left + 144, cardRect.Top + 92),
                    Color.FromArgb(70, 141, 250),
                    Color.FromArgb(168, 111, 213)))
                using (Pen pTop = new Pen(gTop, 3.6f))
                {
                    pTop.StartCap = LineCap.Round;
                    pTop.EndCap = LineCap.Round;
                    pTop.LineJoin = LineJoin.Round;
                    g.DrawArc(pTop, cardRect.Left + 74f, cardRect.Top + 58f, 64f, 64f, 275f, 82f);
                    // Arrowhead at right-bottom end of arc
                    float ax = cardRect.Left + 137.5f;
                    float ay = cardRect.Top + 88f;
                    g.DrawLine(pTop, ax - 7.5f, ay - 6.5f, ax, ay);
                    g.DrawLine(pTop, ax + 6.5f, ay - 7.5f, ax, ay);
                }

                // Bottom-left counter-clockwise curved arrow (译 -> A)
                using (LinearGradientBrush gBot = new LinearGradientBrush(
                    new PointF(cardRect.Left + 58, cardRect.Top + 106),
                    new PointF(cardRect.Left + 102, cardRect.Top + 144),
                    Color.FromArgb(63, 136, 251),
                    Color.FromArgb(203, 104, 158)))
                using (Pen pBot = new Pen(gBot, 3.6f))
                {
                    pBot.StartCap = LineCap.Round;
                    pBot.EndCap = LineCap.Round;
                    pBot.LineJoin = LineJoin.Round;
                    g.DrawArc(pBot, cardRect.Left + 62f, cardRect.Top + 76f, 64f, 64f, 95f, 82f);
                    float bx = cardRect.Left + 62.5f;
                    float by = cardRect.Top + 110f;
                    g.DrawLine(pBot, bx - 6.5f, by + 7.5f, bx, by);
                    g.DrawLine(pBot, bx + 7.5f, by + 6.5f, bx, by);
                }
            }
            return bmp;
        }

        private static void DrawRadialTint(Graphics g, float cx, float cy, float radius, Color centerCol)
        {
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = centerCol;
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, centerCol.R, centerCol.G, centerCol.B) };
                    g.FillPath(pgb, gp);
                }
            }
        }

        private static Bitmap RenderTopLeftBracket(int size, float pad, float armH, float armV, float cornerR, float stroke)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float r = Math.Min(cornerR, Math.Min(armH, armV) * 0.45f);
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddLine(pad, pad + armV, pad, pad + r);
                    path.AddArc(pad, pad, r * 2f, r * 2f, 180f, 90f);
                    path.AddLine(pad + r, pad, pad + armH, pad);

                    using (LinearGradientBrush grad = new LinearGradientBrush(
                        new PointF(pad, pad),
                        new PointF(pad + armH, pad + armV),
                        Color.FromArgb(26, 123, 255),   // Gemini Blue
                        Color.FromArgb(138, 106, 242))) // Gemini Violet
                    using (Pen pen = new Pen(grad, stroke))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        g.DrawPath(pen, path);
                    }
                }
            }
            return bmp;
        }

        private static Bitmap RenderBottomRightBracket(int size, float pad, float armH, float armV, float cornerR, float stroke)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float rx = size - pad;
                float by = size - pad;
                float r = Math.Min(cornerR, Math.Min(armH, armV) * 0.45f);
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddLine(rx, by - armV, rx, by - r);
                    path.AddArc(rx - r * 2f, by - r * 2f, r * 2f, r * 2f, 0f, 90f);
                    path.AddLine(rx - r, by, rx - armH, by);

                    using (LinearGradientBrush grad = new LinearGradientBrush(
                        new PointF(rx - armH, by - armV),
                        new PointF(rx, by),
                        Color.FromArgb(138, 106, 242), // Gemini Violet
                        Color.FromArgb(225, 95, 117))) // Gemini Rose
                    using (Pen pen = new Pen(grad, stroke))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        g.DrawPath(pen, path);
                    }
                }
            }
            return bmp;
        }

        private static double Clamp01(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        private static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * t;
        }

        private static double EaseOutCubic(double t)
        {
            double inv = 1.0 - t;
            return 1.0 - inv * inv * inv;
        }

        private static double EaseOutQuint(double t)
        {
            double inv = 1.0 - t;
            return 1.0 - inv * inv * inv * inv * inv;
        }

        private static double EaseInOutCubic(double t)
        {
            return t < 0.5 ? 4.0 * t * t * t : 1.0 - Math.Pow(-2.0 * t + 2.0, 3.0) / 2.0;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _timer.Stop(); _timer.Dispose(); } catch { }
            try { _clock.Stop(); } catch { }
            try { if (_cardLayer != null && !_cardLayer.IsDisposed) { _cardLayer.Close(); _cardLayer.Dispose(); } } catch { }
            try { if (_tlLayer != null && !_tlLayer.IsDisposed) { _tlLayer.Close(); _tlLayer.Dispose(); } } catch { }
            try { if (_brLayer != null && !_brLayer.IsDisposed) { _brLayer.Close(); _brLayer.Dispose(); } } catch { }
            try { if (_baseCardBmp != null) { _baseCardBmp.Dispose(); _baseCardBmp = null; } } catch { }
        }
    }
}
