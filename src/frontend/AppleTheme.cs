using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace GameTranslator
{
    /// <summary>
    /// Apple-inspired tactile rounded-rectangle design system.
    /// - Dark Mode ("极简黑"): Deep obsidian monochrome with subtle midnight depth, silky top-lit cards & crisp high-contrast pills.
    /// - Light Mode ("极简白"): Luminous Pearl-to-Gemini iridescent soft gradient canvas, floating frosted-white cards with soft shadows, and sleek Gemini blue-violet active accents.
    /// Zero browser overhead (~0 KB extra RAM), pure hardware DWM + anti-aliased GDI+.
    /// </summary>
    public sealed class ApplePalette
    {
        public bool IsDark;

        // Canvas gradient stops (diagonal top-left -> mid -> bottom-right)
        public Color CanvasBg;
        public Color CanvasGradStart;
        public Color CanvasGradMid;
        public Color CanvasGradEnd;

        // Layered card surfaces (top -> bottom silky subtle gradient)
        public Color SidebarBg;
        public Color CardBg;
        public Color CardBgBottom;
        public Color SubCardBg;
        public Color SubCardBgBottom;
        public Color InputBg;
        public Color HoverBg;

        // Active / Primary pill fill (solid or gradient)
        public Color ActiveBg;
        public Color ActiveGradStart;
        public Color ActiveGradEnd;
        public bool UseGradientAccent;

        // Specular highlight, shadow & hairline borders
        public Color CardTopHighlight;
        public Color ShadowBaseColor;
        public Color WindowBorder;
        public Color CardBorder;
        public Color SubBorder;
        public Color Divider;
        public Color FocusBorder;

        // Typography
        public Color TextPrimary;
        public Color TextSecondary;
        public Color TextMuted;
        public Color TextOnActive;

        // Toggle & status tones
        public Color ToggleTrackOn;
        public Color ToggleTrackOff;
        public Color ToggleKnobOn;
        public Color ToggleKnobOff;
        public Color StatusOk;
        public Color StatusWarn;

        public static readonly ApplePalette Dark = CreateDark();
        public static readonly ApplePalette Light = CreateLight();

        public static ApplePalette ForConfig(AppConfig cfg)
        {
            if (cfg != null && string.Equals(cfg.UiTheme, "light", StringComparison.OrdinalIgnoreCase))
            {
                return Light;
            }
            return Dark;
        }

        private static ApplePalette CreateDark()
        {
            ApplePalette p = new ApplePalette();
            p.IsDark = true;

            // Midnight Obsidian + Whisper-Subtle Gemini Aurora Gradient (Sapphire-Black -> Velvet Obsidian -> Twilight Plum)
            p.CanvasBg = Color.FromArgb(14, 15, 22);
            p.CanvasGradStart = Color.FromArgb(13, 18, 32);    // #0D1220 Midnight Sapphire
            p.CanvasGradMid = Color.FromArgb(15, 15, 23);      // #0F0F17 Velvet Obsidian
            p.CanvasGradEnd = Color.FromArgb(26, 17, 32);      // #1A1120 Twilight Plum

            p.SidebarBg = Color.FromArgb(19, 20, 29);
            p.CardBg = Color.FromArgb(29, 31, 42);             // Silky Frosted Dark Glass top
            p.CardBgBottom = Color.FromArgb(21, 22, 31);       // Deep Obsidian bottom
            p.SubCardBg = Color.FromArgb(37, 40, 54);          // Nested Dark Glass sub-card
            p.SubCardBgBottom = Color.FromArgb(30, 32, 44);
            p.InputBg = Color.FromArgb(25, 27, 37);
            p.HoverBg = Color.FromArgb(47, 51, 68);

            // Luminous Gemini Electric Blue -> Iris Violet gradient for active pills, toggles & sliders
            p.ActiveBg = Color.FromArgb(62, 132, 255);
            p.ActiveGradStart = Color.FromArgb(48, 136, 255);  // #3088FF Luminous Gemini Blue
            p.ActiveGradEnd = Color.FromArgb(152, 104, 245);   // #9868F5 Luminous Iris Violet
            p.UseGradientAccent = true;

            p.CardTopHighlight = Color.FromArgb(44, 215, 226, 255);
            p.ShadowBaseColor = Color.FromArgb(0, 0, 6);

            p.WindowBorder = Color.FromArgb(56, 61, 82);
            p.CardBorder = Color.FromArgb(48, 52, 70);
            p.SubBorder = Color.FromArgb(62, 67, 88);
            p.Divider = Color.FromArgb(40, 44, 58);
            p.FocusBorder = Color.FromArgb(98, 146, 255);

            p.TextPrimary = Color.FromArgb(245, 247, 255);
            p.TextSecondary = Color.FromArgb(166, 174, 198);
            p.TextMuted = Color.FromArgb(114, 122, 146);
            p.TextOnActive = Color.FromArgb(255, 255, 255);

            p.ToggleTrackOn = Color.FromArgb(68, 130, 255);
            p.ToggleTrackOff = Color.FromArgb(52, 56, 74);
            p.ToggleKnobOn = Color.FromArgb(255, 255, 255);
            p.ToggleKnobOff = Color.FromArgb(214, 220, 236);

            p.StatusOk = Color.FromArgb(120, 182, 255);
            p.StatusWarn = Color.FromArgb(168, 152, 186);
            return p;
        }

        private static ApplePalette CreateLight()
        {
            ApplePalette p = new ApplePalette();
            p.IsDark = false;

            // Luminous Pearl-to-Gemini Pastel Iridescent Canvas (Ice Blue -> Silk Lavender White -> Soft Rose Mist)
            p.CanvasBg = Color.FromArgb(240, 242, 250);
            p.CanvasGradStart = Color.FromArgb(230, 240, 255);  // #E6F0FF Soft Gemini Sky
            p.CanvasGradMid = Color.FromArgb(245, 242, 253);    // #F5F2FD Silky Lavender Pearl
            p.CanvasGradEnd = Color.FromArgb(253, 236, 244);    // #FDECF4 Soft Blossom Rose

            p.SidebarBg = Color.FromArgb(248, 249, 253);
            p.CardBg = Color.FromArgb(255, 255, 255);           // Porcelain Glossy White top
            p.CardBgBottom = Color.FromArgb(249, 250, 254);     // Silky Pearl tint bottom
            p.SubCardBg = Color.FromArgb(243, 245, 252);        // Nested cool-pearl card
            p.SubCardBgBottom = Color.FromArgb(248, 245, 252);
            p.InputBg = Color.FromArgb(250, 251, 255);
            p.HoverBg = Color.FromArgb(235, 239, 250);

            // Signature Gemini Blue -> Indigo -> Violet gradient for active pills, toggles & sliders!
            p.ActiveBg = Color.FromArgb(56, 118, 248);
            p.ActiveGradStart = Color.FromArgb(36, 128, 255);   // #2480FF Gemini Blue
            p.ActiveGradEnd = Color.FromArgb(148, 102, 238);    // #9466EE Gemini Violet
            p.UseGradientAccent = true;

            p.CardTopHighlight = Color.FromArgb(225, 255, 255, 255);
            p.ShadowBaseColor = Color.FromArgb(58, 72, 118);    // Cool lavender-tinted ambient shadow!

            p.WindowBorder = Color.FromArgb(204, 212, 232);
            p.CardBorder = Color.FromArgb(224, 228, 242);
            p.SubBorder = Color.FromArgb(212, 218, 236);
            p.Divider = Color.FromArgb(234, 236, 245);
            p.FocusBorder = Color.FromArgb(84, 124, 246);

            p.TextPrimary = Color.FromArgb(24, 28, 42);
            p.TextSecondary = Color.FromArgb(92, 98, 120);
            p.TextMuted = Color.FromArgb(136, 142, 164);
            p.TextOnActive = Color.FromArgb(255, 255, 255);

            p.ToggleTrackOn = Color.FromArgb(72, 116, 248);
            p.ToggleTrackOff = Color.FromArgb(212, 217, 232);
            p.ToggleKnobOn = Color.FromArgb(255, 255, 255);
            p.ToggleKnobOff = Color.FromArgb(255, 255, 255);

            p.StatusOk = Color.FromArgb(46, 108, 232);
            p.StatusWarn = Color.FromArgb(146, 134, 160);
            return p;
        }
    }

    public static class AppleDraw
    {
        private static string _uiFontFamily;

        /// <summary>
        /// Resolves best CJK UI font across OS versions:
        /// - Win8 / Win10 / Win11: "Microsoft YaHei UI"
        /// - Windows 7: "Microsoft YaHei" (avoids falling back to jagged SimSun!)
        /// - Non-Chinese OS fallback: SystemFonts.MessageBoxFont
        /// </summary>
        public static string UiFontFamily
        {
            get
            {
                if (_uiFontFamily != null) return _uiFontFamily;
                string[] preferred = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" };
                try
                {
                    using (InstalledFontCollection ifc = new InstalledFontCollection())
                    {
                        FontFamily[] families = ifc.Families;
                        for (int p = 0; p < preferred.Length; p++)
                        {
                            for (int i = 0; i < families.Length; i++)
                            {
                                if (string.Equals(families[i].Name, preferred[p], StringComparison.OrdinalIgnoreCase))
                                {
                                    _uiFontFamily = families[i].Name;
                                    return _uiFontFamily;
                                }
                            }
                        }
                    }
                }
                catch { }
                _uiFontFamily = SystemFonts.MessageBoxFont != null ? SystemFonts.MessageBoxFont.Name : "Microsoft YaHei";
                return _uiFontFamily;
            }
        }

        /// <summary>
        /// On Windows 11, DWMWA_WINDOW_CORNER_PREFERENCE provides native hardware anti-aliased rounded corners.
        /// On Windows 7 / 8 / 10 (Build < 22000), apply a crisp rounded Region so frameless windows never show square outer corners!
        /// </summary>
        public static void ApplyLegacyRoundedRegionIfNeeded(Form form, int radius)
        {
            if (form == null || form.IsDisposed || form.Width <= 4 || form.Height <= 4) return;
            if (NativeMethods.IsWindows11OrGreater()) return;

            Region oldRegion = form.Region;
            try
            {
                form.Region = CreateRoundedRegion(form.Width, form.Height, radius);
            }
            catch { }
            if (oldRegion != null)
            {
                try { oldRegion.Dispose(); } catch { }
            }
        }

        public static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width, rect.Height) * 0.5f));
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void PaintCanvasGradient(Graphics g, Rectangle bounds, ApplePalette pal, float cornerRadius, bool drawWindowBorder)
        {
            if (bounds.Width <= 1 || bounds.Height <= 1) return;
            SmoothingMode oldMode = g.SmoothingMode;
            PixelOffsetMode oldPixel = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            RectangleF rect = new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1.5f, bounds.Height - 1.5f);
            using (GraphicsPath path = CreateRoundedRectPath(rect, cornerRadius))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new PointF(rect.Left, rect.Top),
                    new PointF(rect.Right, rect.Bottom),
                    pal.CanvasGradStart,
                    pal.CanvasGradEnd))
                {
                    ColorBlend blend = new ColorBlend(3);
                    blend.Colors = new Color[] { pal.CanvasGradStart, pal.CanvasGradMid, pal.CanvasGradEnd };
                    blend.Positions = new float[] { 0.0f, 0.52f, 1.0f };
                    bg.InterpolationColors = blend;
                    g.FillPath(bg, path);
                }

                // Soft luminous ambient Gemini aurora accents on both Light & Dark modes
                Region oldClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                if (!pal.IsDark)
                {
                    DrawSoftGlowBlob(g, rect.Left + rect.Width * 0.16f, rect.Top + rect.Height * 0.14f, rect.Width * 0.44f, Color.FromArgb(28, 72, 148, 255));
                    DrawSoftGlowBlob(g, rect.Left + rect.Width * 0.84f, rect.Top + rect.Height * 0.84f, rect.Width * 0.48f, Color.FromArgb(26, 224, 108, 168));
                }
                else
                {
                    DrawSoftGlowBlob(g, rect.Left + rect.Width * 0.16f, rect.Top + rect.Height * 0.14f, rect.Width * 0.46f, Color.FromArgb(34, 46, 126, 255));
                    DrawSoftGlowBlob(g, rect.Left + rect.Width * 0.84f, rect.Top + rect.Height * 0.86f, rect.Width * 0.48f, Color.FromArgb(30, 198, 92, 178));
                }
                g.Clip = oldClip;

                if (drawWindowBorder && pal.WindowBorder.A > 0)
                {
                    using (Pen bp = new Pen(pal.WindowBorder, 1f))
                    {
                        g.DrawPath(bp, path);
                    }
                }
            }

            g.SmoothingMode = oldMode;
            g.PixelOffsetMode = oldPixel;
        }

        private static void DrawSoftGlowBlob(Graphics g, float cx, float cy, float radius, Color centerColor)
        {
            if (radius < 10f) return;
            RectangleF r = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(r);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = centerColor;
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, centerColor.R, centerColor.G, centerColor.B) };
                    g.FillPath(pgb, gp);
                }
            }
        }

        public static void DrawSoftCardShadow(Graphics g, RectangleF cardRect, float radius, ApplePalette pal)
        {
            Color baseCol = pal.ShadowBaseColor;
            // 4 feathered ambient drop-shadow rings for a plush, porcelain-like floating feel
            int[] alphas = pal.IsDark ? new int[] { 16, 26, 40, 56 } : new int[] { 6, 11, 17, 24 };
            float[] spreads = new float[] { 4.2f, 2.8f, 1.5f, 0.5f };
            float[] yOffsets = new float[] { 5.2f, 3.6f, 2.2f, 1.1f };

            for (int i = 0; i < alphas.Length; i++)
            {
                float sp = spreads[i];
                RectangleF sr = new RectangleF(
                    cardRect.X - sp * 0.55f,
                    cardRect.Y + yOffsets[i],
                    cardRect.Width + sp * 1.1f,
                    cardRect.Height + sp * 0.55f
                );
                using (GraphicsPath spath = CreateRoundedRectPath(sr, radius + sp * 0.5f))
                using (SolidBrush sbr = new SolidBrush(Color.FromArgb(alphas[i], baseCol.R, baseCol.G, baseCol.B)))
                {
                    g.FillPath(sbr, spath);
                }
            }
        }

        public static void FillGradientRoundedRect(Graphics g, RectangleF rect, float radius, Color topOrLeft, Color bottomOrRight, bool diagonal, Color borderColor, float borderWidth)
        {
            if (rect.Width <= 1f || rect.Height <= 1f) return;
            SmoothingMode oldMode = g.SmoothingMode;
            PixelOffsetMode oldPixel = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            using (GraphicsPath path = CreateRoundedRectPath(rect, radius))
            {
                PointF p1 = new PointF(rect.Left, rect.Top);
                PointF p2 = diagonal ? new PointF(rect.Right, rect.Bottom) : new PointF(rect.Left, rect.Bottom);
                using (LinearGradientBrush br = new LinearGradientBrush(p1, p2, topOrLeft, bottomOrRight))
                {
                    g.FillPath(br, path);
                }
                if (borderWidth > 0f && borderColor.A > 0)
                {
                    using (Pen p = new Pen(borderColor, borderWidth))
                    {
                        g.DrawPath(p, path);
                    }
                }
            }

            g.SmoothingMode = oldMode;
            g.PixelOffsetMode = oldPixel;
        }

        public static void FillAndDrawRoundedRect(Graphics g, RectangleF rect, float radius, Color fillColor, Color borderColor, float borderWidth)
        {
            if (rect.Width <= 1f || rect.Height <= 1f) return;
            SmoothingMode oldMode = g.SmoothingMode;
            PixelOffsetMode oldPixel = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            using (GraphicsPath path = CreateRoundedRectPath(rect, radius))
            {
                if (fillColor.A > 0)
                {
                    using (SolidBrush br = new SolidBrush(fillColor))
                    {
                        g.FillPath(br, path);
                    }
                }
                if (borderWidth > 0f && borderColor.A > 0)
                {
                    using (Pen p = new Pen(borderColor, borderWidth))
                    {
                        g.DrawPath(p, path);
                    }
                }
            }

            g.SmoothingMode = oldMode;
            g.PixelOffsetMode = oldPixel;
        }

        public static void FillRoundedRect(Graphics g, RectangleF rect, float radius, Color fillColor)
        {
            FillAndDrawRoundedRect(g, rect, radius, fillColor, Color.Transparent, 0f);
        }

        public static Region CreateRoundedRegion(int width, int height, int radius)
        {
            using (GraphicsPath path = CreateRoundedRectPath(new RectangleF(0, 0, width, height), radius))
            {
                return new Region(path);
            }
        }
    }
}
