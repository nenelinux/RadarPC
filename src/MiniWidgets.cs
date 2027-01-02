using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Mini-widgets independientes que aparecen al jugar cuando está activada la opción "separar_juego".
// Cada uno ES un DashPanel (el mismo del widget grande) mostrando SOLO su métrica, así quedan
// EXACTAMENTE iguales al widget grande (mismo efecto mica/acrílico, bordes, relieve, colores y opacidad).
// Al abrir un juego se separan desde el panel con una animación; al cerrarlo, vuelven y se ocultan.
public class MiniWidget : Form {
    public string Tipo;
    Config cfg;
    Point arr; bool arrastrando;
    public Point Destino, Origen;
    public double Fase = 0;
    public DashPanel P = new DashPanel();
    public Bitmap Backdrop; public string FirmaV = ""; public DateTime CuandoV;
    // Tamaño propio: cuántas veces el ancho y el alto originales (1 = original), cada uno por su lado
    public double An = 1, Al = 1; public Size Base;   // Base: tamaño original del panel, en píxeles
    public bool? AlFrente;   // true: arriba de todo; false: detrás de las ventanas abiertas
    public bool Encima; public int Redim; Point rIni; Size rTam;   // mouse encima / 1 = ancho, 2 = alto, 3 = los dos
    public MiniWidgets Mgr;   // para las guías de alineación al arrastrar

    protected override CreateParams CreateParams {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x08000000 | 0x80; return cp; }  // LAYERED | NOACTIVATE | TOOLWINDOW
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    public MiniWidget(Config c, string tipo) {
        cfg = c; Tipo = tipo;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; Size = new Size(290, 120);
        // Borde derecho = ancho; borde de abajo = alto; esquina = los dos; ruedita = proporcional; clic derecho = menú; el resto = mover
        MouseDown += (s, e) => {
            if (e.Button != MouseButtons.Left) return;
            Redim = Zona(e.Location);
            if (Redim != 0) { rIni = Cursor.Position; rTam = P.Size; } else { arrastrando = true; arr = e.Location; }
        };
        MouseEnter += (s, e) => { Encima = true; if (Mgr != null) Mgr.Redibujar(this); };
        MouseLeave += (s, e) => { Encima = false; if (Mgr != null) Mgr.Redibujar(this); };
        MouseWheel += (s, e) => { if (Mgr != null && Redim == 0 && !arrastrando) { double f = e.Delta > 0 ? 1.05 : 1 / 1.05; Mgr.Tamano(this, An * f, Al * f, true); } };
        MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left && Mgr != null) { arrastrando = false; Redim = 0; Mgr.Tamano(this, 1, 1, true); } };
        MouseMove += (s, e) => {
            if (Redim != 0) {
                var cur = Cursor.Position; if (Mgr == null || Base.Width < 1 || Base.Height < 1) return;
                double an = (Redim & 1) != 0 ? (double)(rTam.Width + cur.X - rIni.X) / Base.Width : An;
                double al = (Redim & 2) != 0 ? (double)(rTam.Height + cur.Y - rIni.Y) / Base.Height : Al;
                Mgr.Tamano(this, an, al, false);
                return;
            }
            if (!arrastrando) { int z = Zona(e.Location); Cursor = z == 3 ? Cursors.SizeNWSE : z == 1 ? Cursors.SizeWE : z == 2 ? Cursors.SizeNS : Cursors.Default; }
            if (!arrastrando) return;
            var raw = new Point(Cursor.Position.X - arr.X, Cursor.Position.Y - arr.Y);
            if (Mgr != null) Mgr.Arrastrar(this, raw); else Location = raw;
        };
        MouseUp += (s, e) => {
            if (e.Button == MouseButtons.Right) { if (Redim == 0 && !arrastrando) AbrirMenu(); return; }
            if (Redim != 0) { Redim = 0; if (Mgr != null) Mgr.Tamano(this, An, Al, true); return; }
            if (!arrastrando) return;
            arrastrando = false;
            if (Mgr != null) Mgr.FinArrastre();
            Destino = Location; cfg.Set("mini_" + Tipo + "_x", Location.X); cfg.Set("mini_" + Tipo + "_y", Location.Y);
        };
    }

    int Zona(Point p) {
        int dx = Width - P.Sombra - p.X, dy = Height - P.Sombra - p.Y;   // distancia a los bordes visibles
        if (dx <= 22 && dy <= 22) return 3;
        return dx <= 8 ? 1 : dy <= 8 ? 2 : 0;
    }

    // ---- Menú del clic derecho
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    ContextMenuStrip menu; Timer tMenu;
    void AbrirMenu() {
        if (menu == null) {
            menu = new ContextMenuStrip();
            menu.Items.Add(Idioma.T("Tama\u00f1o original"), null, (s, e) => { if (Mgr != null) Mgr.Tamano(this, 1, 1, true); });
            menu.Items.Add(new ToolStripSeparator()); BentoJuego.Opciones(menu, () => cfg);
            // El widget no le saca el foco al juego, así que Windows no avisa si se hace clic en otro lado: se revisa acá
            tMenu = new Timer { Interval = 40 };
            tMenu.Tick += (s, e) => {
                if (!menu.Visible) { tMenu.Stop(); return; }
                bool clic = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0 || GetAsyncKeyState(0x1B) < 0;
                if (clic && !menu.Bounds.Contains(Cursor.Position)) menu.Close();
            };
        }
        BentoJuego.Marcar(menu, cfg); menu.Items[0].Enabled = Math.Abs(An - 1) > 0.001 || Math.Abs(Al - 1) > 0.001;
        menu.Show(Cursor.Position); tMenu.Start();
    }
    protected override void Dispose(bool d) {
        if (d) { if (tMenu != null) tMenu.Dispose(); if (menu != null) menu.Dispose(); }
        base.Dispose(d);
    }
    public void SetConfig(Config c) { cfg = c; }
    public void SetBackdrop(Bitmap b) { FirmaV = ""; var v = Backdrop; Backdrop = b; if (v != null && v != b) try { v.Dispose(); } catch { } }
}

