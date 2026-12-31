// Radar PC — Tema "Horizonte": tarjeta clara de vidrio, esquinas bien redondas y un paisaje.
// En el clima, el sol (o la luna, o las nubes) asoma detrás de una loma blanca; en las métricas, el propio gráfico es la loma
// y el valor actual es un solcito.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

public partial class DashPanel {
    public bool Horizonte = false;
    public int Tono = 0;   // 0 claro, 1 gris, 2 negro
    static Color[] T(params string[] h) { var a = new Color[h.Length]; for (int i = 0; i < h.Length; i++) a[i] = Hex(h[i]); return a; }
    // cielo arriba, cielo abajo, loma arriba, loma abajo, relleno del gráfico arriba, relleno abajo
    static readonly Color[][] Tonos = {
        T("#D9E0EB", "#F3F5F9", "#FFFFFF", "#F7F9FC", "#FFFFFF", "#FAFBFD"),
        T("#6C7A90", "#4C566A", "#2D333E", "#252A33", "#2A303A", "#242A33"),
        T("#262B35", "#13161B", "#0B0D10", "#050607", "#0A0B0E", "#060708") };
    Color Tn(int i, int a) {
        Color c = Tonos[Tono][i];
        // Brillo del panel: con tope, para que las letras se sigan leyendo
        if (Luz > 0) c = Mezcla(c, Color.White, Luz * (Tono == 0 ? 0.6f : 0.2f));
        else if (Luz < 0) c = Mezcla(c, Color.Black, -Luz * (Tono == 0 ? 0.22f : 0.6f));
        return Color.FromArgb(a, c);
    }
    int Filo { get { return Tono == 0 ? 150 : Tono == 1 ? 46 : 38; } }
    float extraEscena = 0;   // alto de más (mini widget estirado): se lo queda el cielo

    public static int TonoDe(string estilo) { return estilo == "horizonte_gris" ? 1 : estilo == "horizonte_negro" ? 2 : 0; }
    public static string ColorHorizonte(string k, int tono) {
        string v; if (!ColoresHorizonte.TryGetValue(k, out v)) return null;
        if (tono == 0) return v;
        switch (k) {   // versiones oscuras: letras claras y colores más vivos
            case "color_fondo": return tono == 1 ? "#3A414D" : "#0E1013"; case "color_texto": return "#F3F5F8"; case "color_etiqueta": return tono == 1 ? "#BCC3CE" : "#A6AEBA";
            case "color_pista": return tono == 1 ? "#5B6473" : "#2B303A"; case "color_acento1": return "#FFB938"; case "color_acento2": return "#74ABF2";
            case "color_advertencia": return "#FFA45C"; default: return "#FF7A78";
        }
    }
    static readonly Dictionary<string, string> ColoresHorizonte = new Dictionary<string, string> {
        { "color_fondo", "#EEF1F6" }, { "color_texto", "#1B1E24" }, { "color_etiqueta", "#4A515C" }, { "color_pista", "#CDD4DE" },
        { "color_acento1", "#F59E0B" }, { "color_acento2", "#4F8FE0" }, { "color_advertencia", "#C2410C" }, { "color_critico", "#DC2626" } };

    const float ALTO_CLIMA = 215;
    float AltoClimaHorizonte() { return S(ALTO_CLIMA) + extraEscena + (rows.Count > 0 ? S(10) : 0); }

    // Cielo: de un celeste grisáceo arriba a casi blanco abajo
    void FondoHorizonte(Graphics g, GraphicsPath borde, RectangleF all, int alfa) {
        int a = Math.Max(1, Math.Min(255, alfa));
        using (var lg = new LinearGradientBrush(new PointF(0, all.Y - 1), new PointF(0, all.Bottom + 1), Tn(0, a), Tn(1, a))) g.FillPath(lg, borde);
        using (var p = new Pen(Color.FromArgb(Filo, 255, 255, 255), 1f)) g.DrawPath(p, borde);
    }

    static string Momento() {
        int h = DateTime.Now.Hour;
        if (Idioma.Ingles) return h < 6 ? "Night" : h < 12 ? "Morning" : h < 20 ? "Afternoon" : "Evening";
        return h < 6 ? "Madrugada" : h < 12 ? "Mañana" : h < 20 ? "Tarde" : "Noche";
    }

