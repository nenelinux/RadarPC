using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

public static class Glass {
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct PT { public int x, y; }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct SZ { public int cx, cy; }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, IntPtr pos, ref SZ size, IntPtr src, ref PT srcPos, int key, ref BLEND b, int flags);

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    public static Color LastAvg = Color.Empty;
    public static double LastLum = -1;   // brillo promedio (0..1) de lo último capturado detrás del panel

    // Color predominante de una imagen (el fondo de pantalla), ponderando los píxeles con más color
    public static Color AvgFromFile(string path) {
        try {
            using (Image img = Image.FromFile(path))
            using (Bitmap small = new Bitmap(64, 36)) {
                using (Graphics g = Graphics.FromImage(small)) {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    g.DrawImage(img, new Rectangle(0, 0, 64, 36));
                }
                double rs = 0, gs = 0, bs = 0, ws = 0;
                for (int y = 0; y < 36; y++) for (int x = 0; x < 64; x++) {
                    Color px = small.GetPixel(x, y);
                    double wgt = 0.02 + px.GetSaturation() * px.GetSaturation() * (0.2 + px.GetBrightness());
                    rs += px.R * wgt; gs += px.G * wgt; bs += px.B * wgt; ws += wgt;
                }
                if (ws <= 0) return Color.Empty;
                return Color.FromArgb((int)(rs / ws), (int)(gs / ws), (int)(bs / ws));
            }
        } catch { return Color.Empty; }
    }

    // Color de acento a partir de un color de fondo: mismo tono, más vivo y claro
    public static Color AccentFrom(Color c, float hueShift, float light) {
        if (c.IsEmpty || c.GetSaturation() < 0.10f) return Color.Empty;
        float h = (c.GetHue() + hueShift) % 360f; if (h < 0) h += 360f;
        float s = Math.Max(0.70f, c.GetSaturation()), l = light;
        float q = l < 0.5f ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
        float hk = h / 360f;
        float[] t = { hk + 1f / 3f, hk, hk - 1f / 3f };
        int[] rgb = new int[3];
        for (int i = 0; i < 3; i++) {
            float tc = t[i]; if (tc < 0) tc += 1; if (tc > 1) tc -= 1;
            float v = tc < 1f / 6f ? p + (q - p) * 6 * tc : tc < 0.5f ? q : tc < 2f / 3f ? p + (q - p) * (2f / 3f - tc) * 6 : p;
            rgb[i] = (int)Math.Round(Math.Max(0, Math.Min(1, v)) * 255);
        }
        return Color.FromArgb(rgb[0], rgb[1], rgb[2]);
    }

    static void BoxBlur(Bitmap b, int pasadas) {
        // Desenfoque de caja horizontal y vertical, varias pasadas (se parece a un gaussiano); sobre la imagen chica es rápido
        var rect = new Rectangle(0, 0, b.Width, b.Height);
        var d = b.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        int w = b.Width, h = b.Height, st = d.Stride; byte[] px = new byte[st * h], tmp = new byte[st * h];
        System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
        for (int p = 0; p < pasadas; p++) {
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) {
                int a = px[y * st + Math.Max(0, x - 1) * 4 + c], m = px[y * st + x * 4 + c], z = px[y * st + Math.Min(w - 1, x + 1) * 4 + c];
                tmp[y * st + x * 4 + c] = (byte)((a + m + z) / 3);
            }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
                for (int c = 0; c < 3; c++) {
                    int a = tmp[Math.Max(0, y - 1) * st + x * 4 + c], m = tmp[y * st + x * 4 + c], z = tmp[Math.Min(h - 1, y + 1) * st + x * 4 + c];
                    px[y * st + x * 4 + c] = (byte)((a + m + z) / 3);
                }
                px[y * st + x * 4 + 3] = 255;
            }
        }
        System.Runtime.InteropServices.Marshal.Copy(px, 0, d.Scan0, px.Length);
        b.UnlockBits(d);
    }

    public static bool ExcludeFromCapture(IntPtr hwnd) { try { return SetWindowDisplayAffinity(hwnd, 0x11); } catch { return false; } }

    // Captura lo que hay detrás del panel y lo desenfoca (reducir y volver a agrandar)
    public static Bitmap CaptureBlur(Rectangle r, int factor) {
        if (r.Width < 2 || r.Height < 2) return null;
        // Más reducción = más borroso; nunca menos de 8 para que se note el vidrio
        factor = Math.Max(8, 6 + factor * 2);
        using (Bitmap full = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) {
            using (Graphics g = Graphics.FromImage(full)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            int sw = Math.Max(1, r.Width / factor), sh = Math.Max(1, r.Height / factor);
            using (Bitmap small = new Bitmap(sw, sh, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) {
                using (Graphics g = Graphics.FromImage(small)) {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    g.DrawImage(full, new Rectangle(0, 0, sw, sh));
                }
                BoxBlur(small, 3);
                // Color promedio, ponderando los píxeles más saturados (los que dan "color" al fondo), y brillo promedio
                double rs = 0, gs = 0, bs = 0, ws = 0, ls = 0; int ln = 0;
                for (int yy = 0; yy < sh; yy += 2) for (int xx = 0; xx < sw; xx += 2) {
                    Color px = small.GetPixel(xx, yy);
                    double wgt = 0.05 + px.GetSaturation();
                    rs += px.R * wgt; gs += px.G * wgt; bs += px.B * wgt; ws += wgt;
                    ls += (0.2126 * px.R + 0.7152 * px.G + 0.0722 * px.B) / 255.0; ln++;
                }
                if (ln > 0) LastLum = ls / ln;
                if (ws > 0) LastAvg = Color.FromArgb((int)(rs / ws), (int)(gs / ws), (int)(bs / ws));
                Bitmap outp = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(outp)) {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    using (System.Drawing.Imaging.ImageAttributes ia = new System.Drawing.Imaging.ImageAttributes()) {
                        ia.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                        g.DrawImage(small, new Rectangle(0, 0, r.Width, r.Height), 0, 0, sw, sh, GraphicsUnit.Pixel, ia);
                    }
                }
                return outp;
            }
        }
    }

    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI bmi, uint usage, out IntPtr bits, IntPtr sec, uint off);
    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void CopyMem(IntPtr d, IntPtr s, IntPtr n);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct BMI { public int Size, W, H; public short Planes, Bits; public int Comp, SizeImg, XP, YP, Used, Imp, Pal; }
    // Un solo bitmap de Windows que se reutiliza en cada cuadro (antes se creaba y copiaba uno nuevo cada vez)
    static IntPtr dibDC = IntPtr.Zero, dib = IntPtr.Zero, dibOld = IntPtr.Zero, dibBits = IntPtr.Zero; static int dibW, dibH;
    static void PrepararDib(int w, int h) {
        if (dib != IntPtr.Zero && w == dibW && h == dibH) return;
        if (dib != IntPtr.Zero) { SelectObject(dibDC, dibOld); DeleteObject(dib); dib = IntPtr.Zero; }
        if (dibDC == IntPtr.Zero) { IntPtr sc = GetDC(IntPtr.Zero); dibDC = CreateCompatibleDC(sc); ReleaseDC(IntPtr.Zero, sc); }
        BMI bi = new BMI(); bi.Size = 40; bi.W = w; bi.H = -h; bi.Planes = 1; bi.Bits = 32;
        dib = CreateDIBSection(dibDC, ref bi, 0, out dibBits, IntPtr.Zero, 0);
        dibOld = SelectObject(dibDC, dib); dibW = w; dibH = h;
    }
    // Transparencia de toda la ventana (para aparecer suave) y volver a mostrar lo último sin redibujar
    public static byte Alfa = 255;
    public static void Reaplicar(IntPtr hwnd) {
        if (dib == IntPtr.Zero) return;
        IntPtr screen = GetDC(IntPtr.Zero);
        try {
            SZ sz = new SZ(); sz.cx = dibW; sz.cy = dibH; PT src = new PT();
            BLEND bl = new BLEND(); bl.Op = 0; bl.Flags = 0; bl.Alpha = Alfa; bl.Format = 1;
            UpdateLayeredWindow(hwnd, screen, IntPtr.Zero, ref sz, dibDC, ref src, 0, ref bl, 2);
        } finally { ReleaseDC(IntPtr.Zero, screen); }
    }
    public static void Apply(IntPtr hwnd, Bitmap bmp) {
        int ex = GetWindowLong(hwnd, -20);
        if ((ex & 0x80000) == 0) SetWindowLong(hwnd, -20, ex | 0x80000); // WS_EX_LAYERED
        PrepararDib(bmp.Width, bmp.Height);
        var bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try {
            if (bd.Stride == bmp.Width * 4) CopyMem(dibBits, bd.Scan0, (IntPtr)((long)bd.Stride * bmp.Height));
            else for (int y = 0; y < bmp.Height; y++) CopyMem((IntPtr)((long)dibBits + (long)y * bmp.Width * 4), (IntPtr)((long)bd.Scan0 + (long)y * bd.Stride), (IntPtr)(bmp.Width * 4));
        } finally { bmp.UnlockBits(bd); }
        IntPtr screen = GetDC(IntPtr.Zero);
        try {
            SZ sz = new SZ(); sz.cx = bmp.Width; sz.cy = bmp.Height;
            PT src = new PT();
            BLEND bl = new BLEND(); bl.Op = 0; bl.Flags = 0; bl.Alpha = Alfa; bl.Format = 1; // AC_SRC_ALPHA
            UpdateLayeredWindow(hwnd, screen, IntPtr.Zero, ref sz, dibDC, ref src, 0, ref bl, 2); // ULW_ALPHA
        } finally { ReleaseDC(IntPtr.Zero, screen); }
    }
}

