using System;
using System.Drawing;
using System.Windows.Forms;

namespace GameTranslator
{
    /// <summary>
    /// Minimalist Apple monochrome layered rounded-rectangle translation popup card.
    /// Outer rounded frame housing nested rounded cards (editable source card + scrollable result card).
    /// Non-activating on popup, activates smoothly when user clicks into the source edit box for full IME input.
    /// </summary>
    public class TooltipForm : Form
    {
        private readonly Panel _headerPanel;
        private readonly Label _titleLabel;
        private readonly Label _metaLabel;
        private readonly ApplePillButton _editBtn;
        private readonly ApplePillButton _copyBtn;
        private readonly ApplePillButton _pinBtn;
        private readonly ApplePillButton _closeBtn;

        // Nested Layer-1 Rounded Card: Editable Source Text
        private readonly AppleCardPanel _editCard;
        private readonly Label _editHintLabel;
        private readonly ApplePillButton _resetEditBtn;
        private readonly ApplePillButton _retranslateBtn;
        private readonly AppleCardPanel _sourceInputPod;
        private readonly TextBox _sourceEditBox;

        // Nested Layer-1 Rounded Card: Translation Output
        private readonly AppleCardPanel _resultCard;
        private readonly Panel _translationScrollPanel;
        private readonly Label _translationLabel;
        private readonly Label _footerLabel;

        private readonly Timer _liveDebounceTimer;
        private readonly Timer _copyResetTimer;

        private ApplePalette _pal = ApplePalette.Dark;
        private string _lastCopyText = "";
        private string _initialOcrText = "";
        private bool _isPinned;
        private bool _isSentenceMode;
        private bool _isEditVisible;
        private bool _suppressEditEvents;
        private bool _isEditorFocused;
        private int _currentFontSize = 11;
        private int _currentMaxWidth = 490;
        private Rectangle _lastAnchorRect = Rectangle.Empty;

        // Drag card by header
        private bool _draggingCard;
        private Point _dragStartMouse;
        private Point _dragStartLocation;

        public event Action<string> SourceTextEdited;

        public bool IsPinned { get { return _isPinned; } }
        public bool IsSentenceMode { get { return _isSentenceMode; } }
        public bool HasEditableSourceText { get { return _isEditVisible && Visible; } }

        public string CurrentSourceText
        {
            get
            {
                string t = _sourceEditBox != null ? _sourceEditBox.Text : "";
                return t.Replace("\r\n", "\n");
            }
        }

        public TooltipForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = _pal.CanvasBg;
            DoubleBuffered = true;
            Opacity = 0.95;

            _liveDebounceTimer = new Timer();
            _liveDebounceTimer.Interval = 420;
            _liveDebounceTimer.Tick += OnLiveDebounceTick;

            _copyResetTimer = new Timer();
            _copyResetTimer.Interval = 1100;
            _copyResetTimer.Tick += delegate
            {
                _copyResetTimer.Stop();
                _copyBtn.Text = UiStrings.T("tip.copy");
            };

            _headerPanel = new Panel();
            _headerPanel.Height = 28;
            _headerPanel.BackColor = Color.Transparent;
            _headerPanel.Cursor = Cursors.SizeAll;
            _headerPanel.MouseDown += OnHeaderMouseDown;
            _headerPanel.MouseMove += OnHeaderMouseMove;
            _headerPanel.MouseUp += OnHeaderMouseUp;

            _titleLabel = new Label();
            _titleLabel.AutoSize = true;
            _titleLabel.BackColor = Color.Transparent;
            _titleLabel.Font = new Font(AppleDraw.UiFontFamily, 10.5f, FontStyle.Bold);
            _titleLabel.Location = new Point(2, 3);
            _titleLabel.Cursor = Cursors.SizeAll;
            _titleLabel.MouseDown += OnHeaderMouseDown;
            _titleLabel.MouseMove += OnHeaderMouseMove;
            _titleLabel.MouseUp += OnHeaderMouseUp;
            _titleLabel.DoubleClick += delegate
            {
                if (!_isEditVisible && !string.IsNullOrEmpty(_initialOcrText))
                {
                    EnterEditMode();
                }
            };

