// Radar PC — el notch vivo: Bindi aparece de vez en cuando y, en el tema clásico, el fondo toma el color de la música o (si se prende) de la hora. Los temas Horizonte no se tocan.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public partial class NotchEscritorio {
    static DateTime? relojPrueba;   // solo para pruebas
    static DateTime Reloj { get { return relojPrueba ?? DateTime.Now; } }
    bool VivoOn { get { return TemaH == 0 && cfg.Has("notch_cielo") && cfg.B("notch_cielo"); } }
    // ---- Cielo
    sealed class CieloVivo { public Color Arriba, Abajo, Luz; public float Noche, Sol; public bool Nublado, Lluvia; public string Clave; }
    CieloVivo cielo; DateTime cieloLeido = DateTime.MinValue; int cieloTema = -1; string cieloClima;
    static float Tramo(float x, float a, float b) { float k = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return k * k * (3 - 2 * k); }
    static float Pico(float x, float a, float m, float b) { return x <= a || x >= b ? 0 : x < m ? Tramo(x, a, m) : 1 - Tramo(x, m, b); }
    CieloVivo Cielo() {
        var ic = Clima.Actual; int kind = ic != null ? ic.Kind : 0; var now = Reloj; string cc = kind + "|" + (ic != null ? ic.Salida.Ticks : 0);
        if (cielo != null && cieloTema == TemaH && cieloClima == cc && Math.Abs((now - cieloLeido).TotalSeconds) < 60) return cielo;
        cieloLeido = now; cieloTema = TemaH; cieloClima = cc;
        float h = (float)now.TimeOfDay.TotalHours, sal = 6.5f, pue = 19.5f;
        if (ic != null && ic.Puesta.TimeOfDay > ic.Salida.TimeOfDay && ic.Salida.TimeOfDay.TotalHours > 1) { sal = (float)ic.Salida.TimeOfDay.TotalHours; pue = (float)ic.Puesta.TimeOfDay.TotalHours; }
        float dia = Tramo(h, sal - 0.6f, sal + 0.7f) * (1 - Tramo(h, pue - 0.3f, pue + 0.9f)), alba = Pico(h, sal - 0.9f, sal + 0.2f, sal + 1.8f), ocaso = Pico(h, pue - 2f, pue - 0.1f, pue + 0.9f);
        Color ar = Mezcla(Color.FromArgb(26, 32, 74), Color.FromArgb(70, 122, 178), dia), ab = Mezcla(Color.FromArgb(44, 50, 104), Color.FromArgb(96, 150, 196), dia);
        ar = Mezcla(Mezcla(ar, Color.FromArgb(104, 92, 150), alba), Color.FromArgb(98, 66, 140), ocaso); ab = Mezcla(Mezcla(ab, Color.FromArgb(238, 152, 134), alba), Color.FromArgb(244, 132, 66), ocaso);
        var c = new CieloVivo { Noche = 1 - dia, Nublado = kind >= 2 && kind <= 6, Lluvia = kind == 3 || kind == 4 };
        if (c.Nublado) { Color gr = Color.FromArgb(104, 114, 132); ar = Mezcla(ar, gr, 0.55f); ab = Mezcla(ab, gr, 0.5f); }
        c.Luz = Mezcla(Mezcla(Mezcla(Color.FromArgb(170, 190, 240), Color.FromArgb(255, 226, 150), dia), Color.FromArgb(255, 186, 140), alba), Color.FromArgb(255, 150, 70), ocaso);
        c.Sol = dia > 0.5f || alba > 0.3f || ocaso > 0.3f ? (h - sal) / Math.Max(1, pue - sal) : ((h - pue + 24) % 24) / Math.Max(1, 24 - pue + sal); c.Sol = Math.Max(0.02f, Math.Min(0.98f, c.Sol));
        c.Arriba = ar; c.Abajo = ab;
        c.Clave = TemaH + "|" + (int)(h * 12) + "|" + kind; cielo = c; return c;
    }
        string ClaveCielo { get { return TemaH == 0 ? (VivoOn ? Cielo().Clave : "") + (musK > 0.02f ? "|" + (int)(musK * 12) + "|" + MusColor.ToArgb() : "") : ""; } }
    void Halo(Graphics g, float cx, float cy, float rx, float ry, Color c, int a) {
        using (var gp = new GraphicsPath()) { gp.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2); using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(a, c), SurroundColors = new[] { Color.FromArgb(0, c) } }) g.FillPath(pb, gp); }
    }
    void Estrellas(Graphics g, RectangleF r, int n, float fuerza, bool haciaAbajo) {
        var az = new Random(23);   // siempre las mismas
        for (int i = 0; i < n; i++) {
            float ex = r.X + r.Width * (float)az.NextDouble(), v = (float)az.NextDouble(), ey = r.Y + r.Height * v, er = 0.5f + (float)az.NextDouble() * 0.7f; int a = (int)((40 + az.Next(130)) * fuerza * (haciaAbajo ? 1 - v * 0.8f : 1)); if (a < 6) continue;
            g.FillEllipse(Pincel(Color.FromArgb(a / 8 * 8, 255, 255, 255)), ex - er, ey - er, er * 2, er * 2);
        }
    }
    // Lo que va entre el cielo y las lomas (se dibuja una sola vez y queda guardado con el cuerpo del notch)
    void CieloVivoFondo(Graphics g, GraphicsPath forma, float W, float H) {
        float mk = Tramo(musK, 0, 1); if (TemaH != 0 || SoloCaratula || H <= 100 || (!VivoOn && mk < 0.02f)) return;   // la barra chica sigue siendo negra
        var c = VivoOn ? Cielo() : null; Color ar = c != null ? ConMusica(c.Arriba, 0) : MusColor, ab = c != null ? ConMusica(c.Abajo, 1) : MusColor; int a1 = (int)(c != null ? 70 + 26 * mk : 96 * mk), a2 = (int)(c != null ? 84 + 36 * mk : 120 * mk);
        var st = g.Save(); g.SetClip(forma, CombineMode.Intersect); g.CompositingQuality = CompositingQuality.HighSpeed; float x0 = OREJA, w = W - OREJA * 2, hb = Math.Min(150, H * 0.34f);
        using (var b = new LinearGradientBrush(new RectangleF(x0, -1, w, 64), Color.FromArgb(a1, ar), Color.FromArgb(0, ar), 90f)) g.FillRectangle(b, x0, 0, w, 62);
        using (var b = new LinearGradientBrush(new RectangleF(x0, H - hb - 1, w, hb + 2), Color.FromArgb(0, ab), Color.FromArgb(a2, ab), 90f)) g.FillRectangle(b, x0, H - hb, w, hb);
        if (c != null) { Halo(g, x0 + w * c.Sol, H, 210, 90, ConMusica(c.Luz, 1), 70); if (c.Noche > 0.25f && !c.Nublado) Estrellas(g, new RectangleF(x0 + 4, 3, w - 8, 52), 46, Math.Min(1, c.Noche), true); }
        g.Restore(st);
    }

    // ---- El color de la carátula que suena tiñe el cielo del notch
    Bitmap musDe; Color musCol = Color.Empty, musAntes = Color.Empty; float musK; DateTime musTic = DateTime.MinValue;
    bool MusicaOn { get { return !cfg.Has("notch_color_musica") || cfg.B("notch_color_musica"); } }
    static Color ColorCaratula(Bitmap b) {
        try {
            var pesos = new double[12]; var sr = new double[12]; var sg = new double[12]; var sb = new double[12]; double tot = 0; int an, al; lock (b) { an = b.Width; al = b.Height; }
            using (var m = new Bitmap(28, 28)) {
                using (var g = Graphics.FromImage(m)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; lock (b) g.DrawImage(b, new Rectangle(0, 0, 28, 28), 0, 0, an, al, GraphicsUnit.Pixel); }
                for (int y = 0; y < 28; y++) for (int x = 0; x < 28; x++) { var c = m.GetPixel(x, y); double v = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0, s = c.GetSaturation() * v, p = s * s * (0.3 + v); if (v < 0.12 || s < 0.10) continue; int h = (int)(c.GetHue() / 30) % 12; pesos[h] += p; sr[h] += c.R * p; sg[h] += c.G * p; sb[h] += c.B * p; tot += p; }
            }
            if (tot < 4) return Color.Empty;   // carátula en blanco y negro: queda el cielo de la hora
            int k = 0; for (int i = 1; i < 12; i++) if (pesos[i] > pesos[k]) k = i; double r9 = sr[k] / pesos[k], g9 = sg[k] / pesos[k], b9 = sb[k] / pesos[k], mx = Math.Max(r9, Math.Max(g9, b9)), f = mx > 0 ? 205 / mx : 1;
            return Color.FromArgb((int)Math.Min(255, r9 * f), (int)Math.Min(255, g9 * f), (int)Math.Min(255, b9 * f));
        } catch { return Color.Empty; }
    }
    // Pasa de un color a otro en un segundo. Devuelve si hay que repintar
    bool TicMusica() {
        var n = DateTime.UtcNow; float dt = (float)Math.Min(0.2, (n - musTic).TotalSeconds); musTic = n; var md = Media.Actual; var por = MusicaOn && TemaH == 0 && md != null && md.Sonando ? Media.Portada : null;
        if (por != null && por != musDe) { musDe = por; var c = ColorCaratula(por); musAntes = musK > 0.05f && !musCol.IsEmpty ? Mezcla(musAntes.IsEmpty ? musCol : musAntes, musCol, musPaso) : Color.Empty; musCol = c; musPaso = musAntes.IsEmpty ? 1 : 0; }
        float obj = por != null && !musCol.IsEmpty ? 1 : 0, k0 = musK, p0 = musPaso; musK = obj > musK ? Math.Min(obj, musK + dt) : Math.Max(obj, musK - dt); musPaso = Math.Min(1, musPaso + dt);
        if (musK == k0 && musPaso == p0) return false; int cl = (int)(musK * 12) * 100 + (int)(musPaso * 12); if (cl == musClave) return false; musClave = cl; return Visible && !modoAviso && (t >= 1 ? tabK >= 1 && !tAnim.Enabled : false);
    }
    float musPaso = 1; int musClave;
    Color MusColor { get { return musAntes.IsEmpty ? musCol : musCol.IsEmpty ? musAntes : Mezcla(musAntes, musCol, musPaso); } }
    Color ConMusica(Color c, int cual) {
        if (musK < 0.02f || MusColor.IsEmpty) return c; Color m = MusColor; float k = Tramo(musK, 0, 1);
        return Mezcla(c, m, k * 0.92f);
    }

    // ---- Lluvia: solo en la franja de arriba, sobre el cuadro ya dibujado, para no repintar todo el notch
    bool LlueveArriba { get { return VivoOn && Cielo().Lluvia; } }
    void LluviaArriba(Graphics g, float W) {
        double s = (DateTime.UtcNow.TimeOfDay.TotalSeconds) % 1000; var az = new Random(5); Color c = TemaH == 1 ? Color.FromArgb(70, 110, 160) : Color.FromArgb(190, 214, 245); float x0 = OREJA + 10, w = W - OREJA * 2 - 20;
        using (var p1 = new Pen(Color.FromArgb(TemaH == 1 ? 90 : 60, c), 1.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) using (var p2 = new Pen(Color.FromArgb(TemaH == 1 ? 50 : 32, c), 1f))
            for (int i = 0; i < 44; i++) {
                float vel = 0.9f + (float)az.NextDouble() * 0.7f, ph = (float)((s * vel + az.NextDouble()) % 1.0), x = x0 + w * (float)az.NextDouble() - ph * 8, y = -8 + ph * 60; if (y > 48 || x < x0) continue;
                g.DrawLine(i % 2 == 0 ? p1 : p2, x, y, x - 1.4f, y + 7);
            }
    }

    // ---- Bindi
    string BindiModo { get { string s = cfg.Has("notch_bindi") ? cfg.S("notch_bindi") : "aveces"; return s == "siempre" || s == "nunca" ? s : "aveces"; } }
    static readonly Random azBindi = new Random();
    bool bindiViene, bindiAbierto; DateTime bindiDesde, bindiMimo = DateTime.MinValue, bindiProx = DateTime.MinValue, bindiVista = DateTime.MinValue; string vivoFirma = "";
    bool BindiDuerme { get { int h = Reloj.Hour; return (h >= 23 || h < 7) && (DateTime.UtcNow - bindiMimo).TotalSeconds > 5; } }
    bool BindiEsta { get { return bindiViene && bindiAbierto && DateTime.UtcNow >= bindiDesde && !modoAviso; } }
    RectangleF BindiRect(float W) { return new RectangleF(W - OREJA - 18 - 76 - 38 - 54, 9, 42, 42); }
    float BindiSube { get { float k = Math.Max(0, Math.Min(1, (float)(DateTime.UtcNow - bindiDesde).TotalSeconds / 0.45f)) - 1; return 1 + 2.2f * k * k * k + 1.2f * k * k; } }   // se pasa apenas y vuelve
    float BindiParpado() {
        if (BindiDuerme) return 1; double m = (DateTime.UtcNow - bindiMimo).TotalSeconds; if (m > 0.15 && m < 1.6) return 1;
        var n = DateTime.UtcNow; if (bindiProx == DateTime.MinValue || (n - bindiProx).TotalSeconds > 0.24) { if ((n - bindiProx).TotalSeconds > 0.24) bindiProx = n.AddSeconds(2.5 + azBindi.NextDouble() * 3.5); }
        double d = (n - bindiProx).TotalSeconds; return d < 0 ? 0 : (float)Math.Max(0, 1 - Math.Abs(d - 0.12) / 0.12);
    }
    // Hacia dónde mira: al cursor
    PointF BindiMirada(RectangleF r) {
        try { var o = PointToScreen(Point.Empty); var c = Cursor.Position; float dx = c.X - (o.X + (r.X + r.Width / 2) * esc), dy = c.Y - (o.Y + (r.Y + r.Height * 0.45f) * esc); return new PointF((float)Math.Round(Math.Max(-1, Math.Min(1, dx / (160 * esc))) * 4) / 4, (float)Math.Round(Math.Max(-1, Math.Min(1, dy / (110 * esc))) * 3) / 3); } catch { return PointF.Empty; }
    }
    void Bindi(Graphics g, float W) {
        if (!BindiEsta) return; var r = BindiRect(W); float k = BindiSube; if (k < 0.02f) return; double z = DateTime.UtcNow.TimeOfDay.TotalSeconds, m = (DateTime.UtcNow - bindiMimo).TotalSeconds;
        var st = g.Save(); g.TranslateTransform(r.X + r.Width / 2, r.Bottom); g.ScaleTransform(0.6f + 0.4f * k, k); var q = new RectangleF(-r.Width / 2, -r.Height, r.Width, r.Height);
        if (TemaH != 1) Halo(g, 0, -r.Height * 0.48f, 29, 27, Color.FromArgb(255, 214, 150), 58);
        var mi = BindiDuerme ? PointF.Empty : BindiMirada(r); BindiDibujo.Dibujar(g, q, BindiParpado(), mi.X, mi.Y); g.Restore(st);
        if (k < 0.95f) return;
        if (BindiDuerme) for (int i = 0; i < 2; i++) { float ph = (float)((z * 0.45 + i * 0.5) % 1); using (var f = F(i == 0 ? 10 : 8.5f, true)) using (var b = new SolidBrush(Tinta(Color.FromArgb((int)(200 * Math.Sin(ph * Math.PI)), 255, 255, 255)))) g.DrawString("z", f, b, r.X - 1 - ph * 9, r.Y + 10 - ph * 13); }
        else if (m < 1.6) { float ph = (float)(m / 1.6), s = 5.5f + 2 * ph, hx = r.X - 3 - ph * 3, hy = r.Y + 12 - ph * 12; using (var p = Corazon(hx, hy, s)) using (var b = new SolidBrush(Color.FromArgb((int)(255 * (1 - ph * ph)), 238, 84, 110))) g.FillPath(b, p); }
    }
    static GraphicsPath Corazon(float x, float y, float s) {
        var p = new GraphicsPath(); p.AddBezier(x, y + s * 0.9f, x - s * 1.5f, y - s * 0.1f, x - s * 0.75f, y - s * 1.1f, x, y - s * 0.3f); p.AddBezier(x, y - s * 0.3f, x + s * 0.75f, y - s * 1.1f, x + s * 1.5f, y - s * 0.1f, x, y + s * 0.9f); p.CloseFigure(); return p;
    }
    // Lo que se mueve: se dibuja encima del cuadro guardado
    void DibujarVivo(Graphics g, float W) { if (modoAviso || t < 1) return; if (LlueveArriba) LluviaArriba(g, W); Bindi(g, W); }
    // Lo llama el reloj del notch (25 por segundo): decide si Bindi viene y repinta solo si algo cambió
    bool TicVivo() {
        bool ab = Visible && t >= 1 && !modoAviso;
        if (ab != bindiAbierto) {
            bindiAbierto = ab; vivoFirma = "";
            if (ab) { string mo = BindiModo; bindiViene = mo == "siempre" || (mo == "aveces" && ((DateTime.UtcNow - bindiVista).TotalMinutes > 45 || azBindi.Next(100) < 35)); bindiDesde = DateTime.UtcNow.AddSeconds(0.7); if (bindiViene) bindiVista = DateTime.UtcNow; }
        }
        if (!ab || tabK < 1 || tAnim.Enabled) return false;
        string f = "";
        if (BindiEsta) { var mi = BindiDuerme ? PointF.Empty : BindiMirada(BindiRect(Ancho())); double m = (DateTime.UtcNow - bindiMimo).TotalSeconds; f = (BindiSube < 1 || (DateTime.UtcNow - bindiDesde).TotalSeconds < 0.5 || m < 1.7 ? DateTime.UtcNow.Ticks.ToString() : "") + mi.X + "," + mi.Y + "," + (int)(BindiParpado() * 6) + (BindiDuerme ? "z" + (int)(DateTime.UtcNow.TimeOfDay.TotalSeconds * 10) : ""); }
        if (LlueveArriba) f += "|" + DateTime.UtcNow.Ticks;
        if (f == vivoFirma) return false; vivoFirma = f; return true;
    }
    bool TocarBindi(PointF p) {
        if (!BindiEsta || modoAviso || !BindiRect(Ancho()).Contains(p)) return false;
        bindiMimo = DateTime.UtcNow; vivoFirma = ""; Dibujar(); return true;
    }
    // En un recordatorio, Bindi se asoma en lugar de la campanita
    void BindiAviso(Graphics g, RectangleF ri) {
        var st = g.Save(); using (var p = Redondo(ri, 14)) g.SetClip(p, CombineMode.Intersect); float k = Math.Max(0, Math.Min(1, (float)((DateTime.UtcNow - avisoInicio).TotalSeconds - 0.35) / 0.4f)); k = 1 - (1 - k) * (1 - k) * (1 - k);
        var r = new RectangleF(ri.X + 1, ri.Y + 5 + (1 - k) * 42, ri.Width - 2, ri.Width - 2); var mi = BindiMirada(r); BindiDibujo.Dibujar(g, r, BindiDuerme ? 0 : BindiParpado(), mi.X, mi.Y); g.Restore(st);
    }
}
