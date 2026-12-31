// Radar PC — recortar un video: se abre al terminar una grabación. Vista previa, línea de tiempo con dos manijas, copia recortada, reemplazar, GIF e imagen.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

// Muestra los cuadros desde un hilo propio, para que la ventana nunca se trabe
public class Reproductor : IDisposable {
    readonly Func<IFuenteVideo> crear; readonly Thread hilo; readonly AutoResetEvent ev = new AutoResetEvent(false); readonly object seguro = new object();
    volatile bool cerrar, sonando; double? pedido; double fin = double.MaxValue, pos; Bitmap frente, atras;
    public int Ancho, Alto; public double Dur, Fps = 30; public string Error; public volatile bool Listo;
    public Action AlCambiar;   // llega desde el hilo de fondo
    public Reproductor(Func<IFuenteVideo> f) { crear = f; hilo = new Thread(Trabajar) { IsBackground = true, Name = "Video" }; hilo.SetApartmentState(ApartmentState.MTA); }
    public void Arrancar() { hilo.Start(); }
    public bool Sonando { get { return sonando; } }
    public double Pos { get { lock (seguro) return pos; } }
    public void Ir(double s) { lock (seguro) { pedido = s; } ev.Set(); }
    public void Tocar(double desde, double hasta) { lock (seguro) { pedido = desde; fin = hasta; } sonando = true; ev.Set(); }
    public void Pausar() { sonando = false; ev.Set(); }
    public bool Con(Action<Bitmap> a) { lock (seguro) { if (frente == null) return false; a(frente); return true; } }
    void Avisar() { var a = AlCambiar; if (a != null) try { a(); } catch { } }
    void Publicar(double t) { lock (seguro) { var q = frente; frente = atras; atras = q; pos = t; } Avisar(); }
    void Trabajar() {
        try {
            using (var f = crear()) {
                Ancho = f.Ancho; Alto = f.Alto; Dur = f.Dur; Fps = f.Fps; frente = new Bitmap(Ancho, Alto, PixelFormat.Format32bppRgb); atras = new Bitmap(Ancho, Alto, PixelFormat.Format32bppRgb); double t, enLector = -1; if (f.Leer(out t, atras)) { enLector = t; Publicar(t); }
                Listo = true; Avisar(); var reloj = new System.Diagnostics.Stopwatch(); double base0 = 0;
                while (!cerrar) {
                    double? p; lock (seguro) { p = pedido; pedido = null; }
                    if (p != null) {
                        double m = 0.5 / Fps; if (enLector < 0 || p.Value < enLector - m || p.Value - enLector > 1) f.Ir(p.Value);   // si está apenas más adelante, se llega leyendo
                        bool hay = false; double u = Pos;
                        while (!cerrar && f.Leer(out t, atras)) { hay = true; u = enLector = t; if (t >= p.Value - m) break; lock (seguro) if (pedido != null) break; }   // si ya piden otro momento, no hace falta llegar a este
                        if (!hay) enLector = -1; else { if (u < p.Value - m) lock (seguro) if (pedido == null) enLector = -1; Publicar(u); }
                        base0 = u; reloj.Reset(); reloj.Start(); continue;
                    }
                    if (sonando) {
                        double hasta; lock (seguro) hasta = fin; if (!f.Leer(out t, atras)) { enLector = -1; sonando = false; Avisar(); continue; }
                        enLector = t; if (t >= hasta) { sonando = false; Avisar(); continue; }
                        double falta = t - base0 - reloj.Elapsed.TotalSeconds; if (falta > 0.002) ev.WaitOne((int)Math.Min(500, falta * 1000));
                        if (falta < -0.25) { base0 = t; reloj.Reset(); reloj.Start(); }   // la PC no llega: se sigue desde acá en lugar de correr
                        Publicar(t); continue;
                    }
                    ev.WaitOne(200);
                }
            }
        } catch (Exception e) { Error = e.Message; sonando = false; Log.Error("editor de video: " + e); Avisar(); }
    }
    public void Dispose() { AlCambiar = null; cerrar = true; sonando = false; ev.Set(); if (hilo.IsAlive) hilo.Join(4000); lock (seguro) { if (frente != null) frente.Dispose(); if (atras != null) atras.Dispose(); frente = atras = null; } }
}