public class MiniWidgets {
    Config cfg; Func<Rectangle> panelRect; Action<DashPanel, string> preparar;
    List<MiniWidget> lista = new List<MiniWidget>();
    Timer tanim; bool mostrando; public bool Activo { get; private set; }
    DateTime desde, ultCap = DateTime.MinValue; const double DUR = 360;
    public static readonly string[] TIPOS = { "cpu", "gpu", "ram", "placa", "fps", "red", "totales", "clima", "disco" };
    public Action Terminado;   // cuando los widgets ya se unieron: la app vuelve a mostrar el panel grande

    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();

    // preparar(DashPanel, tipo): lo deja con el MISMO estilo que el widget grande y con solo las filas de ese tipo.
    public MiniWidgets(Config c, Func<Rectangle> panel, Action<DashPanel, string> prep) {
        cfg = c; panelRect = panel; preparar = prep;
        tanim = new Timer { Interval = 15 }; tanim.Tick += Tick;
    }

    public void SetConfig(Config c) { cfg = c; foreach (var w in lista) w.SetConfig(c); }
    public bool Habilitado { get { return cfg.B("separar_juego"); } }
    // Clásico sobre el fondo negro: el vidrio quedaría negro sobre negro, y lo que se captura detrás solo puede ensuciarlo. Van con fondo propio
    public static bool FondoPropio(Config c) { return c.B("fondo_negro_juego") && c.S("estilo_panel") != "paneles" && !c.S("estilo_panel").StartsWith("horizonte"); }
    public void Juego(bool enJuego) { if (enJuego && Habilitado) Abrir(); else Cerrar(); }

    // ---- Guías de alineación (regla invisible) al arrastrar ----
    GuiaLinea guiaV, guiaH;
    const int SNAP = 9;   // px de "imán"

