using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameTranslator
{
    public static class ScreenCapture
    {
        public static Rectangle GetVirtualScreenBounds()
        {
            return SystemInformation.VirtualScreen;
        }

        public static Rectangle ClampToVirtualScreen(Rectangle rect)
        {
            Rectangle vs = GetVirtualScreenBounds();
            return Rectangle.Intersect(rect, vs);
        }

        public static Bitmap CaptureRegion(Rectangle region)
        {
            Rectangle clamped = ClampToVirtualScreen(region);
            if (clamped.Width <= 1 || clamped.Height <= 1) return null;

            Bitmap bmp = new Bitmap(clamped.Width, clamped.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(clamped.Left, clamped.Top, 0, 0, clamped.Size, CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }

        public static Bitmap CaptureFullScreen(out Rectangle screenBounds)
        {
            screenBounds = GetVirtualScreenBounds();
            return CaptureRegion(screenBounds);
        }

        public static Bitmap PreprocessForOcr(Bitmap source, int scaleFactor)
        {
            return PreprocessForOcr(source, scaleFactor, 0);
        }

        /// <summary>
        /// Pass 1: High-clarity bicubic/bilinear upscale with edge-matched quiet border padding.
        /// </summary>
        public static Bitmap PreprocessForOcr(Bitmap source, int scaleFactor, int borderPadPx)
        {
            if (source == null) return null;
            if (scaleFactor < 1) scaleFactor = 1;
            if (borderPadPx < 0) borderPadPx = 0;

            int scaledW = source.Width * scaleFactor;
            int scaledH = source.Height * scaleFactor;
            if (scaledW > 3840 || scaledH > 3840)
            {
                scaleFactor = 1;
                scaledW = source.Width;
                scaledH = source.Height;
            }

            int totalW = scaledW + borderPadPx * 2;
            int totalH = scaledH + borderPadPx * 2;
            Color bgColor = borderPadPx > 0 ? SampleEdgeBackgroundColor(source) : Color.Transparent;

            Bitmap result = new Bitmap(totalW, totalH, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                if (borderPadPx > 0) g.Clear(bgColor);
                g.InterpolationMode = scaleFactor > 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(source, new Rectangle(borderPadPx, borderPadPx, scaledW, scaledH), new Rectangle(0, 0, source.Width, source.Height), GraphicsUnit.Pixel);
            }
            return result;
        }

        /// <summary>
        /// Pass 2 (Game UI Enhancement):
        /// Converts to luminance, detects dark-background light-text polarity and inverts to clean black-on-white,
        /// applies percentile contrast stretching + fast 3x3 sharpening to clarify anti-aliased/glowing game fonts.
        /// </summary>
        public static Bitmap CreateContrastEnhancedForOcr(Bitmap upscaledPadded)
        {
            if (upscaledPadded == null) return null;
            int w = upscaledPadded.Width;
            int h = upscaledPadded.Height;
            byte[] gray = ExtractLuminanceBuffer(upscaledPadded);

            // Compute histogram & average border luminance to detect dark-background light-text
            int[] hist = new int[256];
            for (int i = 0; i < gray.Length; i++) hist[gray[i]]++;

            double borderMean = ComputeBorderMeanLuminance(gray, w, h);
            bool invertDarkBg = (borderMean < 122.0);

            // 2% - 98% percentile contrast stretch
            int total = gray.Length;
            int lowTarget = Math.Max(1, (int)(total * 0.02));
            int highTarget = Math.Max(lowTarget + 1, (int)(total * 0.98));
            int acc = 0, pLow = 0, pHigh = 255;
            for (int i = 0; i < 256; i++)
            {
                acc += hist[i];
                if (acc >= lowTarget) { pLow = i; break; }
            }
            acc = 0;
            for (int i = 0; i < 256; i++)
            {
                acc += hist[i];
                if (acc >= highTarget) { pHigh = i; break; }
            }
            int span = Math.Max(16, pHigh - pLow);

            byte[] stretched = new byte[total];
            for (int i = 0; i < total; i++)
            {
                int v = (gray[i] - pLow) * 255 / span;
                if (v < 0) v = 0;
                else if (v > 255) v = 255;
                if (invertDarkBg) v = 255 - v;
                stretched[i] = (byte)v;
            }

            // Mild unsharp mask (5*center - 4-neighbors) for crisp stroke edges
            byte[] sharpened = new byte[total];
            Buffer.BlockCopy(stretched, 0, sharpened, 0, total);
            for (int y = 1; y < h - 1; y++)
            {
                int row = y * w;
                for (int x = 1; x < w - 1; x++)
                {
                    int idx = row + x;
                    int val = 5 * stretched[idx] - stretched[idx - 1] - stretched[idx + 1] - stretched[idx - w] - stretched[idx + w];
                    if (val < 0) val = 0;
                    else if (val > 255) val = 255;
                    sharpened[idx] = (byte)val;
                }
            }

            return BuildGrayscaleBitmap(sharpened, w, h);
        }

        /// <summary>
        /// Pass 3 (Bradley Integral-Image Local Adaptive Thresholding):
        /// Computes O(W*H) 2D summed-area table so every pixel adapts to its local neighborhood luminance.
        /// Far superior to global Otsu on uneven/gradient backgrounds, parchment vignettes, and translucent game HUDs!
        /// </summary>
        public static Bitmap CreateOtsuBinarizedForOcr(Bitmap upscaledPadded)
        {
            if (upscaledPadded == null) return null;
            int w = upscaledPadded.Width;
            int h = upscaledPadded.Height;
            byte[] gray = ExtractLuminanceBuffer(upscaledPadded);

            double borderMean = ComputeBorderMeanLuminance(gray, w, h);
            bool darkBg = (borderMean < 126.0);

            // Build 2D integral image (size (w+1) x (h+1)) in O(W*H)
            int iw = w + 1;
            long[] integral = new long[iw * (h + 1)];
            for (int y = 0; y < h; y++)
            {
                long rowSum = 0;
                int srcRow = y * w;
                int dstRow = (y + 1) * iw;
                int prevRow = y * iw;
                for (int x = 0; x < w; x++)
                {
                    rowSum += gray[srcRow + x];
                    integral[dstRow + x + 1] = integral[prevRow + x + 1] + rowSum;
                }
            }

            // Adaptive local window radius proportional to text height (~1/6 of min dim, clamped 9..28px)
            int radius = Math.Max(9, Math.Min(28, Math.Min(w, h) / 6));
            byte[] bin = new byte[gray.Length];

            for (int y = 0; y < h; y++)
            {
                int y1 = Math.Max(0, y - radius);
                int y2 = Math.Min(h - 1, y + radius);
                int rowOffset = y * w;
                int r1 = y1 * iw;
                int r2 = (y2 + 1) * iw;

                for (int x = 0; x < w; x++)
                {
                    int x1 = Math.Max(0, x - radius);
                    int x2 = Math.Min(w - 1, x + radius);
                    int area = (x2 - x1 + 1) * (y2 - y1 + 1);
                    long sum = integral[r2 + x2 + 1] - integral[r1 + x2 + 1] - integral[r2 + x1] + integral[r1 + x1];
                    double localMean = (double)sum / area;
                    byte px = gray[rowOffset + x];

                    // Require clear local contrast margin (+10% for bright-on-dark, -10% for dark-on-light)
                    bool isInk = darkBg
                        ? (px > localMean * 1.12 + 6.0)
                        : (px < localMean * 0.88 - 6.0);
                    bin[rowOffset + x] = isInk ? (byte)0 : (byte)255; // Always black ink on white paper
                }
            }

            return BuildGrayscaleBitmap(bin, w, h);
        }

        public static bool IsDarkBackground(Bitmap bmp)
        {
            if (bmp == null || bmp.Width < 2 || bmp.Height < 2) return false;
            try
            {
                int w = bmp.Width;
                int h = bmp.Height;
                int mx = w / 2;
                int my = h / 2;
                Color[] pts = new Color[]
                {
                    bmp.GetPixel(0, 0),
                    bmp.GetPixel(w - 1, 0),
                    bmp.GetPixel(0, h - 1),
                    bmp.GetPixel(w - 1, h - 1),
                    bmp.GetPixel(mx, 0),
                    bmp.GetPixel(mx, h - 1),
                    bmp.GetPixel(0, my),
                    bmp.GetPixel(w - 1, my)
                };
                double lumSum = 0.0;
                for (int i = 0; i < pts.Length; i++)
                {
                    lumSum += (pts[i].R * 30 + pts[i].G * 59 + pts[i].B * 11) / 100.0;
                }
                return (lumSum / pts.Length) < 126.0;
            }
            catch
            {
                return false;
            }
        }

        private static byte[] ExtractLuminanceBuffer(Bitmap bmp)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            byte[] raw = new byte[w * h * 4];
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int rowBytes = w * 4;
                if (data.Stride == rowBytes)
                {
                    Marshal.Copy(data.Scan0, raw, 0, raw.Length);
                }
                else
                {
                    for (int y = 0; y < h; y++)
                    {
                        Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), raw, y * rowBytes, rowBytes);
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }

            byte[] gray = new byte[w * h];
            for (int i = 0, p = 0; i < gray.Length; i++, p += 4)
            {
                // BGRA order
                gray[i] = (byte)((raw[p + 2] * 30 + raw[p + 1] * 59 + raw[p] * 11) / 100);
            }
            return gray;
        }

        private static double ComputeBorderMeanLuminance(byte[] gray, int w, int h)
        {
            long sum = 0;
            int count = 0;
            for (int x = 0; x < w; x++)
            {
                sum += gray[x];
                sum += gray[(h - 1) * w + x];
                count += 2;
            }
            for (int y = 1; y < h - 1; y++)
            {
                sum += gray[y * w];
                sum += gray[y * w + (w - 1)];
                count += 2;
            }
            return count > 0 ? ((double)sum / count) : 128.0;
        }

        private static int ComputeOtsuThreshold(int[] hist, int totalPixels)
        {
            double sumAll = 0;
            for (int t = 0; t < 256; t++) sumAll += t * hist[t];

            double sumB = 0;
            int wB = 0;
            double maxVar = -1.0;
            int bestT = 128;

            for (int t = 0; t < 256; t++)
            {
                wB += hist[t];
                if (wB == 0) continue;
                int wF = totalPixels - wB;
                if (wF == 0) break;

                sumB += t * hist[t];
                double mB = sumB / wB;
                double mF = (sumAll - sumB) / wF;
                double diff = mB - mF;
                double betweenVar = (double)wB * wF * diff * diff;
                if (betweenVar > maxVar)
                {
                    maxVar = betweenVar;
                    bestT = t;
                }
            }
            return bestT;
        }

        private static Bitmap BuildGrayscaleBitmap(byte[] gray, int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            byte[] bgra = new byte[w * h * 4];
            for (int i = 0, p = 0; i < gray.Length; i++, p += 4)
            {
                byte v = gray[i];
                bgra[p] = v;
                bgra[p + 1] = v;
                bgra[p + 2] = v;
                bgra[p + 3] = 255;
            }

            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int rowBytes = w * 4;
                if (data.Stride == rowBytes)
                {
                    Marshal.Copy(bgra, 0, data.Scan0, bgra.Length);
                }
                else
                {
                    for (int y = 0; y < h; y++)
                    {
                        Marshal.Copy(bgra, y * rowBytes, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), rowBytes);
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return bmp;
        }

        private static Color SampleEdgeBackgroundColor(Bitmap bmp)
        {
            try
            {
                int w = bmp.Width;
                int h = bmp.Height;
                if (w < 2 || h < 2) return Color.Black;

                Color c1 = bmp.GetPixel(0, 0);
                Color c2 = bmp.GetPixel(w - 1, 0);
                Color c3 = bmp.GetPixel(0, h - 1);
                Color c4 = bmp.GetPixel(w - 1, h - 1);

                return Color.FromArgb(255,
                    (c1.R + c2.R + c3.R + c4.R) / 4,
                    (c1.G + c2.G + c3.G + c4.G) / 4,
                    (c1.B + c2.B + c3.B + c4.B) / 4);
            }
            catch
            {
                return Color.Black;
            }
        }

        public static byte[] ComputeFingerprint(Bitmap bmp)
        {
            if (bmp == null || bmp.Width < 8 || bmp.Height < 8) return null;

            const int cols = 16;
            const int rows = 9;
            byte[] fp = new byte[cols * rows];
            int idx = 0;

            for (int r = 0; r < rows; r++)
            {
                int y = (int)((r + 0.5) * bmp.Height / rows);
                if (y >= bmp.Height) y = bmp.Height - 1;
                for (int c = 0; c < cols; c++)
                {
                    int x = (int)((c + 0.5) * bmp.Width / cols);
                    if (x >= bmp.Width) x = bmp.Width - 1;
                    Color px = bmp.GetPixel(x, y);
                    fp[idx++] = (byte)((px.R * 30 + px.G * 59 + px.B * 11) / 100);
                }
            }
            return fp;
        }

        public static double ComputeFingerprintDiff(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length || a.Length == 0) return 255.0;
            long total = 0;
            for (int i = 0; i < a.Length; i++) total += Math.Abs(a[i] - b[i]);
            return (double)total / a.Length;
        }
    }
}
