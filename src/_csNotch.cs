using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
public static class Notch {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    public static bool Borde = true;
    public static IntPtr Fg() { return GetForegroundWindow(); }
    // Ping (ms) medido en segundo plano para no trabar el panel. -1 = sin respuesta
    public static volatile int PingMs = -1;
    static System.Threading.Timer pt;
    static string pingHost = "1.1.1.1";
    static int pingando = 0;
    public static void PingIniciar(string host) {
        if (!string.IsNullOrEmpty(host)) pingHost = host;
        if (pt == null) pt = new System.Threading.Timer(delegate(object o) {
            if (System.Threading.Interlocked.Exchange(ref pingando, 1) == 1) return;
            try {
                using (System.Net.NetworkInformation.Ping p = new System.Net.NetworkInformation.Ping()) {
                    System.Net.NetworkInformation.PingReply r = p.Send(pingHost, 1500);
                    PingMs = (r.Status == System.Net.NetworkInformation.IPStatus.Success) ? (int)r.RoundtripTime : -1;
                }
            } catch { PingMs = -1; }
            finally { pingando = 0; }
        }, null, 0, 2000);
    }
    public static void PingDetener() { if (pt != null) { pt.Dispose(); pt = null; } PingMs = -1; }
    // Que los clics atraviesen la barra y lleguen al juego
    public static void ClickThrough(IntPtr h, bool on) {
        int ex = GetWindowLong(h, -20);
        int nuevo = on ? (ex | 0x20) : (ex & ~0x20);
        if (nuevo != ex) SetWindowLong(h, -20, nuevo);
    }
    // ---- Los ojos de Bindi
    public static bool Ojos = true, Preocupado = false;
    public static int OjosEstado = 0;   // 0 abiertos, 1 entrecerrados, 2 cerrados
    static void DibujarOjos(Graphics g, float x, float cy, float esc) {
        float ew = 15f * esc, eh = 10f * esc, sepOjos = 6f * esc;
        for (int i = 0; i < 2; i++) {
            float ex = x + i * (ew + sepOjos);
            RectangleF r = new RectangleF(ex, cy - eh / 2f, ew, eh);
            if (OjosEstado == 2) {
                // Cerrado: una curvita
                using (Pen p = new Pen(Color.FromArgb(230, 232, 178, 58), 1.6f * esc)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, ex, cy - eh * 0.6f, ew, eh, 20, 140); }
                continue;
            }
            using (GraphicsPath ojo = new GraphicsPath()) {
                // Forma de almendra (ojo de gato), un poco inclinada hacia afuera
                float lift = 1.6f * esc * (i == 0 ? 1 : -1);
                ojo.AddBezier(ex, cy + lift * 0.3f, ex + ew * 0.25f, r.Top - eh * 0.15f, ex + ew * 0.75f, r.Top - eh * 0.15f + (i == 0 ? -lift : lift) * 0.4f, ex + ew, cy - lift * 0.3f);
                ojo.AddBezier(ex + ew, cy - lift * 0.3f, ex + ew * 0.75f, r.Bottom + eh * 0.15f, ex + ew * 0.25f, r.Bottom + eh * 0.15f, ex, cy + lift * 0.3f);
                ojo.CloseFigure();
                Region viejo = g.Clip; g.SetClip(ojo);
                if (OjosEstado == 1) g.SetClip(new RectangleF(ex - 2, cy - eh * 0.15f, ew + 4, eh), CombineMode.Intersect);
                Color c1 = Preocupado ? Color.FromArgb(255, 255, 140, 60) : Color.FromArgb(255, 236, 196, 70);
                Color c2 = Preocupado ? Color.FromArgb(255, 200, 70, 40) : Color.FromArgb(255, 120, 170, 60);
                using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(0, r.Top), new PointF(0, r.Bottom), c1, c2)) g.FillPath(lg, ojo);
                // Pupila vertical (se agranda si está preocupada)
                float pw = (Preocupado ? 4.6f : 2.8f) * esc;
                using (SolidBrush pb = new SolidBrush(Color.FromArgb(255, 12, 10, 8))) g.FillEllipse(pb, ex + ew / 2f - pw / 2f, r.Top - 1, pw, eh + 2);
                using (SolidBrush br = new SolidBrush(Color.FromArgb(220, 255, 255, 255))) g.FillEllipse(br, ex + ew * 0.58f, r.Top + eh * 0.2f, 2.2f * esc, 2.2f * esc);
                g.Clip = viejo;
                using (Pen borde = new Pen(Color.FromArgb(160, 0, 0, 0), 1f)) g.DrawPath(borde, ojo);
            }
            if (Preocupado) {
                // Cejitas preocupadas
                using (Pen p = new Pen(Color.FromArgb(200, 255, 255, 255), 1.2f * esc)) {
                    p.StartCap = p.EndCap = LineCap.Round;
                    if (i == 0) g.DrawLine(p, ex + 2 * esc, r.Top - 2.5f * esc, ex + ew - 2 * esc, r.Top - 4.5f * esc);
                    else g.DrawLine(p, ex + 2 * esc, r.Top - 4.5f * esc, ex + ew - 2 * esc, r.Top - 2.5f * esc);
                }
            }
        }
    }

    // ---- Estilo "tira": una franja negra larga con etiqueta gris, barrita y valor blanco (FPS · CPU · GPU · RAM · red · hora)
    public class Item { public string Etq, Val, Extra; public double Barra = -1; public int Nivel; }
    static Font FuenteTira(float px, bool negrita) {
        foreach (var n in new[] { negrita ? "Bahnschrift SemiBold" : "Bahnschrift", "Segoe UI Semibold" }) {
            try { var f = new Font(n, px, GraphicsUnit.Pixel); if (f.Name.StartsWith(n.Split(' ')[0])) return f; f.Dispose(); } catch { }
        }
        return new Font("Segoe UI", px, negrita ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }
    public static Bitmap RenderTira(System.Collections.Generic.List<Item> items, float esc, int alfa, Color adv, Color crit, string hora) {
        float h = 40f * esc, padX = 26f * esc, gap = 34f * esc, bw = 58f * esc, bh = 7f * esc, sepEV = 9f * esc;
        float anchoOjos = Ojos ? 44f * esc : 0f;
        using (Font fe = FuenteTira(15f * esc, false)) using (Font fv = FuenteTira(17f * esc, true))
        using (var tmp = new Bitmap(1, 1)) using (var gm = Graphics.FromImage(tmp)) {
            gm.TextRenderingHint = TextRenderingHint.AntiAlias;
            var sf = StringFormat.GenericTypographic; sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            Func<string, Font, float> W = (t, f) => gm.MeasureString(t, f, 1000, sf).Width;
            // Ancho fijo para cada valor (así la barra no "salta" cuando cambian los números)
            Func<Item, float> anchoVal = it => Math.Max(W(it.Val, fv), W(it.Val.Contains("%") ? "100%" : it.Val.Contains("/s") ? "000.0 KB/s" : "000", fv));
            float total = padX * 2 + anchoOjos;
            foreach (var it in items) {
                total += W(it.Etq, fe) + sepEV + (it.Barra >= 0 ? bw + sepEV : 0) + anchoVal(it);
                if (it.Extra != null) total += 8f * esc + Math.Max(W(it.Extra, fv), W("00°", fv));
                total += gap;
            }
            if (hora != null) total += W(hora, fv); else total -= gap;
            int wi = (int)Math.Ceiling(total), hi = (int)Math.Ceiling(h);
            var bmp = new Bitmap(wi, hi, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp)) {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                // Fondo: negro con las esquinas de abajo redondeadas y un brillo finito abajo
                float r = 12f * esc;
                using (var gp = new GraphicsPath()) {
                    // El borde de arriba arranca 2px por fuera del bitmap: así la primera fila visible queda interior y 100% opaca (sin costura clara al estar pegada al borde de la pantalla)
                    gp.AddLine(0, -2, wi, -2); gp.AddLine(wi, -2, wi, hi - r);
                    gp.AddArc(wi - r * 2, hi - r * 2, r * 2, r * 2, 0, 90); gp.AddArc(0, hi - r * 2, r * 2, r * 2, 90, 90); gp.CloseFigure();
                    using (var b = new LinearGradientBrush(new RectangleF(0, 0, wi, hi), Color.FromArgb(alfa, 16, 16, 18), Color.FromArgb(alfa, 6, 6, 7), 90f)) g.FillPath(b, gp);
                }
                using (var pn = new Pen(Color.FromArgb(Math.Min(255, alfa / 4), 255, 255, 255), 1f)) g.DrawLine(pn, r, hi - 1, wi - r, hi - 1);
                Color cE = Color.FromArgb(150, 152, 158), cV = Color.FromArgb(245, 246, 248);
                float x = padX, cy = hi / 2f;
                if (Ojos) { DibujarOjos(g, x, cy, esc); x += anchoOjos; }
                Action<string, Font, Color, float> T = (t, f, c, xx) => { using (var b = new SolidBrush(c)) g.DrawString(t, f, b, xx, cy - f.GetHeight(g) / 2f + 0.5f * esc, sf); };
                foreach (var it in items) {
                    T(it.Etq, fe, cE, x); x += W(it.Etq, fe) + sepEV;
                    Color cn = it.Nivel >= 2 ? crit : it.Nivel == 1 ? adv : cV;
                    if (it.Barra >= 0) {
                        var rb = new RectangleF(x, cy - bh / 2, bw, bh);
                        using (var gp = Redondo(rb, bh / 2)) using (var b = new SolidBrush(Color.FromArgb(70, 72, 78))) g.FillPath(b, gp);
                        float k = (float)Math.Max(0, Math.Min(1, it.Barra / 100.0));
                        if (k > 0.01f) using (var gp = Redondo(new RectangleF(rb.X, rb.Y, Math.Max(bh, bw * k), bh), bh / 2)) using (var b = new SolidBrush(cn)) g.FillPath(b, gp);
                        x += bw + sepEV;
                    }
                    float av = anchoVal(it);
                    T(it.Val, fv, it.Barra >= 0 ? cV : cn, x + (it.Barra >= 0 ? av - W(it.Val, fv) : 0)); x += av;
                    if (it.Extra != null) { x += 8f * esc; T(it.Extra, fv, cV, x); x += Math.Max(W(it.Extra, fv), W("00°", fv)); }
                    x += gap;
                }
                if (hora != null) T(hora, fv, cV, wi - padX - W(hora, fv));
            }
            return bmp;
        }
    }
    static GraphicsPath Redondo(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = Math.Max(0.1f, rad * 2);
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }
    public static Bitmap Render(string[] etq, string[] val, int[] niv, float esc, bool claro, int alfa,
                                Color acento, Color adv, Color crit, string fuente) {
        float h = 34f * esc, pad = 20f * esc, gap = 22f * esc, sep = 6f * esc;
        Color fondo = claro ? Color.FromArgb(alfa, 246, 247, 249) : Color.FromArgb(alfa, 10, 11, 13);
        Color cE = claro ? Color.FromArgb(2, 132, 199) : Color.FromArgb(79, 195, 247);
        Color cV = claro ? Color.FromArgb(17, 20, 24) : Color.FromArgb(240, 244, 248);
        using (Font fe = new Font("Segoe UI Semibold", 9f * esc))
        using (Font fv = new Font("Segoe UI Semibold", 10.5f * esc))
        using (Bitmap tmp = new Bitmap(1, 1))
        using (Graphics gm = Graphics.FromImage(tmp)) {
            int n = etq.Length;
            float[] we = new float[n], wv = new float[n];
            float w = pad * 2;
            float anchoOjos = Ojos ? 44f * esc : 0f;
            w += anchoOjos;
            for (int i = 0; i < n; i++) {
                we[i] = gm.MeasureString(etq[i], fe, PointF.Empty, StringFormat.GenericTypographic).Width;
                wv[i] = gm.MeasureString(val[i], fv, PointF.Empty, StringFormat.GenericTypographic).Width;
                w += we[i] + sep + wv[i] + (i < n - 1 ? gap : 0);
            }
            int W = (int)Math.Ceiling(Math.Max(w, 120 * esc)), H = (int)Math.Ceiling(h);
            Bitmap bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp)) {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                // Forma de notch: arriba recto (pegado al borde), abajo redondeado
                float r = H * 0.5f;
                using (GraphicsPath gp = new GraphicsPath()) {
                    // Arriba 2px por fuera del bitmap para que la primera fila quede interior y 100% opaca (sin costura clara pegada al borde de la pantalla)
                    gp.AddLine(0, -2, W, -2);
                    gp.AddLine(W, -2, W, H - r);
                    gp.AddArc(W - 2 * r, H - 2 * r, 2 * r, 2 * r, 0, 90);
                    gp.AddLine(W - r, H, r, H);
                    gp.AddArc(0, H - 2 * r, 2 * r, 2 * r, 90, 90);
                    gp.CloseFigure();
                    using (SolidBrush b = new SolidBrush(fondo)) g.FillPath(b, gp);
                    if (Borde) using (Pen pe = new Pen(claro ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(35, 255, 255, 255), 1f)) {
                        g.DrawLine(pe, 0.5f, 0, 0.5f, H - r);
                        g.DrawLine(pe, W - 0.5f, 0, W - 0.5f, H - r);
                        g.DrawArc(pe, 0.5f, H - 2 * r, 2 * r - 1, 2 * r - 1, 90, 90);
                        g.DrawArc(pe, W - 2 * r - 0.5f, H - 2 * r, 2 * r - 1, 2 * r - 1, 0, 90);
                        g.DrawLine(pe, r, H - 0.5f, W - r, H - 0.5f);
                    }
                }
                float x = pad;
                if (Ojos) { DibujarOjos(g, x, H / 2f, esc); x += anchoOjos; }
                using (SolidBrush be = new SolidBrush(cE))
                using (SolidBrush bp = new SolidBrush(claro ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(70, 255, 255, 255))) {
                    for (int i = 0; i < n; i++) {
                        float ye = (H - fe.GetHeight(g)) / 2f + 1, yv = (H - fv.GetHeight(g)) / 2f;
                        g.DrawString(etq[i], fe, be, x, ye, StringFormat.GenericTypographic);
                        x += we[i] + sep;
                        Color cv = niv[i] >= 2 ? crit : (niv[i] == 1 ? adv : cV);
                        using (SolidBrush bv = new SolidBrush(cv)) g.DrawString(val[i], fv, bv, x, yv, StringFormat.GenericTypographic);
                        x += wv[i];
                        if (i < n - 1) { float cx = x + gap / 2f; g.FillEllipse(bp, cx - 1.5f * esc, H / 2f - 1.5f * esc, 3f * esc, 3f * esc); x += gap; }
                    }
                }
            }
            return bmp;
        }
    }
}