    // ---- Letras suaves (todos los temas): el texto se dibuja a 4 veces el tamaño y se reduce. Así todos los trazos quedan parejos
    // (el suavizado común de Windows deja unos oscuros y otros lavados en tamaños chicos). Cada texto se arma una vez y se guarda.
    static readonly Dictionary<string, Bitmap> letras = new Dictionary<string, Bitmap>();
    const int SM = 4, BORDE = 3;
    static bool SoloLetras(string s) { foreach (char c in s) if (c >= 0x2100) return false; return true; }   // símbolos y emojis: con el método común
    void Txt(Graphics g, string s, Font f, Brush b, float x, float y) { if (!Suave(g, s, f, b, new RectangleF(x, y, 0, 0), null)) g.DrawString(s, f, b, x, y); }
    void Txt(Graphics g, string s, Font f, Brush b, RectangleF r) { if (!Suave(g, s, f, b, r, null)) g.DrawString(s, f, b, r); }
    void Txt(Graphics g, string s, Font f, Brush b, RectangleF r, StringFormat fmt) { if (!Suave(g, s, f, b, r, fmt)) g.DrawString(s, f, b, r, fmt); }
    bool Suave(Graphics g, string s, Font f, Brush b, RectangleF r, StringFormat fmt) {
        var sb = b as SolidBrush;
        if (sb == null || string.IsNullOrEmpty(s) || !SoloLetras(s)) return false;
        try {
            float em = f.SizeInPoints * g.DpiY / 72f;
            // La posición fina se redondea a un cuarto de píxel; el resto se pega en píxeles enteros
            float fx = (float)Math.Floor(r.X * SM) / SM; int ix = (int)Math.Floor(fx), iy = (int)Math.Round(r.Y); int sub = (int)Math.Round((fx - ix) * SM);
            string k = s + "|" + f.Name + "|" + (int)f.Style + "|" + em + "|" + sub + "|" + sb.Color.ToArgb() + "|" + r.Width + "|" + r.Height + "|" + (fmt == null ? "" : (int)fmt.Alignment + "," + (int)fmt.LineAlignment + "," + (int)fmt.FormatFlags + "," + (int)fmt.Trimming);
            Bitmap t;
            if (!letras.TryGetValue(k, out t)) {
                if (letras.Count > 300) { foreach (var v in letras.Values) v.Dispose(); letras.Clear(); }
                t = ArmarLetras(s, f, em, sb.Color, r, sub, fmt); letras[k] = t;
            }
            var st = g.Save();
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(t, new Rectangle(ix - BORDE, iy - BORDE, t.Width, t.Height), 0, 0, t.Width, t.Height, GraphicsUnit.Pixel);
            g.Restore(st);
            return true;
        } catch { return false; }
    }
    static Bitmap ArmarLetras(string s, Font f, float em, Color c, RectangleF r, int sub, StringFormat fmt) {
        using (var grande = new Font(f.FontFamily, em * SM, f.Style, GraphicsUnit.Pixel)) {
            SizeF med;
            using (var b1 = new Bitmap(1, 1)) using (var g1 = Graphics.FromImage(b1)) med = r.Width > 0 ? g1.MeasureString(s, grande, new SizeF(r.Width * SM, r.Height * SM), fmt ?? StringFormat.GenericDefault) : g1.MeasureString(s, grande);
            int w = (int)Math.Ceiling(Math.Max(r.Width, med.Width / SM)) + BORDE * 2 + 1, h = (int)Math.Ceiling(Math.Max(r.Height, med.Height / SM)) + BORDE * 2;
            var outp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var big = new Bitmap(w * SM, h * SM, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) {
                using (var g = Graphics.FromImage(big)) using (var br = new SolidBrush(Color.White)) {
                    g.Clear(Color.Black); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;   // blanco sobre negro: el brillo es la cobertura
                    float x = BORDE * SM + sub, y = BORDE * SM;
                    // La línea donde se apoyan las letras cae justo entre dos píxeles: el borde de abajo sale nítido
                    if (fmt == null || fmt.LineAlignment == StringAlignment.Near) {
                        float asc = em * f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style);
                        y += ((float)Math.Round(asc) - asc) * SM;
                    }
                    if (r.Width > 0) g.DrawString(s, grande, br, new RectangleF(x, y, r.Width * SM, r.Height * SM), fmt ?? StringFormat.GenericDefault);
                    else g.DrawString(s, grande, br, x, y);
                }
                var db = big.LockBits(new Rectangle(0, 0, w * SM, h * SM), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var src = new byte[db.Stride * h * SM]; System.Runtime.InteropServices.Marshal.Copy(db.Scan0, src, 0, src.Length); big.UnlockBits(db);
                var dt = outp.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                var dst = new byte[dt.Stride * h];
                // Letra oscura: un poco más de cuerpo, para que no quede lavada. Letra clara sobre fondo oscuro: tal cual (ya se ve más gruesa)
                double cuerpo = 0.85 + 0.15 * (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
                    int suma = 0;
                    for (int yy = 0; yy < SM; yy++) { int p = (y * SM + yy) * db.Stride + x * SM * 4 + 1; for (int xx = 0; xx < SM; xx++) suma += src[p + xx * 4]; }
                    if (suma == 0) continue;
                    double a = Math.Pow(suma / (255.0 * SM * SM), cuerpo) * c.A / 255.0;
                    int q = y * dt.Stride + x * 4;
                    dst[q] = (byte)(c.B * a + 0.5); dst[q + 1] = (byte)(c.G * a + 0.5); dst[q + 2] = (byte)(c.R * a + 0.5); dst[q + 3] = (byte)(255 * a + 0.5);
                }
                System.Runtime.InteropServices.Marshal.Copy(dst, 0, dt.Scan0, dst.Length); outp.UnlockBits(dt);
            }
            return outp;
        }
    }
    // Seminegrita (más suave que la negrita) si la letra elegida la tiene
    static readonly Dictionary<string, string> semi = new Dictionary<string, string>();
    NotchEscritorio.Fuente Negrita(float tam) {
        string n;
        if (!semi.TryGetValue(FontName, out n)) {
            n = "";
            foreach (var c in new[] { FontName + " Semibold", FontName + " SemiBold", FontName.StartsWith("Segoe UI") ? "Segoe UI Semibold" : "" })
                if (c != "") try { using (var ff = new FontFamily(c)) { if (ff.Name.ToLowerInvariant().Contains("semibold")) { n = c; break; } } } catch { }
            semi[FontName] = n;
        }
        return n != "" ? Fnt(n, tam) : Fnt(FontName, tam, FontStyle.Bold);
    }

