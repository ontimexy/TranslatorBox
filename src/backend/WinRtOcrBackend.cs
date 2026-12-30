using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace GameTranslator
{
    /// <summary>
    /// Pure .NET interface decoupling OcrService from Windows 10/11 WinRT types.
    /// Ensures zero TypeLoadException/FileNotFoundException on Windows 7 / Windows 8 / 8.1!
    /// </summary>
    public interface ISystemOcrBackend
    {
        string EnglishLanguageTag { get; }
        string JapaneseLanguageTag { get; }
        string ChineseLanguageTag { get; }

        void RefreshEngines();
        bool HasEngineFor(string langCode);
        Task<OcrScanResult> RecognizeBitmapAsync(Bitmap bitmap, System.Drawing.Point originOffset, int scaleFactor, int borderPadPx, string langCode);
    }

    /// <summary>
    /// Isolated Windows 10/11 WinRT OCR implementation.
    /// Only JIT-compiled and instantiated when NativeMethods.IsWindows10OrGreater() is true.
    /// </summary>
    public sealed class WinRtOcrBackend : ISystemOcrBackend
    {
        private OcrEngine _enEngine;
        private OcrEngine _jaEngine;
        private OcrEngine _zhEngine;

        public string EnglishLanguageTag { get; private set; }
        public string JapaneseLanguageTag { get; private set; }
        public string ChineseLanguageTag { get; private set; }

        public WinRtOcrBackend()
        {
            RefreshEngines();
        }

        public void RefreshEngines()
        {
            EnglishLanguageTag = "";
            JapaneseLanguageTag = "";
            ChineseLanguageTag = "";
            _enEngine = TryCreateEngineForPrefix("en-US", "en", delegate(string tag) { EnglishLanguageTag = tag; });
            _jaEngine = TryCreateEngineForPrefix("ja-JP", "ja", delegate(string tag) { JapaneseLanguageTag = tag; });
            _zhEngine = TryCreateEngineForPrefix("zh-Hans-CN", "zh", delegate(string tag) { ChineseLanguageTag = tag; });
        }

        public bool HasEngineFor(string langCode)
        {
            return GetEngineFor(langCode) != null;
        }

        private OcrEngine GetEngineFor(string langCode)
        {
            if (string.Equals(langCode, "ja", StringComparison.OrdinalIgnoreCase)) return _jaEngine;
            if (string.Equals(langCode, "zh", StringComparison.OrdinalIgnoreCase)) return _zhEngine;
            return _enEngine;
        }

        private static OcrEngine TryCreateEngineForPrefix(string preferredTag, string prefix, Action<string> onTagFound)
        {
            try
            {
                Language pref = new Language(preferredTag);
                if (OcrEngine.IsLanguageSupported(pref))
                {
                    OcrEngine eng = OcrEngine.TryCreateFromLanguage(pref);
                    if (eng != null)
                    {
                        onTagFound(preferredTag);
                        return eng;
                    }
                }
            }
            catch { }

            try
            {
                IReadOnlyList<Language> langs = OcrEngine.AvailableRecognizerLanguages;
                for (int i = 0; i < langs.Count; i++)
                {
                    if (langs[i].LanguageTag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        OcrEngine eng = OcrEngine.TryCreateFromLanguage(langs[i]);
                        if (eng != null)
                        {
                            onTagFound(langs[i].LanguageTag);
                            return eng;
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        private static SoftwareBitmap CreateSoftwareBitmapFast(Bitmap bitmap)
        {
            int width = bitmap.Width;
            int height = bitmap.Height;
            int byteCount = width * height * 4;
            byte[] pixels = new byte[byteCount];

            BitmapData data = bitmap.LockBits(
                new Rectangle(0, 0, width, height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppPArgb
            );
            try
            {
                int rowBytes = width * 4;
                if (data.Stride == rowBytes)
                {
                    Marshal.Copy(data.Scan0, pixels, 0, byteCount);
                }
                else
                {
                    for (int y = 0; y < height; y++)
                    {
                        IntPtr rowPtr = new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride);
                        Marshal.Copy(rowPtr, pixels, y * rowBytes, rowBytes);
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            IBuffer buffer;
            using (DataWriter writer = new DataWriter())
            {
                writer.WriteBytes(pixels);
                buffer = writer.DetachBuffer();
            }

            return SoftwareBitmap.CreateCopyFromBuffer(
                buffer,
                BitmapPixelFormat.Bgra8,
                width,
                height,
                BitmapAlphaMode.Premultiplied
            );
        }

        public async Task<OcrScanResult> RecognizeBitmapAsync(Bitmap bitmap, System.Drawing.Point originOffset, int scaleFactor, int borderPadPx, string langCode)
        {
            string normLang = AppConfig.NormalizeLang(langCode, "en");
            bool isCjk = (normLang == "ja" || normLang == "zh");

            OcrScanResult result = new OcrScanResult();
            result.LanguageCode = normLang;

            OcrEngine engine = GetEngineFor(normLang);
            if (engine == null || bitmap == null) return result;
            if (scaleFactor < 1) scaleFactor = 1;

            using (SoftwareBitmap softBmp = CreateSoftwareBitmapFast(bitmap))
            {
                OcrResult ocrResult = await WaitWinRtAsync<OcrResult>(engine.RecognizeAsync(softBmp)).ConfigureAwait(false);
                if (ocrResult == null || ocrResult.Lines == null) return result;

                StringBuilder fullTextBuilder = new StringBuilder();
                int englishLetterCount = 0;
                int cjkKanjiCount = 0;
                int kanaCount = 0;
                int englishWordCount = 0;
                int cjkTokenCount = 0;

                for (int l = 0; l < ocrResult.Lines.Count; l++)
                {
                    OcrLine line = ocrResult.Lines[l];
                    string lineText = isCjk ? OcrService.CleanCjkLine(line.Text) : OcrService.CleanEnglishLine(line.Text);
                    if (string.IsNullOrWhiteSpace(lineText)) continue;

                    result.Lines.Add(lineText);
                    if (fullTextBuilder.Length > 0)
                    {
                        fullTextBuilder.Append(isCjk ? "\n" : " ");
                    }
                    fullTextBuilder.Append(lineText);

                    for (int w = 0; w < line.Words.Count; w++)
                    {
                        OcrWord word = line.Words[w];
                        string rawText = word.Text != null ? word.Text.Trim() : "";
                        if (string.IsNullOrEmpty(rawText)) continue;

                        Windows.Foundation.Rect r = word.BoundingRect;
                        Rectangle screenRect = new Rectangle(
                            originOffset.X + (int)Math.Floor((r.X - borderPadPx) / scaleFactor),
                            originOffset.Y + (int)Math.Floor((r.Y - borderPadPx) / scaleFactor),
                            Math.Max(1, (int)Math.Ceiling(r.Width / scaleFactor)),
                            Math.Max(1, (int)Math.Ceiling(r.Height / scaleFactor))
                        );

                        OcrWordBox box = new OcrWordBox();
                        box.Text = rawText;
                        box.Bounds = screenRect;
                        box.LineText = lineText;
                        box.LineIndex = l;
                        box.WordIndexInLine = w;
                        result.Words.Add(box);

                        if (normLang == "en")
                        {
                            string cleanedWord = OcrService.CleanLookupWord(rawText);
                            if (OcrService.IsPureEnglishWord(cleanedWord))
                            {
                                englishWordCount++;
                            }
                        }
                        else if (OcrService.ContainsCjkOrKanaChar(rawText))
                        {
                            cjkTokenCount++;
                        }

                        for (int c = 0; c < rawText.Length; c++)
                        {
                            char ch = rawText[c];
                            if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) englishLetterCount++;
                            else if (OcrService.IsKanaChar(ch)) kanaCount++;
                            else if (OcrService.IsKanjiChar(ch)) cjkKanjiCount++;
                        }
                    }
                }

                result.FullText = isCjk ? fullTextBuilder.ToString().Trim() : OcrService.NormalizeEnglishParagraph(fullTextBuilder.ToString());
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

            return result;
        }

        private static Task<T> WaitWinRtAsync<T>(IAsyncOperation<T> op)
        {
            TaskCompletionSource<T> tcs = new TaskCompletionSource<T>();
            op.Completed = delegate(IAsyncOperation<T> asyncInfo, AsyncStatus status)
            {
                try
                {
                    if (status == AsyncStatus.Completed) tcs.TrySetResult(asyncInfo.GetResults());
                    else if (status == AsyncStatus.Canceled) tcs.TrySetCanceled();
                    else tcs.TrySetException(asyncInfo.ErrorCode ?? new Exception("WinRT OCR async failed: " + status));
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            };
            return tcs.Task;
        }
    }
}