    public void Arrastrar(MiniWidget w, Point raw) {
        int x = raw.X, y = raw.Y, ancho = w.Width, alto = w.Height;
        int mejorDX = SNAP + 1, gx = int.MinValue;   // guía vertical (alinea en X)
        int mejorDY = SNAP + 1, gy = int.MinValue;   // guía horizontal (alinea en Y)
        // anclas propias en función de la posición cruda
        int[] sx = { x, x + ancho / 2, x + ancho };
        int[] sy = { y, y + alto / 2, y + alto };
        foreach (var o in lista) {
            if (o == w || !o.Visible) continue;
            int[] ox = { o.Left, o.Left + o.Width / 2, o.Right };
            int[] oy = { o.Top, o.Top + o.Height / 2, o.Bottom };
            foreach (int a in sx) foreach (int b in ox) { int d = Math.Abs(a - b); if (d <= SNAP && d < mejorDX) { mejorDX = d; x += b - a; gx = b; } }
            foreach (int a in sy) foreach (int b in oy) { int d = Math.Abs(a - b); if (d <= SNAP && d < mejorDY) { mejorDY = d; y += b - a; gy = b; } }
        }
        w.Location = new Point(x, y);
        var scr = Screen.FromRectangle(w.Bounds).Bounds;
        if (gx != int.MinValue) { if (guiaV == null) guiaV = new GuiaLinea(); guiaV.Mostrar(new Rectangle(gx - 1, scr.Top, 2, scr.Height)); }
        else if (guiaV != null) guiaV.Ocultar();
        if (gy != int.MinValue) { if (guiaH == null) guiaH = new GuiaLinea(); guiaH.Mostrar(new Rectangle(scr.Left, gy - 1, scr.Width, 2)); }
        else if (guiaH != null) guiaH.Ocultar();
    }

    public void FinArrastre() {
        if (guiaV != null) guiaV.Ocultar();
        if (guiaH != null) guiaH.Ocultar();
    }

    void Crear() {
        foreach (var w in lista) { try { w.Dispose(); } catch { } }
        lista.Clear();
        var pr = panelRect(); var puestos = new List<Rectangle>(); var sinLugar = new List<MiniWidget>();
        foreach (var tipo in TIPOS) {
            var w = new MiniWidget(cfg, tipo); w.Mgr = this;
            string c0 = "mini_" + tipo; double viejo = cfg.Has(c0 + "_esc") ? cfg.D(c0 + "_esc") : 1;   // beta.108 guardaba un solo número
            w.An = LimAn(cfg.Has(c0 + "_an") ? cfg.D(c0 + "_an") : viejo); w.Al = LimAl(cfg.Has(c0 + "_al") ? cfg.D(c0 + "_al") : viejo);
            try { w.Size = Preparar(w); } catch (Exception e) { Log.Error("mini " + tipo + ": " + e.Message); }
            w.Origen = new Point(pr.Left + pr.Width / 2 - w.Width / 2, pr.Top + pr.Height / 2 - w.Height / 2);
            lista.Add(w);
            bool guardado = cfg.Has("mini_" + tipo + "_x") && cfg.Has("mini_" + tipo + "_y");
            if (guardado) {
                var r = new Rectangle(cfg.I("mini_" + tipo + "_x"), cfg.I("mini_" + tipo + "_y"), w.Width, w.Height);
                bool seVe = false; foreach (var sc in Screen.AllScreens) { var v = Rectangle.Intersect(sc.Bounds, r); if (v.Width >= 60 && v.Height >= 60) seVe = true; }
                // El de discos creció al sumar las temperaturas: la primera vez, si pisa a otro, se busca un lugar libre
                bool acomodar = tipo == "disco" && !cfg.B("mini_disco_v2") && (Pisa(r, puestos) || !Screen.FromRectangle(r).WorkingArea.Contains(r));
                if (seVe && !acomodar) { w.Destino = r.Location; puestos.Add(r); continue; }
            }
            sinLugar.Add(w);
        }
        var nuevos = new Dictionary<string, object> { { "mini_disco_v2", true } };
        foreach (var w in sinLugar) {
            w.Destino = Lugar(w.Size, pr, puestos); puestos.Add(new Rectangle(w.Destino, w.Size));
            // Se recuerda el lugar (salvo que falte el monitor donde lo había puesto el usuario)
            if (!cfg.Has("mini_" + w.Tipo + "_x") || w.Tipo == "disco") { nuevos["mini_" + w.Tipo + "_x"] = w.Destino.X; nuevos["mini_" + w.Tipo + "_y"] = w.Destino.Y; }
        }
        if (nuevos.Count > 1 || !cfg.B("mini_disco_v2")) cfg.SetVarios(nuevos);
    }
    static double LimAn(double v) { return Math.Max(0.4, Math.Min(4, v)); }
    static double LimAl(double v) { return Math.Max(0.5, Math.Min(8, v)); }
    // Las sombras (18 px por lado) se pueden superponer sin que se note
    static bool Pisa(Rectangle r, List<Rectangle> puestos) { foreach (var o in puestos) { var v = Rectangle.Intersect(r, o); if (v.Width > 36 && v.Height > 36) return true; } return false; }
    // Un lugar libre: al lado o debajo de los que ya están; si no hay, el primer hueco del monitor del panel
    static Point Lugar(Size t, Rectangle pr, List<Rectangle> puestos) {
        var libres = new List<Point>();
        if (puestos.Count == 0) libres.Add(pr.Location);
        foreach (var o in puestos) libres.Add(new Point(o.Left, o.Bottom));
        foreach (var o in puestos) libres.Add(new Point(o.Left, o.Top - t.Height));
        foreach (var o in puestos) libres.Add(new Point(o.Left - t.Width, o.Top));
        foreach (var o in puestos) libres.Add(new Point(o.Right, o.Top));
        foreach (var p in libres) {
            var r = new Rectangle(p, t);
            foreach (var sc in Screen.AllScreens) if (sc.WorkingArea.Contains(r) && !Pisa(r, puestos)) return p;
        }
        var a = Screen.FromRectangle(puestos.Count > 0 ? puestos[0] : pr).WorkingArea;
        for (int x = a.Right - t.Width; x >= a.Left; x -= 20)
            for (int y = a.Top; y + t.Height <= a.Bottom; y += 20)
                if (!Pisa(new Rectangle(x, y, t.Width, t.Height), puestos)) return new Point(x, y);
        return new Point(Math.Max(a.Left, Math.Min(a.Right - t.Width, pr.Left)), Math.Max(a.Top, Math.Min(a.Bottom - t.Height, pr.Top)));
    }

