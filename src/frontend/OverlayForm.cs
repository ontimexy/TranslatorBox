using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GameTranslator
{
    /// <summary>
    /// Ultra-lightweight click-through overlay for monochrome rounded-rectangle box selection,
    /// hover word outline, and subtle corner viewfinder markers.
    /// </summary>
    public class OverlayForm : Form
    {
        private static readonly Color ChromaKeyColor = Color.FromArgb(255, 1, 2, 3);

        private bool _showVirtualFrame;
        private bool _isSourceLangActive;
        private string _sourceLang = "en";
        private string _pairLabel = "英→中";
        private bool _isPaused;
        private bool _isOneShotArmed;
        private Rectangle _selectionRect = Rectangle.Empty;
        private Rectangle _hoverWordRect = Rectangle.Empty;
        private List<Rectangle> _flashWordRects = new List<Rectangle>();
        private Timer _flashTimer;
        private int _flashTicksRemaining;

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = ChromaKeyColor;
            TransparencyKey = ChromaKeyColor;
            DoubleBuffered = true;

            Bounds = ScreenCapture.GetVirtualScreenBounds();

            _flashTimer = new Timer();
            _flashTimer.Interval = 250;
            _flashTimer.Tick += OnFlashTimerTick;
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

        public void SyncScreenBounds()
        {
            Rectangle vs = ScreenCapture.GetVirtualScreenBounds();
            if (Bounds != vs) Bounds = vs;
        }

        public void SetOverlayState(bool showVirtualFrame, bool isSourceLangActive, string sourceLang, string pairLabel, bool isPaused, bool isOneShotArmed)
        {
            bool changed = (_showVirtualFrame != showVirtualFrame) ||
                           (_isSourceLangActive != isSourceLangActive) ||
                           (_sourceLang != sourceLang) ||
                           (_pairLabel != pairLabel) ||
                           (_isPaused != isPaused) ||
                           (_isOneShotArmed != isOneShotArmed);

            _showVirtualFrame = showVirtualFrame;
            _isSourceLangActive = isSourceLangActive;
            _sourceLang = sourceLang ?? "en";
            _pairLabel = pairLabel ?? "英→中";
            _isPaused = isPaused;
            _isOneShotArmed = isOneShotArmed;

            if (changed) Invalidate();
        }

        public void SetSelectionRect(Rectangle screenRect)
        {
            _selectionRect = screenRect;
            Invalidate();
        }

        public void ClearSelectionRect()
        {
            if (!_selectionRect.IsEmpty)
            {
                _selectionRect = Rectangle.Empty;
                Invalidate();
            }
        }

        public void SetHoverWordRect(Rectangle screenRect)
        {
            if (_hoverWordRect != screenRect)
            {
                _hoverWordRect = screenRect;
                Invalidate();
            }
        }

        public void FlashDetectedWords(List<OcrWordBox> words)
        {
            _flashWordRects.Clear();
            if (words != null)
            {
                int limit = Math.Min(words.Count, 120);
                for (int i = 0; i < limit; i++) _flashWordRects.Add(words[i].Bounds);
            }
            _flashTicksRemaining = 5;
            _flashTimer.Stop();
            _flashTimer.Start();
            Invalidate();
        }

        private void OnFlashTimerTick(object sender, EventArgs e)
        {
            _flashTicksRemaining--;
            if (_flashTicksRemaining <= 0)
            {
                _flashTimer.Stop();
                _flashWordRects.Clear();
                Invalidate();
            }
        }

        private Rectangle ScreenToOverlay(Rectangle screenRect)
        {
            return new Rectangle(screenRect.X - Left, screenRect.Y - Top, screenRect.Width, screenRect.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color crispWhite = Color.FromArgb(255, 244, 244, 248);
            Color deepBlack = Color.FromArgb(255, 14, 14, 17);

            if (!_isPaused && (_isOneShotArmed || (_showVirtualFrame && _isSourceLangActive)))
            {
                Rectangle primary = ScreenToOverlay(Screen.PrimaryScreen.Bounds);
                DrawCornerFrame(g, primary, crispWhite, deepBlack, _isOneShotArmed ? 3 : 2, 28);

                if (_isOneShotArmed)
                {
                    DrawTopBanner(
                        g,
                        primary,
                        string.Format("翻译框 · 框选模式（{0}）  拖拽框选文字，右键或 Esc 取消", _pairLabel),
                        deepBlack,
                        crispWhite
                    );
                }
            }

            if (_flashWordRects.Count > 0)
            {
                using (Pen scanPen = new Pen(crispWhite, 1.5f))
                {
                    scanPen.DashStyle = DashStyle.Dot;
                    for (int i = 0; i < _flashWordRects.Count; i++)
                    {
                        Rectangle r = ScreenToOverlay(_flashWordRects[i]);
                        using (GraphicsPath p = AppleDraw.CreateRoundedRectPath(r, 4f))
                        {
                            g.DrawPath(scanPen, p);
                        }
                    }
                }
            }

            if (!_hoverWordRect.IsEmpty && !_isPaused)
            {
                Rectangle local = ScreenToOverlay(Rectangle.Inflate(_hoverWordRect, 3, 2));
                using (GraphicsPath p = AppleDraw.CreateRoundedRectPath(local, 5f))
                using (Pen shadowPen = new Pen(deepBlack, 3f))
                using (Pen wordPen = new Pen(crispWhite, 1.6f))
                {
                    g.DrawPath(shadowPen, p);
                    g.DrawPath(wordPen, p);
                }
            }

            if (!_selectionRect.IsEmpty && _selectionRect.Width > 1 && _selectionRect.Height > 1)
            {
                Rectangle local = ScreenToOverlay(_selectionRect);
                float radius = Math.Min(10f, Math.Min(local.Width, local.Height) * 0.25f);
                using (GraphicsPath outerPath = AppleDraw.CreateRoundedRectPath(local, radius))
                using (Pen blackHalo = new Pen(deepBlack, 3.6f))
                using (Pen whiteStroke = new Pen(crispWhite, 2.0f))
                {
                    g.DrawPath(blackHalo, outerPath);
                    g.DrawPath(whiteStroke, outerPath);
                }

                string dimText = string.Format("{0} · {1}×{2}", _pairLabel, _selectionRect.Width, _selectionRect.Height);
                using (Font badgeFont = new Font(AppleDraw.UiFontFamily, 8.5f, FontStyle.Bold))
                {
                    SizeF sz = g.MeasureString(dimText, badgeFont);
                    int bx = local.Left;
                    int by = Math.Max(6, local.Top - (int)sz.Height - 10);
                    RectangleF badgeRect = new RectangleF(bx, by, sz.Width + 14, sz.Height + 6);
                    AppleDraw.FillAndDrawRoundedRect(g, badgeRect, 8f, deepBlack, Color.FromArgb(255, 72, 72, 80), 1f);
                    using (SolidBrush fg = new SolidBrush(crispWhite))
                    {
                        g.DrawString(dimText, badgeFont, fg, bx + 7, by + 3);
                    }
                }
            }
        }

        private static void DrawCornerFrame(Graphics g, Rectangle bounds, Color color, Color outlineColor, int thickness, int cornerLen)
        {
            int pad = 6;
            int left = bounds.Left + pad;
            int top = bounds.Top + pad;
            int right = bounds.Right - pad - 1;
            int bottom = bounds.Bottom - pad - 1;

            using (Pen backPen = new Pen(outlineColor, thickness + 2))
            using (Pen pen = new Pen(color, thickness))
            {
                backPen.StartCap = LineCap.Round;
                backPen.EndCap = LineCap.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;

                Pen[] passes = new Pen[] { backPen, pen };
                for (int i = 0; i < passes.Length; i++)
                {
                    Pen p = passes[i];
                    g.DrawLine(p, left, top, left + cornerLen, top);
                    g.DrawLine(p, left, top, left, top + cornerLen);
                    g.DrawLine(p, right - cornerLen, top, right, top);
                    g.DrawLine(p, right, top, right, top + cornerLen);
                    g.DrawLine(p, left, bottom, left + cornerLen, bottom);
                    g.DrawLine(p, left, bottom - cornerLen, left, bottom);
                    g.DrawLine(p, right - cornerLen, bottom, right, bottom);
                    g.DrawLine(p, right, bottom - cornerLen, right, bottom);
                }
            }
        }

        private static void DrawTopBanner(Graphics g, Rectangle bounds, string text, Color bgColor, Color textColor)
        {
            using (Font font = new Font(AppleDraw.UiFontFamily, 9.5f, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(text, font);
                int w = (int)sz.Width + 30;
                int h = (int)sz.Height + 14;
                int x = bounds.Left + (bounds.Width - w) / 2;
                int y = bounds.Top + 16;
                RectangleF rect = new RectangleF(x, y, w, h);
                AppleDraw.FillAndDrawRoundedRect(g, rect, h * 0.5f, bgColor, Color.FromArgb(255, 76, 76, 84), 1.2f);
                using (SolidBrush fg = new SolidBrush(textColor))
                {
                    g.DrawString(text, font, fg, x + 15, y + 7);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _flashTimer != null)
            {
                _flashTimer.Stop();
                _flashTimer.Dispose();
                _flashTimer = null;
            }
            base.Dispose(disposing);
        }
    }
}
