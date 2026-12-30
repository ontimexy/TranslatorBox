using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GameTranslator
{
    /// <summary>
    /// Built-in zero-dependency RapidOCR native C++/ONNX backend engine (lazy-loaded + auto-idle-unloaded).
    /// - 0 MB RAM and 0% CPU when Windows OCR handles everything
    /// - Automatically kicks in when Windows OCR is missing (e.g. Japanese pack not installed on user's PC)
    ///   or when Windows OCR struggles (vertical Japanese, stylized game fonts, noisy backgrounds)
    /// - Automatically terminates worker after 90s of inactivity to keep game memory footprint minimal.
    /// </summary>
    public sealed class RapidOcrEngine : IDisposable
    {
        private readonly string _engineDir;
        private readonly string _exePath;
        private readonly string _modelsDir;

        private readonly object _workerLock = new object();
        private Process _workerProc;
        private StreamWriter _workerIn;
        private StreamReader _workerOut;
        private string _activeProfile = "";
        private DateTime _lastUsedUtc = DateTime.MinValue;
        private readonly Timer _idleTimer;
        private bool _disposed;

        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        public RapidOcrEngine()
        {
            _engineDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ocr_engine");
            _exePath = Path.Combine(_engineDir, "RapidOCR-json.exe");
            _modelsDir = Path.Combine(_engineDir, "models");
            _json.MaxJsonLength = 8 * 1024 * 1024;

            _idleTimer = new Timer(OnIdleCheck, null, 30000, 30000);
        }

        public bool IsEnginePresent
        {
            get { return File.Exists(_exePath) && Directory.Exists(_modelsDir); }
        }

        public bool IsLanguageSupported(string langCode)
        {
            if (!IsEnginePresent) return false;
            string recFile, keysFile;
            ResolveModelFiles(langCode, out recFile, out keysFile);
            string detPath = Path.Combine(_modelsDir, "ch_PP-OCRv4_det_infer.onnx");
            string clsPath = Path.Combine(_modelsDir, "ch_ppocr_mobile_v2.0_cls_infer.onnx");
            return File.Exists(detPath) &&
                   File.Exists(clsPath) &&
                   File.Exists(Path.Combine(_modelsDir, recFile)) &&
                   File.Exists(Path.Combine(_modelsDir, keysFile));
        }

        private string ResolveProfileKey(string langCode)
        {
            string norm = AppConfig.NormalizeLang(langCode, "en");
            if (norm == "ja") return "ja";
            if (norm == "en" && File.Exists(Path.Combine(_modelsDir, "rec_en_PP-OCRv3_infer.onnx"))) return "en";
            return "zh";
        }

        private void ResolveModelFiles(string langCode, out string recFile, out string keysFile)
        {
            string profile = ResolveProfileKey(langCode);
            if (profile == "ja")
            {
                recFile = "rec_japan_PP-OCRv3_infer.onnx";
                keysFile = "dict_japan.txt";
            }
            else if (profile == "en")
            {
                recFile = "rec_en_PP-OCRv3_infer.onnx";
                keysFile = "dict_en.txt";
            }
            else
            {
                recFile = "rec_ch_PP-OCRv4_infer.onnx";
                keysFile = "dict_chinese.txt";
            }
        }

        private void OnIdleCheck(object state)
        {
            if (_disposed) return;
            lock (_workerLock)
            {
                if (_workerProc != null && (DateTime.UtcNow - _lastUsedUtc).TotalSeconds > 90.0)
                {
                    ShutdownWorkerLocked();
                }
            }
        }

        private bool EnsureWorkerReadyLocked(string langCode)
        {
            if (_disposed || !IsLanguageSupported(langCode)) return false;

            string profile = ResolveProfileKey(langCode);
            string recFile, keysFile;
            ResolveModelFiles(langCode, out recFile, out keysFile);

            if (_workerProc != null && !_workerProc.HasExited && string.Equals(_activeProfile, profile, StringComparison.Ordinal))
            {
                _lastUsedUtc = DateTime.UtcNow;
                return true;
            }

            ShutdownWorkerLocked();

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = _exePath;
                psi.Arguments = string.Format(
                    "--models=\"{0}\" --det=ch_PP-OCRv4_det_infer.onnx --cls=ch_ppocr_mobile_v2.0_cls_infer.onnx --rec={1} --keys={2} --ensureAscii=1",
                    _modelsDir, recFile, keysFile
                );
                psi.WorkingDirectory = _engineDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                Process proc = Process.Start(psi);
                if (proc == null) return false;

                // Drain stderr asynchronously so buffer can never deadlock
                proc.BeginErrorReadLine();

                // Wait for "OCR init completed." banner (with 8s timeout)
                bool ready = false;
                DateTime deadline = DateTime.UtcNow.AddSeconds(8.0);
                while (DateTime.UtcNow < deadline && !proc.HasExited)
                {
                    Task<string> readTask = proc.StandardOutput.ReadLineAsync();
                    if (!readTask.Wait(1500)) continue;
                    string line = readTask.Result;
                    if (line == null) break;
                    if (line.IndexOf("OCR init completed", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ready = true;
                        break;
                    }
                }

                if (!ready || proc.HasExited)
                {
                    try { if (!proc.HasExited) proc.Kill(); } catch { }
                    try { proc.Dispose(); } catch { }
                    return false;
                }

                _workerProc = proc;
                _workerIn = new StreamWriter(proc.StandardInput.BaseStream, new UTF8Encoding(false));
                _workerIn.AutoFlush = true;
                _workerOut = proc.StandardOutput;
                _activeProfile = profile;
                _lastUsedUtc = DateTime.UtcNow;
                return true;
            }
            catch
            {
                ShutdownWorkerLocked();
                return false;
            }
        }

        private void ShutdownWorkerLocked()
        {
            try { if (_workerIn != null) _workerIn.Dispose(); } catch { }
            try
            {
                if (_workerProc != null)
                {
                    if (!_workerProc.HasExited) _workerProc.Kill();
                    _workerProc.Dispose();
                }
            }
            catch { }
            _workerIn = null;
            _workerOut = null;
            _workerProc = null;
            _activeProfile = "";
        }

        public Task<OcrScanResult> RecognizeBitmapAsync(Bitmap bitmap, Point originOffset, int scaleFactor, int borderPadPx, string langCode)
        {
            return Task.Run(delegate
            {
                return RecognizeBitmapSync(bitmap, originOffset, scaleFactor, borderPadPx, langCode);
            });
        }

        private OcrScanResult RecognizeBitmapSync(Bitmap bitmap, Point originOffset, int scaleFactor, int borderPadPx, string langCode)
        {
            string normLang = AppConfig.NormalizeLang(langCode, "en");
            OcrScanResult result = new OcrScanResult();
            result.LanguageCode = normLang;
            result.WinningPassName = "内置RapidOCR";

            if (_disposed || bitmap == null || !IsLanguageSupported(normLang)) return result;
            if (scaleFactor < 1) scaleFactor = 1;

            string base64Png;
            try
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    bitmap.Save(ms, ImageFormat.Png);
                    base64Png = Convert.ToBase64String(ms.ToArray());
                }
            }
            catch
            {
                return result;
            }

            string responseLine = null;
            lock (_workerLock)
            {
                if (!EnsureWorkerReadyLocked(normLang)) return result;

                try
                {
                    string req = "{\"image_base64\":\"" + base64Png + "\"}";
                    _workerIn.WriteLine(req);
                    Task<string> readTask = _workerOut.ReadLineAsync();
                    if (readTask.Wait(6000))
                    {
                        responseLine = readTask.Result;
                    }
                    else
                    {
                        ShutdownWorkerLocked();
                    }
                    _lastUsedUtc = DateTime.UtcNow;
                }
                catch
                {
                    ShutdownWorkerLocked();
                    return result;
                }
            }

            if (string.IsNullOrWhiteSpace(responseLine)) return result;

            return ParseRapidOcrJson(responseLine, originOffset, scaleFactor, borderPadPx, normLang);
        }

        private OcrScanResult ParseRapidOcrJson(string jsonLine, Point originOffset, int scaleFactor, int borderPadPx, string normLang)
        {
            bool isCjk = (normLang == "ja" || normLang == "zh");
            OcrScanResult result = new OcrScanResult();
            result.LanguageCode = normLang;
            result.WinningPassName = "内置RapidOCR";

            try
            {
                Dictionary<string, object> root = _json.DeserializeObject(jsonLine) as Dictionary<string, object>;
                if (root == null || !root.ContainsKey("code")) return result;
                int code = Convert.ToInt32(root["code"]);
                if (code != 100 || !root.ContainsKey("data")) return result;

                object[] items = root["data"] as object[];
                if (items == null || items.Length == 0) return result;

                StringBuilder fullTextBuilder = new StringBuilder();
                int englishLetterCount = 0;
                int cjkKanjiCount = 0;
                int kanaCount = 0;
                int englishWordCount = 0;
                int cjkTokenCount = 0;

                for (int i = 0; i < items.Length; i++)
                {
                    Dictionary<string, object> item = items[i] as Dictionary<string, object>;
                    if (item == null || !item.ContainsKey("text")) continue;

                    string rawLine = Convert.ToString(item["text"]);
                    if (string.IsNullOrWhiteSpace(rawLine)) continue;
                    rawLine = rawLine.Trim();

                    double score = item.ContainsKey("score") ? Convert.ToDouble(item["score"]) : 0.9;
                    if (score < 0.35) continue; // Filter low-confidence background noise

                    Rectangle lineScreenRect = ParseBoxToScreenRect(item.ContainsKey("box") ? item["box"] : null, originOffset, scaleFactor, borderPadPx);

                    result.Lines.Add(rawLine);
                    if (fullTextBuilder.Length > 0)
                    {
                        fullTextBuilder.Append(isCjk ? "\n" : " ");
                    }
                    fullTextBuilder.Append(rawLine);

                    // Slice line box into word/character boxes so hover word lookup works seamlessly too!
                    if (isCjk)
                    {
                        bool isVertical = lineScreenRect.Height > lineScreenRect.Width * 1.45 && rawLine.Length >= 2;
                        int len = rawLine.Length;
                        for (int c = 0; c < len; c++)
                        {
                            string chStr = rawLine[c].ToString();
                            Rectangle chRect;
                            if (isVertical)
                            {
                                int cy = lineScreenRect.Top + (int)Math.Floor((double)c * lineScreenRect.Height / len);
                                int chH = Math.Max(1, (int)Math.Ceiling((double)lineScreenRect.Height / len));
                                chRect = new Rectangle(lineScreenRect.Left, cy, lineScreenRect.Width, chH);
                            }
                            else
                            {
                                int cx = lineScreenRect.Left + (int)Math.Floor((double)c * lineScreenRect.Width / len);
                                int chW = Math.Max(1, (int)Math.Ceiling((double)lineScreenRect.Width / len));
                                chRect = new Rectangle(cx, lineScreenRect.Top, chW, lineScreenRect.Height);
                            }

                            OcrWordBox wb = new OcrWordBox();
                            wb.Text = chStr;
                            wb.Bounds = chRect;
                            wb.LineText = rawLine;
                            wb.LineIndex = i;
                            wb.WordIndexInLine = c;
                            result.Words.Add(wb);

                            char ch = rawLine[c];
                            if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) englishLetterCount++;
                            else if (OcrService.IsKanaChar(ch)) { kanaCount++; cjkTokenCount++; }
                            else if (OcrService.IsKanjiChar(ch)) { cjkKanjiCount++; cjkTokenCount++; }
                        }
                    }
                    else
                    {
                        string[] tokens = rawLine.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        int totalChars = Math.Max(1, rawLine.Length);
                        int cursorPos = 0;
                        for (int w = 0; w < tokens.Length; w++)
                        {
                            string tok = tokens[w];
                            int idx = rawLine.IndexOf(tok, cursorPos, StringComparison.Ordinal);
                            if (idx < 0) idx = cursorPos;
                            cursorPos = idx + tok.Length;

                            int wx = lineScreenRect.Left + (int)Math.Floor((double)idx * lineScreenRect.Width / totalChars);
                            int ww = Math.Max(1, (int)Math.Ceiling((double)tok.Length * lineScreenRect.Width / totalChars));

                            OcrWordBox wb = new OcrWordBox();
                            wb.Text = tok;
                            wb.Bounds = new Rectangle(wx, lineScreenRect.Top, ww, lineScreenRect.Height);
                            wb.LineText = rawLine;
                            wb.LineIndex = i;
                            wb.WordIndexInLine = w;
                            result.Words.Add(wb);

                            string cleanEn = OcrService.CleanLookupWord(tok);
                            if (OcrService.IsPureEnglishWord(cleanEn)) englishWordCount++;

                            for (int c = 0; c < tok.Length; c++)
                            {
                                char ch = tok[c];
                                if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) englishLetterCount++;
                                else if (OcrService.IsKanaChar(ch)) kanaCount++;
                                else if (OcrService.IsKanjiChar(ch)) cjkKanjiCount++;
                            }
                        }
                    }
                }

                result.FullText = fullTextBuilder.ToString().Trim();
                result.EnglishWordCount = englishWordCount;
                result.JapaneseKanaCount = kanaCount;
                result.ChineseCharCount = cjkKanjiCount;

                int alphaTotal = englishLetterCount + cjkKanjiCount + kanaCount;
                result.TotalCharCount = alphaTotal;
                result.EnglishRatio = alphaTotal > 0 ? ((double)englishLetterCount / alphaTotal) : 0.0;
                result.IsEnglishLikely = (englishWordCount >= 4 && result.EnglishRatio >= 0.35);
                result.IsJapaneseLikely = (kanaCount >= 2);
                result.IsChineseLikely = (cjkKanjiCount >= 3 && kanaCount == 0);

                if (normLang == "ja") result.IsSourceLanguageLikely = result.IsJapaneseLikely;
                else if (normLang == "zh") result.IsSourceLanguageLikely = result.IsChineseLikely;
                else result.IsSourceLanguageLikely = result.IsEnglishLikely;

                result.TargetWordCount = isCjk ? cjkTokenCount : englishWordCount;
                result.ScannedAt = DateTime.UtcNow;
            }
            catch { }

            return result;
        }

        private static Rectangle ParseBoxToScreenRect(object boxObj, Point originOffset, int scaleFactor, int borderPadPx)
        {
            object[] pts = boxObj as object[];
            if (pts == null || pts.Length < 4) return new Rectangle(originOffset.X, originOffset.Y, 1, 1);

            double minX = double.MaxValue, minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;
            for (int p = 0; p < pts.Length; p++)
            {
                object[] pair = pts[p] as object[];
                if (pair == null || pair.Length < 2) continue;
                double px = Convert.ToDouble(pair[0]);
                double py = Convert.ToDouble(pair[1]);
                if (px < minX) minX = px;
                if (py < minY) minY = py;
                if (px > maxX) maxX = px;
                if (py > maxY) maxY = py;
            }
            if (minX >= maxX || minY >= maxY) return new Rectangle(originOffset.X, originOffset.Y, 1, 1);

            int sx = originOffset.X + (int)Math.Floor((minX - borderPadPx) / scaleFactor);
            int sy = originOffset.Y + (int)Math.Floor((minY - borderPadPx) / scaleFactor);
            int sw = Math.Max(1, (int)Math.Ceiling((maxX - minX) / scaleFactor));
            int sh = Math.Max(1, (int)Math.Ceiling((maxY - minY) / scaleFactor));
            return new Rectangle(sx, sy, sw, sh);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _idleTimer.Dispose(); } catch { }
            lock (_workerLock)
            {
                ShutdownWorkerLocked();
            }
        }
    }
}