            _metaLabel = new Label();
            _metaLabel.AutoSize = true;
            _metaLabel.BackColor = Color.Transparent;
            _metaLabel.Font = new Font(AppleDraw.UiFontFamily, 8.8f, FontStyle.Regular);
            _metaLabel.Location = new Point(100, 5);

            _closeBtn = CreateHeaderPill("×", 24);
            _closeBtn.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            _closeBtn.Click += delegate
            {
                _liveDebounceTimer.Stop();
                _isPinned = false;
                Hide();
            };

            _pinBtn = CreateHeaderPill("固定", 44);
            _pinBtn.Click += delegate
            {
                _isPinned = !_isPinned;
                UpdatePinVisual();
            };

            _copyBtn = CreateHeaderPill("复制", 42);
            _copyBtn.Click += delegate
            {
                if (!string.IsNullOrEmpty(_lastCopyText))
                {
                    try
                    {
                        Clipboard.SetText(_lastCopyText);
                        _copyBtn.Text = UiStrings.T("tip.copied");
                        _copyResetTimer.Stop();
                        _copyResetTimer.Start();
                    }
                    catch { }
                }
            };

            _editBtn = CreateHeaderPill("改字", 42);
            _editBtn.Visible = false;
            _editBtn.Click += delegate { EnterEditMode(); };

            _headerPanel.Controls.Add(_titleLabel);
            _headerPanel.Controls.Add(_metaLabel);
            _headerPanel.Controls.Add(_editBtn);
            _headerPanel.Controls.Add(_copyBtn);
            _headerPanel.Controls.Add(_pinBtn);
            _headerPanel.Controls.Add(_closeBtn);

            // Nested Rounded Card 1: Source Editor
            _editCard = new AppleCardPanel();
            _editCard.CornerRadius = 13;
            _editCard.EnableShadow = true;
            _editCard.Visible = false;

            _editHintLabel = new Label();
            _editHintLabel.AutoSize = true;
            _editHintLabel.BackColor = Color.Transparent;
            _editHintLabel.Text = "原文 · 可改字 / 增删词，实时翻译";
            _editHintLabel.Font = new Font(AppleDraw.UiFontFamily, 8.0f, FontStyle.Regular);
            _editHintLabel.Location = new Point(10, 8);

            _resetEditBtn = CreateTinyPill("重置", 38);
            _resetEditBtn.Visible = false;
            _resetEditBtn.Click += delegate
            {
                _suppressEditEvents = true;
                _sourceEditBox.Text = NormalizeForEditBox(_initialOcrText);
                _sourceEditBox.SelectionStart = _sourceEditBox.TextLength;
                _suppressEditEvents = false;
                _resetEditBtn.Visible = false;
                TriggerImmediateLiveTranslate();
            };

            _retranslateBtn = CreateTinyPill("翻译", 40);
            _retranslateBtn.IsPrimary = true;
            _retranslateBtn.Click += delegate { TriggerImmediateLiveTranslate(); };

            _sourceInputPod = new AppleCardPanel();
            _sourceInputPod.CornerRadius = 9;
            _sourceInputPod.Padding = new Padding(8, 6, 8, 6);

            _sourceEditBox = new TextBox();
            _sourceEditBox.Multiline = true;
            _sourceEditBox.WordWrap = true;
            _sourceEditBox.AcceptsReturn = false;
            _sourceEditBox.ScrollBars = ScrollBars.None;
            _sourceEditBox.BorderStyle = BorderStyle.None;
            _sourceEditBox.Font = new Font(AppleDraw.UiFontFamily, 9.8f, FontStyle.Regular);
            _sourceEditBox.Dock = DockStyle.Fill;
            _sourceEditBox.TextChanged += OnSourceEditTextChanged;
            _sourceEditBox.KeyDown += OnSourceEditKeyDown;
            _sourceEditBox.GotFocus += delegate
            {
                _isEditorFocused = true;
                _isPinned = true;
                UpdatePinVisual();
                UpdateSourcePodBorder();
            };
            _sourceEditBox.LostFocus += delegate
            {
                _isEditorFocused = false;
                UpdateSourcePodBorder();
            };

