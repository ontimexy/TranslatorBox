using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GameTranslator
{
    /// <summary>
    /// Cross-OS OCR service (Win7 SP1 / Win8 / Win10 / Win11):
    /// - Zero direct WinRT type references so Windows 7 / 8 never crash with TypeLoadException!
    /// - On Win10/11: uses fast Windows WinRT OCR first, automatically falling back to Built-in RapidOCR
    ///   when a language pack is missing or Windows OCR struggles (vertical Japanese / stylized fonts).
    /// - On Win7/8: seamlessly runs 100% on Built-in RapidOCR for EN / JA / ZH out of the box!
    /// </summary>
    public class OcrService : IDisposable
    {
        private ISystemOcrBackend _winRtBackend;
        private readonly RapidOcrEngine _rapidOcr;
        private readonly bool _disableWinRt;

        private static readonly Regex EnglishWordRegex = new Regex("^[A-Za-z]+(['’-][A-Za-z]+)*$", RegexOptions.Compiled);

        public string EnglishLanguageTag { get; private set; }
        public string JapaneseLanguageTag { get; private set; }
        public string ChineseLanguageTag { get; private set; }

        public bool IsBuiltInRapidOcrReady { get { return _rapidOcr != null && _rapidOcr.IsEnginePresent; } }
        public bool IsEnglishAvailable { get { return HasWinRtFor("en") || (_rapidOcr != null && _rapidOcr.IsLanguageSupported("en")); } }
        public bool IsJapaneseAvailable { get { return HasWinRtFor("ja") || (_rapidOcr != null && _rapidOcr.IsLanguageSupported("ja")); } }
        public bool IsChineseAvailable { get { return HasWinRtFor("zh") || (_rapidOcr != null && _rapidOcr.IsLanguageSupported("zh")); } }

        public OcrService() : this(false) { }

        public OcrService(bool disableWinRtForCompatibilityTest)
        {
            _disableWinRt = disableWinRtForCompatibilityTest;
            _rapidOcr = new RapidOcrEngine();
            RefreshEngines();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ISystemOcrBackend TryCreateWinRtBackendIsolated()
        {
            return new WinRtOcrBackend();
        }

        private bool HasWinRtFor(string langCode)
        {
            return _winRtBackend != null && _winRtBackend.HasEngineFor(langCode);
        }

        public void RefreshEngines()
        {
            EnglishLanguageTag = "未安装";
            JapaneseLanguageTag = "未安装";
            ChineseLanguageTag = "未安装";

            if (!_disableWinRt && NativeMethods.IsWindows10OrGreater())
            {
                try
                {
                    if (_winRtBackend == null) _winRtBackend = TryCreateWinRtBackendIsolated();
                    else _winRtBackend.RefreshEngines();
                }
                catch
                {
                    _winRtBackend = null;
                }
            }
            else
            {
                _winRtBackend = null;
            }

            if (_winRtBackend != null)
            {
                if (!string.IsNullOrEmpty(_winRtBackend.EnglishLanguageTag)) EnglishLanguageTag = _winRtBackend.EnglishLanguageTag;
                if (!string.IsNullOrEmpty(_winRtBackend.JapaneseLanguageTag)) JapaneseLanguageTag = _winRtBackend.JapaneseLanguageTag;
                if (!string.IsNullOrEmpty(_winRtBackend.ChineseLanguageTag)) ChineseLanguageTag = _winRtBackend.ChineseLanguageTag;
            }

            if (!HasWinRtFor("en") && _rapidOcr != null && _rapidOcr.IsLanguageSupported("en")) EnglishLanguageTag = "内置引擎";
            if (!HasWinRtFor("ja") && _rapidOcr != null && _rapidOcr.IsLanguageSupported("ja")) JapaneseLanguageTag = "内置引擎";
            if (!HasWinRtFor("zh") && _rapidOcr != null && _rapidOcr.IsLanguageSupported("zh")) ChineseLanguageTag = "内置引擎";
        }

        public bool IsLanguageAvailable(string langCode)
        {
            if (string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase)) return IsJapaneseAvailable;
            if (string.Equals(langCode, "zh", StringComparison.OrdinalIgnoreCase)) return IsChineseAvailable;
            return IsEnglishAvailable;
        }

        public Task<OcrScanResult> RecognizeWithBuiltInRapidOcrAsync(Bitmap bitmap, System.Drawing.Point originOffset, string langCode)
        {
            if (_rapidOcr == null) return Task.FromResult(new OcrScanResult());
            return _rapidOcr.RecognizeBitmapAsync(bitmap, originOffset, 1, 0, langCode);
        }

        public void Dispose()
        {
            if (_rapidOcr != null) _rapidOcr.Dispose();
        }

        public string GetActiveTag(string langCode)
        {
            if (string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase)) return JapaneseLanguageTag;
            if (string.Equals(langCode, "zh", StringComparison.OrdinalIgnoreCase)) return ChineseLanguageTag;
            return EnglishLanguageTag;
        }

        public Task<OcrScanResult> RecognizeBitmapAsync(Bitmap bitmap, System.Drawing.Point originOffset, int scaleFactor, string langCode)
        {
            return RecognizeBitmapAsync(bitmap, originOffset, scaleFactor, 0, langCode);
        }

        public async Task<OcrScanResult> RecognizeBitmapAsync(Bitmap bitmap, System.Drawing.Point originOffset, int scaleFactor, int borderPadPx, string langCode)
        {
            string normLang = AppConfig.NormalizeLang(langCode, "en");
            if (bitmap == null) return new OcrScanResult();

            if (HasWinRtFor(normLang))
            {
                try
                {
                    return await _winRtBackend.RecognizeBitmapAsync(bitmap, originOffset, scaleFactor, borderPadPx, normLang).ConfigureAwait(false);
                }
                catch { }
            }

            if (_rapidOcr != null && _rapidOcr.IsLanguageSupported(normLang))
            {
                return await _rapidOcr.RecognizeBitmapAsync(bitmap, originOffset, scaleFactor, borderPadPx, normLang).ConfigureAwait(false);
            }

            return new OcrScanResult();
        }

        public async Task<OcrScanResult> RecognizeBestMultiPassAsync(Bitmap rawCrop, System.Drawing.Point originOffset, string langCode, DictionaryService dictService)
        {
            string normLang = AppConfig.NormalizeLang(langCode, "en");
            if (rawCrop == null || !IsLanguageAvailable(normLang))
            {
                return new OcrScanResult();
            }

            bool hasWinRt = HasWinRtFor(normLang);
            bool hasBuiltInRapid = (_rapidOcr != null && _rapidOcr.IsLanguageSupported(normLang));

            // Case 1: Windows OCR is unavailable (Win7 / Win8 / Win10 without language pack) -> seamlessly use Built-in RapidOCR!
            if (!hasWinRt)
            {
                if (!hasBuiltInRapid) return new OcrScanResult();
                OcrScanResult rapidDirect = await _rapidOcr.RecognizeBitmapAsync(rawCrop, originOffset, 1, 0, normLang).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(rapidDirect.FullText) && (rawCrop.Width < 400 || rawCrop.Height < 120))
                {
                    using (Bitmap up = ScreenCapture.PreprocessForOcr(rawCrop, 2, 16))
                    {
                        OcrScanResult rapidUp = await _rapidOcr.RecognizeBitmapAsync(up, originOffset, 2, 16, normLang).ConfigureAwait(false);
                        if (ScoreOcrResult(rapidUp, normLang, dictService) > ScoreOcrResult(rapidDirect, normLang, dictService))
                        {
                            rapidDirect = rapidUp;
                        }
                    }
                }
                return rapidDirect;
            }

            // Case 2: Windows OCR IS installed -> prefer fast Windows OCR first, auto-fallback/compare with Built-in RapidOCR when uncertain!
            int scale = 1;
            if (rawCrop.Width <= 280 && rawCrop.Height <= 95) scale = 3;
            else if (rawCrop.Width < 1150 && rawCrop.Height < 580) scale = 2;
            int pad = 18;

            OcrScanResult bestResult = null;
            double bestScore = -1e9;
            bool isLikelyVerticalJa = (normLang == "ja" && rawCrop.Height > rawCrop.Width * 1.35 && rawCrop.Height >= 90);

            using (Bitmap pass1 = ScreenCapture.PreprocessForOcr(rawCrop, scale, pad))
            {
                OcrScanResult r1 = await RecognizeBitmapAsync(pass1, originOffset, scale, pad, normLang).ConfigureAwait(false);
                r1.WinningPassName = "原色增强";
                double s1 = ScoreOcrResult(r1, normLang, dictService);
                bestResult = r1;
                bestScore = s1;

                // Smart Early Exit: only skip Passes 2 & 3 on bright/light horizontal text where Pass 1 already has high confidence.
                bool isDarkBg = ScreenCapture.IsDarkBackground(pass1);
                if (!isDarkBg && !isLikelyVerticalJa && IsHighConfidenceResult(r1, normLang, dictService))
                {
                    return r1;
                }

                // Pass 2: Dark-background polarity inversion + percentile contrast stretch + sharpening
                using (Bitmap pass2 = ScreenCapture.CreateContrastEnhancedForOcr(pass1))
                {
                    OcrScanResult r2 = await RecognizeBitmapAsync(pass2, originOffset, scale, pad, normLang).ConfigureAwait(false);
                    r2.WinningPassName = "暗底反色锐化";
                    double s2 = ScoreOcrResult(r2, normLang, dictService);
                    if (s2 > bestScore + 0.5)
                    {
                        bestResult = r2;
                        bestScore = s2;
                    }
                }

                // Pass 3: Bradley Integral-Image Local Adaptive Thresholding (strips gradients, parchment textures & HUD noise)
                using (Bitmap pass3 = ScreenCapture.CreateOtsuBinarizedForOcr(pass1))
                {
                    OcrScanResult r3 = await RecognizeBitmapAsync(pass3, originOffset, scale, pad, normLang).ConfigureAwait(false);
                    r3.WinningPassName = "局部自适应二值化";
                    double s3 = ScoreOcrResult(r3, normLang, dictService);
                    if (s3 > bestScore + 1.0)
                    {
                        bestResult = r3;
                        bestScore = s3;
                    }
                }
            }

            // Lazy fallback/cross-check with Built-in RapidOCR ONLY when Windows OCR struggled or vertical Japanese detected
            if (hasBuiltInRapid)
            {
                bool winStruggled = (bestResult == null || string.IsNullOrWhiteSpace(bestResult.FullText)) ||
                                    (bestScore < 6.0) ||
                                    isLikelyVerticalJa ||
                                    (normLang == "ja" && !bestResult.IsJapaneseLikely && bestResult.ChineseCharCount < 2);
                if (winStruggled)
                {
                    OcrScanResult rRapid = await _rapidOcr.RecognizeBitmapAsync(rawCrop, originOffset, 1, 0, normLang).ConfigureAwait(false);
                    double sRapid = ScoreOcrResult(rRapid, normLang, dictService);
                    if (sRapid > bestScore + 0.5)
                    {
                        bestResult = rRapid;
                        bestScore = sRapid;
                    }
                }
            }

            return bestResult ?? new OcrScanResult();
        }

        private static bool IsHighConfidenceResult(OcrScanResult res, string langCode, DictionaryService dictService)
        {
            if (res == null || string.IsNullOrWhiteSpace(res.FullText)) return false;
            string text = res.FullText.Trim();

            if (langCode == "en")
            {
                if (res.Words == null || res.Words.Count == 0 || dictService == null) return false;
                int totalWords = 0;
                int dictHits = 0;
                for (int i = 0; i < res.Words.Count; i++)
                {
                    string w = CleanLookupWord(res.Words[i].Text);
                    if (w.Length >= 2)
                    {
                        totalWords++;
                        if (dictService.LookupLocal(w, "en") != null) dictHits++;
                    }
                }
                return totalWords >= 1 && ((double)dictHits / totalWords) >= 0.90;
            }
            if (langCode == "ja")
            {
                return res.JapaneseKanaCount >= 4 && text.Length >= 6;
            }
            return res.ChineseCharCount >= 4 && res.JapaneseKanaCount == 0;
        }

        private static double ScoreOcrResult(OcrScanResult res, string langCode, DictionaryService dictService)
        {
            if (res == null || string.IsNullOrWhiteSpace(res.FullText)) return -100.0;

            string text = res.FullText.Trim();
            double score = 0.0;

            int validTargetChars = 0;
            int noiseChars = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (langCode == "en")
                {
                    if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) validTargetChars++;
                    else if (char.IsWhiteSpace(ch) || ",.!?;:'\"()-–—".IndexOf(ch) >= 0) { }
                    else if (char.IsDigit(ch)) validTargetChars++;
                    else noiseChars++;
                }
                else if (langCode == "ja")
                {
                    if (IsKanaChar(ch) || IsKanjiChar(ch) || ch == 'ー' || ch == '々') validTargetChars++;
                    else if (char.IsWhiteSpace(ch) || "、。！？「」『』（）…".IndexOf(ch) >= 0) { }
                    else noiseChars++;
                }
                else
                {
                    if (IsKanjiChar(ch)) validTargetChars++;
                    else if (char.IsWhiteSpace(ch) || "，。！？；：“”‘’（）《》、".IndexOf(ch) >= 0) { }
                    else if (char.IsLetterOrDigit(ch)) validTargetChars++;
                    else noiseChars++;
                }
            }

            score += validTargetChars * 2.0;
            score -= noiseChars * 4.5;

            if (langCode == "en")
            {
                score += res.EnglishWordCount * 3.0;
                // Huge quality bonus for recognizing real dictionary words instead of OCR gibberish!
                if (dictService != null && res.Words != null)
                {
                    int dictMatches = 0;
                    int checkedCount = Math.Min(res.Words.Count, 30);
                    for (int i = 0; i < checkedCount; i++)
                    {
                        string w = CleanLookupWord(res.Words[i].Text);
                        if (w.Length >= 2 && dictService.LookupLocal(w, "en") != null)
                        {
                            dictMatches++;
                        }
                    }
                    score += dictMatches * 6.0;
                }
            }
            else if (langCode == "ja")
            {
                score += res.JapaneseKanaCount * 2.5;
            }
            else if (langCode == "zh")
            {
                score += res.ChineseCharCount * 2.0;
            }

            return score;
        }

        public static bool IsSingleLookupTerm(string text, string langCode, out string cleanTerm)
        {
            return IsSingleLookupTerm(text, langCode, null, out cleanTerm);
        }

        public static bool IsSingleLookupTerm(string text, string langCode, DictionaryService dictService, out string cleanTerm)
        {
            cleanTerm = "";
            if (string.IsNullOrWhiteSpace(text)) return false;
            string trimmed = text.Trim();

            if (string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase))
            {
                if (trimmed.Contains("\n") || trimmed.Contains("\r") || trimmed.Contains("。") || trimmed.Contains("！") || trimmed.Contains("？") || trimmed.Contains("、") || trimmed.Contains(" "))
                {
                    return false;
                }
                string cleanedJa = CleanJapaneseWord(trimmed);
                if (cleanedJa.Length >= 1 && cleanedJa.Length >= trimmed.Length - 2)
                {
                    if (cleanedJa.Length <= 6)
                    {
                        cleanTerm = cleanedJa;
                        return true;
                    }
                    if (cleanedJa.Length <= 10 && dictService != null && dictService.HasLocalOrDeinflectedJaEntry(cleanedJa))
                    {
                        cleanTerm = cleanedJa;
                        return true;
                    }
                }
                return false;
            }

            if (string.Equals(langCode, "zh", StringComparison.OrdinalIgnoreCase))
            {
                if (trimmed.Contains("\n") || trimmed.Contains("\r") || trimmed.Contains("。") || trimmed.Contains("！") || trimmed.Contains("？") || trimmed.Contains("，") || trimmed.Contains(" "))
                {
                    return false;
                }
                string cleanedZh = CleanJapaneseWord(trimmed);
                if (cleanedZh.Length >= 1 && cleanedZh.Length <= 4 && cleanedZh.Length >= trimmed.Length - 1)
                {
                    cleanTerm = cleanedZh;
                    return true;
                }
                return false;
            }

            if (trimmed.IndexOf(' ') < 0 && trimmed.IndexOf('\n') < 0 && trimmed.IndexOf('\r') < 0)
            {
                string cleanedEn = CleanLookupWord(trimmed);
                if (IsPureEnglishWord(cleanedEn))
                {
                    cleanTerm = cleanedEn;
                    return true;
                }
            }
            return false;
        }

        public static OcrWordBox FindWordAtPoint(OcrScanResult scan, System.Drawing.Point screenPoint, int tolerancePx)
        {
            if (scan == null || scan.Words == null || scan.Words.Count == 0) return null;

            for (int i = 0; i < scan.Words.Count; i++)
            {
                if (scan.Words[i].Bounds.Contains(screenPoint)) return scan.Words[i];
            }

            OcrWordBox best = null;
            double bestDist = double.MaxValue;
            for (int i = 0; i < scan.Words.Count; i++)
            {
                OcrWordBox wb = scan.Words[i];
                if (Rectangle.Inflate(wb.Bounds, tolerancePx, tolerancePx).Contains(screenPoint))
                {
                    double dx = (wb.Bounds.Left + wb.Bounds.Width / 2.0) - screenPoint.X;
                    double dy = (wb.Bounds.Top + wb.Bounds.Height / 2.0) - screenPoint.Y;
                    double dist = dx * dx + dy * dy;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = wb;
                    }
                }
            }
            return best;
        }

        public static OcrWordBox ExpandJapaneseHoverTerm(OcrScanResult scan, OcrWordBox hitBox, DictionaryService dictService)
        {
            return ExpandCjkHoverTerm(scan, hitBox, dictService, "ja");
        }

        public static OcrWordBox ExpandCjkHoverTerm(OcrScanResult scan, OcrWordBox hitBox, DictionaryService dictService, string langCode)
        {
            if (scan == null || hitBox == null) return hitBox;

            List<OcrWordBox> lineTokens = new List<OcrWordBox>();
            int hitIdx = -1;
            for (int i = 0; i < scan.Words.Count; i++)
            {
                OcrWordBox w = scan.Words[i];
                if (w.LineIndex == hitBox.LineIndex)
                {
                    if (ReferenceEquals(w, hitBox)) hitIdx = lineTokens.Count;
                    lineTokens.Add(w);
                }
            }

            if (hitIdx < 0 || lineTokens.Count == 0) return hitBox;

            if (dictService != null && langCode == "ja")
            {
                // Flexible longest-match search supporting BOTH dictionary base words AND conjugated forms (e.g. 調べていました)
                int bestStart = -1, bestEnd = -1, bestLen = 0;
                int minStart = Math.Max(0, hitIdx - 6);
                int maxEnd = Math.Min(lineTokens.Count - 1, hitIdx + 8);

                for (int s = minStart; s <= hitIdx; s++)
                {
                    string firstTok = CleanJapaneseWord(lineTokens[s].Text);
                    if (string.IsNullOrEmpty(firstTok)) continue;
                    // Skip leading standalone Japanese particles when starting a multi-token match
                    if (s < hitIdx && IsLeadingParticle(firstTok)) continue;

                    StringBuilder sb = new StringBuilder();
                    for (int e = s; e <= maxEnd; e++)
                    {
                        string tok = CleanJapaneseWord(lineTokens[e].Text);
                        if (string.IsNullOrEmpty(tok) || IsCjkPunctuation(lineTokens[e].Text)) break;
                        sb.Append(tok);
                        if (e >= hitIdx)
                        {
                            string cand = sb.ToString();
                            if (cand.Length > bestLen && dictService.HasLocalOrDeinflectedJaEntry(cand))
                            {
                                bestLen = cand.Length;
                                bestStart = s;
                                bestEnd = e;
                            }
                        }
                    }
                }

                if (bestStart >= 0 && bestEnd >= bestStart)
                {
                    return MergeTokenRange(lineTokens, bestStart, bestEnd);
                }
            }

            int maxChars = langCode == "zh" ? 4 : 8;
            int start = hitIdx;
            int end = hitIdx;
            int totalChars = CleanJapaneseWord(lineTokens[hitIdx].Text).Length;

            while (start > 0 && totalChars < maxChars)
            {
                OcrWordBox prev = lineTokens[start - 1];
                OcrWordBox cur = lineTokens[start];
                string prevClean = CleanJapaneseWord(prev.Text);
                if (string.IsNullOrEmpty(prevClean) || IsCjkPunctuation(prev.Text)) break;
                if (cur.Bounds.Left - prev.Bounds.Right > Math.Max(16, cur.Bounds.Height)) break;
                if (totalChars + prevClean.Length > maxChars) break;
                start--;
                totalChars += prevClean.Length;
            }

            while (end < lineTokens.Count - 1 && totalChars < maxChars)
            {
                OcrWordBox cur = lineTokens[end];
                OcrWordBox next = lineTokens[end + 1];
                string nextClean = CleanJapaneseWord(next.Text);
                if (string.IsNullOrEmpty(nextClean) || IsCjkPunctuation(next.Text)) break;
                if (next.Bounds.Left - cur.Bounds.Right > Math.Max(16, cur.Bounds.Height)) break;
                if (totalChars + nextClean.Length > maxChars) break;
                end++;
                totalChars += nextClean.Length;
            }

            return MergeTokenRange(lineTokens, start, end);
        }

        private static OcrWordBox MergeTokenRange(List<OcrWordBox> tokens, int start, int end)
        {
            StringBuilder sb = new StringBuilder();
            Rectangle union = tokens[start].Bounds;
            for (int i = start; i <= end; i++)
            {
                sb.Append(CleanJapaneseWord(tokens[i].Text));
                union = Rectangle.Union(union, tokens[i].Bounds);
            }
            OcrWordBox merged = new OcrWordBox();
            merged.Text = sb.ToString();
            merged.Bounds = union;
            merged.LineText = tokens[start].LineText;
            merged.LineIndex = tokens[start].LineIndex;
            merged.WordIndexInLine = tokens[start].WordIndexInLine;
            return merged;
        }

        public static bool IsPureEnglishWord(string word)
        {
            if (string.IsNullOrEmpty(word) || word.Length < 2) return false;
            return EnglishWordRegex.IsMatch(word);
        }

        public static bool IsKanaChar(char ch)
        {
            return (ch >= 0x3040 && ch <= 0x309F) ||
                   (ch >= 0x30A0 && ch <= 0x30FF) ||
                   (ch >= 0xFF66 && ch <= 0xFF9F);
        }

        public static bool IsKanjiChar(char ch)
        {
            return (ch >= 0x4E00 && ch <= 0x9FFF) || (ch >= 0x3400 && ch <= 0x4DBF);
        }

        public static bool ContainsJapaneseChar(string text)
        {
            return ContainsCjkOrKanaChar(text);
        }

        public static bool ContainsCjkOrKanaChar(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                if (IsKanaChar(text[i]) || IsKanjiChar(text[i])) return true;
            }
            return false;
        }

        private static bool IsLeadingParticle(string tok)
        {
            if (tok.Length != 1) return false;
            return "はがをにでとのへもや".IndexOf(tok[0]) >= 0;
        }

        private static bool IsCjkPunctuation(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return true;
            const string puncts = "、，。！？；：“”‘’「」『』・（）()【】《》…ー―.,!?;:\"' ";
            for (int i = 0; i < text.Length; i++)
            {
                if (puncts.IndexOf(text[i]) < 0) return false;
            }
            return true;
        }

        public static string CleanJapaneseWord(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (IsKanaChar(ch) || IsKanjiChar(ch) || ch == 'ー' || ch == '々') sb.Append(ch);
            }
            return sb.ToString();
        }

        public static string CleanLookupWord(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string trimmed = raw.Trim();
            int start = 0;
            int end = trimmed.Length - 1;
            while (start <= end && !IsWordBoundaryChar(trimmed[start])) start++;
            while (end >= start && !IsWordBoundaryChar(trimmed[end])) end--;
            if (start > end) return "";
            string cleaned = trimmed.Substring(start, end - start + 1);
            if (cleaned.EndsWith("'s", StringComparison.OrdinalIgnoreCase) ||
                cleaned.EndsWith("’s", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - 2);
            }
            return cleaned;
        }

        private static bool IsWordBoundaryChar(char ch)
        {
            return (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z');
        }

        internal static string CleanEnglishLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            return Regex.Replace(text.Trim(), "\\s+", " ");
        }

        internal static string CleanCjkLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string compact = Regex.Replace(text.Trim(), "(?<=[\\u3000-\\u9FFF\\uFF00-\\uFFEF])\\s+(?=[\\u3000-\\u9FFF\\uFF00-\\uFFEF])", "");
            return Regex.Replace(compact, "\\s+", " ");
        }

        internal static string NormalizeEnglishParagraph(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string joined = Regex.Replace(text, "-\\s+", "");
            joined = Regex.Replace(joined, "\\s+", " ").Trim();
            return joined;
        }
    }
}
