using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GameTranslator
{
    public class TranslationService : IDisposable
    {
        private readonly HttpClient _http;
        private readonly HttpClient _fastHttp;
        private readonly DictionaryService _dictService;
        private readonly OfflineNmtService _offlineNmt;
        private readonly Dictionary<string, string> _sentenceCache;
        private readonly object _sentenceCacheLock = new object();
        private readonly string _sentenceCachePath;
        private DateTime _googleCooldownUntilUtc = DateTime.MinValue;

        // Glossary-guided post-corrections inspired by Terminology-Constrained NMT (prevents common RPG/Pentiment mistranslations)
        private static readonly string[,] EnZhGlossaryFixes = new string[,]
        {
            { "scriptorium", "剧本", "缮写室" },
            { "scriptorium", "手稿室", "缮写室" },
            { "scriptorium", "脚本", "缮写室" },
            { "abbot", "院长", "修道院院长" },
            { "illuminator", "照明器", "手稿彩绘师" },
            { "illuminator", "照明师", "手稿彩绘师" },
            { "inquisitor", "审问者", "宗教裁判官" },
            { "bailiff", "法警", "法警" },
            { "vespers", "晚礼服", "晚祷" }
        };

        public OfflineNmtService OfflineNmt
        {
            get { return _offlineNmt; }
        }

        public TranslationService(DictionaryService dictService)
        {
            _dictService = dictService;
            _offlineNmt = new OfflineNmtService();
            _http = new HttpClient();
            _http.Timeout = TimeSpan.FromSeconds(15);
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) TranslatorBox/2.0");

            _fastHttp = new HttpClient();
            _fastHttp.Timeout = TimeSpan.FromSeconds(4);
            _fastHttp.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) TranslatorBox/2.0");

            _sentenceCache = new Dictionary<string, string>(StringComparer.Ordinal);
            _sentenceCachePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "cache_sentences.json");
            LoadSentenceCache();
        }

        private void LoadSentenceCache()
        {
            if (!File.Exists(_sentenceCachePath)) return;
            try
            {
                string json = File.ReadAllText(_sentenceCachePath);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 16 * 1024 * 1024;
                Dictionary<string, string> loaded = ser.Deserialize<Dictionary<string, string>>(json);
                if (loaded != null)
                {
                    lock (_sentenceCacheLock)
                    {
                        foreach (KeyValuePair<string, string> kv in loaded)
                        {
                            _sentenceCache[kv.Key] = kv.Value;
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveSentenceCache(string key, string translated)
        {
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(translated)) return;
            lock (_sentenceCacheLock)
            {
                _sentenceCache[key] = translated;
                try
                {
                    string dir = Path.GetDirectoryName(_sentenceCachePath);
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = 16 * 1024 * 1024;
                    File.WriteAllText(_sentenceCachePath, ser.Serialize(_sentenceCache));
                }
                catch { }
            }
        }

        private static string ApplyGlossaryPostFixes(string original, string translated, string srcLang, string tgtLang)
        {
            if (string.IsNullOrWhiteSpace(original) || string.IsNullOrWhiteSpace(translated)) return translated;
            if (srcLang != "en" || tgtLang != "zh") return translated;

            string result = translated;
            string origLower = original.ToLowerInvariant();
            int rows = EnZhGlossaryFixes.GetLength(0);
            for (int i = 0; i < rows; i++)
            {
                string enTerm = EnZhGlossaryFixes[i, 0];
                string badZh = EnZhGlossaryFixes[i, 1];
                string goodZh = EnZhGlossaryFixes[i, 2];
                if (origLower.Contains(enTerm) && result.Contains(badZh) && !result.Contains(goodZh))
                {
                    result = result.Replace(badZh, goodZh);
                }
            }
            return result;
        }

        public async Task<DictEntry> LookupWordAsync(string rawWord, AppConfig cfg)
        {
            string src = cfg != null ? AppConfig.NormalizeLang(cfg.SourceLanguage, "en") : "en";
            string tgt = cfg != null ? AppConfig.NormalizeLang(cfg.TargetLanguage, "zh") : "zh";
            string word = (src == "en") ? OcrService.CleanLookupWord(rawWord) : OcrService.CleanJapaneseWord(rawWord);
            if (string.IsNullOrEmpty(word)) return null;

            // 1. Instant offline dictionary lookup (with Japanese Deinflector!) when translating EN/JA -> ZH
            if (tgt == "zh" && (src == "en" || src == "ja"))
            {
                DictEntry local = _dictService.LookupLocal(word, src);
                if (local != null) return local;

                DictEntry youdao = await TryYoudaoWordAsync(word, src).ConfigureAwait(false);
                if (youdao != null)
                {
                    _dictService.SaveToCache(youdao, src);
                    return youdao;
                }

                // For inflected Japanese words not yet in local dict, also try Youdao on the deinflected dictionary form!
                if (src == "ja")
                {
                    List<DeinflectCandidate> cands = JapaneseDeinflector.Deinflect(word);
                    int tries = Math.Min(cands.Count, 3);
                    for (int i = 0; i < tries; i++)
                    {
                        DictEntry ydBase = await TryYoudaoWordAsync(cands[i].Term, "ja").ConfigureAwait(false);
                        if (ydBase != null)
                        {
                            _dictService.SaveToCache(ydBase, "ja");
                            DictEntry copy = new DictEntry();
                            copy.Word = word;
                            copy.Phonetic = ydBase.Phonetic;
                            copy.Meaning = string.Format("{0}（原型：{1} · {2}）", ydBase.Meaning, cands[i].Term, cands[i].Reason);
                            copy.Source = ydBase.Source;
                            copy.LanguageCode = "ja";
                            return copy;
                        }
                    }
                }
            }

            // 2. General pair word lookup (supports all 6 directions: EN/JA/ZH <-> EN/JA/ZH)
            TranslationResult tr = await TranslateSentenceAsync(word, cfg).ConfigureAwait(false);
            if (tr != null && tr.Success && !string.IsNullOrWhiteSpace(tr.TranslatedText))
            {
                DictEntry entry = new DictEntry();
                entry.Word = word;
                entry.Phonetic = "";
                entry.Meaning = tr.TranslatedText;
                entry.Source = tr.EngineName;
                entry.LanguageCode = src;
                if (tgt == "zh" && (src == "en" || src == "ja"))
                {
                    _dictService.SaveToCache(entry, src);
                }
                return entry;
            }

            DictEntry notFound = new DictEntry();
            notFound.Word = word;
            notFound.Phonetic = "";
            notFound.Meaning = "未查到释义，请检查网络或切换离线引擎。";
            notFound.Source = "离线";
            notFound.LanguageCode = src;
            return notFound;
        }

        public async Task<TranslationResult> TranslateSentenceAsync(string text, AppConfig cfg)
        {
            string src = cfg != null ? AppConfig.NormalizeLang(cfg.SourceLanguage, "en") : "en";
            string tgt = cfg != null ? AppConfig.NormalizeLang(cfg.TargetLanguage, "zh") : "zh";

            TranslationResult result = new TranslationResult();
            result.OriginalText = text ?? "";
            result.SourceLanguage = src;
            result.TargetLanguage = tgt;

            if (string.IsNullOrWhiteSpace(text))
            {
                result.Success = false;
                result.EngineName = "OCR";
                result.ErrorMessage = string.Format("选区内未识别到{0}文字（可稍微拉大一点选框，或检查当前源语言是否选对）。", AppConfig.GetLangFullName(src));
                return result;
            }

            string normalized = (src == "ja") ? CleanJapaneseDialogueForTranslation(text) : text.Trim();
            result.OriginalText = normalized;
            string provider = cfg != null ? (cfg.TranslationProvider ?? "Free") : "Free";
            string cacheKey = src + "->" + tgt + "::" + provider + "::" + normalized;

            lock (_sentenceCacheLock)
            {
                string cached;
                if (_sentenceCache.TryGetValue(cacheKey, out cached))
                {
                    result.Success = true;
                    result.TranslatedText = ApplyGlossaryPostFixes(normalized, cached, src, tgt);
                    result.EngineName = "本地缓存";
                    return result;
                }
            }

            if (string.Equals(provider, "Offline", StringComparison.OrdinalIgnoreCase))
            {
                TranslationResult offRes = await _offlineNmt.TranslateOfflineAsync(normalized, src, tgt).ConfigureAwait(false);
                if (offRes != null && offRes.Success)
                {
                    offRes.TranslatedText = ApplyGlossaryPostFixes(normalized, offRes.TranslatedText, src, tgt);
                    SaveSentenceCache(cacheKey, offRes.TranslatedText);
                }
                return offRes;
            }

            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.ApiKey) && !string.Equals(provider, "Free", StringComparison.OrdinalIgnoreCase))
            {
                TranslationResult aiRes = await TranslateTextWithAiAsync(normalized, cfg, src, tgt).ConfigureAwait(false);
                if (aiRes != null && aiRes.Success)
                {
                    aiRes.TranslatedText = ApplyGlossaryPostFixes(normalized, aiRes.TranslatedText, src, tgt);
                    SaveSentenceCache(cacheKey, aiRes.TranslatedText);
                    return aiRes;
                }
                if (aiRes != null && !string.IsNullOrEmpty(aiRes.ErrorMessage))
                {
                    TranslationResult fallback = await TranslateWithFreeEnginesAsync(normalized, src, tgt).ConfigureAwait(false);
                    if (fallback.Success)
                    {
                        fallback.TranslatedText = ApplyGlossaryPostFixes(normalized, fallback.TranslatedText, src, tgt);
                        fallback.EngineName = fallback.EngineName + "（AI失败已降级）";
                        return fallback;
                    }
                    if (cfg.AutoFallbackToOffline && OfflineNmtService.IsRuntimeAvailable())
                    {
                        TranslationResult offFb = await _offlineNmt.TranslateOfflineAsync(normalized, src, tgt).ConfigureAwait(false);
                        if (offFb != null && offFb.Success)
                        {
                            offFb.TranslatedText = ApplyGlossaryPostFixes(normalized, offFb.TranslatedText, src, tgt);
                            offFb.EngineName = offFb.EngineName + "（断网兜底）";
                            return offFb;
                        }
                    }
                    return aiRes;
                }
            }

            TranslationResult freeRes = await TranslateWithFreeEnginesAsync(normalized, src, tgt).ConfigureAwait(false);
            if (freeRes.Success)
            {
                freeRes.TranslatedText = ApplyGlossaryPostFixes(normalized, freeRes.TranslatedText, src, tgt);
                SaveSentenceCache(cacheKey, freeRes.TranslatedText);
                return freeRes;
            }

            if ((cfg == null || cfg.AutoFallbackToOffline) && OfflineNmtService.IsRuntimeAvailable())
            {
                TranslationResult offAuto = await _offlineNmt.TranslateOfflineAsync(normalized, src, tgt).ConfigureAwait(false);
                if (offAuto != null && offAuto.Success)
                {
                    offAuto.TranslatedText = ApplyGlossaryPostFixes(normalized, offAuto.TranslatedText, src, tgt);
                    offAuto.EngineName = offAuto.EngineName + "（离线兜底）";
                    SaveSentenceCache(src + "->" + tgt + "::Offline::" + normalized, offAuto.TranslatedText);
                    return offAuto;
                }
            }

            return freeRes;
        }

        public async Task<TranslationResult> TranslateImageWithAiVisionAsync(Bitmap bitmap, AppConfig cfg)
        {
            string src = cfg != null ? AppConfig.NormalizeLang(cfg.SourceLanguage, "en") : "en";
            string tgt = cfg != null ? AppConfig.NormalizeLang(cfg.TargetLanguage, "zh") : "zh";

            TranslationResult res = new TranslationResult();
            res.EngineName = "AI 视觉识图";
            res.SourceLanguage = src;
            res.TargetLanguage = tgt;

            if (bitmap == null) { res.Success = false; res.ErrorMessage = "截图为空。"; return res; }
            if (cfg == null || string.IsNullOrWhiteSpace(cfg.ApiKey))
            {
                res.Success = false;
                res.ErrorMessage = "未填写 AI API Key，请先在设置中配置。";
                return res;
            }

            string base64Png;
            using (MemoryStream ms = new MemoryStream())
            {
                bitmap.Save(ms, ImageFormat.Png);
                base64Png = Convert.ToBase64String(ms.ToArray());
            }

            string prompt = string.Format(
                "请准确识别这张游戏截图中的所有{0}文字（包含艺术字、花体字、描边字或竖排文字），然后将其自然地道地翻译为{1}。请严格按如下两行格式输出：\n原文：<识别到的原文>\n译文：<{1}译文>",
                AppConfig.GetLangFullName(src),
                AppConfig.GetLangFullName(tgt)
            );

            string activeCtx = cfg.GetActivePrompt();
            if (!string.IsNullOrWhiteSpace(activeCtx))
            {
                prompt = activeCtx + "\n\n" + prompt;
            }

            try
            {
                string rawOutput;
                if (string.Equals(cfg.TranslationProvider, "Gemini", StringComparison.OrdinalIgnoreCase))
                {
                    rawOutput = await CallGeminiApiAsync(prompt, base64Png, cfg).ConfigureAwait(false);
                    res.EngineName = "Gemini 视觉识图";
                }
                else
                {
                    rawOutput = await CallOpenAiCompatibleApiAsync(prompt, base64Png, cfg).ConfigureAwait(false);
                    res.EngineName = "AI 视觉识图";
                }

                ParseVisionOutput(rawOutput, res);
                res.Success = !string.IsNullOrWhiteSpace(res.TranslatedText);
                if (!res.Success) res.ErrorMessage = "AI 未返回有效译文。";
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.ErrorMessage = "AI 视觉调用失败：" + ex.Message;
                return res;
            }
        }

        private static void ParseVisionOutput(string raw, TranslationResult res)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string trimmed = raw.Trim();
            string[] lines = trimmed.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            StringBuilder orig = new StringBuilder();
            StringBuilder trans = new StringBuilder();
            bool inTrans = false;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("原文：") || line.StartsWith("原文:"))
                {
                    inTrans = false;
                    orig.Append(line.Substring(3).Trim());
                }
                else if (line.StartsWith("译文：") || line.StartsWith("译文:"))
                {
                    inTrans = true;
                    trans.Append(line.Substring(3).Trim());
                }
                else if (inTrans)
                {
                    if (trans.Length > 0) trans.Append("\n");
                    trans.Append(line);
                }
                else if (orig.Length > 0)
                {
                    orig.Append(" ").Append(line);
                }
            }

            if (trans.Length > 0)
            {
                res.OriginalText = orig.ToString();
                res.TranslatedText = trans.ToString();
            }
            else
            {
                res.OriginalText = "";
                res.TranslatedText = trimmed;
            }
        }

        /// <summary>
        /// Cleans OCR-broken Japanese dialogue lines before sending to translation:
        /// merges mid-sentence line wraps (huge quality boost for visual novels/RPGs!) while keeping sentence breaks after 。！？」』.
        /// </summary>
        public static string CleanJapaneseDialogueForTranslation(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string[] lines = raw.Replace("\r\n", "\n").Split('\n');
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line)) continue;
                // Remove spurious OCR spaces between Japanese characters
                line = Regex.Replace(line, "(?<=[\\u3000-\\u9FFF\\uFF00-\\uFFEF])\\s+(?=[\\u3000-\\u9FFF\\uFF00-\\uFFEF])", "");
                if (sb.Length > 0)
                {
                    char prevEnd = sb[sb.Length - 1];
                    bool hardBreak = (prevEnd == '。' || prevEnd == '！' || prevEnd == '？' || prevEnd == '」' || prevEnd == '』' || prevEnd == '!' || prevEnd == '?');
                    if (hardBreak) sb.Append('\n');
                }
                sb.Append(line);
            }
            return sb.ToString().Trim();
        }

        /// <summary>
        /// Hedged-Request racing for free translation:
        /// Starts Google first; if Google hasn't responded within 850ms, launches MyMemory in parallel and returns whichever succeeds first!
        /// </summary>
        private async Task<TranslationResult> TranslateWithFreeEnginesAsync(string text, string srcLang, string tgtLang)
        {
            bool skipGoogleFirst = DateTime.UtcNow < _googleCooldownUntilUtc;

            if (!skipGoogleFirst)
            {
                Task<TranslationResult> googleTask = TryGoogleTranslateAsync(text, srcLang, tgtLang);
                Task delayTask = Task.Delay(850);
                Task first = await Task.WhenAny(googleTask, delayTask).ConfigureAwait(false);

                if (first == googleTask)
                {
                    TranslationResult gRes = await googleTask.ConfigureAwait(false);
                    if (gRes != null && gRes.Success) return gRes;
                    _googleCooldownUntilUtc = DateTime.UtcNow.AddMinutes(3);
                    TranslationResult mFallback = await TryMyMemoryTranslateAsync(text, srcLang, tgtLang).ConfigureAwait(false);
                    if (mFallback != null && mFallback.Success) return mFallback;
                }
                else
                {
                    // Hedged race: Google took >850ms, fire MyMemory in parallel!
                    Task<TranslationResult> myMemTask = TryMyMemoryTranslateAsync(text, srcLang, tgtLang);
                    Task<TranslationResult> winner = await Task.WhenAny(googleTask, myMemTask).ConfigureAwait(false);
                    TranslationResult winRes = await winner.ConfigureAwait(false);
                    if (winRes != null && winRes.Success) return winRes;

                    Task<TranslationResult> other = (winner == googleTask) ? myMemTask : googleTask;
                    TranslationResult otherRes = await other.ConfigureAwait(false);
                    if (otherRes != null && otherRes.Success) return otherRes;
                    _googleCooldownUntilUtc = DateTime.UtcNow.AddMinutes(3);
                }
            }
            else
            {
                TranslationResult mRes = await TryMyMemoryTranslateAsync(text, srcLang, tgtLang).ConfigureAwait(false);
                if (mRes != null && mRes.Success) return mRes;

                TranslationResult gRetry = await TryGoogleTranslateAsync(text, srcLang, tgtLang).ConfigureAwait(false);
                if (gRetry != null && gRetry.Success)
                {
                    _googleCooldownUntilUtc = DateTime.MinValue;
                    return gRetry;
                }
            }

            TranslationResult fail = new TranslationResult();
            fail.OriginalText = text;
            fail.SourceLanguage = srcLang;
            fail.TargetLanguage = tgtLang;
            fail.Success = false;
            fail.EngineName = "免费在线翻译";
            fail.ErrorMessage = "网络连接免费翻译接口超时，请检查网络或切换「纯CPU离线」引擎。";
            return fail;
        }

        private static string ToGoogleLangTag(string code)
        {
            if (code == "zh") return "zh-CN";
            if (code == "ja") return "ja";
            return "en";
        }

        private async Task<DictEntry> TryYoudaoWordAsync(string word, string langCode)
        {
            try
            {
                string le = string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase) ? "jap" : "en";
                string url = "https://dict.youdao.com/suggest?num=1&ver=3.0&doctype=json&cache=false&le=" + le + "&q=" + Uri.EscapeDataString(word);
                using (HttpResponseMessage resp = await _fastHttp.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(json);
                    if (root == null || !root.ContainsKey("data")) return null;

                    Dictionary<string, object> data = root["data"] as Dictionary<string, object>;
                    if (data == null || !data.ContainsKey("entries")) return null;

                    ArrayList entries = data["entries"] as ArrayList;
                    if (entries == null || entries.Count == 0) return null;

                    Dictionary<string, object> first = entries[0] as Dictionary<string, object>;
                    if (first == null) return null;

                    string entryWord = first.ContainsKey("entry") && first["entry"] != null ? first["entry"].ToString() : word;
                    string explain = first.ContainsKey("explain") && first["explain"] != null ? first["explain"].ToString() : "";

                    if (!string.IsNullOrWhiteSpace(explain) &&
                        string.Equals(entryWord, word, StringComparison.OrdinalIgnoreCase))
                    {
                        DictEntry d = new DictEntry();
                        d.Word = word;
                        d.Phonetic = "";
                        d.Meaning = explain.Trim();
                        d.Source = "有道词典";
                        d.LanguageCode = langCode;
                        return d;
                    }
                }
            }
            catch { }
            return null;
        }

        private async Task<TranslationResult> TryGoogleTranslateAsync(string text, string srcLang, string tgtLang)
        {
            try
            {
                string sl = ToGoogleLangTag(srcLang);
                string tl = ToGoogleLangTag(tgtLang);
                string url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=" + sl + "&tl=" + tl + "&dt=t&q=" + Uri.EscapeDataString(text);
                using (HttpResponseMessage resp = await _fastHttp.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ArrayList root = ser.Deserialize<ArrayList>(json);
                    if (root == null || root.Count == 0) return null;

                    ArrayList segments = root[0] as ArrayList;
                    if (segments == null) return null;

                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < segments.Count; i++)
                    {
                        ArrayList seg = segments[i] as ArrayList;
                        if (seg != null && seg.Count > 0 && seg[0] != null) sb.Append(seg[0].ToString());
                    }

                    string translated = sb.ToString().Trim();
                    if (!string.IsNullOrEmpty(translated))
                    {
                        TranslationResult res = new TranslationResult();
                        res.OriginalText = text;
                        res.TranslatedText = translated;
                        res.SourceLanguage = srcLang;
                        res.TargetLanguage = tgtLang;
                        res.EngineName = "Google 免费翻译";
                        res.Success = true;
                        return res;
                    }
                }
            }
            catch { }
            return null;
        }

        private async Task<TranslationResult> TryMyMemoryTranslateAsync(string text, string srcLang, string tgtLang)
        {
            try
            {
                string sl = ToGoogleLangTag(srcLang);
                string tl = ToGoogleLangTag(tgtLang);
                string trimmed = text.Length > 480 ? text.Substring(0, 480) : text;
                string url = "https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(trimmed) + "&langpair=" + sl + "|" + tl;
                using (HttpResponseMessage resp = await _fastHttp.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(json);
                    if (root == null || !root.ContainsKey("responseData")) return null;

                    Dictionary<string, object> data = root["responseData"] as Dictionary<string, object>;
                    if (data == null || !data.ContainsKey("translatedText") || data["translatedText"] == null) return null;

                    string translated = data["translatedText"].ToString().Trim();
                    if (!string.IsNullOrEmpty(translated))
                    {
                        TranslationResult res = new TranslationResult();
                        res.OriginalText = text;
                        res.TranslatedText = translated;
                        res.SourceLanguage = srcLang;
                        res.TargetLanguage = tgtLang;
                        res.EngineName = "MyMemory 免费翻译";
                        res.Success = true;
                        return res;
                    }
                }
            }
            catch { }
            return null;
        }

        private async Task<TranslationResult> TranslateTextWithAiAsync(string text, AppConfig cfg, string srcLang, string tgtLang)
        {
            TranslationResult res = new TranslationResult();
            res.OriginalText = text;
            res.SourceLanguage = srcLang;
            res.TargetLanguage = tgtLang;

            try
            {
                string prompt = string.Format(
                    "请将以下{0}翻译为自然流畅的{1}（只输出译文，不要加引号或多余说明）：\n\n{2}",
                    AppConfig.GetLangFullName(srcLang),
                    AppConfig.GetLangFullName(tgtLang),
                    text
                );

                string output;
                if (string.Equals(cfg.TranslationProvider, "Gemini", StringComparison.OrdinalIgnoreCase))
                {
                    output = await CallGeminiApiAsync(prompt, null, cfg).ConfigureAwait(false);
                    res.EngineName = "Gemini AI";
                }
                else
                {
                    output = await CallOpenAiCompatibleApiAsync(prompt, null, cfg).ConfigureAwait(false);
                    res.EngineName = "AI 大模型 (" + (cfg.ApiModel ?? "Custom") + ")";
                }

                if (!string.IsNullOrWhiteSpace(output))
                {
                    res.TranslatedText = output.Trim();
                    res.Success = true;
                }
                else
                {
                    res.Success = false;
                    res.ErrorMessage = "AI 接口返回内容为空。";
                }
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.EngineName = "AI 大模型";
                res.ErrorMessage = "AI 调用失败：" + ex.Message;
            }

            return res;
        }

        private async Task<string> CallOpenAiCompatibleApiAsync(string userPrompt, string base64Png, AppConfig cfg)
        {
            string endpoint = string.IsNullOrWhiteSpace(cfg.ApiEndpoint)
                ? "https://api.openai.com/v1/chat/completions"
                : cfg.ApiEndpoint.Trim();
            string model = string.IsNullOrWhiteSpace(cfg.ApiModel) ? "gpt-4o-mini" : cfg.ApiModel.Trim();

            List<object> messages = new List<object>();
            string activePrompt = cfg.GetActivePrompt();
            if (!string.IsNullOrWhiteSpace(activePrompt))
            {
                Dictionary<string, object> sysMsg = new Dictionary<string, object>();
                sysMsg["role"] = "system";
                sysMsg["content"] = activePrompt;
                messages.Add(sysMsg);
            }

            Dictionary<string, object> usrMsg = new Dictionary<string, object>();
            usrMsg["role"] = "user";

            if (string.IsNullOrEmpty(base64Png))
            {
                usrMsg["content"] = userPrompt;
            }
            else
            {
                List<object> parts = new List<object>();
                Dictionary<string, object> textPart = new Dictionary<string, object>();
                textPart["type"] = "text";
                textPart["text"] = userPrompt;
                parts.Add(textPart);

                Dictionary<string, object> imgUrlObj = new Dictionary<string, object>();
                imgUrlObj["url"] = "data:image/png;base64," + base64Png;
                Dictionary<string, object> imgPart = new Dictionary<string, object>();
                imgPart["type"] = "image_url";
                imgPart["image_url"] = imgUrlObj;
                parts.Add(imgPart);

                usrMsg["content"] = parts;
            }
            messages.Add(usrMsg);

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["model"] = model;
            body["messages"] = messages;
            body["temperature"] = 0.2;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 16 * 1024 * 1024;
            string payload = ser.Serialize(body);

            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, endpoint))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cfg.ApiKey.Trim());
                req.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                using (HttpResponseMessage resp = await _http.SendAsync(req).ConfigureAwait(false))
                {
                    string respBody = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode)
                    {
                        throw new Exception(string.Format("HTTP {0}: {1}", (int)resp.StatusCode, Truncate(respBody, 140)));
                    }

                    Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(respBody);
                    ArrayList choices = root != null && root.ContainsKey("choices") ? root["choices"] as ArrayList : null;
                    if (choices == null || choices.Count == 0) return "";
                    Dictionary<string, object> first = choices[0] as Dictionary<string, object>;
                    Dictionary<string, object> msg = first != null && first.ContainsKey("message") ? first["message"] as Dictionary<string, object> : null;
                    return msg != null && msg.ContainsKey("content") && msg["content"] != null ? msg["content"].ToString() : "";
                }
            }
        }

        private async Task<string> CallGeminiApiAsync(string userPrompt, string base64Png, AppConfig cfg)
        {
            string model = string.IsNullOrWhiteSpace(cfg.ApiModel) ? "gemini-2.0-flash" : cfg.ApiModel.Trim();
            string endpoint = string.Format(
                "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent?key={1}",
                Uri.EscapeDataString(model),
                Uri.EscapeDataString(cfg.ApiKey.Trim())
            );

            List<object> parts = new List<object>();
            string activePrompt = cfg.GetActivePrompt();

            Dictionary<string, object> textPart = new Dictionary<string, object>();
            textPart["text"] = string.IsNullOrWhiteSpace(activePrompt) ? userPrompt : (activePrompt + "\n\n" + userPrompt);
            parts.Add(textPart);

            if (!string.IsNullOrEmpty(base64Png))
            {
                Dictionary<string, object> inlineData = new Dictionary<string, object>();
                inlineData["mime_type"] = "image/png";
                inlineData["data"] = base64Png;
                Dictionary<string, object> imgPart = new Dictionary<string, object>();
                imgPart["inline_data"] = inlineData;
                parts.Add(imgPart);
            }

            Dictionary<string, object> contentObj = new Dictionary<string, object>();
            contentObj["parts"] = parts;

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["contents"] = new object[] { contentObj };

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 16 * 1024 * 1024;
            string payload = ser.Serialize(body);

            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, endpoint))
            {
                req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                using (HttpResponseMessage resp = await _http.SendAsync(req).ConfigureAwait(false))
                {
                    string respBody = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode)
                    {
                        throw new Exception(string.Format("HTTP {0}: {1}", (int)resp.StatusCode, Truncate(respBody, 140)));
                    }

                    Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(respBody);
                    ArrayList candidates = root != null && root.ContainsKey("candidates") ? root["candidates"] as ArrayList : null;
                    if (candidates == null || candidates.Count == 0) return "";
                    Dictionary<string, object> c0 = candidates[0] as Dictionary<string, object>;
                    Dictionary<string, object> cContent = c0 != null && c0.ContainsKey("content") ? c0["content"] as Dictionary<string, object> : null;
                    ArrayList cParts = cContent != null && cContent.ContainsKey("parts") ? cContent["parts"] as ArrayList : null;
                    if (cParts == null || cParts.Count == 0) return "";
                    Dictionary<string, object> p0 = cParts[0] as Dictionary<string, object>;
                    return p0 != null && p0.ContainsKey("text") && p0["text"] != null ? p0["text"].ToString() : "";
                }
            }
        }

        private static string Truncate(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= maxLen ? s : (s.Substring(0, maxLen) + "...");
        }

        public void Dispose()
        {
            try { _offlineNmt.Dispose(); } catch { }
            try { _http.Dispose(); } catch { }
            try { _fastHttp.Dispose(); } catch { }
        }
    }
}
