// Radar PC — ventana "Hay una versión nueva": aparece abajo a la derecha con lo que cambia. La persona decide cuándo actualizar.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public class ActualizarVentana : Form {
    static ActualizarVentana abierta;
    public static bool Visible_ { get { return abierta != null && !abierta.IsDisposed; } }
    public static void Abrir(bool activar) {
        var n = Actualizador.Nueva; if (n == null) return;
        if (Visible_) { if (activar) abierta.Activate(); return; }
        abierta = new ActualizarVentana(n, activar, 0); abierta.Show(); if (activar) abierta.Activate();
    }
    // Después de actualizar: lo mismo, pero contando lo que ya cambió
    public static void Novedades(Publicado p) { if (Visible_) return; abierta = new ActualizarVentana(p, false, 3); abierta.Show(); }
    readonly Publicado nueva; readonly bool activar; int modo; float z = 1, alto; string sobre = ""; Timer t; DateTime nace = DateTime.UtcNow, guino = DateTime.UtcNow.AddSeconds(2);   // modo: 0 pregunta, 1 instalando, 2 no se pudo, 3 ya se actualizó
    readonly Dictionary<string, RectangleF> zonas = new Dictionary<string, RectangleF>(); const float AN = 580, LISTA = 330;
    static readonly Color cF = Color.FromArgb(28, 29, 33), cG = Color.FromArgb(163, 174, 187), cB = Color.FromArgb(58, 60, 68), cAz = Color.FromArgb(79, 195, 247);
    protected override bool ShowWithoutActivation { get { return !activar; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ClassStyle |= 0x20000; return c; } }   // sombra
    ActualizarVentana(Publicado p, bool act, int mo) {
        nueva = p; activar = act; modo = mo; Text = Idioma.T(mo == 3 ? "Radar PC se actualizó" : "Hay una versión nueva de Radar PC"); try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        FormBorderStyle = FormBorderStyle.None; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual; TopMost = true; BackColor = cF; DoubleBuffered = true; KeyPreview = true;
        HandleCreated += (s, e) => { Dwm.Redondear(Handle); };
        using (var b = new Bitmap(1, 1)) using (var g = CreateGraphics()) { z = g.DpiX / 96f; alto = Dibujar(g, true); }
        Size = new Size((int)Math.Ceiling(AN * z), (int)Math.Ceiling(alto * z)); var a = Screen.PrimaryScreen.WorkingArea; int m = (int)(16 * z); Location = new Point(a.Right - Width - m, a.Bottom - Height - m);
        MouseMove += (s, e) => { string q = En(e.Location); if (q != sobre) { sobre = q; Cursor = q == "" ? Cursors.Default : Cursors.Hand; Invalidate(); } }; MouseLeave += (s, e) => { sobre = ""; Invalidate(); };
        MouseUp += (s, e) => { if (e.Button == MouseButtons.Left) Tocar(En(e.Location)); }; KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && modo != 1) Close(); };
        t = new Timer { Interval = 33 }; t.Tick += (s, e) => Tic(); t.Start(); FormClosed += (s, e) => { t.Stop(); t.Dispose(); if (abierta == this) abierta = null; };
    }
    string En(Point p) { foreach (var q in zonas) if (q.Value.Contains(p.X / z, p.Y / z)) return q.Key; return ""; }
    void Tocar(string q) {
        if (q == "luego" || q == "cerrar" || (q == "ya" && modo == 3)) Close(); else if (q == "ver") Actualizador.Abrir(Publicado.Novedades(nueva.Version));
        else if (q == "ya") { modo = Actualizador.Instalar() ? 1 : 2; if (!Actualizador.Instalado) Close(); else Invalidate(); }
    }
    DateTime visto;
    void Tic() {
        if (modo == 1 && (DateTime.UtcNow - visto).TotalSeconds > 1) { visto = DateTime.UtcNow; if (Actualizador.NoPudo()) modo = 2; }
        if (modo == 1) Invalidate(); else Invalidate(new Rectangle(0, 0, (int)(100 * z), (int)(96 * z)));
    }
    protected override void OnPaint(PaintEventArgs e) { Dibujar(e.Graphics, false); }
    // medir: no dibuja, solo devuelve el alto que hace falta
    float Dibujar(Graphics g, bool medir) {
        g.ResetTransform(); g.ScaleTransform(z, z); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; zonas.Clear(); float x = 24, w = AN - 48;
        using (var ft = new Font("Segoe UI Semibold", 20f, GraphicsUnit.Pixel)) using (var fn = new Font("Segoe UI", 14f, GraphicsUnit.Pixel)) using (var fb = new Font("Segoe UI Semibold", 14.5f, GraphicsUnit.Pixel)) using (var bl = new SolidBrush(Color.White)) using (var gr = new SolidBrush(cG)) using (var cla = new SolidBrush(Color.FromArgb(222, 226, 232))) using (var az = new SolidBrush(cAz)) using (var ce = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) {
            if (!medir) {
                float gu = (float)(DateTime.UtcNow - guino).TotalSeconds, p = gu < 0 ? 0 : Math.Max(0, 1 - Math.Abs(gu - 0.13f) / 0.13f); if (gu > 0.28f) guino = DateTime.UtcNow.AddSeconds(3); var c = PointToClient(Cursor.Position); float dx = c.X / z - 54, dy = c.Y / z - 54, d = Math.Max(1, (float)Math.Sqrt(dx * dx + dy * dy)), f = Math.Min(1, d / 60);
                BindiDibujo.Dibujar(g, new RectangleF(20, 18, 66, 66), p, dx / d * f, dy / d * f);
            }
            g.DrawString(Idioma.T(modo == 3 ? "Radar PC se actualizó" : "Hay una versión nueva"), ft, medir ? Brushes.Transparent : bl, 100, 24); g.DrawString(modo == 3 ? Idioma.T("Ya tenés la versión") + " " + Publicado.Corta(nueva.Version) : Publicado.Corta(nueva.Version) + "   " + Idioma.T("Tenés la") + " " + Publicado.Corta(Programa.Version), fn, medir ? Brushes.Transparent : gr, 101, 53);
            if (!medir && modo != 1) {   // cerrar
                var rx = new RectangleF(AN - 46, 14, 32, 32); zonas["cerrar"] = rx; if (sobre == "cerrar") using (var q = Redondo(rx, 16)) using (var b = new SolidBrush(cB)) g.FillPath(b, q);
                using (var pe = new Pen(sobre == "cerrar" ? Color.White : cG, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { g.DrawLine(pe, rx.X + 11, rx.Y + 11, rx.Right - 11, rx.Bottom - 11); g.DrawLine(pe, rx.Right - 11, rx.Y + 11, rx.X + 11, rx.Bottom - 11); }
            }
            float y = 104; if (nueva.Cambios.Count > 0) { if (!medir) g.DrawString(Idioma.T(modo == 3 ? "Qué cambió" : "Qué cambia"), fb, bl, x - 2, y); y += 28; }
            float tope = y + LISTA; int n = 0;
            foreach (var l in nueva.Cambios) {
                var s = g.MeasureString(l, fn, new SizeF(w - 18, 400)); if (y + s.Height > tope) break; n++;
                if (!medir) { g.FillEllipse(az, x + 1, y + s.Height / (float)Math.Max(1, Math.Round(s.Height / 19f)) / 2 - 2.5f, 5, 5); g.DrawString(l, fn, cla, new RectangleF(x + 16, y, w - 16, s.Height + 2)); }
                y += s.Height + 7;
            }
            string ver = Idioma.T("Ver todo en GitHub"); var rv = new RectangleF(x - 2, y + 4, g.MeasureString(ver, fn).Width + 4, 22); zonas["ver"] = rv; if (!medir) g.DrawString(ver, fn, az, rv.X, rv.Y); y = rv.Bottom + 18;
            if (medir) return y + 42 + 22;
            if (modo == 1) {
                g.DrawString(Idioma.T("Descargando e instalando. Radar PC se cierra y vuelve solo."), fn, bl, new RectangleF(x - 2, y - 2, w + 4, 22)); var r = new RectangleF(x, y + 26, w, 6); using (var q = Redondo(r, 3)) using (var b = new SolidBrush(cB)) g.FillPath(b, q);
                float k = (float)((DateTime.UtcNow - nace).TotalSeconds * 0.7 % 1), a1 = Math.Max(0, k * 1.35f - 0.35f), b1 = Math.Min(1, k * 1.35f); if (b1 - a1 > 0.03f) using (var q = Redondo(new RectangleF(r.X + r.Width * a1, r.Y, r.Width * (b1 - a1), 6), 3)) g.FillPath(az, q); return y;
            }
            var ya = new RectangleF(AN - 24 - 186, y, 186, 42); var lu = new RectangleF(ya.X - 12 - 120, y, 120, 42); if (modo == 3) ya = new RectangleF(AN - 24 - 120, y, 120, 42); else zonas["luego"] = lu; zonas["ya"] = ya;
            if (modo == 2) { using (var ro = new SolidBrush(Color.FromArgb(255, 120, 120))) using (var de = new StringFormat { Alignment = StringAlignment.Far }) g.DrawString(Idioma.T("No se pudo actualizar."), fn, ro, new RectangleF(AN - 24 - 220, rv.Y, 222, 22), de); }
            using (var q = Redondo(ya, 21)) using (var b = new LinearGradientBrush(ya, sobre == "ya" ? Color.FromArgb(70, 184, 242) : Color.FromArgb(47, 168, 232), sobre == "ya" ? Color.FromArgb(146, 132, 255) : Color.FromArgb(124, 108, 255), 0f)) g.FillPath(b, q);
            g.DrawString(Idioma.T(modo == 3 ? "Listo" : modo == 2 ? "Probar de nuevo" : "Actualizar ahora"), fb, bl, ya, ce); if (modo == 3) return y;
            using (var q = Redondo(lu, 21)) using (var b = new SolidBrush(sobre == "luego" ? Color.FromArgb(52, 54, 62) : Color.FromArgb(37, 38, 43))) using (var pe = new Pen(cB)) { g.FillPath(b, q); g.DrawPath(pe, q); } g.DrawString(Idioma.T("Más tarde"), fb, bl, lu, ce);
            return y;
        }
    }
    static GraphicsPath Redondo(RectangleF r, float rad) { var p = new GraphicsPath(); float d = rad * 2; p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
}
