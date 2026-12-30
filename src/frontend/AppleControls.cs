using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace GameTranslator
{
    /// <summary>
    /// Tactile silky rounded-rectangle card with multi-layer feathered ambient drop shadow,
    /// subtle vertical sheen gradient, and top inner specular rim highlight.
    /// </summary>
    public class AppleCardPanel : Panel
    {
        private ApplePalette _palette = ApplePalette.Dark;
        private bool _isNestedSubCard;

        public int CornerRadius { get; set; }
        public Color FillColor { get; set; }
        public Color FillBottomColor { get; set; }
        public Color BorderColor { get; set; }
        public Color DividerColor { get; set; }
        public float BorderWidth { get; set; }
        public int DividerInsetX { get; set; }
        public bool EnableShadow { get; set; }
        public List<int> DividerYs { get; private set; }

        public AppleCardPanel()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true
            );
            BackColor = Color.Transparent;
            CornerRadius = 15;
            BorderWidth = 1f;
            DividerInsetX = 18;
            EnableShadow = false;
            DividerYs = new List<int>();
            ApplyPalette(ApplePalette.Dark, false);
        }

        public void ApplyPalette(ApplePalette pal, bool isNestedSubCard)
        {
            _palette = pal ?? ApplePalette.Dark;
            _isNestedSubCard = isNestedSubCard;
            FillColor = isNestedSubCard ? _palette.SubCardBg : _palette.CardBg;
            FillBottomColor = isNestedSubCard ? _palette.SubCardBgBottom : _palette.CardBgBottom;
            BorderColor = isNestedSubCard ? _palette.SubBorder : _palette.CardBorder;
            DividerColor = _palette.Divider;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float padL = EnableShadow ? 4f : 0.5f;
            float padT = EnableShadow ? 1.5f : 0.5f;
            float padR = EnableShadow ? 4.5f : 1.0f;
            float padB = EnableShadow ? 7.5f : 1.0f;

            RectangleF cardRect = new RectangleF(
                padL,
                padT,
                Math.Max(2f, Width - padL - padR),
                Math.Max(2f, Height - padT - padB)
            );

            // 1. Multi-layer soft ambient drop shadow
            if (EnableShadow)
            {
                AppleDraw.DrawSoftCardShadow(g, cardRect, CornerRadius, _palette);
            }

            // 2. Silky vertical gradient card body + hairline border
            Color topCol = FillColor;
            Color botCol = FillBottomColor.A > 0 ? FillBottomColor : FillColor;
            AppleDraw.FillGradientRoundedRect(g, cardRect, CornerRadius, topCol, botCol, false, BorderColor, BorderWidth);

            // 3. Delicate inner top specular highlight ("润" porcelain/glass rim)
            if (cardRect.Width > 16f && cardRect.Height > 16f && _palette.CardTopHighlight.A > 0 && !_isNestedSubCard)
            {
                RectangleF innerRim = new RectangleF(cardRect.X + 1f, cardRect.Y + 1f, cardRect.Width - 2f, cardRect.Height - 2f);
                using (GraphicsPath rimPath = AppleDraw.CreateRoundedRectPath(innerRim, Math.Max(2f, CornerRadius - 1f)))
                using (LinearGradientBrush rimGrad = new LinearGradientBrush(
                    new PointF(innerRim.Left, innerRim.Top),
                    new PointF(innerRim.Left, innerRim.Top + Math.Min(28f, innerRim.Height * 0.45f)),
                    _palette.CardTopHighlight,
                    Color.FromArgb(0, _palette.CardTopHighlight.R, _palette.CardTopHighlight.G, _palette.CardTopHighlight.B)))
                using (Pen rimPen = new Pen(rimGrad, 1.1f))
                {
                    g.DrawPath(rimPen, rimPath);
                }
            }

            // 4. Clean inset row dividers
            if (DividerYs.Count > 0 && DividerColor.A > 0)
            {
                using (Pen dp = new Pen(DividerColor, 1f))
                {
                    float x1 = cardRect.Left + DividerInsetX;
                    float x2 = cardRect.Right - DividerInsetX;
                    for (int i = 0; i < DividerYs.Count; i++)
                    {
                        int y = DividerYs[i];
                        if (y > cardRect.Top + 4 && y < cardRect.Bottom - 4)
                        {
                            g.DrawLine(dp, x1, y, x2, y);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Crisp tactile rounded pill button with smooth hover, subtle sheen, and gradient active state.
    /// </summary>
    public class ApplePillButton : Control
    {
        private ApplePalette _palette = ApplePalette.Dark;
        private bool _hovered;
        private bool _pressed;
        private bool _isActive;
        private bool _isPrimary;
        private bool _leftAlign;
        private bool _subtleMode;
        private int _cornerRadius = 10;
        private bool _showDot;
        private Color _dotColor = Color.White;

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public bool IsActive
        {
            get { return _isActive; }
            set { if (_isActive != value) { _isActive = value; Invalidate(); } }
        }

        public bool IsPrimary
        {
            get { return _isPrimary; }
            set { if (_isPrimary != value) { _isPrimary = value; Invalidate(); } }
        }

        public bool LeftAlign
        {
            get { return _leftAlign; }
            set { _leftAlign = value; Invalidate(); }
        }

        public bool ShowDot
        {
            get { return _showDot; }
            set { _showDot = value; Invalidate(); }
        }

        public Color DotColor
        {
            get { return _dotColor; }
            set { _dotColor = value; Invalidate(); }
        }

        public ApplePillButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true
            );
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Regular);
            TabStop = false;
        }

        public void ApplyPalette(ApplePalette pal)
        {
            _palette = pal ?? ApplePalette.Dark;
            _subtleMode = false;
            Invalidate();
        }

        public void ApplySubtlePalette(ApplePalette pal)
        {
            _palette = pal ?? ApplePalette.Dark;
            _subtleMode = true;
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (_pressed) { _pressed = false; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            bool inverted = _isActive || _isPrimary;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fg;

            if (inverted)
            {
                fg = _palette.TextOnActive;
                Color gStart = _palette.ActiveGradStart;
                Color gEnd = _palette.ActiveGradEnd;
                if (_pressed)
                {
                    gStart = Color.FromArgb(225, gStart);
                    gEnd = Color.FromArgb(225, gEnd);
                }
                else if (_hovered)
                {
                    gStart = Color.FromArgb(242, gStart);
                    gEnd = Color.FromArgb(242, gEnd);
                }

                AppleDraw.FillGradientRoundedRect(g, rect, _cornerRadius, gStart, gEnd, true, Color.Transparent, 0f);

                // Subtle top specular sheen on active pills for a plump tactile button feel
                if (rect.Height >= 18f)
                {
                    RectangleF hiRect = new RectangleF(rect.X + 1f, rect.Y + 1f, rect.Width - 2f, rect.Height - 2f);
                    using (GraphicsPath hp = AppleDraw.CreateRoundedRectPath(hiRect, Math.Max(2f, _cornerRadius - 1f)))
                    using (Pen hpen = new Pen(Color.FromArgb(_palette.IsDark ? 45 : 70, 255, 255, 255), 1f))
                    {
                        g.DrawPath(hpen, hp);
                    }
                }
            }
            else
            {
                Color bg = _subtleMode
                    ? ((_hovered || _pressed) ? _palette.HoverBg : Color.Transparent)
                    : ((_hovered || _pressed) ? _palette.HoverBg : _palette.SubCardBg);
                Color border = _subtleMode ? Color.Transparent : _palette.SubBorder;
                fg = _subtleMode ? (_hovered ? _palette.TextPrimary : _palette.TextSecondary) : _palette.TextPrimary;

                float bw = border.A > 0 ? 1f : 0f;
                AppleDraw.FillAndDrawRoundedRect(g, rect, _cornerRadius, bg, border, bw);
            }

            int textLeftPad = _leftAlign ? 14 : 4;
            if (_showDot)
            {
                int dotSize = 6;
                int dotX = _leftAlign ? 12 : 9;
                int dotY = (Height - dotSize) / 2;
                using (SolidBrush db = new SolidBrush(_dotColor))
                {
                    g.FillEllipse(db, dotX, dotY, dotSize, dotSize);
                }
                textLeftPad = dotX + dotSize + 5;
            }

            Rectangle textRect = new Rectangle(textLeftPad, 0, Math.Max(1, Width - textLeftPad - (_leftAlign ? 10 : 4)), Height);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            flags |= _leftAlign ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g, Text ?? "", Font, textRect, fg, flags);
        }
    }

    /// <summary>
    /// Silky tactile Apple capsule toggle switch with soft knob shadow and gradient ON track.
    /// </summary>
    public class AppleToggleSwitch : Control
    {
        private bool _checked;
        private bool _hovered;
        private ApplePalette _palette = ApplePalette.Dark;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public AppleToggleSwitch()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true
            );
            BackColor = Color.Transparent;
            Size = new Size(44, 24);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        public void ApplyPalette(ApplePalette pal)
        {
            _palette = pal ?? ApplePalette.Dark;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); Checked = !Checked; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float w = Width - 1f;
            float h = Height - 1f;
            float radius = h * 0.5f;
            RectangleF trackRect = new RectangleF(0.5f, 0.5f, w - 0.5f, h - 0.5f);

            if (_checked)
            {
                AppleDraw.FillGradientRoundedRect(g, trackRect, radius, _palette.ActiveGradStart, _palette.ActiveGradEnd, true, Color.Transparent, 0f);
            }
            else
            {
                Color track = _hovered ? _palette.HoverBg : _palette.ToggleTrackOff;
                AppleDraw.FillAndDrawRoundedRect(g, trackRect, radius, track, _palette.SubBorder, 1f);
            }

            float pad = 3.0f;
            float knobD = h - pad * 2f;
            float knobX = _checked ? (w - pad - knobD) : pad;
            float knobY = pad + 0.25f;

            // Subtle knob drop shadow
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(_palette.IsDark ? 60 : 32, 0, 0, 0)))
            {
                g.FillEllipse(sb, knobX, knobY + 1.1f, knobD, knobD);
            }

            Color knobColor = _checked ? _palette.ToggleKnobOn : _palette.ToggleKnobOff;
            using (SolidBrush kb = new SolidBrush(knobColor))
            {
                g.FillEllipse(kb, knobX, knobY, knobD, knobD);
            }
        }
    }

    /// <summary>
    /// Sleek Apple slider with gradient active bar and plush circular thumb with soft shadow.
    /// </summary>
    public class AppleSlider : Control
    {
        private int _minimum = 0;
        private int _maximum = 100;
        private int _value = 50;
        private bool _dragging;
        private bool _hovered;
        private ApplePalette _palette = ApplePalette.Dark;

        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _minimum; }
            set { _minimum = value; if (_value < _minimum) _value = _minimum; Invalidate(); }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = value; if (_value > _maximum) _value = _maximum; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_minimum, Math.Min(_maximum, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        public AppleSlider()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true
            );
            BackColor = Color.Transparent;
            Size = new Size(180, 26);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        public void ApplyPalette(ApplePalette pal)
        {
            _palette = pal ?? ApplePalette.Dark;
            Invalidate();
        }

        private void UpdateValueFromX(int mouseX)
        {
            int pad = 10;
            int usable = Math.Max(1, Width - pad * 2);
            double ratio = (double)(mouseX - pad) / usable;
            if (ratio < 0.0) ratio = 0.0;
            if (ratio > 1.0) ratio = 1.0;
            Value = _minimum + (int)Math.Round(ratio * (_maximum - _minimum));
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _dragging = true; UpdateValueFromX(e.X); } }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_dragging) UpdateValueFromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragging = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            int pad = 10;
            float trackH = 5f;
            float trackY = (Height - trackH) * 0.5f;
            float trackW = Math.Max(1f, Width - pad * 2f);

            double ratio = (_maximum > _minimum) ? ((double)(_value - _minimum) / (_maximum - _minimum)) : 0.0;
            float fillW = (float)(trackW * ratio);

            AppleDraw.FillRoundedRect(g, new RectangleF(pad, trackY, trackW, trackH), 2.5f, _palette.ToggleTrackOff);
            if (fillW > 2f)
            {
                AppleDraw.FillGradientRoundedRect(g, new RectangleF(pad, trackY, fillW, trackH), 2.5f, _palette.ActiveGradStart, _palette.ActiveGradEnd, true, Color.Transparent, 0f);
            }

            float thumbD = (_dragging || _hovered) ? 17f : 15f;
            float thumbX = pad + fillW - thumbD * 0.5f;
            float thumbY = (Height - thumbD) * 0.5f;

            // Soft thumb drop shadow
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(_palette.IsDark ? 80 : 40, 30, 40, 75)))
            {
                g.FillEllipse(sb, thumbX, thumbY + 1.4f, thumbD, thumbD);
            }

            Color knobFill = Color.White;
            Color knobRing = _palette.ActiveGradStart;
            using (SolidBrush tb = new SolidBrush(knobFill))
            using (Pen tp = new Pen(knobRing, 1.8f))
            {
                g.FillEllipse(tb, thumbX, thumbY, thumbD, thumbD);
                g.DrawEllipse(tp, thumbX, thumbY, thumbD, thumbD);
            }
        }
    }

    /// <summary>
    /// Rounded-rectangle text input wrapper hosting a native Win32 borderless TextBox for full IME support.
    /// </summary>
    public class AppleTextInput : Panel
    {
        private readonly TextBox _inner;
        private ApplePalette _palette = ApplePalette.Dark;
        private bool _focused;

        public TextBox InnerBox { get { return _inner; } }
        public int CornerRadius { get; set; }

        public string InputText
        {
            get { return _inner.Text; }
            set { _inner.Text = value ?? ""; }
        }

        public AppleTextInput(bool multiline)
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true
            );
            BackColor = Color.Transparent;
            CornerRadius = 10;
            Padding = multiline ? new Padding(10, 8, 10, 8) : new Padding(10, 6, 10, 6);

            _inner = new TextBox();
            _inner.BorderStyle = BorderStyle.None;
            _inner.Multiline = multiline;
            _inner.WordWrap = multiline;
            _inner.Dock = DockStyle.Fill;
            _inner.Font = new Font(AppleDraw.UiFontFamily, 9.2f);
            _inner.GotFocus += delegate { _focused = true; Invalidate(); };
            _inner.LostFocus += delegate { _focused = false; Invalidate(); };
            Controls.Add(_inner);

            ApplyPalette(ApplePalette.Dark);
        }

        public void ApplyPalette(ApplePalette pal)
        {
            _palette = pal ?? ApplePalette.Dark;
            _inner.BackColor = _palette.InputBg;
            _inner.ForeColor = _palette.TextPrimary;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color border = _focused ? _palette.FocusBorder : _palette.SubBorder;
            AppleDraw.FillAndDrawRoundedRect(
                e.Graphics,
                new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f),
                CornerRadius,
                _palette.InputBg,
                border,
                _focused ? 1.4f : 1f
            );
        }
    }

    /// <summary>
    /// Apple-style rounded keycap pill for recording global keyboard keys AND mouse side/middle buttons.
    /// Supports both Hold-to-Drag mode (AllowSingleModifier = true, defaults to Ctrl) and trigger combo mode.
    /// </summary>
    public class AppleHotkeyPill : Control
    {
        private string _recordedValue = "None";
        private bool _isRecording;
        private bool _hovered;
        private ApplePalette _palette = ApplePalette.Dark;

        public bool AllowSingleModifier { get; set; }
        public string EmptyFallbackValue { get; set; }
        public event EventHandler HotkeyChanged;

        public string HotkeyValue
        {
            get { return _recordedValue; }
            set
            {
                string next = string.IsNullOrWhiteSpace(value) ? (EmptyFallbackValue ?? "None") : value.Trim();
                if (!string.Equals(_recordedValue, next, StringComparison.Ordinal))
                {
                    _recordedValue = next;
                    Invalidate();
                    if (HotkeyChanged != null) HotkeyChanged(this, EventArgs.Empty);
                }
                else
                {
                    Invalidate();
                }
            }
        }

        public AppleHotkeyPill()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable |
                ControlStyles.SupportsTransparentBackColor,
                true
            );
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Bold);
            Size = new Size(140, 30);
            EmptyFallbackValue = "None";
        }

        public void ApplyPalette(ApplePalette pal)
        {
            _palette = pal ?? ApplePalette.Dark;
            Invalidate();
        }

        private void StopRecording(bool blurFocus)
        {
            _isRecording = false;
            Capture = false;
            Invalidate();
            if (blurFocus && Parent != null) Parent.Focus();
        }

        protected override bool IsInputKey(Keys keyData) { return true; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (_isRecording)
            {
                if (e.Button == MouseButtons.XButton1 || e.Button == MouseButtons.XButton2 || e.Button == MouseButtons.Middle)
                {
                    bool ctrl = (ModifierKeys & Keys.Control) == Keys.Control;
                    bool alt = (ModifierKeys & Keys.Alt) == Keys.Alt;
                    bool shift = (ModifierKeys & Keys.Shift) == Keys.Shift;
                    string formattedMouse = HotkeySpec.FormatMouseButton(e.Button, ctrl, alt, shift, !AllowSingleModifier);
                    if (!string.IsNullOrEmpty(formattedMouse))
                    {
                        HotkeyValue = formattedMouse;
                        StopRecording(true);
                        return;
                    }
                }
                if (e.Button == MouseButtons.Right || (e.Button == MouseButtons.Left && !ClientRectangle.Contains(e.Location)))
                {
                    StopRecording(true);
                    return;
                }
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                Focus();
                _isRecording = true;
                Capture = true;
                Invalidate();
            }
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            if (_isRecording)
            {
                _isRecording = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!_isRecording) return;

            e.SuppressKeyPress = true;
            e.Handled = true;

            if (e.KeyCode == Keys.Escape)
            {
                StopRecording(true);
                return;
            }

            if (e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete)
            {
                HotkeyValue = EmptyFallbackValue ?? "None";
                StopRecording(true);
                return;
            }

            if (AllowSingleModifier)
            {
                string holdKey = HotkeySpec.FormatHoldKey(e.KeyCode);
                if (!string.IsNullOrEmpty(holdKey))
                {
                    HotkeyValue = holdKey;
                    StopRecording(true);
                }
                return;
            }

            string formatted = HotkeySpec.Format(e.KeyData);
            if (!string.IsNullOrEmpty(formatted))
            {
                HotkeyValue = formatted;
                StopRecording(true);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            bool isUnset = string.Equals(_recordedValue, "None", StringComparison.OrdinalIgnoreCase);
            string display = _isRecording ? UiStrings.T("hk.recording") : HotkeySpec.DisplayLabel(_recordedValue);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            Color fg;
            if (_isRecording)
            {
                AppleDraw.FillGradientRoundedRect(g, rect, 9f, _palette.ActiveGradStart, _palette.ActiveGradEnd, true, Color.Transparent, 0f);
                fg = _palette.TextOnActive;
            }
            else
            {
                Color bg = _hovered ? _palette.HoverBg : _palette.InputBg;
                AppleDraw.FillAndDrawRoundedRect(g, rect, 9f, bg, _palette.SubBorder, 1f);
                fg = isUnset ? _palette.TextMuted : _palette.TextPrimary;
            }

            TextRenderer.DrawText(
                g,
                display,
                Font,
                ClientRectangle,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            );
        }
    }

    /// <summary>
    /// Custom Apple ToolStrip renderer with gradient hover pills for dropdown menus.
    /// </summary>
    public class AppleMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly ApplePalette _pal;

        public AppleMenuRenderer(ApplePalette pal) : base(new AppleMenuColorTable(pal))
        {
            _pal = pal ?? ApplePalette.Dark;
            RoundedEdges = true;
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            RectangleF rect = new RectangleF(4, 2, e.Item.Width - 8, e.Item.Height - 4);
            if (e.Item.Selected)
            {
                AppleDraw.FillGradientRoundedRect(e.Graphics, rect, 7f, _pal.ActiveGradStart, _pal.ActiveGradEnd, true, Color.Transparent, 0f);
            }
            else
            {
                using (SolidBrush br = new SolidBrush(_pal.CardBg))
                {
                    e.Graphics.FillRectangle(br, new Rectangle(0, 0, e.Item.Width, e.Item.Height));
                }
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? _pal.TextOnActive : _pal.TextPrimary;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen p = new Pen(_pal.WindowBorder, 1f))
            {
                e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
        }

        private class AppleMenuColorTable : ProfessionalColorTable
        {
            private readonly ApplePalette _p;
            public AppleMenuColorTable(ApplePalette p) { _p = p ?? ApplePalette.Dark; }
            public override Color ToolStripDropDownBackground { get { return _p.CardBg; } }
            public override Color MenuBorder { get { return _p.WindowBorder; } }
            public override Color MenuItemBorder { get { return Color.Transparent; } }
            public override Color MenuItemSelected { get { return _p.ActiveBg; } }
            public override Color ImageMarginGradientBegin { get { return _p.CardBg; } }
            public override Color ImageMarginGradientMiddle { get { return _p.CardBg; } }
            public override Color ImageMarginGradientEnd { get { return _p.CardBg; } }
        }
    }
}