public partial class DashPanel : Control {
    partial class Row { public float X0 = -1, X1 = -1; public string Sep = "linea"; public string Key = ""; public float Y0 = -1, Y1 = -1; public string Label; public string Value; public double Frac; public int Level; public double[] Hist; public bool Compact; public bool Gap; public double HistMax; }
    List<Row> rows = new List<Row>();
    public string Title = "RENDIMIENTO";
    public bool Header = true;
    public bool Claro = false;
    public string FontBold = "Segoe UI Semibold";   // tema claro: ajusta los colores fijos (nubes, tarjetas, bordes)
    Color Velo(int a) { return Claro ? Color.FromArgb(a, 0, 0, 0) : Color.FromArgb(a, 255, 255, 255); }
    // ---- Música
    public bool MShow = false, MPlaying = false, MShuffle = false;
    public int MRepeat = 0;   // 0 no, 1 canción, 2 lista
    public double MPos = -1, MDur = -1;
    public string MTitle = "", MArtist = "", MApp = "";
    public Bitmap MArt = null;
    RectangleF rPrev = RectangleF.Empty, rPlay = RectangleF.Empty, rNext = RectangleF.Empty, rShuf = RectangleF.Empty, rRep = RectangleF.Empty;
    public bool MLyrics = false;
    public string MLine1 = "", MLine2 = "";
    float LyrH() { return MLyrics ? S(62) : 0; }
    float MediaH() { return S(176) + LyrH(); }
    float MediaHeight() { return MShow ? MediaH() + S(10) : 0; }
    public string HitTest(int x, int y) {
        PointF pt = new PointF(x, y);
        if (HasWeather && rClima.Contains(pt)) return "clima";
        foreach (Row r in rows)
            if (r.Key != "" && r.Y0 >= 0 && y >= r.Y0 && y < r.Y1 && (r.X1 < 0 || (x >= r.X0 && x < r.X1)))
                return (r.Key == "volumen" || r.Key == "temporizador" || r.Key.StartsWith("proc:")) ? r.Key : "fila:" + r.Key;
        if (!MShow) return "";
        if (rPlay.Contains(pt)) return "play";
        if (rPrev.Contains(pt)) return "prev";
        if (rNext.Contains(pt)) return "next";
        if (rShuf.Contains(pt)) return "shuffle";
        if (rRep.Contains(pt)) return "repeat";
        return "";
    }
    static string Tiempo(double s) { if (s < 0) return "--:--"; int t = (int)s; return (t / 60) + ":" + (t % 60).ToString("00"); }

    void DrawMedia(Graphics g, float pad, float w, ref float y, SolidBrush bText, SolidBrush bLabel) {
        if (!MShow) { rPrev = rPlay = rNext = rShuf = rRep = RectangleF.Empty; return; }
        RectangleF card = new RectangleF(pad - S(6), y, w + S(12), MediaH());
        using (GraphicsPath cp = Round(card, S(12)))
        using (SolidBrush cb = new SolidBrush(Velo(Claro ? 14 : 24))) g.FillPath(cb, cp);
        float ix = card.X + S(12), iw = card.Width - S(24);
        using (var fa = Negrita(S(8.5f)))
        using (var ft = Negrita(S(11f)))
        using (var fr = Fnt(FontName, S(9f)))
        using (var fs = Fnt(FontName, S(7.5f)))
        using (StringFormat el = new StringFormat())
        using (StringFormat rt = new StringFormat()) {
            el.Trimming = StringTrimming.EllipsisCharacter; el.FormatFlags = StringFormatFlags.NoWrap;
            rt.Alignment = StringAlignment.Far;
            // Encabezado: reproductor activo
            Txt(g, (MPlaying ? "Reproduciendo en " : "En pausa · ") + MApp, fa, bLabel, new RectangleF(ix, card.Y + S(8), iw, S(16)), el);
            // Portada + título + artista
            float az = S(60);
            RectangleF art = new RectangleF(ix, card.Y + S(30), az, az);
            using (GraphicsPath ap = Round(art, S(8))) {
                if (MArt != null) {
                    Region old = g.Clip; g.SetClip(ap, CombineMode.Intersect);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    float sc = Math.Max(az / MArt.Width, az / MArt.Height);
                    float dw = MArt.Width * sc, dh = MArt.Height * sc;
                    g.DrawImage(MArt, art.X + (az - dw) / 2, art.Y + (az - dh) / 2, dw, dh);
                    g.Clip = old;
                } else {
                    using (SolidBrush ph = new SolidBrush(Velo(Claro ? 22 : 40))) g.FillPath(ph, ap);
                    using (var fn = Fnt(FontName, S(20f))) using (StringFormat cc = new StringFormat()) {
                        cc.Alignment = StringAlignment.Center; cc.LineAlignment = StringAlignment.Center;
                        Txt(g, "\u266A", fn, bLabel, art, cc);
                    }
                }
            }
            float tx = art.Right + S(12), tw = ix + iw - tx;
            Txt(g, MTitle, ft, bText, new RectangleF(tx, art.Y + S(10), tw, S(22)), el);
            Txt(g, MArtist, fr, bLabel, new RectangleF(tx, art.Y + S(33), tw, S(18)), el);
            // Letra sincronizada: línea actual resaltada y la siguiente en gris
            if (MLyrics) {
                RectangleF l1 = new RectangleF(ix, card.Y + S(98), iw, S(38));
                using (var fl1 = Negrita(S(10.5f)))
                using (StringFormat cc = new StringFormat()) {
                    cc.Alignment = StringAlignment.Center; cc.LineAlignment = StringAlignment.Center;
                    cc.Trimming = StringTrimming.EllipsisWord;
                    Txt(g, MLine1, fl1, bText, l1, cc);
                }
                using (var fl2 = Fnt(FontName, S(8.5f)))
                using (StringFormat cc2 = new StringFormat()) {
                    cc2.Alignment = StringAlignment.Center; cc2.Trimming = StringTrimming.EllipsisCharacter; cc2.FormatFlags = StringFormatFlags.NoWrap;
                    Txt(g, MLine2, fl2, bLabel, new RectangleF(ix, card.Y + S(138), iw, S(16)), cc2);
                }
            }
            float off = LyrH();
            // Progreso
            float py = card.Y + S(104) + off;
            RectangleF track = new RectangleF(ix, py, iw, S(4));
            using (GraphicsPath tp = Round(track, S(2))) using (SolidBrush tb = new SolidBrush(Color.FromArgb(60, 255, 255, 255))) g.FillPath(tb, tp);
            if (MDur > 0 && MPos >= 0) {
                float fw = (float)Math.Min(1.0, MPos / MDur) * iw;
                if (fw > S(3)) using (GraphicsPath fp = Round(new RectangleF(ix, py, fw, S(4)), S(2))) using (SolidBrush fb = new SolidBrush(CAccent1)) g.FillPath(fb, fp);
                using (SolidBrush kb = new SolidBrush(Claro ? CText : Color.White)) g.FillEllipse(kb, ix + fw - S(4), py - S(2), S(8), S(8));
            }
            Txt(g, Tiempo(MPos), fs, bLabel, ix, py + S(7));
            Txt(g, Tiempo(MDur), fs, bLabel, new RectangleF(ix, py + S(7), iw, S(14)), rt);
            // Controles centrados
            float cx = ix + iw / 2, cy = card.Y + S(150) + off;
            rPlay = new RectangleF(cx - S(18), cy - S(18), S(36), S(36));
            rPrev = new RectangleF(cx - S(60), cy - S(14), S(28), S(28));
            rNext = new RectangleF(cx + S(32), cy - S(14), S(28), S(28));
            rShuf = new RectangleF(cx - S(108), cy - S(12), S(24), S(24));
            rRep = new RectangleF(cx + S(84), cy - S(12), S(24), S(24));
            using (SolidBrush wb = new SolidBrush(Claro ? Color.FromArgb(30, 34, 40) : Color.White)) g.FillEllipse(wb, rPlay);
            using (SolidBrush ib = new SolidBrush(Claro ? Color.White : Color.FromArgb(20, 20, 24))) {
                if (MPlaying) {
                    g.FillRectangle(ib, cx - S(5.5f), cy - S(7), S(4), S(14));
                    g.FillRectangle(ib, cx + S(1.5f), cy - S(7), S(4), S(14));
                } else {
                    g.FillPolygon(ib, new PointF[] { new PointF(cx - S(4), cy - S(8)), new PointF(cx - S(4), cy + S(8)), new PointF(cx + S(8), cy) });
                }
            }
            using (SolidBrush tb = new SolidBrush(CText)) {
                float px = rPrev.X + rPrev.Width / 2, ppy = rPrev.Y + rPrev.Height / 2;
                g.FillRectangle(tb, px - S(7), ppy - S(7), S(2.2f), S(14));
                g.FillPolygon(tb, new PointF[] { new PointF(px + S(6), ppy - S(7)), new PointF(px + S(6), ppy + S(7)), new PointF(px - S(4.5f), ppy) });
                float nx = rNext.X + rNext.Width / 2, ny = rNext.Y + rNext.Height / 2;
                g.FillRectangle(tb, nx + S(4.8f), ny - S(7), S(2.2f), S(14));
                g.FillPolygon(tb, new PointF[] { new PointF(nx - S(6), ny - S(7)), new PointF(nx - S(6), ny + S(7)), new PointF(nx + S(4.5f), ny) });
            }
            // Aleatorio
            Color cs = MShuffle ? CAccent1 : CLabel;
            using (Pen sp = new Pen(cs, S(1.6f))) {
                float sx = rShuf.X + S(3), sy = rShuf.Y + S(7), sw = rShuf.Width - S(6), sh = rShuf.Height - S(14);
                sp.EndCap = LineCap.ArrowAnchor;
                g.DrawBezier(sp, sx, sy, sx + sw * 0.5f, sy, sx + sw * 0.5f, sy + sh, sx + sw, sy + sh);
                g.DrawBezier(sp, sx, sy + sh, sx + sw * 0.5f, sy + sh, sx + sw * 0.5f, sy, sx + sw, sy);
            }
            // Repetir
            Color cr = MRepeat > 0 ? CAccent1 : CLabel;
            using (Pen rp = new Pen(cr, S(1.6f))) {
                RectangleF lp = new RectangleF(rRep.X + S(3), rRep.Y + S(6), rRep.Width - S(6), rRep.Height - S(12));
                using (GraphicsPath gp = Round(lp, S(4))) g.DrawPath(rp, gp);
                using (SolidBrush ab = new SolidBrush(cr))
                    g.FillPolygon(ab, new PointF[] { new PointF(lp.Right - S(5), lp.Y - S(3.5f)), new PointF(lp.Right - S(5), lp.Y + S(3.5f)), new PointF(lp.Right, lp.Y) });
            }
            if (MRepeat == 1) using (var f1 = Negrita(S(6.5f))) using (SolidBrush b1 = new SolidBrush(cr)) using (StringFormat cc = new StringFormat()) {
                cc.Alignment = StringAlignment.Center; cc.LineAlignment = StringAlignment.Center;
                Txt(g, "1", f1, b1, rRep, cc);
            }
        }
        y += MediaH() + S(10);
    }