public static class RecorteVideo {
    // Vuelve a guardar solo el tramo elegido. avance recibe de 0 a 1 y devuelve false para cancelar
    public static void Mp4(Func<IFuenteVideo> crear, Func<int, int, double, EscritorMF> escribir, string salida, double ini, double fin, Func<double, bool> avance) {
        using (var f = crear()) using (var w = escribir(f.Ancho, f.Alto, f.Fps)) using (var b = new Bitmap(f.Ancho, f.Alto, PixelFormat.Format32bppRgb)) {
            f.Ir(ini); double t, m = 0.5 / f.Fps, ult = -1; int n = 0;
            while (f.Leer(out t, b)) { if (t < ini - m) continue; if (t >= fin) break; double q = Math.Max(0, t - ini); if (q <= ult) q = ult + 0.0001; w.Escribir(b, q, 1 / f.Fps); ult = q; n++; if (!avance((t - ini) / (Math.Min(fin, f.Dur) - ini))) throw new OperationCanceledException(); }
            if (n == 0) throw new Exception("No quedó ningún cuadro"); w.Terminar();
        }
    }
    public static void Gif(Func<IFuenteVideo> crear, string salida, double ini, double fin, int maxAncho, double fps, Func<double, bool> avance) {
        using (var f = crear()) {
            double real = Math.Min(fin, f.Dur); float k = Math.Min(1f, maxAncho / (float)f.Ancho); int an = Math.Max(2, (int)(f.Ancho * k)), al = Math.Max(2, (int)(f.Alto * k)); double t, m = 0.5 / f.Fps;
            using (var b = new Bitmap(f.Ancho, f.Alto, PixelFormat.Format32bppRgb)) using (var ch = new Bitmap(an, al, PixelFormat.Format32bppRgb)) using (var g = Graphics.FromImage(ch)) using (var fs = new FileStream(salida, FileMode.Create)) using (var bs = new BufferedStream(fs, 1 << 18)) using (var gif = new GifAnimado(bs, an, al, fps)) {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.CompositingMode = CompositingMode.SourceCopy; Action achicar = () => g.DrawImage(b, new Rectangle(0, 0, an, al), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
                for (int i = 0; i < 6; i++) { double q = ini + (real - ini) * (i + 0.5) / 6; f.Ir(q); bool hay = false; while (f.Leer(out t, b)) { hay = true; if (t >= q - m) break; } if (hay) { achicar(); gif.Muestra(ch); } if (!avance(0.1 * i / 6)) throw new OperationCanceledException(); }
                gif.Empezar(); f.Ir(ini); double prox = ini; int n = 0;
                while (f.Leer(out t, b)) { if (t < ini - m) continue; if (t >= fin) break; if (t < prox - m) continue; achicar(); do { gif.Cuadro(ch); n++; prox += 1 / fps; } while (prox <= t - m); if (!avance(0.1 + 0.9 * (t - ini) / (real - ini))) throw new OperationCanceledException(); }
                if (n == 0) throw new Exception("No quedó ningún cuadro");
            }
        }
    }
}

public class EditorVideo : Form {
    static readonly Color cF = Color.FromArgb(20, 21, 25), cP = Color.FromArgb(36, 37, 43), cB = Color.FromArgb(58, 60, 68), cG = Color.FromArgb(163, 170, 182), cA = Color.FromArgb(58, 124, 220);
    readonly string ruta; Reproductor rep; readonly Func<string, IFuenteVideo> abrir; double ini, fin, dur; bool armado; int arr = 0; bool ocupado, cancelar; double avance; string estado = ""; bool estadoMal; string ultimo;
    BotonBonito bCop, bCopia, bReemp, bGif, bImg, bBorrar; bool copiado; Rectangle rVideo, rPlay, rAtras, rAdel, rPista, rEstado; System.Windows.Forms.Timer reloj;

