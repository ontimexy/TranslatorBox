using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace GameTranslator
{
    /// <summary>
    /// Minimalist Apple monochrome layered rounded-rectangle card Settings window.
    /// Outer rounded frame -> Sidebar card + Scrollable layered rounded-rectangle section cards
    /// -> Nested rounded sub-cards, capsule toggles, custom sliders, and keycap pills.
    /// </summary>
    public class SettingsForm : Form
    {
        private readonly AppConfig _config;
        private readonly OcrService _ocrService;
        private readonly DictionaryService _dictService;
        private readonly TranslationService _translationService;

        private ApplePalette _pal;
        private string _selectedTheme = "dark";

        // Dragging frameless window by top header
        private bool _draggingWin;
        private Point _dragStartMouse;
        private Point _dragStartLoc;

        // Top chrome & Sidebar
        private Panel _topBar;
        private Label _lblTopTitle;
        private ApplePillButton _btnWinClose;
        private AppleCardPanel _sidebarCard;
        private Label _lblBrand;
        private Label _lblBrandSub;
        private ApplePillButton[] _navButtons;
        private AppleCardPanel _themeSubCard;
        private Label _lblThemeCaption;
        private ApplePillButton _btnThemeDark;
        private ApplePillButton _btnThemeLight;

        // Pages container & Footer
        private Panel _pageHost;
        private AppleScrollPage[] _pages;
        private int _activePageIndex;
        private readonly WheelScrollFilter _wheelFilter;
        private AppleCardPanel _footerCard;
        private ApplePillButton _btnTest;
        private Label _lblTestStatus;
        private ApplePillButton _btnSave;
        private ApplePillButton _btnCancel;

        // Dynamic theme-aware registries
        private readonly List<AppleCardPanel> _layer1Cards = new List<AppleCardPanel>();
        private readonly List<AppleCardPanel> _layer2Cards = new List<AppleCardPanel>();
        private readonly List<Label> _primaryLabels = new List<Label>();
        private readonly List<Label> _secondaryLabels = new List<Label>();
        private readonly List<Label> _mutedLabels = new List<Label>();
        private readonly List<AppleToggleSwitch> _toggles = new List<AppleToggleSwitch>();
        private readonly List<AppleSlider> _sliders = new List<AppleSlider>();
        private readonly List<AppleTextInput> _textInputs = new List<AppleTextInput>();
        private readonly List<AppleHotkeyPill> _hotkeyPills = new List<AppleHotkeyPill>();
        private readonly List<ApplePillButton> _stdButtons = new List<ApplePillButton>();

        // Page 0: General & Language
        private string _srcLang = "en";
        private string _tgtLang = "zh";
        private ApplePillButton _btnSrcLang;
        private ApplePillButton _btnSwapLang;
        private ApplePillButton _btnTgtLang;
        private ContextMenuStrip _srcLangMenu;
        private ContextMenuStrip _tgtLangMenu;
        private Label _lblEnOcrBadge;
        private Label _lblJaOcrBadge;
        private Label _lblZhOcrBadge;
        private AppleToggleSwitch _swHover;
        private AppleToggleSwitch _swAutoDetect;
        private AppleToggleSwitch _swVirtualFrame;
        private AppleToggleSwitch _swWordHighlight;
        private AppleToggleSwitch _swShowHud;
        private AppleSlider _sldHoverDelay;
        private Label _lblHoverDelayVal;
        private AppleSlider _sldFontSize;
        private Label _lblFontSizeVal;
        private AppleSlider _sldOpacity;
        private Label _lblOpacityVal;

        // Page 1: Hotkeys
        private AppleToggleSwitch _swModDrag;
        private AppleHotkeyPill _hkSelectHoldKey;
        private ApplePillButton _btnModCtrl;
        private ApplePillButton _btnModX1;
        private ApplePillButton _btnModX2;
        private ApplePillButton _btnModMid;
        private ApplePillButton _btnModAlt;
        private string _selectedModifier = "Ctrl";
        private AppleHotkeyPill _hkToggleHud;
        private AppleHotkeyPill _hkToggleHover;
        private AppleHotkeyPill _hkBoxSelect;
        private AppleHotkeyPill _hkFullScan;
        private AppleHotkeyPill _hkTogglePause;
        private AppleHotkeyPill _hkSwitchLang;

        // Page 2: Translation & Engine
        private ApplePillButton _btnProvFree;
        private ApplePillButton _btnProvOffline;
        private ApplePillButton _btnProvOpenAi;
        private ApplePillButton _btnProvGemini;
        private string _selectedProvider = "Free";
        private AppleToggleSwitch _swAutoFallbackOffline;
        private Label _lblDictStats;
        private Label _lblOfflineNmtStatus;
        private AppleCardPanel _aiConfigCard;
        private AppleTextInput _txtEndpoint;
        private AppleTextInput _txtApiKey;
        private AppleTextInput _txtModel;
        private AppleToggleSwitch _swAiVision;
        private AppleTextInput _txtPrompt;

        public event Action SettingsSaved;
        public event Action OcrRefreshed;

        public SettingsForm(AppConfig config, OcrService ocrService, DictionaryService dictService, TranslationService translationService)
        {
            _config = config;
            _ocrService = ocrService;
            _dictService = dictService;
            _translationService = translationService;

            _selectedTheme = (config != null && string.Equals(config.UiTheme, "light", StringComparison.OrdinalIgnoreCase)) ? "light" : "dark";
            _pal = _selectedTheme == "light" ? ApplePalette.Light : ApplePalette.Dark;

            Text = "翻译框 · 设置";
            Size = new Size(804, 614);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            Font = new Font(AppleDraw.UiFontFamily, 9.0f);
            BackColor = _pal.CanvasBg;
            ForeColor = _pal.TextPrimary;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildLayout();
            _wheelFilter = new WheelScrollFilter(this);
            Application.AddMessageFilter(_wheelFilter);
            LoadFromConfig();
            ApplyTheme(_pal);
            RefreshStatusBadges();
            SwitchPage(0);

            Paint += OnWindowPaint;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.ApplyModernWindowChrome(Handle, _pal.IsDark, NativeMethods.DWMWCP_ROUND);
            AppleDraw.ApplyLegacyRoundedRegionIfNeeded(this, 17);
        }

        private void OnWindowPaint(object sender, PaintEventArgs e)
        {
            AppleDraw.PaintCanvasGradient(e.Graphics, ClientRectangle, _pal, 16f, true);
        }

        private void AttachWindowDrag(Control ctrl)
        {
            ctrl.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                _draggingWin = true;
                _dragStartMouse = Cursor.Position;
                _dragStartLoc = Location;
            };
            ctrl.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!_draggingWin) return;
                Point cur = Cursor.Position;
                Location = new Point(_dragStartLoc.X + (cur.X - _dragStartMouse.X), _dragStartLoc.Y + (cur.Y - _dragStartMouse.Y));
            };
            ctrl.MouseUp += delegate { _draggingWin = false; };
        }

        private void BuildLayout()
        {
            // Minimalist top bar (frameless draggable header)
            _topBar = new Panel();
            _topBar.SetBounds(16, 10, Width - 32, 34);
            _topBar.BackColor = Color.Transparent;
            AttachWindowDrag(_topBar);

            _lblTopTitle = CreatePrimaryLabel("翻译框 · 设置", 4, 6, 220, 22, 10.5f, true);
            AttachWindowDrag(_lblTopTitle);

            _btnWinClose = new ApplePillButton();
            _btnWinClose.Text = "×";
            _btnWinClose.Font = new Font("Segoe UI", 11.5f, FontStyle.Regular);
            _btnWinClose.CornerRadius = 10;
            _btnWinClose.SetBounds(_topBar.Width - 30, 3, 28, 28);
            _btnWinClose.Click += delegate { Close(); };
            _topBar.Controls.Add(_lblTopTitle);
            _topBar.Controls.Add(_btnWinClose);
            Controls.Add(_topBar);

            // Left Navigation Rounded Card (fixed layered card inside outer rounded frame)
            _sidebarCard = CreateLayer1Card(16, 50, 186, 548);
            _lblBrand = CreatePrimaryLabel("翻译框", 18, 18, 150, 26, 13f, true);
            _lblBrandSub = CreateMutedLabel("中 / 英 / 日极简翻译", 18, 45, 150, 18, 8.2f);
            _sidebarCard.Controls.Add(_lblBrand);
            _sidebarCard.Controls.Add(_lblBrandSub);

            string[] navNames = new string[] { "常规与语言", "快捷键", "翻译与引擎" };
            _navButtons = new ApplePillButton[navNames.Length];
            for (int i = 0; i < navNames.Length; i++)
            {
                int pageIdx = i;
                ApplePillButton nb = new ApplePillButton();
                nb.Text = navNames[i];
                nb.LeftAlign = true;
                nb.CornerRadius = 11;
                nb.Font = new Font(AppleDraw.UiFontFamily, 9.3f, FontStyle.Bold);
                nb.SetBounds(12, 80 + i * 44, 162, 36);
                nb.Click += delegate { SwitchPage(pageIdx); };
                _sidebarCard.Controls.Add(nb);
                _navButtons[i] = nb;
            }

            // Nested Theme Switcher Sub-Card at bottom of sidebar
            _themeSubCard = CreateLayer2Card(12, 444, 162, 90);
            _lblThemeCaption = CreateSecondaryLabel("外观风格", 12, 10, 120, 18, 8.4f, true);
            _btnThemeDark = new ApplePillButton();
            _btnThemeDark.Text = "黑";
            _btnThemeDark.CornerRadius = 9;
            _btnThemeDark.Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Bold);
            _btnThemeDark.SetBounds(10, 36, 68, 32);
            _btnThemeDark.Click += delegate { SwitchTheme("dark"); };

            _btnThemeLight = new ApplePillButton();
            _btnThemeLight.Text = "白";
            _btnThemeLight.CornerRadius = 9;
            _btnThemeLight.Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Bold);
            _btnThemeLight.SetBounds(84, 36, 68, 32);
            _btnThemeLight.Click += delegate { SwitchTheme("light"); };

            _themeSubCard.Controls.AddRange(new Control[] { _lblThemeCaption, _btnThemeDark, _btnThemeLight });
            _sidebarCard.Controls.Add(_themeSubCard);
            Controls.Add(_sidebarCard);

            // Right Scrollable Pages Host
            _pageHost = new Panel();
            _pageHost.SetBounds(212, 48, 578, 484);
            _pageHost.BackColor = Color.Transparent;
            Controls.Add(_pageHost);

            _pages = new AppleScrollPage[3];
            _pages[0] = BuildGeneralPage();
            _pages[1] = BuildHotkeysPage();
            _pages[2] = BuildTranslationPage();
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Dock = DockStyle.Fill;
                _pages[i].Visible = false;
                _pageHost.Controls.Add(_pages[i]);
            }

            // Bottom Floating Action Rounded Card
            _footerCard = CreateLayer1Card(212, 538, 576, 62);

            _btnTest = CreateStdPill("测试翻译", 14, 13, 96, 32);
            _btnTest.Click += OnTestClicked;

            _lblTestStatus = CreateMutedLabel("", 120, 19, 230, 20, 8.6f);

            _btnCancel = CreateStdPill("取消", 374, 13, 74, 32);
            _btnCancel.Click += delegate { Close(); };

            _btnSave = new ApplePillButton();
            _btnSave.Text = "保存并生效";
            _btnSave.IsPrimary = true;
            _btnSave.CornerRadius = 10;
            _btnSave.Font = new Font(AppleDraw.UiFontFamily, 9.0f, FontStyle.Bold);
            _btnSave.SetBounds(456, 13, 102, 32);
            _btnSave.Click += OnSaveClicked;

            _footerCard.Controls.AddRange(new Control[] { _btnTest, _lblTestStatus, _btnCancel, _btnSave });
            Controls.Add(_footerCard);
        }

        private AppleScrollPage CreateScrollPage(int contentHeight)
        {
            AppleScrollPage p = new AppleScrollPage(contentHeight);
            return p;
        }

        private void HandleFormMouseWheel(int delta)
        {
            if (_pages == null || _activePageIndex < 0 || _activePageIndex >= _pages.Length) return;
            AppleScrollPage active = _pages[_activePageIndex];
            if (active != null && active.Visible)
            {
                active.ScrollBy(-Math.Sign(delta) * 48);
            }
        }

        private sealed class WheelScrollFilter : IMessageFilter
        {
            private const int WM_MOUSEWHEEL = 0x020A;
            private readonly SettingsForm _owner;

            public WheelScrollFilter(SettingsForm owner)
            {
                _owner = owner;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg == WM_MOUSEWHEEL && _owner != null && !_owner.IsDisposed && _owner.Visible)
                {
                    Point pt = Cursor.Position;
                    if (_owner.Bounds.Contains(pt))
                    {
                        Control host = _owner._pageHost;
                        if (host != null && host.RectangleToScreen(host.ClientRectangle).Contains(pt))
                        {
                            int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                            if (delta != 0)
                            {
                                _owner.HandleFormMouseWheel(delta);
                                return true;
                            }
                        }
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// Frameless transparent scroll viewport with a whisper-thin translucent overlay scroll indicator.
        /// Eliminates the bright opaque white Win32 scrollbar on both Dark and Light glass themes!
        /// </summary>
        private sealed class AppleScrollPage : Panel
        {
            private readonly Panel _content;
            private readonly int _contentHeight;
            private int _scrollY;
            private bool _draggingThumb;
            private int _dragStartY;
            private int _dragStartScroll;
            private ApplePalette _pal = ApplePalette.Dark;

            public ControlCollection ContentControls { get { return _content.Controls; } }

            public AppleScrollPage(int contentHeight)
            {
                _contentHeight = contentHeight;
                SetStyle(
                    ControlStyles.UserPaint |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.SupportsTransparentBackColor,
                    true
                );
                BackColor = Color.Transparent;

                _content = new Panel();
                _content.BackColor = Color.Transparent;
                _content.Location = new Point(0, 0);
                _content.Size = new Size(564, Math.Max(480, contentHeight));
                Controls.Add(_content);
            }

            public void ApplyPalette(ApplePalette pal)
            {
                _pal = pal ?? ApplePalette.Dark;
                Invalidate();
            }

            private int MaxScroll
            {
                get { return Math.Max(0, _contentHeight - Height); }
            }

            public void ScrollBy(int dy)
            {
                int max = MaxScroll;
                if (max <= 0) return;
                int next = Math.Max(0, Math.Min(max, _scrollY + dy));
                if (next != _scrollY)
                {
                    _scrollY = next;
                    _content.Top = -_scrollY;
                    Invalidate();
                }
            }

            private RectangleF GetThumbRect()
            {
                int max = MaxScroll;
                if (max <= 0 || Height <= 24) return RectangleF.Empty;
                float trackH = Height - 16f;
                float ratio = (float)Height / _contentHeight;
                float thumbH = Math.Max(36f, trackH * ratio);
                float progress = (float)_scrollY / max;
                float thumbY = 8f + (trackH - thumbH) * progress;
                return new RectangleF(Width - 7f, thumbY, 4.5f, thumbH);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left && MaxScroll > 0 && e.X >= Width - 14)
                {
                    _draggingThumb = true;
                    _dragStartY = e.Y;
                    _dragStartScroll = _scrollY;
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (_draggingThumb && MaxScroll > 0)
                {
                    float trackH = Math.Max(20f, Height - 52f);
                    int deltaScroll = (int)Math.Round(((e.Y - _dragStartY) / trackH) * MaxScroll);
                    int next = Math.Max(0, Math.Min(MaxScroll, _dragStartScroll + deltaScroll));
                    if (next != _scrollY)
                    {
                        _scrollY = next;
                        _content.Top = -_scrollY;
                        Invalidate();
                    }
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                _draggingThumb = false;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                RectangleF thumb = GetThumbRect();
                if (!thumb.IsEmpty)
                {
                    Color thumbColor = _pal.IsDark
                        ? Color.FromArgb(_draggingThumb ? 120 : 58, 200, 210, 240)
                        : Color.FromArgb(_draggingThumb ? 115 : 54, 70, 84, 130);
                    AppleDraw.FillRoundedRect(e.Graphics, thumb, 2.2f, thumbColor);
                }
            }
        }

        private AppleScrollPage BuildGeneralPage()
        {
            AppleScrollPage page = CreateScrollPage(664);
            int w = 556;

            // Card 1: Language Pair + OCR Status (Layered nested rounded cards)
            AppleCardPanel cardLang = CreateLayer1Card(0, 0, w, 174);
            cardLang.Controls.Add(CreatePrimaryLabel("翻译方向与识图引擎", 16, 14, 240, 22, 9.8f, true));

            // Nested Sub-Card 1A: [ 英文 ▾ ] [ ⇄ 互换 ] [ 简体中文 ▾ ]
            AppleCardPanel podLang = CreateLayer2Card(14, 44, w - 28, 52);
            _btnSrcLang = CreateStdPill("英文 (English) ▾", 10, 9, 194, 34);
            _btnSrcLang.Font = new Font(AppleDraw.UiFontFamily, 9.0f, FontStyle.Bold);
            _btnSrcLang.Click += delegate
            {
                if (_srcLangMenu != null) _srcLangMenu.Show(_btnSrcLang, new Point(0, _btnSrcLang.Height + 4));
            };

            _btnSwapLang = new ApplePillButton();
            _btnSwapLang.Text = "⇄ 互换";
            _btnSwapLang.IsPrimary = true;
            _btnSwapLang.CornerRadius = 10;
            _btnSwapLang.Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Bold);
            _btnSwapLang.SetBounds(214, 9, 94, 34);
            _btnSwapLang.Click += delegate
            {
                string tmp = _srcLang;
                _srcLang = _tgtLang;
                _tgtLang = tmp;
                UpdateLanguageButtons();
            };

            _btnTgtLang = CreateStdPill("简体中文 (Chinese) ▾", 318, 9, 194, 34);
            _btnTgtLang.Font = new Font(AppleDraw.UiFontFamily, 9.0f, FontStyle.Bold);
            _btnTgtLang.Click += delegate
            {
                if (_tgtLangMenu != null) _tgtLangMenu.Show(_btnTgtLang, new Point(0, _btnTgtLang.Height + 4));
            };
            podLang.Controls.AddRange(new Control[] { _btnSrcLang, _btnSwapLang, _btnTgtLang });
            cardLang.Controls.Add(podLang);

            // Nested Sub-Card 1B: OCR Status Pills + Refresh (Built-in RapidOCR eliminates external JA pack button!)
            AppleCardPanel podOcr = CreateLayer2Card(14, 106, w - 28, 54);
            _lblEnOcrBadge = CreateSecondaryLabel("● 英 就绪", 14, 16, 136, 22, 8.4f, false);
            _lblJaOcrBadge = CreateSecondaryLabel("● 日 就绪", 154, 16, 136, 22, 8.4f, false);
            _lblZhOcrBadge = CreateSecondaryLabel("● 中 就绪", 294, 16, 136, 22, 8.4f, false);

            ApplePillButton btnRefreshOcr = CreateStdPill("刷新", w - 28 - 72, 12, 60, 28);
            btnRefreshOcr.Font = new Font(AppleDraw.UiFontFamily, 8.2f);
            btnRefreshOcr.Click += delegate
            {
                _ocrService.RefreshEngines();
                RefreshStatusBadges();
                if (OcrRefreshed != null) OcrRefreshed();
            };

            podOcr.Controls.AddRange(new Control[] { _lblEnOcrBadge, _lblJaOcrBadge, _lblZhOcrBadge, btnRefreshOcr });
            cardLang.Controls.Add(podOcr);
            page.ContentControls.Add(cardLang);

            // Card 2: Grouped Apple Toggle Rows
            AppleCardPanel cardToggles = CreateLayer1Card(0, 192, w, 252);
            cardToggles.Controls.Add(CreatePrimaryLabel("悬停与显示开关", 16, 14, 240, 22, 9.8f, true));

            _swHover = AddToggleRow(cardToggles, 44, "悬停自动查词", "关闭后不触发悬停弹窗，仅保留 Ctrl 框选翻译", w, true);
            _swAutoDetect = AddToggleRow(cardToggles, 84, "自动识别源语言环境", "仅在屏幕出现对应外语时显示虚拟框", w, true);
            _swVirtualFrame = AddToggleRow(cardToggles, 124, "显示屏幕四角极简取景框", "轻提示当前翻译框处于待命状态", w, true);
            _swWordHighlight = AddToggleRow(cardToggles, 164, "悬停单词时显示细框高亮", "标注当前鼠标命中的词条边界", w, true);
            _swShowHud = AddToggleRow(cardToggles, 204, "启动时显示顶部悬浮控制条", "关闭主界面后仍保留在系统托盘，按 F10 呼出", w, false);
            page.ContentControls.Add(cardToggles);

            // Card 3: Fine-tuning Sliders (Nested rounded cards inside card)
            AppleCardPanel cardSliders = CreateLayer1Card(0, 462, w, 178);
            cardSliders.Controls.Add(CreatePrimaryLabel("悬停手感与卡片视觉", 16, 14, 240, 22, 9.8f, true));

            _sldHoverDelay = AddSliderRow(cardSliders, 46, "悬停触发延迟", 150, 1500, w, out _lblHoverDelayVal, " ms", true);
            _sldFontSize = AddSliderRow(cardSliders, 90, "卡片译文字号", 9, 18, w, out _lblFontSizeVal, " pt", true);
            _sldOpacity = AddSliderRow(cardSliders, 134, "卡片不透明度", 65, 100, w, out _lblOpacityVal, "%", false);
            page.ContentControls.Add(cardSliders);

            return page;
        }

        private AppleScrollPage BuildHotkeysPage()
        {
            AppleScrollPage page = CreateScrollPage(534);
            int w = 556;

            // Card 1: Global Hold-to-Drag Selection Key (Supports Ctrl, Mouse Side Buttons, Middle Click, or Any Keyboard Key!)
            AppleCardPanel cardMod = CreateLayer1Card(0, 0, w, 184);
            cardMod.Controls.Add(CreatePrimaryLabel("鼠标框选快捷键", 16, 14, 240, 22, 9.8f, true));

            _swModDrag = AddToggleRow(cardMod, 44, "启用按住热键 + 左键直接框选", "默认 Ctrl，支持自定义键盘任意键或鼠标侧键/中键", w, false);

            AppleCardPanel podMod = CreateLayer2Card(14, 88, w - 28, 82);
            podMod.Controls.Add(CreateSecondaryLabel("框选按住键（点击录制）", 12, 12, 180, 20, 8.6f, false));

            _hkSelectHoldKey = new AppleHotkeyPill();
            _hkSelectHoldKey.AllowSingleModifier = true;
            _hkSelectHoldKey.EmptyFallbackValue = "Ctrl";
            _hkSelectHoldKey.SetBounds(w - 28 - 166, 7, 154, 30);
            _hkSelectHoldKey.HotkeyChanged += delegate
            {
                SelectModifier(_hkSelectHoldKey.HotkeyValue);
            };
            _hotkeyPills.Add(_hkSelectHoldKey);
            podMod.Controls.Add(_hkSelectHoldKey);

            podMod.Controls.Add(CreateMutedLabel("快捷预设", 12, 51, 56, 18, 8.0f));
            _btnModCtrl = CreateModPill("Ctrl", 72, 46, 62, 26, "Ctrl");
            _btnModX1 = CreateModPill("侧键1", 140, 46, 74, 26, "MouseX1");
            _btnModX2 = CreateModPill("侧键2", 220, 46, 74, 26, "MouseX2");
            _btnModMid = CreateModPill("中键", 300, 46, 68, 26, "MouseMiddle");
            _btnModAlt = CreateModPill("Alt", 374, 46, 60, 26, "Alt");
            podMod.Controls.AddRange(new Control[] { _btnModCtrl, _btnModX1, _btnModX2, _btnModMid, _btnModAlt });
            cardMod.Controls.Add(podMod);
            page.ContentControls.Add(cardMod);

            // Card 2: Global Hotkey Keycap List
            AppleCardPanel cardKeys = CreateLayer1Card(0, 200, w, 316);
            cardKeys.Controls.Add(CreatePrimaryLabel("全局功能快捷键", 16, 14, 150, 22, 9.8f, true));
            cardKeys.Controls.Add(CreateMutedLabel("支持键盘任意键 / 鼠标侧键，Backspace 清空", 156, 16, 290, 18, 8.0f));

            ApplePillButton btnResetKeys = CreateStdPill("恢复默认", w - 92, 11, 76, 26);
            btnResetKeys.Font = new Font(AppleDraw.UiFontFamily, 8.0f);
            btnResetKeys.Click += delegate
            {
                _swModDrag.Checked = true;
                SelectModifier("Ctrl");
                _hkToggleHud.HotkeyValue = "F10";
                _hkToggleHover.HotkeyValue = "F6";
                _hkBoxSelect.HotkeyValue = "F2";
                _hkFullScan.HotkeyValue = "F9";
                _hkTogglePause.HotkeyValue = "F8";
                _hkSwitchLang.HotkeyValue = "F7";
            };
            cardKeys.Controls.Add(btnResetKeys);

            _hkToggleHud = AddHotkeyRow(cardKeys, 48, "呼出 / 隐藏顶部悬浮条", w, true);
            _hkToggleHover = AddHotkeyRow(cardKeys, 92, "开启 / 关闭悬停查词", w, true);
            _hkBoxSelect = AddHotkeyRow(cardKeys, 136, "进入一键框选模式", w, true);
            _hkFullScan = AddHotkeyRow(cardKeys, 180, "立即扫描整屏并闪框提示", w, true);
            _hkTogglePause = AddHotkeyRow(cardKeys, 224, "暂停 / 恢复翻译框", w, true);
            _hkSwitchLang = AddHotkeyRow(cardKeys, 268, "循环切换翻译语言方向", w, false);
            page.ContentControls.Add(cardKeys);

            return page;
        }

        private AppleScrollPage BuildTranslationPage()
        {
            AppleScrollPage page = CreateScrollPage(624);
            int w = 556;

            // Card 1: Engine Selector (2x2 nested rounded cards)
            AppleCardPanel cardProv = CreateLayer1Card(0, 0, w, 198);
            cardProv.Controls.Add(CreatePrimaryLabel("翻译引擎模式", 16, 14, 240, 22, 9.8f, true));

            int bw = (w - 40) / 2;
            _btnProvFree = CreateProviderPill("免费在线 · 双源竞速", 14, 46, bw, 42, "Free");
            _btnProvOffline = CreateProviderPill("纯本地离线 · 零联网", 26 + bw, 46, bw, 42, "Offline");
            _btnProvOpenAi = CreateProviderPill("OpenAI / DeepSeek", 14, 96, bw, 42, "OpenAI");
            _btnProvGemini = CreateProviderPill("Google Gemini", 26 + bw, 96, bw, 42, "Gemini");

            cardProv.Controls.AddRange(new Control[] { _btnProvFree, _btnProvOffline, _btnProvOpenAi, _btnProvGemini });
            _swAutoFallbackOffline = AddToggleRow(cardProv, 148, "网络超时或断网时自动切离线兜底", "优先保障不中断翻译", w, false);
            page.ContentControls.Add(cardProv);

            // Card 2: Offline Assets Card
            AppleCardPanel cardOff = CreateLayer1Card(0, 216, w, 108);
            cardOff.Controls.Add(CreatePrimaryLabel("本地离线资源状态", 16, 14, 240, 22, 9.8f, true));

            AppleCardPanel podStats = CreateLayer2Card(14, 42, w - 28, 52);
            _lblDictStats = CreateSecondaryLabel("本地离线词库加载中...", 12, 7, w - 52, 18, 8.4f, false);
            _lblOfflineNmtStatus = CreateMutedLabel("离线整句引擎检测中...", 12, 28, w - 52, 18, 8.2f);
            podStats.Controls.Add(_lblDictStats);
            podStats.Controls.Add(_lblOfflineNmtStatus);
            cardOff.Controls.Add(podStats);
            page.ContentControls.Add(cardOff);

            // Card 3: AI API Configuration Card
            _aiConfigCard = CreateLayer1Card(0, 340, w, 268);
            _aiConfigCard.Controls.Add(CreatePrimaryLabel("自定义 AI 接口与语境提示词", 16, 14, 280, 22, 9.8f, true));

            _aiConfigCard.Controls.Add(CreateSecondaryLabel("API 地址", 16, 48, 84, 20, 8.6f, false));
            _txtEndpoint = CreateRoundedInput(104, 43, w - 120, 30, false);

            _aiConfigCard.Controls.Add(CreateSecondaryLabel("API Key", 16, 86, 84, 20, 8.6f, false));
            _txtApiKey = CreateRoundedInput(104, 81, w - 120, 30, false);
            _txtApiKey.InnerBox.UseSystemPasswordChar = true;

            _aiConfigCard.Controls.Add(CreateSecondaryLabel("模型名称", 16, 124, 84, 20, 8.6f, false));
            _txtModel = CreateRoundedInput(104, 119, 210, 30, false);

            _swAiVision = new AppleToggleSwitch();
            _swAiVision.SetBounds(w - 58, 122, 42, 24);
            _toggles.Add(_swAiVision);
            _aiConfigCard.Controls.Add(CreateSecondaryLabel("框选 AI 视觉识图", 330, 124, 146, 20, 8.6f, false));
            _aiConfigCard.Controls.Add(_swAiVision);

            _aiConfigCard.Controls.Add(CreateSecondaryLabel("风格提示词", 16, 162, 100, 20, 8.6f, false));
            _txtPrompt = CreateRoundedInput(16, 186, w - 32, 68, true);

            _aiConfigCard.Controls.AddRange(new Control[] { _txtEndpoint, _txtApiKey, _txtModel, _txtPrompt });
            page.ContentControls.Add(_aiConfigCard);

            return page;
        }

        // --- Row & Control Factories ---

        private AppleCardPanel CreateLayer1Card(int x, int y, int w, int h)
        {
            AppleCardPanel card = new AppleCardPanel();
            card.SetBounds(x, y, w, h + 7);
            card.CornerRadius = 16;
            card.EnableShadow = true;
            _layer1Cards.Add(card);
            return card;
        }

        private AppleCardPanel CreateLayer2Card(int x, int y, int w, int h)
        {
            AppleCardPanel card = new AppleCardPanel();
            card.SetBounds(x, y, w, h);
            card.CornerRadius = 11;
            _layer2Cards.Add(card);
            return card;
        }

        private Label CreatePrimaryLabel(string text, int x, int y, int w, int h, float size, bool bold)
        {
            Label l = new Label();
            l.Text = text;
            l.BackColor = Color.Transparent;
            l.Font = new Font(AppleDraw.UiFontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular);
            l.SetBounds(x, y, w, h);
            _primaryLabels.Add(l);
            return l;
        }

        private Label CreateSecondaryLabel(string text, int x, int y, int w, int h, float size, bool bold)
        {
            Label l = new Label();
            l.Text = text;
            l.BackColor = Color.Transparent;
            l.Font = new Font(AppleDraw.UiFontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular);
            l.SetBounds(x, y, w, h);
            _secondaryLabels.Add(l);
            return l;
        }

        private Label CreateMutedLabel(string text, int x, int y, int w, int h, float size)
        {
            Label l = new Label();
            l.Text = text;
            l.BackColor = Color.Transparent;
            l.Font = new Font(AppleDraw.UiFontFamily, size, FontStyle.Regular);
            l.SetBounds(x, y, w, h);
            _mutedLabels.Add(l);
            return l;
        }

        private ApplePillButton CreateStdPill(string text, int x, int y, int w, int h)
        {
            ApplePillButton b = new ApplePillButton();
            b.Text = text;
            b.CornerRadius = 10;
            b.SetBounds(x, y, w, h);
            _stdButtons.Add(b);
            return b;
        }

        private ApplePillButton CreateModPill(string text, int x, int y, int w, int h, string modVal)
        {
            ApplePillButton b = CreateStdPill(text, x, y, w, h);
            b.CornerRadius = 8;
            b.Font = new Font(AppleDraw.UiFontFamily, 8.2f, FontStyle.Bold);
            b.Click += delegate { SelectModifier(modVal); };
            return b;
        }

        private ApplePillButton CreateProviderPill(string text, int x, int y, int w, int h, string provVal)
        {
            ApplePillButton b = CreateStdPill(text, x, y, w, h);
            b.CornerRadius = 11;
            b.Font = new Font(AppleDraw.UiFontFamily, 9.0f, FontStyle.Bold);
            b.Click += delegate { SelectProvider(provVal); };
            return b;
        }

        private AppleTextInput CreateRoundedInput(int x, int y, int w, int h, bool multiline)
        {
            AppleTextInput inp = new AppleTextInput(multiline);
            inp.SetBounds(x, y, w, h);
            _textInputs.Add(inp);
            return inp;
        }

        private AppleToggleSwitch AddToggleRow(AppleCardPanel card, int y, string title, string subtitle, int cardW, bool addDivider)
        {
            card.Controls.Add(CreatePrimaryLabel(title, 16, y + 2, cardW - 90, 18, 9.0f, false));
            card.Controls.Add(CreateMutedLabel(subtitle, 16, y + 20, cardW - 90, 16, 7.8f));

            AppleToggleSwitch sw = new AppleToggleSwitch();
            sw.SetBounds(cardW - 58, y + 8, 42, 24);
            _toggles.Add(sw);
            card.Controls.Add(sw);

            if (addDivider) card.DividerYs.Add(y + 40);
            return sw;
        }

        private AppleSlider AddSliderRow(AppleCardPanel card, int y, string title, int min, int max, int cardW, out Label valLabel, string unit, bool addDivider)
        {
            card.Controls.Add(CreatePrimaryLabel(title, 16, y + 6, 128, 20, 9.0f, false));

            AppleSlider sld = new AppleSlider();
            sld.Minimum = min;
            sld.Maximum = max;
            sld.SetBounds(150, y + 4, cardW - 238, 26);
            _sliders.Add(sld);
            card.Controls.Add(sld);

            Label vLbl = CreateSecondaryLabel("", cardW - 78, y + 6, 62, 20, 8.8f, true);
            vLbl.TextAlign = ContentAlignment.MiddleRight;
            card.Controls.Add(vLbl);

            string u = unit;
            sld.ValueChanged += delegate { vLbl.Text = sld.Value + u; };

            if (addDivider) card.DividerYs.Add(y + 38);
            valLabel = vLbl;
            return sld;
        }

        private AppleHotkeyPill AddHotkeyRow(AppleCardPanel card, int y, string label, int cardW, bool addDivider)
        {
            card.Controls.Add(CreatePrimaryLabel(label, 16, y + 7, 290, 20, 9.0f, false));
            AppleHotkeyPill pill = new AppleHotkeyPill();
            pill.SetBounds(cardW - 156, y + 2, 140, 30);
            _hotkeyPills.Add(pill);
            card.Controls.Add(pill);
            if (addDivider) card.DividerYs.Add(y + 40);
            return pill;
        }

        // --- Theme & Navigation ---

        private void SwitchTheme(string themeName)
        {
            _selectedTheme = string.Equals(themeName, "light", StringComparison.OrdinalIgnoreCase) ? "light" : "dark";
            ApplyTheme(_selectedTheme == "light" ? ApplePalette.Light : ApplePalette.Dark);
        }

        private void ApplyTheme(ApplePalette pal)
        {
            _pal = pal ?? ApplePalette.Dark;
            BackColor = _pal.CanvasBg;
            ForeColor = _pal.TextPrimary;

            _btnWinClose.ApplySubtlePalette(_pal);
            _btnSave.ApplyPalette(_pal);
            _btnSave.IsPrimary = true;
            _btnSwapLang.ApplyPalette(_pal);
            _btnSwapLang.IsPrimary = true;

            _btnThemeDark.ApplyPalette(_pal);
            _btnThemeDark.IsActive = _pal.IsDark;
            _btnThemeLight.ApplyPalette(_pal);
            _btnThemeLight.IsActive = !_pal.IsDark;

            for (int i = 0; i < _navButtons.Length; i++)
            {
                _navButtons[i].ApplySubtlePalette(_pal);
                _navButtons[i].IsActive = (i == _activePageIndex);
            }

            for (int i = 0; i < _layer1Cards.Count; i++) _layer1Cards[i].ApplyPalette(_pal, false);
            for (int i = 0; i < _layer2Cards.Count; i++) _layer2Cards[i].ApplyPalette(_pal, true);
            for (int i = 0; i < _primaryLabels.Count; i++) _primaryLabels[i].ForeColor = _pal.TextPrimary;
            for (int i = 0; i < _secondaryLabels.Count; i++) _secondaryLabels[i].ForeColor = _pal.TextSecondary;
            for (int i = 0; i < _mutedLabels.Count; i++) _mutedLabels[i].ForeColor = _pal.TextMuted;
            for (int i = 0; i < _toggles.Count; i++) _toggles[i].ApplyPalette(_pal);
            for (int i = 0; i < _sliders.Count; i++) _sliders[i].ApplyPalette(_pal);
            for (int i = 0; i < _textInputs.Count; i++) _textInputs[i].ApplyPalette(_pal);
            for (int i = 0; i < _hotkeyPills.Count; i++) _hotkeyPills[i].ApplyPalette(_pal);
            for (int i = 0; i < _stdButtons.Count; i++) _stdButtons[i].ApplyPalette(_pal);
            if (_pages != null)
            {
                for (int i = 0; i < _pages.Length; i++)
                {
                    if (_pages[i] != null) _pages[i].ApplyPalette(_pal);
                }
            }

            RebuildLanguageMenus();
            SelectModifier(_selectedModifier);
            SelectProvider(_selectedProvider);

            if (IsHandleCreated)
            {
                NativeMethods.ApplyModernWindowChrome(Handle, _pal.IsDark, NativeMethods.DWMWCP_ROUND);
            }
            Invalidate(true);
        }

        private void RebuildLanguageMenus()
        {
            if (_srcLangMenu != null) _srcLangMenu.Dispose();
            if (_tgtLangMenu != null) _tgtLangMenu.Dispose();
            _srcLangMenu = BuildLangDropdownMenu(true);
            _tgtLangMenu = BuildLangDropdownMenu(false);
        }

        private ContextMenuStrip BuildLangDropdownMenu(bool isSource)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = _pal.CardBg;
            menu.ForeColor = _pal.TextPrimary;
            menu.ShowImageMargin = false;
            menu.Font = new Font(AppleDraw.UiFontFamily, 9.0f);
            menu.Padding = new Padding(2, 4, 2, 4);
            menu.Renderer = new AppleMenuRenderer(_pal);

            string[,] langs = new string[,]
            {
                { "en", "英文 (English)" },
                { "ja", "日文 (日本語)" },
                { "zh", "简体中文 (Chinese)" }
            };

            for (int i = 0; i < langs.GetLength(0); i++)
            {
                string code = langs[i, 0];
                ToolStripMenuItem item = new ToolStripMenuItem(langs[i, 1]);
                item.Padding = new Padding(10, 5, 16, 5);
                item.Click += delegate
                {
                    if (isSource)
                    {
                        if (code == _tgtLang) _tgtLang = _srcLang;
                        _srcLang = code;
                    }
                    else
                    {
                        if (code == _srcLang) _srcLang = _tgtLang;
                        _tgtLang = code;
                    }
                    if (_srcLang == _tgtLang) _tgtLang = (_srcLang == "zh") ? "en" : "zh";
                    UpdateLanguageButtons();
                };
                menu.Items.Add(item);
            }
            return menu;
        }

        private static string GetLangDisplayLabel(string code)
        {
            if (string.Equals(code, "ja", StringComparison.OrdinalIgnoreCase)) return "日文 (日本語) ▾";
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase)) return "简体中文 (Chinese) ▾";
            return "英文 (English) ▾";
        }

        private void UpdateLanguageButtons()
        {
            _btnSrcLang.Text = GetLangDisplayLabel(_srcLang);
            _btnTgtLang.Text = GetLangDisplayLabel(_tgtLang);
        }

        private void SwitchPage(int idx)
        {
            _activePageIndex = idx;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visible = (i == idx);
                _navButtons[i].IsActive = (i == idx);
            }
        }

        private void SelectModifier(string mod)
        {
            string val = string.IsNullOrWhiteSpace(mod) ? "Ctrl" : mod.Trim();
            _selectedModifier = val;
            if (_hkSelectHoldKey != null && !string.Equals(_hkSelectHoldKey.HotkeyValue, val, StringComparison.OrdinalIgnoreCase))
            {
                _hkSelectHoldKey.HotkeyValue = val;
            }
            _btnModCtrl.IsActive = string.Equals(val, "Ctrl", StringComparison.OrdinalIgnoreCase);
            _btnModX1.IsActive = string.Equals(val, "MouseX1", StringComparison.OrdinalIgnoreCase);
            _btnModX2.IsActive = string.Equals(val, "MouseX2", StringComparison.OrdinalIgnoreCase);
            _btnModMid.IsActive = string.Equals(val, "MouseMiddle", StringComparison.OrdinalIgnoreCase);
            _btnModAlt.IsActive = string.Equals(val, "Alt", StringComparison.OrdinalIgnoreCase);
        }

        private void SelectProvider(string prov)
        {
            _selectedProvider = prov;
            _btnProvFree.IsActive = string.Equals(prov, "Free", StringComparison.OrdinalIgnoreCase);
            _btnProvOffline.IsActive = string.Equals(prov, "Offline", StringComparison.OrdinalIgnoreCase);
            _btnProvOpenAi.IsActive = string.Equals(prov, "OpenAI", StringComparison.OrdinalIgnoreCase);
            _btnProvGemini.IsActive = string.Equals(prov, "Gemini", StringComparison.OrdinalIgnoreCase);

            bool isAi = _btnProvOpenAi.IsActive || _btnProvGemini.IsActive;
            _aiConfigCard.Enabled = isAi;
            if (_btnProvGemini.IsActive && (_txtModel.InputText.Trim() == "" || _txtModel.InputText.Trim() == "gpt-4o-mini"))
            {
                _txtModel.InputText = "gemini-2.5-flash";
            }
            else if (_btnProvOpenAi.IsActive && (_txtModel.InputText.Trim() == "" || _txtModel.InputText.Trim() == "gemini-2.5-flash"))
            {
                _txtModel.InputText = "gpt-4o-mini";
            }
        }

        // --- Data Binding & Actions ---

        private void RefreshStatusBadges()
        {
            _lblEnOcrBadge.Text = _ocrService.IsEnglishAvailable ? ("● 英 " + _ocrService.EnglishLanguageTag) : "○ 英 未装";
            _lblEnOcrBadge.ForeColor = _ocrService.IsEnglishAvailable ? _pal.StatusOk : _pal.StatusWarn;

            _lblJaOcrBadge.Text = _ocrService.IsJapaneseAvailable ? ("● 日 " + _ocrService.JapaneseLanguageTag) : "○ 日 未装";
            _lblJaOcrBadge.ForeColor = _ocrService.IsJapaneseAvailable ? _pal.StatusOk : _pal.StatusWarn;

            _lblZhOcrBadge.Text = _ocrService.IsChineseAvailable ? ("● 中 " + _ocrService.ChineseLanguageTag) : "○ 中 未装";
            _lblZhOcrBadge.ForeColor = _ocrService.IsChineseAvailable ? _pal.StatusOk : _pal.StatusWarn;

            int enCount = _dictService != null ? _dictService.CoreEntryCount : 0;
            int jaCount = _dictService != null ? _dictService.JapaneseCoreEntryCount : 0;
            int cacheCount = _dictService != null ? _dictService.CachedEntryCount : 0;
            _lblDictStats.Text = string.Format("离线词库：英文 {0:N0} 词  ·  日文 {1:N0} 词  ·  个人缓存 {2:N0} 词", enCount, jaCount, cacheCount);

            string nmtStat = _translationService != null && _translationService.OfflineNmt != null
                ? _translationService.OfflineNmt.GetStatusSummary()
                : "未安装";
            _lblOfflineNmtStatus.Text = "纯 CPU 离线整句引擎：" + nmtStat;
        }

        private void LoadFromConfig()
        {
            _srcLang = AppConfig.NormalizeLang(_config.SourceLanguage, "en");
            _tgtLang = AppConfig.NormalizeLang(_config.TargetLanguage, "zh");
            UpdateLanguageButtons();

            _swHover.Checked = _config.HoverEnabled;
            _swAutoDetect.Checked = _config.AutoDetectSourceLanguage;
            _swVirtualFrame.Checked = _config.ShowVirtualFrame;
            _swWordHighlight.Checked = _config.ShowWordHighlight;
            _swShowHud.Checked = _config.ShowMiniHud;

            _sldHoverDelay.Value = Math.Max(150, Math.Min(1500, _config.HoverDelayMs));
            _lblHoverDelayVal.Text = _sldHoverDelay.Value + " ms";

            _sldFontSize.Value = Math.Max(9, Math.Min(18, _config.FontSize));
            _lblFontSizeVal.Text = _sldFontSize.Value + " pt";

            int opPct = (int)Math.Round(_config.CardOpacity * 100);
            _sldOpacity.Value = Math.Max(65, Math.Min(100, opPct));
            _lblOpacityVal.Text = _sldOpacity.Value + "%";

            _swModDrag.Checked = _config.ModifierDragEnabled;
            SelectModifier(string.IsNullOrEmpty(_config.SelectModifier) ? "Ctrl" : _config.SelectModifier);
            _hkToggleHud.HotkeyValue = _config.HotkeyToggleHud;
            _hkToggleHover.HotkeyValue = _config.HotkeyToggleHover;
            _hkBoxSelect.HotkeyValue = _config.HotkeyBoxSelect;
            _hkFullScan.HotkeyValue = _config.HotkeyFullScan;
            _hkTogglePause.HotkeyValue = _config.HotkeyTogglePause;
            _hkSwitchLang.HotkeyValue = _config.HotkeySwitchLang;

            string prov = _config.TranslationProvider ?? "Free";
            if (string.Equals(prov, "Offline", StringComparison.OrdinalIgnoreCase)) SelectProvider("Offline");
            else if (string.Equals(prov, "OpenAI", StringComparison.OrdinalIgnoreCase)) SelectProvider("OpenAI");
            else if (string.Equals(prov, "Gemini", StringComparison.OrdinalIgnoreCase)) SelectProvider("Gemini");
            else SelectProvider("Free");

            _swAutoFallbackOffline.Checked = _config.AutoFallbackToOffline;
            _txtEndpoint.InputText = _config.ApiEndpoint ?? "";
            _txtApiKey.InputText = _config.ApiKey ?? "";
            _txtModel.InputText = _config.ApiModel ?? "";
            _swAiVision.Checked = _config.UseAiVisionForBoxSelect;
            _txtPrompt.InputText = _config.IsJapaneseMode() ? (_config.JapaneseContextPrompt ?? "") : (_config.GameContextPrompt ?? "");
        }

        private AppConfig BuildCandidateConfig()
        {
            AppConfig c = new AppConfig();
            c.SourceLanguage = _srcLang;
            c.TargetLanguage = _tgtLang;
            if (c.SourceLanguage == c.TargetLanguage)
            {
                c.TargetLanguage = (c.SourceLanguage == "zh") ? "en" : "zh";
            }
            c.UiTheme = _selectedTheme;
            c.HoverEnabled = _swHover.Checked;
            c.HoverDelayMs = _sldHoverDelay.Value;
            c.FontSize = _sldFontSize.Value;
            c.CardOpacity = _sldOpacity.Value / 100.0;
            c.AutoDetectSourceLanguage = _swAutoDetect.Checked;
            c.AutoDetectEnglish = _swAutoDetect.Checked;
            c.ShowVirtualFrame = _swVirtualFrame.Checked;
            c.ShowWordHighlight = _swWordHighlight.Checked;
            c.ShowMiniHud = _swShowHud.Checked;
            c.AutoScanIntervalMs = _config.AutoScanIntervalMs;

            c.ModifierDragEnabled = _swModDrag.Checked;
            c.SelectModifier = _selectedModifier;
            c.HotkeyToggleHud = _hkToggleHud.HotkeyValue;
            c.HotkeyToggleHover = _hkToggleHover.HotkeyValue;
            c.HotkeyBoxSelect = _hkBoxSelect.HotkeyValue;
            c.HotkeyFullScan = _hkFullScan.HotkeyValue;
            c.HotkeyTogglePause = _hkTogglePause.HotkeyValue;
            c.HotkeySwitchLang = _hkSwitchLang.HotkeyValue;

            c.TranslationProvider = _selectedProvider;
            c.AutoFallbackToOffline = _swAutoFallbackOffline.Checked;
            c.ApiEndpoint = _txtEndpoint.InputText.Trim();
            c.ApiKey = _txtApiKey.InputText.Trim();
            c.ApiModel = _txtModel.InputText.Trim();
            c.UseAiVisionForBoxSelect = _swAiVision.Checked;

            c.GameContextPrompt = _config.GameContextPrompt;
            c.JapaneseContextPrompt = _config.JapaneseContextPrompt;
            if (c.IsJapaneseMode()) c.JapaneseContextPrompt = _txtPrompt.InputText.Trim();
            else c.GameContextPrompt = _txtPrompt.InputText.Trim();

            return c;
        }

        private bool ValidateHotkeys(AppConfig candidate)
        {
            string[] names = new string[] { "呼出/隐藏悬浮条", "开关悬停查词", "一键框选", "整屏扫描", "暂停/恢复", "切换翻译语言" };
            string[] keys = new string[]
            {
                candidate.HotkeyToggleHud,
                candidate.HotkeyToggleHover,
                candidate.HotkeyBoxSelect,
                candidate.HotkeyFullScan,
                candidate.HotkeyTogglePause,
                candidate.HotkeySwitchLang
            };

            Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (candidate.ModifierDragEnabled && !string.IsNullOrWhiteSpace(candidate.SelectModifier))
            {
                int holdVk = HotkeySpec.ResolveHoldKeyVk(candidate.SelectModifier);
                // Bare non-modifier hold key (such as MouseX1 / Q / F2) shouldn't collide with a bare trigger hotkey
                if (holdVk > 0 && holdVk != NativeMethods.VK_CONTROL && holdVk != NativeMethods.VK_MENU && holdVk != NativeMethods.VK_SHIFT && holdVk != NativeMethods.VK_LWIN)
                {
                    seen[candidate.SelectModifier.Trim().ToUpperInvariant()] = "框选按住键";
                }
            }
            for (int i = 0; i < keys.Length; i++)
            {
                HotkeySpec spec = HotkeySpec.Parse(keys[i]);
                if (spec.IsEmpty) continue;
                string normalized = keys[i].Trim().ToUpperInvariant();
                string existingName;
                if (seen.TryGetValue(normalized, out existingName))
                {
                    MessageBox.Show(
                        string.Format("快捷键冲突：「{0}」与「{1}」都设置了 {2}，请修改为不同的按键。", existingName, names[i], keys[i]),
                        "快捷键冲突",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );
                    SwitchPage(1);
                    return false;
                }
                seen[normalized] = names[i];
            }
            return true;
        }

        private async void OnTestClicked(object sender, EventArgs e)
        {
            _lblTestStatus.ForeColor = _pal.TextPrimary;
            _lblTestStatus.Text = "正在测试翻译...";
            AppConfig candidate = BuildCandidateConfig();
            string sample = candidate.SourceLanguage == "ja"
                ? "修道院の奥に、まだ誰も知らない真実が隠されている。"
                : (candidate.SourceLanguage == "zh"
                    ? "修道院院长正在缮写室里等你。"
                    : "The abbot awaits you in the scriptorium.");

            Stopwatch sw = Stopwatch.StartNew();
            TranslationResult res = await _translationService.TranslateSentenceAsync(sample, candidate);
            sw.Stop();

            if (res.Success)
            {
                _lblTestStatus.ForeColor = _pal.TextPrimary;
                _lblTestStatus.Text = string.Format("测试成功 · {0} ms", sw.ElapsedMilliseconds);
                MessageBox.Show(
                    string.Format("方向：{0}\n引擎：{1}\n耗时：{2} ms\n\n原文：{3}\n译文：{4}",
                        candidate.GetPairFullLabel(),
                        res.EngineName,
                        sw.ElapsedMilliseconds,
                        res.OriginalText,
                        res.TranslatedText),
                    "翻译测试成功",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            else
            {
                _lblTestStatus.ForeColor = _pal.TextMuted;
                _lblTestStatus.Text = "测试失败";
                MessageBox.Show(res.ErrorMessage, "翻译测试失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            RefreshStatusBadges();
        }

        private void OnSaveClicked(object sender, EventArgs e)
        {
            AppConfig updated = BuildCandidateConfig();
            if (!ValidateHotkeys(updated)) return;

            _config.UiTheme = updated.UiTheme;
            _config.SourceLanguage = updated.SourceLanguage;
            _config.TargetLanguage = updated.TargetLanguage;
            _config.HoverEnabled = updated.HoverEnabled;
            _config.HoverDelayMs = updated.HoverDelayMs;
            _config.FontSize = updated.FontSize;
            _config.CardOpacity = updated.CardOpacity;
            _config.AutoDetectSourceLanguage = updated.AutoDetectSourceLanguage;
            _config.AutoDetectEnglish = updated.AutoDetectSourceLanguage;
            _config.ShowVirtualFrame = updated.ShowVirtualFrame;
            _config.ShowWordHighlight = updated.ShowWordHighlight;
            _config.ShowMiniHud = updated.ShowMiniHud;

            _config.ModifierDragEnabled = updated.ModifierDragEnabled;
            _config.SelectModifier = updated.SelectModifier;
            _config.HotkeyToggleHud = updated.HotkeyToggleHud;
            _config.HotkeyToggleHover = updated.HotkeyToggleHover;
            _config.HotkeyBoxSelect = updated.HotkeyBoxSelect;
            _config.HotkeyFullScan = updated.HotkeyFullScan;
            _config.HotkeyTogglePause = updated.HotkeyTogglePause;
            _config.HotkeySwitchLang = updated.HotkeySwitchLang;

            _config.TranslationProvider = updated.TranslationProvider;
            _config.AutoFallbackToOffline = updated.AutoFallbackToOffline;
            _config.ApiEndpoint = updated.ApiEndpoint;
            _config.ApiKey = updated.ApiKey;
            _config.ApiModel = updated.ApiModel;
            _config.UseAiVisionForBoxSelect = updated.UseAiVisionForBoxSelect;
            _config.GameContextPrompt = updated.GameContextPrompt;
            _config.JapaneseContextPrompt = updated.JapaneseContextPrompt;
            _config.Save();

            if (SettingsSaved != null) SettingsSaved();
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_wheelFilter != null)
                {
                    try { Application.RemoveMessageFilter(_wheelFilter); } catch { }
                }
                if (_srcLangMenu != null) _srcLangMenu.Dispose();
                if (_tgtLangMenu != null) _tgtLangMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