            _sourceInputPod.Controls.Add(_sourceEditBox);
            _editCard.Controls.Add(_editHintLabel);
            _editCard.Controls.Add(_resetEditBtn);
            _editCard.Controls.Add(_retranslateBtn);
            _editCard.Controls.Add(_sourceInputPod);

            // Nested Rounded Card 2: Translation Output
            _resultCard = new AppleCardPanel();
            _resultCard.CornerRadius = 13;
            _resultCard.EnableShadow = true;

            _translationScrollPanel = new Panel();
            _translationScrollPanel.AutoScroll = true;
            _translationScrollPanel.BackColor = Color.Transparent;

            _translationLabel = new Label();
            _translationLabel.AutoSize = false;
            _translationLabel.BackColor = Color.Transparent;
            _translationLabel.Font = new Font(AppleDraw.UiFontFamily, 11f, FontStyle.Regular);
            _translationScrollPanel.Controls.Add(_translationLabel);
            _resultCard.Controls.Add(_translationScrollPanel);

            _footerLabel = new Label();
            _footerLabel.AutoSize = true;
            _footerLabel.BackColor = Color.Transparent;
            _footerLabel.Font = new Font(AppleDraw.UiFontFamily, 8.2f, FontStyle.Regular);

            Controls.Add(_headerPanel);
            Controls.Add(_editCard);
            Controls.Add(_resultCard);
            Controls.Add(_footerLabel);

            ApplyTheme(_pal);
            Paint += OnCardPaint;
        }

        private static ApplePillButton CreateHeaderPill(string text, int width)
        {
            ApplePillButton btn = new ApplePillButton();
            btn.Text = text;
            btn.Width = width;
            btn.Height = 24;
            btn.CornerRadius = 8;
            btn.Font = new Font(AppleDraw.UiFontFamily, 8.2f, FontStyle.Regular);
            return btn;
        }

        private static ApplePillButton CreateTinyPill(string text, int width)
        {
            ApplePillButton btn = new ApplePillButton();
            btn.Text = text;
            btn.Width = width;
            btn.Height = 20;
            btn.CornerRadius = 7;
            btn.Font = new Font(AppleDraw.UiFontFamily, 7.8f, FontStyle.Bold);
            return btn;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                Point clientPt = PointToClient(Cursor.Position);
                if (IsPointInsideEditor(clientPt))
                {
                    m.Result = (IntPtr)NativeMethods.MA_ACTIVATE;
                    return;
                }
                m.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        private bool IsPointInsideEditor(Point clientPt)
        {
            if (!_isEditVisible || !_editCard.Visible) return false;
            Rectangle editorRectInForm = new Rectangle(
                _editCard.Left + _sourceInputPod.Left,
                _editCard.Top + _sourceInputPod.Top,
                _sourceInputPod.Width,
                _sourceInputPod.Height
            );
            return editorRectInForm.Contains(clientPt);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.ApplyModernWindowChrome(Handle, _pal.IsDark, NativeMethods.DWMWCP_ROUND);
            AppleDraw.ApplyLegacyRoundedRegionIfNeeded(this, 15);
        }

        private void ApplyTheme(ApplePalette pal)
        {
            _pal = pal ?? ApplePalette.Dark;
            BackColor = _pal.CanvasBg;

            _titleLabel.ForeColor = _pal.TextPrimary;
            _metaLabel.ForeColor = _pal.TextSecondary;
            _editHintLabel.ForeColor = _pal.TextSecondary;
            _translationLabel.ForeColor = _pal.TextPrimary;
            _footerLabel.ForeColor = _pal.TextMuted;

            _editBtn.ApplyPalette(_pal);
            _copyBtn.ApplyPalette(_pal);
            _pinBtn.ApplyPalette(_pal);
            _closeBtn.ApplySubtlePalette(_pal);

            _editCard.ApplyPalette(_pal, false);
            _resetEditBtn.ApplyPalette(_pal);
            _retranslateBtn.ApplyPalette(_pal);
            _retranslateBtn.IsPrimary = true;

            _sourceInputPod.ApplyPalette(_pal, true);
            _sourceInputPod.FillColor = _pal.InputBg;
            _sourceInputPod.FillBottomColor = _pal.InputBg;
            _sourceEditBox.BackColor = _pal.InputBg;
            _sourceEditBox.ForeColor = _pal.TextPrimary;
            UpdateSourcePodBorder();

            _resultCard.ApplyPalette(_pal, false);
            _translationScrollPanel.BackColor = _pal.CardBg;

            UpdatePinVisual();

            if (IsHandleCreated)
            {
                NativeMethods.ApplyModernWindowChrome(Handle, _pal.IsDark, NativeMethods.DWMWCP_ROUND);
            }
            Invalidate();
        }

        private void UpdateSourcePodBorder()
        {
            _sourceInputPod.BorderColor = _isEditorFocused ? _pal.FocusBorder : _pal.SubBorder;
            _sourceInputPod.BorderWidth = _isEditorFocused ? 1.3f : 1f;
            _sourceInputPod.Invalidate();
        }

        private void OnCardPaint(object sender, PaintEventArgs e)
        {
            AppleDraw.PaintCanvasGradient(e.Graphics, ClientRectangle, _pal, 14f, true);
        }

        private void OnHeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _draggingCard = true;
            _dragStartMouse = Cursor.Position;
            _dragStartLocation = Location;
        }