    public static void Abrir(string ruta) {
        try { var f = new EditorVideo(ruta, null); f.Show(); f.Activate(); f.TopMost = true; f.TopMost = false; } catch (Exception e) { Log.Error("editor de video: " + e.Message); }
    }
    public EditorVideo(string ruta, Func<string, IFuenteVideo> fuente) {
        this.ruta = ruta; abrir = fuente ?? (r => new LectorMF(r)); AutoScaleMode = AutoScaleMode.None; float k = Esc();
        Text = Idioma.T("Recortar video") + " — " + Path.GetFileName(ruta); try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        BackColor = cF; ForeColor = Color.White; Font = new Font("Segoe UI", 14 * k, GraphicsUnit.Pixel); DoubleBuffered = true; KeyPreview = true; StartPosition = FormStartPosition.CenterScreen; SetStyle(ControlStyles.ResizeRedraw, true);
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size((int)Math.Min(1000 * k, wa.Width * 0.9), (int)Math.Min(720 * k, wa.Height * 0.88)); MinimumSize = new Size((int)Math.Min(930 * k, wa.Width), (int)Math.Min(520 * k, wa.Height));
        HandleCreated += (s, e) => { try { Dwm.Estilo(Handle, true, "ninguno"); } catch { } };
        bCop = Boton("Copiar video", 150, true, () => CopiarVideo()); bCopia = Boton("Guardar copia", 134, false, () => GuardarCopia()); bReemp = Boton("Reemplazar original", 166, false, () => Reemplazar()); bGif = Boton("Exportar GIF", 120, false, () => ExportarGif()); bImg = Boton("Guardar imagen", 134, false, () => GuardarImagen()); bBorrar = Boton("Borrar grabación", 144, false, () => BorrarGrabacion()); bBorrar.ForeColor = Color.FromArgb(255, 140, 140);
        reloj = new System.Windows.Forms.Timer { Interval = 100 }; reloj.Tick += (s, e) => Invalidate(new Rectangle(0, rVideo.Bottom, ClientSize.Width, ClientSize.Height - rVideo.Bottom)); Acomodar(); Cargar();
    }
    float Esc() { try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f); } catch { return 1f; } }
    BotonBonito Boton(string t, int an, bool fuerte, Action a) {
        float k = Esc(); var b = new BotonBonito { Text = Idioma.T(t), Size = new Size((int)(an * k), (int)(38 * k)), Color1 = fuerte ? cA : cP, Color2 = fuerte ? cA : cP, SinBrillo = true, Contorno = fuerte ? Color.Empty : cB, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 13.5f * k, GraphicsUnit.Pixel), TabStop = false };
        b.Click += (s, e) => { if (armado && !ocupado) a(); }; Controls.Add(b); return b;
    }
    void Cargar() {
        rep = new Reproductor(() => abrir(ruta)); rep.AlCambiar = () => { try { if (IsHandleCreated) BeginInvoke((Action)Cambio); } catch { } }; HandleCreated += Primera; rep.Arrancar();
    }
    void Primera(object s, EventArgs e) { try { BeginInvoke((Action)Cambio); } catch { } }
    void Cambio() {
        if (rep == null) return; if (rep.Error != null && !armado) { Decir(Idioma.T("No se pudo abrir el video") + ": " + rep.Error, true); return; }
        if (rep.Listo && !armado) { armado = true; if (dur <= 0) { dur = rep.Dur; ini = 0; fin = dur; } }
        Invalidate(rVideo); Invalidate(new Rectangle(0, rVideo.Bottom, ClientSize.Width, rEstado.Bottom - rVideo.Bottom));
    }
    void Decir(string s, bool mal) { estado = s; estadoMal = mal; Invalidate(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Acomodar(); }
    void Acomodar() {
        if (bCopia == null) return; float k = Esc(); int m = (int)(20 * k), W = ClientSize.Width, H = ClientSize.Height; int by = H - m - bCopia.Height, x = W - m;
        foreach (var b in new[] { bCop, bCopia, bReemp, bGif, bImg }) { x -= b.Width; b.Location = new Point(x, by); x -= (int)(8 * k); } bBorrar.Location = new Point(m, by);
        int yT = by - (int)(152 * k); rVideo = new Rectangle(m, m, W - m * 2, Math.Max(60, yT - m - (int)(8 * k))); int c = (int)(38 * k); rAtras = new Rectangle(m, yT, c, c); rPlay = new Rectangle(rAtras.Right + 4, yT, c, c); rAdel = new Rectangle(rPlay.Right + 4, yT, c, c);
        rPista = new Rectangle(m + (int)(10 * k), yT + (int)(58 * k), W - m * 2 - (int)(20 * k), (int)(8 * k)); rEstado = new Rectangle(m, yT + (int)(84 * k), W - m * 2, (int)(60 * k)); Invalidate();
    }
    static string Hora(double s) { if (s < 0) s = 0; int d = (int)Math.Round(s * 100); return (d / 6000) + ":" + (d / 100 % 60).ToString("00") + "." + (d % 100).ToString("00"); }
    float XDe(double s) { return dur > 0 ? rPista.X + (float)(rPista.Width * Math.Max(0, Math.Min(1, s / dur))) : rPista.X; }
    double SDe(int x) { return Math.Max(0, Math.Min(dur, (x - rPista.X) / (double)rPista.Width * dur)); }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; float k = Esc(); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var p = Red(rVideo, 14 * k)) { g.FillPath(Brushes.Black, p); if (rep != null && e.ClipRectangle.IntersectsWith(rVideo)) { var st = g.Save(); g.SetClip(p); rep.Con(b => { float q = Math.Min(rVideo.Width / (float)b.Width, rVideo.Height / (float)b.Height); float iw = b.Width * q, ih = b.Height * q; g.InterpolationMode = rep.Sonando ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBilinear; g.DrawImage(b, rVideo.X + (rVideo.Width - iw) / 2, rVideo.Y + (rVideo.Height - ih) / 2, iw, ih); }); g.Restore(st); } }
        if (!armado) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) using (var b = new SolidBrush(cG)) g.DrawString(estado != "" ? estado : Idioma.T("Abriendo el video…"), Font, b, rVideo, sf);
        if (!armado) return;
        // Controles
        using (var b = new SolidBrush(Color.White)) {
            Tri(g, b, rAtras, -1, true); Tri(g, b, rAdel, 1, true); using (var c = new SolidBrush(cP)) g.FillEllipse(c, rPlay);
            if (rep.Sonando) { float q = rPlay.Width / 38f; g.FillRectangle(b, rPlay.X + 13 * q, rPlay.Y + 12 * q, 4 * q, 14 * q); g.FillRectangle(b, rPlay.X + 21 * q, rPlay.Y + 12 * q, 4 * q, 14 * q); } else Tri(g, b, rPlay, 1, false);
        }
        double pos = rep.Pos; using (var fn = new Font("Segoe UI Semibold", 17 * k, GraphicsUnit.Pixel)) using (var c = new SolidBrush(cG)) {
            string a = Hora(pos); g.DrawString(a, fn, Brushes.White, rAdel.Right + 12 * k, rAdel.Y + 7 * k); g.DrawString("/ " + Hora(dur), Font, c, rAdel.Right + 14 * k + g.MeasureString(a, fn).Width, rAdel.Y + 10 * k);
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }) g.DrawString(rep.Ancho + " × " + rep.Alto + ", " + Path.GetFileName(ruta), Font, c, new RectangleF(ClientSize.Width / 2, rAdel.Y + 10 * k, rVideo.Right - ClientSize.Width / 2, 24 * k), sf);
        }
        // Línea de tiempo
        float xi = XDe(ini), xf = XDe(fin), xp = XDe(pos), my = rPista.Y + rPista.Height / 2f;
        using (var p = Red(rPista, rPista.Height / 2f)) using (var c = new SolidBrush(cB)) g.FillPath(c, p); using (var c = new SolidBrush(cA)) g.FillRectangle(c, xi, rPista.Y, Math.Max(1, xf - xi), rPista.Height);
        using (var pn = new Pen(Color.White, 2 * k)) g.DrawLine(pn, xp, my - 13 * k, xp, my + 13 * k); g.FillEllipse(Brushes.White, xp - 4 * k, my - 18 * k, 8 * k, 8 * k);
        foreach (var x in new[] { xi, xf }) { var rm = new RectangleF(x - 7 * k, my - 15 * k, 14 * k, 30 * k); using (var p = Red(rm, 5 * k)) { g.FillPath(Brushes.White, p); using (var pn = new Pen(cF, 1.5f)) g.DrawPath(pn, p); } using (var pn = new Pen(cF, 2 * k)) g.DrawLine(pn, x, my - 6 * k, x, my + 6 * k); }
        // Datos y estado
        float y = rEstado.Y; Dato(g, Idioma.T("Empieza"), Hora(ini), rEstado.X, y, 0); Dato(g, Idioma.T("Queda"), Hora(fin - ini), ClientSize.Width / 2f, y, 1); Dato(g, Idioma.T("Termina"), Hora(fin), rEstado.Right, y, 2);
        if (ocupado) { var rb = new RectangleF(rEstado.X, y + 32 * k, rEstado.Width - 170 * k, 6 * k); using (var p = Red(rb, 3 * k)) using (var c = new SolidBrush(cB)) g.FillPath(c, p); using (var c = new SolidBrush(Color.FromArgb(76, 208, 170))) using (var p = Red(new RectangleF(rb.X, rb.Y, Math.Max(6 * k, (float)(rb.Width * avance)), rb.Height), 3 * k)) g.FillPath(c, p); using (var c = new SolidBrush(cG)) g.DrawString((int)(avance * 100) + "%, " + Idioma.T("Esc para cancelar"), Font, c, rb.Right + 10 * k, y + 25 * k); }
        else if (estado != "") {   // el resultado se ve de lejos: una franja de color con lo que pasó y, si hay archivo, cómo encontrarlo
            Color ce = estadoMal ? Color.FromArgb(214, 84, 84) : Color.FromArgb(46, 160, 112); var rf = Franja(k); using (var p = Red(rf, 10 * k)) using (var c = new SolidBrush(Color.FromArgb(70, ce))) g.FillPath(c, p);
            float der = rf.Right - 14 * k; if (!estadoMal && ultimo != null && !copiado) { string v = Idioma.T("Ver en la carpeta"); using (var fu = new Font(Font, FontStyle.Underline)) { float vw = g.MeasureString(v, fu).Width; g.DrawString(v, fu, Brushes.White, der - vw, rf.Y + 6 * k); der -= vw + 12 * k; } }
            using (var fn = new Font("Segoe UI Semibold", 14 * k, GraphicsUnit.Pixel)) using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }) g.DrawString((estadoMal ? "" : "\u2713  ") + estado, fn, Brushes.White, new RectangleF(rf.X + 14 * k, rf.Y + 6 * k, der - rf.X - 14 * k, 22 * k), sf);
        }
    }
    RectangleF Franja(float k) { return new RectangleF(rEstado.X, rEstado.Y + 26 * k, rEstado.Width, 32 * k); }
    void Dato(Graphics g, string a, string b, float x, float y, int al) {
        using (var fn = new Font("Segoe UI Semibold", 14.5f * Esc(), GraphicsUnit.Pixel)) using (var c = new SolidBrush(cG)) { float wa = g.MeasureString(a, Font).Width + 5 * Esc(), wb = g.MeasureString(b, fn).Width, x0 = al == 0 ? x : al == 1 ? x - (wa + wb) / 2 : x - wa - wb; g.DrawString(a, Font, c, x0, y); g.DrawString(b, fn, Brushes.White, x0 + wa, y); }
    }
    static void Tri(Graphics g, Brush b, Rectangle r, int s, bool barra) { float q = r.Width / 38f, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, t = barra ? 6 * q : 8 * q; g.FillPolygon(b, new[] { new PointF(cx - s * t * 0.7f, cy - t), new PointF(cx - s * t * 0.7f, cy + t), new PointF(cx + s * t, cy) }); if (barra) g.FillRectangle(b, s > 0 ? cx - t * 0.7f - 4 * q : cx + t * 0.7f + 1.5f * q, cy - t, 2.5f * q, t * 2); }
    static GraphicsPath Red(RectangleF r, float rad) { rad = Math.Max(0.5f, Math.Min(rad, Math.Min(r.Width, r.Height) / 2)); var p = new GraphicsPath(); float d = rad * 2; p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }

    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e); if (!armado || ocupado || e.Button != MouseButtons.Left) return; float k = Esc();
        if (rPlay.Contains(e.Location) || rVideo.Contains(e.Location)) { Alternar(); return; } if (rAtras.Contains(e.Location)) { Paso(-1); return; } if (rAdel.Contains(e.Location)) { Paso(1); return; }
        if (e.Y < rPista.Y - 22 * k || e.Y > rPista.Bottom + 22 * k) return; rep.Pausar(); float di = Math.Abs(e.X - XDe(ini)), df = Math.Abs(e.X - XDe(fin));
        arr = di <= 12 * k && di <= df ? 1 : df <= 12 * k ? 2 : 3; Capture = true; Mover(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e); if (arr > 0) { Mover(e.X); return; } float k = Esc(); bool pista = armado && e.Y > rPista.Y - 20 * k && e.Y < rPista.Bottom + 20 * k;
        Cursor = pista && (Math.Abs(e.X - XDe(ini)) <= 12 * k || Math.Abs(e.X - XDe(fin)) <= 12 * k) ? Cursors.SizeWE : pista || (armado && !ocupado && !estadoMal && !copiado && ultimo != null && estado != "" && Franja(k).Contains(e.Location)) || rPlay.Contains(e.Location) || rAtras.Contains(e.Location) || rAdel.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); arr = 0; }
    void Mover(int x) {
        double s = SDe(x), min = Math.Min(0.2, dur); if (arr == 1) { ini = Math.Max(0, Math.Min(s, fin - min)); s = ini; } else if (arr == 2) { fin = Math.Min(dur, Math.Max(s, ini + min)); s = Math.Max(ini, fin - 1 / rep.Fps); }
        rep.Ir(s); estado = ""; Invalidate(new Rectangle(0, rVideo.Bottom, ClientSize.Width, ClientSize.Height - rVideo.Bottom));
    }
    void Alternar() { if (rep.Sonando) rep.Pausar(); else { double p = rep.Pos; rep.Tocar(p < ini - 0.02 || p >= fin - 2 / rep.Fps ? ini : p, fin); } reloj.Enabled = true; Invalidate(); }
    void Paso(int n) { rep.Pausar(); rep.Ir(Math.Max(0, Math.Min(dur - 0.5 / rep.Fps, rep.Pos + n / rep.Fps))); }
    protected override bool ProcessCmdKey(ref Message m, Keys t) {
        if (t == Keys.Escape) { if (ocupado) cancelar = true; else Close(); return true; } if (!armado || ocupado) return base.ProcessCmdKey(ref m, t);
        if (t == (Keys.Control | Keys.C)) { CopiarVideo(); return true; } if (t == (Keys.Control | Keys.S)) { GuardarCopia(); return true; }
        if (t == Keys.Space) { Alternar(); return true; } if (t == Keys.Left) { Paso(-1); return true; } if (t == Keys.Right) { Paso(1); return true; }
        if (t == Keys.I) { ini = Math.Min(rep.Pos, fin - 0.2); if (ini < 0) ini = 0; Invalidate(); return true; } if (t == Keys.O) { fin = Math.Max(Math.Min(dur, rep.Pos + 1 / rep.Fps), ini + 0.2); if (fin > dur) fin = dur; Invalidate(); return true; }
        return base.ProcessCmdKey(ref m, t);
    }
    protected override void OnFormClosing(FormClosingEventArgs e) { if (ocupado) { cancelar = true; e.Cancel = e.CloseReason == CloseReason.UserClosing; } base.OnFormClosing(e); }
    protected override void OnFormClosed(FormClosedEventArgs e) { reloj.Dispose(); if (rep != null) { rep.Dispose(); rep = null; } base.OnFormClosed(e); }

    // ---- Guardar
    string Libre(string sufijo, string ext) { string d = Path.GetDirectoryName(ruta), n = Path.GetFileNameWithoutExtension(ruta); for (int i = 1; ; i++) { string r = Path.Combine(d, n + " " + sufijo + (i > 1 ? " " + i : "") + ext); if (!File.Exists(r)) return r; } }
    void Trabajo(string salida, Action<Func<double, bool>> hacer, Action<bool> alFinal) {
        rep.Pausar(); ocupado = true; cancelar = false; avance = 0; estado = ""; reloj.Start(); Botones(false);
        var h = new Thread(() => {
            string err = null; bool ok = false; try { hacer(q => { avance = Math.Max(0, Math.Min(1, q)); return !cancelar; }); ok = true; } catch (OperationCanceledException) { } catch (Exception ex) { err = ex.Message; Log.Error("recortar video: " + ex); }
            if (!ok) try { if (File.Exists(salida)) File.Delete(salida); } catch { }
            try { BeginInvoke((Action)(() => { ocupado = false; Botones(true); if (err != null) Decir(Idioma.T("No se pudo guardar") + ": " + err, true); else if (!ok) Decir(Idioma.T("Cancelado"), false); alFinal(ok); Invalidate(); })); } catch { }
        }); h.IsBackground = true; h.SetApartmentState(ApartmentState.MTA); h.Start();
    }
    void Botones(bool v) { foreach (var b in new[] { bCop, bCopia, bReemp, bGif, bImg, bBorrar }) b.Enabled = v; }
    void Listo(string s) { ultimo = s; copiado = false; Decir(Idioma.T("Guardado") + ": " + Path.GetFileName(s), false); }
    void Recortar(string salida, Action<bool> fin2) { double a = ini, b = fin >= dur ? dur + 1 : fin; Trabajo(salida, av => RecorteVideo.Mp4(() => abrir(ruta), (an, al, fps) => new EscritorMF(salida, an, al, fps), salida, a, b, av), fin2); }
    bool Entero { get { return ini <= 0.01 && fin >= dur - 0.01; } }
    // Sin nada que cortar se copia el archivo tal cual: es inmediato y no pierde calidad
    void Hacer(string salida, Action<bool> fin2) { if (Entero) Trabajo(salida, av => File.Copy(ruta, salida, true), fin2); else Recortar(salida, fin2); }
    void GuardarCopia() { string s = Libre(Idioma.T(Entero ? "copia" : "recortado"), ".mp4"); Hacer(s, ok => { if (ok) Listo(s); }); }
    static string CarpetaTemp() {
        string d = Path.Combine(Path.GetTempPath(), "Radar PC videos"); Directory.CreateDirectory(d);
        foreach (var f in Directory.GetFiles(d, "*.mp4")) try { if ((DateTime.Now - File.GetLastWriteTime(f)).TotalDays > 2) File.Delete(f); } catch { }   // lo copiado hace días ya no hace falta
        return d;
    }
    // Deja el tramo elegido listo para pegar (WhatsApp, un chat, un mail, una carpeta) sin guardar otro archivo en Videos
    void CopiarVideo() {
        string n = Path.GetFileNameWithoutExtension(ruta), d; try { d = CarpetaTemp(); } catch (Exception ex) { Decir(Idioma.T("No se pudo copiar") + ": " + ex.Message, true); return; }
        string s = Path.Combine(d, n + ".mp4"); for (int i = 2; File.Exists(s); i++) s = Path.Combine(d, n + " " + i + ".mp4");
        Hacer(s, ok => {
            if (!ok) return; try { File.SetLastWriteTime(s, DateTime.Now); } catch { }
            string er = null; for (int i = 0; i < 6; i++) try { var c = new System.Collections.Specialized.StringCollection(); c.Add(s); Clipboard.SetFileDropList(c); er = null; break; } catch (Exception ex) { er = ex.Message; Thread.Sleep(80); }   // otro programa puede tener ocupado el portapapeles un instante
            if (er != null) { Log.Error("copiar video: " + er); Decir(Idioma.T("No se pudo copiar") + ": " + er, true); return; }
            ultimo = s; copiado = true; Decir(Idioma.T("Copiado. Pegalo donde quieras con Ctrl + V"), false);
        });
    }
    // A la papelera, por si después hace falta
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)] struct OPER { public IntPtr hwnd; public uint func; public string de, a; public ushort flags; public bool anulada; public IntPtr mapa; public string titulo; }
    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SHFileOperation(ref OPER o);
    void BorrarGrabacion() {
        if (MessageBox.Show(this, Idioma.T("¿Mandar esta grabación a la papelera? Lo que ya copiaste se puede seguir pegando."), "Radar PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        rep.Dispose(); rep = null; armado = false; int r = -1; try { var o = new OPER { hwnd = Handle, func = 3, de = ruta + "\0\0", flags = 0x40 | 0x10 | 0x4 | 0x400 }; r = SHFileOperation(ref o); } catch (Exception ex) { Log.Error("borrar grabación: " + ex.Message); }
        if (r == 0 && !File.Exists(ruta)) { Close(); return; } dur = 0; HandleCreated -= Primera; Cargar(); Decir(Idioma.T("No se pudo borrar la grabación"), true);
    }
    void Reemplazar() {
        if (Entero) { Decir(Idioma.T("Mové las manijas para elegir qué parte queda"), true); return; }
        if (MessageBox.Show(this, Idioma.T("¿Reemplazar el video original por la parte elegida? Lo que quede afuera se pierde."), "Radar PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string tmp = Libre("tmp", ".mp4"); Recortar(tmp, ok => {
            if (!ok) return; rep.Dispose(); armado = false; dur = 0; string err = null; string viejo = tmp + ".viejo";   // primero se suelta el archivo; el original se borra recién cuando el nuevo ya está en su lugar
            try { File.Move(ruta, viejo); try { File.Move(tmp, ruta); } catch { File.Move(viejo, ruta); throw; } File.Delete(viejo); } catch (Exception ex) { err = ex.Message; Log.Error("reemplazar video: " + ex.Message); }
            HandleCreated -= Primera; Cargar(); if (err != null) Decir(Idioma.T("No se pudo reemplazar. La parte recortada quedó en") + " " + tmp, true); else Listo(ruta);
        });
    }
    void ExportarGif() {
        if (fin - ini > 30 && MessageBox.Show(this, Idioma.T("Un GIF de más de 30 segundos puede pesar mucho. ¿Lo hago igual?"), "Radar PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string s = Libre(Idioma.T("recortado"), ".gif"); double a = ini, b = fin >= dur ? dur + 1 : fin; Trabajo(s, av => RecorteVideo.Gif(() => abrir(ruta), s, a, b, 720, 12.5, av), ok => { if (ok) Listo(s); });
    }
    void GuardarImagen() { try { rep.Pausar(); string s = Libre(Hora(rep.Pos).Replace(':', '.'), ".png"); rep.Con(b => b.Save(s, ImageFormat.Png)); Listo(s); } catch (Exception ex) { Decir(Idioma.T("No se pudo guardar") + ": " + ex.Message, true); } }
    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); if (armado && !ocupado && !estadoMal && !copiado && ultimo != null && estado != "" && Franja(Esc()).Contains(e.Location)) try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + ultimo + "\""); } catch { } }
}
