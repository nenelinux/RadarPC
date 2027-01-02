// Radar PC — Modo juego en "Bento": un solo tablero con todos los datos sobre un fondo propio, en el monitor que no tiene el juego.
// El fondo y los vidrios se arman una sola vez; en cada lectura solo se vuelven a dibujar los números y los gráficos.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Lo que se muestra. Lo completa la app con las mismas lecturas que usa el resto de los widgets
public class DatosBento {
    public double Fps = -1, FpsProm = -1, FpsMin = -1;
    public Func<string, string> Texto; public Func<string, double> Valor; public Func<string, double[]> Historia; public Func<string, int> Nivel;
    public int Ping = -1; public InfoClima Clima; public Sensores.Disco[] Discos = new Sensores.Disco[0];
    public string Fuente = "Segoe UI";
}

public static class BentoJuego {
    public static Func<DatosBento> Datos;
    public static bool EsBento(Config c) { string s = c.S("juego_estilo"); return s != null && s.StartsWith("bento"); }

    // El monitor donde va: el del widget; si ahí está el juego, otro. Con un solo monitor no hay lugar: van los widgets sueltos
    public static Rectangle Monitor(Config c, Rectangle juego) {
        var l = Screen.AllScreens; if (!c.B("separar_juego") || !EsBento(c) || l.Length < 2 || juego.IsEmpty) return Rectangle.Empty;
        var q = new Point(juego.X + juego.Width / 2, juego.Y + juego.Height / 2);   // por el centro: el juego puede haber cambiado la resolución
        int i = c.I("monitor_index"); if (i >= 0 && i < l.Length && !l[i].Bounds.Contains(q)) return l[i].Bounds;
        foreach (var s in l) if (!s.Bounds.Contains(q)) return s.Bounds;
        return Rectangle.Empty;
    }

    // ---- Clic derecho mientras se juega: cambiar el diseño sin salir de la partida
    public static readonly string[][] Estilos = { new[] { "bento", "Bento de vidrio (aurora)" }, new[] { "bento_grano", "Bento oscuro con grano" }, new[] { "bento_gris", "Bento gris oscuro" }, new[] { "sueltos", "Widgets sueltos" } };
    public static Action AlCambiar;   // la app lo aplica enseguida
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    static ContextMenuStrip menu; static Timer reloj;
    public static void Opciones(ContextMenuStrip m, Func<Config> cfg) {
        foreach (var e in Estilos) { string clave = e[0]; var it = new ToolStripMenuItem(Idioma.T(e[1])) { Tag = clave }; it.Click += (s, a) => Elegir(cfg(), clave); m.Items.Add(it); }
    }
    // La tilde en el que está puesto. Los tableros necesitan un monitor libre
    public static void Marcar(ContextMenuStrip m, Config cfg) {
        string act = cfg.S("juego_estilo"); bool dos = Screen.AllScreens.Length > 1;
        foreach (ToolStripItem i in m.Items) { var it = i as ToolStripMenuItem; var k = i.Tag as string; if (it == null || k == null) continue; it.Checked = k == (dos ? act : "sueltos"); it.Enabled = dos || k == "sueltos"; }
    }
    static void Elegir(Config cfg, string k) { if (cfg.S("juego_estilo") == k) return; cfg.Set("juego_estilo", k); if (AlCambiar != null) AlCambiar(); }
    public static void Menu(Config cfg) {
        if (menu != null) { menu.Dispose(); menu = null; }
        menu = new ContextMenuStrip(); menu.Items.Add(new ToolStripMenuItem(Idioma.T("Dise\u00f1o al jugar")) { Enabled = false }); menu.Items.Add(new ToolStripSeparator()); Opciones(menu, () => cfg); Marcar(menu, cfg);
        menu.Show(Cursor.Position);
        // La ventana no le saca el foco al juego, así que Windows no avisa si se hace clic en otro lado: se revisa acá
        if (reloj == null) { reloj = new Timer { Interval = 40 }; reloj.Tick += (s, e) => { if (menu == null || !menu.Visible) { reloj.Stop(); return; } if ((GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0 || GetAsyncKeyState(0x1B) < 0) && !menu.Bounds.Contains(Cursor.Position)) menu.Close(); }; }
        reloj.Start();
    }

