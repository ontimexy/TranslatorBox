using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GameTranslator
{
    /// <summary>
    /// Minimalist Apple monochrome rounded-rectangle floating control bar (Dynamic Island inspired).
    /// Nested rounded-rectangle language pod + crisp pill controls; zero browser overhead.
    /// </summary>
    public class MiniHudForm : Form
    {
        private readonly Label _statusDot;
        private readonly Label _statusLabel;
        private readonly AppleCardPanel _langPod;
        private readonly ApplePillButton _srcLangBtn;
        private readonly ApplePillButton _swapBtn;
        private readonly ApplePillButton _tgtLangBtn;
        private readonly ApplePillButton _hoverBtn;
        private readonly ApplePillButton _scanBtn;
        private readonly ApplePillButton _boxBtn;
        private readonly ApplePillButton _pauseBtn;
        private readonly ApplePillButton _settingsBtn;
        private readonly ApplePillButton _closeBtn;

        private ContextMenuStrip _srcLangMenu;
        private ContextMenuStrip _tgtLangMenu;

        private ApplePalette _pal = ApplePalette.Dark;
        private string _lastUiLang = "";
        private bool _dragging;
        private Point _dragOffset;
        private string _sourceLang = "en";
        private string _targetLang = "zh";
        private readonly uint _showHudMsgId;

        public event Action<string, string> LanguagePairSelected;
        public event Action LanguageSwapClicked;
        public event Action ToggleHoverClicked;
        public event Action ScanClicked;
        public event Action BoxSelectClicked;
        public event Action TogglePauseClicked;
        public event Action SettingsClicked;
        public event Action MinimizeToTrayClicked;
        public event Action ExternalShowRequested;

        public MiniHudForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = _pal.CanvasBg;
            Opacity = 0.95;
            DoubleBuffered = true;
            Size = new Size(650, 42);

            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(work.Right - Width - 20, work.Top + 16);

            _showHudMsgId = NativeMethods.RegisterWindowMessage("TranslatorBox_ShowMainHud_Msg");

            _statusDot = new Label();
            _statusDot.Text = "●";
            _statusDot.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            _statusDot.AutoSize = true;
            _statusDot.BackColor = Color.Transparent;
            _statusDot.Location = new Point(12, 13);
            _statusDot.Cursor = Cursors.SizeAll;

            _statusLabel = new Label();
            _statusLabel.Text = "翻译框 · 就绪";
            _statusLabel.Font = new Font(AppleDraw.UiFontFamily, 8.6f, FontStyle.Bold);
            _statusLabel.AutoSize = false;
            _statusLabel.BackColor = Color.Transparent;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.SetBounds(28, 9, 114, 24);
            _statusLabel.Cursor = Cursors.SizeAll;

            // Nested rounded-rectangle language pod: [ 英文 ▾ ] [ ⇄ ] [ 中文 ▾ ]
            _langPod = new AppleCardPanel();
            _langPod.CornerRadius = 11;
            _langPod.SetBounds(146, 6, 152, 30);

            _srcLangBtn = CreateHudPill("英文 ▾", 56, 3, 24);
            _srcLangBtn.CornerRadius = 8;
            _srcLangBtn.Font = new Font(AppleDraw.UiFontFamily, 8.3f, FontStyle.Bold);
            _srcLangBtn.Click += delegate
            {
                _srcLangMenu.Show(_srcLangBtn, new Point(0, _srcLangBtn.Height + 4));
            };

            _swapBtn = CreateHudPill("⇄", 28, 62, 24);
            _swapBtn.CornerRadius = 8;
            _swapBtn.Font = new Font("Segoe UI", 9.0f, FontStyle.Bold);
            _swapBtn.Click += delegate { if (LanguageSwapClicked != null) LanguageSwapClicked(); };

            _tgtLangBtn = CreateHudPill("中文 ▾", 56, 93, 24);
            _tgtLangBtn.CornerRadius = 8;
            _tgtLangBtn.Font = new Font(AppleDraw.UiFontFamily, 8.3f, FontStyle.Bold);
            _tgtLangBtn.Click += delegate
            {
                _tgtLangMenu.Show(_tgtLangBtn, new Point(0, _tgtLangBtn.Height + 4));
            };

            _langPod.Controls.AddRange(new Control[] { _srcLangBtn, _swapBtn, _tgtLangBtn });

            _hoverBtn = CreateHudPill("悬停", 62, 306, 28);
            _hoverBtn.Top = 7;
            _hoverBtn.CornerRadius = 10;
            _hoverBtn.Font = new Font(AppleDraw.UiFontFamily, 8.3f, FontStyle.Bold);
            _hoverBtn.ShowDot = true;
            _hoverBtn.Click += delegate { if (ToggleHoverClicked != null) ToggleHoverClicked(); };

            _scanBtn = CreateHudPill("扫屏 F9", 66, 374, 28);
            _scanBtn.Top = 7;
            _scanBtn.CornerRadius = 10;
            _scanBtn.Click += delegate { if (ScanClicked != null) ScanClicked(); };

            _boxBtn = CreateHudPill("框选 F2", 66, 446, 28);
            _boxBtn.Top = 7;
            _boxBtn.CornerRadius = 10;
            _boxBtn.Click += delegate { if (BoxSelectClicked != null) BoxSelectClicked(); };

            _pauseBtn = CreateHudPill("暂停", 44, 518, 28);
            _pauseBtn.Top = 7;
            _pauseBtn.CornerRadius = 10;
            _pauseBtn.Click += delegate { if (TogglePauseClicked != null) TogglePauseClicked(); };

            _settingsBtn = CreateHudPill("设置", 44, 568, 28);
            _settingsBtn.Top = 7;
            _settingsBtn.CornerRadius = 10;
            _settingsBtn.Click += delegate { if (SettingsClicked != null) SettingsClicked(); };

            _closeBtn = CreateHudPill("×", 26, 616, 28);
            _closeBtn.Top = 7;
            _closeBtn.CornerRadius = 10;
            _closeBtn.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);
            _closeBtn.Click += delegate { if (MinimizeToTrayClicked != null) MinimizeToTrayClicked(); };

            Controls.AddRange(new Control[]
            {
                _statusDot, _statusLabel, _langPod,
                _hoverBtn, _scanBtn, _boxBtn, _pauseBtn, _settingsBtn, _closeBtn
            });

            AttachDragHandlers(this);
            AttachDragHandlers(_statusDot);
            AttachDragHandlers(_statusLabel);

            RebuildLanguageMenus();
            ApplyTheme(_pal);

            Paint += OnHudPaint;
        }

        private static ApplePillButton CreateHudPill(string text, int width, int x, int height)
        {
            ApplePillButton b = new ApplePillButton();
            b.Text = text;
            b.SetBounds(x, 3, width, height);
            b.Font = new Font(AppleDraw.UiFontFamily, 8.2f, FontStyle.Regular);
            return b;
        }

        private void RebuildLanguageMenus()
        {
            if (_srcLangMenu != null) _srcLangMenu.Dispose();
            if (_tgtLangMenu != null) _tgtLangMenu.Dispose();
            _srcLangMenu = BuildSingleLangMenu(true);
            _tgtLangMenu = BuildSingleLangMenu(false);
        }

        private ContextMenuStrip BuildSingleLangMenu(bool isSource)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = _pal.CardBg;
            menu.ForeColor = _pal.TextPrimary;
            menu.ShowImageMargin = false;
            menu.Font = new Font(AppleDraw.UiFontFamily, 9.0f);
            menu.Padding = new Padding(2, 4, 2, 4);
            menu.Renderer = new AppleMenuRenderer(_pal);

            string[] langs = new string[] { "en", "ja", "zh" };

            for (int i = 0; i < langs.Length; i++)
            {
                string code = langs[i];
                ToolStripMenuItem item = new ToolStripMenuItem(UiStrings.GetDropdownLangName(code));
                item.Padding = new Padding(8, 4, 12, 4);
                item.Click += delegate
                {
                    string nextSrc = isSource ? code : _sourceLang;
                    string nextTgt = isSource ? _targetLang : code;

                    if (nextSrc == nextTgt)
                    {
                        if (isSource) nextTgt = _sourceLang;
                        else nextSrc = _targetLang;
                    }
                    if (nextSrc == nextTgt)
                    {
                        nextTgt = (nextSrc == "zh") ? "en" : "zh";
                    }

                    if (LanguagePairSelected != null)
                    {
                        LanguagePairSelected(nextSrc, nextTgt);
                    }
                };
                menu.Items.Add(item);
            }
            return menu;
        }

        private static string GetCompactLangName(string code)
        {
            if (string.Equals(code, "ja", StringComparison.OrdinalIgnoreCase)) return "日文";
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase)) return "中文";
            return "英文";
        }

        private void AttachDragHandlers(Control ctrl)
        {
            ctrl.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    _dragging = true;
                    _dragOffset = ctrl == this ? e.Location : new Point(e.X + ctrl.Left, e.Y + ctrl.Top);
                }
            };
            ctrl.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_dragging)
                {
                    Point screenPos = Cursor.Position;
                    Location = new Point(screenPos.X - _dragOffset.X, screenPos.Y - _dragOffset.Y);
                }
            };
            ctrl.MouseUp += delegate { _dragging = false; };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE
                            | NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.ApplyModernWindowChrome(Handle, _pal.IsDark, NativeMethods.DWMWCP_ROUND);
            AppleDraw.ApplyLegacyRoundedRegionIfNeeded(this, 13);
        }

        protected override void WndProc(ref Message m)
        {
            if (_showHudMsgId != 0 && (uint)m.Msg == _showHudMsgId)
            {
                if (ExternalShowRequested != null) ExternalShowRequested();
                return;
            }
            base.WndProc(ref m);
        }

        private void ApplyTheme(ApplePalette pal)
        {
            _pal = pal ?? ApplePalette.Dark;
            BackColor = _pal.CanvasBg;
            _statusLabel.ForeColor = _pal.TextPrimary;

            _langPod.ApplyPalette(_pal, false);
            _srcLangBtn.ApplyPalette(_pal);
            _srcLangBtn.IsActive = true; // Crisp high-contrast source language pill
            _swapBtn.ApplySubtlePalette(_pal);
            _tgtLangBtn.ApplyPalette(_pal);

            _hoverBtn.ApplyPalette(_pal);
            _scanBtn.ApplyPalette(_pal);
            _boxBtn.ApplyPalette(_pal);
            _pauseBtn.ApplyPalette(_pal);
            _settingsBtn.ApplyPalette(_pal);
            _closeBtn.ApplySubtlePalette(_pal);

            RebuildLanguageMenus();
            if (IsHandleCreated)
            {
                NativeMethods.ApplyModernWindowChrome(Handle, _pal.IsDark, NativeMethods.DWMWCP_ROUND);
            }
            Invalidate();
        }

        private void OnHudPaint(object sender, PaintEventArgs e)
        {
            AppleDraw.PaintCanvasGradient(e.Graphics, ClientRectangle, _pal, 12f, true);
        }

        public void UpdateStatus(bool isPaused, bool isSourceLangActive, bool isOneShotArmed, int cachedWordCount, AppConfig cfg, bool ocrReady)
        {
            ApplePalette targetPal = ApplePalette.ForConfig(cfg);
            bool uiLangChanged = !string.Equals(_lastUiLang, UiStrings.CurrentLang, StringComparison.Ordinal);
            if (targetPal.IsDark != _pal.IsDark)
            {
                ApplyTheme(targetPal);
                _lastUiLang = UiStrings.CurrentLang;
            }
            else if (uiLangChanged)
            {
                RebuildLanguageMenus();
                _lastUiLang = UiStrings.CurrentLang;
            }

            string src = cfg != null ? AppConfig.NormalizeLang(cfg.SourceLanguage, "en") : "en";
            string tgt = cfg != null ? AppConfig.NormalizeLang(cfg.TargetLanguage, "zh") : "zh";
            _sourceLang = src;
            _targetLang = tgt;

            _srcLangBtn.Text = UiStrings.GetCompactLangName(src) + " ▾";
            _tgtLangBtn.Text = UiStrings.GetCompactLangName(tgt) + " ▾";

            bool hoverOn = cfg != null && cfg.HoverEnabled;
            _hoverBtn.Text = UiStrings.T("hud.hover");
            _hoverBtn.IsActive = hoverOn;
            _hoverBtn.DotColor = hoverOn ? _pal.TextOnActive : _pal.TextMuted;

            string scanKey = cfg != null ? HotkeySpec.ShortLabel(cfg.HotkeyFullScan) : "F9";
            string boxKey = cfg != null ? HotkeySpec.ShortLabel(cfg.HotkeyBoxSelect) : "F2";
            string pauseKey = cfg != null ? HotkeySpec.ShortLabel(cfg.HotkeyTogglePause) : "F8";

            string scanBase = UiStrings.T("hud.scan");
            string boxBase = UiStrings.T("hud.box");
            _scanBtn.Text = string.IsNullOrEmpty(scanKey) || scanKey.Length > 3 ? scanBase : (scanBase + " " + scanKey);
            _boxBtn.Text = string.IsNullOrEmpty(boxKey) || boxKey.Length > 3 ? boxBase : (boxBase + " " + boxKey);
            _boxBtn.IsActive = isOneShotArmed;
            _settingsBtn.Text = UiStrings.T("hud.settings");

            string pair = UiStrings.GetPairCompact(cfg);
            string srcShort = UiStrings.GetCompactLangName(src);

            if (isPaused)
            {
                _statusDot.ForeColor = _pal.TextMuted;
                _statusLabel.Text = string.IsNullOrEmpty(pauseKey) ? UiStrings.T("hud.st_paused") : UiStrings.F("hud.st_paused_k", pauseKey);
                _pauseBtn.Text = UiStrings.T("hud.resume");
                _pauseBtn.IsActive = true;
            }
            else if (isOneShotArmed)
            {
                _statusDot.ForeColor = _pal.TextPrimary;
                _statusLabel.Text = UiStrings.F("hud.st_armed", pair);
                _pauseBtn.Text = UiStrings.T("hud.pause");
                _pauseBtn.IsActive = false;
            }
            else if (!ocrReady && (cfg == null || !cfg.UseAiVisionForBoxSelect || string.IsNullOrWhiteSpace(cfg.ApiKey)))
            {
                _statusDot.ForeColor = _pal.TextMuted;
                _statusLabel.Text = UiStrings.F("hud.st_no_ocr", srcShort);
                _pauseBtn.Text = UiStrings.T("hud.pause");
                _pauseBtn.IsActive = false;
            }
            else if (isSourceLangActive)
            {
                _statusDot.ForeColor = _pal.TextPrimary;
                _statusLabel.Text = cachedWordCount > 0
                    ? UiStrings.F("hud.st_words", cachedWordCount)
                    : UiStrings.F("hud.st_pair", pair);
                _pauseBtn.Text = UiStrings.T("hud.pause");
                _pauseBtn.IsActive = false;
            }
            else
            {
                _statusDot.ForeColor = _pal.TextPrimary;
                string mod = cfg != null ? HotkeySpec.ShortLabel(cfg.SelectModifier) : "Ctrl";
                if (string.IsNullOrEmpty(mod)) mod = "Ctrl";
                _statusLabel.Text = UiStrings.F("hud.st_hold", mod);
                _pauseBtn.Text = UiStrings.T("hud.pause");
                _pauseBtn.IsActive = false;
            }
        }

        public bool ContainsScreenPoint(Point screenPt)
        {
            if (Visible && Bounds.Contains(screenPt)) return true;
            if (_srcLangMenu != null && _srcLangMenu.Visible && _srcLangMenu.Bounds.Contains(screenPt)) return true;
            if (_tgtLangMenu != null && _tgtLangMenu.Visible && _tgtLangMenu.Bounds.Contains(screenPt)) return true;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_srcLangMenu != null) _srcLangMenu.Dispose();
                if (_tgtLangMenu != null) _tgtLangMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