    // Carga estilo y filas con el tamaño propio del widget; devuelve el tamaño de la ventana (con la sombra)
    Size Preparar(MiniWidget w) {
        preparar(w.P, w.Tipo);            // estilo del widget grande + solo las filas de este tipo + GlassAlpha
        w.P.EscalaBorde = w.P.Escala;     // esquinas iguales en todos los widgets
        w.P.DoneAlto(0); w.Base = w.P.Size;
        if (w.An != 1 || w.Al != 1) {
            // Las letras crecen o se achican según lo que entre; el resto del espacio lo usan los gráficos
            double angosto = w.Tipo == "clima" ? 1 : w.Tipo == "fps" ? 0.62 : 0.8;   // qué parte del ancho original le alcanza a cada uno
            float ancho = (float)(w.Base.Width * w.An), alto = (float)(w.Base.Height * w.Al);
            w.P.Escala = (float)(w.P.Escala * Math.Min(w.Al, w.An / angosto));
            w.P.PanelWidth = (int)Math.Round(ancho / w.P.Escala);
            w.P.DoneAlto(alto);
        }
        return new Size(w.P.Width + w.P.Sombra * 2, w.P.Height + w.P.Sombra * 2);
    }
    public void Redibujar(MiniWidget w) { if (Activo && !tanim.Enabled) Dibujar(w); }
    // Cambia el tamaño de un widget. fin = soltó el mouse: se guarda y se vuelve a tomar el fondo
    public void Tamano(MiniWidget w, double an, double al, bool fin) {
        if (!Activo || tanim.Enabled) return;
        w.An = LimAn(an); w.Al = LimAl(al); Dibujar(w);
        if (!fin) return;
        cfg.SetVarios(new Dictionary<string, object> { { "mini_" + w.Tipo + "_an", Math.Round(w.An, 3) }, { "mini_" + w.Tipo + "_al", Math.Round(w.Al, 3) } });
        ultCap = DateTime.MinValue; CapturarFondos(); Dibujar(w);
    }