        private void OnHeaderMouseMove(object sender, MouseEventArgs e)
        {
            if (!_draggingCard) return;
            Point cur = Cursor.Position;
            Location = new Point(
                _dragStartLocation.X + (cur.X - _dragStartMouse.X),
                _dragStartLocation.Y + (cur.Y - _dragStartMouse.Y)
            );
        }

        private void OnHeaderMouseUp(object sender, MouseEventArgs e)
        {
            _draggingCard = false;
        }

        private void UpdatePinVisual()
        {
            _pinBtn.Text = _isPinned ? UiStrings.T("tip.pinned") : UiStrings.T("tip.pin");
            _pinBtn.IsActive = _isPinned;
        }

        private void SyncButtonTexts()
        {
            _editBtn.Text = UiStrings.T("tip.edit");
            _copyBtn.Text = UiStrings.T("tip.copy");
            _resetEditBtn.Text = UiStrings.T("tip.reset");
            _retranslateBtn.Text = UiStrings.T("tip.translate");
            _editHintLabel.Text = UiStrings.T("tip.edit_hint");
            UpdatePinVisual();
        }

        private static string NormalizeForEditBox(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        }

        private void SetSourceEditorTextSilent(string rawText)
        {
            _initialOcrText = rawText ?? "";
            _suppressEditEvents = true;
            _sourceEditBox.Text = NormalizeForEditBox(_initialOcrText);
            _suppressEditEvents = false;
            _resetEditBtn.Visible = false;
        }

        public void EnterEditMode()
        {
            _isEditVisible = true;
            _isSentenceMode = true;
            _isPinned = true;
            _editBtn.Visible = false;
            _editCard.Visible = true;
            UpdatePinVisual();

            _currentMaxWidth = Math.Max(_currentMaxWidth, 450);
            LayoutAndPosition(_lastAnchorRect, _currentMaxWidth, true);

            try
            {
                NativeMethods.SetForegroundWindow(Handle);
                Activate();
                _sourceEditBox.Focus();
                _sourceEditBox.SelectionStart = _sourceEditBox.TextLength;
                _sourceEditBox.SelectionLength = 0;
            }
            catch { }
        }

        private void OnSourceEditTextChanged(object sender, EventArgs e)
        {
            if (_suppressEditEvents) return;

            _isPinned = true;
            UpdatePinVisual();

            string currentNorm = CurrentSourceText;
            string initialNorm = (_initialOcrText ?? "").Replace("\r\n", "\n");
            _resetEditBtn.Visible = !string.Equals(currentNorm, initialNorm, StringComparison.Ordinal);

            _footerLabel.Text = UiStrings.T("tip.waiting_edit");
            LayoutAndPosition(_lastAnchorRect, _currentMaxWidth, true);

            _liveDebounceTimer.Stop();
            _liveDebounceTimer.Start();
        }

