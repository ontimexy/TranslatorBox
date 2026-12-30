using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GameTranslator
{
    public static class Program
    {
        private static void ConfigureSafeTlsProtocols()
        {
            // Progressive TLS configuration: prevents NotSupportedException on Windows 7 / older Windows 10
            // where TLS 1.3 (12288) is not supported by SChannel!
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)(12288 | 3072 | 768 | 192);
                return;
            }
            catch { }
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 768 | 192);
                return;
            }
            catch { }
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                return;
            }
            catch { }
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls;
            }
            catch { }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            ConfigureSafeTlsProtocols();

            NativeMethods.EnablePerMonitorDpiAwareness();

            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                return RunSelfTest().GetAwaiter().GetResult();
            }

            bool createdNew;
            using (Mutex singleInstance = new Mutex(true, "GameTranslator_UniversalOverlay_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // Broadcast Win32 wake message so the background instance immediately pops out its main floating HUD!
                    uint wakeMsg = NativeMethods.RegisterWindowMessage("TranslatorBox_ShowMainHud_Msg");
                    if (wakeMsg != 0)
                    {
                        NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, wakeMsg, IntPtr.Zero, IntPtr.Zero);
                    }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (TranslatorAppContext ctx = new TranslatorAppContext())
                {
                    Application.Run(ctx);
                }
            }

            return 0;
        }

        private static async Task<int> RunSelfTest()
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            Console.WriteLine("=== 翻译框 Self-Test (Multi-Pass OCR + CN/EN/JA Swap + Offline Dict & NMT) ===");
            Console.WriteLine("[OK] OS Detected: " + NativeMethods.GetOsSummary() + ", UI Font: " + AppleDraw.UiFontFamily);

            // 1. Config, Language Swap & HotkeySpec tests
            AppConfig cfg = AppConfig.Load();
            string beforePair = cfg.GetPairShortLabel();
            cfg.SwapLanguages();
            string swappedPair = cfg.GetPairShortLabel();
            cfg.SwapLanguages();
            Console.WriteLine("[OK] Bidirectional swap verified: " + beforePair + " <-> " + swappedPair);

            HotkeySpec hk1 = HotkeySpec.Parse("Ctrl+Shift+S");
            HotkeySpec hkMouse = HotkeySpec.Parse("MouseX1");
            HotkeySpec hkComboMouse = HotkeySpec.Parse("Ctrl+MouseX2");
            if (!hk1.Matches((int)Keys.S, true, false, true) ||
                !HotkeySpec.Parse("None").IsEmpty ||
                !hkMouse.Matches(NativeMethods.VK_XBUTTON1, false, false, false) ||
                !hkComboMouse.Matches(NativeMethods.VK_XBUTTON2, true, false, false) ||
                HotkeySpec.ResolveHoldKeyVk("Ctrl") != NativeMethods.VK_CONTROL ||
                HotkeySpec.ResolveHoldKeyVk("MouseX1") != NativeMethods.VK_XBUTTON1 ||
                HotkeySpec.ResolveHoldKeyVk("MouseX2") != NativeMethods.VK_XBUTTON2 ||
                HotkeySpec.ResolveHoldKeyVk("MouseMiddle") != NativeMethods.VK_MBUTTON ||
                HotkeySpec.ResolveHoldKeyVk("Q") != (int)Keys.Q ||
                HotkeySpec.DisplayLabel("MouseX1") != "鼠标侧键1")
            {
                Console.WriteLine("[FAIL] HotkeySpec / mouse side-button check failed.");
                return 1;
            }
            Console.WriteLine("[OK] HotkeySpec parser & mouse side-button matcher verified.");

            if (UiStrings.T("nav.general", "en") != "General" ||
                UiStrings.T("nav.general", "ja") != "一般・言語" ||
                HotkeySpec.DisplayLabel("MouseX1", "en") != "Mouse Side 1")
            {
                Console.WriteLine("[FAIL] Trilingual UI localization check failed.");
                return 1;
            }
            Console.WriteLine("[OK] Trilingual UI i18n (zh / en / ja) verified.");

            // 2. Dictionaries + Japanese Deinflector tests
            DictionaryService dict = new DictionaryService(false);
            Console.WriteLine("[OK] Dictionaries loaded. EN=" + dict.CoreEntryCount + ", JA=" + dict.JapaneseCoreEntryCount + ", Cached=" + dict.CachedEntryCount);
            if (dict.CoreEntryCount < 50000 || dict.LookupLocal("ubiquitous", "en") == null || dict.LookupLocal("修道院", "ja") == null)
            {
                Console.WriteLine("[FAIL] Dictionary regression.");
                return 2;
            }

            string[] jaInflected = new string[] { "調べていました", "見つけた", "信じられない", "怖かった", "許さない", "守りたい" };
            for (int i = 0; i < jaInflected.Length; i++)
            {
                DictEntry de = dict.LookupLocal(jaInflected[i], "ja");
                if (de == null)
                {
                    Console.WriteLine("[FAIL] Japanese deinflection failed for: " + jaInflected[i]);
                    return 2;
                }
                Console.WriteLine("  [JA-DEINFLECT] " + jaInflected[i] + " => " + de.Meaning);
            }

            // Test Japanese hover expansion on conjugated verb inside sentence
            OcrScanResult mockJaVerbScan = new OcrScanResult();
            mockJaVerbScan.LanguageCode = "ja";
            string[] verbChars = new string[] { "秘", "密", "を", "調", "べ", "て", "い", "ま", "し", "た" };
            for (int i = 0; i < verbChars.Length; i++)
            {
                OcrWordBox b = new OcrWordBox();
                b.Text = verbChars[i];
                b.Bounds = new Rectangle(100 + i * 24, 200, 22, 24);
                b.LineIndex = 0;
                b.WordIndexInLine = i;
                b.LineText = "秘密を調べていました";
                mockJaVerbScan.Words.Add(b);
            }
            OcrWordBox expandedVerb = OcrService.ExpandCjkHoverTerm(mockJaVerbScan, mockJaVerbScan.Words[4], dict, "ja");
            if (expandedVerb == null || expandedVerb.Text != "調べていました")
            {
                Console.WriteLine("[FAIL] Conjugated Japanese hover expansion failed. Got: " + (expandedVerb != null ? expandedVerb.Text : "null"));
                return 2;
            }
            Console.WriteLine("[OK] Conjugated JA hover expansion verified: 'べ' -> '" + expandedVerb.Text + "'");

            string cleanedJa = TranslationService.CleanJapaneseDialogueForTranslation("修道院の奥に、\nまだ誰も知らない\n真実が隠されている。");
            if (cleanedJa != "修道院の奥に、まだ誰も知らない真実が隠されている。")
            {
                Console.WriteLine("[FAIL] JA dialogue line-join cleaning failed: " + cleanedJa);
                return 2;
            }
            Console.WriteLine("[OK] JA dialogue line-join cleaner verified.");

            // Verify live-edit single-word vs multi-word routing for both JA & EN
            string tJaSingle, tJaPhrase, tEnSingle, tEnPhrase;
            bool okJaSingle = OcrService.IsSingleLookupTerm("調べていました", "ja", dict, out tJaSingle);
            bool okJaPhrase = !OcrService.IsSingleLookupTerm("秘密を調べていました", "ja", dict, out tJaPhrase);
            bool okEnSingle = OcrService.IsSingleLookupTerm("heresy", "en", dict, out tEnSingle);
            bool okEnPhrase = !OcrService.IsSingleLookupTerm("the abbot suspects heresy", "en", dict, out tEnPhrase);
            if (!okJaSingle || !okJaPhrase || !okEnSingle || !okEnPhrase)
            {
                Console.WriteLine("[FAIL] Live-edit word/sentence routing check failed.");
                return 2;
            }
            Console.WriteLine("[OK] Live-edit EN/JA word vs sentence routing verified.");

            // 3. OCR engines (EN + JA + ZH)
            OcrService ocr = new OcrService();
            Console.WriteLine("[OK] WinRT OCR Engines: EN=" + ocr.EnglishLanguageTag + ", JA=" + ocr.JapaneseLanguageTag + ", ZH=" + ocr.ChineseLanguageTag);
            if (!ocr.IsEnglishAvailable || !ocr.IsChineseAvailable)
            {
                Console.WriteLine("[FAIL] Required OCR engine unavailable.");
                return 3;
            }

            // 4. Hard Game-UI Test: Dark-background low-contrast light text (tests Pass 2 Auto-Invert + Contrast Stretch + Pass 3 Otsu!)
            using (Bitmap darkGameImg = new Bitmap(680, 96))
            {
                using (Graphics g = Graphics.FromImage(darkGameImg))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.FromArgb(20, 18, 16)); // Dark RPG dialogue box
                    using (Font f = new Font("Georgia", 18f, FontStyle.Regular))
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(214, 198, 166))) // Warm muted light text
                    {
                        g.DrawString("The abbot suspects heresy inside the scriptorium.", f, br, new PointF(14, 28));
                    }
                }
                Stopwatch sw = Stopwatch.StartNew();
                OcrScanResult darkRes = await ocr.RecognizeBestMultiPassAsync(darkGameImg, new Point(0, 0), "en", dict);
                sw.Stop();
                Console.WriteLine("[OK] Dark-BG Multi-Pass OCR (" + sw.ElapsedMilliseconds + "ms, pass=" + darkRes.WinningPassName + "): " + darkRes.FullText);
                if (!darkRes.FullText.ToLowerInvariant().Contains("heresy") || !darkRes.FullText.ToLowerInvariant().Contains("scriptorium"))
                {
                    Console.WriteLine("[FAIL] Dark-BG Multi-Pass OCR missed key words.");
                    return 4;
                }
            }

            // 5. Tightly boxed single word test
            using (Bitmap tightWordImg = new Bitmap(92, 34))
            {
                using (Graphics g = Graphics.FromImage(tightWordImg))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.FromArgb(24, 22, 20));
                    using (Font f = new Font("Georgia", 15f, FontStyle.Regular))
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(240, 226, 190)))
                    {
                        g.DrawString("heresy", f, br, new PointF(4, 4));
                    }
                }
                Stopwatch swW = Stopwatch.StartNew();
                OcrScanResult wRes = await ocr.RecognizeBestMultiPassAsync(tightWordImg, new Point(0, 0), "en", dict);
                swW.Stop();
                string singleTerm;
                bool isSingle = OcrService.IsSingleLookupTerm(wRes.FullText, "en", out singleTerm);
                Console.WriteLine("[OK] Tight Dark-BG Word Multi-Pass OCR (" + swW.ElapsedMilliseconds + "ms, pass=" + wRes.WinningPassName + "): '" + wRes.FullText + "' -> IsSingle=" + isSingle);
                if (!isSingle || !string.Equals(singleTerm, "heresy", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("[FAIL] Tight single-word dark-BG OCR failed.");
                    return 4;
                }
            }

            // 6. Chinese & Japanese OCR tests
            using (Bitmap zhImg = new Bitmap(420, 80))
            {
                using (Graphics g = Graphics.FromImage(zhImg))
                {
                    g.Clear(Color.FromArgb(24, 24, 28));
                    using (Font f = new Font(AppleDraw.UiFontFamily, 20f))
                    using (SolidBrush br = new SolidBrush(Color.White))
                    {
                        g.DrawString("修道院院长在等你。", f, br, new PointF(16, 20));
                    }
                }
                OcrScanResult zhRes = await ocr.RecognizeBestMultiPassAsync(zhImg, new Point(0, 0), "zh", dict);
                Console.WriteLine("[OK] ZH Dark-BG Multi-Pass OCR (pass=" + zhRes.WinningPassName + "): " + zhRes.FullText);
                if (!zhRes.FullText.Contains("修道院") || !zhRes.FullText.Contains("等你"))
                {
                    Console.WriteLine("[FAIL] ZH OCR test failed (missed expected characters).");
                    return 5;
                }
            }

            if (ocr.IsJapaneseAvailable)
            {
                using (Bitmap jaImg = new Bitmap(460, 80))
                {
                    using (Graphics g = Graphics.FromImage(jaImg))
                    {
                        g.Clear(Color.FromArgb(24, 20, 26));
                        using (Font f = new Font(AppleDraw.UiFontFamily, 20f))
                        using (SolidBrush br = new SolidBrush(Color.White))
                        {
                            g.DrawString("修道院の秘密を調べる。", f, br, new PointF(16, 20));
                        }
                    }
                    OcrScanResult jaRes = await ocr.RecognizeBestMultiPassAsync(jaImg, new Point(0, 0), "ja", dict);
                    Console.WriteLine("[OK] JA Dark-BG Multi-Pass OCR (pass=" + jaRes.WinningPassName + "): " + jaRes.FullText);
                    if (!jaRes.IsJapaneseLikely || !jaRes.FullText.Contains("秘密"))
                    {
                        Console.WriteLine("[FAIL] JA OCR test failed.");
                        return 6;
                    }

                    if (ocr.IsBuiltInRapidOcrReady)
                    {
                        Stopwatch swR = Stopwatch.StartNew();
                        OcrScanResult rapidJa = await ocr.RecognizeWithBuiltInRapidOcrAsync(jaImg, new Point(0, 0), "ja");
                        swR.Stop();
                        Console.WriteLine("[OK] Built-in RapidOCR JA (" + swR.ElapsedMilliseconds + "ms): " + rapidJa.FullText);
                        if (!rapidJa.FullText.Contains("秘密") || !rapidJa.FullText.Contains("修道"))
                        {
                            Console.WriteLine("[FAIL] Built-in RapidOCR JA test failed.");
                            return 7;
                        }

                        // Simulate Windows 7 / 8 (zero WinRT) compatibility path end-to-end!
                        using (OcrService win7Ocr = new OcrService(true))
                        {
                            if (!win7Ocr.IsEnglishAvailable || !win7Ocr.IsJapaneseAvailable || !win7Ocr.IsChineseAvailable)
                            {
                                Console.WriteLine("[FAIL] Win7/Win8 no-WinRT fallback availability check failed.");
                                return 8;
                            }
                            OcrScanResult win7Ja = await win7Ocr.RecognizeBestMultiPassAsync(jaImg, new Point(0, 0), "ja", dict);
                            Console.WriteLine("[OK] Win7/Win8 No-WinRT Compatibility OCR (tag=" + win7Ocr.JapaneseLanguageTag + "): " + win7Ja.FullText);
                            if (!win7Ja.FullText.Contains("秘密"))
                            {
                                Console.WriteLine("[FAIL] Win7/Win8 No-WinRT JA recognition failed.");
                                return 8;
                            }
                        }
                    }
                }
            }

            ocr.Dispose();
            Console.WriteLine("=== ALL SELF-TESTS PASSED ===");
            return 0;
        }
    }

    public class TranslatorAppContext : ApplicationContext
    {
        private static readonly string[,] PresetPairs = new string[,]
        {
            { "en", "zh" },
            { "ja", "zh" },
            { "zh", "en" },
            { "zh", "ja" },
            { "en", "ja" },
            { "ja", "en" }
        };

        private readonly AppConfig _config;
        private readonly OcrService _ocrService;
        private readonly DictionaryService _dictService;
        private readonly TranslationService _translationService;

        private readonly OverlayForm _overlayForm;
        private readonly TooltipForm _tooltipForm;
        private readonly MiniHudForm _miniHudForm;
        private readonly NotifyIcon _trayIcon;
        private readonly GlobalInputHook _inputHook;

        private ToolStripMenuItem _menuToggleHud;
        private ToolStripMenuItem _menuOpenSettings;
        private ToolStripMenuItem _menuExitApp;

        private readonly System.Windows.Forms.Timer _hoverTimer;
        private readonly System.Windows.Forms.Timer _autoScanTimer;

        private SettingsForm _settingsForm;
        private SplashAnimator _splashAnimator;

        private bool _isPaused;
        private bool _isSourceLangActive;
        private int _lastProcessedMouseSeq = -1;
        private bool _hoverTriggeredForCurrentStop;
        private Rectangle _activeHoverWordRect = Rectangle.Empty;

        private OcrScanResult _cachedFullScan;
        private byte[] _lastScreenFingerprint;
        private bool _isScanningFullScreen;
        private int _hoverRequestSeq;
        private int _boxRequestSeq;
        private int _liveEditSeq;

        public TranslatorAppContext()
        {
            _config = AppConfig.Load();
            UiStrings.SyncFromConfig(_config);
            _ocrService = new OcrService();
            _dictService = new DictionaryService();
            _translationService = new TranslationService(_dictService);

            _overlayForm = new OverlayForm();
            _tooltipForm = new TooltipForm();
            _tooltipForm.ApplyAppearance(_config);
            _tooltipForm.SourceTextEdited += HandleLiveEditTranslateAsync;
            _miniHudForm = new MiniHudForm();

            _miniHudForm.LanguagePairSelected += delegate(string s, string t) { SetLanguagePair(s, t); };
            _miniHudForm.LanguageSwapClicked += delegate { SwapLanguagePair(); };
            _miniHudForm.ToggleHoverClicked += delegate { ToggleHoverMode(); };
            _miniHudForm.ScanClicked += delegate { TriggerManualFullScan(); };
            _miniHudForm.BoxSelectClicked += delegate { ToggleOneShotBoxSelect(); };
            _miniHudForm.TogglePauseClicked += delegate { TogglePause(); };
            _miniHudForm.SettingsClicked += delegate { OpenSettings(); };
            _miniHudForm.MinimizeToTrayClicked += delegate { HideMainHudToTray(); };
            _miniHudForm.ExternalShowRequested += delegate { ShowMainHudFromTray(); };

            _trayIcon = BuildCleanTrayIcon();

            _inputHook = new GlobalInputHook(
                delegate { return _config; },
                IsPointOverOwnInteractiveUi
            );
            _inputHook.DragSelectionUpdated += OnDragSelectionUpdated;
            _inputHook.DragSelectionCompleted += OnDragSelectionCompleted;
            _inputHook.DragSelectionCancelled += OnDragSelectionCancelled;
            _inputHook.ToggleOneShotSelectRequested += OnToggleOneShotFromHook;
            _inputHook.TogglePauseRequested += OnTogglePauseFromHook;
            _inputHook.FullScreenScanRequested += OnFullScanFromHook;
            _inputHook.SwitchLanguageRequested += OnSwitchLangFromHook;
            _inputHook.ToggleHoverRequested += OnToggleHoverFromHook;
            _inputHook.ToggleHudRequested += OnToggleHudFromHook;

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            // Play 60fps Apple launch animation: Icon -> dissolve white base & A⇄译 -> L-brackets glide to screen corners -> handoff to HUD!
            _splashAnimator = new SplashAnimator(
                delegate
                {
                    if (!_overlayForm.IsDisposed && !_overlayForm.Visible) _overlayForm.Show();
                    if (!_miniHudForm.IsDisposed && !_miniHudForm.Visible) _miniHudForm.Show();
                    RefreshVisualState();
                },
                delegate
                {
                    _splashAnimator = null;
                }
            );
            _splashAnimator.Start();

            _hoverTriggeredForCurrentStop = true;

            _hoverTimer = new System.Windows.Forms.Timer();
            _hoverTimer.Interval = 50;
            _hoverTimer.Tick += OnHoverTimerTick;
            _hoverTimer.Start();

            _autoScanTimer = new System.Windows.Forms.Timer();
            _autoScanTimer.Interval = _config.AutoScanIntervalMs;
            _autoScanTimer.Tick += OnAutoScanTimerTick;
            _autoScanTimer.Start();

            _inputHook.Install();
            RefreshVisualState();

            if (_ocrService.IsLanguageAvailable(_config.SourceLanguage))
            {
                BeginFullScreenScan(false, true);
            }
        }

        private NotifyIcon BuildCleanTrayIcon()
        {
            NotifyIcon icon = new NotifyIcon();
            icon.Icon = CreateTrayGlyphIcon();
            icon.Text = UiStrings.T("tray.tooltip");
            icon.Visible = true;

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            menu.Font = new Font(AppleDraw.UiFontFamily, 9.0f);
            menu.Renderer = new AppleMenuRenderer(ApplePalette.ForConfig(_config));
            _menuToggleHud = new ToolStripMenuItem(UiStrings.T("tray.toggle_hud"), null, delegate { ToggleMainHud(); });
            _menuOpenSettings = new ToolStripMenuItem(UiStrings.T("tray.settings"), null, delegate { OpenSettings(); });
            _menuExitApp = new ToolStripMenuItem(UiStrings.T("tray.exit"), null, delegate { ExitApplication(); });
            menu.Items.Add(_menuToggleHud);
            menu.Items.Add(_menuOpenSettings);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_menuExitApp);

            icon.ContextMenuStrip = menu;
            icon.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    ShowMainHudFromTray();
                }
            };
            icon.DoubleClick += delegate { ShowMainHudFromTray(); };
            return icon;
        }

        private static Icon CreateTrayGlyphIcon()
        {
            try
            {
                Icon assoc = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (assoc != null) return assoc;
            }
            catch { }

            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.FromArgb(32, 27, 22));
                    using (Pen p = new Pen(Color.FromArgb(224, 184, 72), 2.5f)) g.DrawRectangle(p, 2, 2, 27, 27);
                    using (Font f = new Font(AppleDraw.UiFontFamily, 13f, FontStyle.Bold))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(245, 220, 130))) g.DrawString("译", f, b, new PointF(4, 3));
                }
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            SafeUiInvoke(delegate
            {
                _overlayForm.SyncScreenBounds();
                Rectangle work = Screen.PrimaryScreen.WorkingArea;
                if (!ScreenCapture.GetVirtualScreenBounds().Contains(_miniHudForm.Location))
                {
                    _miniHudForm.Location = new Point(Math.Max(work.Left + 8, work.Right - _miniHudForm.Width - 18), work.Top + 14);
                }
            });
        }

        private bool IsPointOverOwnInteractiveUi(Point screenPt)
        {
            if (_tooltipForm != null && _tooltipForm.ContainsScreenPoint(screenPt)) return true;
            if (_miniHudForm != null && _miniHudForm.ContainsScreenPoint(screenPt)) return true;
            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible && _settingsForm.Bounds.Contains(screenPt)) return true;
            return false;
        }

        private void SafeUiInvoke(Action action)
        {
            if (_overlayForm == null || _overlayForm.IsDisposed) return;
            if (_overlayForm.InvokeRequired)
            {
                try { _overlayForm.BeginInvoke(action); } catch { }
            }
            else
            {
                action();
            }
        }

        private void OnDragSelectionUpdated(Rectangle rect)
        {
            SafeUiInvoke(delegate
            {
                if (_isPaused) return;
                _overlayForm.SyncScreenBounds();
                _overlayForm.SetHoverWordRect(Rectangle.Empty);
                _overlayForm.SetSelectionRect(rect);
            });
        }

        private void OnDragSelectionCancelled()
        {
            SafeUiInvoke(delegate
            {
                _overlayForm.ClearSelectionRect();
                RefreshVisualState();
            });
        }

        private void OnDragSelectionCompleted(Rectangle rect)
        {
            SafeUiInvoke(delegate
            {
                _overlayForm.ClearSelectionRect();
                _overlayForm.SetHoverWordRect(Rectangle.Empty);
                if (_tooltipForm.Visible && _tooltipForm.Bounds.IntersectsWith(rect))
                {
                    _tooltipForm.Hide();
                }
                _overlayForm.Update();
                RefreshVisualState();
                if (_isPaused) return;
                HandleBoxSelectionAsync(rect);
            });
        }

        private void OnToggleOneShotFromHook() { SafeUiInvoke(delegate { ToggleOneShotBoxSelect(); }); }
        private void OnTogglePauseFromHook() { SafeUiInvoke(delegate { TogglePause(); }); }
        private void OnFullScanFromHook() { SafeUiInvoke(delegate { TriggerManualFullScan(); }); }
        private void OnSwitchLangFromHook() { SafeUiInvoke(delegate { CycleLanguagePair(); }); }
        private void OnToggleHoverFromHook() { SafeUiInvoke(delegate { ToggleHoverMode(); }); }
        private void OnToggleHudFromHook() { SafeUiInvoke(delegate { ToggleMainHud(); }); }

        private void HideMainHudToTray()
        {
            _miniHudForm.Hide();
            _config.ShowMiniHud = false;
            _config.Save();
        }

        private void ShowMainHudFromTray()
        {
            if (!_miniHudForm.Visible)
            {
                _miniHudForm.Show();
            }
            NativeMethods.SetWindowPos(
                _miniHudForm.Handle,
                NativeMethods.HWND_TOPMOST,
                _miniHudForm.Left,
                _miniHudForm.Top,
                _miniHudForm.Width,
                _miniHudForm.Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW
            );
            _config.ShowMiniHud = true;
            _config.Save();
            RefreshVisualState();
        }

        private void ToggleMainHud()
        {
            if (_miniHudForm.Visible) HideMainHudToTray();
            else ShowMainHudFromTray();
        }

        private void ToggleHoverMode()
        {
            _config.HoverEnabled = !_config.HoverEnabled;
            _config.Save();

            if (!_config.HoverEnabled)
            {
                _activeHoverWordRect = Rectangle.Empty;
                _overlayForm.SetHoverWordRect(Rectangle.Empty);
                if (_tooltipForm.Visible && !_tooltipForm.IsPinned && !_tooltipForm.IsSentenceMode)
                {
                    _tooltipForm.Hide();
                }
            }

            RefreshVisualState();
        }

        private void CycleLanguagePair()
        {
            int curIdx = -1;
            int total = PresetPairs.GetLength(0);
            for (int i = 0; i < total; i++)
            {
                if (PresetPairs[i, 0] == _config.SourceLanguage && PresetPairs[i, 1] == _config.TargetLanguage)
                {
                    curIdx = i;
                    break;
                }
            }
            int nextIdx = (curIdx + 1) % total;
            SetLanguagePair(PresetPairs[nextIdx, 0], PresetPairs[nextIdx, 1]);
        }

        private void SwapLanguagePair()
        {
            _config.SwapLanguages();
            SetLanguagePair(_config.SourceLanguage, _config.TargetLanguage);
        }

        private void SetLanguagePair(string srcLang, string tgtLang)
        {
            string s = AppConfig.NormalizeLang(srcLang, "en");
            string t = AppConfig.NormalizeLang(tgtLang, "zh");
            if (s == t) t = (s == "zh") ? "en" : "zh";

            _config.SourceLanguage = s;
            _config.TargetLanguage = t;
            _config.Save();

            _cachedFullScan = null;
            _lastScreenFingerprint = null;
            _isSourceLangActive = false;
            _activeHoverWordRect = Rectangle.Empty;
            _overlayForm.SetHoverWordRect(Rectangle.Empty);

            RefreshVisualState();

            if (_tooltipForm.HasEditableSourceText && !string.IsNullOrWhiteSpace(_tooltipForm.CurrentSourceText))
            {
                HandleLiveEditTranslateAsync(_tooltipForm.CurrentSourceText);
            }

            if (_ocrService.IsLanguageAvailable(s))
            {
                BeginFullScreenScan(false, true);
            }
        }

        private void ToggleOneShotBoxSelect()
        {
            if (_isPaused) _isPaused = false;
            _inputHook.IsOneShotSelectArmed = !_inputHook.IsOneShotSelectArmed;
            RefreshVisualState();
        }

        private void TogglePause()
        {
            _isPaused = !_isPaused;
            if (_isPaused)
            {
                _inputHook.IsOneShotSelectArmed = false;
                _overlayForm.ClearSelectionRect();
                _overlayForm.SetHoverWordRect(Rectangle.Empty);
                if (!_tooltipForm.IsPinned) _tooltipForm.Hide();
            }
            RefreshVisualState();
        }

        private void TriggerManualFullScan()
        {
            if (_isPaused) _isPaused = false;
            if (!_ocrService.IsLanguageAvailable(_config.SourceLanguage)) return;
            BeginFullScreenScan(true, true);
        }

        private void OpenSettings()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.BringToFront();
                _settingsForm.Activate();
                return;
            }

            _inputHook.SuspendHotkeys = true;
            _settingsForm = new SettingsForm(_config, _ocrService, _dictService, _translationService);
            _settingsForm.FormClosed += delegate
            {
                _inputHook.SuspendHotkeys = false;
                _inputHook.ReloadHotkeys();
            };
            _settingsForm.OcrRefreshed += delegate { RefreshVisualState(); };
            _settingsForm.SettingsSaved += delegate
            {
                _inputHook.ReloadHotkeys();
                _tooltipForm.ApplyAppearance(_config);
                _autoScanTimer.Interval = _config.AutoScanIntervalMs;
                _cachedFullScan = null;
                _lastScreenFingerprint = null;

                _miniHudForm.Show();

                RefreshVisualState();
                if (_ocrService.IsLanguageAvailable(_config.SourceLanguage))
                {
                    BeginFullScreenScan(false, true);
                }
            };
            _settingsForm.Show();
            _settingsForm.Activate();
        }

        private void RefreshVisualState()
        {
            bool ocrReady = _ocrService.IsLanguageAvailable(_config.SourceLanguage);
            bool effectiveActive = !_config.AutoDetectSourceLanguage || _isSourceLangActive;

            _overlayForm.SetOverlayState(
                _config.ShowVirtualFrame,
                effectiveActive,
                _config.SourceLanguage,
                UiStrings.GetPairCompact(_config),
                _isPaused,
                _inputHook.IsOneShotSelectArmed
            );
            int cachedCount = (_cachedFullScan != null && _cachedFullScan.Words != null) ? _cachedFullScan.Words.Count : 0;
            _miniHudForm.UpdateStatus(_isPaused, effectiveActive, _inputHook.IsOneShotSelectArmed, cachedCount, _config, ocrReady);
            if (_trayIcon != null)
            {
                _trayIcon.Text = UiStrings.T("tray.tooltip");
                if (_trayIcon.ContextMenuStrip != null)
                {
                    _trayIcon.ContextMenuStrip.Renderer = new AppleMenuRenderer(ApplePalette.ForConfig(_config));
                }
            }
            if (_menuToggleHud != null)
            {
                string hudK = HotkeySpec.ShortLabel(_config.HotkeyToggleHud);
                string baseToggle = UiStrings.T("tray.toggle_hud");
                _menuToggleHud.Text = string.IsNullOrEmpty(hudK) ? baseToggle : string.Format("{0} ({1})", baseToggle, hudK);
            }
            if (_menuOpenSettings != null) _menuOpenSettings.Text = UiStrings.T("tray.settings");
            if (_menuExitApp != null) _menuExitApp.Text = UiStrings.T("tray.exit");
        }

        private void OnAutoScanTimerTick(object sender, EventArgs e)
        {
            if (_isPaused || _inputHook.IsDragging) return;
            if (!_ocrService.IsLanguageAvailable(_config.SourceLanguage)) return;
            // Zero idle CPU when user turned off Hover and doesn't need auto virtual frame detection!
            bool needAutoFrame = _config.ShowVirtualFrame && _config.AutoDetectSourceLanguage;
            if (!_config.HoverEnabled && !needAutoFrame) return;
            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible) return;

            BeginFullScreenScan(false, false);
        }

        private async void BeginFullScreenScan(bool flashWords, bool forceScan)
        {
            string targetLang = _config.SourceLanguage;
            if (_isScanningFullScreen || !_ocrService.IsLanguageAvailable(targetLang)) return;
            _isScanningFullScreen = true;

            try
            {
                Rectangle bounds;
                Bitmap fullBmp = ScreenCapture.CaptureFullScreen(out bounds);
                if (fullBmp == null) return;

                try
                {
                    byte[] fp = ScreenCapture.ComputeFingerprint(fullBmp);
                    if (!forceScan && _lastScreenFingerprint != null)
                    {
                        if (ScreenCapture.ComputeFingerprintDiff(_lastScreenFingerprint, fp) < 2.2) return;
                    }
                    _lastScreenFingerprint = fp;

                    OcrScanResult scan = await _ocrService.RecognizeBitmapAsync(fullBmp, bounds.Location, 1, targetLang);
                    if (!string.Equals(targetLang, _config.SourceLanguage, StringComparison.OrdinalIgnoreCase)) return;

                    _cachedFullScan = scan;
                    _isSourceLangActive = scan.IsSourceLanguageLikely;

                    SafeUiInvoke(delegate
                    {
                        RefreshVisualState();
                        if (flashWords && scan.Words != null && scan.Words.Count > 0)
                        {
                            _overlayForm.FlashDetectedWords(scan.Words);
                        }
                    });
                }
                finally
                {
                    fullBmp.Dispose();
                }
            }
            catch { }
            finally
            {
                _isScanningFullScreen = false;
            }
        }

        private void OnHoverTimerTick(object sender, EventArgs e)
        {
            // Consume lock-free latest mouse position from hook (zero 1000Hz BeginInvoke overhead!)
            int curSeq = _inputHook.MouseMoveSeq;
            Point pt = _inputHook.LatestMousePoint;
            if (curSeq != _lastProcessedMouseSeq)
            {
                _lastProcessedMouseSeq = curSeq;
                _hoverTriggeredForCurrentStop = false;

                if (_tooltipForm.Visible && !_tooltipForm.IsPinned && !_tooltipForm.IsSentenceMode)
                {
                    bool overTooltip = _tooltipForm.ContainsScreenPoint(pt);
                    bool nearWord = !_activeHoverWordRect.IsEmpty &&
                                    Rectangle.Inflate(_activeHoverWordRect, 24, 20).Contains(pt);
                    if (!overTooltip && !nearWord)
                    {
                        _tooltipForm.Hide();
                        _activeHoverWordRect = Rectangle.Empty;
                        _overlayForm.SetHoverWordRect(Rectangle.Empty);
                    }
                }
            }

            if (_isPaused || !_config.HoverEnabled) return;
            if (!_ocrService.IsLanguageAvailable(_config.SourceLanguage)) return;
            if (_inputHook.IsDragging || _inputHook.IsOneShotSelectArmed) return;
            if (_hoverTriggeredForCurrentStop) return;
            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible) return;
            if (_tooltipForm.Visible && _tooltipForm.IsPinned) return;

            if (NativeMethods.IsKeyDown(0x01) || NativeMethods.IsKeyDown(0x02)) return;
            if (IsPointOverOwnInteractiveUi(pt)) return;

            double elapsedMs = (DateTime.UtcNow - _inputHook.LastMouseMoveUtc).TotalMilliseconds;
            if (elapsedMs < _config.HoverDelayMs) return;

            _hoverTriggeredForCurrentStop = true;
            HandleHoverLookupAsync(pt);
        }

        private async void HandleHoverLookupAsync(Point cursorPt)
        {
            int seq = Interlocked.Increment(ref _hoverRequestSeq);
            string langCode = AppConfig.NormalizeLang(_config.SourceLanguage, "en");

            try
            {
                OcrWordBox matchedWord = null;
                OcrScanResult localScan = null;

                int cropW = 360;
                int cropH = 92;
                Rectangle localRegion = new Rectangle(cursorPt.X - cropW / 2, cursorPt.Y - cropH / 2, cropW, cropH);
                Rectangle clamped = ScreenCapture.ClampToVirtualScreen(localRegion);

                using (Bitmap rawCrop = ScreenCapture.CaptureRegion(clamped))
                {
                    if (rawCrop != null)
                    {
                        using (Bitmap upscaled = ScreenCapture.PreprocessForOcr(rawCrop, 2, 8))
                        {
                            localScan = await _ocrService.RecognizeBitmapAsync(upscaled, clamped.Location, 2, 8, langCode);
                            matchedWord = OcrService.FindWordAtPoint(localScan, cursorPt, 6);

                            // If dark-background light-text caused Pass 1 to miss, run fast Pass 2 auto-invert + sharpen!
                            if (matchedWord == null)
                            {
                                using (Bitmap enhanced = ScreenCapture.CreateContrastEnhancedForOcr(upscaled))
                                {
                                    OcrScanResult enhScan = await _ocrService.RecognizeBitmapAsync(enhanced, clamped.Location, 2, 8, langCode);
                                    OcrWordBox enhHit = OcrService.FindWordAtPoint(enhScan, cursorPt, 6);
                                    if (enhHit != null)
                                    {
                                        localScan = enhScan;
                                        matchedWord = enhHit;
                                    }
                                }
                            }
                        }
                    }
                }

                OcrScanResult activeScan = localScan;
                if (matchedWord == null && _cachedFullScan != null && string.Equals(_cachedFullScan.LanguageCode, langCode, StringComparison.OrdinalIgnoreCase))
                {
                    matchedWord = OcrService.FindWordAtPoint(_cachedFullScan, cursorPt, 6);
                    activeScan = _cachedFullScan;
                }

                if (seq != _hoverRequestSeq || matchedWord == null) return;

                string lookupTerm;
                if (langCode == "ja" || langCode == "zh")
                {
                    if (langCode == "ja" && activeScan != null && activeScan.JapaneseKanaCount == 0 && !OcrService.ContainsCjkOrKanaChar(matchedWord.Text))
                    {
                        return;
                    }
                    matchedWord = OcrService.ExpandCjkHoverTerm(activeScan, matchedWord, _dictService, langCode);
                    lookupTerm = OcrService.CleanJapaneseWord(matchedWord.Text);
                    if (string.IsNullOrEmpty(lookupTerm)) return;
                }
                else
                {
                    lookupTerm = OcrService.CleanLookupWord(matchedWord.Text);
                    if (!OcrService.IsPureEnglishWord(lookupTerm)) return;
                }

                DictEntry entry = await _translationService.LookupWordAsync(lookupTerm, _config);
                if (seq != _hoverRequestSeq || entry == null) return;

                SafeUiInvoke(delegate
                {
                    if (_isPaused || _inputHook.IsDragging) return;
                    if (_tooltipForm.Visible && _tooltipForm.IsPinned) return;

                    _activeHoverWordRect = matchedWord.Bounds;
                    if (_config.ShowWordHighlight) _overlayForm.SetHoverWordRect(matchedWord.Bounds);
                    _tooltipForm.ShowWordResult(matchedWord.Bounds, entry, _config);
                });
            }
            catch { }
        }

        private async void HandleLiveEditTranslateAsync(string editedText)
        {
            int seq = Interlocked.Increment(ref _liveEditSeq);
            string trimmed = editedText != null ? editedText.Trim() : "";

            if (string.IsNullOrEmpty(trimmed))
            {
                SafeUiInvoke(delegate { _tooltipForm.UpdateLiveEmptyPrompt(); });
                return;
            }

            string langCode = AppConfig.NormalizeLang(_config.SourceLanguage, "en");
            SafeUiInvoke(delegate { _tooltipForm.ShowLiveTranslatingStatus(UiStrings.T("tip.translating")); });

            try
            {
                string singleTerm;
                if (OcrService.IsSingleLookupTerm(trimmed, langCode, _dictService, out singleTerm))
                {
                    DictEntry wordEntry = await _translationService.LookupWordAsync(singleTerm, _config);
                    if (seq != _liveEditSeq) return;
                    if (wordEntry != null)
                    {
                        SafeUiInvoke(delegate { _tooltipForm.UpdateLiveWordResult(wordEntry, _config); });
                        return;
                    }
                }

                TranslationResult transResult = await _translationService.TranslateSentenceAsync(trimmed, _config);
                if (seq != _liveEditSeq) return;
                SafeUiInvoke(delegate { _tooltipForm.UpdateLiveSentenceResult(transResult, _config); });
            }
            catch (Exception ex)
            {
                if (seq != _liveEditSeq) return;
                TranslationResult err = new TranslationResult();
                err.Success = false;
                err.OriginalText = trimmed;
                err.EngineName = "错误";
                err.ErrorMessage = "实时翻译出错：" + ex.Message;
                SafeUiInvoke(delegate { _tooltipForm.UpdateLiveSentenceResult(err, _config); });
            }
        }

        private async void HandleBoxSelectionAsync(Rectangle selectionRect)
        {
            int seq = Interlocked.Increment(ref _boxRequestSeq);
            Interlocked.Increment(ref _liveEditSeq);
            string langCode = AppConfig.NormalizeLang(_config.SourceLanguage, "en");
            string pairLabel = UiStrings.GetPairCompact(_config);

            bool useVision = _config.UseAiVisionForBoxSelect &&
                             !string.IsNullOrWhiteSpace(_config.ApiKey) &&
                             !string.Equals(_config.TranslationProvider, "Free", StringComparison.OrdinalIgnoreCase) &&
                             !string.Equals(_config.TranslationProvider, "Offline", StringComparison.OrdinalIgnoreCase);

            // Capture screen pixels FIRST (~2-4ms) BEFORE showing the loading tooltip so TooltipForm
            // can never overlap or pollute the captured region, with zero need for WDA_EXCLUDEFROMCAPTURE!
            Rectangle clamped = ScreenCapture.ClampToVirtualScreen(selectionRect);
            Bitmap rawBmp = ScreenCapture.CaptureRegion(clamped);

            SafeUiInvoke(delegate
            {
                _activeHoverWordRect = Rectangle.Empty;
                _overlayForm.SetHoverWordRect(Rectangle.Empty);

                _tooltipForm.ShowLoading(
                    selectionRect,
                    UiStrings.T("app.name") + " · " + pairLabel,
                    useVision ? UiStrings.T("tip.loading_vision") : UiStrings.T("tip.loading_ocr"),
                    true
                );
            });

            try
            {
                if (!useVision && !_ocrService.IsLanguageAvailable(langCode))
                {
                    if (rawBmp != null) rawBmp.Dispose();
                    TranslationResult missing = new TranslationResult();
                    missing.Success = false;
                    missing.EngineName = "系统 OCR";
                    missing.ErrorMessage = string.Format("当前电脑未安装 {0} 的 Windows 离线 OCR 语言包，请在 Windows 语言设置中添加或开启 AI 视觉识图。", AppConfig.GetLangFullName(langCode));
                    SafeUiInvoke(delegate { _tooltipForm.ShowSentenceResult(selectionRect, missing, _config); });
                    return;
                }

                if (rawBmp == null) return;
                using (rawBmp)
                {

                    if (useVision)
                    {
                        TranslationResult visionRes = await _translationService.TranslateImageWithAiVisionAsync(rawBmp, _config);
                        if (seq != _boxRequestSeq) return;
                        SafeUiInvoke(delegate { _tooltipForm.ShowSentenceResult(selectionRect, visionRes, _config); });
                        return;
                    }

                    // Multi-pass adaptive OCR (Pass 1 Raw + Pass 2 Dark-BG Auto-Invert & Sharpen + Pass 3 Otsu Binarization)
                    OcrScanResult ocrRes = await _ocrService.RecognizeBestMultiPassAsync(rawBmp, clamped.Location, langCode, _dictService);
                    if (seq != _boxRequestSeq) return;

                    string singleTerm;
                    if (OcrService.IsSingleLookupTerm(ocrRes.FullText, langCode, _dictService, out singleTerm))
                    {
                        DictEntry wordEntry = await _translationService.LookupWordAsync(singleTerm, _config);
                        if (seq != _boxRequestSeq) return;
                        if (wordEntry != null)
                        {
                            SafeUiInvoke(delegate { _tooltipForm.ShowWordResult(selectionRect, wordEntry, _config, true); });
                            return;
                        }
                    }

                    TranslationResult transResult = await _translationService.TranslateSentenceAsync(ocrRes.FullText, _config);
                    if (seq != _boxRequestSeq) return;

                    SafeUiInvoke(delegate { _tooltipForm.ShowSentenceResult(selectionRect, transResult, _config); });
                }
            }
            catch (Exception ex)
            {
                if (seq != _boxRequestSeq) return;
                TranslationResult err = new TranslationResult();
                err.Success = false;
                err.EngineName = "错误";
                err.ErrorMessage = "框选翻译出错：" + ex.Message;
                SafeUiInvoke(delegate { _tooltipForm.ShowSentenceResult(selectionRect, err, _config); });
            }
        }

        private void ExitApplication()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _hoverTimer.Stop();
            _autoScanTimer.Stop();
            _inputHook.Dispose();
            _ocrService.Dispose();
            _dictService.Dispose();
            _translationService.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.Close();
            if (_splashAnimator != null) { _splashAnimator.Dispose(); _splashAnimator = null; }
            _tooltipForm.Close();
            _miniHudForm.Close();
            _overlayForm.Close();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                if (_hoverTimer != null) _hoverTimer.Dispose();
                if (_autoScanTimer != null) _autoScanTimer.Dispose();
                if (_inputHook != null) _inputHook.Dispose();
                if (_ocrService != null) _ocrService.Dispose();
                if (_dictService != null) _dictService.Dispose();
                if (_translationService != null) _translationService.Dispose();
                if (_trayIcon != null) _trayIcon.Dispose();
                if (_splashAnimator != null) { _splashAnimator.Dispose(); _splashAnimator = null; }
                if (_tooltipForm != null) _tooltipForm.Dispose();
                if (_miniHudForm != null) _miniHudForm.Dispose();
                if (_overlayForm != null) _overlayForm.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
