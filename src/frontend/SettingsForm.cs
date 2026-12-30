using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace GameTranslator
{
    /// <summary>
    /// Minimalist Apple layered rounded-rectangle card Settings window.
    /// Supports live Dark/Light switching AND live Chinese / English / Japanese UI language switching!
    /// </summary>
    public class SettingsForm : Form
    {
        private readonly AppConfig _config;
        private readonly OcrService _ocrService;
        private readonly DictionaryService _dictService;
        private readonly TranslationService _translationService;

        private ApplePalette _pal;
        private string _selectedTheme = "dark";
        private string _selectedUiLang = "zh";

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

        // Sidebar nested cards: UI Language + Appearance Theme
        private AppleCardPanel _uiLangSubCard;
        private Label _lblUiLangCaption;
        private ApplePillButton _btnUiZh;
        private ApplePillButton _btnUiEn;
        private ApplePillButton _btnUiJa;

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

        // Dynamic theme & i18n registries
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
        private readonly List<KeyValuePair<Control, string>> _localizedControls = new List<KeyValuePair<Control, string>>();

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
            _selectedUiLang = config != null ? config.GetEffectiveUiLanguage() : "zh";
            UiStrings.SetLanguage(_selectedUiLang);
            _pal = _selectedTheme == "light" ? ApplePalette.Light : ApplePalette.Dark;

            Text = UiStrings.T("app.settings_title");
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
            ApplyLocalization();
            SwitchPage(0);

            Paint += OnWindowPaint;
            FormClosed += delegate { UiStrings.SyncFromConfig(_config); };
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

        private void BindKey(Control ctrl, string key)
        {
            _localizedControls.Add(new KeyValuePair<Control, string>(ctrl, key));
        }

        private void BuildLayout()
        {
            _topBar = new Panel();
            _topBar.SetBounds(16, 10, Width - 32, 34);
            _topBar.BackColor = Color.Transparent;
            AttachWindowDrag(_topBar);

            _lblTopTitle = CreatePrimaryLabel("", 4, 6, 300, 22, 10.5f, true);
            BindKey(_lblTopTitle, "app.settings_title");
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

            // Left Navigation Rounded Card
            _sidebarCard = CreateLayer1Card(16, 50, 186, 548);
            _lblBrand = CreatePrimaryLabel("", 18, 18, 150, 26, 13f, true);
            BindKey(_lblBrand, "app.name");
            _lblBrandSub = CreateMutedLabel("", 18, 45, 154, 18, 8.0f);
            BindKey(_lblBrandSub, "app.brand_sub");
            _sidebarCard.Controls.Add(_lblBrand);
            _sidebarCard.Controls.Add(_lblBrandSub);

            string[] navKeys = new string[] { "nav.general", "nav.hotkeys", "nav.engines" };
            _navButtons = new ApplePillButton[navKeys.Length];
            for (int i = 0; i < navKeys.Length; i++)
            {
                int pageIdx = i;
                ApplePillButton nb = new ApplePillButton();
                nb.LeftAlign = true;
                nb.CornerRadius = 11;
                nb.Font = new Font(AppleDraw.UiFontFamily, 9.2f, FontStyle.Bold);
                nb.SetBounds(12, 80 + i * 44, 162, 36);
                nb.Click += delegate { SwitchPage(pageIdx); };
                BindKey(nb, navKeys[i]);
                _sidebarCard.Controls.Add(nb);
                _navButtons[i] = nb;
            }

            // Nested UI Language Switcher Sub-Card (always visible in sidebar!)
            _uiLangSubCard = CreateLayer2Card(12, 364, 162, 74);
            _lblUiLangCaption = CreateSecondaryLabel("", 10, 8, 140, 18, 8.2f, true);
            BindKey(_lblUiLangCaption, "sidebar.ui_lang");

            _btnUiZh = CreateSidebarMiniPill("中文", 8, 33, 46, 30, delegate { SwitchUiLanguage("zh"); });
            _btnUiEn = CreateSidebarMiniPill("EN", 58, 33, 46, 30, delegate { SwitchUiLanguage("en"); });
            _btnUiJa = CreateSidebarMiniPill("日", 108, 33, 46, 30, delegate { SwitchUiLanguage("ja"); });
            _uiLangSubCard.Controls.AddRange(new Control[] { _lblUiLangCaption, _btnUiZh, _btnUiEn, _btnUiJa });
            _sidebarCard.Controls.Add(_uiLangSubCard);

            // Nested Appearance Theme Sub-Card
            _themeSubCard = CreateLayer2Card(12, 446, 162, 86);
            _lblThemeCaption = CreateSecondaryLabel("", 10, 10, 140, 18, 8.2f, true);
            BindKey(_lblThemeCaption, "sidebar.theme");

            _btnThemeDark = new ApplePillButton();
            _btnThemeDark.CornerRadius = 9;
            _btnThemeDark.Font = new Font(AppleDraw.UiFontFamily, 8.6f, FontStyle.Bold);
            _btnThemeDark.SetBounds(10, 36, 68, 32);
            _btnThemeDark.Click += delegate { SwitchTheme("dark"); };
            BindKey(_btnThemeDark, "theme.dark");

            _btnThemeLight = new ApplePillButton();
            _btnThemeLight.CornerRadius = 9;
            _btnThemeLight.Font = new Font(AppleDraw.UiFontFamily, 8.6f, FontStyle.Bold);
            _btnThemeLight.SetBounds(84, 36, 68, 32);
            _btnThemeLight.Click += delegate { SwitchTheme("light"); };
            BindKey(_btnThemeLight, "theme.light");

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

            _btnTest = CreateStdPill("", 14, 13, 96, 32);
            BindKey(_btnTest, "btn.test");
            _btnTest.Click += OnTestClicked;

            _lblTestStatus = CreateMutedLabel("", 120, 19, 236, 20, 8.6f);

            _btnCancel = CreateStdPill("", 364, 13, 80, 32);
            BindKey(_btnCancel, "btn.cancel");
            _btnCancel.Click += delegate { Close(); };

            _btnSave = new ApplePillButton();
            _btnSave.IsPrimary = true;
            _btnSave.CornerRadius = 10;
            _btnSave.Font = new Font(AppleDraw.UiFontFamily, 8.9f, FontStyle.Bold);
            _btnSave.SetBounds(452, 13, 108, 32);
            _btnSave.Click += OnSaveClicked;
            BindKey(_btnSave, "btn.save");

            _footerCard.Controls.AddRange(new Control[] { _btnTest, _lblTestStatus, _btnCancel, _btnSave });
            Controls.Add(_footerCard);
        }

        private ApplePillButton CreateSidebarMiniPill(string text, int x, int y, int w, int h, Action onClick)
        {
            ApplePillButton b = new ApplePillButton();
            b.Text = text;
            b.CornerRadius = 8;
            b.Font = new Font(AppleDraw.UiFontFamily, 8.4f, FontStyle.Bold);
            b.SetBounds(x, y, w, h);
            b.Click += delegate { if (onClick != null) onClick(); };
            return b;
        }

        private AppleScrollPage CreateScrollPage(int contentHeight)
        {
            return new AppleScrollPage(contentHeight);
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

            private int MaxScroll { get { return Math.Max(0, _contentHeight - Height); } }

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

            // Card 1: Language Pair + OCR Status
            AppleCardPanel cardLang = CreateLayer1Card(0, 0, w, 174);
            Label lblCardLang = CreatePrimaryLabel("", 16, 14, 340, 22, 9.8f, true);
            BindKey(lblCardLang, "gen.card_lang");
            cardLang.Controls.Add(lblCardLang);

            AppleCardPanel podLang = CreateLayer2Card(14, 44, w - 28, 52);
            _btnSrcLang = CreateStdPill("", 10, 9, 194, 34);
            _btnSrcLang.Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Bold);
            _btnSrcLang.Click += delegate
            {
                if (_srcLangMenu != null) _srcLangMenu.Show(_btnSrcLang, new Point(0, _btnSrcLang.Height + 4));
            };

            _btnSwapLang = new ApplePillButton();
            _btnSwapLang.IsPrimary = true;
            _btnSwapLang.CornerRadius = 10;
            _btnSwapLang.Font = new Font(AppleDraw.UiFontFamily, 8.6f, FontStyle.Bold);
            _btnSwapLang.SetBounds(214, 9, 98, 34);
            BindKey(_btnSwapLang, "btn.swap");
            _btnSwapLang.Click += delegate
            {
                string tmp = _srcLang;
                _srcLang = _tgtLang;
                _tgtLang = tmp;
                UpdateLanguageButtons();
            };

            _btnTgtLang = CreateStdPill("", 322, 9, 194, 34);
            _btnTgtLang.Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Bold);
            _btnTgtLang.Click += delegate
            {
                if (_tgtLangMenu != null) _tgtLangMenu.Show(_btnTgtLang, new Point(0, _btnTgtLang.Height + 4));
            };
            podLang.Controls.AddRange(new Control[] { _btnSrcLang, _btnSwapLang, _btnTgtLang });
            cardLang.Controls.Add(podLang);

            AppleCardPanel podOcr = CreateLayer2Card(14, 106, w - 28, 54);
            _lblEnOcrBadge = CreateSecondaryLabel("", 14, 16, 136, 22, 8.3f, false);
            _lblJaOcrBadge = CreateSecondaryLabel("", 154, 16, 136, 22, 8.3f, false);
            _lblZhOcrBadge = CreateSecondaryLabel("", 294, 16, 136, 22, 8.3f, false);

            ApplePillButton btnRefreshOcr = CreateStdPill("", w - 28 - 76, 12, 64, 28);
            btnRefreshOcr.Font = new Font(AppleDraw.UiFontFamily, 8.2f);
            BindKey(btnRefreshOcr, "btn.refresh");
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
            Label lblCardToggles = CreatePrimaryLabel("", 16, 14, 340, 22, 9.8f, true);
            BindKey(lblCardToggles, "gen.card_toggles");
            cardToggles.Controls.Add(lblCardToggles);

            _swHover = AddToggleRow(cardToggles, 44, "gen.sw_hover_t", "gen.sw_hover_s", w, true);
            _swAutoDetect = AddToggleRow(cardToggles, 84, "gen.sw_autodetect_t", "gen.sw_autodetect_s", w, true);
            _swVirtualFrame = AddToggleRow(cardToggles, 124, "gen.sw_vframe_t", "gen.sw_vframe_s", w, true);
            _swWordHighlight = AddToggleRow(cardToggles, 164, "gen.sw_highlight_t", "gen.sw_highlight_s", w, true);
            _swShowHud = AddToggleRow(cardToggles, 204, "gen.sw_hud_t", "gen.sw_hud_s", w, false);
            page.ContentControls.Add(cardToggles);

            // Card 3: Fine-tuning Sliders
            AppleCardPanel cardSliders = CreateLayer1Card(0, 462, w, 178);
            Label lblCardSliders = CreatePrimaryLabel("", 16, 14, 340, 22, 9.8f, true);
            BindKey(lblCardSliders, "gen.card_sliders");
            cardSliders.Controls.Add(lblCardSliders);

            _sldHoverDelay = AddSliderRow(cardSliders, 46, "gen.sld_delay", 150, 1500, w, out _lblHoverDelayVal, " ms", true);
            _sldFontSize = AddSliderRow(cardSliders, 90, "gen.sld_font", 9, 18, w, out _lblFontSizeVal, " pt", true);
            _sldOpacity = AddSliderRow(cardSliders, 134, "gen.sld_opacity", 65, 100, w, out _lblOpacityVal, "%", false);
            page.ContentControls.Add(cardSliders);

            return page;
        }

        private AppleScrollPage BuildHotkeysPage()
        {
            AppleScrollPage page = CreateScrollPage(534);
            int w = 556;

            // Card 1: Global Hold-to-Drag Selection Key
            AppleCardPanel cardMod = CreateLayer1Card(0, 0, w, 184);
            Label lblCardMod = CreatePrimaryLabel("", 16, 14, 320, 22, 9.8f, true);
            BindKey(lblCardMod, "hk.card_box");
            cardMod.Controls.Add(lblCardMod);

            _swModDrag = AddToggleRow(cardMod, 44, "hk.sw_drag_t", "hk.sw_drag_s", w, false);

            AppleCardPanel podMod = CreateLayer2Card(14, 88, w - 28, 82);
            Label lblHold = CreateSecondaryLabel("", 12, 12, 220, 20, 8.5f, false);
            BindKey(lblHold, "hk.hold_label");
            podMod.Controls.Add(lblHold);

            _hkSelectHoldKey = new AppleHotkeyPill();
            _hkSelectHoldKey.AllowSingleModifier = true;
            _hkSelectHoldKey.EmptyFallbackValue = "Ctrl";
            _hkSelectHoldKey.SetBounds(w - 28 - 166, 7, 154, 30);
            _hkSelectHoldKey.HotkeyChanged += delegate { SelectModifier(_hkSelectHoldKey.HotkeyValue); };
            _hotkeyPills.Add(_hkSelectHoldKey);
            podMod.Controls.Add(_hkSelectHoldKey);

            Label lblPresets = CreateMutedLabel("", 12, 51, 66, 18, 8.0f);
            BindKey(lblPresets, "hk.presets");
            podMod.Controls.Add(lblPresets);

            _btnModCtrl = CreateModPill("Ctrl", 82, 46, 58, 26, "Ctrl");
            _btnModX1 = CreateModPill("", 146, 46, 74, 26, "MouseX1");
            BindKey(_btnModX1, "hk.preset_x1");
            _btnModX2 = CreateModPill("", 226, 46, 74, 26, "MouseX2");
            BindKey(_btnModX2, "hk.preset_x2");
            _btnModMid = CreateModPill("", 306, 46, 72, 26, "MouseMiddle");
            BindKey(_btnModMid, "hk.preset_mid");
            _btnModAlt = CreateModPill("Alt", 384, 46, 56, 26, "Alt");
            podMod.Controls.AddRange(new Control[] { _btnModCtrl, _btnModX1, _btnModX2, _btnModMid, _btnModAlt });
            cardMod.Controls.Add(podMod);
            page.ContentControls.Add(cardMod);

            // Card 2: Global Hotkey Keycap List
            AppleCardPanel cardKeys = CreateLayer1Card(0, 200, w, 316);
            Label lblCardKeys = CreatePrimaryLabel("", 16, 14, 170, 22, 9.8f, true);
            BindKey(lblCardKeys, "hk.card_global");
            Label lblKeyHint = CreateMutedLabel("", 188, 16, 270, 18, 7.8f);
            BindKey(lblKeyHint, "hk.global_hint");
            cardKeys.Controls.Add(lblCardKeys);
            cardKeys.Controls.Add(lblKeyHint);

            ApplePillButton btnResetKeys = CreateStdPill("", w - 92, 11, 76, 26);
            btnResetKeys.Font = new Font(AppleDraw.UiFontFamily, 8.0f);
            BindKey(btnResetKeys, "btn.reset_default");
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

            _hkToggleHud = AddHotkeyRow(cardKeys, 48, "hk.row_hud", w, true);
            _hkToggleHover = AddHotkeyRow(cardKeys, 92, "hk.row_hover", w, true);
            _hkBoxSelect = AddHotkeyRow(cardKeys, 136, "hk.row_box", w, true);
            _hkFullScan = AddHotkeyRow(cardKeys, 180, "hk.row_scan", w, true);
            _hkTogglePause = AddHotkeyRow(cardKeys, 224, "hk.row_pause", w, true);
            _hkSwitchLang = AddHotkeyRow(cardKeys, 268, "hk.row_lang", w, false);
            page.ContentControls.Add(cardKeys);

            return page;
        }

        private AppleScrollPage BuildTranslationPage()
        {
            AppleScrollPage page = CreateScrollPage(624);
            int w = 556;

            // Card 1: Engine Selector
            AppleCardPanel cardProv = CreateLayer1Card(0, 0, w, 198);
            Label lblProv = CreatePrimaryLabel("", 16, 14, 300, 22, 9.8f, true);
            BindKey(lblProv, "eng.card_mode");
            cardProv.Controls.Add(lblProv);

            int bw = (w - 40) / 2;
            _btnProvFree = CreateProviderPill("", 14, 46, bw, 42, "Free");
            BindKey(_btnProvFree, "eng.prov_free");
            _btnProvOffline = CreateProviderPill("", 26 + bw, 46, bw, 42, "Offline");
            BindKey(_btnProvOffline, "eng.prov_offline");
            _btnProvOpenAi = CreateProviderPill("", 14, 96, bw, 42, "OpenAI");
            BindKey(_btnProvOpenAi, "eng.prov_openai");
            _btnProvGemini = CreateProviderPill("", 26 + bw, 96, bw, 42, "Gemini");
            BindKey(_btnProvGemini, "eng.prov_gemini");

            cardProv.Controls.AddRange(new Control[] { _btnProvFree, _btnProvOffline, _btnProvOpenAi, _btnProvGemini });
            _swAutoFallbackOffline = AddToggleRow(cardProv, 148, "eng.sw_fallback_t", "eng.sw_fallback_s", w, false);
            page.ContentControls.Add(cardProv);

            // Card 2: Offline Assets Card
            AppleCardPanel cardOff = CreateLayer1Card(0, 216, w, 108);
            Label lblOff = CreatePrimaryLabel("", 16, 14, 300, 22, 9.8f, true);
            BindKey(lblOff, "eng.card_offline");
            cardOff.Controls.Add(lblOff);

            AppleCardPanel podStats = CreateLayer2Card(14, 42, w - 28, 52);
            _lblDictStats = CreateSecondaryLabel("", 12, 7, w - 52, 18, 8.3f, false);
            _lblOfflineNmtStatus = CreateMutedLabel("", 12, 28, w - 52, 18, 8.1f);
            podStats.Controls.Add(_lblDictStats);
            podStats.Controls.Add(_lblOfflineNmtStatus);
            cardOff.Controls.Add(podStats);
            page.ContentControls.Add(cardOff);

            // Card 3: AI API Configuration Card
            _aiConfigCard = CreateLayer1Card(0, 340, w, 268);
            Label lblAi = CreatePrimaryLabel("", 16, 14, 340, 22, 9.8f, true);
            BindKey(lblAi, "eng.card_ai");
            _aiConfigCard.Controls.Add(lblAi);

            Label lUrl = CreateSecondaryLabel("", 16, 48, 84, 20, 8.6f, false);
            BindKey(lUrl, "eng.api_url");
            _aiConfigCard.Controls.Add(lUrl);
            _txtEndpoint = CreateRoundedInput(104, 43, w - 120, 30, false);

            Label lKey = CreateSecondaryLabel("", 16, 86, 84, 20, 8.6f, false);
            BindKey(lKey, "eng.api_key");
            _aiConfigCard.Controls.Add(lKey);
            _txtApiKey = CreateRoundedInput(104, 81, w - 120, 30, false);
            _txtApiKey.InnerBox.UseSystemPasswordChar = true;

            Label lMod = CreateSecondaryLabel("", 16, 124, 84, 20, 8.6f, false);
            BindKey(lMod, "eng.api_model");
            _aiConfigCard.Controls.Add(lMod);
            _txtModel = CreateRoundedInput(104, 119, 210, 30, false);

            _swAiVision = new AppleToggleSwitch();
            _swAiVision.SetBounds(w - 58, 122, 42, 24);
            _toggles.Add(_swAiVision);
            Label lVis = CreateSecondaryLabel("", 328, 124, 160, 20, 8.4f, false);
            BindKey(lVis, "eng.ai_vision");
            _aiConfigCard.Controls.Add(lVis);
            _aiConfigCard.Controls.Add(_swAiVision);

            Label lPrm = CreateSecondaryLabel("", 16, 162, 160, 20, 8.6f, false);
            BindKey(lPrm, "eng.prompt");
            _aiConfigCard.Controls.Add(lPrm);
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
            l.UseMnemonic = false;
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
            l.UseMnemonic = false;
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
            l.UseMnemonic = false;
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
            b.Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Bold);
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

        private AppleToggleSwitch AddToggleRow(AppleCardPanel card, int y, string titleKey, string subtitleKey, int cardW, bool addDivider)
        {
            Label t = CreatePrimaryLabel("", 16, y + 2, cardW - 90, 18, 9.0f, false);
            Label s = CreateMutedLabel("", 16, y + 20, cardW - 90, 16, 7.8f);
            BindKey(t, titleKey);
            BindKey(s, subtitleKey);
            card.Controls.Add(t);
            card.Controls.Add(s);

            AppleToggleSwitch sw = new AppleToggleSwitch();
            sw.SetBounds(cardW - 58, y + 8, 42, 24);
            _toggles.Add(sw);
            card.Controls.Add(sw);

            if (addDivider) card.DividerYs.Add(y + 40);
            return sw;
        }

        private AppleSlider AddSliderRow(AppleCardPanel card, int y, string titleKey, int min, int max, int cardW, out Label valLabel, string unit, bool addDivider)
        {
            Label t = CreatePrimaryLabel("", 16, y + 6, 134, 20, 8.8f, false);
            BindKey(t, titleKey);
            card.Controls.Add(t);

            AppleSlider sld = new AppleSlider();
            sld.Minimum = min;
            sld.Maximum = max;
            sld.SetBounds(154, y + 4, cardW - 242, 26);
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

        private AppleHotkeyPill AddHotkeyRow(AppleCardPanel card, int y, string labelKey, int cardW, bool addDivider)
        {
            Label l = CreatePrimaryLabel("", 16, y + 7, 300, 20, 9.0f, false);
            BindKey(l, labelKey);
            card.Controls.Add(l);
            AppleHotkeyPill pill = new AppleHotkeyPill();
            pill.SetBounds(cardW - 156, y + 2, 140, 30);
            _hotkeyPills.Add(pill);
            card.Controls.Add(pill);
            if (addDivider) card.DividerYs.Add(y + 40);
            return pill;
        }

        // --- Live UI Language & Theme Switching ---

        private void SwitchUiLanguage(string langCode)
        {
            _selectedUiLang = AppConfig.NormalizeUiLang(langCode);
            if (_selectedUiLang == "auto") _selectedUiLang = "zh";
            UiStrings.SetLanguage(_selectedUiLang);
            ApplyLocalization();
        }

        private void ApplyLocalization()
        {
            Text = UiStrings.T("app.settings_title");

            for (int i = 0; i < _localizedControls.Count; i++)
            {
                _localizedControls[i].Key.Text = UiStrings.T(_localizedControls[i].Value);
            }

            _btnUiZh.IsActive = (_selectedUiLang == "zh");
            _btnUiEn.IsActive = (_selectedUiLang == "en");
            _btnUiJa.IsActive = (_selectedUiLang == "ja");

            UpdateLanguageButtons();
            RebuildLanguageMenus();
            RefreshStatusBadges();

            for (int i = 0; i < _hotkeyPills.Count; i++) _hotkeyPills[i].Invalidate();
            Invalidate(true);
        }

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

            _btnUiZh.ApplyPalette(_pal);
            _btnUiEn.ApplyPalette(_pal);
            _btnUiJa.ApplyPalette(_pal);
            _btnUiZh.IsActive = (_selectedUiLang == "zh");
            _btnUiEn.IsActive = (_selectedUiLang == "en");
            _btnUiJa.IsActive = (_selectedUiLang == "ja");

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

            string[] codes = new string[] { "en", "ja", "zh" };
            for (int i = 0; i < codes.Length; i++)
            {
                string code = codes[i];
                ToolStripMenuItem item = new ToolStripMenuItem(UiStrings.GetDropdownLangName(code));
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

        private void UpdateLanguageButtons()
        {
            _btnSrcLang.Text = UiStrings.GetDropdownLangName(_srcLang) + " ▾";
            _btnTgtLang.Text = UiStrings.GetDropdownLangName(_tgtLang) + " ▾";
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

        private string FormatOcrTag(string rawTag)
        {
            if (rawTag == "内置引擎") return UiStrings.T("ocr.builtin_tag");
            return rawTag;
        }

        private void RefreshStatusBadges()
        {
            _lblEnOcrBadge.Text = _ocrService.IsEnglishAvailable
                ? UiStrings.F("ocr.ready", UiStrings.T("ocr.en_prefix"), FormatOcrTag(_ocrService.EnglishLanguageTag))
                : UiStrings.F("ocr.missing", UiStrings.T("ocr.en_prefix"));
            _lblEnOcrBadge.ForeColor = _ocrService.IsEnglishAvailable ? _pal.StatusOk : _pal.StatusWarn;

            _lblJaOcrBadge.Text = _ocrService.IsJapaneseAvailable
                ? UiStrings.F("ocr.ready", UiStrings.T("ocr.ja_prefix"), FormatOcrTag(_ocrService.JapaneseLanguageTag))
                : UiStrings.F("ocr.missing", UiStrings.T("ocr.ja_prefix"));
            _lblJaOcrBadge.ForeColor = _ocrService.IsJapaneseAvailable ? _pal.StatusOk : _pal.StatusWarn;

            _lblZhOcrBadge.Text = _ocrService.IsChineseAvailable
                ? UiStrings.F("ocr.ready", UiStrings.T("ocr.zh_prefix"), FormatOcrTag(_ocrService.ChineseLanguageTag))
                : UiStrings.F("ocr.missing", UiStrings.T("ocr.zh_prefix"));
            _lblZhOcrBadge.ForeColor = _ocrService.IsChineseAvailable ? _pal.StatusOk : _pal.StatusWarn;

            int enCount = _dictService != null ? _dictService.CoreEntryCount : 0;
            int jaCount = _dictService != null ? _dictService.JapaneseCoreEntryCount : 0;
            int cacheCount = _dictService != null ? _dictService.CachedEntryCount : 0;
            _lblDictStats.Text = UiStrings.F("eng.dict_stats", enCount, jaCount, cacheCount);

            string nmtStat = _translationService != null && _translationService.OfflineNmt != null
                ? _translationService.OfflineNmt.GetStatusSummary()
                : UiStrings.T("eng.not_installed");
            _lblOfflineNmtStatus.Text = UiStrings.F("eng.nmt_status", nmtStat);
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
            c.UiLanguage = _selectedUiLang;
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
            string[] names = new string[]
            {
                UiStrings.T("hk.row_hud"),
                UiStrings.T("hk.row_hover"),
                UiStrings.T("hk.row_box"),
                UiStrings.T("hk.row_scan"),
                UiStrings.T("hk.row_pause"),
                UiStrings.T("hk.row_lang")
            };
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
                if (holdVk > 0 && holdVk != NativeMethods.VK_CONTROL && holdVk != NativeMethods.VK_MENU && holdVk != NativeMethods.VK_SHIFT && holdVk != NativeMethods.VK_LWIN)
                {
                    seen[candidate.SelectModifier.Trim().ToUpperInvariant()] = UiStrings.T("hk.card_box");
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
                        UiStrings.F("hk.conflict_msg", existingName, names[i], HotkeySpec.DisplayLabel(keys[i])),
                        UiStrings.T("hk.conflict_title"),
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
            _lblTestStatus.Text = UiStrings.T("test.running");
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
                _lblTestStatus.Text = UiStrings.F("test.ok_short", sw.ElapsedMilliseconds);
                MessageBox.Show(
                    UiStrings.F("test.ok_body", candidate.GetPairFullLabel(), res.EngineName, sw.ElapsedMilliseconds, res.OriginalText, res.TranslatedText),
                    UiStrings.T("test.ok_title"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            else
            {
                _lblTestStatus.ForeColor = _pal.TextMuted;
                _lblTestStatus.Text = UiStrings.T("test.fail_short");
                MessageBox.Show(res.ErrorMessage, UiStrings.T("test.fail_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            RefreshStatusBadges();
        }

        private void OnSaveClicked(object sender, EventArgs e)
        {
            AppConfig updated = BuildCandidateConfig();
            if (!ValidateHotkeys(updated)) return;

            _config.UiTheme = updated.UiTheme;
            _config.UiLanguage = updated.UiLanguage;
            UiStrings.SyncFromConfig(_config);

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
