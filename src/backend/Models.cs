using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace GameTranslator
{
    public class AppConfig
    {
        // Supported language codes: "en" (英文), "ja" (日文), "zh" (简体中文)
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }

        public bool HoverEnabled { get; set; }
        public int HoverDelayMs { get; set; }
        public bool AutoDetectSourceLanguage { get; set; }
        public bool AutoDetectEnglish { get; set; }
        public bool ShowVirtualFrame { get; set; }
        public bool ShowWordHighlight { get; set; }
        public int AutoScanIntervalMs { get; set; }

        public string SelectModifier { get; set; }
        public bool ModifierDragEnabled { get; set; }

        public string HotkeyBoxSelect { get; set; }
        public string HotkeyFullScan { get; set; }
        public string HotkeyTogglePause { get; set; }
        public string HotkeySwitchLang { get; set; }
        public string HotkeyToggleHover { get; set; }
        public string HotkeyToggleHud { get; set; }

        // "Free" | "Offline" | "OpenAI" | "Gemini"
        public string TranslationProvider { get; set; }
        public bool AutoFallbackToOffline { get; set; }
        public string ApiEndpoint { get; set; }
        public string ApiKey { get; set; }
        public string ApiModel { get; set; }
        public bool UseAiVisionForBoxSelect { get; set; }
        public string GameContextPrompt { get; set; }
        public string JapaneseContextPrompt { get; set; }

        public int FontSize { get; set; }
        public double CardOpacity { get; set; }
        public bool ShowMiniHud { get; set; }
        public string UiTheme { get; set; }
        // "auto" | "zh" | "en" | "ja"
        public string UiLanguage { get; set; }

        public AppConfig()
        {
            SourceLanguage = "en";
            TargetLanguage = "zh";

            HoverEnabled = true;
            HoverDelayMs = 420;
            AutoDetectSourceLanguage = true;
            AutoDetectEnglish = true;
            ShowVirtualFrame = true;
            ShowWordHighlight = true;
            AutoScanIntervalMs = 3500;

            SelectModifier = "Ctrl";
            ModifierDragEnabled = true;

            HotkeyBoxSelect = "F2";
            HotkeyFullScan = "F9";
            HotkeyTogglePause = "F8";
            HotkeySwitchLang = "F7";
            HotkeyToggleHover = "F6";
            HotkeyToggleHud = "F10";

            TranslationProvider = "Free";
            AutoFallbackToOffline = true;
            ApiEndpoint = "https://api.openai.com/v1/chat/completions";
            ApiKey = "";
            ApiModel = "gpt-4o-mini";
            UseAiVisionForBoxSelect = false;
            GameContextPrompt = "你是一名精通中世纪历史与叙事RPG（如《Pentiment》）的游戏本地化专家。请将游戏台词准确、自然、贴合人物语气地翻译为目标语言，不要输出多余解释。";
            JapaneseContextPrompt = "你是一名精通日语文字冒险、RPG 与视觉小说本地化的翻译专家。请将台词自然、地道、贴合角色口吻地翻译为目标语言，不要输出多余解释。";

            FontSize = 11;
            CardOpacity = 0.94;
            ShowMiniHud = true;
            UiTheme = "dark";
            UiLanguage = "auto";
        }

        public static string NormalizeUiLang(string code)
        {
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase)) return "zh";
            if (string.Equals(code, "en", StringComparison.OrdinalIgnoreCase)) return "en";
            if (string.Equals(code, "ja", StringComparison.OrdinalIgnoreCase)) return "ja";
            return "auto";
        }

        public string GetEffectiveUiLanguage()
        {
            string norm = NormalizeUiLang(UiLanguage);
            if (norm != "auto") return norm;
            try
            {
                string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                if (string.Equals(iso, "zh", StringComparison.OrdinalIgnoreCase)) return "zh";
                if (string.Equals(iso, "ja", StringComparison.OrdinalIgnoreCase)) return "ja";
                return "en";
            }
            catch
            {
                return "en";
            }
        }

        public static string NormalizeLang(string code, string fallback)
        {
            if (string.Equals(code, "ja", StringComparison.OrdinalIgnoreCase)) return "ja";
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase)) return "zh";
            if (string.Equals(code, "en", StringComparison.OrdinalIgnoreCase)) return "en";
            return fallback;
        }

        public static string GetLangShortName(string code)
        {
            if (string.Equals(code, "ja", StringComparison.OrdinalIgnoreCase)) return "日";
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase)) return "中";
            return "英";
        }

        public static string GetLangFullName(string code)
        {
            if (string.Equals(code, "ja", StringComparison.OrdinalIgnoreCase)) return "日文";
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase)) return "简体中文";
            return "英文";
        }

        public string GetPairShortLabel()
        {
            return GetLangShortName(SourceLanguage) + "→" + GetLangShortName(TargetLanguage);
        }

        public string GetPairFullLabel()
        {
            return GetLangFullName(SourceLanguage) + " → " + GetLangFullName(TargetLanguage);
        }

        public bool IsJapaneseMode()
        {
            return string.Equals(SourceLanguage, "ja", StringComparison.OrdinalIgnoreCase);
        }

        public bool IsChineseSourceMode()
        {
            return string.Equals(SourceLanguage, "zh", StringComparison.OrdinalIgnoreCase);
        }

        public void SwapLanguages()
        {
            string oldSrc = NormalizeLang(SourceLanguage, "en");
            string oldTgt = NormalizeLang(TargetLanguage, "zh");
            if (oldSrc == oldTgt)
            {
                SourceLanguage = "en";
                TargetLanguage = "zh";
                return;
            }
            SourceLanguage = oldTgt;
            TargetLanguage = oldSrc;
        }

        public string GetActivePrompt()
        {
            string basePrompt = IsJapaneseMode()
                ? (string.IsNullOrWhiteSpace(JapaneseContextPrompt) ? GameContextPrompt : JapaneseContextPrompt)
                : GameContextPrompt;
            return basePrompt + "（当前方向：" + GetPairFullLabel() + "）";
        }

        public static string GetConfigPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");
        }

        public static AppConfig Load()
        {
            string path = GetConfigPath();
            if (!File.Exists(path))
            {
                AppConfig defaults = new AppConfig();
                defaults.Save();
                return defaults;
            }

            try
            {
                string json = File.ReadAllText(path);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                AppConfig loaded = serializer.Deserialize<AppConfig>(json);
                if (loaded == null) return new AppConfig();

                loaded.SourceLanguage = NormalizeLang(loaded.SourceLanguage, "en");
                loaded.TargetLanguage = NormalizeLang(loaded.TargetLanguage, "zh");
                if (loaded.SourceLanguage == loaded.TargetLanguage)
                {
                    loaded.TargetLanguage = loaded.SourceLanguage == "zh" ? "en" : "zh";
                }

                if (loaded.HoverDelayMs < 150) loaded.HoverDelayMs = 150;
                if (loaded.HoverDelayMs > 2500) loaded.HoverDelayMs = 2500;
                if (loaded.AutoScanIntervalMs < 1500) loaded.AutoScanIntervalMs = 1500;
                if (loaded.FontSize < 9) loaded.FontSize = 9;
                if (loaded.FontSize > 18) loaded.FontSize = 18;
                if (loaded.CardOpacity < 0.6) loaded.CardOpacity = 0.6;
                if (loaded.CardOpacity > 1.0) loaded.CardOpacity = 1.0;
                if (string.IsNullOrWhiteSpace(loaded.SelectModifier)) loaded.SelectModifier = "Ctrl";
                if (string.IsNullOrWhiteSpace(loaded.TranslationProvider)) loaded.TranslationProvider = "Free";
                if (!string.Equals(loaded.UiTheme, "light", StringComparison.OrdinalIgnoreCase)) loaded.UiTheme = "dark";
                else loaded.UiTheme = "light";
                loaded.UiLanguage = NormalizeUiLang(loaded.UiLanguage);

                if (loaded.HotkeyBoxSelect == null) loaded.HotkeyBoxSelect = "F2";
                if (loaded.HotkeyFullScan == null) loaded.HotkeyFullScan = "F9";
                if (loaded.HotkeyTogglePause == null) loaded.HotkeyTogglePause = "F8";
                if (loaded.HotkeySwitchLang == null) loaded.HotkeySwitchLang = "F7";
                if (loaded.HotkeyToggleHover == null) loaded.HotkeyToggleHover = "F6";
                if (loaded.HotkeyToggleHud == null) loaded.HotkeyToggleHud = "F10";

                if (string.IsNullOrWhiteSpace(loaded.JapaneseContextPrompt))
                {
                    loaded.JapaneseContextPrompt = new AppConfig().JapaneseContextPrompt;
                }

                if (!json.Contains("AutoDetectSourceLanguage"))
                {
                    loaded.AutoDetectSourceLanguage = loaded.AutoDetectEnglish;
                }
                if (!json.Contains("AutoFallbackToOffline"))
                {
                    loaded.AutoFallbackToOffline = true;
                }
                loaded.AutoDetectEnglish = loaded.AutoDetectSourceLanguage;

                return loaded;
            }
            catch
            {
                return new AppConfig();
            }
        }

        public void Save()
        {
            try
            {
                AutoDetectEnglish = AutoDetectSourceLanguage;
                string path = GetConfigPath();
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                string raw = serializer.Serialize(this);
                File.WriteAllText(path, JsonPrettyPrinter.Format(raw));
            }
            catch { }
        }
    }

    public class HotkeySpec
    {
        public bool Ctrl { get; set; }
        public bool Alt { get; set; }
        public bool Shift { get; set; }
        public int VkCode { get; set; }

        public bool IsEmpty
        {
            get { return VkCode <= 0; }
        }

        public static HotkeySpec Parse(string text)
        {
            HotkeySpec spec = new HotkeySpec();
            if (string.IsNullOrWhiteSpace(text)) return spec;

            string trimmed = text.Trim();
            if (string.Equals(trimmed, "None", StringComparison.OrdinalIgnoreCase) ||
                trimmed == "无" || trimmed == "未设置")
            {
                return spec;
            }

            string[] parts = trimmed.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (string.Equals(p, "Ctrl", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p, "Control", StringComparison.OrdinalIgnoreCase))
                {
                    spec.Ctrl = true;
                }
                else if (string.Equals(p, "Alt", StringComparison.OrdinalIgnoreCase))
                {
                    spec.Alt = true;
                }
                else if (string.Equals(p, "Shift", StringComparison.OrdinalIgnoreCase))
                {
                    spec.Shift = true;
                }
                else
                {
                    Keys parsedKey;
                    if (TryParseKeyToken(p, out parsedKey))
                    {
                        spec.VkCode = (int)(parsedKey & Keys.KeyCode);
                    }
                }
            }

            return spec;
        }

        private static bool TryParseKeyToken(string token, out Keys key)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                key = Keys.None;
                return false;
            }
            string t = token.Trim();
            if (string.Equals(t, "MouseX1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "XButton1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "Mouse4", StringComparison.OrdinalIgnoreCase) ||
                t == "鼠标侧键1" || t == "侧键1")
            {
                key = Keys.XButton1;
                return true;
            }
            if (string.Equals(t, "MouseX2", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "XButton2", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "Mouse5", StringComparison.OrdinalIgnoreCase) ||
                t == "鼠标侧键2" || t == "侧键2")
            {
                key = Keys.XButton2;
                return true;
            }
            if (string.Equals(t, "MouseMiddle", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "MButton", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "Mouse3", StringComparison.OrdinalIgnoreCase) ||
                t == "鼠标中键" || t == "中键")
            {
                key = Keys.MButton;
                return true;
            }
            if (string.Equals(t, "CapsLock", StringComparison.OrdinalIgnoreCase))
            {
                key = Keys.Capital;
                return true;
            }
            if (t.Length == 1 && t[0] >= '0' && t[0] <= '9')
            {
                t = "D" + t;
            }
            if (Enum.TryParse<Keys>(t, true, out key))
            {
                return true;
            }
            key = Keys.None;
            return false;
        }

        public static bool IsMouseVk(int vk)
        {
            return vk == NativeMethods.VK_MBUTTON ||
                   vk == NativeMethods.VK_XBUTTON1 ||
                   vk == NativeMethods.VK_XBUTTON2;
        }

        public static int ResolveHoldKeyVk(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return NativeMethods.VK_CONTROL;
            string t = text.Trim();
            if (string.Equals(t, "None", StringComparison.OrdinalIgnoreCase) || t == "无" || t == "未设置")
            {
                return 0;
            }
            if (string.Equals(t, "Ctrl", StringComparison.OrdinalIgnoreCase) || string.Equals(t, "Control", StringComparison.OrdinalIgnoreCase))
            {
                return NativeMethods.VK_CONTROL;
            }
            if (string.Equals(t, "Alt", StringComparison.OrdinalIgnoreCase) || string.Equals(t, "Menu", StringComparison.OrdinalIgnoreCase))
            {
                return NativeMethods.VK_MENU;
            }
            if (string.Equals(t, "Shift", StringComparison.OrdinalIgnoreCase))
            {
                return NativeMethods.VK_SHIFT;
            }
            if (string.Equals(t, "Win", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "LWin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "RWin", StringComparison.OrdinalIgnoreCase))
            {
                return NativeMethods.VK_LWIN;
            }
            Keys k;
            if (TryParseKeyToken(t, out k) && k != Keys.None)
            {
                return (int)(k & Keys.KeyCode);
            }
            return NativeMethods.VK_CONTROL;
        }

        public static string FormatHoldKey(Keys keyCode)
        {
            Keys k = keyCode & Keys.KeyCode;
            if (k == Keys.None) return "";
            if (k == Keys.ControlKey || k == Keys.LControlKey || k == Keys.RControlKey) return "Ctrl";
            if (k == Keys.Menu || k == Keys.LMenu || k == Keys.RMenu) return "Alt";
            if (k == Keys.ShiftKey || k == Keys.LShiftKey || k == Keys.RShiftKey) return "Shift";
            if (k == Keys.LWin || k == Keys.RWin) return "Win";
            if (k == Keys.Capital) return "CapsLock";
            if (k == Keys.XButton1) return "MouseX1";
            if (k == Keys.XButton2) return "MouseX2";
            if (k == Keys.MButton) return "MouseMiddle";
            string name = k.ToString();
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
            {
                name = name.Substring(1);
            }
            return name;
        }

        public static string FormatMouseButton(MouseButtons btn, bool ctrl, bool alt, bool shift, bool includeModifiers)
        {
            string token = "";
            if (btn == MouseButtons.XButton1) token = "MouseX1";
            else if (btn == MouseButtons.XButton2) token = "MouseX2";
            else if (btn == MouseButtons.Middle) token = "MouseMiddle";
            if (string.IsNullOrEmpty(token)) return "";

            if (!includeModifiers) return token;
            StringBuilder sb = new StringBuilder();
            if (ctrl) sb.Append("Ctrl+");
            if (alt) sb.Append("Alt+");
            if (shift) sb.Append("Shift+");
            sb.Append(token);
            return sb.ToString();
        }

        public bool Matches(int pressedVk, bool ctrlDown, bool altDown, bool shiftDown)
        {
            if (IsEmpty) return false;
            if (pressedVk != VkCode) return false;
            return (Ctrl == ctrlDown) && (Alt == altDown) && (Shift == shiftDown);
        }

        public static string Format(Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;
            if (keyCode == Keys.None ||
                keyCode == Keys.ControlKey || keyCode == Keys.LControlKey || keyCode == Keys.RControlKey ||
                keyCode == Keys.Menu || keyCode == Keys.LMenu || keyCode == Keys.RMenu ||
                keyCode == Keys.ShiftKey || keyCode == Keys.LShiftKey || keyCode == Keys.RShiftKey)
            {
                return "";
            }

            StringBuilder sb = new StringBuilder();
            if ((keyData & Keys.Control) == Keys.Control) sb.Append("Ctrl+");
            if ((keyData & Keys.Alt) == Keys.Alt) sb.Append("Alt+");
            if ((keyData & Keys.Shift) == Keys.Shift) sb.Append("Shift+");

            string keyName = keyCode == Keys.Capital ? "CapsLock" : keyCode.ToString();
            if (keyName.Length == 2 && keyName[0] == 'D' && char.IsDigit(keyName[1]))
            {
                keyName = keyName.Substring(1);
            }
            sb.Append(keyName);
            return sb.ToString();
        }

        public static string DisplayLabel(string text)
        {
            return DisplayLabel(text, UiStrings.CurrentLang);
        }

        public static string DisplayLabel(string text, string uiLang)
        {
            bool isEn = string.Equals(uiLang, "en", StringComparison.OrdinalIgnoreCase);
            bool isJa = string.Equals(uiLang, "ja", StringComparison.OrdinalIgnoreCase);
            string unset = isEn ? "Not Set" : (isJa ? "未設定" : "未设置");
            if (string.IsNullOrWhiteSpace(text)) return unset;
            string t = text.Trim();
            if (string.Equals(t, "None", StringComparison.OrdinalIgnoreCase) || t == "无" || t == "未设置" || t == "未設定" || t == "Not Set") return unset;
            if (string.Equals(t, "MouseX1", StringComparison.OrdinalIgnoreCase)) return isEn ? "Mouse Side 1" : (isJa ? "サイド1" : "鼠标侧键1");
            if (string.Equals(t, "MouseX2", StringComparison.OrdinalIgnoreCase)) return isEn ? "Mouse Side 2" : (isJa ? "サイド2" : "鼠标侧键2");
            if (string.Equals(t, "MouseMiddle", StringComparison.OrdinalIgnoreCase)) return isEn ? "Middle Click" : (isJa ? "中クリック" : "鼠标中键");
            string x1 = isEn ? "Side1" : (isJa ? "サイド1" : "侧键1");
            string x2 = isEn ? "Side2" : (isJa ? "サイド2" : "侧键2");
            string mid = isEn ? "Mid" : (isJa ? "中" : "中键");
            string nice = t
                .Replace("MouseX1", x1)
                .Replace("MouseX2", x2)
                .Replace("MouseMiddle", mid)
                .Replace("Oemtilde", "~");
            return nice;
        }

        public static string ShortLabel(string text)
        {
            return ShortLabel(text, UiStrings.CurrentLang);
        }

        public static string ShortLabel(string text, string uiLang)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string t = text.Trim();
            if (string.Equals(t, "None", StringComparison.OrdinalIgnoreCase) || t == "无" || t == "未设置" || t == "未設定" || t == "Not Set") return "";
            bool isEn = string.Equals(uiLang, "en", StringComparison.OrdinalIgnoreCase);
            bool isJa = string.Equals(uiLang, "ja", StringComparison.OrdinalIgnoreCase);
            string x1 = isEn ? "X1" : (isJa ? "側1" : "侧键1");
            string x2 = isEn ? "X2" : (isJa ? "側2" : "侧键2");
            string mid = isEn ? "Mid" : (isJa ? "中" : "中键");
            if (string.Equals(t, "MouseX1", StringComparison.OrdinalIgnoreCase)) return x1;
            if (string.Equals(t, "MouseX2", StringComparison.OrdinalIgnoreCase)) return x2;
            if (string.Equals(t, "MouseMiddle", StringComparison.OrdinalIgnoreCase)) return mid;
            if (string.Equals(t, "Ctrl", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "Alt", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "Shift", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "Win", StringComparison.OrdinalIgnoreCase))
            {
                return t;
            }
            return t
                .Replace("MouseX1", x1)
                .Replace("MouseX2", x2)
                .Replace("MouseMiddle", mid)
                .Replace("CapsLock", "Caps")
                .Replace("Oemtilde", "~");
        }
    }

    public class OcrWordBox
    {
        public string Text { get; set; }
        public Rectangle Bounds { get; set; }
        public string LineText { get; set; }
        public int LineIndex { get; set; }
        public int WordIndexInLine { get; set; }
    }

    public class OcrScanResult
    {
        public string LanguageCode { get; set; }
        public List<OcrWordBox> Words { get; set; }
        public List<string> Lines { get; set; }
        public string FullText { get; set; }
        public string WinningPassName { get; set; }
        public int TargetWordCount { get; set; }
        public int EnglishWordCount { get; set; }
        public int JapaneseKanaCount { get; set; }
        public int ChineseCharCount { get; set; }
        public int TotalCharCount { get; set; }
        public double EnglishRatio { get; set; }
        public bool IsEnglishLikely { get; set; }
        public bool IsJapaneseLikely { get; set; }
        public bool IsChineseLikely { get; set; }
        public bool IsSourceLanguageLikely { get; set; }
        public DateTime ScannedAt { get; set; }

        public OcrScanResult()
        {
            LanguageCode = "en";
            Words = new List<OcrWordBox>();
            Lines = new List<string>();
            FullText = "";
            WinningPassName = "raw";
            ScannedAt = DateTime.UtcNow;
        }
    }

    public class DictEntry
    {
        public string Word { get; set; }
        public string Phonetic { get; set; }
        public string Meaning { get; set; }
        public string Source { get; set; }
        public string LanguageCode { get; set; }
    }

    public class TranslationResult
    {
        public string OriginalText { get; set; }
        public string TranslatedText { get; set; }
        public string EngineName { get; set; }
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }
        public bool Success { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class JsonPrettyPrinter
    {
        public static string Format(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            StringBuilder sb = new StringBuilder();
            bool inQuotes = false;
            int indent = 0;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                    continue;
                }

                if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.Append(Environment.NewLine);
                        indent++;
                        sb.Append(' ', indent * 2);
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        sb.Append(Environment.NewLine);
                        indent = Math.Max(0, indent - 1);
                        sb.Append(' ', indent * 2);
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.Append(Environment.NewLine);
                        sb.Append(' ', indent * 2);
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else if (!char.IsWhiteSpace(ch))
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }

            return sb.ToString();
        }
    }
}