    // ---- Fondos
    static readonly Random azar = new Random(7);
    public static Bitmap Fondo(Size t, string estilo) {
        var b = new Bitmap(t.Width, t.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(b)) {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (estilo != "bento_grano") using (var s = typeof(BentoJuego).Assembly.GetManifestResourceStream(estilo == "bento_gris" ? "fondo-gris.jpg" : "fondo-juego.jpg"))
                if (s != null) using (var im = Image.FromStream(s)) { Cubrir(g, im, t); return b; }
            using (var m = Malla()) Cubrir(g, m, t);
            Grano(g, new Rectangle(Point.Empty, t), 34);
        }
        return b;
    }
    static void Cubrir(Graphics g, Image im, Size t) {
        float k = Math.Max((float)t.Width / im.Width, (float)t.Height / im.Height), w = im.Width * k, h = im.Height * k;
        using (var a = new ImageAttributes()) { a.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(im, new[] { new PointF((t.Width - w) / 2, (t.Height - h) / 2), new PointF((t.Width + w) / 2, (t.Height - h) / 2), new PointF((t.Width - w) / 2, (t.Height + h) / 2) }, new RectangleF(0, 0, im.Width, im.Height), GraphicsUnit.Pixel, a); }
    }
    // Manchas de color que se funden entre sí (gradient mesh), calculadas chiquitas y agrandadas
    static Bitmap Malla() {
        const int W = 240, H = 135; double[][] p = {   // x, y, radio, rojo, verde, azul
            new double[] { .08, .10, .50, 92, 46, 150 }, new double[] { .45, -.05, .42, 28, 70, 158 }, new double[] { .95, .12, .48, 190, 62, 92 },
            new double[] { .78, .62, .44, 214, 104, 52 }, new double[] { .30, .75, .46, 14, 104, 118 }, new double[] { .02, .95, .40, 40, 34, 104 }, new double[] { .62, 1.05, .40, 88, 30, 84 } };
        var b = new Bitmap(W, H, PixelFormat.Format32bppArgb); var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); var px = new byte[W * H * 4];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            double u = (x + .5) / W, v = (y + .5) / H, s = .34, r = 20 * .34, gg = 22 * .34, bb = 34 * .34;
            foreach (var q in p) { double dx = (u - q[0]) * 1.25, dy = (v - q[1]), f = Math.Exp(-(dx * dx + dy * dy) / (q[2] * q[2] * .5)); s += f; r += q[3] * f; gg += q[4] * f; bb += q[5] * f; }
            int i = (y * W + x) * 4; px[i] = (byte)(bb / s * .82); px[i + 1] = (byte)(gg / s * .82); px[i + 2] = (byte)(r / s * .82); px[i + 3] = 255;
        }
        Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d); return b;
    }
    // Grano de película: puntitos claros y oscuros
    static Bitmap textura;
    static void Grano(Graphics g, Rectangle r, int fuerza) {
        const int N = 512;
        lock (azar) { if (textura == null) {
            textura = new Bitmap(N, N, PixelFormat.Format32bppArgb); var d = textura.LockBits(new Rectangle(0, 0, N, N), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); var px = new byte[N * N * 4];
            for (int i = 0; i < px.Length; i += 4) {
                double z = Math.Sqrt(-2 * Math.Log(1 - azar.NextDouble())) * Math.Cos(2 * Math.PI * azar.NextDouble());
                byte c = z > 0 ? (byte)255 : (byte)0; px[i] = px[i + 1] = px[i + 2] = c; px[i + 3] = (byte)Math.Min(255, Math.Abs(z) * fuerza * (z > 0 ? .8 : 1.15));
            }
            Marshal.Copy(px, 0, d.Scan0, px.Length); textura.UnlockBits(d);
        }
        using (var t = new TextureBrush(textura)) { var m = g.PixelOffsetMode; g.PixelOffsetMode = PixelOffsetMode.None; g.FillRectangle(t, r); g.PixelOffsetMode = m; } }
    }

    // ---- Tablero
    static GraphicsPath Red(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height)); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    // Dónde va cada recuadro, en medidas de diseño. Acostado: 1500 x 800; monitor parado: 760 x 1460
    static Dictionary<string, RectangleF> Grilla(bool parado, out SizeF tam) {
        var r = new Dictionary<string, RectangleF>();
        if (parado) {
            tam = new SizeF(760, 1460); r["fps"] = new RectangleF(0, 0, 760, 420); r["cpu"] = new RectangleF(0, 440, 760, 230); r["gpu"] = new RectangleF(0, 690, 760, 230);
            r["red"] = new RectangleF(0, 940, 370, 250); r["ram"] = new RectangleF(390, 940, 370, 250); r["disco"] = new RectangleF(0, 1210, 370, 250); r["clima"] = new RectangleF(390, 1210, 370, 250);
        } else {
            tam = new SizeF(1500, 800); r["fps"] = new RectangleF(0, 0, 740, 530); r["cpu"] = new RectangleF(760, 0, 740, 255); r["gpu"] = new RectangleF(760, 275, 740, 255);
            r["red"] = new RectangleF(0, 550, 360, 250); r["ram"] = new RectangleF(380, 550, 360, 250); r["disco"] = new RectangleF(760, 550, 360, 250); r["clima"] = new RectangleF(1140, 550, 360, 250);
        }
        return r;
    }

    // Un tablero para un monitor. Lo usa la ventana del fondo
    public class Tablero : IDisposable {
        readonly Bitmap fijo; public readonly Bitmap Imagen; readonly Dictionary<string, RectangleF> celdas; readonly float k, ox, oy; readonly bool grano, gris; string fuente = "Segoe UI"; readonly DashPanel iconos = new DashPanel();
        readonly Dictionary<string, Font> letras = new Dictionary<string, Font>();
        static readonly Color Blanco = Color.White, Suave = Color.FromArgb(205, 255, 255, 255), Ambar = Color.FromArgb(255, 200, 92), Rojo = Color.FromArgb(255, 112, 112);

        public Tablero(Rectangle mon, Rectangle util, string estilo) {
            grano = estilo == "bento_grano"; gris = estilo == "bento_gris"; SizeF t; celdas = Grilla(mon.Height > mon.Width, out t);
            k = Math.Min(util.Width * .9f / t.Width, util.Height * .88f / t.Height); ox = util.X - mon.X + (util.Width - t.Width * k) / 2; oy = util.Y - mon.Y + (util.Height - t.Height * k) / 2;
            fijo = Fondo(mon.Size, estilo); Vidrios(mon.Size); Imagen = fijo.Clone(new Rectangle(Point.Empty, fijo.Size), PixelFormat.Format32bppPArgb);
        }
        RectangleF Real(RectangleF r) { return new RectangleF(ox + r.X * k, oy + r.Y * k, r.Width * k, r.Height * k); }

        // El vidrio de cada recuadro: sombra, lo de atrás desenfocado, un velo claro y el borde con brillo
        void Vidrios(Size t) {
            int ch = Math.Max(1, t.Width / 12), cv = Math.Max(1, t.Height / 12);
            using (var borroso = new Bitmap(ch, cv, PixelFormat.Format32bppArgb)) using (var grande = new Bitmap(t.Width, t.Height, PixelFormat.Format32bppPArgb)) {
                using (var g = Graphics.FromImage(borroso)) using (var a = new ImageAttributes()) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; a.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(fijo, new Rectangle(0, 0, ch, cv), 0, 0, t.Width, t.Height, GraphicsUnit.Pixel, a); }
                Difuminar(borroso, 2, 3); Tono(borroso, gris ? 1f : grano ? 1.25f : 1.5f, gris ? .66f : grano ? .62f : .80f);
                using (var g = Graphics.FromImage(grande)) using (var a = new ImageAttributes()) {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; a.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(borroso, new Rectangle(0, 0, t.Width, t.Height), 0, 0, ch, cv, GraphicsUnit.Pixel, a);
                }
                using (var g = Graphics.FromImage(fijo)) using (var tb = new TextureBrush(grande)) {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    using (var som = new Bitmap(t.Width / 8 + 1, t.Height / 8 + 1, PixelFormat.Format32bppArgb)) {
                        using (var q = Graphics.FromImage(som)) { q.SmoothingMode = SmoothingMode.AntiAlias; q.ScaleTransform(1 / 8f, 1 / 8f); using (var br = new SolidBrush(gris ? Color.FromArgb(215, 0, 0, 2) : Color.FromArgb(105, 6, 6, 24))) foreach (var c in celdas.Values) { var r = Real(c); r.Offset(0, (gris ? 20 : 16) * k); using (var p = Red(r, 28 * k)) q.FillPath(br, p); } }
                        Difuminar(som, 2, 3); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(som, new RectangleF(0, 0, som.Width * 8, som.Height * 8));
                    }
                    foreach (var c in celdas.Values) {
                        var r = Real(c); using (var p = Red(r, 28 * k)) {
                            g.FillPath(tb, p); var rb = RectangleF.Inflate(r, 1, 1);
                            using (var lg = new LinearGradientBrush(rb, Color.White, Color.White, 50f)) {
                                lg.InterpolationColors = new ColorBlend { Positions = new[] { 0f, .45f, 1f }, Colors = gris ? new[] { Color.FromArgb(30, 255, 255, 255), Color.FromArgb(12, 255, 255, 255), Color.FromArgb(8, 255, 255, 255) } : grano ? new[] { Color.FromArgb(44, 255, 255, 255), Color.FromArgb(14, 255, 255, 255), Color.FromArgb(24, 255, 255, 255) } : new[] { Color.FromArgb(70, 255, 255, 255), Color.FromArgb(24, 255, 255, 255), Color.FromArgb(38, 255, 255, 255) } };
                                g.FillPath(lg, p);
                            }
                        }
                        r.Inflate(-.75f * k, -.75f * k);
                        using (var p = Red(r, 27.3f * k)) using (var lg = new LinearGradientBrush(RectangleF.Inflate(r, 2, 2), Color.White, Color.White, 50f)) {
                            int m = gris ? 92 : grano ? 120 : 190; lg.InterpolationColors = new ColorBlend { Positions = new[] { 0f, .38f, .66f, 1f }, Colors = new[] { Color.FromArgb(m, 255, 255, 255), Color.FromArgb(34, 255, 255, 255), Color.FromArgb(20, 255, 255, 255), Color.FromArgb(m * 6 / 10, 255, 255, 255) } };
                            using (var pn = new Pen(lg, Math.Max(1, 1.5f * k))) g.DrawPath(pn, p);
                        }
                    }
                }
            }
        }
        static void Tono(Bitmap b, float s, float br) {   // saturación y brillo
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); var p = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length);
            for (int i = 0; i < p.Length; i += 4) { float l = .082f * p[i] + .6094f * p[i + 1] + .3086f * p[i + 2]; for (int c = 0; c < 3; c++) p[i + c] = (byte)Math.Max(0, Math.Min(255, (l + (p[i + c] - l) * s) * br)); }
            Marshal.Copy(p, 0, d.Scan0, p.Length); b.UnlockBits(d);
        }
        // Desenfoque en caja, con los colores ya multiplicados por la transparencia para que la sombra no ensucie los bordes
        static void Difuminar(Bitmap b, int rad, int pasadas) {
            int W = b.Width, H = b.Height; var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb); var s = new byte[d.Stride * H]; var o = new byte[s.Length]; Marshal.Copy(d.Scan0, s, 0, s.Length); int n = rad * 2 + 1;
            for (int z = 0; z < pasadas; z++) {
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) for (int c = 0; c < 4; c++) { int t = 0; for (int j = -rad; j <= rad; j++) t += s[y * d.Stride + Math.Max(0, Math.Min(W - 1, x + j)) * 4 + c]; o[y * d.Stride + x * 4 + c] = (byte)(t / n); }
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) for (int c = 0; c < 4; c++) { int t = 0; for (int j = -rad; j <= rad; j++) t += o[Math.Max(0, Math.Min(H - 1, y + j)) * d.Stride + x * 4 + c]; s[y * d.Stride + x * 4 + c] = (byte)(t / n); }
            }
            Marshal.Copy(s, 0, d.Scan0, s.Length); b.UnlockBits(d);
        }

        // ---- Números y gráficos
        Font F(float t, bool neg) {
            string c = t + "|" + neg; Font f; if (letras.TryGetValue(c, out f)) return f;
            try { f = new Font(neg && fuente == "Segoe UI" ? "Segoe UI Semibold" : fuente, t, neg && fuente != "Segoe UI" ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); } catch { f = new Font("Segoe UI", t, FontStyle.Regular, GraphicsUnit.Pixel); }
            return letras[c] = f;
        }
        static readonly StringFormat Fmt = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip };
        static readonly SolidBrush Somb = new SolidBrush(Color.FromArgb(80, 8, 8, 30));
        static float An(Graphics g, string s, Font f) { return g.MeasureString(s, f, 9999, Fmt).Width; }
        // al: 0 izquierda, 1 derecha, 2 centro. y es el medio del renglón; si no entra en max, se achica
        float Tx(Graphics g, string s, float x, float y, float t, bool neg, Color c, int al, float max) {
            var f = F(t, neg); float w = An(g, s, f); while (max > 0 && w > max && t > 9) { t -= 1; f = F(t, neg); w = An(g, s, f); }
            float px = al == 1 ? x - w : al == 2 ? x - w / 2 : x, py = y - f.GetHeight(g) / 2;
            g.DrawString(s, f, Somb, px, py + 1.4f, Fmt); using (var b = new SolidBrush(c)) g.DrawString(s, f, b, px, py, Fmt); return w;
        }
        static Color Col(int nivel, Color normal) { return nivel >= 2 ? Rojo : nivel == 1 ? Ambar : normal; }

        // Línea suave con relleno que se apaga hacia abajo
        void Curva(Graphics g, double[] h, RectangleF r, double min, double max, Color a, Color b, float grosor) {
            if (h == null || h.Length < 2) return; if (max - min < .001) max = min + 1; var p = new PointF[h.Length];
            for (int i = 0; i < p.Length; i++) p[i] = new PointF(r.X + r.Width * i / (p.Length - 1), (float)(r.Bottom - (Math.Max(min, Math.Min(max, h[i])) - min) / (max - min) * r.Height));
            using (var gp = new GraphicsPath()) {
                gp.AddCurve(p, .35f); using (var rel = (GraphicsPath)gp.Clone()) {
                    rel.AddLine(p[p.Length - 1], new PointF(r.Right, r.Bottom + grosor)); rel.AddLine(r.Right, r.Bottom + grosor, r.X, r.Bottom + grosor); rel.CloseFigure();
                    using (var lg = new LinearGradientBrush(new RectangleF(r.X, r.Y - 4, r.Width, r.Height + 8 + grosor), Color.FromArgb(105, b), Color.FromArgb(0, b), 90f)) g.FillPath(lg, rel);
                }
                using (var lg = new LinearGradientBrush(new RectangleF(r.X - 2, r.Y - 4, r.Width + 4, r.Height + 8), a, b, 0f)) using (var pn = new Pen(lg, grosor) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(pn, gp);
            }
        }
        static void Barra(Graphics g, RectangleF r, double v, Color a, Color b) {
            using (var p = Red(r, r.Height / 2)) using (var br = new SolidBrush(Color.FromArgb(62, 255, 255, 255))) g.FillPath(br, p);
            v = Math.Max(0, Math.Min(1, v)); if (v <= 0) return; var q = new RectangleF(r.X, r.Y, Math.Max(r.Height, (float)(r.Width * v)), r.Height);
            using (var p = Red(q, r.Height / 2)) using (var lg = new LinearGradientBrush(RectangleF.Inflate(q, 1, 1), a, b, 0f)) g.FillPath(lg, p);
        }
        void Anillo(Graphics g, float cx, float cy, float rad, double v, string t, Color a, Color b) {
            var r = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2); using (var p = new Pen(Color.FromArgb(44, 255, 255, 255), 13)) g.DrawEllipse(p, r);
            if (v > 0) using (var lg = new LinearGradientBrush(RectangleF.Inflate(r, 9, 9), a, b, 245f)) using (var p = new Pen(lg, 13) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(p, r, -90, (float)Math.Max(1, Math.Min(360, v * 3.6)));
            Tx(g, t, cx, cy - 7, 40, true, Blanco, 2, rad * 1.6f); Tx(g, Idioma.T("uso"), cx, cy + 25, 15, false, Suave, 2, 0);
        }
        static string Num(double v) { return v >= 0 ? v.ToString("N0") : "\u2014"; }

        public void Dibujar(DatosBento d) {
            if (d == null) return; if (d.Fuente != fuente) { foreach (var f in letras.Values) f.Dispose(); letras.Clear(); fuente = d.Fuente; }
            using (var g = Graphics.FromImage(Imagen)) {
                g.CompositingMode = CompositingMode.SourceCopy; foreach (var c in celdas.Values) { var r = Rectangle.Ceiling(Real(c)); g.DrawImage(fijo, r, r, GraphicsUnit.Pixel); }
                g.CompositingMode = CompositingMode.SourceOver; g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                foreach (var c in celdas) {
                    var st = g.Save(); g.TranslateTransform(ox, oy); g.ScaleTransform(k, k); g.TranslateTransform(c.Value.X, c.Value.Y); float w = c.Value.Width, h = c.Value.Height;
                    try { if (c.Key == "fps") Fps(g, d, w, h); else if (c.Key == "cpu" || c.Key == "gpu") Chip(g, d, c.Key, w, h); else if (c.Key == "red") RedD(g, d, w, h); else if (c.Key == "ram") Ram(g, d, w, h); else if (c.Key == "disco") Discos(g, d, w, h); else Clima_(g, d, w, h); }
                    catch (Exception e) { Log.Error("bento " + c.Key + ": " + e.Message); }
                    g.Restore(st);
                }
            }
        }
        void Titulo(Graphics g, string t, string der, float w) { Tx(g, t, 26, 34, 19, false, Color.FromArgb(235, 255, 255, 255), 0, w * .6f); if (!string.IsNullOrEmpty(der)) Tx(g, der, w - 26, 34, 15, false, Suave, 1, w * .5f); }
        void Fps(Graphics g, DatosBento d, float w, float h) {
            Titulo(g, "FPS", Idioma.T("\u00faltimo minuto"), w); int n = d.Fps >= 0 && d.Fps < 30 ? 2 : d.Fps >= 0 && d.Fps < 50 ? 1 : 0; float q = h / 530;
            var hs = d.Historia("fps"); if (hs.Length > 1) { double mx = hs.Max(), mn = hs.Min(), aire = Math.Max(6, (mx - mn) * .6); var st = g.Save(); using (var p = Red(new RectangleF(1, 1, w - 2, h - 2), 27)) g.SetClip(p, CombineMode.Intersect); Curva(g, hs, new RectangleF(-3, h - 140 * q, w + 6, 138 * q), Math.Max(0, mn - aire), mx + aire * .5, Color.FromArgb(122, 240, 198), Color.FromArgb(143, 208, 255), 4); g.Restore(st); }
            Tx(g, Num(d.Fps), 24, 148 * q, 190 * q, true, Col(n, Blanco), 0, w - 60); float x = 28;
            foreach (var z in new[] { new[] { "Promedio", Num(d.FpsProm) }, new[] { "M\u00ednimo", Num(d.FpsMin) }, new[] { "Por cuadro", d.Fps > 0 ? (1000 / d.Fps).ToString("N1") + " ms" : "\u2014" } }) { float a = Tx(g, Idioma.T(z[0]), x, 278 * q, 16, false, Suave, 0, 0), b = Tx(g, z[1], x, 306 * q, 27, true, Blanco, 0, 0); x += Math.Max(a, b) + 38; }
        }
        void Chip(Graphics g, DatosBento d, string t, float w, float h) {
            bool cpu = t == "cpu"; string der = cpu ? Sensores.CpuNombre : Sensores.GpuNombre; if (!cpu && d.Valor("vram_uso") >= 0) der += (der != "" ? "  \u00b7  " : "") + "VRAM " + d.Texto("vram_uso");
            if (cpu && d.Valor("placa_temp") > 0) der += (der != "" ? "  \u00b7  " : "") + Idioma.T("Placa madre") + " " + Num(d.Valor("placa_temp")) + "\u00b0";
            Titulo(g, t.ToUpper(), der, w); Color a = cpu ? Color.FromArgb(109, 183, 255) : Color.FromArgb(255, 178, 94), b = cpu ? Color.FromArgb(178, 150, 255) : Color.FromArgb(255, 111, 145);
            float cy = h / 2 + 20; double us = d.Valor(t + "_uso"), te = d.Valor(t + "_temp"); Anillo(g, 108, cy, 72, us, us >= 0 ? Num(us) + "%" : "\u2014", a, b);
            Tx(g, te > 0 ? Num(te) + "\u00b0" : "\u2014", 214, cy - 14, 58, true, Col(d.Nivel(t + "_temp"), Blanco), 0, 150); Tx(g, Idioma.T("temperatura"), 217, cy + 28, 17, false, Suave, 0, 0);
            Curva(g, d.Historia(t + "_uso"), new RectangleF(w - 356, cy - 58, 328, 112), 0, 100, a, b, 3.5f);
        }
        void RedD(Graphics g, DatosBento d, float w, float h) {
            Titulo(g, Idioma.T("Red"), d.Ping >= 0 ? "ping " + d.Ping + " ms" : "", w); float y = 78;
            foreach (var z in new[] { "red_bajada", "red_subida" }) {
                bool ba = z == "red_bajada"; var hs = d.Historia(z); Color c = ba ? Color.FromArgb(143, 227, 255) : Color.FromArgb(200, 186, 255);
                float a = Tx(g, Idioma.T(ba ? "Bajada" : "Subida"), 26, y, 19, false, Blanco, 0, 0); Tx(g, d.Texto(ba ? "total_bajado" : "total_subido"), 26 + a + 9, y + 1, 14, false, Suave, 0, 90); Tx(g, d.Texto(z), w - 26, y, 25, true, Blanco, 1, 170);
                Curva(g, hs, new RectangleF(26, y + 21, w - 52, 32), 0, hs.Length > 0 ? Math.Max(1, hs.Max() * 1.15) : 1, c, c, 3); y += 84;
            }
        }
        void Ram(Graphics g, DatosBento d, float w, float h) {
            double u = d.Valor("ram_uso"), tot = d.Valor("ram_total_gb"); Titulo(g, "RAM", tot > 0 ? tot.ToString("N0") + " GB" : "", w);
            Tx(g, u >= 0 ? Num(u) + "%" : "\u2014", 24, 98, 62, true, Col(d.Nivel("ram_uso"), Blanco), 0, 0);
            double us = d.Valor("ram_gb"), li = d.Valor("ram_libre_gb"); Tx(g, us >= 0 ? us.ToString("N1") + " GB " + Idioma.T("usados") : "", 26, 150, 18, false, Blanco, 0, 0);
            Barra(g, new RectangleF(26, 178, w - 52, 14), u / 100, Color.FromArgb(111, 240, 198), Color.FromArgb(124, 208, 255)); Tx(g, li >= 0 ? li.ToString("N1") + " GB " + Idioma.T("libres") : "", 26, 214, 16, false, Suave, 0, 0);
        }
        void Discos(Graphics g, DatosBento d, float w, float h) {
            Titulo(g, Idioma.T("Discos"), "", w); var l = d.Discos.Take(4).ToArray(); bool chico = l.Length > 2; float y = 78, paso = l.Length > 3 ? 42 : chico ? 54 : 84;
            foreach (var x in l) {
                double t = d.Valor("disco_temp_" + x.Nombre); int n = x.Usado >= 90 || t >= 75 ? 2 : x.Usado >= 75 || t >= 65 ? 1 : 0; string det = (t > 0 ? t.ToString("N0") + "\u00b0C  \u00b7  " : "") + x.LibreGB.ToString("N0") + " " + Idioma.T("GB libres");
                float a = Tx(g, x.Nombre, 26, y, chico ? 17 : 20, true, Blanco, 0, 0); if (chico) Tx(g, det, 26 + a + 10, y, 14, false, Suave, 0, 190); Tx(g, x.Usado.ToString("N0") + "%", w - 26, y, chico ? 19 : 25, true, Blanco, 1, 0);
                Color ca = n == 0 ? Color.FromArgb(143, 227, 255) : Color.FromArgb(255, 196, 94), cb = n == 0 ? Color.FromArgb(197, 184, 255) : n == 1 ? Color.FromArgb(255, 143, 107) : Rojo;
                Barra(g, new RectangleF(26, y + (chico ? 13 : 19), w - 52, chico ? 8 : 12), x.Usado / 100.0, ca, cb); if (!chico) Tx(g, det, 26, y + 45, 15, false, Suave, 0, w - 52); y += paso;
            }
        }
        void Clima_(Graphics g, DatosBento d, float w, float h) {
            var c = d.Clima; if (c == null) { Titulo(g, Idioma.T("Clima"), "", w); return; }
            string ciudad = !string.IsNullOrEmpty(c.Ciudad) ? c.Ciudad : (c.Titulo ?? "").Split('\u00b7')[0].Trim(); Titulo(g, ciudad, c.Min != null && c.Min.Length > 0 ? c.Min[0].ToString("N0") + "\u00b0 / " + c.Max[0].ToString("N0") + "\u00b0" : "", w);
            iconos.DrawWeatherIcon(g, c.Kind, 60, 98, 62); float a = Tx(g, c.Temp.ToString("N0") + "\u00b0", 104, 98, 54, true, Blanco, 0, 0); Tx(g, Idioma.T(c.Desc), w - 26, 99, 16, false, Blanco, 1, w - 26 - 104 - a - 14);
            if (c.Horas == null || c.TempHora == null) return; int n = Math.Min(5, Math.Min(c.Horas.Length, c.TempHora.Length)); float an = (w - 36) / Math.Max(1, n);
            for (int i = 0; i < n; i++) { float x = 18 + an * (i + .5f); Tx(g, Idioma.T(c.Horas[i]), x, 152, 14, false, Suave, 2, an - 4); iconos.DrawWeatherIcon(g, c.TiposHora[i], x, 180, 28); Tx(g, c.TempHora[i].ToString("N0") + "\u00b0", x, 212, 18, true, Blanco, 2, 0); }
        }
        public void Dispose() { fijo.Dispose(); Imagen.Dispose(); iconos.Dispose(); foreach (var f in letras.Values) f.Dispose(); letras.Clear(); }
    }
}
