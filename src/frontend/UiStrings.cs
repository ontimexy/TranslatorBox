using System;
using System.Collections.Generic;

namespace GameTranslator
{
    /// <summary>
    /// Lightweight zero-dependency UI localization table (Simplified Chinese / English / Japanese).
    /// Automatically matches Windows OS UI language on first launch, and switches live with one click in Settings.
    /// </summary>
    public static class UiStrings
    {
        private static string _currentLang = "zh";
        private static readonly Dictionary<string, string> _zh = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _en = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _ja = new Dictionary<string, string>(StringComparer.Ordinal);

        public static string CurrentLang
        {
            get { return _currentLang; }
        }

        static UiStrings()
        {
            InitStrings();
        }

        public static void SetLanguage(string langCode)
        {
            if (string.Equals(langCode, "en", StringComparison.OrdinalIgnoreCase)) _currentLang = "en";
            else if (string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase)) _currentLang = "ja";
            else _currentLang = "zh";
        }

        public static void SyncFromConfig(AppConfig cfg)
        {
            if (cfg == null) return;
            SetLanguage(cfg.GetEffectiveUiLanguage());
        }

        public static string T(string key)
        {
            return T(key, _currentLang);
        }

        public static string T(string key, string langCode)
        {
            Dictionary<string, string> table = _zh;
            if (string.Equals(langCode, "en", StringComparison.OrdinalIgnoreCase)) table = _en;
            else if (string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase)) table = _ja;