    // Una loma suave de punta a punta. y = altura media de la cima; llega hasta "hasta"
    GraphicsPath Loma(float y, float hasta, bool espejo) {
        float W = Width; var p = new GraphicsPath();
        if (!espejo) p.AddBezier(0, y + S(16), W * 0.30f, y - S(6), W * 0.62f, y - S(18), W, y + S(2));
        else p.AddBezier(0, y - S(4), W * 0.34f, y - S(16), W * 0.70f, y - S(2), W, y + S(14));
        p.AddLine(W, hasta, 0, hasta); p.CloseFigure();
        return p;
    }

    // ---- Notch con el tema Horizonte
    public static Color ColorNotch(int tono, int i) {
        if (tono == 0) return i < 2 ? Tonos[0][i] : i == 2 ? Color.FromArgb(237, 241, 248) : Color.FromArgb(223, 230, 241);   // lomas apenas celestes: las tarjetas blancas se despegan
        if (tono == 1 && i < 2) return i == 0 ? Color.FromArgb(82, 94, 115) : Color.FromArgb(67, 77, 96);
        return Tonos[tono][i];
    }
    // modo 0 = notch abierto (lomas detrás de las tarjetas), 1 = barra chica, 2 = tarjeta del clima (con el sol o la luna)
    public void EscenaNotch(Graphics g, GraphicsPath forma, RectangleF r, int kind, int tono, int modo) {
        int tAnt = Tono, kAnt = cKind; Tono = tono; cKind = kind; var st = g.Save(); g.SetClip(forma, CombineMode.Intersect);
        float loma = r.Bottom - r.Height * 0.30f, k = r.Width, am = modo == 0 ? Math.Min(46, r.Height * 0.12f) : modo == 1 ? 7 : 15;
        if (modo == 2) {
            if (tono > 0 && (kind == 7 || kind == 8)) {
                var az = new Random(11);   // siempre las mismas
                for (int i = 0; i < 26; i++) {
                    float ex = r.X + k * (float)az.NextDouble(), ey = r.Y + 3 + (loma - r.Y - am) * (float)az.NextDouble(), er = 0.6f + (float)az.NextDouble() * 0.8f;
                    using (var es = new SolidBrush(Color.FromArgb(50 + az.Next(110), 255, 255, 255))) g.FillEllipse(es, ex - er, ey - er, er * 2, er * 2);
                }
            }
            float ra = Math.Min(44, r.Height * 0.1f); Astro(g, r.X + k * 0.66f, loma - ra * 0.77f, ra);
        }
        for (int q = 0; q < 2; q++) using (var p = new GraphicsPath()) {
            float y = q == 0 ? loma - am * 0.3f : loma;
            if (q == 0) p.AddBezier(r.X, y - am * 0.2f, r.X + k * 0.34f, y - am, r.X + k * 0.70f, y - am * 0.1f, r.Right, y + am * 0.8f);
            else p.AddBezier(r.X, y + am * 0.9f, r.X + k * 0.30f, y - am * 0.3f, r.X + k * 0.62f, y - am, r.Right, y + am * 0.1f);
            p.AddLine(r.Right, r.Bottom + 2, r.X, r.Bottom + 2); p.CloseFigure();
            if (q == 0) using (var b = new SolidBrush(tono == 0 ? Color.FromArgb(110, 255, 255, 255) : Color.FromArgb(120, ColorNotch(tono, 2)))) g.FillPath(b, p);
            else using (var b = new LinearGradientBrush(new PointF(0, y - am - 1), new PointF(0, r.Bottom + 3), Color.FromArgb(240, ColorNotch(tono, 2)), Color.FromArgb(235, ColorNotch(tono, 3)))) g.FillPath(b, p);
        }
        g.Restore(st);
        if (modo == 2) using (var l = new Pen(Color.FromArgb(tono == 0 ? 170 : 40, 255, 255, 255), 1f)) g.DrawPath(l, forma);
        Tono = tAnt; cKind = kAnt;
    }