    // Dibuja un mini: lo deja igual al widget grande (estilo + fondo acrílico) con solo su métrica.
    void Dibujar(MiniWidget w) {
        try {
            w.P.Backdrop = w.Backdrop;        // el fondo acrílico/mica capturado detrás de este widget
            Preparar(w);
            using (var bmp = w.P.RenderBitmap(w.P.GlassAlpha)) {
                if (w.Encima || w.Redim != 0) Agarre(bmp, w.P);
                if (w.Size != bmp.Size) w.Size = bmp.Size;
                Glass.Alfa = (byte)Math.Max(0, Math.Min(255, (int)(w.Fase * 255)));
                if (w.IsHandleCreated) Glass.Apply(w.Handle, bmp);
                Glass.Alfa = 255;
            }
        } catch { }
    }

    // Rayitas en la esquina de abajo a la derecha: de ahí se cambia el tamaño (solo con el mouse encima)
    static void Agarre(Bitmap bmp, DashPanel p) {
        using (var g = Graphics.FromImage(bmp)) using (var pen = new Pen(Color.FromArgb(170, p.CLabel), 1.6f)) {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float x = bmp.Width - p.Sombra - 6, y = bmp.Height - p.Sombra - 6;
            g.DrawLine(pen, x - 11, y, x, y - 11); g.DrawLine(pen, x - 5, y, x, y - 5);
        }
    }

    void Abrir() {
        if (Activo) return; Activo = true; mostrando = true; desde = DateTime.UtcNow;
        try { Crear(); } catch (Exception e) { Log.Error("minis crear: " + e.Message); }
        foreach (var w in lista) { w.Fase = 0.001; w.Location = w.Origen; try { w.Show(); w.TopMost = true; w.BringToFront(); Dibujar(w); } catch (Exception e) { Log.Error("minis show: " + e.Message); } }
        tanim.Start();
    }

    void Cerrar() {
        if (!Activo) return;
        if (!mostrando && !tanim.Enabled) { Terminar(); return; }
        mostrando = false; desde = DateTime.UtcNow; tanim.Start();
    }

    void Terminar() {
        tanim.Stop();
        foreach (var w in lista) { try { w.Hide(); w.P.Dispose(); w.Dispose(); } catch { } }
        lista.Clear(); Activo = false;
        try { if (guiaV != null) { guiaV.Dispose(); guiaV = null; } if (guiaH != null) { guiaH.Dispose(); guiaH = null; } } catch { }
        if (Terminado != null) Terminado();
    }

    void Tick(object s, EventArgs e) {
        double t = Math.Min(1, (DateTime.UtcNow - desde).TotalMilliseconds / DUR);
        double k = mostrando ? 1 - Math.Pow(1 - t, 3) : Math.Pow(1 - t, 3);
        foreach (var w in lista) {
            w.Fase = k;
            w.Location = new Point((int)Math.Round(w.Origen.X + (w.Destino.X - w.Origen.X) * k), (int)Math.Round(w.Origen.Y + (w.Destino.Y - w.Origen.Y) * k));
            Dibujar(w);
        }
        if (t >= 1) {
            if (mostrando) { tanim.Stop(); foreach (var w in lista) { w.Fase = 1; w.Location = w.Destino; } ultCap = DateTime.MinValue; CapturarFondos(); foreach (var w in lista) Dibujar(w); }
            else Terminar();
        }
    }