            string val;
            if (table.TryGetValue(key, out val)) return val;
            if (_zh.TryGetValue(key, out val)) return val;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            string fmt = T(key);
            try { return string.Format(fmt, args); }
            catch { return fmt; }
        }

        public static string GetCompactLangName(string code)
        {
            if (string.Equals(code, "ja", StringComparison.OrdinalIgnoreCase)) return T("lang.short.ja");
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase)) return T("lang.short.zh");
            return T("lang.short.en");
        }

        public static string GetDropdownLangName(string code)
        {
            if (string.Equals(code, "ja", StringComparison.OrdinalIgnoreCase)) return T("lang.full.ja");
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase)) return T("lang.full.zh");
            return T("lang.full.en");
        }

        public static string GetPairCompact(AppConfig cfg)
        {
            if (cfg == null) return "EN→ZH";
            if (_currentLang == "en")
            {
                return cfg.SourceLanguage.ToUpperInvariant() + "→" + cfg.TargetLanguage.ToUpperInvariant();
            }
            return cfg.GetPairShortLabel();
        }

        private static void Add(string key, string zh, string en, string ja)
        {
            _zh[key] = zh;
            _en[key] = en;
            _ja[key] = ja;
        }

        private static void InitStrings()
        {
            // App & Brand
            Add("app.name", "翻译框", "TranslatorBox", "翻訳枠");
            Add("app.settings_title", "翻译框 · 设置", "TranslatorBox · Settings", "翻訳枠 · 設定");
            Add("app.brand_sub", "中 / 英 / 日极简翻译", "EN / JA / ZH Overlay", "日・英・中 リアルタイム翻訳");

            // Languages
            Add("lang.short.en", "英文", "EN", "英語");
            Add("lang.short.ja", "日文", "JA", "日本語");
            Add("lang.short.zh", "中文", "ZH", "中国語");
            Add("lang.full.en", "英文 (English)", "English", "英語 (English)");
            Add("lang.full.ja", "日文 (日本語)", "Japanese (日本語)", "日本語");
            Add("lang.full.zh", "简体中文 (Chinese)", "Chinese (简体中文)", "中国語 (簡体字)");

            // Sidebar
            Add("nav.general", "常规与语言", "General", "一般・言語");
            Add("nav.hotkeys", "快捷键", "Hotkeys", "ショートカット");
            Add("nav.engines", "翻译与引擎", "Engines", "翻訳エンジン");
            Add("sidebar.ui_lang", "界面语言", "UI Language", "表示言語");
            Add("sidebar.theme", "外观风格", "Appearance", "外観テーマ");
            Add("theme.dark", "黑", "Dark", "黒");
            Add("theme.light", "白", "Light", "白");

            // Footer actions
            Add("btn.test", "测试翻译", "Test", "テスト");
            Add("btn.cancel", "取消", "Cancel", "キャンセル");
            Add("btn.save", "保存并生效", "Save & Apply", "保存して適用");
            Add("btn.refresh", "刷新", "Refresh", "更新");
            Add("btn.reset_default", "恢复默认", "Defaults", "初期値");
            Add("btn.swap", "⇄ 互换", "⇄ Swap", "⇄ 入替");

            // General page
            Add("gen.card_lang", "翻译方向与识图引擎", "Translation Direction & OCR", "翻訳方向とOCRエンジン");
            Add("gen.card_toggles", "悬停与显示开关", "Hover & Overlay Options", "ホバーと表示設定");
            Add("gen.card_sliders", "悬停手感与卡片视觉", "Hover Feel & Card Style", "ホバー反応とカード表示");

            Add("gen.sw_hover_t", "悬停自动查词", "Hover Word Lookup", "ホバー単語辞書");
            Add("gen.sw_hover_s", "关闭后不触发悬停弹窗，仅保留框选翻译", "Turn off hover popups to use box-select only", "オフにするとホバー辞書を止め、範囲選択のみ使用");
            Add("gen.sw_autodetect_t", "自动识别源语言环境", "Auto-Detect Source Language", "原文言語の自動検出");
            Add("gen.sw_autodetect_s", "仅在屏幕出现对应外语时显示虚拟框", "Only activate frame when target language appears", "対象言語が画面にある時のみ枠を有効化");
            Add("gen.sw_vframe_t", "显示屏幕四角极简取景框", "Show Screen Corner Frame", "画面四隅のコーナー枠を表示");
            Add("gen.sw_vframe_s", "轻提示当前翻译框处于待命状态", "Subtle corner markers showing translator is ready", "翻訳待機中を知らせる控えめな角マーク");
            Add("gen.sw_highlight_t", "悬停单词时显示细框高亮", "Highlight Hovered Word", "ホバー中の単語を枠強調");
            Add("gen.sw_highlight_s", "标注当前鼠标命中的词条边界", "Draw a subtle box around the word under cursor", "カーソル下の認識単語を細い枠で表示");
            Add("gen.sw_hud_t", "启动时显示顶部悬浮控制条", "Show Top Floating Bar", "起動時に上部バーを表示");
            Add("gen.sw_hud_s", "关闭主界面后仍保留在系统托盘，按 F10 呼出", "Closing hides to tray; press F10 anytime to summon", "閉じてもトレイに常駐し、F10で再表示可能");

            Add("gen.sld_delay", "悬停触发延迟", "Hover Delay", "ホバー遅延");
            Add("gen.sld_font", "卡片译文字号", "Card Font Size", "文字サイズ");
            Add("gen.sld_opacity", "卡片不透明度", "Card Opacity", "不透明度");

            Add("ocr.ready", "● {0} {1}", "● {0} {1}", "● {0} {1}");
            Add("ocr.missing", "○ {0} 未装", "○ {0} N/A", "○ {0} 未導入");
            Add("ocr.builtin_tag", "内置引擎", "Built-in", "内蔵OCR");
            Add("ocr.en_prefix", "英", "EN", "英");
            Add("ocr.ja_prefix", "日", "JA", "日");
            Add("ocr.zh_prefix", "中", "ZH", "中");

            // Hotkeys page
            Add("hk.card_box", "鼠标框选快捷键", "Box-Select Hold Key", "範囲選択ホールドキー");
            Add("hk.sw_drag_t", "启用按住热键 + 左键直接框选", "Hold Key + Left-Drag to Select", "キー長押し＋左ドラッグで範囲選択");
            Add("hk.sw_drag_s", "默认 Ctrl，支持自定义键盘任意键或鼠标侧键/中键", "Default Ctrl; supports any key, mouse side/middle buttons", "初期値 Ctrl（キーボード任意キー・マウス側ボタン対応）");
            Add("hk.hold_label", "框选按住键（点击录制）", "Hold Key (Click to Record)", "長押しキー（クリック録音）");
            Add("hk.presets", "快捷预设", "Presets", "プリセット");
            Add("hk.preset_x1", "侧键1", "Side 1", "側1");
            Add("hk.preset_x2", "侧键2", "Side 2", "側2");
            Add("hk.preset_mid", "中键", "Middle", "中");

            Add("hk.card_global", "全局功能快捷键", "Global Shortcuts", "グローバルショートカット");
            Add("hk.global_hint", "支持键盘任意键 / 鼠标侧键，Backspace 清空", "Any key or mouse side button; Backspace to clear", "任意キー・側ボタン対応（Backspaceで解除）");
            Add("hk.row_hud", "呼出 / 隐藏顶部悬浮条", "Show / Hide Floating Bar", "上部バーの表示 / 非表示");
            Add("hk.row_hover", "开启 / 关闭悬停查词", "Toggle Hover Word Lookup", "ホバー辞書のオン / オフ");
            Add("hk.row_box", "进入一键框选模式", "One-Shot Box Select Mode", "ワンショット範囲選択");
            Add("hk.row_scan", "立即扫描整屏并闪框提示", "Full-Screen Scan & Flash", "画面全体をスキャン");
            Add("hk.row_pause", "暂停 / 恢复翻译框", "Pause / Resume Translator", "一時停止 / 再開");
            Add("hk.row_lang", "循环切换翻译语言方向", "Cycle Translation Direction", "翻訳方向を切替");
            Add("hk.recording", "按下键/侧键...", "Press key...", "キーを押す...");
            Add("hk.conflict_title", "快捷键冲突", "Hotkey Conflict", "キーの重複");
            Add("hk.conflict_msg", "快捷键冲突：「{0}」与「{1}」都设置了 {2}，请修改为不同的按键。", "Conflict: \"{0}\" and \"{1}\" both use {2}. Please pick different keys.", "重複：「{0}」と「{1}」が同じ {2} に設定されています。別のキーに変更してください。");

            // Translation & Engines page
            Add("eng.card_mode", "翻译引擎模式", "Translation Engine", "翻訳エンジン");
            Add("eng.prov_free", "免费在线 · 双源竞速", "Free Online · Dual-Race", "無料オンライン・高速");
            Add("eng.prov_offline", "纯本地离线 · 零联网", "Offline Only · No Net", "完全オフライン");
            Add("eng.prov_openai", "OpenAI / DeepSeek", "OpenAI / DeepSeek", "OpenAI / DeepSeek");
            Add("eng.prov_gemini", "Google Gemini", "Google Gemini", "Google Gemini");
            Add("eng.sw_fallback_t", "网络超时或断网时自动切离线兜底", "Auto-Fallback to Offline", "オフライン自動切替");
            Add("eng.sw_fallback_s", "优先保障不中断翻译", "Seamlessly falls back if network fails", "通信エラー時に自動でオフライン翻訳へ切替");

            Add("eng.card_offline", "本地离线资源状态", "Offline Dictionaries & NMT", "ローカル辞書・オフライン状況");
            Add("eng.dict_stats", "离线词库：英文 {0:N0} 词  ·  日文 {1:N0} 词  ·  个人缓存 {2:N0} 词", "Offline Dict: EN {0:N0}  ·  JA {1:N0}  ·  Cache {2:N0}", "オフライン辞書：英語 {0:N0} · 日本語 {1:N0} · キャッシュ {2:N0}");
            Add("eng.nmt_status", "纯 CPU 离线整句引擎：{0}", "CPU Offline NMT: {0}", "CPUオフライン文翻訳：{0}");
            Add("eng.not_installed", "未安装", "Not installed", "未導入");

            Add("eng.card_ai", "自定义 AI 接口与语境提示词", "Custom AI API & System Prompt", "カスタムAI設定・プロンプト");
            Add("eng.api_url", "API 地址", "Endpoint", "API URL");
            Add("eng.api_key", "API Key", "API Key", "API Key");
            Add("eng.api_model", "模型名称", "Model", "モデル名");
            Add("eng.ai_vision", "框选 AI 视觉识图", "AI Vision Box OCR", "AI画像直接認識");
            Add("eng.prompt", "风格提示词", "Style Prompt", "翻訳スタイル指示");

            // Test dialog
            Add("test.running", "正在测试翻译...", "Testing...", "テスト中...");
            Add("test.ok_short", "测试成功 · {0} ms", "OK · {0} ms", "成功 · {0} ms");
            Add("test.fail_short", "测试失败", "Failed", "失敗");
            Add("test.ok_title", "翻译测试成功", "Translation Test Passed", "翻訳テスト成功");
            Add("test.fail_title", "翻译测试失败", "Translation Test Failed", "翻訳テスト失敗");
            Add("test.ok_body", "方向：{0}\n引擎：{1}\n耗时：{2} ms\n\n原文：{3}\n译文：{4}", "Direction: {0}\nEngine: {1}\nLatency: {2} ms\n\nSource: {3}\nResult: {4}", "方向：{0}\nエンジン：{1}\n所要時間：{2} ms\n\n原文：{3}\n訳文：{4}");

            // Mini HUD
            Add("hud.hover", "悬停", "Hover", "ホバー");
            Add("hud.scan", "扫屏", "Scan", "スキャン");
            Add("hud.box", "框选", "Box", "範囲");
            Add("hud.pause", "暂停", "Pause", "停止");
            Add("hud.resume", "继续", "Go", "再開");
            Add("hud.settings", "设置", "Prefs", "設定");
            Add("hud.st_paused", "已暂停", "Paused", "一時停止");
            Add("hud.st_paused_k", "已暂停 · {0}", "Paused · {0}", "停止 · {0}");
            Add("hud.st_armed", "框选中 · {0}", "Select · {0}", "選択中 · {0}");
            Add("hud.st_no_ocr", "缺{0}OCR", "No {0} OCR", "{0}OCR無");
            Add("hud.st_words", "翻译框 · {0}词", "Ready · {0}w", "翻訳枠 · {0}語");
            Add("hud.st_pair", "翻译框 · {0}", "Ready · {0}", "翻訳枠 · {0}");
            Add("hud.st_hold", "翻译框 · {0}框选", "{0} + Drag", "{0}で範囲");

            // Tooltip Card
            Add("tip.edit", "改字", "Edit", "編集");
            Add("tip.copy", "复制", "Copy", "コピー");
            Add("tip.copied", "已复制", "Copied", "完了");
            Add("tip.pin", "固定", "Pin", "固定");
            Add("tip.pinned", "已固定", "Pinned", "固定中");
            Add("tip.reset", "重置", "Reset", "戻す");
            Add("tip.translate", "翻译", "Go", "翻訳");
            Add("tip.edit_hint", "原文 · 可改字 / 增删词，实时翻译", "Source · Edit / add / delete for live translation", "原文 · 文字修正・増減でリアルタイム翻訳");
            Add("tip.waiting_edit", "检测到修改，等待输入完成...", "Typing detected, updating shortly...", "編集検出、入力完了待ち...");
            Add("tip.translating", "正在实时翻译...", "Translating live...", "リアルタイム翻訳中...");
            Add("tip.processing", "正在处理...", "Processing...", "処理中...");
            Add("tip.empty_prompt", "请在上方输入、修改或增删原文，系统将自动实时翻译。", "Type or edit text above for automatic real-time translation.", "上に原文を入力・編集すると自動でリアルタイム翻訳します。");
            Add("tip.waiting_input", "等待输入...", "Waiting for input...", "入力待ち...");
            Add("tip.box_word", "框选查词", "Box Lookup", "範囲辞書");
            Add("tip.hover_word", "悬停查词", "Hover Lookup", "ホバー辞書");
            Add("tip.box_trans", "框选翻译", "Box Translate", "範囲翻訳");
            Add("tip.live_word", "实时查词", "Live Lookup", "リアルタイム辞書");
            Add("tip.live_trans", "实时翻译", "Live Translate", "リアルタイム翻訳");
            Add("tip.enter_hint", "Enter 立即重译", "Enter to re-translate", "Enterで即再翻訳");
            Add("tip.click_edit_hint", "点「改字」可编辑重译", "Click Edit to fix text", "「編集」で文字修正");
            Add("tip.engine_live", "实时翻译 · 引擎：{0}", "Live · Engine: {0}", "リアルタイム · {0}");
            Add("tip.engine_box", "引擎：{0}  ·  修改上方原文自动实时翻译", "Engine: {0}  ·  Edit above for live update", "エンジン：{0} · 上の原文を編集で自動再翻訳");
            Add("tip.engine_fail", "引擎：{0}  ·  可直接修改或输入原文重译", "Engine: {0}  ·  Edit or type source above", "エンジン：{0} · 上の原文を修正して再試行");
            Add("tip.loading_vision", "正在用 AI 视觉直接识别并翻译...", "Recognizing & translating with AI Vision...", "AI画像認識で直接翻訳中...");
            Add("tip.loading_ocr", "正在多通道增强识图并翻译...", "Running multi-pass OCR & translation...", "高精度OCR認識と翻訳を実行中...");

            // Overlay banner & Tray
            Add("ov.banner", "翻译框 · 框选模式（{0}）  拖拽框选文字，右键或 Esc 取消", "TranslatorBox · Box Select ({0})  Drag to select · Right-click or Esc to cancel", "翻訳枠 · 範囲選択（{0}） ドラッグで選択・右クリック/Escでキャンセル");
            Add("tray.tooltip", "翻译框（单击显示主界面）", "TranslatorBox (Click to show)", "翻訳枠（クリックで表示）");
            Add("tray.toggle_hud", "显示 / 隐藏主界面", "Show / Hide Floating Bar", "上部バーを表示 / 非表示");
            Add("tray.settings", "打开设置...", "Settings...", "設定を開く...");
            Add("tray.exit", "彻底退出翻译框", "Exit TranslatorBox", "翻訳枠を終了");
        }
    }
}