    public Bitmap Backdrop = null; public bool Vidrio;
    string[] wDays = null; int[] wKinds = null; double[] wMax = null, wMin = null; string wTitle = "";
    public void SetWeather(string title, string[] days, int[] kinds, double[] mx, double[] mn) {
        wTitle = title; wDays = days; wKinds = kinds; wMax = mx; wMin = mn;
    }
    public void ClearWeather() { wDays = null; }
    double cTemp = double.NaN; int cKind = 0; string cDesc = "", cExtra = "";
    public void SetCurrent(double temp, int kind, string desc, string extra) { cTemp = temp; cKind = kind; cDesc = desc; cExtra = extra; }
    bool HasWeather { get { return wDays != null && wDays.Length > 0; } }

    // ---- Íconos del clima estilo Windows 11 (con animación)
    // 0 sol, 1 sol y nubes, 2 nublado, 3 lluvia, 4 tormenta, 5 nieve, 6 niebla, 7 luna, 8 luna y nubes
    // Fuentes guardadas: se crean una vez y se reutilizan en cada cuadro (antes se creaban decenas por cuadro)
    static readonly Dictionary<string, NotchEscritorio.Fuente> fnts = new Dictionary<string, NotchEscritorio.Fuente>();
    static NotchEscritorio.Fuente Fnt(string nombre, float tam, FontStyle estilo = FontStyle.Regular) {
        string k = nombre + "|" + tam.ToString("0.###") + "|" + (int)estilo; NotchEscritorio.Fuente f;
        if (!fnts.TryGetValue(k, out f)) { f = new NotchEscritorio.Fuente(new Font(nombre, tam, estilo)); fnts[k] = f; }
        return f;
    }
    public float Anim = 0f;   // fase de la animación (0..1)
    public IntPtr GlassHwnd = IntPtr.Zero;
    public int GlassAlpha = 180;
    System.Windows.Forms.Timer animT = null;
    DateTime animFin = DateTime.MinValue;
    bool animSiempre = false;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);

    public void Animar(int ms, bool siempre) {
        animSiempre = siempre;
        animFin = DateTime.UtcNow.AddMilliseconds(ms);
        if (animT == null) { animT = new System.Windows.Forms.Timer(); animT.Interval = 33; animT.Tick += AnimTick; }
        animT.Start();
    }
    public void DetenerAnim() { if (animT != null) animT.Stop(); Anim = 0; }
    public bool Animando { get { return animT != null && animT.Enabled; } }
    // Reloj continuo en segundos (para que el fondo del clima caiga en loop sin saltos)
    float Reloj { get { return (Environment.TickCount & 0x7FFFFFFF) / 1000f; } }
    System.Windows.Forms.Timer fondoT;
    bool FondoVisible { get { return GlassHwnd != IntPtr.Zero ? IsWindowVisible(GlassHwnd) : Visible; } }
    // Mantiene el fondo del clima animado de forma continua (independiente de la animación de los íconos)
    public void ActualizarFondoTimer() { if (fondoT != null && fondoT.Enabled) fondoT.Stop(); }
    void AnimTick(object s, EventArgs e) {
        if (!animSiempre && DateTime.UtcNow > animFin) { animT.Stop(); Anim = 0; Repintar(); return; }
        if (GlassHwnd != IntPtr.Zero ? !IsWindowVisible(GlassHwnd) : !Visible) return;
        Anim = (float)((Environment.TickCount & 0x7FFFFFFF) % 3000) / 3000f;
        Repintar();
    }
    public void Repintar() {
        if (GlassHwnd != IntPtr.Zero) { using (Bitmap b = RenderBitmap(GlassAlpha)) Glass.Apply(GlassHwnd, b); }
        else Invalidate();
    }
    protected override void Dispose(bool disposing) {
        if (disposing && animT != null) { animT.Stop(); animT.Dispose(); animT = null; }
        if (disposing && fondoT != null) { fondoT.Stop(); fondoT.Dispose(); fondoT = null; }
        base.Dispose(disposing);
    }

    void IconSol(Graphics g, float cx, float cy, float r, float t) {
        float rot = t * (float)Math.PI / 2f;
        float pulso = 1f + 0.05f * (float)Math.Sin(t * Math.PI * 2);
        using (Pen p = new Pen(Color.FromArgb(255, 196, 44), Math.Max(1.2f, r * 0.2f))) {
            p.StartCap = p.EndCap = LineCap.Round;
            for (int i = 0; i < 8; i++) {
                double a = rot + i * Math.PI / 4;
                g.DrawLine(p, cx + (float)Math.Cos(a) * r * 1.38f, cy + (float)Math.Sin(a) * r * 1.38f,
                              cx + (float)Math.Cos(a) * r * 1.72f * pulso, cy + (float)Math.Sin(a) * r * 1.72f * pulso);
            }
        }
        RectangleF d = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        using (LinearGradientBrush b = new LinearGradientBrush(d, Color.FromArgb(255, 222, 89), Color.FromArgb(255, 160, 28), 50f)) g.FillEllipse(b, d);
    }

    // La luna se dibuja en el bitmap transparente del ícono: disco y luego recorte con "borrado" suavizado
    void IconLuna(Graphics g, float cx, float cy, float r, float t) {
        float br = (float)(0.5 + 0.5 * Math.Sin(t * Math.PI * 2));
        RectangleF d = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        Color c1 = Color.FromArgb(255, 241, (int)(196 + 30 * br)), c2 = Color.FromArgb(240, (int)(190 + 20 * br), 110);
        using (LinearGradientBrush b = new LinearGradientBrush(d, c1, c2, 60f)) g.FillEllipse(b, d);
        CompositingMode antes = g.CompositingMode;
        g.CompositingMode = CompositingMode.SourceCopy;
        using (SolidBrush borra = new SolidBrush(Color.Transparent)) g.FillEllipse(borra, cx - r * 0.3f, cy - r * 1.3f, r * 2, r * 2);
        g.CompositingMode = antes;
    }

    void IconNube(Graphics g, float cx, float cy, float w, Color arriba, Color abajo) {
        float h = w * 0.58f, x = cx - w / 2, y = cy - h / 2;
        using (GraphicsPath p = new GraphicsPath(FillMode.Winding)) {
            p.AddEllipse(x, y + h * 0.38f, w * 0.42f, h * 0.62f);
            p.AddEllipse(x + w * 0.2f, y, w * 0.52f, h * 0.9f);
            p.AddEllipse(x + w * 0.52f, y + h * 0.28f, w * 0.46f, h * 0.72f);
            p.AddRectangle(new RectangleF(x + w * 0.2f, y + h * 0.62f, w * 0.6f, h * 0.38f));
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x, y - 1, w, h + 2), arriba, abajo, 90f)) g.FillPath(b, p);
        }
    }

    public void DrawWeatherIcon(Graphics g, int k, float cx, float cy, float sz) {
        const int ss = 3;
        float lado = sz * 1.5f;
        int px = Math.Max(8, (int)Math.Ceiling(lado * ss));
        using (Bitmap b = new Bitmap(px, px, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
        using (Graphics ig = Graphics.FromImage(b)) {
            ig.SmoothingMode = SmoothingMode.AntiAlias;
            ig.PixelOffsetMode = PixelOffsetMode.HighQuality;
            ig.Clear(Color.Transparent);
            DrawIconRaw(ig, k, px / 2f, px / 2f, sz * ss);
            InterpolationMode im = g.InterpolationMode; PixelOffsetMode pm = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(b, new RectangleF(cx - lado / 2, cy - lado / 2, lado, lado));
            g.InterpolationMode = im; g.PixelOffsetMode = pm;
        }
    }

    void DrawIconRaw(Graphics g, int k, float cx, float cy, float sz) {
        float t = Anim;
        float deriva = (float)Math.Sin(t * Math.PI * 2) * sz * 0.045f;
        Color blancoA = Claro ? Color.FromArgb(196, 206, 220) : Color.FromArgb(255, 255, 255), blancoB = Claro ? Color.FromArgb(150, 162, 180) : Color.FromArgb(205, 214, 226);
        Color grisA = Claro ? Color.FromArgb(160, 170, 186) : Color.FromArgb(200, 208, 220), grisB = Claro ? Color.FromArgb(118, 128, 146) : Color.FromArgb(150, 160, 176);
        Color oscA = Color.FromArgb(150, 158, 172), oscB = Color.FromArgb(96, 104, 120);
        switch (k) {
            case 0: IconSol(g, cx, cy, sz * 0.24f, t); break;
            case 7: IconLuna(g, cx, cy, sz * 0.28f, t); break;
            case 1:
            case 8:
                if (k == 1) IconSol(g, cx - sz * 0.15f, cy - sz * 0.13f, sz * 0.19f, t);
                else IconLuna(g, cx - sz * 0.14f, cy - sz * 0.14f, sz * 0.21f, t);
                IconNube(g, cx + sz * 0.08f + deriva, cy + sz * 0.1f, sz * 0.72f, blancoA, blancoB);
                break;
            case 2:
                IconNube(g, cx - sz * 0.12f - deriva * 0.6f, cy - sz * 0.1f, sz * 0.6f, grisA, grisB);
                IconNube(g, cx + sz * 0.06f + deriva, cy + sz * 0.06f, sz * 0.8f, blancoA, blancoB);
                break;
            case 3:
            case 5: {
                float ny = cy - sz * 0.12f;
                for (int i = 0; i < 3; i++) {
                    float ph = (t * 2f + i / 3f) % 1f;
                    float dx = cx - sz * 0.2f + i * sz * 0.2f, dy = ny + sz * 0.2f + ph * sz * 0.32f;
                    int a = (int)(255 * (1 - ph * 0.85f));
                    if (k == 3) {
                        using (Pen pn = new Pen(Color.FromArgb(a, 79, 169, 245), Math.Max(1.2f, sz * 0.07f))) {
                            pn.StartCap = pn.EndCap = LineCap.Round;
                            g.DrawLine(pn, dx, dy, dx - sz * 0.05f, dy + sz * 0.12f);
                        }
                    } else {
                        float r = Math.Max(1.5f, sz * 0.055f);
                        using (SolidBrush sb = new SolidBrush(Claro ? Color.FromArgb(a, 120, 178, 232) : Color.FromArgb(a, 255, 255, 255))) g.FillEllipse(sb, dx - r, dy - r, r * 2, r * 2);   // sobre fondo claro, nieve celeste
                    }
                }
                IconNube(g, cx + deriva * 0.5f, ny, sz * 0.82f, k == 3 ? grisA : blancoA, k == 3 ? grisB : blancoB);
                break;
            }
            case 4: {
                float ny = cy - sz * 0.12f;
                bool destello = t > 0.42f && t < 0.58f;
                PointF[] rayo = {
                    new PointF(cx + sz * 0.04f, ny + sz * 0.1f), new PointF(cx - sz * 0.1f, ny + sz * 0.32f),
                    new PointF(cx + sz * 0.01f, ny + sz * 0.32f), new PointF(cx - sz * 0.07f, ny + sz * 0.52f),
                    new PointF(cx + sz * 0.13f, ny + sz * 0.24f), new PointF(cx + sz * 0.02f, ny + sz * 0.24f) };
                if (destello) using (SolidBrush gl = new SolidBrush(Color.FromArgb(90, 255, 220, 80))) g.FillEllipse(gl, cx - sz * 0.32f, ny, sz * 0.64f, sz * 0.6f);
                using (SolidBrush rb = new SolidBrush(destello ? Color.FromArgb(255, 245, 160) : Color.FromArgb(255, 200, 50))) g.FillPolygon(rb, rayo);
                IconNube(g, cx + deriva * 0.5f, ny, sz * 0.84f, oscA, oscB);
                break;
            }
            case 6: {
                IconNube(g, cx + deriva * 0.5f, cy - sz * 0.12f, sz * 0.74f, grisA, grisB);
                for (int i = 0; i < 3; i++) {
                    float off = (float)Math.Sin((t + i * 0.3f) * Math.PI * 2) * sz * 0.08f;
                    float ly = cy + sz * 0.14f + i * sz * 0.11f;
                    using (Pen pn = new Pen(Color.FromArgb(200 - i * 40, 210, 218, 230), Math.Max(1.2f, sz * 0.06f))) {
                        pn.StartCap = pn.EndCap = LineCap.Round;
                        g.DrawLine(pn, cx - sz * 0.3f + off, ly, cx + sz * 0.3f + off, ly);
                    }
                }
                break;
            }
            default: IconNube(g, cx, cy, sz * 0.8f, blancoA, blancoB); break;
        }
    }

    float WeatherHeight() { return HasWeather && Horizonte ? AltoClimaHorizonte() : HasWeather ? S(60) + S(12) + S(66) + S(BARRA_DIA) + S(12) : 0; }

    // ---------------------------------------------------------------- estilo Paneles
    class Tile { public List<Row> Filas = new List<Row>(); public int Tipo; public float Alto; public bool Par; }   // Tipo 0 gráfico, 1 barra, 2 lista
    List<Tile> ArmarTiles() {
        var l = new List<Tile>(); Tile lista = null;
        for (int i = 0; i < rows.Count; i++) {
            var r = rows[i];
            if (r.Hist != null && !r.Compact) {
                lista = null;
                var t = new Tile { Tipo = 0, Alto = S(96) + extraGraf }; t.Filas.Add(r);
                // Dos gráficos seguidos van lado a lado
                if (i + 1 < rows.Count && rows[i + 1].Hist != null && !rows[i + 1].Compact) { t.Filas.Add(rows[i + 1]); t.Par = true; i++; }
                l.Add(t);
            } else if (r.Frac >= 0 && !r.Compact) {
                lista = null;
                var t = new Tile { Tipo = 1, Alto = S(48) }; t.Filas.Add(r); l.Add(t);
            } else {
                string g = Grupo(r.Key);
                if (lista == null || Grupo(lista.Filas[0].Key) != g) { lista = new Tile { Tipo = 2, Alto = S(30) }; l.Add(lista); }
                lista.Filas.Add(r); lista.Alto += S(20);
            }
        }
        return l;
    }
    static string Grupo(string k) {
        k = k ?? "";
        if (k == "calendario" || k == "") return "cal";
        if (k.StartsWith("proc:")) return "proc";
        if (k.StartsWith("total_") || k == "ping" || k.StartsWith("red_")) return "red";
        if (k == "temporizador") return "tmp";
        return "otro";
    }
    static string NombreGrupo(string g) {
        switch (g) { case "cal": return "Calendario"; case "proc": return "Programas que más consumen"; case "red": return "Red"; case "tmp": return "Temporizador"; default: return "Detalles"; }
    }
    static Color ColorTipo(string k) {
        k = k ?? "";
        if (k.Contains("temp")) return Color.FromArgb(14, 116, 166);
        if (k.EndsWith("_uso") || k == "ram_gb") return Color.FromArgb(150, 30, 90);
        if (k.StartsWith("red_") || k.StartsWith("total_") || k == "fps" || k == "ping") return Color.FromArgb(150, 26, 30);
        if (k == "volumen" || k == "bateria") return Color.FromArgb(20, 115, 120);
        if (k == "calendario" || k == "") return Color.FromArgb(110, 70, 170);
        if (k == "zz") return Color.FromArgb(72, 74, 84);
        return Color.FromArgb(30, 130, 90);   // discos y el resto
    }
    static Color Claro_(Color c) { return Color.FromArgb(255, Math.Min(255, c.R + 85), Math.Min(255, c.G + 60), Math.Min(255, c.B + 70)); }
    void TileFondo(Graphics g, RectangleF r, Color cab, string titulo, string valor) {
        using (GraphicsPath p = Round(r, S(6))) using (SolidBrush b = new SolidBrush(Color.FromArgb(Claro ? 200 : 215, Claro ? 245 : 30, Claro ? 246 : 30, Claro ? 248 : 34))) g.FillPath(b, p);
        RectangleF h = new RectangleF(r.X, r.Y, r.Width, S(22));
        using (GraphicsPath hp = new GraphicsPath()) {
            float d = S(12); hp.AddArc(h.X, h.Y, d, d, 180, 90); hp.AddArc(h.Right - d, h.Y, d, d, 270, 90); hp.AddLine(h.Right, h.Bottom, h.X, h.Bottom); hp.CloseFigure();
            using (SolidBrush hb = new SolidBrush(Color.FromArgb(235, cab))) g.FillPath(hb, hp);
        }
        string sub = null; int tab = titulo.IndexOf('\t'); if (tab >= 0) { sub = titulo.Substring(tab + 1); titulo = titulo.Substring(0, tab); }
        using (var f = Negrita(S(8.5f))) using (SolidBrush bw = new SolidBrush(Color.White)) using (StringFormat sf = new StringFormat()) {
            float vw = valor != "" ? g.MeasureString(valor, f).Width : 0;
            sf.Trimming = StringTrimming.EllipsisCharacter; sf.FormatFlags = StringFormatFlags.NoWrap;
            Txt(g, titulo, f, bw, new RectangleF(h.X + S(6), h.Y + S(4), h.Width - vw - S(14), S(16)), sf);
            if (!string.IsNullOrEmpty(sub)) {
                float tw = g.MeasureString(titulo, f).Width;
                if (tw + vw + S(30) < h.Width)
                    using (var fs = Fnt(FontName, S(7f))) using (SolidBrush bs = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                        Txt(g, sub, fs, bs, new RectangleF(h.X + S(9) + tw, h.Y + S(6), h.Width - vw - tw - S(18), S(14)), sf);
            }
            if (valor != "") Txt(g, valor, f, bw, h.Right - S(6) - vw, h.Y + S(4));
        }
    }
    void DibujarTiles(Graphics g, float x, float w, float y) {
        Color txt = Claro ? Color.FromArgb(20, 22, 26) : Color.White, gris = Claro ? Color.FromArgb(90, 96, 105) : Color.FromArgb(170, 172, 178);
        foreach (var t in ArmarTiles()) {
            if (t.Tipo == 0) {
                float cw = t.Par ? (w - S(8)) / 2 : w;
                for (int k = 0; k < t.Filas.Count; k++) {
                    var r = t.Filas[k]; float cx = x + k * (cw + S(8));
                    Color cab = r.Level == 2 ? CCrit : r.Level == 1 ? Color.FromArgb(200, 140, 20) : ColorTipo(r.Key);
                    var rect = new RectangleF(cx, y, cw, t.Alto);
                    TileFondo(g, rect, cab, r.Label, r.Value);
                    r.X0 = cx; r.X1 = cx + cw; r.Y0 = y; r.Y1 = y + t.Alto;
                    // Escala y cuadrícula
                    double max = r.HistMax > 0 ? r.HistMax : Math.Max(1, System.Linq.Enumerable.Max(r.Hist) * 1.2);
                    RectangleF a = new RectangleF(cx + S(24), y + S(30), cw - S(30), t.Alto - S(38));
                    using (Pen pg = new Pen(Claro ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(50, 255, 255, 255), 1f))
                    using (var fs = Fnt(FontName, S(6.5f))) using (SolidBrush bs = new SolidBrush(gris))
                        for (int i = 0; i <= 2; i++) {
                            float gy = a.Bottom - a.Height * i / 2f; g.DrawLine(pg, a.X, gy, a.Right, gy);
                            double val = max * i / 2; Txt(g, val >= 100 ? val.ToString("N0") : val.ToString("0.#"), fs, bs, cx + S(3), gy - S(5));
                        }
                    int n = r.Hist.Length;
                    if (n > 1) {
                        var pts = new PointF[n];
                        for (int i = 0; i < n; i++) pts[i] = new PointF(a.X + a.Width * i / (n - 1), a.Bottom - (float)(Math.Min(1.0, Math.Max(0.0, r.Hist[i] / max))) * a.Height);
                        Color lc = Claro_(cab);
                        using (GraphicsPath gp = new GraphicsPath()) {
                            gp.AddLines(pts); gp.AddLine(a.Right, pts[n - 1].Y, a.Right, a.Bottom); gp.AddLine(a.Right, a.Bottom, a.X, a.Bottom); gp.CloseFigure();
                            using (SolidBrush fb = new SolidBrush(Color.FromArgb(70, lc))) g.FillPath(fb, gp);
                        }
                        using (Pen pl = new Pen(lc, S(1.6f))) { pl.LineJoin = LineJoin.Round; g.DrawLines(pl, pts); }
                    }
                }
            } else if (t.Tipo == 1) {
                var r = t.Filas[0];
                Color cab = r.Level == 2 ? CCrit : r.Level == 1 ? Color.FromArgb(200, 140, 20) : ColorTipo(r.Key);
                TileFondo(g, new RectangleF(x, y, w, t.Alto), cab, r.Label, r.Value);
                r.X0 = x; r.X1 = x + w; r.Y0 = y; r.Y1 = y + t.Alto;
                RectangleF bar = new RectangleF(x + S(8), y + S(32), w - S(16), S(6));
                using (GraphicsPath bp = Round(bar, S(3))) using (SolidBrush bb = new SolidBrush(Claro ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(55, 255, 255, 255))) g.FillPath(bb, bp);
                if (r.Frac > 0) {
                    RectangleF fl = new RectangleF(bar.X, bar.Y, Math.Max(S(6), bar.Width * (float)Math.Min(1, r.Frac)), bar.Height);
                    using (GraphicsPath fp = Round(fl, S(3))) using (SolidBrush fb = new SolidBrush(Claro_(cab))) g.FillPath(fb, fp);
                }
            } else {
                string gr = Grupo(t.Filas[0].Key);
                TileFondo(g, new RectangleF(x, y, w, t.Alto), ColorTipo(gr == "cal" ? "calendario" : gr == "red" ? "red_" : gr == "proc" ? "zz" : "volumen"), Idioma.T(NombreGrupo(gr)), "");
                if (gr == "proc") { }
                float yy = y + S(27);
                using (var fl = Fnt(FontName, S(8.5f))) using (var fv = Negrita(S(8.5f)))
                using (var fs = Fnt(FontName, S(7f)))
                using (SolidBrush bt = new SolidBrush(txt)) using (SolidBrush bg2 = new SolidBrush(gris)) {
                    foreach (var r in t.Filas) {
                        string lab = r.Label, sub = null; int tab = lab.IndexOf('\t'); if (tab >= 0) { sub = lab.Substring(tab + 1); lab = lab.Substring(0, tab); }
                        Txt(g, lab, fl, bg2, x + S(8), yy);
                        if (sub != null) Txt(g, sub, fs, bg2, x + S(12) + g.MeasureString(lab, fl).Width, yy + S(2));
                        float vw = g.MeasureString(r.Value, fv).Width;
                        using (SolidBrush bv = new SolidBrush(r.Level == 2 ? CCrit : r.Level == 1 ? CWarn : txt)) Txt(g, r.Value, fv, bv, x + w - S(8) - vw, yy);
                        r.X0 = x; r.X1 = x + w; r.Y0 = yy; r.Y1 = yy + S(20);
                        yy += S(20);
                    }
                }
            }
            y += t.Alto + S(8);
        }
    }

    void DibujarSep(Graphics g, string est, float x, float w, float y) {
        switch (est) {
            case "espacio": return;
            case "punteada":
                using (Pen p = new Pen(Velo(70), S(1))) { p.DashPattern = new float[] { 3, 3 }; g.DrawLine(p, x, y, x + w, y); } return;
            case "degradado":
                using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(x, y), new PointF(x + w + 1, y), Color.Transparent, Color.Transparent)) {
                    ColorBlend cb = new ColorBlend(); cb.Colors = new[] { Color.FromArgb(0, CAccent1), Color.FromArgb(170, CAccent1), Color.FromArgb(170, CAccent2), Color.FromArgb(0, CAccent2) };
                    cb.Positions = new[] { 0f, 0.3f, 0.7f, 1f }; lg.InterpolationColors = cb;
                    g.FillRectangle(lg, x, y - S(0.75f), w, S(1.5f));
                } return;
            case "acento":
                using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(x, y), new PointF(x + w + 1, y), CAccent1, CAccent2))
                using (GraphicsPath gp = Round(new RectangleF(x, y - S(1), w, S(2)), S(1))) g.FillPath(lg, gp);
                return;
            case "doble":
                using (Pen p = new Pen(Velo(45), S(1))) { g.DrawLine(p, x, y - S(1.5f), x + w, y - S(1.5f)); g.DrawLine(p, x, y + S(1.5f), x + w, y + S(1.5f)); } return;
            case "puntos":
                using (SolidBrush b = new SolidBrush(Velo(110))) for (int i = -1; i <= 1; i++) g.FillEllipse(b, x + w / 2 + i * S(9) - S(1.75f), y - S(1.75f), S(3.5f), S(3.5f));
                return;
            default:
                using (Pen sp = new Pen(Velo(40), S(1))) g.DrawLine(sp, x, y, x + w, y); return;
        }
    }
    float altoClimaAnt = 0;
    void DrawWeather(Graphics g, float pad, float w, ref float y, Font fc, SolidBrush bText, SolidBrush bLabel) {
        if (!HasWeather) return;
        if (Horizonte) { ClimaHorizonte(g, pad, w, ref y, bText, bLabel); return; }
        if (Bloques) PintarBloque(g, CajaClima(pad, w, y));
        // Lluvia o nieve continua detrás del clima (reloj monótono: cae en loop sin saltos)
        if (LluviaAnimada && Animando && altoClimaAnt > 0 && (cKind == 3 || cKind == 4 || cKind == 5)) {
            bool nieve = cKind == 5; float H = altoClimaAnt; float rel = Reloj;
            int n = nieve ? 26 : (cKind == 4 ? 34 : 28);
            Region viejo = g.Clip; RecortarClima(g, pad, w, y, H);
            using (Pen pl = new Pen(Color.FromArgb(Claro ? 70 : 60, 150, 200, 255), S(1.2f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (SolidBrush bn = new SolidBrush(Color.FromArgb(Claro ? 120 : 110, 255, 255, 255)))
                for (int i = 0; i < n; i++) {
                    float fx = ((i * 73) % 100) / 100f, vel = 0.7f + ((i * 37) % 10) / 20f;
                    float fy = ((rel * vel * (nieve ? 0.22f : 1.1f) + (i * 0.137f)) % 1f);
                    float px = pad + fx * w + (nieve ? (float)Math.Sin((rel * 0.9f + i) * 1.3f) * S(4) : -fy * S(10)), py = y + fy * H;
                    if (nieve) g.FillEllipse(bn, px, py, S(2.6f), S(2.6f)); else g.DrawLine(pl, px, py, px - S(2.5f), py + S(8));
                }
            g.Clip = viejo;
        }
        // Sol, nubes o estrellas muy suaves detrás del clima
        else if (LluviaAnimada && Animando && altoClimaAnt > 0) {
            float H = altoClimaAnt; float relc = Reloj * 0.33f; Region viejo = g.Clip; RecortarClima(g, pad, w, y, H);
            if (cKind == 0 || cKind == 1) {
                // Resplandor de sol que late y rayos que giran despacio
                float cx = pad + S(34), cy = y + S(30), rr = S(46) + (float)Math.Sin(relc * 6.28) * S(4);
                using (var gp = new GraphicsPath()) {
                    gp.AddEllipse(cx - rr * 2, cy - rr * 2, rr * 4, rr * 4);
                    using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(Claro ? 45 : 55, 255, 200, 70), SurroundColors = new[] { Color.FromArgb(0, 255, 200, 70) } }) g.FillPath(pb, gp);
                }
                using (Pen pr = new Pen(Color.FromArgb(Claro ? 30 : 24, 255, 215, 110), S(4))) {
                    pr.StartCap = pr.EndCap = LineCap.Round;
                    for (int i = 0; i < 8; i++) {
                        double an = relc * Math.PI * 0.5 + i * Math.PI / 4;
                        g.DrawLine(pr, cx + (float)Math.Cos(an) * rr * 0.55f, cy + (float)Math.Sin(an) * rr * 0.55f, cx + (float)Math.Cos(an) * rr * 1.5f, cy + (float)Math.Sin(an) * rr * 1.5f);
                    }
                }
            } else if (cKind == 2 || cKind == 6) {
                // Nubes que pasan lentamente
                for (int i = 0; i < 3; i++) {
                    float vel = 0.5f + i * 0.25f, fx = ((relc * vel + i * 0.37f) % 1f) * (w + S(120)) - S(60);
                    float ny = y + S(14) + i * S(30), nw = S(90) - i * S(14);
                    using (SolidBrush nb = new SolidBrush(Color.FromArgb(Claro ? 30 : 22, cKind == 6 ? 200 : 230, cKind == 6 ? 200 : 235, 245))) {
                        g.FillEllipse(nb, pad + fx, ny + nw * 0.15f, nw, nw * 0.38f);
                        g.FillEllipse(nb, pad + fx + nw * 0.2f, ny, nw * 0.45f, nw * 0.4f);
                        g.FillEllipse(nb, pad + fx + nw * 0.45f, ny + nw * 0.05f, nw * 0.38f, nw * 0.34f);
                    }
                }
            } else if (cKind == 7 || cKind == 8) {
                // Estrellas que titilan
                for (int i = 0; i < 18; i++) {
                    float fx = ((i * 61) % 100) / 100f, fy = ((i * 37) % 100) / 100f;
                    int a = (int)(40 + 90 * (0.5 + 0.5 * Math.Sin(relc * 12.56 + i * 1.7)));
                    float r2 = S(i % 3 == 0 ? 2.2f : 1.5f);
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(a, 255, 255, 235))) g.FillEllipse(sb, pad + fx * w, y + fy * H * 0.6f, r2, r2);
                }
            }
            g.Clip = viejo;
        }
        // Redibujar el borde del panel SOBRE la animación del clima (recortado a la banda del clima),
        // para que el borde superior y las esquinas nunca queden tapados ni dejen un hueco.
        if (LluviaAnimada && Animando && altoClimaAnt > 0) {
            Region vb = g.Clip; g.SetClip(new RectangleF(0, y, Width, altoClimaAnt + S(1)));
            RectangleF all2 = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var bp2 = Round(all2, Esquina)) {
                if (Relieve) {
                    using (var lb = new LinearGradientBrush(new PointF(0, all2.Y), new PointF(0, all2.Bottom + 1), Color.FromArgb(Claro ? 230 : 210, 255, 255, 255), Color.FromArgb(Claro ? 60 : 110, 0, 0, 0)))
                    using (var pr = new Pen(lb, 1f)) g.DrawPath(pr, bp2);
                    using (var pl = new Pen(Color.FromArgb(Claro ? 200 : 110, 255, 255, 255), 0.7f)) { float rr = Esquina; g.DrawLine(pl, all2.X + rr, all2.Y + 1.2f, all2.Right - rr, all2.Y + 1.2f); }
                } else if (Borde) using (var bd = new Pen(Velo(55), 1f)) g.DrawPath(bd, bp2);
            }
            g.Clip = vb;
        }
        using (var fbig = Fnt(FontBold, S(26f)))
        using (var fdesc = Fnt(FontBold, S(9.5f)))
        using (var fsm = Fnt(FontName, S(8f)))
        using (var fd = Fnt(FontName, S(8f)))
        using (var fmx = Fnt(FontBold, S(9f)))
        using (var fmn = Fnt(FontName, S(8f)))
        using (StringFormat c = new StringFormat())
        using (StringFormat rt = new StringFormat()) {
            c.Alignment = StringAlignment.Center;
            rt.Alignment = StringAlignment.Far;

            rClima = new RectangleF(pad, y, w, 0);
            // Bloque actual: ícono grande + temperatura | lugar, estado y detalles
            DrawWeatherIcon(g, cKind, pad + S(20), y + S(28), S(38));
            string t = double.IsNaN(cTemp) ? "--°" : Math.Round(cTemp) + "°";
            Txt(g, t, fbig, bText, pad + S(44), y + S(6));
            RectangleF der = new RectangleF(pad, y + S(6), w, S(16));
            Txt(g, wTitle, fsm, bLabel, der, rt);
            der.Y += S(15); der.Height = S(18);
            Txt(g, cDesc, fdesc, bText, der, rt);
            der.Y += S(19); der.Height = S(16);
            Txt(g, cExtra, fsm, bLabel, der, rt);
            y += S(60);
            using (Pen sp = new Pen(Velo(40), S(1))) g.DrawLine(sp, pad, y + S(5), pad + w, y + S(5));
            y += S(12);

            // Por hora (al tocar el clima) o la semana
            if (VerHoras && hLbl != null && hLbl.Length > 0) {
                int nh = hLbl.Length; float ch = w / nh;
                using (SolidBrush bAgua = new SolidBrush(Claro ? Color.FromArgb(2, 132, 199) : Color.FromArgb(110, 190, 255)))
                for (int i = 0; i < nh; i++) {
                    float cx = pad + ch * i + ch / 2;
                    if (i == 0) MarcarColumna(g, pad, ch, y, S(66) + S(BARRA_DIA) - S(4));   // ahora
                    RectangleF col = new RectangleF(pad + ch * i, y + S(2), ch, S(14));
                    Txt(g, hLbl[i], fd, i == 0 ? bText : bLabel, col, c);
                    DrawWeatherIcon(g, hKinds[i], cx, y + S(27), S(20));
                    Txt(g, Math.Round(hTemp[i]) + "°", fmx, bText, new RectangleF(col.X, y + S(38), ch, S(14)), c);
                    if (hLluvia != null && hLluvia[i] >= 10) Txt(g, hLluvia[i] + "%", fmn, bAgua, new RectangleF(col.X, y + S(51), ch, S(14)), c);
                }
                y += S(66) + S(BARRA_DIA);
                rClima.Height = y - rClima.Y; altoClimaAnt = rClima.Height;
                if (!Bloques && (Paneles || rows.Count > 0)) using (Pen sp = new Pen(Velo(40), S(1))) g.DrawLine(sp, pad, y + S(5), pad + w, y + S(5));
                y += S(12);
                return;
            }
            int n = wDays.Length;
            float cw = w / n;
            for (int i = 0; i < n; i++) {
                float cx = pad + cw * i + cw / 2;
                if (i == 0) MarcarColumna(g, pad, cw, y, S(66) + S(BARRA_DIA));   // hoy
                RectangleF col = new RectangleF(pad + cw * i, y + S(2), cw, S(14));
                Txt(g, wDays[i], fd, i == 0 && !Paneles ? bText : bLabel, col, c);
                DrawWeatherIcon(g, wKinds[i], cx, y + S(27), S(20));
                Txt(g, Math.Round(wMax[i]) + "°", fmx, bText, new RectangleF(col.X, y + S(38), cw, S(14)), c);
                Txt(g, Math.Round(wMin[i]) + "°", fmn, bLabel, new RectangleF(col.X, y + S(51), cw, S(14)), c);
                BarraDia(g, cx, Math.Min(cw - S(10), S(30)), y + S(66), wMin[i], wMax[i]);
            }
            y += S(66) + S(BARRA_DIA);
            rClima.Height = y - rClima.Y; altoClimaAnt = rClima.Height;
            if (!Bloques && (Paneles || rows.Count > 0)) using (Pen sp = new Pen(Velo(40), S(1))) g.DrawLine(sp, pad, y + S(5), pad + w, y + S(5));
            y += S(12);
        }
    }
    // Pronóstico por hora: se muestra al tocar el clima
    public bool VerHoras = false;
    string[] hLbl; int[] hKinds; double[] hTemp; int[] hLluvia;
    RectangleF rClima = RectangleF.Empty;
    public void SetHours(string[] l, int[] k, double[] t, int[] lluvia) { hLbl = l; hKinds = k; hTemp = t; hLluvia = lluvia; }
    public string Alert = "";
    public bool Blink = false;
    public int PanelWidth = 290;
    public string FontName = "Segoe UI";
    public float Escala = 1.0f;
    public Color CText = Color.White, CLabel = Color.FromArgb(140, 150, 163), CAccent1 = Color.FromArgb(79, 195, 247),
                 CAccent2 = Color.FromArgb(124, 140, 255), CWarn = Color.FromArgb(255, 181, 71), CCrit = Color.FromArgb(255, 90, 95),
                 CTrack = Color.FromArgb(38, 43, 51), CSep = Color.FromArgb(37, 42, 49);

    public DashPanel() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }
    public static Color Hex(string h) { try { return ColorTranslator.FromHtml(h); } catch { return Color.White; } }

    public void Clear() { rows.Clear(); SepPendiente = null; }
    public bool Paneles = false;   // estilo "Paneles": cada métrica en un recuadro con encabezado de color (como OCCT)
    public void Clave(string k) { if (rows.Count > 0) rows[rows.Count - 1].Key = k; }
    public bool LluviaAnimada = true;
    public void AddRow(string label, string value, double frac, int level, double[] hist, bool compact, bool gap) {
        AddRowMax(label, value, frac, level, hist, compact, gap, 0);
    }
    // Separador elegido por el usuario: se aplica a la próxima fila. Sin separadores automáticos, solo cuentan los del usuario.
    public string SepPendiente = null; public bool SepAuto = true;
    public void AddRowMax(string label, string value, double frac, int level, double[] hist, bool compact, bool gap, double histMax) {
        Row r = new Row(); r.HistMax = histMax; r.Label = label; r.Value = value; r.Frac = frac; r.Level = level; r.Hist = hist; r.Compact = compact; r.Gap = gap;
        if (!SepAuto) r.Gap = false;
        if (SepPendiente != null) { r.Gap = rows.Count > 0; r.Sep = SepPendiente; SepPendiente = null; }
        r.Bloque = bloqueSig; if (Bloques && rows.Count > 0 && rows[rows.Count - 1].Bloque != r.Bloque) r.Gap = false;
        rows.Add(r);
    }
    float S(float v) { return v * Escala; }
    // Redondeo de las esquinas del panel. Los mini widgets fijan EscalaBorde para que sea igual en todos, tengan el tamaño que tengan
    public float EscalaBorde = 0;
    // Margen entre el borde y el contenido: al agrandar un mini widget no crece (al achicarlo sí se reduce, para que entre el texto)
    float Margen(float v) { return v * (EscalaBorde > 0 ? Math.Min(Escala, EscalaBorde) : Escala); }
    float Esquina { get { return (Horizonte || Vidrio ? 20 : 12) * (EscalaBorde > 0 ? EscalaBorde : Escala); } }

    // Alto pedido (mini widgets): lo que sobra se reparte entre los gráficos; si no hay gráficos, el contenido queda centrado
    float extraGraf = 0, correrY = 0;
    public void DoneAlto(float alto) {
        extraGraf = 0; correrY = 0; extraEscena = 0; Done();
        float sobra = alto - Height; if (sobra < 1) return;
        int n = 0;
        if (Paneles) { foreach (var t in ArmarTiles()) if (t.Tipo == 0) n++; }
        else foreach (Row r in rows) if (r.Hist != null && !r.Compact) n++;
        if (n > 0) extraGraf = sobra / n; else if (Horizonte && HasWeather) extraEscena = sobra; else correrY = sobra / 2;
        Done();
    }
    public void Done() {
        float y = correrY * 2 + (Paneles ? S(16) : Margen(16)) + (Header ? S(26) : 0) + MediaHeight() + WeatherHeight();
        if (Alert != null && Alert.Length > 0) {
            using (var f = Negrita(S(9))) {
                Size sz = TextRenderer.MeasureText(Alert, f, new Size((int)(S(PanelWidth) - S(56)), 0), TextFormatFlags.WordBreak);
                y += sz.Height + S(20) + S(10);
            }
        }
        if (Paneles) {
            y += S(38) - (Header ? S(26) : 0) + (HasWeather ? S(30) : 0);
            foreach (var t in ArmarTiles()) y += t.Alto + S(8);
            y += S(6);
            Size = new Size((int)S(PanelWidth), (int)y); Invalidate(); return;
        }
        Row previa = null;
        foreach (Row r in rows) { y += Antes(r, previa) + AltoFila(r); previa = r; }
        y += FinBloques;
        y += Margen(12);
        Size = new Size((int)S(PanelWidth), (int)y);
        Invalidate();
    }

    static GraphicsPath Round(RectangleF r, float rad) {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    Color LevelColor(int lv) { return lv == 2 ? CCrit : (lv == 1 ? CWarn : CAccent1); }

    protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics, false, 255); }

    // Imagen con transparencia por píxel (para el modo vidrio)
    static Color Mezcla(Color a, Color b, float k) { return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k)); }
    public bool Borde = true;
    public bool Relieve = true;   // brillo arriba, sombra abajo y borde biselado   // línea fina alrededor del panel
    public int Sombra = 0;   // px de sombra alrededor (0 = sin sombra)
    public string HitTestGlass(int x, int y) { return HitTest(x - Sombra, y - Sombra); }
    // La parte que no cambia entre cuadros (sombra, vidrio, desenfoque y relieve) se arma una vez y se guarda
    Bitmap capaFondo; string firmaFondo = "";
    public Bitmap RenderBitmap(int bgAlpha) {
        int m = Math.Max(0, Sombra);
        int bw = Math.Max(1, Width + m * 2), bh = Math.Max(1, Height + m * 2);
        string firma = bw + "x" + bh + "|" + m + "|" + bgAlpha + "|" + BackColor.ToArgb() + "|" + Luz + "|" + Relieve + Borde + Claro + Horizonte + Vidrio + Tono + "/" + Esquina + "|" + (Backdrop == null ? 0 : Backdrop.GetHashCode());
        if (capaFondo == null || firma != firmaFondo) {
            if (capaFondo != null) capaFondo.Dispose();
            capaFondo = ArmarFondo(bw, bh, m, bgAlpha); firmaFondo = firma;
        }
        Bitmap bmp = new Bitmap(bw, bh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(bmp)) {
            g.CompositingMode = CompositingMode.SourceCopy; g.DrawImageUnscaled(capaFondo, 0, 0); g.CompositingMode = CompositingMode.SourceOver;
            g.TranslateTransform(m, m);
            Draw(g, true, bgAlpha, true, false);
        }
        return bmp;
    }
    Bitmap ArmarFondo(int bw, int bh, int m, int bgAlpha) {
        Bitmap bmp = new Bitmap(bw, bh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(bmp)) {
            g.Clear(Color.Transparent);
            // Borde suave del desenfoque: alrededor del panel el fondo pasa de borroso a nítido de a poco,
            // así no queda un marco nítido entre el panel y su sombra
            if (m > 0 && !Vidrio && Backdrop != null && Backdrop.Width > Width) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int i = m; i >= 2; i -= 2) {
                    float k = 1f - (float)i / m;
                    using (GraphicsPath fp = Round(new RectangleF(m - i, m - i, Width + i * 2, Height + i * 2), Esquina + i))
                    using (System.Drawing.Imaging.ImageAttributes ia = new System.Drawing.Imaging.ImageAttributes()) {
                        var cm = new System.Drawing.Imaging.ColorMatrix(); cm.Matrix33 = 0.5f * k;
                        ia.SetColorMatrix(cm);
                        Region old = g.Clip; g.SetClip(fp);
                        g.DrawImage(Backdrop, new Rectangle(0, 0, Backdrop.Width, Backdrop.Height), 0, 0, Backdrop.Width, Backdrop.Height, GraphicsUnit.Pixel, ia);
                        g.Clip = old;
                    }
                }
            }
            if (m > 0) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // Halo suave y parejo: apenas corrido hacia abajo (sin correrlo al costado) y muy tenue,
                // para que sea una sombra difusa y no parezca otro panel detrás.
                float offY = m * 0.16f;
                for (int i = m; i >= 1; i--) {
                    float k = (float)i / m;
                    int a = (int)((Relieve ? 20 : 14) * (1 - k) * (1 - k)) + 1;
                    RectangleF r = new RectangleF(m - i, m - i + offY, Width + i * 2, Height + i * 2);
                    using (GraphicsPath sp = Round(r, Esquina + i))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(Math.Min(255, a), 0, 0, 0))) g.FillPath(sb, sp);
                }
            }
            g.TranslateTransform(m, m);
            Draw(g, true, bgAlpha, false, true);
        }
        return bmp;
    }

    void Draw(Graphics g, bool glass, int bgAlpha) { Draw(g, glass, bgAlpha, false, false); }
    // sinFondo: el vidrio ya está en la capa guardada; soloFondo: dibujar solo el vidrio (para guardarlo)
    void Draw(Graphics g, bool glass, int bgAlpha, bool sinFondo, bool soloFondo) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (glass) {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            RectangleF all = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            if (!sinFondo)
            using (GraphicsPath bp = Round(all, Esquina))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(Math.Max(1, Math.Min(255, bgAlpha)), ConLuz(BackColor, Luz))))
            using (Pen bd = new Pen(Velo(55), 1f)) {
                if (Backdrop != null) {
                    Region old = g.Clip;
                    g.SetClip(bp);
                    // El fondo desenfocado cubre toda la ventana (panel + sombra): se dibuja corrido por el margen
                    if (Backdrop.Width > Width) g.DrawImage(Backdrop, -Sombra, -Sombra, Backdrop.Width, Backdrop.Height);
                    else g.DrawImage(Backdrop, 0, 0, Width, Height);
                    g.Clip = old;
                }
                if (Horizonte) FondoHorizonte(g, bp, all, bgAlpha); else g.FillPath(bg, bp);
                if (Horizonte) { }
                else if (Relieve) {
                    // Brillo suave arriba (la luz viene de arriba) y oscurecido abajo: el panel parece sobresalir
                    RectangleF arriba = new RectangleF(all.X, all.Y, all.Width, all.Height * 0.45f);
                    using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(0, all.Y), new PointF(0, all.Y + arriba.Height + 1),
                                                                            Color.FromArgb(Claro ? 70 : 34, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))) {
                        Region old = g.Clip; g.SetClip(bp); g.FillRectangle(lg, arriba); g.Clip = old;
                    }
                    RectangleF abajo = new RectangleF(all.X, all.Bottom - all.Height * 0.25f, all.Width, all.Height * 0.25f);
                    using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(0, abajo.Y - 1), new PointF(0, all.Bottom + 1),
                                                                            Color.FromArgb(0, 0, 0, 0), Color.FromArgb(Claro ? 18 : 40, 0, 0, 0))) {
                        Region old = g.Clip; g.SetClip(bp); g.FillRectangle(lg, abajo); g.Clip = old;
                    }
                    // Borde biselado: claro arriba, oscuro abajo
                    using (LinearGradientBrush lb = new LinearGradientBrush(new PointF(0, all.Y), new PointF(0, all.Bottom + 1),
                                                                            Color.FromArgb(Claro ? 230 : 210, 255, 255, 255), Color.FromArgb(Claro ? 60 : 110, 0, 0, 0)))
                    using (Pen pr = new Pen(lb, 1f)) g.DrawPath(pr, bp);
                    // Línea de luz bien marcada en el canto de arriba
                    using (Pen pl = new Pen(Color.FromArgb(Claro ? 200 : 110, 255, 255, 255), 0.7f)) {
                        float rr = Esquina;
                        g.DrawLine(pl, all.X + rr, all.Y + 1.2f, all.Right - rr, all.Y + 1.2f);
                    }
                } else if (Borde) g.DrawPath(bd, bp);
            }
        } else {
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
        }
        if (soloFondo) return;
        float pad = Paneles ? Margen(12) + S(6) : Margen(18), w = S(PanelWidth) - pad * 2, y = (Paneles ? S(16) : Margen(16)) + correrY;

        using (var ft = Negrita(S(8.5f)))
        using (var fc = Fnt(FontName, S(9f)))
        using (var fl = Horizonte ? Negrita(S(9.5f)) : Fnt(FontName, S(9.5f)))
        using (var fv = Negrita(S(12f)))
        using (var fa = Negrita(S(9f)))
        using (SolidBrush bText = new SolidBrush(CText))
        // Etiquetas más claras (antes eran grises y costaban leerse sobre fondos con detalle)
        using (SolidBrush bLabel = new SolidBrush(Mezcla(CLabel, CText, Claro ? 0.35f : 0.55f)))
        using (StringFormat right = new StringFormat()) {
            right.Alignment = StringAlignment.Far;

            if (Paneles) {
                // Barra de título roja de punta a punta
                RectangleF hb = new RectangleF(S(1), S(1), S(PanelWidth) - S(2), S(36));
                using (GraphicsPath hp = new GraphicsPath()) {
                    float rr = Esquina * 14 / 12 * 2;
                    hp.AddArc(hb.X, hb.Y, rr, rr, 180, 90); hp.AddArc(hb.Right - rr, hb.Y, rr, rr, 270, 90);
                    hp.AddLine(hb.Right, hb.Bottom, hb.X, hb.Bottom); hp.CloseFigure();
                    using (SolidBrush hbB = new SolidBrush(Color.FromArgb(235, 200, 32, 40))) g.FillPath(hbB, hp);
                }
                using (var fh = Negrita(S(11.5f))) using (SolidBrush bw = new SolidBrush(Color.White)) Txt(g, "RADAR PC", fh, bw, pad - S(2), S(10));
                using (SolidBrush bh = new SolidBrush(Color.FromArgb(235, 255, 225, 225)))
                    Txt(g, DateTime.Now.ToString(S(PanelWidth) < S(270) ? "HH:mm" : "ddd d MMM · HH:mm", new System.Globalization.CultureInfo(Idioma.Ingles ? "en-US" : "es-AR")), fc, bh, new RectangleF(pad, S(11), w + S(4), S(20)), right);
                y = S(46) + correrY;
                if (HasWeather) {
                    float hW = WeatherHeight() - S(14);
                    TileFondo(g, new RectangleF(pad - S(6), y, w + S(12), S(22) + hW + S(4)), Color.FromArgb(14, 116, 166), Idioma.T("Clima"), "");
                    y += S(28);
                }
            } else
            // Encabezado opcional: punto de color, título y reloj
            if (Header) {
                using (SolidBrush dot = new SolidBrush(Alert.Length > 0 ? CCrit : CAccent1))
                    g.FillEllipse(dot, pad, y + S(5), S(7), S(7));
                using (SolidBrush bt = new SolidBrush(CAccent1)) Txt(g, Title, ft, bt, pad + S(13), y + S(1));
                Txt(g, DateTime.Now.ToString("HH:mm"), fc, bLabel, new RectangleF(pad, y, w, S(20)), right);
                y += S(26);
            }
            DrawMedia(g, pad, w, ref y, bText, bLabel);
            DrawWeather(g, pad, w, ref y, fc, bText, bLabel);

            // Cartel de alarma
            if (Alert != null && Alert.Length > 0) {
                Size sz = TextRenderer.MeasureText(Alert, fa, new Size((int)(w - S(20)), 0), TextFormatFlags.WordBreak);
                RectangleF box = new RectangleF(pad, y, w, sz.Height + S(20));
                int a = Blink ? 90 : 45;
                using (GraphicsPath p = Round(box, S(8)))
                using (SolidBrush bb = new SolidBrush(Color.FromArgb(a, CCrit)))
                using (Pen pn = new Pen(Color.FromArgb(Blink ? 230 : 140, CCrit), S(1.2f))) {
                    g.FillPath(bb, p); g.DrawPath(pn, p);
                }
                using (SolidBrush bc = new SolidBrush(Blink ? Color.White : CCrit))
                    Txt(g, Alert, fa, bc, new RectangleF(box.X + S(10), box.Y + S(10), box.Width - S(20), box.Height));
                y += box.Height + S(10);
            }

            if (Paneles) { DibujarTiles(g, pad - S(6), w + S(12), y + S(2)); return; }
            if (Bloques) DibujarBloques(g, pad, w, y);
            Row antRow = null;
            foreach (Row r in rows) {
                if (antRow != null) antRow.Y1 = y;
                if (r.Gap) DibujarSep(g, r.Sep, pad, w, y + S(5));
                y += Antes(r, antRow);
                r.Y0 = y; r.Y1 = y + S(40); antRow = r;
                Color lc = LevelColor(r.Level);
                if (r.Compact) {
                    string cl = r.Label, cs = null; int ct = cl.IndexOf('\t');
                    if (ct >= 0) { cs = cl.Substring(ct + 1); cl = cl.Substring(0, ct); }
                    Txt(g, cl, fc, bLabel, pad, y + S(3));
                    if (!string.IsNullOrEmpty(cs)) {
                        float cw = g.MeasureString(cl, fc).Width;
                        using (var fsub = Fnt(FontName, S(7.5f)))
                        using (SolidBrush bs = new SolidBrush(ColorSecundario))
                            Txt(g, cs, fsub, bs, pad + cw + S(2), y + S(5));
                    }
                    using (SolidBrush bv = new SolidBrush(r.Level > 0 ? lc : CText))
                    using (var fs = Negrita(S(10f)))
                        Txt(g, r.Value, fs, bv, new RectangleF(pad, y + S(1), w, S(22)), right);
                    y += S(24);
                    continue;
                }
                string lab = r.Label, sub = null;
                int tab = lab.IndexOf('\t');
                if (tab >= 0) { sub = lab.Substring(tab + 1); lab = lab.Substring(0, tab); }
                if (r.Grande) {   // número grande, sin gráfico
                    Txt(g, lab, fl, Horizonte ? bText : bLabel, pad, y + S(12));
                    using (var fg = Negrita(S(18f))) Txt(g, r.Value, fg, bText, new RectangleF(pad, y + S(2), w + S(3), S(34)), right);
                    y += AltoFila(r); continue;
                }
                float sangria = 0;
                if (r.Punto != Color.Empty) { sangria = S(11); using (var bp = new SolidBrush(r.Punto)) g.FillEllipse(bp, pad + S(1), y + S(8), S(6.5f), S(6.5f)); }
                Txt(g, lab, fl, Horizonte ? bText : bLabel, pad + sangria, y + S(3));
                float vw = g.MeasureString(r.Value, fv).Width;
                if (!string.IsNullOrEmpty(sub)) {
                    // Nombre del componente (ej. el modelo de la placa de video), chico y tenue al lado de la etiqueta
                    float lw = g.MeasureString(lab, fl).Width + sangria;
                    using (var fsub = Fnt(FontName, S(7.5f)))
                    using (SolidBrush bs = new SolidBrush(ColorSecundario))
                    using (StringFormat el = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
                        Txt(g, sub, fsub, bs, new RectangleF(pad + lw + S(6), y + S(5), Math.Max(0, w - lw - vw - S(14)), S(16)), el);
                }
                using (SolidBrush bv = new SolidBrush(r.Level > 0 ? lc : r.Tenue ? ColorReposo : CText))
                    Txt(g, r.Value, fv, bv, new RectangleF(pad, y - S(1), w, S(24)), right);
                y += S(22);

                if (r.Hist != null) {
                    bool conPie = r.Pie != null && extraGraf > S(26);
                    RectangleF area = new RectangleF(pad, y, w, S(20) + extraGraf - (conPie ? S(20) : 0));
                    double max = 0.5;
                    if (r.HistMax > 0) max = r.HistMax;
                    else foreach (double h in r.Hist) if (h > max) max = h;
                    int n = r.Hist.Length;
                    if (n > 1) {
                        PointF[] line = Linea(area, r.Hist, r.HistMin, max, S(1), S(3));
                        Color c1 = r.Level > 0 ? lc : CAccent1, c2 = r.Level > 0 ? lc : CAccent2;
                        if (r.Hist2 != null) c1 = c2 = ColorUso;
                        bool cal = !Horizonte && r.Calor && r.Hist2 == null; if (cal) c1 = c2 = ColorCalor(r.Hist[n - 1], r);
                        if (Horizonte) GraficoHorizonte(g, area, line, c1, c2, r.Level > 0 || r.Hist2 != null, r);
                        else {
                        // Guía punteada a la mitad, muy suave
                        using (Pen guia = new Pen(Velo(22), S(1))) { guia.DashPattern = new float[] { 2, 4 }; g.DrawLine(guia, area.X, area.Y + area.Height / 2, area.Right, area.Y + area.Height / 2); }
                        Region viejo = g.Clip; g.SetClip(new RectangleF(area.X - S(2), area.Y - S(4), area.Width + S(6), area.Height + S(4)), CombineMode.Intersect);
                        using (GraphicsPath curva = new GraphicsPath()) {
                            curva.AddCurve(line, 0.35f);
                            // Relleno: degradé de arriba (color) a abajo (transparente)
                            using (GraphicsPath relleno = (GraphicsPath)curva.Clone()) {
                                relleno.AddLine(area.Right, line[n - 1].Y, area.Right, area.Bottom); relleno.AddLine(area.Right, area.Bottom, area.X, area.Bottom); relleno.CloseFigure();
                                using (LinearGradientBrush fill = new LinearGradientBrush(new PointF(0, area.Y - 1), new PointF(0, area.Bottom + 1), Color.FromArgb(70, c1), Color.FromArgb(0, c2)))
                                    g.FillPath(fill, relleno);
                            }
                            // Brillo suave debajo de la línea y la línea con degradé de izquierda a derecha
                            using (LinearGradientBrush lgb = cal ? PincelCalor(area, r) : new LinearGradientBrush(new PointF(area.X - 1, 0), new PointF(area.Right + 1, 0), c2, c1)) {
                                using (Pen glow = new Pen(Color.FromArgb(28, c1), S(3f))) { glow.LineJoin = LineJoin.Round; glow.StartCap = glow.EndCap = LineCap.Round; g.DrawPath(glow, curva); }
                                using (Pen pl = new Pen(lgb, S(1.5f))) { pl.LineJoin = LineJoin.Round; pl.StartCap = pl.EndCap = LineCap.Round; g.DrawPath(pl, curva); }
                            }
                        }
                        g.Clip = viejo;
                        // Punto en el valor actual, con un halo
                        PointF ult = line[n - 1];
                        using (SolidBrush halo = new SolidBrush(Color.FromArgb(60, c1))) g.FillEllipse(halo, ult.X - S(4), ult.Y - S(4), S(8), S(8));
                        using (SolidBrush pto = new SolidBrush(c1)) g.FillEllipse(pto, ult.X - S(2.2f), ult.Y - S(2.2f), S(4.4f), S(4.4f));
                        using (SolidBrush brillo = new SolidBrush(Color.FromArgb(220, 255, 255, 255))) g.FillEllipse(brillo, ult.X - S(0.9f), ult.Y - S(0.9f), S(1.8f), S(1.8f));
                        }
                        SegundaLinea(g, area, r);
                        if (conPie) {
                            var pp = r.Pie.Split('\t'); string iz = Idioma.T("Promedio") + " " + pp[0], de = Idioma.T("Mínimo") + " " + pp[1];
                            if (g.MeasureString(iz + de, fc).Width > w - S(6)) { iz = "Prom. " + pp[0]; de = "Mín. " + pp[1]; }
                            Txt(g, iz, fc, bLabel, new RectangleF(pad, area.Bottom + S(4), w, S(18)));
                            Txt(g, de, fc, bLabel, new RectangleF(pad, area.Bottom + S(4), w, S(18)), right);
                        }
                    }
                    if (!Horizonte) using (Pen base0 = new Pen(Velo(18), S(1))) g.DrawLine(base0, area.X, area.Bottom, area.Right, area.Bottom);
                    y += S(26) + extraGraf;
                } else if (r.Frac >= 0) {
                    RectangleF track = new RectangleF(pad, y + S(2), w, S(6));
                    using (GraphicsPath tp = Round(track, S(3)))
                    using (SolidBrush tb = new SolidBrush(CTrack)) g.FillPath(tb, tp);
                    float fw = (float)Math.Max(0, Math.Min(1, r.Frac)) * w;
                    if (fw >= S(6)) {
                        RectangleF fr = new RectangleF(pad, y + S(2), fw, S(6));
                        Color c1 = r.Level > 0 ? lc : CAccent1, c2 = r.Level > 0 ? lc : CAccent2;
                        using (GraphicsPath fp = Round(fr, S(3)))
                        using (LinearGradientBrush lb = new LinearGradientBrush(new PointF(pad - 1, 0), new PointF(pad + w + 1, 0), c1, c2))
                            g.FillPath(lb, fp);
                    }
                    y += S(14);
                } else {
                    y += S(4);
                }
            }
        }
    }
}