        private void OnSourceEditKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.A)
            {
                _sourceEditBox.SelectAll();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                if (e.Shift)
                {
                    int selStart = _sourceEditBox.SelectionStart;
                    string text = _sourceEditBox.Text;
                    _sourceEditBox.Text = text.Substring(0, selStart) + Environment.NewLine + text.Substring(selStart + _sourceEditBox.SelectionLength);
                    _sourceEditBox.SelectionStart = selStart + Environment.NewLine.Length;
                    e.SuppressKeyPress = true;
                    return;
                }

                e.SuppressKeyPress = true;
                TriggerImmediateLiveTranslate();
            }
        }

        private void OnLiveDebounceTick(object sender, EventArgs e)
        {
            _liveDebounceTimer.Stop();
            FireSourceTextEdited();
        }

        private void TriggerImmediateLiveTranslate()
        {
            _liveDebounceTimer.Stop();
            FireSourceTextEdited();
        }

        private void FireSourceTextEdited()
        {
            Action<string> handler = SourceTextEdited;
            if (handler != null) handler(CurrentSourceText);
        }

        public void ApplyAppearance(AppConfig cfg)
        {
            if (cfg == null) return;
            Opacity = cfg.CardOpacity;
            SyncButtonTexts();
            ApplePalette targetPal = ApplePalette.ForConfig(cfg);
            if (targetPal.IsDark != _pal.IsDark)
            {
                ApplyTheme(targetPal);
            }
            if (cfg.FontSize != _currentFontSize)
            {
                Font oldFont = _translationLabel.Font;
                _translationLabel.Font = new Font(AppleDraw.UiFontFamily, cfg.FontSize, FontStyle.Regular);
                _currentFontSize = cfg.FontSize;
                if (oldFont != null)
                {
                    try { oldFont.Dispose(); } catch { }
                }
            }
        }

        public void ShowLoading(Rectangle anchorRect, string headerTitle, string loadingText, bool sentenceMode)
        {
            _liveDebounceTimer.Stop();
            _lastAnchorRect = anchorRect;
            _isSentenceMode = sentenceMode;
            _isPinned = sentenceMode;
            _isEditVisible = false;
            _editBtn.Visible = false;
            _editCard.Visible = false;
            UpdatePinVisual();

            SyncButtonTexts();
            _titleLabel.Text = headerTitle;
            _metaLabel.Text = "";
            _translationLabel.Text = loadingText;
            _footerLabel.Text = UiStrings.T("tip.processing");
            _lastCopyText = "";

            _currentMaxWidth = 370;
            LayoutAndPosition(anchorRect, _currentMaxWidth, false);
            ShowTopMostNoActivate();
        }

        public void ShowWordResult(Rectangle wordRect, DictEntry entry, AppConfig cfg)
        {
            ShowWordResult(wordRect, entry, cfg, false);
        }

        public void ShowWordResult(Rectangle wordRect, DictEntry entry, AppConfig cfg, bool pinnedBoxMode)
        {
            if (entry == null) return;
            _liveDebounceTimer.Stop();
            ApplyAppearance(cfg);

            _lastAnchorRect = wordRect;
            _isSentenceMode = pinnedBoxMode;
            _isPinned = pinnedBoxMode;
            _isEditVisible = pinnedBoxMode;
            _editCard.Visible = pinnedBoxMode;
            _editBtn.Visible = !pinnedBoxMode;
            UpdatePinVisual();

            SetSourceEditorTextSilent(entry.Word);

            string pairTag = cfg != null ? UiStrings.GetPairCompact(cfg) : "";
            string wordModeLabel = pinnedBoxMode ? UiStrings.T("tip.box_word") : UiStrings.T("tip.hover_word");
            _titleLabel.Text = pinnedBoxMode
                ? (string.IsNullOrEmpty(pairTag) ? wordModeLabel : wordModeLabel + " · " + pairTag)
                : entry.Word;
            _metaLabel.Text = !string.IsNullOrEmpty(entry.Phonetic) ? entry.Phonetic : "";
            _translationLabel.Text = entry.Meaning;
            _footerLabel.Text = string.Format(
                "{0} · {1}  ·  {2}",
                wordModeLabel,
                string.IsNullOrEmpty(entry.Source) ? "Dict" : entry.Source,
                pinnedBoxMode ? UiStrings.T("tip.enter_hint") : UiStrings.T("tip.click_edit_hint")
            );
            _lastCopyText = string.Format("{0}: {1}", entry.Word, entry.Meaning);

            _currentMaxWidth = pinnedBoxMode ? 460 : 400;
            LayoutAndPosition(wordRect, _currentMaxWidth, false);
            ShowTopMostNoActivate();
        }

        public void ShowSentenceResult(Rectangle selectionRect, TranslationResult result, AppConfig cfg)
        {
            if (result == null) return;
            _liveDebounceTimer.Stop();
            ApplyAppearance(cfg);

            _lastAnchorRect = selectionRect;
            _isSentenceMode = true;
            _isPinned = true;
            _isEditVisible = true;
            _editCard.Visible = true;
            _editBtn.Visible = false;
            UpdatePinVisual();

            string pairTag = cfg != null ? UiStrings.GetPairCompact(cfg) : "";
            string boxTitle = UiStrings.T("tip.box_trans");
            _titleLabel.Text = string.IsNullOrEmpty(pairTag) ? boxTitle : boxTitle + " · " + pairTag;
            _metaLabel.Text = "";

            SetSourceEditorTextSilent(result.OriginalText ?? "");

            if (result.Success)
            {
                _translationLabel.Text = result.TranslatedText;
                _lastCopyText = result.TranslatedText;
                _footerLabel.Text = UiStrings.F("tip.engine_box", result.EngineName);
            }
            else
            {
                _translationLabel.Text = string.IsNullOrEmpty(result.ErrorMessage) ? UiStrings.T("tip.empty_prompt") : result.ErrorMessage;
                _lastCopyText = result.OriginalText ?? "";
                _footerLabel.Text = UiStrings.F("tip.engine_fail", result.EngineName);
            }

            _currentMaxWidth = 510;
            LayoutAndPosition(selectionRect, _currentMaxWidth, false);
            ShowTopMostNoActivate();
        }

        public void ShowLiveTranslatingStatus(string statusText)
        {
            if (!Visible) return;
            _footerLabel.Text = string.IsNullOrEmpty(statusText) ? UiStrings.T("tip.translating") : statusText;
        }

        public void UpdateLiveEmptyPrompt()
        {
            if (!Visible) return;
            _metaLabel.Text = "";
            _translationLabel.Text = UiStrings.T("tip.empty_prompt");
            _footerLabel.Text = UiStrings.T("tip.waiting_input");
            _lastCopyText = "";
            LayoutAndPosition(_lastAnchorRect, _currentMaxWidth, true);
        }

        public void UpdateLiveWordResult(DictEntry entry, AppConfig cfg)
        {
            if (entry == null || !Visible) return;
            ApplyAppearance(cfg);

            string pairTag = cfg != null ? UiStrings.GetPairCompact(cfg) : "";
            string liveWordTitle = UiStrings.T("tip.live_word");
            _titleLabel.Text = string.IsNullOrEmpty(pairTag) ? liveWordTitle : liveWordTitle + " · " + pairTag;
            _metaLabel.Text = !string.IsNullOrEmpty(entry.Phonetic) ? entry.Phonetic : "";
            _translationLabel.Text = entry.Meaning;
            _footerLabel.Text = string.Format(
                "{0} · {1}  ·  {2}",
                liveWordTitle,
                string.IsNullOrEmpty(entry.Source) ? "Dict" : entry.Source,
                UiStrings.T("tip.enter_hint")
            );
            _lastCopyText = string.Format("{0}: {1}", entry.Word, entry.Meaning);

            LayoutAndPosition(_lastAnchorRect, _currentMaxWidth, true);
        }

        public void UpdateLiveSentenceResult(TranslationResult result, AppConfig cfg)
        {
            if (result == null || !Visible) return;
            ApplyAppearance(cfg);

            string pairTag = cfg != null ? UiStrings.GetPairCompact(cfg) : "";
            string liveTransTitle = UiStrings.T("tip.live_trans");
            _titleLabel.Text = string.IsNullOrEmpty(pairTag) ? liveTransTitle : liveTransTitle + " · " + pairTag;
            _metaLabel.Text = "";

            if (result.Success)
            {
                _translationLabel.Text = result.TranslatedText;
                _lastCopyText = result.TranslatedText;
                _footerLabel.Text = UiStrings.F("tip.engine_live", result.EngineName);
            }
            else
            {
                _translationLabel.Text = string.IsNullOrEmpty(result.ErrorMessage) ? UiStrings.T("tip.empty_prompt") : result.ErrorMessage;
                _lastCopyText = CurrentSourceText;
                _footerLabel.Text = UiStrings.F("tip.engine_fail", result.EngineName);
            }

            LayoutAndPosition(_lastAnchorRect, _currentMaxWidth, true);
        }

        private void LayoutAndPosition(Rectangle anchorRect, int maxWidth, bool keepCurrentLocation)
        {
            int pad = 14;
            int contentWidth = maxWidth - pad * 2;
            int innerPad = 12;

            Size titleSize;
            Size metaSize;
            int titleGdiPlusW;
            using (Graphics mg = CreateGraphics())
            {
                titleSize = TextRenderer.MeasureText(mg, _titleLabel.Text, _titleLabel.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
                titleGdiPlusW = (int)Math.Ceiling(mg.MeasureString(_titleLabel.Text, _titleLabel.Font).Width);
                metaSize = string.IsNullOrEmpty(_metaLabel.Text)
                    ? Size.Empty
                    : TextRenderer.MeasureText(mg, _metaLabel.Text, _metaLabel.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
            }
            int titleRenderW = Math.Max(titleSize.Width, Math.Max(titleGdiPlusW, _titleLabel.PreferredWidth));

            int buttonsWidth = _copyBtn.Width + _pinBtn.Width + _closeBtn.Width + 14;
            if (_editBtn.Visible) buttonsWidth += _editBtn.Width + 5;
            int neededHeaderWidth = titleRenderW + metaSize.Width + buttonsWidth + 28;

            Size transMeasure = TextRenderer.MeasureText(
                _translationLabel.Text,
                _translationLabel.Font,
                new Size(contentWidth - innerPad * 2, 360),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl
            );

            Size footerSize = TextRenderer.MeasureText(_footerLabel.Text, _footerLabel.Font);

            int minContentW = _isEditVisible ? 380 : 256;
            int actualContentW = Math.Max(minContentW, Math.Max(neededHeaderWidth, Math.Max(transMeasure.Width + innerPad * 2, footerSize.Width)));
            actualContentW = Math.Min(contentWidth, actualContentW);

            int innerTextW = Math.Max(120, actualContentW - innerPad * 2);
            transMeasure = TextRenderer.MeasureText(
                _translationLabel.Text,
                _translationLabel.Font,
                new Size(innerTextW - 18, 2400),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl
            );

            int formWidth = actualContentW + pad * 2;
            int y = pad;

            _headerPanel.SetBounds(pad, y, actualContentW, 28);
            _titleLabel.Location = new Point(2, 3);

            int rightX = actualContentW - _closeBtn.Width;
            _closeBtn.Location = new Point(rightX, 2);
            rightX -= (_pinBtn.Width + 5);
            _pinBtn.Location = new Point(rightX, 2);
            rightX -= (_copyBtn.Width + 5);
            _copyBtn.Location = new Point(rightX, 2);
            if (_editBtn.Visible)
            {
                rightX -= (_editBtn.Width + 5);
                _editBtn.Location = new Point(rightX, 2);
            }

            _headerPanel.PerformLayout();
            int metaLeft = _titleLabel.Left + Math.Max(_titleLabel.Width, titleRenderW) + 8;
            int metaMaxW = Math.Max(0, rightX - metaLeft - 8);
            bool showMeta = !string.IsNullOrEmpty(_metaLabel.Text) && metaMaxW >= 24;
            _metaLabel.Visible = showMeta;
            if (showMeta)
            {
                _metaLabel.Location = new Point(metaLeft, 5);
                _metaLabel.MaximumSize = new Size(metaMaxW, 20);
            }

            y += 34;

            if (_isEditVisible)
            {
                _retranslateBtn.Location = new Point(actualContentW - _retranslateBtn.Width - 10, 6);
                _resetEditBtn.Location = new Point(_retranslateBtn.Left - _resetEditBtn.Width - 5, 6);

                string sampleText = string.IsNullOrEmpty(_sourceEditBox.Text) ? "A" : _sourceEditBox.Text;
                Size editTextSize = TextRenderer.MeasureText(
                    sampleText + " ",
                    _sourceEditBox.Font,
                    new Size(Math.Max(120, actualContentW - 36), 400),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl
                );
                int podH = Math.Max(34, Math.Min(132, editTextSize.Height + 16));
                _sourceInputPod.SetBounds(10, 30, actualContentW - 20, podH);

                int editCardH = 30 + podH + 17;
                _editCard.SetBounds(pad - 3, y, actualContentW + 6, editCardH);
                _editCard.Visible = true;
                y += editCardH + 6;
            }
            else
            {
                _editCard.Visible = false;
            }

            int fullTextH = transMeasure.Height + 10;
            int viewportH = Math.Min(340, fullTextH);
            bool needsScroll = fullTextH > 340;
            int resultCardH = viewportH + innerPad * 2 + 8;

            _resultCard.SetBounds(pad - 3, y, actualContentW + 6, resultCardH);
            _translationScrollPanel.AutoScrollPosition = new Point(0, 0);
            _translationScrollPanel.SetBounds(innerPad + 3, innerPad + 1, innerTextW, viewportH);
            _translationLabel.SetBounds(0, 0, needsScroll ? (innerTextW - 18) : innerTextW, fullTextH);
            y += resultCardH + 6;

            _footerLabel.Location = new Point(pad + 2, y);
            y += footerSize.Height + pad - 2;

            Size = new Size(formWidth, y);
            AppleDraw.ApplyLegacyRoundedRegionIfNeeded(this, 15);

            if (keepCurrentLocation && Visible)
            {
                Screen curScreen = Screen.FromRectangle(Bounds);
                Rectangle curWork = curScreen.WorkingArea;
                int clampedX = Left;
                int clampedY = Top;
                if (clampedX + Width > curWork.Right - 8) clampedX = Math.Max(curWork.Left + 8, curWork.Right - Width - 8);
                if (clampedY + Height > curWork.Bottom - 8) clampedY = Math.Max(curWork.Top + 8, curWork.Bottom - Height - 8);
                if (clampedX != Left || clampedY != Top)
                {
                    Location = new Point(clampedX, clampedY);
                }
                Invalidate();
                return;
            }

            Rectangle refRect = anchorRect.IsEmpty ? new Rectangle(Cursor.Position.X, Cursor.Position.Y, 1, 1) : anchorRect;
            Screen targetScreen = Screen.FromRectangle(refRect);
            Rectangle work = targetScreen.WorkingArea;

            int targetX = refRect.Left;
            int targetY = refRect.Bottom + 10;

            if (targetY + Height > work.Bottom - 8) targetY = refRect.Top - Height - 10;
            if (targetY < work.Top + 8) targetY = Math.Max(work.Top + 8, work.Bottom - Height - 8);
            if (targetX + Width > work.Right - 8) targetX = work.Right - Width - 8;
            if (targetX < work.Left + 8) targetX = work.Left + 8;

            Location = new Point(targetX, targetY);
            Invalidate();
        }

        private void ShowTopMostNoActivate()
        {
            if (!Visible) Show();
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                Left,
                Top,
                Width,
                Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW
            );
        }

        public bool ContainsScreenPoint(Point screenPt)
        {
            return Visible && Bounds.Contains(screenPt);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_liveDebounceTimer != null) _liveDebounceTimer.Dispose();
                if (_copyResetTimer != null) _copyResetTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
