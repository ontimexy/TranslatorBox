using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameTranslator
{
    public class GlobalInputHook : IDisposable
    {
        private IntPtr _mouseHookId = IntPtr.Zero;
        private IntPtr _keyboardHookId = IntPtr.Zero;
        private readonly NativeMethods.LowLevelHookProc _mouseProc;
        private readonly NativeMethods.LowLevelHookProc _keyboardProc;

        private readonly Func<Point, bool> _isOverOwnInteractiveWindow;
        private readonly Func<AppConfig> _getConfig;

        private HotkeySpec _boxSelectHotkey = HotkeySpec.Parse("F2");
        private HotkeySpec _fullScanHotkey = HotkeySpec.Parse("F9");
        private HotkeySpec _togglePauseHotkey = HotkeySpec.Parse("F8");
        private HotkeySpec _switchLangHotkey = HotkeySpec.Parse("F7");
        private HotkeySpec _toggleHoverHotkey = HotkeySpec.Parse("F6");
        private HotkeySpec _toggleHudHotkey = HotkeySpec.Parse("F10");
        private int _holdKeyVk = NativeMethods.VK_CONTROL;
        private volatile bool _holdMouseIsDown;

        // Lock-free mouse position tracking (eliminates 1000Hz BeginInvoke flooding!)
        private volatile int _latestMouseX;
        private volatile int _latestMouseY;
        private long _lastMouseMoveTicks = DateTime.UtcNow.Ticks;
        private int _mouseMoveSeq;

        // Auto-repeat guard for global hotkeys (holding F6/F10 won't flicker repeatedly!)
        private readonly HashSet<int> _pressedHotkeyVks = new HashSet<int>();

        private bool _isDragging;
        private bool _oneShotSelectArmed;
        private bool _suspendHotkeys;
        private Point _dragStart;
        private Point _dragCurrent;

        public event Action<Rectangle> DragSelectionUpdated;
        public event Action<Rectangle> DragSelectionCompleted;
        public event Action DragSelectionCancelled;
        public event Action ToggleOneShotSelectRequested;
        public event Action TogglePauseRequested;
        public event Action FullScreenScanRequested;
        public event Action SwitchLanguageRequested;
        public event Action ToggleHoverRequested;
        public event Action ToggleHudRequested;

        public bool IsDragging { get { return _isDragging; } }

        public bool IsOneShotSelectArmed
        {
            get { return _oneShotSelectArmed; }
            set { _oneShotSelectArmed = value; }
        }

        public bool SuspendHotkeys
        {
            get { return _suspendHotkeys; }
            set
            {
                _suspendHotkeys = value;
                if (value)
                {
                    _holdMouseIsDown = false;
                    _pressedHotkeyVks.Clear();
                }
            }
        }

        public Point LatestMousePoint
        {
            get { return new Point(_latestMouseX, _latestMouseY); }
        }

        public DateTime LastMouseMoveUtc
        {
            get { return new DateTime(Interlocked.Read(ref _lastMouseMoveTicks), DateTimeKind.Utc); }
        }

        public int MouseMoveSeq
        {
            get { return Volatile.Read(ref _mouseMoveSeq); }
        }

        public GlobalInputHook(Func<AppConfig> getConfig, Func<Point, bool> isOverOwnInteractiveWindow)
        {
            _getConfig = getConfig;
            _isOverOwnInteractiveWindow = isOverOwnInteractiveWindow;
            _mouseProc = MouseHookCallback;
            _keyboardProc = KeyboardHookCallback;
            ReloadHotkeys();
        }

        public void ReloadHotkeys()
        {
            AppConfig cfg = _getConfig != null ? _getConfig() : null;
            if (cfg == null) return;
            _holdKeyVk = HotkeySpec.ResolveHoldKeyVk(cfg.SelectModifier);
            _holdMouseIsDown = false;
            _boxSelectHotkey = HotkeySpec.Parse(cfg.HotkeyBoxSelect);
            _fullScanHotkey = HotkeySpec.Parse(cfg.HotkeyFullScan);
            _togglePauseHotkey = HotkeySpec.Parse(cfg.HotkeyTogglePause);
            _switchLangHotkey = HotkeySpec.Parse(cfg.HotkeySwitchLang);
            _toggleHoverHotkey = HotkeySpec.Parse(cfg.HotkeyToggleHover);
            _toggleHudHotkey = HotkeySpec.Parse(cfg.HotkeyToggleHud);
        }

        public void Install()
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr moduleHandle = NativeMethods.GetModuleHandle(curModule.ModuleName);
                _mouseHookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, moduleHandle, 0);
                _keyboardHookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, moduleHandle, 0);
            }
        }

        private static bool IsCtrlDown()
        {
            return NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL) ||
                   NativeMethods.IsKeyDown(NativeMethods.VK_LCONTROL) ||
                   NativeMethods.IsKeyDown(NativeMethods.VK_RCONTROL);
        }

        private static bool IsAltDown()
        {
            return NativeMethods.IsKeyDown(NativeMethods.VK_MENU) ||
                   NativeMethods.IsKeyDown(NativeMethods.VK_LMENU) ||
                   NativeMethods.IsKeyDown(NativeMethods.VK_RMENU);
        }

        private static bool IsShiftDown()
        {
            return NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT) ||
                   NativeMethods.IsKeyDown(NativeMethods.VK_LSHIFT) ||
                   NativeMethods.IsKeyDown(NativeMethods.VK_RSHIFT);
        }

        private bool IsConfiguredModifierDown()
        {
            AppConfig cfg = _getConfig();
            if (cfg == null || !cfg.ModifierDragEnabled || _holdKeyVk <= 0) return false;

            if (_holdKeyVk == NativeMethods.VK_CONTROL) return IsCtrlDown();
            if (_holdKeyVk == NativeMethods.VK_MENU) return IsAltDown();
            if (_holdKeyVk == NativeMethods.VK_SHIFT) return IsShiftDown();
            if (_holdKeyVk == NativeMethods.VK_LWIN || _holdKeyVk == NativeMethods.VK_RWIN)
            {
                return NativeMethods.IsKeyDown(NativeMethods.VK_LWIN) || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN);
            }
            if (HotkeySpec.IsMouseVk(_holdKeyVk))
            {
                return _holdMouseIsDown || NativeMethods.IsKeyDown(_holdKeyVk);
            }
            return NativeMethods.IsKeyDown(_holdKeyVk);
        }

        private bool DispatchTriggeredHotkey(int vk, bool ctrlDown, bool altDown, bool shiftDown)
        {
            if (_pressedHotkeyVks.Contains(vk)) return false;

            if (_boxSelectHotkey.Matches(vk, ctrlDown, altDown, shiftDown))
            {
                _pressedHotkeyVks.Add(vk);
                Action req = ToggleOneShotSelectRequested;
                if (req != null) req();
                return true;
            }
            if (_togglePauseHotkey.Matches(vk, ctrlDown, altDown, shiftDown))
            {
                _pressedHotkeyVks.Add(vk);
                Action req = TogglePauseRequested;
                if (req != null) req();
                return true;
            }
            if (_fullScanHotkey.Matches(vk, ctrlDown, altDown, shiftDown))
            {
                _pressedHotkeyVks.Add(vk);
                Action req = FullScreenScanRequested;
                if (req != null) req();
                return true;
            }
            if (_switchLangHotkey.Matches(vk, ctrlDown, altDown, shiftDown))
            {
                _pressedHotkeyVks.Add(vk);
                Action req = SwitchLanguageRequested;
                if (req != null) req();
                return true;
            }
            if (_toggleHoverHotkey.Matches(vk, ctrlDown, altDown, shiftDown))
            {
                _pressedHotkeyVks.Add(vk);
                Action req = ToggleHoverRequested;
                if (req != null) req();
                return true;
            }
            if (_toggleHudHotkey.Matches(vk, ctrlDown, altDown, shiftDown))
            {
                _pressedHotkeyVks.Add(vk);
                Action req = ToggleHudRequested;
                if (req != null) req();
                return true;
            }
            return false;
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_suspendHotkeys)
            {
                int msg = wParam.ToInt32();
                NativeMethods.MSLLHOOKSTRUCT hookStruct = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                int px = hookStruct.pt.x;
                int py = hookStruct.pt.y;

                if (msg == NativeMethods.WM_LBUTTONDOWN)
                {
                    Point pt = new Point(px, py);
                    bool overOwnUi = _isOverOwnInteractiveWindow != null && _isOverOwnInteractiveWindow(pt);
                    if (!overOwnUi && (_oneShotSelectArmed || IsConfiguredModifierDown()))
                    {
                        _isDragging = true;
                        _dragStart = pt;
                        _dragCurrent = pt;

                        Action<Rectangle> upd = DragSelectionUpdated;
                        if (upd != null) upd(MakeRect(_dragStart, _dragCurrent));

                        return (IntPtr)1;
                    }
                }
                else if (msg == NativeMethods.WM_MOUSEMOVE)
                {
                    if (_isDragging)
                    {
                        _dragCurrent = new Point(px, py);
                        Action<Rectangle> upd = DragSelectionUpdated;
                        if (upd != null) upd(MakeRect(_dragStart, _dragCurrent));
                    }
                    else
                    {
                        if (Math.Abs(px - _latestMouseX) >= 4 || Math.Abs(py - _latestMouseY) >= 4)
                        {
                            _latestMouseX = px;
                            _latestMouseY = py;
                            Interlocked.Exchange(ref _lastMouseMoveTicks, DateTime.UtcNow.Ticks);
                            Interlocked.Increment(ref _mouseMoveSeq);
                        }
                    }
                }
                else if (msg == NativeMethods.WM_LBUTTONUP)
                {
                    if (_isDragging)
                    {
                        _isDragging = false;
                        _oneShotSelectArmed = false;
                        _dragCurrent = new Point(px, py);
                        Rectangle finalRect = MakeRect(_dragStart, _dragCurrent);

                        if (finalRect.Width >= 8 && finalRect.Height >= 8)
                        {
                            Action<Rectangle> done = DragSelectionCompleted;
                            if (done != null) done(finalRect);
                        }
                        else
                        {
                            Action cancel = DragSelectionCancelled;
                            if (cancel != null) cancel();
                        }
                        return (IntPtr)1;
                    }
                }
                else if (msg == NativeMethods.WM_RBUTTONDOWN)
                {
                    if (_isDragging || _oneShotSelectArmed)
                    {
                        _isDragging = false;
                        _oneShotSelectArmed = false;
                        Action cancel = DragSelectionCancelled;
                        if (cancel != null) cancel();
                        return (IntPtr)1;
                    }
                }
                else if (msg == NativeMethods.WM_MBUTTONDOWN || msg == NativeMethods.WM_XBUTTONDOWN)
                {
                    int mouseVk = 0;
                    if (msg == NativeMethods.WM_MBUTTONDOWN)
                    {
                        mouseVk = NativeMethods.VK_MBUTTON;
                    }
                    else
                    {
                        uint xBtn = (hookStruct.mouseData >> 16) & 0xFFFF;
                        if (xBtn == 1) mouseVk = NativeMethods.VK_XBUTTON1;
                        else if (xBtn == 2) mouseVk = NativeMethods.VK_XBUTTON2;
                    }

                    if (mouseVk != 0)
                    {
                        if (DispatchTriggeredHotkey(mouseVk, IsCtrlDown(), IsAltDown(), IsShiftDown()))
                        {
                            return (IntPtr)1;
                        }
                        AppConfig cfg = _getConfig != null ? _getConfig() : null;
                        if (cfg != null && cfg.ModifierDragEnabled && _holdKeyVk == mouseVk)
                        {
                            _holdMouseIsDown = true;
                            return (IntPtr)1;
                        }
                    }
                }
                else if (msg == NativeMethods.WM_MBUTTONUP || msg == NativeMethods.WM_XBUTTONUP)
                {
                    int mouseVk = 0;
                    if (msg == NativeMethods.WM_MBUTTONUP)
                    {
                        mouseVk = NativeMethods.VK_MBUTTON;
                    }
                    else
                    {
                        uint xBtn = (hookStruct.mouseData >> 16) & 0xFFFF;
                        if (xBtn == 1) mouseVk = NativeMethods.VK_XBUTTON1;
                        else if (xBtn == 2) mouseVk = NativeMethods.VK_XBUTTON2;
                    }

                    if (mouseVk != 0)
                    {
                        _pressedHotkeyVks.Remove(mouseVk);
                        if (_holdKeyVk == mouseVk && _holdMouseIsDown)
                        {
                            _holdMouseIsDown = false;
                            return (IntPtr)1;
                        }
                    }
                }
            }

            return NativeMethods.CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_suspendHotkeys)
            {
                int msg = wParam.ToInt32();
                NativeMethods.KBDLLHOOKSTRUCT kb = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                int vk = (int)kb.vkCode;

                if (msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP)
                {
                    _pressedHotkeyVks.Remove(vk);
                }
                else if (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN)
                {
                    if (vk == NativeMethods.VK_ESCAPE && (_isDragging || _oneShotSelectArmed))
                    {
                        _isDragging = false;
                        _oneShotSelectArmed = false;
                        Action cancel = DragSelectionCancelled;
                        if (cancel != null) cancel();
                        return (IntPtr)1;
                    }

                    DispatchTriggeredHotkey(vk, IsCtrlDown(), IsAltDown(), IsShiftDown());
                }
            }

            return NativeMethods.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
        }

        private static Rectangle MakeRect(Point a, Point b)
        {
            return new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        }

        public void Dispose()
        {
            if (_mouseHookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHookId);
                _mouseHookId = IntPtr.Zero;
            }
            if (_keyboardHookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHookId);
                _keyboardHookId = IntPtr.Zero;
            }
        }
    }
}