    // Cada parte de la nube se pinta por separado (así no quedan huecos donde se superponen)
    static void NubeH(Graphics g, float cx, float cy, float w, Color arriba, Color abajo) {
        float h = w * 0.58f, x = cx - w / 2, y = cy - h / 2;
        using (var b = new LinearGradientBrush(new PointF(0, y - 1), new PointF(0, y + h + 1), arriba, abajo)) {
            g.FillEllipse(b, x, y + h * 0.38f, w * 0.42f, h * 0.62f);
            g.FillEllipse(b, x + w * 0.2f, y, w * 0.52f, h * 0.9f);
            g.FillEllipse(b, x + w * 0.52f, y + h * 0.28f, w * 0.46f, h * 0.72f);
            g.FillRectangle(b, x + w * 0.2f, y + h * 0.6f, w * 0.56f, h * 0.4f);
        }
    }

    void Astro(Graphics g, float cx, float cy, float r) {
        bool luna = cKind == 7 || cKind == 8, tapado = cKind >= 2 && cKind <= 6;
        if (!luna && (cKind == 0 || cKind == 1 || cKind == 2)) {
            float h = r * 1.75f;   // resplandor
            using (var gp = new GraphicsPath()) {
                gp.AddEllipse(cx - h, cy - h, h * 2, h * 2);
                using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(tapado ? 60 : 130, 255, 205, 80), SurroundColors = new[] { Color.FromArgb(0, 255, 205, 80) } }) g.FillPath(pb, gp);
            }
        }
        var d = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        if (luna) {
            using (var lb = new LinearGradientBrush(d, Color.FromArgb(250, 251, 255), Color.FromArgb(176, 188, 214), 55f)) g.FillEllipse(lb, d);
            using (var cr = new SolidBrush(Color.FromArgb(46, 110, 124, 158))) {
                g.FillEllipse(cr, cx - r * 0.45f, cy - r * 0.55f, r * 0.42f, r * 0.42f); g.FillEllipse(cr, cx + r * 0.12f, cy - r * 0.18f, r * 0.28f, r * 0.28f); g.FillEllipse(cr, cx + r * 0.22f, cy - r * 0.66f, r * 0.2f, r * 0.2f);
            }
        } else if (cKind <= 2) {
            int a = tapado ? 190 : 255;
            using (var lb = new LinearGradientBrush(d, Color.FromArgb(a, 255, 214, 64), Color.FromArgb(a, 247, 154, 20), 60f)) g.FillEllipse(lb, d);
        }
        // Nubes, según el tiempo
        float mov = Anim > 0 ? (float)Math.Sin(Anim * Math.PI * 2) * S(1.5f) : 0;
        Color bA = Color.FromArgb(255, 255, 255), bB = Color.FromArgb(214, 221, 232), gA = Color.FromArgb(188, 197, 212), gB = Color.FromArgb(140, 151, 170);
        if (cKind == 1 || cKind == 8) NubeH(g, cx + r * 0.62f + mov, cy + r * 0.12f, r * 1.5f, bA, bB);
        else if (cKind == 2) { NubeH(g, cx - r * 0.62f - mov, cy + r * 0.02f, r * 1.5f, bA, bB); NubeH(g, cx + r * 0.55f + mov, cy - r * 0.18f, r * 1.75f, bA, bB); }
        else if (cKind >= 3 && cKind <= 6) {
            bool osc = cKind == 3 || cKind == 4;
            NubeH(g, cx - r * 0.7f - mov, cy - r * 0.32f, r * 1.7f, osc ? gA : bA, osc ? gB : bB);
            NubeH(g, cx + r * 0.42f + mov, cy - r * 0.5f, r * 2.0f, osc ? gA : bA, osc ? gB : bB);
            if (cKind == 6) {
                using (var pn = new Pen(Color.FromArgb(200, 255, 255, 255), S(3)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    for (int i = 0; i < 3; i++) g.DrawLine(pn, cx - r * (1.5f - i * 0.25f) + mov * i, cy + r * (0.12f + i * 0.26f), cx + r * (1.3f - i * 0.1f) + mov * i, cy + r * (0.12f + i * 0.26f));
            } else for (int i = 0; i < 7; i++) {
                float ph = (Anim * 2f + i * 0.37f) % 1f, px = cx - r * 1.3f + i * r * 0.42f, py = cy + r * (0.05f + ph * 0.75f); int a = (int)(230 * (1 - ph * 0.7f));
                if (cKind == 5) using (var sb = new SolidBrush(Color.FromArgb(a, 255, 255, 255))) g.FillEllipse(sb, px, py, S(4), S(4));
                else using (var pn = new Pen(Color.FromArgb(a, 56, 132, 216), S(1.8f)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pn, px, py, px - S(2), py + S(6));
            }
            if (cKind == 4) using (var rb = new SolidBrush(Color.FromArgb(255, 190, 30))) {
                float q = r * 0.62f, x = cx + r * 0.2f, y = cy + r * 0.02f;
                g.FillPolygon(rb, new[] { new PointF(x + q * 0.2f, y), new PointF(x - q * 0.35f, y + q * 0.75f), new PointF(x + q * 0.05f, y + q * 0.75f), new PointF(x - q * 0.15f, y + q * 1.35f), new PointF(x + q * 0.5f, y + q * 0.5f), new PointF(x + q * 0.1f, y + q * 0.5f) });
            }
        }
    }

    void ClimaHorizonte(Graphics g, float pad, float w, ref float y, SolidBrush bText, SolidBrush bLabel) {
        float y0 = y, loma = y + S(106) + extraEscena;
        rClima = new RectangleF(pad, y, w, S(ALTO_CLIMA) + extraEscena);
        altoClimaAnt = rClima.Height;
        // Escena, recortada a la tarjeta
        Region viejo = g.Clip;
        using (var borde = Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Esquina)) {
            g.SetClip(borde, CombineMode.Intersect);
            float r = S(33) + Math.Min(extraEscena * 0.12f, S(20));
            if (Tono > 0 && (cKind == 7 || cKind == 8))   // estrellas, solo en las versiones oscuras
            {
                var az = new Random(11);   // siempre las mismas, para que no salten en cada cuadro
                for (int i = 0; i < 30; i++) {
                    float ex = Width * (float)(0.04 + az.NextDouble() * 0.92), ey = S(8) + (loma - S(30)) * (float)az.NextDouble(), er = S(0.7f + (float)az.NextDouble() * 0.8f); int brillo = 60 + az.Next(110);
                    if (ey < y0 + S(50) && (ex < Width * 0.62f || ex > Width * 0.78f)) continue;   // no pisar el texto
                    using (var es = new SolidBrush(Color.FromArgb(brillo, 255, 255, 255))) g.FillEllipse(es, ex - er, ey - er, er * 2, er * 2);
                }
            }
            Astro(g, Width * 0.70f, loma - r * 0.62f, r);
            using (var atras = Loma(loma - S(5), Height + 1, true)) using (var b = new SolidBrush(Tono == 0 ? Color.FromArgb(105, 255, 255, 255) : Tn(2, 120))) g.FillPath(b, atras);
            using (var frente = Loma(loma, Height + 1, false))
            using (var b = new LinearGradientBrush(new PointF(0, loma - S(20)), new PointF(0, Height + 2), Tn(2, 250), Tn(3, Tono == 0 ? 225 : 245))) g.FillPath(b, frente);
            g.Clip = viejo;
            using (var p = new Pen(Color.FromArgb(Filo, 255, 255, 255), 1f)) g.DrawPath(p, borde);
        }
        using (var fTit = Negrita(S(15.5f)))
        using (var fTemp = Negrita(S(19f)))
        using (var fDesc = Fnt(FontName, S(9.5f)))
        using (var fLug = Fnt(FontName, S(9.5f)))
        using (var fHora = Fnt(FontName, S(8f)))
        using (var fVal = Negrita(S(10f)))
        using (var fMin = Fnt(FontName, S(8f)))
        using (var c = new StringFormat { Alignment = StringAlignment.Center })
        using (var rt = new StringFormat { Alignment = StringAlignment.Far })
        using (var el = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter }) {
            string temp = double.IsNaN(cTemp) ? "--°" : Math.Round(cTemp) + "°";
            Txt(g, temp, fTemp, bText, new RectangleF(pad, y0 - S(3), w + S(4), S(34)), rt);
            float vt = g.MeasureString(temp, fTemp).Width;
            Txt(g, Momento(), fTit, bText, new RectangleF(pad - S(2), y0, w - vt, S(27)), el);
            Txt(g, cDesc, fDesc, bLabel, new RectangleF(pad - S(1), y0 + S(27), w, S(18)), el);

            float yl = loma + S(16);
            string rango = wMin != null && wMin.Length > 0 ? Math.Round(wMin[0]) + "° – " + Math.Round(wMax[0]) + "°" : "";
            float vr = g.MeasureString(rango, fLug).Width;
            string lugar = wTitle ?? ""; int corte = lugar.IndexOf("  ·  "); if (corte > 0) lugar = lugar.Substring(0, corte);
            Txt(g, lugar, fLug, bText, new RectangleF(pad - S(1), yl, w - vr - S(6), S(18)), el);
            float vl = g.MeasureString(lugar, fLug).Width;   // sensación térmica y humedad, si entran
            if (!string.IsNullOrEmpty(cExtra) && vl + vr + S(70) < w) Txt(g, cExtra.Replace("  ·  ", " · "), fHora, bLabel, new RectangleF(pad + vl + S(3), yl + S(2), w - vl - vr - S(8), S(15)), el);
            Txt(g, rango, fLug, bLabel, new RectangleF(pad, yl, w + S(1), S(18)), rt);

            // Por hora de entrada; al tocar el clima, la semana. Cada columna: nombre, ícono, temperatura y mínima (o probabilidad de lluvia)
            float yh = yl + S(23);
            bool horas = !VerHoras && hLbl != null && hLbl.Length > 0;
            int n = horas ? hLbl.Length : wDays.Length; float cw = w / n;
            using (var fCol = Fnt(FontName, S(8.8f)))
            using (var fMax = Negrita(S(10.5f)))
            using (var bCol = new SolidBrush(Mezcla(CLabel, CText, 0.55f)))
            using (var agua = new SolidBrush(Tono == 0 ? Color.FromArgb(20, 98, 186) : Color.FromArgb(122, 186, 255)))
                for (int i = 0; i < n; i++) {
                    float x = pad + cw * i;
                    Txt(g, horas ? hLbl[i] : wDays[i], fCol, i == 0 ? bText : bCol, new RectangleF(x - S(6), yh, cw + S(12), S(16)), c);
                    DrawWeatherIcon(g, horas ? hKinds[i] : wKinds[i], x + cw / 2, yh + S(28), S(23));
                    Txt(g, Math.Round(horas ? hTemp[i] : wMax[i]) + "°", fMax, bText, new RectangleF(x - S(4), yh + S(39), cw + S(11), S(19)), c);
                    if (!horas) Txt(g, Math.Round(wMin[i]) + "°", fCol, bCol, new RectangleF(x - S(4), yh + S(55), cw + S(10), S(16)), c);
                    else if (hLluvia != null && hLluvia[i] >= 30) Txt(g, hLluvia[i] + "%", fCol, agua, new RectangleF(x - S(6), yh + S(55), cw + S(12), S(16)), c);
                }
        }
        y = y0 + AltoClimaHorizonte();
    }

    // El gráfico como paisaje: loma blanca, contorno de color y el valor actual como un sol.
    // Si el widget tiene un solo gráfico, la loma ocupa la tarjeta de borde a borde.
    void GraficoHorizonte(Graphics g, RectangleF area, PointF[] line, Color c1, Color c2, bool alerta, Row fila) {
        int n = line.Length; bool sobreBlanco = HasWeather;   // en el panel grande ya hay una loma blanca detrás
        bool entero = GraficoEntero, calor = fila.Calor && fila.Hist2 == null;
        if (calor) c1 = c2 = ColorCalor(fila.Hist[n - 1], fila);
        float izq = area.X, der = area.Right, abajo = area.Bottom;
        if (entero) {
            izq = 0; der = Width; abajo = Height + 1;
            for (int i = 0; i < n; i++) line[i].X = area.Right * i / (n - 1);   // del borde izquierdo hasta el sol
        }
        Region viejo = g.Clip;
        using (var curva = new GraphicsPath())
        using (var tarjeta = Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Esquina)) {
            curva.AddCurve(line, 0.35f);
            if (entero) g.SetClip(tarjeta, CombineMode.Intersect);
            using (var rel = (GraphicsPath)curva.Clone()) {
                float q = entero ? 0 : Math.Max(0.5f, Math.Min(S(6), Math.Min(abajo - line[n - 1].Y, abajo - line[0].Y)));
                if (entero) { rel.AddLine(der, line[n - 1].Y, der, abajo); rel.AddLine(der, abajo, izq, abajo); }
                else { rel.AddArc(der - q * 2, abajo - q * 2, q * 2, q * 2, 0, 90); rel.AddArc(izq, abajo - q * 2, q * 2, q * 2, 90, 90); }
                rel.CloseFigure();
                Color a1 = sobreBlanco ? Color.FromArgb(70, c1) : Tn(4, 250), a2 = sobreBlanco ? Color.FromArgb(18, c2) : Tn(5, entero ? 235 : 190);
                using (var b = new LinearGradientBrush(new PointF(0, area.Y - 1), new PointF(0, abajo + 1), a1, a2)) g.FillPath(b, rel);
            }
            using (var lb = calor ? PincelCalor(area, fila) : new LinearGradientBrush(new PointF(line[0].X - 1, 0), new PointF(area.Right + 1, 0), c2, c1)) {
                // Del celeste al ámbar pasando por un rosa de atardecer (directo daría un gris apagado)
                if (!alerta && !calor) lb.InterpolationColors = new ColorBlend { Colors = new[] { c2, Color.FromArgb(226, 132, 142), c1 }, Positions = new[] { 0f, 0.55f, 1f } };
                using (var p = new Pen(lb, S(1.7f)) { LineJoin = LineJoin.Round }) g.DrawPath(p, curva);
                if (entero) using (var p = new Pen(Color.FromArgb(120, c1), S(1.7f))) g.DrawLine(p, line[n - 1].X, line[n - 1].Y, der, line[n - 1].Y);
            }
            g.Clip = viejo;
            if (entero) using (var p = new Pen(Color.FromArgb(Filo, 255, 255, 255), 1f)) g.DrawPath(p, tarjeta);
        }
        PointF u = line[n - 1]; float r = S(4.2f), h = S(8.5f);
        using (var halo = new SolidBrush(Color.FromArgb(60, c1))) g.FillEllipse(halo, u.X - h, u.Y - h, h * 2, h * 2);
        var d = new RectangleF(u.X - r, u.Y - r, r * 2, r * 2);
        using (var sol = new LinearGradientBrush(d, Mezcla(c1, Color.White, 0.35f), c1, 60f)) g.FillEllipse(sol, d);
    }
}
