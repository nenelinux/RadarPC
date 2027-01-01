// Radar PC — historial: guarda una semana en el disco (un punto por minuto) y lo muestra en una ventana.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

public static class Historial {
    public static readonly string[] Claves = { "cpu_uso", "cpu_temp", "gpu_uso", "gpu_temp", "ram_uso", "vram_uso", "red_bajada", "red_subida", "fps", "ping" };   // el orden es el del archivo: agregar solo al final
    public static readonly Dictionary<string, string> Nombres = new Dictionary<string, string> {
        { "cpu_uso", "Uso de CPU (%)" }, { "cpu_temp", "Temperatura de CPU (°C)" }, { "gpu_uso", "Uso de GPU (%)" }, { "gpu_temp", "Temperatura de GPU (°C)" },
        { "ram_uso", "Uso de RAM (%)" }, { "vram_uso", "Uso de VRAM (%)" }, { "red_bajada", "Velocidad de bajada (Mbps)" }, { "red_subida", "Velocidad de subida (Mbps)" },
        { "fps", "FPS" }, { "ping", "Ping (ms)" } };
    public struct Punto { public DateTime T; public float V, Max; }   // V: promedio del minuto
    const int DIAS = 7;
    static readonly List<Punto>[] minutos = Crear(), fino = Crear();   // fino: cada 10 s, solo la última hora
    static readonly float[] suma = new float[10], tope = new float[10]; static readonly int[] cuantos = new int[10];
    static DateTime proximo = DateTime.MinValue, minuto = DateTime.MinValue; static bool leido, falloAvisado;
    static List<Punto>[] Crear() { var a = new List<Punto>[10]; for (int i = 0; i < a.Length; i++) a[i] = new List<Punto>(); return a; }
    static string Ruta { get { return Path.Combine(Config.Carpeta, "historial.csv"); } }
    static DateTime AlMinuto(DateTime d) { return new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0); }

    public static void Agregar(Dictionary<string, double> d) {
        var ahora = DateTime.Now; if (ahora < proximo && (proximo - ahora).TotalSeconds < 20) return; proximo = ahora.AddSeconds(10);
        if (!leido) Leer();
        var m = AlMinuto(ahora); if (minuto == DateTime.MinValue) minuto = m; if (m != minuto) { CerrarMinuto(); minuto = m; }
        for (int i = 0; i < Claves.Length; i++) {
            double v; if (Claves[i] == "ping") { if (Notch.PingMs < 0) continue; v = Notch.PingMs; } else if (!d.TryGetValue(Claves[i], out v)) continue;
            if (double.IsNaN(v) || double.IsInfinity(v) || v < 0 || (Claves[i].EndsWith("_temp") && v <= 0)) continue;
            float f = (float)v; fino[i].Add(new Punto { T = ahora, V = f, Max = f }); suma[i] += f; tope[i] = Math.Max(tope[i], f); cuantos[i]++;
            int sobra = fino[i].FindIndex(x => x.T > ahora.AddMinutes(-61)); if (sobra > 0) fino[i].RemoveRange(0, sobra);
        }
    }
    static void CerrarMinuto() {
        var s = new StringBuilder(minuto.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)); bool algo = false;
        for (int i = 0; i < Claves.Length; i++) {
            s.Append(';'); if (cuantos[i] == 0) continue; algo = true; float v = suma[i] / cuantos[i]; minutos[i].Add(new Punto { T = minuto, V = v, Max = tope[i] });
            s.Append(v.ToString("0.#", CultureInfo.InvariantCulture)).Append('/').Append(tope[i].ToString("0.#", CultureInfo.InvariantCulture));
            int sobra = minutos[i].FindIndex(x => x.T > minuto.AddDays(-DIAS)); if (sobra > 0) minutos[i].RemoveRange(0, sobra); suma[i] = tope[i] = 0; cuantos[i] = 0;
        }
        if (!algo) return;
        try { Directory.CreateDirectory(Config.Carpeta); File.AppendAllText(Ruta, s + "\r\n"); } catch (Exception ex) { if (!falloAvisado) { falloAvisado = true; Log.Error("historial: " + ex.Message); } }
    }
    // Lee la semana guardada y, de paso, saca del archivo lo que ya es viejo
    static void Leer() {
        leido = true;
        try {
            if (!File.Exists(Ruta)) return; var desde = DateTime.Now.AddDays(-DIAS); var hasta = DateTime.Now.AddMinutes(1); var quedan = new List<string>(); int viejas = 0;
            foreach (var l in File.ReadAllLines(Ruta)) {
                var c = l.Split(';'); DateTime t; if (!DateTime.TryParseExact(c[0], "yyyyMMddHHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) || t < desde || t > hasta) { viejas++; continue; }
                quedan.Add(l);
                for (int i = 0; i < Claves.Length && i + 1 < c.Length; i++) {
                    var p = c[i + 1].Split('/'); float v, x; if (p.Length != 2 || !float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out v) || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                    minutos[i].Add(new Punto { T = t, V = v, Max = x });
                }
            }
            for (int i = 0; i < minutos.Length; i++) minutos[i].Sort((a, b) => a.T.CompareTo(b.T));
            if (viejas > 1440) { string tmp = Ruta + ".tmp"; File.WriteAllLines(tmp, quedan.ToArray()); File.Delete(Ruta); File.Move(tmp, Ruta); }
        } catch (Exception ex) { Log.Error("historial: " + ex.Message); }
    }
    public static List<Punto> Desde(string k, DateTime desde) {
        if (!leido) Leer(); int i = Array.IndexOf(Claves, k); var r = new List<Punto>(); if (i < 0) return r;
        bool hora = (DateTime.Now - desde).TotalMinutes <= 61; var f = fino[i];
        if (hora) { var corte = f.Count > 0 ? AlMinuto(f[0].T) : DateTime.MaxValue; r.AddRange(minutos[i].Where(x => x.T >= desde && x.T < corte)); r.AddRange(f.Where(x => x.T >= desde)); }
        else { r.AddRange(minutos[i].Where(x => x.T >= desde)); var ult = r.Count > 0 ? r[r.Count - 1].T.AddMinutes(1) : desde; r.AddRange(f.Where(x => x.T >= ult)); }
        return r;
    }
}

public class HistorialVentana : Form {
    static HistorialVentana abierta; static int rango = 1;   // 0 última hora, 1 últimas 24 h, 2 últimos 7 días
    public static void Abrir(string clave) {
        if (abierta != null && !abierta.IsDisposed) { if (clave != null) abierta.Elegir(clave); abierta.Activate(); return; }
        abierta = new HistorialVentana(clave); abierta.Show();
    }
    ComboBonito cb; BotonBonito[] bs; Panel graf; Timer t; int mouseX = -1;
    static readonly Color cF = Color.FromArgb(28, 29, 33), cP = Color.FromArgb(37, 38, 43), cAc = Color.FromArgb(79, 195, 247), cG = Color.FromArgb(163, 174, 187), cNaranja = Color.FromArgb(255, 159, 67);
    HistorialVentana(string clave) {
        Text = Idioma.T("Radar PC — Historial"); try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        SuspendLayout(); StartPosition = FormStartPosition.CenterScreen; BackColor = cF; ForeColor = Color.White; Font = new Font("Segoe UI", 10f); AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(760, 480);
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        cb = new ComboBonito { Fondo = Color.FromArgb(44, 46, 52), Borde = Color.FromArgb(70, 73, 82), Texto = Color.White, BackColor = cP, ForeColor = Color.White, Location = new Point(16, 16), Width = 270 };
        foreach (var k in Historial.Claves) cb.Items.Add(Idioma.T(Historial.Nombres[k]));
        cb.SelectedIndex = 1;
        bs = new[] { "Última hora", "Últimas 24 h", "7 días" }.Select((n, i) => new BotonBonito { Text = Idioma.T(n), Size = new Size(138, 34), Location = new Point(306 + i * 148, 12) }).ToArray();
        for (int i = 0; i < 3; i++) { int q = i; bs[i].Click += (s, e) => { rango = q; Estilo(); graf.Invalidate(); }; }
        graf = new DoblePanel { Location = new Point(16, 60), Size = new Size(728, 404), BackColor = cF, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        graf.Paint += (s, e) => Dibujar(e.Graphics, graf.Width, graf.Height, Historial.Claves[Math.Max(0, cb.SelectedIndex)], rango, mouseX);
        graf.MouseMove += (s, e) => { if (mouseX != e.X) { mouseX = e.X; graf.Invalidate(); } }; graf.MouseLeave += (s, e) => { mouseX = -1; graf.Invalidate(); };
        cb.SelectedIndexChanged += (s, e) => graf.Invalidate();
        Controls.Add(cb); foreach (var b in bs) Controls.Add(b); Controls.Add(graf); ResumeLayout(false); PerformAutoScale(); MinimumSize = Size;
        Estilo(); if (clave != null) Elegir(clave);
        t = new Timer { Interval = 10000 }; t.Tick += (s, e) => graf.Invalidate(); t.Start();
        FormClosed += (s, e) => { t.Stop(); t.Dispose(); abierta = null; };
    }
    public void Elegir(string clave) { int i = Array.IndexOf(Historial.Claves, clave); if (i >= 0) cb.SelectedIndex = i; }
    void Estilo() {
        for (int i = 0; i < bs.Length; i++) {
            var b = bs[i];
            if (i == rango) { b.Color1 = ColorTranslator.FromHtml("#2FA8E8"); b.Color2 = ColorTranslator.FromHtml("#7C6CFF"); b.SinBrillo = false; b.Contorno = Color.Empty; }
            else { b.Color1 = b.Color2 = cP; b.Contorno = Color.FromArgb(52, 54, 61); b.SinBrillo = true; }
            b.ForeColor = Color.White; b.Invalidate();
        }
    }
    static string Unidad(string k) { return k.EndsWith("_uso") ? " %" : k.EndsWith("_temp") ? "°" : k.StartsWith("red_") ? " Mbps" : k == "ping" ? " ms" : ""; }
    static string Valor(string k, double v) { return v.ToString(k.StartsWith("red_") && v < 10 ? "0.0" : "N0") + Unidad(k); }
    static string Dia(DateTime d) { string s = d.ToString(Idioma.Ingles ? "ddd d" : "ddd d", CultureInfo.GetCultureInfo(Idioma.Ingles ? "en-US" : "es-AR")).Replace(".", ""); return char.ToUpper(s[0]) + s.Substring(1); }
    static string Momento(DateTime d) { return (d.Date == DateTime.Today ? "" : d.Date == DateTime.Today.AddDays(-1) ? Idioma.T("Ayer") + " " : Dia(d) + ", ") + d.ToString("H:mm"); }
    static string Duracion(double seg) { int m = (int)Math.Round(seg / 60); return m < 1 ? Idioma.T("menos de un minuto") : m < 60 ? m + " min" : m / 60 + " h" + (m % 60 > 0 ? " " + m % 60 + " min" : ""); }

    static void Dibujar(Graphics g, int an, int al, string k, int rango, int mouseX) {
        float z = g.DpiX / 96f; g.ScaleTransform(z, z); float W = an / z, H = al / z, mx = mouseX / z;
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var hasta = DateTime.Now; var tope = hasta.AddHours(rango == 0 ? -1 : rango == 1 ? -24 : -168); var pts = Historial.Desde(k, tope);
        using (var bg = new SolidBrush(cP)) using (var gp = Redondo(new RectangleF(0, 0, W - 1, H - 1), 12)) g.FillPath(bg, gp);
        using (var fc = new Font("Segoe UI", 12f, GraphicsUnit.Pixel)) using (var fn = new Font("Segoe UI Semibold", 20f, GraphicsUnit.Pixel)) using (var fm = new Font("Segoe UI", 13f, GraphicsUnit.Pixel)) using (var bl = new SolidBrush(cG)) using (var bw = new SolidBrush(Color.White)) using (var ce = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) using (var de = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center }) {
            if (pts.Count < 2) { string v = k == "fps" ? "Todavía no hay datos. Los FPS se guardan mientras jugás." : "Todavía no hay datos. En un minuto vas a empezar a ver el gráfico."; using (var f = new Font("Segoe UI", 15f, GraphicsUnit.Pixel)) g.DrawString(Idioma.T(v), f, bl, new RectangleF(30, 0, W - 60, H), ce); return; }
            // Se muestra desde que hay datos: con poco tiempo guardado, el gráfico igual ocupa todo el ancho
            var desde = pts[0].T > tope ? pts[0].T : tope; if ((hasta - desde).TotalMinutes < 5) desde = hasta.AddMinutes(-5); double span = (hasta - desde).TotalSeconds;
            // Arriba, lo que importa en números
            var pico = pts[0]; double suma = 0, peso = 0, min = double.MaxValue, alto = 0; bool temp = k.EndsWith("_temp"), uso = k.EndsWith("_uso"); double lim = temp ? 85 : 90;
            for (int i = 0; i < pts.Count; i++) { double dt = i + 1 < pts.Count ? Math.Min(60, (pts[i + 1].T - pts[i].T).TotalSeconds) : 10; suma += pts[i].V * dt; peso += dt; min = Math.Min(min, pts[i].V); if (pts[i].V >= lim) alto += dt; if (pts[i].Max > pico.Max) pico = pts[i]; }
            var ult = pts[pts.Count - 1]; bool vivo = (hasta - ult.T).TotalMinutes < 2.5;
            var nums = new[] { new[] { vivo ? "Ahora" : "Último dato", Valor(k, ult.V), vivo ? "" : Momento(ult.T) }, new[] { "Promedio", Valor(k, suma / Math.Max(1, peso)), "" }, new[] { "Máximo", Valor(k, pico.Max), Momento(pico.T) }, new[] { "Mínimo", Valor(k, min), "" } }; float cw = (W - 40) / 4;
            for (int i = 0; i < 4; i++) { float x = 20 + i * cw; g.DrawString(Idioma.T(nums[i][0]), fc, bl, x, 12); g.DrawString(nums[i][1], fn, bw, x - 2, 27); if (nums[i][2] != "") g.DrawString(nums[i][2], fc, bl, x + g.MeasureString(nums[i][1], fn).Width + 3, 35); }
            // Escala: de 0 a 100 en los usos; en las temperaturas, solo el tramo que se usa
            double y0 = 0, y1 = 100; if (temp) { y0 = Math.Floor(Math.Min(min, 40) / 10) * 10; y1 = Math.Ceiling((pico.Max + 4) / 10) * 10; } else if (!uso) { double b = Math.Max(1, pico.Max * 1.03), p10 = Math.Pow(10, Math.Floor(Math.Log10(b))); y1 = new[] { 1, 1.2, 1.6, 2, 3, 4, 6, 8, 10 }.Select(q => q * p10).First(q => q >= b - 1e-9); }
            var r = new RectangleF(54, 70, W - 74, H - 70 - 62); Func<double, float> Y = v => r.Bottom - (float)((v - y0) / (y1 - y0)) * r.Height; Func<DateTime, float> X = d => r.Left + (float)((d - desde).TotalSeconds / span) * r.Width;
            int nl = temp ? (int)((y1 - y0) / 10) : 4; if (nl > 6) nl = (int)Math.Ceiling(nl / 2.0); double paso = temp ? ((y1 - y0) / 10 > 6 ? 20 : 10) : (y1 - y0) / 4;
            using (var pl = new Pen(Color.FromArgb(28, 255, 255, 255))) {
                for (double v = y0; v <= y1 + 0.001; v += paso) { float yy = Y(v); g.DrawLine(pl, r.Left, yy, r.Right, yy); g.DrawString(v.ToString(y1 < 4 ? "0.0#" : "0") + (temp ? "°" : uso ? "%" : ""), fc, bl, new RectangleF(0, yy - 9, r.Left - 8, 18), de); }
                // Horas redondas abajo
                int[] pasos = { 1, 2, 5, 10, 15, 30, 60, 120, 180, 240, 360, 720, 1440 }; int pm = pasos.FirstOrDefault(q => span / 60 / q <= Math.Max(3, r.Width / 90)); if (pm == 0 || span > 36 * 3600) pm = 1440;
                for (var d = desde.Date; d <= hasta; d = d.AddMinutes(pm)) { if (d < desde) continue; float xx = X(d); g.DrawLine(pl, xx, r.Bottom, xx, r.Bottom + 4); bool med = d.TimeOfDay == TimeSpan.Zero; if (xx > r.Left + 12 && xx < r.Right - 8) g.DrawString(med ? Dia(d) : d.ToString("H:mm"), fc, bl, new RectangleF(xx - 40, r.Bottom + 5, 80, 18), ce); }
            }
            // Tramos seguidos: donde la PC estuvo apagada, el gráfico se corta
            double cubo = Math.Max(1, span / (r.Width / 1.5)), corte = Math.Max(150, cubo * 2.5); var tramos = new List<List<PointF[]>>(); List<PointF[]> tr = null; DateTime ant = DateTime.MinValue;
            for (int i = 0; i < pts.Count; ) {
                int j = i; double s = 0, c = (pts[i].T - desde).TotalSeconds; float mp = 0; while (j < pts.Count && (pts[j].T - desde).TotalSeconds < c + cubo) { s += pts[j].V; mp = Math.Max(mp, pts[j].Max); j++; }
                if (tr == null || (pts[i].T - ant).TotalSeconds > corte) { tr = new List<PointF[]>(); tramos.Add(tr); }
                float x = X(pts[i].T); tr.Add(new[] { new PointF(x, Y(s / (j - i))), new PointF(x, Y(mp)) }); ant = pts[j - 1].T; i = j;
            }
            using (var bo = new SolidBrush(Color.FromArgb(12, 255, 255, 255))) for (int i = 0; i + 1 < tramos.Count; i++) { float a = tramos[i][tramos[i].Count - 1][0].X, b = tramos[i + 1][0][0].X; if (b - a < 3) continue; g.FillRectangle(bo, a, r.Top, b - a, r.Height); if (b - a > 76) g.DrawString(Idioma.T("Sin datos"), fc, bl, new RectangleF(a, r.Top, b - a, r.Height), ce); }
            if (temp && y1 > 85) using (var pr = new Pen(Color.FromArgb(150, cNaranja), 1f) { DashStyle = DashStyle.Dash }) g.DrawLine(pr, r.Left, Y(85), r.Right, Y(85));
            foreach (var q in tramos) {
                if (q.Count < 2) { using (var b = new SolidBrush(cAc)) g.FillEllipse(b, q[0][0].X - 1.5f, q[0][0].Y - 1.5f, 3, 3); continue; }
                var med = q.Select(p => p[0]).ToArray();
                using (var gp = new GraphicsPath()) { gp.AddLines(med); gp.AddLine(med[med.Length - 1].X, r.Bottom, med[0].X, r.Bottom); gp.CloseFigure(); using (var lg = new LinearGradientBrush(new PointF(0, r.Top - 1), new PointF(0, r.Bottom + 1), Color.FromArgb(95, cAc), Color.FromArgb(4, cAc))) g.FillPath(lg, gp); }
                if (rango > 0) using (var gp = new GraphicsPath()) { gp.AddLines(med); gp.AddLines(q.Select(p => p[1]).Reverse().ToArray()); gp.CloseFigure(); using (var b = new SolidBrush(Color.FromArgb(46, cAc))) g.FillPath(b, gp); }   // hasta dónde llegó cada minuto
                using (var pn = new Pen(cAc, 2f) { LineJoin = LineJoin.Round }) g.DrawLines(pn, med);
            }
            var pp = new PointF(X(pico.T), Y(pico.Max)); using (var b = new SolidBrush(cP)) g.FillEllipse(b, pp.X - 5, pp.Y - 5, 10, 10); using (var b = new SolidBrush(cNaranja)) g.FillEllipse(b, pp.X - 3.5f, pp.Y - 3.5f, 7, 7);
            // Abajo, qué significa
            string nota = temp ? (alto > 0 ? Idioma.T("Tiempo a 85° o más:") + " " + Duracion(alto) + ". " + Idioma.T("Si pasa seguido, conviene limpiar el polvo o mirar los ventiladores.") : pico.Max >= 85 ? Idioma.T("Hubo picos de 85° o más, pero duraron poco. Es normal.") : Idioma.T("Temperaturas normales: nunca llegó a 85°."))
                : uso ? (alto > 0 ? Idioma.T("Tiempo por encima del 90 %:") + " " + Duracion(alto) + "." : Idioma.T("No se mantuvo por encima del 90 %.")) : Idioma.T("Se guardan los últimos 7 días, aunque reinicies la PC.");
            using (var b = new SolidBrush(temp && alto > 0 ? cNaranja : Color.White)) g.DrawString(nota, fm, b, new RectangleF(20, H - 34, W - 40, 20));
            // El mouse encima: hora y valor exactos
            if (mouseX >= 0 && mx >= r.Left && mx <= r.Right) {
                var tt = desde.AddSeconds((mx - r.Left) / r.Width * span); var c = pts.OrderBy(p => Math.Abs((p.T - tt).TotalSeconds)).First(); if (Math.Abs(X(c.T) - mx) > 6) return;
                float x = X(c.T), y = Y(c.V); using (var pn = new Pen(Color.FromArgb(90, 255, 255, 255))) g.DrawLine(pn, x, r.Top, x, r.Bottom); g.FillEllipse(bw, x - 4, y - 4, 8, 8);
                string s = Momento(c.T) + "    " + Valor(k, c.V); float sw = g.MeasureString(s, fm).Width + 20; var rb = new RectangleF(Math.Max(r.Left, Math.Min(r.Right - sw, x - sw / 2)), Math.Max(r.Top, y - 38), sw, 26);
                using (var gp = Redondo(rb, 9)) using (var b = new SolidBrush(Color.FromArgb(245, 62, 65, 74))) g.FillPath(b, gp); g.DrawString(s, fm, bw, rb, ce);
            }
        }
    }
    static GraphicsPath Redondo(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }
}