    // Fondo acrílico/mica de cada widget: ocultar todos de la captura, un DwmFlush, capturar la región de cada uno, restaurar.
    void CapturarFondos() {
        string ef = cfg.Has("efecto_panel") ? cfg.S("efecto_panel") : "acrilico";
        if (cfg.S("estilo_panel") == "transparente" && !FondoPropio(cfg)) {   // tema transparente: el fondo de pantalla, o lo que haya detrás si el widget está delante de las ventanas
            foreach (var w in lista) try {
                bool del = w.AlFrente == true; string fv = w.Bounds + "|" + del + (del ? "" : FondoVidrio.Version); if (w.Backdrop != null && fv == w.FirmaV && (!del || (DateTime.UtcNow - w.CuandoV).TotalSeconds < 5)) continue; Bitmap nv = null;
                if (!del) nv = FondoVidrio.Recorte(w.Bounds); else if (w.IsHandleCreated && SetWindowDisplayAffinity(w.Handle, 0x11)) { DwmFlush(); DwmFlush(); try { nv = FondoVidrio.RecortePantalla(w.Bounds); } finally { SetWindowDisplayAffinity(w.Handle, 0); } }
                if (nv != null) { w.SetBackdrop(nv); w.FirmaV = fv; w.CuandoV = DateTime.UtcNow; }
            } catch { } return;
        }
        if (FondoPropio(cfg) || (ef != "acrilico" && ef != "mica")) { foreach (var w in lista) w.SetBackdrop(null); return; }
        if ((DateTime.UtcNow - ultCap).TotalSeconds < 1.5) return;
        int niv = cfg.Has("nivel_desenfoque") ? Math.Max(2, Math.Min(40, cfg.I("nivel_desenfoque"))) : 14;
        try {
            foreach (var w in lista) { try { if (w.IsHandleCreated) SetWindowDisplayAffinity(w.Handle, 0x11); } catch { } }
            try { DwmFlush(); DwmFlush(); } catch { }
            foreach (var w in lista) { try { w.SetBackdrop(Glass.CaptureBlur(w.Bounds, niv)); } catch { } }
        } finally { foreach (var w in lista) { try { if (w.IsHandleCreated) SetWindowDisplayAffinity(w.Handle, 0); } catch { } } }
        ultCap = DateTime.UtcNow;
    }

    // Arriba de todo solo lo que está en el monitor del juego, y mientras ahí se vea el juego. En los otros monitores los widgets
    // quedan detrás de las ventanas, para poder usar el navegador o ver un video mientras se juega.
    // Se cambia solo cuando hace falta: reordenar en cada chequeo haría parpadear. El fondo negro se vuelve a mandar abajo justo después.
    public void Ordenar(Rectangle monitorJuego, bool juegoALaVista) {
        if (!Activo || tanim.Enabled || monitorJuego.IsEmpty) return;
        foreach (var w in lista) {
            if (!w.IsHandleCreated) continue; var b = w.Bounds; bool frente = juegoALaVista && monitorJuego.Contains(b.X + b.Width / 2, b.Y + b.Height / 2);
            if (w.AlFrente == frente) continue; w.AlFrente = frente;
            if (frente) Win.SetTop(w.Handle, true); else { Win.SetTop(w.Handle, false); Win.SetBottom(w.Handle); }
        }
    }

    public void Refrescar() {
        if (!Activo || tanim.Enabled) return;
        try { CapturarFondos(); } catch { }
        foreach (var w in lista) Dibujar(w);
    }
}

// Línea-guía de alineación (regla invisible): ventana fina, topmost y click-through.
public class GuiaLinea : Form {
    protected override CreateParams CreateParams {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x20 | 0x08000000 | 0x80; return cp; }  // LAYERED | TRANSPARENT | NOACTIVATE | TOOLWINDOW
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    public GuiaLinea() {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; Size = new Size(2, 2);
    }
    public void Mostrar(Rectangle r) {
        Bounds = r;
        if (!Visible) { Show(); } TopMost = true;
        try {
            using (var b = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb)) {
                using (var g = Graphics.FromImage(b)) g.Clear(Color.FromArgb(235, 255, 77, 157));  // rosa estilo editor de diseño
                byte prev = Glass.Alfa; Glass.Alfa = 255;
                if (IsHandleCreated) Glass.Apply(Handle, b);
                Glass.Alfa = prev;
            }
        } catch { }
    }
    public void Ocultar() { try { if (Visible) Hide(); } catch { } }
}
