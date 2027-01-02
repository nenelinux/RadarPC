// Radar PC — ventana de Configuración (Mica en Windows 11, tema claro u oscuro)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public static class Dwm {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    // Número de build real (Environment.OSVersion miente si el exe no declara compatibilidad con Windows 10/11)
    public static int Build {
        get {
            try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return int.Parse(k.GetValue("CurrentBuildNumber").ToString()); }
            catch { return Environment.OSVersion.Version.Build; }
        }
    }
    public static bool EsWin11 { get { return Build >= 22000; } }
    public static void Redondear(IntPtr h) { int v = 2; try { DwmSetWindowAttribute(h, 33, ref v, 4); } catch { } }
    [StructLayout(LayoutKind.Sequential)] struct MARGINS { public int L, R, T, B; }
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
    // efecto: "mica", "acrilico" o "ninguno". enVentana: el efecto cubre toda la ventana (no solo la barra de título)
    public static void Estilo(IntPtr h, bool oscuro, string efecto = "mica", bool enVentana = false) {
        int v = oscuro ? 1 : 0; try { DwmSetWindowAttribute(h, 20, ref v, 4); } catch { }   // barra de título oscura/clara
        int r = 2; try { DwmSetWindowAttribute(h, 33, ref r, 4); } catch { }                  // esquinas redondeadas
        int tipo = efecto == "acrilico" ? 3 : efecto == "ninguno" ? 1 : 2;                     // 1 nada, 2 Mica, 3 Acrílico
        if (Build >= 22621) { try { DwmSetWindowAttribute(h, 38, ref tipo, 4); } catch { } }
        else if (Build >= 22000) { int on = tipo == 1 ? 0 : 1; try { DwmSetWindowAttribute(h, 1029, ref on, 4); } catch { } }   // Windows 11 21H2: solo Mica
        if (enVentana) { var m = new MARGINS { L = -1, R = -1, T = -1, B = -1 }; try { DwmExtendFrameIntoClientArea(h, ref m); } catch { } }
    }
}

// Paneles que, sobre Mica/Acrílico, dejan ver el efecto (el negro se borra a transparente)
public class VPanel : Panel {
    public VPanel() { DoubleBuffered = true; }
    protected override void OnPaintBackground(PaintEventArgs e) { if (BackColor.ToArgb() == Color.Black.ToArgb()) e.Graphics.Clear(Color.Transparent); else base.OnPaintBackground(e); }
}
public class VFlow : FlowLayoutPanel {
    protected override void OnPaintBackground(PaintEventArgs e) { if (BackColor.ToArgb() == Color.Black.ToArgb()) e.Graphics.Clear(Color.Transparent); else base.OnPaintBackground(e); }
}

// Tarjeta con esquinas redondeadas y degradé (y aro de color opcional para la foto)
public class Tarjeta : Panel {
    public Color Color1, Color2, Fondo, ColorAro; public Rectangle Aro = Rectangle.Empty;
    public Tarjeta() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
    protected override void OnPaintBackground(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Fondo.ToArgb() == Color.Black.ToArgb() ? Color.Transparent : Fondo);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var gp = Redondo(r, 16))
        using (var b = new LinearGradientBrush(r, Color1, Color2, 35f)) {
            using (var bs = new SolidBrush(Color2)) g.FillPath(bs, gp);
            g.FillPath(b, gp);
            using (var pe = new Pen(Color.FromArgb(50, 255, 255, 255), 1f)) g.DrawPath(pe, gp);
        }
        if (!Aro.IsEmpty) using (var pa = new Pen(ColorAro, 3f)) g.DrawEllipse(pa, Aro);
    }
    public static GraphicsPath Redondo(RectangleF r, float rad) {
        var gp = new GraphicsPath(); float d = rad * 2;
        gp.AddArc(r.X, r.Y, d, d, 180, 90); gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90); gp.CloseFigure(); return gp;
    }
}

// Botón redondeado con degradé, brillo al pasar el mouse
public class BotonBonito : Control {
    public Color Color1 = Color.DeepSkyBlue, Color2 = Color.MediumSlateBlue, Contorno = Color.Empty; public bool SinBrillo;
    bool encima, apretado;
    public BotonBonito() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent; Cursor = Cursors.Hand; Font = new Font("Segoe UI Semibold", 11.5f); ForeColor = Color.White;
    }
    protected override void OnMouseEnter(EventArgs e) { encima = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { encima = false; apretado = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { apretado = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { apretado = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        var r = new RectangleF(1, apretado ? 3 : 1, Width - 3, Height - 5);
        var pb = Parent != null ? Parent.BackColor : Color.Black;
        if (pb.ToArgb() == Color.Black.ToArgb()) g.Clear(Color.Transparent);
        // sombra
        if (!SinBrillo)
        using (var gs = Tarjeta.Redondo(new RectangleF(r.X + 1, r.Y + 3, r.Width, r.Height), r.Height / 2))
        using (var bs = new SolidBrush(Color.FromArgb(apretado ? 20 : 60, 0, 0, 0))) g.FillPath(bs, gs);
        using (var gp = Tarjeta.Redondo(r, r.Height / 2)) {
            Color a = encima ? ControlPaint.Light(Color1, 0.25f) : Color1, b = encima ? ControlPaint.Light(Color2, 0.25f) : Color2;
            using (var lg = new LinearGradientBrush(r, a, b, 0f)) g.FillPath(lg, gp);
            if (!Contorno.IsEmpty) using (var pc = new Pen(encima ? ControlPaint.Light(Contorno, 0.4f) : Contorno, 1f)) g.DrawPath(pc, gp);
            // brillo de vidrio en la mitad de arriba
            var arriba = new RectangleF(r.X, r.Y, SinBrillo ? 0 : r.Width, r.Height / 2);
            using (var lb = new LinearGradientBrush(new PointF(0, r.Y), new PointF(0, r.Y + r.Height / 2 + 1), Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))) {
                var old = g.Clip; g.SetClip(gp); g.FillRectangle(lb, arriba); g.Clip = old;
            }
        }
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using (var bt = new SolidBrush(ForeColor)) g.DrawString(Text, Font, bt, r, sf);
    }
}

// Botón del menú lateral: ícono + texto, pastilla redondeada y barrita de color cuando está elegido
public class NavBoton : Control {
    public string Icono = ""; public bool Seleccionado; bool encima;
    public Color ColorFondo, ColorSel, ColorAcento;
    static Font fIcono = new Font("Segoe MDL2 Assets", 12f), fTexto = new Font("Segoe UI", 10.5f), fTextoSel = new Font("Segoe UI Semibold", 10.5f);
    public NavBoton() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Hand; }
    protected override void OnMouseEnter(EventArgs e) { encima = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { encima = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        g.Clear(ColorFondo.ToArgb() == Color.Black.ToArgb() ? Color.Transparent : ColorFondo);
        var r = new RectangleF(0.5f, 2.5f, Width - 1.5f, Height - 5.5f);
        if (Seleccionado || encima)
            using (var gp = Tarjeta.Redondo(r, 8)) using (var b = new SolidBrush(Seleccionado ? ColorSel : Color.FromArgb(120, ColorSel))) g.FillPath(b, gp);
        if (Seleccionado) using (var gp = Tarjeta.Redondo(new RectangleF(2, Height / 2f - 8, 3.5f, 16), 1.7f)) using (var b = new SolidBrush(ColorAcento)) g.FillPath(b, gp);
        Color ct = Seleccionado ? ColorAcento : ForeColor;
        using (var b = new SolidBrush(ct)) {
            var sf = new StringFormat { LineAlignment = StringAlignment.Center };
            g.DrawString(Icono, fIcono, b, new RectangleF(16, 0, 28, Height), sf);
            g.DrawString(Text, Seleccionado ? fTextoSel : fTexto, b, new RectangleF(46, 0, Width - 50, Height), sf);
        }
    }
}

public class Configuracion : Form {
    // Toda la ventana se dibuja de una vez en memoria y recién después se muestra: sin parpadeos al cambiar de página o desplazarse
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x02000000; return cp; } }   // WS_EX_COMPOSITED
    protected override void OnPaintBackground(PaintEventArgs e) { if (enVentana) e.Graphics.Clear(Color.Transparent); else base.OnPaintBackground(e); }
    bool listo = false;
    System.Windows.Forms.Timer tGuardar;
    // Los cambios se aplican solos al momento (sin tener que tocar Aplicar)
    void Cambio() { if (!listo) return; tGuardar.Stop(); tGuardar.Start(); }
    Config cfg; Action alGuardar;
    bool claro, enVentana; string efecto;
    Color cNavSolido = Color.FromArgb(28, 29, 33);
    Color cFondo, cPanel, cBorde, cAcento, cGris, cTxt, cNav;
    Panel nav, cuerpo, pie;
    Dictionary<string, VFlow> paginas = new Dictionary<string, VFlow>();
    List<NavBoton> botonesNav = new List<NavBoton>();
    static readonly Dictionary<string, string> Iconos = new Dictionary<string, string> {
        { "General", "\uE713" }, { "Widget de escritorio", "\uE7F4" }, { "Notch", "\uE8A1" }, { "Música", "\uE8D6" },
        { "Clima", "\uE753" }, { "Alarmas", "\uEA8F" }, { "Acerca de", "\uE946" } };
    List<Func<Dictionary<string, object>>> campos = new List<Func<Dictionary<string, object>>>();
    Font fA = new Font("Segoe UI", 8.5f);
    public static Configuracion Abierta;

    public Configuracion(Config c, Action alGuardar) {
        cfg = c; this.alGuardar = alGuardar;
        claro = cfg.S("tema") == "claro";
        if (claro) { cFondo = H("#F3F4F6"); cPanel = H("#FFFFFF"); cBorde = H("#D3D7DE"); cAcento = H("#0284C7"); cGris = H("#4B5563"); cTxt = H("#111418"); cNav = H("#E9ECF0"); }
        else { cFondo = H("#1C1D21"); cPanel = H("#25262B"); cBorde = H("#34363D"); cAcento = H("#4FC3F7"); cGris = H("#A3AEBB"); cTxt = Color.White; cNav = H("#18191C"); }
        efecto = "ninguno";   // la ventana de Configuración siempre sólida: clara u oscura según el tema, nunca acrílica ni transparente
        // El efecto se ve en toda la ventana con el tema oscuro en Windows 11 (el negro deja ver el fondo)
        enVentana = Dwm.EsWin11 && !claro && efecto != "ninguno";
        if (enVentana) { cFondo = Color.Black; cNav = Color.Black; }
        Text = "Radar PC — Configuración"; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.Sizable; MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi; Font = new Font("Segoe UI", 9.5f);
        ClientSize = new Size(760, 600); MinimumSize = new Size(700, 480);
        BackColor = cFondo; ForeColor = cTxt;
        HandleCreated += (s, e) => Dwm.Estilo(Handle, !claro, efecto, enVentana);

        pie = new VPanel { Dock = DockStyle.Bottom, Height = 58, BackColor = cFondo };
        nav = new VPanel { Dock = DockStyle.Left, Width = 190, BackColor = cNav };
        cuerpo = new VPanel { Dock = DockStyle.Fill, BackColor = cFondo, Padding = new Padding(28, 22, 18, 10) };
        Controls.Add(cuerpo); Controls.Add(nav); Controls.Add(pie);

        Construir();

        var logo = new PictureBox { Image = Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(32, 32), Location = new Point(18, 20) };
        nav.Controls.Add(logo);
        nav.Controls.Add(new Label { Text = "Radar PC", Font = new Font("Segoe UI Semibold", 12f), ForeColor = cAcento, AutoSize = true, Location = new Point(56, 24) });
        CrearBuscador(nav);
        int y = 118;
        foreach (var nombre in paginas.Keys) {
            string ic; Iconos.TryGetValue(nombre, out ic);
            var b = new NavBoton { Text = nombre, Icono = ic ?? "", Width = 174, Height = 40, Location = new Point(8, y), Tag = nombre,
                                   ColorFondo = cNav, ColorSel = cBorde, ColorAcento = cAcento, ForeColor = cTxt };
            b.Click += (s, e) => Mostrar((string)((NavBoton)s).Tag);
            nav.Controls.Add(b); botonesNav.Add(b); y += 44;
        }
        var aceptar = Boton("Aceptar", true); aceptar.Click += (s, e) => { tGuardar.Stop(); Guardar(); Close(); };
        var aplicar = Boton("Aplicar", false); aplicar.Click += (s, e) => { tGuardar.Stop(); if (Guardar()) Reabrir(); };
        var cancelar = Boton("Cancelar", false); cancelar.Click += (s, e) => { tGuardar.Stop(); Deshacer(); Close(); };
        var flp = new VFlow { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, Width = 420, Padding = new Padding(0, 10, 16, 0), BackColor = cFondo };
        flp.Controls.Add(aceptar); flp.Controls.Add(aplicar); flp.Controls.Add(cancelar);
        pie.Controls.Add(flp);
        var fab = new LinkLabel { Text = "Restablecer valores de fábrica", AutoSize = true, LinkColor = cGris, ActiveLinkColor = cAcento, Location = new Point(18, 20) };
        fab.LinkClicked += (s, e) => {
            if (MessageBox.Show(this, "¿Volver toda la configuración a los valores de fábrica?\n\nSe guarda una copia de la actual como config.anterior.json.", "Radar PC",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            tGuardar.Stop(); Config.Restablecer(); Inicio.Aplicar(Config.Cargar().B("iniciar_con_windows"));
            original = null;
            if (alGuardar != null) alGuardar();
            Reabrir();
        };
        pie.Controls.Add(fab);
        pie.Controls.Add(new Label { Text = "v" + Programa.Version, ForeColor = cGris, AutoSize = true, Location = new Point(230, 22) });
        Mostrar("General");
        Idioma.Traducir(this); Text = Idioma.T(Text);
        if (enVentana) Transparentar(this);
        tGuardar = new System.Windows.Forms.Timer { Interval = 400 };
        tGuardar.Tick += (s, e) => { tGuardar.Stop(); if (Guardar()) Reabrir(); };
        listo = true;
        try { if (original == null && System.IO.File.Exists(Config.Ruta)) original = System.IO.File.ReadAllText(Config.Ruta); } catch { }
        FormClosed += (s, e) => { if (Abierta == this) Abierta = null; Memoria.Liberar(); };
        Abierta = this;
    }

    // Cancelar: volver a la configuración que había al abrir la ventana (los cambios se ven al instante)
    string original;
    static readonly string[] DatosVivos = { "notas", "notas_borradas", "notas_claves", "recordatorios", "recordatorios_mod", "sync_base", "sync_subido", "sync_token", "sync_correo" };
    void Deshacer() {
        try {
            if (original != null) {
                // Cancelar deshace los ajustes, no las notas ni los recordatorios que cambiaron mientras tanto
                var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 100000000 }; var o = js.DeserializeObject(original) as Dictionary<string, object>; var a = js.DeserializeObject(System.IO.File.ReadAllText(Config.Ruta)) as Dictionary<string, object>;
                if (o != null && a != null) foreach (var k in DatosVivos) { if (a.ContainsKey(k)) o[k] = a[k]; else o.Remove(k); }
                System.IO.File.WriteAllText(Config.Ruta, o == null ? original : js.Serialize(o), new System.Text.UTF8Encoding(false));
            }
        } catch (Exception ex) { Log.Error("deshacer: " + ex.Message); }
        if (alGuardar != null) alGuardar();
    }
    void Reabrir() {
        string pag = paginas.First(x => x.Value.Visible).Key;
        var pos = Location;
        listo = false; Close(); Abierta = null;
        var n = new Configuracion(Config.Cargar(), alGuardar); n.original = original; n.StartPosition = FormStartPosition.Manual; n.Location = pos; n.Show(); n.Mostrar(pag);
    }
    void Transparentar(Control c) {
        foreach (Control h in c.Controls) {
            if ((h is Label || h is PictureBox) && h.BackColor.ToArgb() == Color.Black.ToArgb()) h.BackColor = Color.Transparent;
            if (h is Button && h.BackColor.ToArgb() == Color.Black.ToArgb()) h.BackColor = Color.Transparent;
            if (h is Label && h.BackColor == Color.Transparent && !(h is LinkLabel)) { }
            Transparentar(h);
        }
    }
    static Color H(string h) { return ColorTranslator.FromHtml(h); }
    BotonBonito Boton(string t, bool principal) {
        var b = new BotonBonito { Text = t, Size = new Size(118, 38), Margin = new Padding(8, 0, 0, 0), Font = new Font("Segoe UI Semibold", 10f) };
        if (principal) { b.Color1 = H("#2FA8E8"); b.Color2 = H("#7C6CFF"); }
        else { b.Color1 = b.Color2 = cPanel; b.Contorno = cBorde; b.ForeColor = cTxt; b.SinBrillo = true; }
        return b;
    }
    // ---------------------------------------------------------------- buscador
    List<Control> buscables = new List<Control>();
    VFlow resultados; TextBox busca; string paginaAntes = "General"; System.Windows.Forms.Timer tBusca;
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
    static string Normal(string t) {
        var f = (t ?? "").ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder();
        foreach (char ch in f) if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString();
    }
    void CrearBuscador(Control nav) {
        var caja = new Tarjeta { Color1 = claro ? Color.White : Color.FromArgb(44, 46, 52), Color2 = claro ? Color.White : Color.FromArgb(44, 46, 52), Fondo = nav.BackColor,
                                 Size = new Size(174, 34), Location = new Point(8, 68) };
        var lupa = new Label { Text = "⌕", Font = new Font("Segoe UI Symbol", 12f), ForeColor = cGris, AutoSize = false, Size = new Size(26, 30), Location = new Point(6, 2), TextAlign = ContentAlignment.MiddleCenter, BackColor = caja.Color1 };
        busca = new TextBox { BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 10f), BackColor = caja.Color1, ForeColor = cTxt, Location = new Point(34, 8), Width = 132 };
        busca.HandleCreated += (s, e) => SendMessage(busca.Handle, 0x1501, (IntPtr)1, Idioma.T("Buscar una opción…"));   // texto gris de ayuda
        caja.Controls.Add(lupa); caja.Controls.Add(busca); nav.Controls.Add(caja);
        caja.Click += (s, e) => busca.Focus(); lupa.Click += (s, e) => busca.Focus();
        tBusca = new System.Windows.Forms.Timer { Interval = 180 }; tBusca.Tick += (s, e) => { tBusca.Stop(); Buscar(busca.Text); };
        busca.TextChanged += (s, e) => { tBusca.Stop(); tBusca.Start(); };
        busca.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { busca.Text = ""; e.SuppressKeyPress = true; } };
    }
    string PaginaDe(Control c) { for (var x = c; x != null; x = x.Parent) foreach (var kv in paginas) if (kv.Value == x) return kv.Key; return null; }
    string SeccionDe(Control fila, VFlow pag) {
        Control tarjeta = fila; while (tarjeta != null && tarjeta.Parent != pag) tarjeta = tarjeta.Parent;
        if (tarjeta == null) return "";
        for (int i = pag.Controls.GetChildIndex(tarjeta) - 1; i >= 1; i--) { var l = pag.Controls[i] as Label; if (l != null && l.Font.Size == 11f) return l.Text; }
        return "";
    }
    void Buscar(string q) {
        string n = Normal(q.Trim());
        if (n.Length == 0) { if (resultados != null && resultados.Visible) Mostrar(paginaAntes); return; }
        if (resultados == null) {
            resultados = new VFlow { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Visible = false, BackColor = cFondo, Padding = new Padding(0, 0, 0, 16) };
            cuerpo.Controls.Add(resultados);
        }
        foreach (var kv in paginas) if (kv.Value.Visible) paginaAntes = kv.Key;
        resultados.SuspendLayout();
        foreach (Control c in resultados.Controls.Cast<Control>().ToList()) c.Dispose();
        resultados.Controls.Clear();
        resultados.Controls.Add(new Label { Text = Idioma.T("Resultados"), Font = new Font("Segoe UI Semibold", 20f), ForeColor = cTxt, AutoSize = true, Margin = new Padding(0, 0, 0, 8) });
        int cant = 0;
        foreach (var fila in buscables) {
            if (fila.IsDisposed || fila.Controls.Count == 0) continue;
            string texto = fila.Controls[0].Text;
            // También busca en el texto de ayuda que está debajo de la fila
            string ayuda = ""; var cont = fila.Parent;
            if (cont != null) { int i = cont.Controls.GetChildIndex(fila); if (i + 1 < cont.Controls.Count && cont.Controls[i + 1] is Label) ayuda = cont.Controls[i + 1].Text; }
            if (!Normal(texto).Contains(n) && !Normal(ayuda).Contains(n)) continue;
            string pag = PaginaDe(fila); if (pag == null) continue;
            string sec = SeccionDe(fila, paginas[pag]);
            var item = new Tarjeta { Color1 = cPanel, Color2 = cPanel, Fondo = cFondo, Size = new Size(AnchoTarjeta, 58), Margin = new Padding(0, 0, 0, 6), Cursor = Cursors.Hand };
            var t1 = new Label { Text = texto.Trim('—', ' '), Font = new Font("Segoe UI Semibold", 10.5f), ForeColor = cTxt, AutoSize = true, Location = new Point(16, 9), BackColor = cPanel, Cursor = Cursors.Hand };
            var nav = botonesNav.FirstOrDefault(b => (string)b.Tag == pag);
            var t2 = new Label { Text = (nav != null ? nav.Text : pag) + (sec != "" ? "  ›  " + sec : ""), ForeColor = cGris, AutoSize = true, Location = new Point(16, 32), BackColor = cPanel, Cursor = Cursors.Hand };
            var ir = new Label { Text = "›", Font = new Font("Segoe UI", 16f), ForeColor = cAcento, AutoSize = true, Location = new Point(AnchoTarjeta - 34, 12), BackColor = cPanel, Cursor = Cursors.Hand };
            item.Controls.Add(t1); item.Controls.Add(t2); item.Controls.Add(ir);
            var destino = fila; string pp = pag;
            EventHandler click = (s, e) => IrA(pp, destino);
            item.Click += click; t1.Click += click; t2.Click += click; ir.Click += click;
            resultados.Controls.Add(item);
            if (++cant >= 40) break;
        }
        if (cant == 0) resultados.Controls.Add(new Label { Text = Idioma.T("No encontré ninguna opción con esa palabra."), ForeColor = cGris, AutoSize = true, Margin = new Padding(2, 6, 0, 0) });
        resultados.ResumeLayout(true);
        cuerpo.SuspendLayout();
        resultados.Visible = true; foreach (var kv in paginas) kv.Value.Visible = false;
        cuerpo.ResumeLayout(true);
        foreach (var b in botonesNav) { b.Seleccionado = false; b.Invalidate(); }
    }
    // Ir a la opción y marcarla con un destello suave
    void IrA(string pag, Control fila) {
        Mostrar(pag);
        paginas[pag].ScrollControlIntoView(fila);
        Color orig = fila.BackColor, marca = Color.FromArgb(claro ? 60 : 70, cAcento);
        Color mezcla = Color.FromArgb(255, (orig.R * (255 - marca.A) + marca.R * marca.A) / 255, (orig.G * (255 - marca.A) + marca.G * marca.A) / 255, (orig.B * (255 - marca.A) + marca.B * marca.A) / 255);
        int paso = 0; var t = new System.Windows.Forms.Timer { Interval = 260 };
        Action<Color> pintar = col => { fila.BackColor = col; foreach (Control c in fila.Controls) if (c is Label || c is VPanel || c is Interruptor) c.BackColor = col; };
        t.Tick += (s, e) => { paso++; pintar(paso % 2 == 1 ? orig : mezcla); if (paso >= 5) { t.Stop(); t.Dispose(); pintar(orig); } };
        pintar(mezcla); t.Start();
    }

    public void Mostrar(string n) {
        if (resultados != null) resultados.Visible = false;
        cuerpo.SuspendLayout();
        paginas[n].Visible = true;   // primero la nueva y después se oculta la anterior: nunca queda vacío
        foreach (var kv in paginas) if (kv.Key != n) kv.Value.Visible = false;
        cuerpo.ResumeLayout(true);
        foreach (var b in botonesNav) { b.Seleccionado = (string)b.Tag == n; b.Invalidate(); }
    }

    // ---------------------------------------------------------------- piezas
    static readonly string[][] EstilosSep = { new[] { "Línea", "linea" }, new[] { "Línea punteada", "punteada" }, new[] { "Degradé", "degradado" },
        new[] { "Línea de color", "acento" }, new[] { "Doble línea", "doble" }, new[] { "Tres puntos", "puntos" }, new[] { "Solo espacio", "espacio" } };
    void AgregarMetrica(Control caja, string[] m, bool on, List<Tuple<Control, Func<string>, Func<bool>>> filas, Action<Control, Control> flechas) {
        var ch = new Interruptor { Acento = cAcento, Checked = on }; if (claro) ch.Apagado = cBorde;
        var fila = FilaEn(caja, m[1], ch); ch.CheckedChanged += (s, e) => Cambio();
        flechas(fila, ch);
        string k = m[0];
        filas.Add(Tuple.Create(fila, (Func<string>)(() => k), (Func<bool>)(() => ch.Checked)));
    }

    VFlow Pagina(string n) {
        var p = new VFlow { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Visible = false, BackColor = cFondo, Padding = new Padding(0, 0, 0, 16) };
        p.Controls.Add(new Label { Text = n, Font = new Font("Segoe UI Semibold", 20f), ForeColor = cTxt, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
        cuerpo.Controls.Add(p); paginas[n] = p; return p;
    }
    // Cada sección es una tarjeta redondeada; las filas van adentro, separadas por una línea fina
    Dictionary<VFlow, FlowLayoutPanel> tarjetaActual = new Dictionary<VFlow, FlowLayoutPanel>();
    const int AnchoTarjeta = 500;
    void PaginaSincro(VFlow p) {
        var b = Boton("", false); b.Size = new Size(190, 34); b.Margin = new Padding(0); Fila(p, "Google Drive", b); var dst = Destino(p); var est = new Label { ForeColor = cGris, Font = fA, AutoSize = true, MaximumSize = new Size(AnchoTarjeta - 40, 0), Margin = new Padding(0, 0, 0, 8), BackColor = dst.BackColor }; dst.Controls.Add(est);
        Action ver = () => {
            bool con = Sincro.Conectado, hay = Sincro.Disponible; string t = Idioma.T(Sincro.Conectando ? "Cancelar" : con ? "Desconectar" : "Conectar con Google"); if (b.Text != t) { b.Text = t; b.Invalidate(); } b.Enabled = hay || con;
            string s = !hay ? Idioma.T("Esta versión de Radar PC no trae la conexión con Google Drive.") : Sincro.Estado != "" ? Sincro.Estado : con ? (Sincro.Cfg().S("sync_correo") != "" ? Sincro.Cfg().S("sync_correo") + ". " : "") + (Sincro.Ultima == DateTime.MinValue ? Idioma.T("Sincronizando…") : Idioma.T("Todo al día. Última vez:") + " " + Sincro.Ultima.ToString("H:mm")) : Idioma.T("Conectá cada PC con la misma cuenta de Google y vas a ver las mismas notas y recordatorios en todas. Radar PC solo puede usar su propia carpeta: no ve tus archivos de Drive.");
            if (est.Text != s) est.Text = s; var c = Sincro.Error && hay ? Color.FromArgb(255, 130, 130) : cGris; if (est.ForeColor != c) est.ForeColor = c;
        };
        b.Click += (s, e) => { if (Sincro.Conectando) Sincro.Cancelar(); else if (Sincro.Conectado) { if (MessageBox.Show(this, Idioma.T("¿Desconectar esta PC? Tus notas quedan acá y en Drive, pero dejan de sincronizarse."), "Radar PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) Sincro.Desconectar(); } else Sincro.Conectar(); ver(); };
        var t1 = new System.Windows.Forms.Timer { Interval = 700 }; t1.Tick += (s, e) => ver(); t1.Start(); Disposed += (s, e) => t1.Dispose(); ver();
        Check(p, "Sincronizar también los recordatorios", "sync_recordatorios");
        var guia = new Label { ForeColor = cTxt, Font = fA, AutoSize = true, MaximumSize = new Size(AnchoTarjeta - 40, 0), Margin = new Padding(0, 6, 0, 10), BackColor = dst.BackColor };
        string[] pasos = { "Tocá \"Conectar con Google\". Se abre tu navegador.", "Elegí tu cuenta de Google y tocá Continuar.", "Si aparece una casilla para Google Drive, dejala tildada. Cuando la página diga que ya está, volvé a esta ventana.", "En tu otra PC instalá Radar PC y repetí estos pasos con la misma cuenta.", "Listo. Lo que escribas en una PC aparece en las otras en un minuto, más o menos." };
        guia.Text = Idioma.T("Cómo activarlo, paso a paso:") + string.Concat(pasos.Select((s, i) => "\n" + (i + 1) + ".  " + Idioma.T(s))) + "\n\n" + Idioma.T("Las notas ocultas también se sincronizan, pero viajan cifradas: en cada PC te pide la misma contraseña para verlas."); dst.Controls.Add(guia);
    }
    void Seccion(VFlow p, string t) {
        p.Controls.Add(new Label { Text = t, Font = new Font("Segoe UI Semibold", 11f), ForeColor = cAcento, AutoSize = true, Margin = new Padding(2, 14, 0, 6) });
        var tj = new Tarjeta { Color1 = cPanel, Color2 = cPanel, Fondo = cFondo, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 0, 4), Padding = new Padding(0, 4, 0, 4) };
        var dentro = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                                           BackColor = cPanel, Location = new Point(1, 4), MinimumSize = new Size(AnchoTarjeta - 2, 0), Padding = new Padding(16, 2, 14, 2), Margin = new Padding(0) };
        tj.Controls.Add(dentro);
        p.Controls.Add(tj);
        tarjetaActual[p] = dentro;
    }
    Control Destino(VFlow p) { FlowLayoutPanel d; return tarjetaActual.TryGetValue(p, out d) ? (Control)d : p; }
    void Ayuda(VFlow p, string t) {
        var dst = Destino(p);
        dst.Controls.Add(new Label { Text = t, ForeColor = cGris, Font = fA, AutoSize = true, MaximumSize = new Size(AnchoTarjeta - 40, 0), Margin = new Padding(0, 0, 0, 8), BackColor = dst.BackColor });
    }
    void Fila(VFlow p, string texto, Control c, string ayuda = null) {
        FilaEn(Destino(p), texto, c);
        if (ayuda != null) Ayuda(p, ayuda);
    }
    Control FilaEn(Control dst, string texto, Control c) {
        bool primera = dst.Controls.Count == 0;
        if (c is Interruptor) c.BackColor = dst.BackColor;   // sin el cuadrado negro detrás del interruptor
        var f = new VPanel { Width = AnchoTarjeta - 32, Height = Math.Max(44, c.Height + 14), Margin = new Padding(0), BackColor = dst.BackColor };
        if (!primera) f.Paint += (s, e) => { using (var pe = new Pen(cBorde, 1f)) e.Graphics.DrawLine(pe, 0, 0, f.Width, 0); };
        // El texto nunca se mete debajo del control de la derecha (botones o cuadros anchos)
        f.Controls.Add(new Label { Text = texto, AutoSize = false, Width = Math.Max(120, Math.Min(250, f.Width - c.Width - 10)), Height = f.Height - 2, AutoEllipsis = true, Location = new Point(0, 1), TextAlign = ContentAlignment.MiddleLeft, ForeColor = cTxt, Font = new Font("Segoe UI", 10f), BackColor = dst.BackColor });
        c.Location = new Point(f.Width - c.Width, (f.Height - c.Height) / 2); f.Controls.Add(c);
        dst.Controls.Add(f);
        buscables.Add(f);
        return f;
    }
    // Selector de color fijo para los fondos de los botones del notch (con botón "Auto" para volver al wallpaper)
    void FilaColorBotones(VFlow p) {
        var holder = new[] { cfg.S("color_botones") ?? "" };
        var pan = new Panel { Width = 170, Height = 28, BackColor = Destino(p).BackColor };
        var sw = new Panel { Width = 26, Height = 24, Location = new Point(0, 2), BorderStyle = BorderStyle.FixedSingle };
        Action pintar = () => { try { sw.BackColor = string.IsNullOrEmpty(holder[0]) ? cNavSolido : ColorTranslator.FromHtml(holder[0]); } catch { sw.BackColor = cNavSolido; } };
        pintar();
        var bEleg = new Button { Text = "Elegir", Location = new Point(32, 1), Size = new Size(76, 26), FlatStyle = FlatStyle.Flat, BackColor = cNavSolido, ForeColor = cTxt };
        var bAuto = new Button { Text = "Auto", Location = new Point(114, 1), Size = new Size(56, 26), FlatStyle = FlatStyle.Flat, BackColor = cNavSolido, ForeColor = cTxt };
        bEleg.FlatAppearance.BorderColor = cBorde; bAuto.FlatAppearance.BorderColor = cBorde;
        bEleg.Click += (s, e) => { using (var d = new ColorDialog { FullOpen = true }) { try { if (!string.IsNullOrEmpty(holder[0])) d.Color = ColorTranslator.FromHtml(holder[0]); } catch { } if (d.ShowDialog() == DialogResult.OK) { holder[0] = ColorTranslator.ToHtml(Color.FromArgb(d.Color.R, d.Color.G, d.Color.B)); pintar(); Cambio(); } } };
        bAuto.Click += (s, e) => { holder[0] = ""; pintar(); Cambio(); };
        pan.Controls.Add(sw); pan.Controls.Add(bEleg); pan.Controls.Add(bAuto);
        Fila(p, "Color fijo de los botones", pan, "Elegí un color fijo para los fondos de los botones del notch. Con \"Auto\" vuelven a tomar el color del fondo de pantalla.");
        campos.Add(() => new Dictionary<string, object> { { "color_botones", holder[0] ?? "" } });
    }
    Interruptor Check(VFlow p, string texto, string clave, string ayuda = null) {
        var ch = new Interruptor { Acento = cAcento, Checked = cfg.B(clave), BackColor = cFondo };
        if (claro) ch.Apagado = cBorde;
        Fila(p, texto, ch, ayuda);
        ch.CheckedChanged += (s, e) => Cambio();
        campos.Add(() => new Dictionary<string, object> { { clave, ch.Checked } });
        return ch;
    }
    static readonly string[] NoExportar = { "portapapeles_datos", "google_ics", "tuya_secreto", "audiotag_clave", "celular_codigo", "celular_puerto", "sync_token", "sync_correo", "sync_base", "sync_subido", "x", "y" };
    void ExportarConfig() {
        using (var d = new SaveFileDialog { Filter = "Radar PC (*.radarpc.json)|*.radarpc.json", FileName = "Radar PC " + DateTime.Now.ToString("yyyy-MM-dd") + ".radarpc.json" }) {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try {
                var js = new System.Web.Script.Serialization.JavaScriptSerializer();
                var todo = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(Config.Ruta, System.Text.Encoding.UTF8));
                foreach (var k in NoExportar) todo.Remove(k); todo.Remove("google_token"); todo.Remove("google_correo");   // lo privado o propio de esta PC no se exporta
                File.WriteAllText(d.FileName, js.Serialize(todo), System.Text.Encoding.UTF8);
                MessageBox.Show(this, Idioma.T("Listo. Se guardó la copia de seguridad."), "Radar PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Radar PC"); }
        }
    }
    void ImportarConfig() {
        using (var d = new OpenFileDialog { Filter = "Radar PC (*.radarpc.json)|*.radarpc.json|JSON (*.json)|*.json" }) {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try {
                var js = new System.Web.Script.Serialization.JavaScriptSerializer();
                var nuevo = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(d.FileName, System.Text.Encoding.UTF8));
                if (nuevo == null || !nuevo.ContainsKey("metricas")) throw new Exception(Idioma.T("Ese archivo no es una copia de seguridad de Radar PC."));
                if (MessageBox.Show(this, Idioma.T("¿Reemplazar la configuración, notas y recordatorios actuales por los de la copia?"), "Radar PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                var actual = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(Config.Ruta, System.Text.Encoding.UTF8));
                nuevo.Remove("google_token"); nuevo.Remove("google_correo");   // copias viejas: esa conexión ya no existe
                foreach (var k in NoExportar) { nuevo.Remove(k); if (actual.ContainsKey(k)) nuevo[k] = actual[k]; }   // se conserva lo privado de esta PC
                File.Copy(Config.Ruta, Config.Ruta + ".antes-de-importar", true);
                File.WriteAllText(Config.Ruta, js.Serialize(nuevo), System.Text.Encoding.UTF8);
                if (alGuardar != null) alGuardar();
                Close();
            } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Radar PC"); }
        }
    }
    ComboBonito NuevoCombo() {
        var cb = new ComboBonito { Texto = cTxt, Acento = cAcento, Fondo = claro ? Color.White : Color.FromArgb(44, 46, 52), Borde = claro ? cBorde : Color.FromArgb(70, 73, 82) };
        cb.BackColor = cb.Fondo; cb.ForeColor = cTxt;
        return cb;
    }
    ComboBox Combo(VFlow p, string texto, string clave, string[][] op, string ayuda = null) {
        var cb = NuevoCombo(); cb.Width = 230; cb.DropDownWidth = 300;
        foreach (var o in op) cb.Items.Add(o[0]);
        string act = Convert.ToString(cfg.Crudo(clave), System.Globalization.CultureInfo.InvariantCulture);
        int i = Array.FindIndex(op, o => o[1] == act); cb.SelectedIndex = i >= 0 ? i : 0;
        Fila(p, texto, cb, ayuda);
        cb.SelectedIndexChanged += (s, e) => Cambio();
        campos.Add(() => { object v = op[cb.SelectedIndex][1]; int n; if (op[cb.SelectedIndex][1].All(char.IsDigit) && int.TryParse(op[cb.SelectedIndex][1], out n)) v = n; return new Dictionary<string, object> { { clave, v } }; });
        return cb;
    }
    Deslizador Slider(VFlow p, string texto, string clave, int min, int max, double factor, string suf, string ayuda = null) {
        var d = new Deslizador { Acento = cAcento, Minimum = min, Maximum = max, Width = 170, Height = 30, BackColor = cFondo };
        if (claro) d.Pista = cBorde;
        d.Value = (int)Math.Round(cfg.D(clave) * factor);
        var l = new Label { AutoSize = true, ForeColor = cGris, Text = d.Value + suf };
        d.ValueChanged += (s, e) => { l.Text = d.Value + suf; Cambio(); };
        var pan = new VPanel { Width = 225, Height = 30, BackColor = cPanel };
        pan.Controls.Add(d); l.Location = new Point(176, 6); pan.Controls.Add(l);
        Fila(p, texto, pan, ayuda);
        campos.Add(() => new Dictionary<string, object> { { clave, Math.Round(d.Value / factor, 3) } });
        return d;
    }
    NumericUpDown Numero(VFlow p, string texto, string clave, int min, int max, string ayuda = null) {
        var n = new NumericUpDown { Minimum = min, Maximum = max, Width = 90, BackColor = cFondo == Color.Black ? cNavSolido : cFondo, ForeColor = cTxt, BorderStyle = BorderStyle.FixedSingle };
        n.Value = Math.Max(min, Math.Min(max, (decimal)cfg.D(clave)));
        Fila(p, texto, n, ayuda);
        n.ValueChanged += (s, e) => Cambio();
        campos.Add(() => new Dictionary<string, object> { { clave, (int)n.Value } });
        return n;
    }

    // ---------------------------------------------------------------- páginas
    void Construir() {
        var p = Pagina("General");
        Seccion(p, "Inicio e idioma");
        Check(p, "Iniciar con Windows", "iniciar_con_windows");
        Combo(p, "Idioma", "idioma", new[] { new[] { "Español", "es" }, new[] { "English", "en" } }, "Cambia el idioma de Radar PC. Se aplica al volver a abrir esta ventana.");
        Check(p, "Avisarme cuando haya una versión nueva", "avisar_actualizaciones", "Cada vez que prendés la PC, Radar PC se fija en GitHub. Si hay una versión nueva, te muestra qué cambia y vos decidís cuándo actualizar.");
        Seccion(p, "Tus notas en todas tus PC"); PaginaSincro(p);
        Seccion(p, "Atajos de teclado");
        Check(p, "Atajos de teclado", "atajos", "Ctrl+Alt+A captura un área · Ctrl+Alt+W una ventana · Ctrl+Alt+T copia el texto de una zona (OCR) · Ctrl+Alt+C copia un color de la pantalla · Ctrl+Alt+R graba la pantalla · Alt+S abre el portapapeles · Alt+Espacio abre Inicio y busca archivos · Ctrl+Alt+F busca archivos · Ctrl+Alt+N abre el notch. Funcionan desde cualquier programa.");
        Seccion(p, "Esquina activa");
        Combo(p, "Esquina activa", "esquina_activa", new[] { new[] { "Desactivada", "ninguna" }, new[] { "Abajo a la derecha", "abajo_der" }, new[] { "Abajo a la izquierda", "abajo_izq" }, new[] { "Arriba a la derecha", "arriba_der" }, new[] { "Arriba a la izquierda", "arriba_izq" } }, "Dejá el mouse un instante en esa esquina de cualquier monitor y se abre la vista de tareas de Windows (como Win+Tab), con las ventanas de todos los monitores. No funciona mientras jugás.");
        Seccion(p, "Tema");
        Combo(p, "Tema", "tema", new[] { new[] { "Oscuro", "oscuro" }, new[] { "Claro", "claro" }, new[] { "Auto (como Windows)", "auto_windows" },
              new[] { "Auto (según el fondo)", "auto_fondo" } }, "Afecta al notch y al widget de escritorio. En automático, Radar PC pasa solo a claro u oscuro cuando cambia el modo de Windows o tu fondo de pantalla.");
        Seccion(p, "Copia de seguridad");
        var cajaBk = new Panel { Size = new Size(212, 36), BackColor = Color.Transparent };
        var bExp = new BotonBonito { Text = Idioma.T("Exportar…"), Size = new Size(102, 32), Location = new Point(0, 2), Color1 = cPanel, Color2 = cPanel, SinBrillo = true, Contorno = cBorde, ForeColor = cTxt };
        var bImp = new BotonBonito { Text = Idioma.T("Importar…"), Size = new Size(102, 32), Location = new Point(110, 2), Color1 = cPanel, Color2 = cPanel, SinBrillo = true, Contorno = cBorde, ForeColor = cTxt };
        cajaBk.Controls.Add(bExp); cajaBk.Controls.Add(bImp);
        bExp.Click += (s, e) => ExportarConfig(); bImp.Click += (s, e) => ImportarConfig();
        Fila(p, "Tus datos y ajustes", cajaBk, "Guarda todo en un archivo para pasarlo a otra PC o recuperarlo si reinstalás Windows. La dirección secreta de Google Calendar no se incluye.");
        cajaBk.BackColor = cajaBk.Parent.BackColor;
        p = Pagina("Widget de escritorio");
        Seccion(p, "Tema");
        Combo(p, "Tema del widget", "estilo_panel", new[] { new[] { "Clásico", "clasico" }, new[] { "Paneles (como OCCT)", "paneles" }, new[] { "Horizonte (claro, con paisaje)", "horizonte" }, new[] { "Horizonte gris", "horizonte_gris" }, new[] { "Horizonte negro", "horizonte_negro" }, new[] { "Transparente (desenfocado)", "transparente" } },
              "Paneles: cada métrica en un recuadro con encabezado de color y gráfico con escala. Horizonte: el sol o la luna detrás de una loma, en claro, gris o negro; usa sus propios colores, también en los widgets separados. Transparente: tu fondo de pantalla desenfocado, igual que en el notch.");
        Seccion(p, "Cuándo se muestra");
        Check(p, "Mostrar siempre (no solo en juegos)", "mostrar_siempre");
        Check(p, "Fuera de juegos mostrar solo el clima", "solo_clima_fuera_de_juego");
        Check(p, "…y también la red", "solo_clima_red");
        Check(p, "…y también la temperatura de CPU y GPU", "solo_clima_temps", "Se muestran si \"Temperatura de CPU\" y \"Temperatura de GPU\" están activadas en Métricas.");
        Check(p, "…y también la fecha y el próximo feriado", "solo_clima_calendario", "Se muestran si \"Fecha y próximo feriado\" está activado en Métricas.");
        Check(p, "Siempre encima de otras ventanas", "siempre_encima");
        Seccion(p, "Ubicación");
        var pant = Screen.AllScreens.OrderBy(sc => sc.Primary ? 0 : 1).ToArray();
        Combo(p, "Monitor", "monitor_index", pant.Select((sc, i) => new[] { (i + 1) + (sc.Primary ? " (principal)" : "") + " — " + sc.Bounds.Width + "×" + sc.Bounds.Height, i.ToString() }).ToArray());
        Combo(p, "Posición", "posicion", new[] { new[] { "Arriba a la derecha", "arriba-derecha" }, new[] { "Arriba a la izquierda", "arriba-izquierda" }, new[] { "Arriba al centro", "arriba-centro" },
            new[] { "Abajo a la derecha", "abajo-derecha" }, new[] { "Abajo a la izquierda", "abajo-izquierda" }, new[] { "Centro a la derecha", "centro-derecha" }, new[] { "Centro a la izquierda", "centro-izquierda" } },
            "Al elegir una posición, el panel se mueve ahí aunque lo hayas arrastrado antes.");

        Seccion(p, "Tamaño");
        Slider(p, "Tamaño (escala)", "escala", 70, 160, 100, "%");
        Numero(p, "Ancho del panel (px)", "ancho_panel", 220, 500);
        Check(p, "Adaptar el tamaño al monitor", "panel_auto_escala", "Adem\u00e1s de la escala de arriba, el panel se achica solo en monitores chicos o de baja resoluci\u00f3n para que no ocupe tanto. Se adapta al conectar o desconectar un monitor.");
        Seccion(p, "Al jugar");
        Check(p, "Separar en widgets al abrir un juego", "separar_juego", "Al abrir un juego en pantalla completa, el panel se separa en widgets chicos e independientes (CPU, GPU, RAM, placa madre, FPS, red, totales, clima y discos) con una animaci\u00f3n; al cerrar el juego se vuelven a unir en uno solo. Cada widget se puede arrastrar y cambiar de tama\u00f1o: a lo ancho desde su borde derecho, a lo alto desde el de abajo, los dos a la vez desde la esquina, o proporcional con la ruedita (clic derecho = volver al tama\u00f1o original), y recuerda su lugar y su tama\u00f1o. Apagado = todo queda como ahora.");
        Combo(p, "Diseño al jugar", "juego_estilo", BentoJuego.Estilos.Select(z => new[] { z[1], z[0] }).ToArray(), "Con dos monitores o más, los datos aparecen juntos en un tablero en el monitor que no tiene el juego, sobre un fondo propio. Al cerrar el juego vuelve tu fondo. Con un solo monitor se usan los widgets sueltos.");
        var bMinis = new BotonBonito { Text = Idioma.T("Restablecer"), Size = new Size(130, 32), Color1 = cPanel, Color2 = cPanel, SinBrillo = true, Contorno = cBorde, ForeColor = cTxt };
        bMinis.Click += (s, e) => {
            var v = new Dictionary<string, object>();
            foreach (var t in MiniWidgets.TIPOS) foreach (var k in new[] { "_x", "_y", "_esc", "_an", "_al" }) v["mini_" + t + k] = null;
            cfg.SetVarios(v); if (alGuardar != null) alGuardar(); bMinis.Text = Idioma.T("Listo");
        };
        Fila(p, "Lugar y tama\u00f1o de los widgets", bMinis, "Vuelve a acomodar todos los widgets separados en su tama\u00f1o normal. Se ve la pr\u00f3xima vez que abras un juego.");
        Check(p, "Fondo negro al jugar", "fondo_negro_juego", "Junto con los widgets separados, tapa de negro el fondo y los íconos del escritorio en todos los monitores. Quedan a la vista el juego, los widgets, la barra de tareas y las ventanas abiertas. Si cambiás de ventana sigue negro; al cerrar el juego vuelve todo como estaba. Necesita \"Separar en widgets al abrir un juego\".");

        Seccion(p, "En juegos");
        Check(p, "Barra arriba mientras juego", "modo_notch", "Al jugar en pantalla completa, el panel se convierte en una barra fina arriba y al centro (FPS, CPU, GPU, RAM, ping y red). Los clics la atraviesan y al cerrar el juego vuelve a la normalidad.");
        Check(p, "Barra de juego solo si tapan el widget en otro monitor", "modo_notch_tapado", "Si estás jugando y una ventana tapa el widget de escritorio en el otro monitor (el que no tiene el juego), aparece sola la barra fina arriba del juego para no perder de vista las métricas. Al destaparse el widget, vuelve a la normalidad. Independiente de la opción de arriba.");
        Combo(p, "Estilo de la barra de juego", "estilo_notch_juego", new[] { new[] { "Tira (FPS, CPU, GPU, RAM, red y hora)", "tira" }, new[] { "Clásico (con ping y ojos de Bindi)", "clasico" } }, "Tira: una franja negra con barritas de uso; la GPU se pone roja cuando está al máximo.");
        Slider(p, "Opacidad de la barra", "opacidad_notch", 20, 100, 100, "%");
        Check(p, "Borde de la barra", "borde_notch");
        Check(p, "Ojos de Bindi en la barra", "ojos_bindi", "Los ojitos de Bindi parpadean en la barra y se ponen preocupados si algo está muy caliente o hay una alarma.");
        Seccion(p, "Apariencia");
        Combo(p, "Colores del panel", "paleta", new[] { new[] { "Mis colores", "personal" }, new[] { "Bindi (ámbar y verde)", "bindi" }, new[] { "Neón", "neon" },
              new[] { "Minimal", "minimal" }, new[] { "Océano", "oceano" }, new[] { "Atardecer", "atardecer" } }, "Temas listos para el tema oscuro. \"Mis colores\" usa los colores que elegiste abajo.");
        Check(p, "Aparecer suavemente", "animacion_entrada", "El panel aparece con un fundido en vez de mostrarse de golpe.");
        Seccion(p, "Fondo del panel");
        Check(p, "Sombra alrededor del panel", "sombra");
        Combo(p, "Efecto del panel", "efecto_panel", new[] { new[] { "Acrílico (desenfoca lo que hay detrás)", "acrilico" }, new[] { "Mica (fondo de pantalla desenfocado)", "mica" }, new[] { "Solo transparencia", "ninguno" } },
              "Acrílico se actualiza cada 3 segundos y al mover el panel.");
        Slider(p, "Intensidad del desenfoque", "nivel_desenfoque", 2, 40, 1, "", "Más alto = más borroso. Afecta a Acrílico y Mica.");
        Slider(p, "Brillo del widget", "brillo_panel", -100, 100, 100, "%", "A la izquierda, más oscuro; a la derecha, más claro; en 0, normal. Vale para todos los estilos y para los widgets separados.");
        Slider(p, "Opacidad del panel", "transparencia_vidrio", 10, 100, 100, "%", "Más bajo = más transparente.");
        Check(p, "Efecto en relieve", "relieve", "Brillo arriba, sombra abajo y borde biselado: el panel parece sobresalir de la pantalla.");
        Check(p, "Borde del panel", "borde_panel", "La línea fina clara alrededor del panel (sin relieve).");
        Seccion(p, "Colores");
        Check(p, "Colores según el fondo de pantalla", "acento_auto", "Las líneas de los gráficos toman el color de tu fondo de escritorio.");
        Check(p, "Ajustar texto y gráficos según el fondo", "texto_auto", "Si lo que se ve detrás del panel es claro, las letras y las líneas de los gráficos se oscurecen para que se lean bien; si es oscuro, quedan claras. Depende de qué tan transparente esté el panel: con un panel bien opaco casi no cambia (el fondo no lo atraviesa). Para que reaccione más al wallpaper, bajá la opacidad o usá el efecto de vidrio.");
        p = Pagina("Notch");
        Seccion(p, "Colores de los botones");
        var chBW = Check(p, "Botones según el fondo de pantalla", "botones_wallpaper", "Los fondos de los botones del notch (en todas las solapas) se tiñen con el color que resalta de tu fondo de escritorio. Desactivalo para que queden grisáceos como antes.");
        chBW.Checked = !cfg.Has("botones_wallpaper") || cfg.B("botones_wallpaper");
        FilaColorBotones(p);
        Seccion(p, "Notch de escritorio");
        var chAutoEsc = Check(p, "Adaptar el tamaño al monitor", "notch_auto_escala", "El notch se achica en monitores chicos o de baja resolución (por ejemplo 14\") para que no se vea enorme, y se adapta solo al conectar o desconectar un monitor. Desactivalo para que use solo la escala del sistema (DPI).");
        chAutoEsc.Checked = !cfg.Has("notch_auto_escala") || cfg.B("notch_auto_escala");
        Slider(p, "Tamaño del notch", "notch_tamano", 70, 140, 1, " %", "100 % es el tamaño que mejor queda en tu pantalla. Subilo si te cuesta leer, o bajalo si te parece grande.");
        Combo(p, "Tema del notch", "notch_tema", new[] { new[] { "Negro clásico", "clasico" }, new[] { "Horizonte", "horizonte" }, new[] { "Horizonte gris", "horizonte_gris" }, new[] { "Horizonte negro", "horizonte_negro" }, new[] { "Como la barra de Windows", "barra" }, new[] { "Transparente (desenfocado)", "transparente" }, new[] { "Igual que el widget", "widget" } }, "\"Como la barra de Windows\" copia el color que se ve en la barra de tareas y cambia solo cuando cambia tu fondo de pantalla. \"Transparente\" muestra desenfocado lo que hay detrás: tu fondo de pantalla o las ventanas. Los temas Horizonte ponen un paisaje de lomas y tarjetas de vidrio en todas las solapas y avisos. \"Igual que el widget\" cambia solo cuando cambiás el estilo del widget (si no es Horizonte, queda el negro clásico).");
        Combo(p, "Lugar del notch", "notch_lugar", new[] { new[] { "Arriba, en el centro", "arriba" }, new[] { "Arriba a la izquierda", "arriba_izq" }, new[] { "Arriba a la derecha", "arriba_der" }, new[] { "Esquina inferior izquierda", "esquina_izq" }, new[] { "Esquina inferior derecha", "esquina_der" } }, "En las esquinas de abajo el notch se apoya en la barra de tareas y se abre hacia arriba. Si una ventana lo tapa, empujá el mouse contra el borde donde está: arriba, o el costado si está abajo. Arriba a la derecha, los botones de una ventana maximizada quedan libres. Abajo a la derecha puede superponerse con las notificaciones de Windows.");
        Combo(p, "Estilo del notch", "notch_estilo", new[] { new[] { "Notch (pegado al borde de arriba)", "notch" }, new[] { "Isla (flotante, separada del borde)", "island" } }, "Notch: se engancha al borde superior, con las puntas curvas como una Mac. Isla: un recuadro flotante redondeado, separado del borde, estilo Dynamic Island.");
        Check(p, "Notch de escritorio", "notch_escritorio", "Fuera de los juegos, una barrita arriba con el clima, las temperaturas y la música. Al pasar el mouse se despliega con el reproductor, el volumen, capturas y el clima completo. Se esconde sola en juegos y videos en pantalla completa.");
        var mons = new List<string[]> { new[] { "Donde esté el mouse", "-2" }, new[] { "Todos los monitores", "-3" }, new[] { "Principal", "-1" } };
        for (int i = 0; i < Screen.AllScreens.Length; i++) mons.Add(new[] { "Monitor " + (i + 1) + (Screen.AllScreens[i].Primary ? " (principal)" : "") + "  ·  " + Screen.AllScreens[i].Bounds.Width + "×" + Screen.AllScreens[i].Bounds.Height, i.ToString() });
        Combo(p, "Monitor del notch de escritorio", "notch_monitor", mons.ToArray(), "\"Todos los monitores\" pone un notch en cada pantalla a la vez. \"Donde esté el mouse\" usa uno solo que se muda al monitor donde tengas el mouse.");
        Check(p, "Ocultar el notch cuando hay una ventana debajo", "notch_ocultar_maximizada", "Si alguna ventana (maximizada o no) ocupa el lugar del notch, se esconde para no taparla. Igual se abre si llevás el mouse al borde de arriba.");
        Check(p, "Mostrar las notificaciones de Windows en el notch", "notch_avisos", "Descargas del navegador, mensajes y otros avisos de Windows aparecen en el notch unos segundos y se esconden solos.");
        Check(p, "Cambiar de solapa con la rueda", "notch_rueda", "Con el mouse sobre el notch abierto, la rueda pasa a la solapa de al lado. En Copiados primero mueve la lista.");
        Check(p, "Fondo según la hora", "notch_cielo", "Solo en el tema Negro clásico: un tono suave arriba y abajo que cambia con la hora y el clima. Los temas Horizonte quedan siempre igual.");
        Combo(p, "Bindi en el notch", "notch_bindi", new[] { new[] { "A veces", "aveces" }, new[] { "Siempre", "siempre" }, new[] { "Nunca", "nunca" } }, "Bindi aparece arriba a la derecha cuando abrís el notch: mira el cursor, de noche duerme, y si la tocás te lo agradece. También trae los recordatorios.");
        Check(p, "Fondo de color animado en el notch", "notch_color", "Cada solapa tiene su color y el cuerpo del notch cambia de color, con una transición suave, cada vez que cambiás de solapa. Si molesta, apagalo.");
        Check(p, "Aviso de canción nueva", "notch_aviso_musica", "Cuando empieza otra canción, el notch muestra 5 segundos la carátula, el nombre y el artista, con botones para retroceder, pausar y pasar.");
        Check(p, "Mostrar capturas de pantalla en el notch", "notch_capturas", "Cuando Windows guarda una captura (Win+ImprPant, Recortes con autoguardado…), el notch muestra una miniatura con un botón para abrir la carpeta.");
        Seccion(p, "Barra chica");
        Slider(p, "Abrir el notch después de", "notch_retardo_ms", 0, 2000, 1, " ms", "Cuánto tiempo hay que dejar el mouse sobre la barrita para que se despliegue. Así podés mirar las temperaturas sin que se abra. 0 = se abre al instante.");
        Check(p, "Clima en la barra del notch", "notch_clima", "La barrita cerrada del notch muestra el ícono y la temperatura del clima.");
        Check(p, "Temperatura de CPU y GPU en la barra del notch", "notch_temps", "La barrita cerrada del notch muestra la temperatura del procesador y de la placa de video (en naranja desde 70° y en rojo desde 85°). Si hay muchas cosas activadas, la barrita se ensancha un poco.");
        Combo(p, "Al lado del clima, en la barra del notch", "notch_centro", new[] { new[] { "La fecha", "fecha" }, new[] { "La velocidad de internet", "red" }, new[] { "Las dos", "ambas" }, new[] { "Nada", "nada" } }, "Lo que muestra la barrita cerrada del notch, al lado del clima.");
        Check(p, "Próximo recordatorio en la barra del notch", "notch_proximo", "Cuando faltan dos horas o menos para un recordatorio o un evento de tu calendario, la barrita muestra la hora y de qué se trata. Después desaparece solo.");
        Check(p, "Temperaturas solo si una ventana tapa el panel", "notch_adaptativo", "La barra chica agrega CPU y GPU solo cuando una ventana tapa el panel grande (y no estás jugando). Al verse de nuevo el panel, las temperaturas se ocultan.");
        Check(p, "Hora en la barra del notch", "notch_hora", "La barrita cerrada del notch muestra la hora.");
        Seccion(p, "Portapapeles");
        Check(p, "Historial del portapapeles", "portapapeles", "Guarda los textos que copiás y los muestra en la solapa Copiados del notch. Se guardan cifrados en esta PC. Lo que copian los administradores de contraseñas no se guarda.");
        Numero(p, "Cantidad máxima de elementos", "portapapeles_max", 10, 10000);
        Numero(p, "Borrar automáticamente después de (días)", "portapapeles_dias", 0, 365, "0 = no borrar nunca. Los elementos anclados nunca se borran por antigüedad.");
        Seccion(p, "Calendario y capturas");
        // Carpeta donde se guardan las capturas
        var lblCarp = new Label { AutoSize = false, Size = new Size(110, 34), TextAlign = ContentAlignment.MiddleRight, ForeColor = cGris, AutoEllipsis = true };
        string carpeta = cfg.S("carpeta_capturas");
        Action ponerCarp = () => lblCarp.Text = string.IsNullOrEmpty(carpeta) ? Idioma.T("Imágenes\\Radar PC") : carpeta;
        ponerCarp();
        var bCarp = new BotonBonito { Text = Idioma.T("Cambiar…"), Size = new Size(96, 32), Color1 = cPanel, Color2 = cPanel, SinBrillo = true, Contorno = cBorde, ForeColor = cTxt };
        var cajaCarp = new Panel { Size = new Size(212, 36), BackColor = Color.Transparent };
        lblCarp.Location = new Point(0, 1); bCarp.Location = new Point(116, 2); cajaCarp.Controls.Add(lblCarp); cajaCarp.Controls.Add(bCarp);
        bCarp.Click += (s, e) => {
            using (var d = new FolderBrowserDialog { Description = Idioma.T("Elegí dónde guardar las capturas"), SelectedPath = Capturas.Carpeta }) {
                if (d.ShowDialog(this) == DialogResult.OK) { carpeta = d.SelectedPath; ponerCarp(); Cambio(); }
            }
        };
        var ics = new TextBox { Width = 212, Text = Secretos.Desproteger(cfg.S("google_ics")), BackColor = cPanel, ForeColor = cTxt, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9.5f), UseSystemPasswordChar = true };
        ics.TextChanged += (s, e) => Cambio();
        campos.Add(() => new Dictionary<string, object> { { "google_ics", Secretos.Proteger(ics.Text.Trim()) } });   // se guarda cifrada
        var audd = new TextBox { Width = 212, Text = Secretos.Desproteger(cfg.S("audiotag_clave")), BackColor = cPanel, ForeColor = cTxt, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9.5f), UseSystemPasswordChar = true };
        audd.TextChanged += (s, e) => Cambio();
        campos.Add(() => new Dictionary<string, object> { { "audiotag_clave", Secretos.Proteger(audd.Text.Trim()) } });   // se guarda cifrada
        Fila(p, "Clave de AudioTag (¿Qué suena?)", audd, "Opcional y gratis. Sin clave, el botón \"¿Qué suena?\" reconoce hasta 10 canciones por día. Con una cuenta gratis de audiotag.info son unas 1000 por mes: creala, generá una clave (API key) y pegala acá. Al tocar el botón, hasta 13 segundos del sonido de la PC se envían a AudioTag o AudD; no se guarda ninguna grabación.");
        Fila(p, "Google Calendar (dirección iCal secreta)", ics, "Opcional: en Google Calendar (en la web): Configuración → tu calendario → Integrar el calendario → \"Dirección secreta en formato iCal\". Copiala y pegala acá. Radar PC solo lee tus eventos.");
        Fila(p, "Carpeta de capturas", cajaCarp, "Por defecto Imágenes\\Radar PC de esta PC (no la de OneDrive).");
        cajaCarp.BackColor = cajaCarp.Parent.BackColor; lblCarp.BackColor = cajaCarp.BackColor;
        campos.Add(() => new Dictionary<string, object> { { "carpeta_capturas", carpeta ?? "" } });
        Check(p, "Abrir el recortador al terminar de grabar", "recortar_al_grabar", "Al terminar una grabación de pantalla se abre una ventana para cortar el video, exportarlo como GIF o guardar una imagen. El video completo ya queda guardado aunque la cierres.");
        Seccion(p, "Bandeja");
        Check(p, "Solapa Bandeja en el notch", "notch_bandeja", "Una solapa para guardar los archivos y fotos que más usás. Arrastrás un archivo al notch y lo guardás ahí; las fotos muestran miniatura. Viene apagada.");
        Check(p, "Solapa Sistema en el notch", "notch_sistema", "Una solapa con una barra para ejecutar comandos de CMD (con opción de administrador) y para programar el apagado o reinicio de la PC, con la opción de tomar una captura de pantalla antes.");
        Check(p, "Medidor de rendimiento (diagnóstico)", "notch_fps_debug", "Muestra arriba del notch el refresco detectado, los fps reales y los milisegundos que tarda en dibujar cada cuadro. Útil para diagnosticar la fluidez de las animaciones. Dejalo apagado para el uso normal.");
        Seccion(p, "Casa");
        Check(p, "Solapa Casa en el notch", "notch_casa", "Para prender, apagar y cambiar el color de tus luces y enchufes inteligentes (WiZ y Smart Life) desde el notch. Viene apagada: activala si tenés alguno. Las luces WiZ se encuentran solas en tu wifi.");

        p = paginas["Widget de escritorio"];   // las métricas del panel van dentro del apartado del widget
        var todasBase = new[] { "cpu_uso", "cpu_temp", "gpu_uso", "gpu_temp", "vram_uso", "ram_uso", "ram_gb", "red_bajada", "red_subida", "total_bajado", "total_subido", "ping", "bateria", "discos", "procesos", "volumen", "calendario" };
        Seccion(p, "Qué mostrar en el panel");
        var todas = new[] { new[] { "cpu_uso", "Uso de CPU" }, new[] { "cpu_temp", "Temperatura de CPU" }, new[] { "gpu_uso", "Uso de GPU" }, new[] { "gpu_temp", "Temperatura de GPU" },
            new[] { "ram_uso", "Uso de RAM (%)" }, new[] { "ram_gb", "RAM usada (GB)" }, new[] { "vram_uso", "Uso de VRAM" }, new[] { "red_bajada", "Velocidad de bajada" },
            new[] { "red_subida", "Velocidad de subida" }, new[] { "total_bajado", "Total bajado en la sesión" }, new[] { "total_subido", "Total subido en la sesión" },
            new[] { "ping", "Ping (latencia de internet)" }, new[] { "bateria", "Batería (solo notebooks)" }, new[] { "discos", "Espacio en los discos" },
            new[] { "procesos", "Programas que más consumen" } };
        // Orden: primero las activas en el orden elegido, después el resto. Cada fila se arrastra para ordenarla.
        var act = cfg.Lista("metricas");
        todas = todas.Concat(new[] { new[] { "volumen", "Volumen y salida de audio" }, new[] { "calendario", "Fecha y próximo feriado" } })
                     .OrderBy(m => act.Contains(m[0]) ? act.IndexOf(m[0]) : 1000 + Array.FindIndex(todasBase, x => x == m[0])).ToArray();
        // Cada fila: su control, la clave que guarda y si está activa
        var filas = new List<Tuple<Control, Func<string>, Func<bool>>>();
        Control caja = Destino(p);
        Action<Control, Control> flechas = (fila, ancla) => {
            fila.Tag = "mov";
            // Arrastrar para ordenar: se agarra de la manija ⠿ o del nombre y se suelta donde se quiera
            var manija = new Label { Text = "⠿", AutoSize = false, Size = new Size(26, 28), TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.SizeAll,
                                     ForeColor = cGris, BackColor = fila.BackColor, Font = new Font("Segoe UI Symbol", 12f) };
            manija.Location = new Point(ancla.Left - 38, (fila.Height - 28) / 2);
            fila.Controls.Add(manija);
            bool arrastrando = false; Color fondoFila = fila.BackColor;
            MouseEventHandler abajo = (s, e) => {
                if (e.Button != MouseButtons.Left) return;
                arrastrando = true; ((Control)s).Capture = true; manija.ForeColor = cAcento;
                var resalte = Color.FromArgb(Math.Min(255, fondoFila.R + 14), Math.Min(255, fondoFila.G + 14), Math.Min(255, fondoFila.B + 18));
                fila.BackColor = resalte; foreach (Control c in fila.Controls) if (!(c is ComboBox)) c.BackColor = resalte;
            };
            MouseEventHandler mover = (s, e) => {
                if (!arrastrando) return;
                var pt = caja.PointToClient(Cursor.Position);
                int actual = caja.Controls.GetChildIndex(fila), destino = actual;
                foreach (Control c in caja.Controls) {
                    if (!"mov".Equals(c.Tag) || c == fila) continue;
                    if (pt.Y >= c.Top && pt.Y < c.Bottom) { destino = caja.Controls.GetChildIndex(c); break; }
                }
                if (destino != actual) {
                    caja.SuspendLayout(); caja.Controls.SetChildIndex(fila, destino); caja.ResumeLayout(true);
                    foreach (Control c in caja.Controls) c.Invalidate();
                }
            };
            MouseEventHandler arriba = (s, e) => {
                if (!arrastrando) return;
                arrastrando = false; ((Control)s).Capture = false; manija.ForeColor = cGris;
                fila.BackColor = fondoFila; foreach (Control c in fila.Controls) if (!(c is ComboBox)) c.BackColor = fondoFila;
                Cambio();
            };
            foreach (Control c in new[] { manija, fila.Controls[0] }) {
                c.MouseDown += abajo; c.MouseMove += mover; c.MouseUp += arriba;
                if (c != manija) c.Cursor = Cursors.SizeAll;
            }
            fila.Paint += (s, e) => { if (fila.Parent != null && fila.Parent.Controls.GetChildIndex(fila) == 0) using (var br = new SolidBrush(fila.BackColor)) e.Graphics.FillRectangle(br, 0, 0, fila.Width, 1); };
        };
        int sepN = 0;
        Action<string> agregarSep = estilo => {
            int i = Array.FindIndex(EstilosSep, x => x[1] == estilo); if (i < 0) i = 0;
            var cb = NuevoCombo(); cb.Width = 150;
            foreach (var x in EstilosSep) cb.Items.Add(Idioma.T(x[0]));
            cb.SelectedIndex = i; cb.SelectedIndexChanged += (s, e) => Cambio();
            var fila = FilaEn(caja, "— " + Idioma.T("Separador") + " —", cb);
            fila.Controls[0].ForeColor = cGris;
            flechas(fila, cb);
            var x2 = new Label { Text = "✕", AutoSize = false, Size = new Size(26, 26), TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand, ForeColor = cGris, BackColor = fila.BackColor };
            x2.Location = new Point(cb.Left - 66, (fila.Height - 26) / 2);
            x2.MouseEnter += (s, e) => x2.ForeColor = Color.FromArgb(255, 110, 110); x2.MouseLeave += (s, e) => x2.ForeColor = cGris;
            int n = ++sepN;
            Tuple<Control, Func<string>, Func<bool>> t = null;
            t = Tuple.Create(fila, (Func<string>)(() => "sep:" + EstilosSep[Math.Max(0, cb.SelectedIndex)][1] + ":" + n), (Func<bool>)(() => true));
            x2.Click += (s, e) => { filas.Remove(t); caja.Controls.Remove(fila); fila.Dispose(); foreach (Control c in caja.Controls) c.Invalidate(); Cambio(); };
            fila.Controls.Add(x2);
            filas.Add(t);
            // Que quede al final de la lista (antes del texto de ayuda)
            int ult = -1; foreach (Control c in caja.Controls) if ("mov".Equals(c.Tag) && c != fila) ult = Math.Max(ult, caja.Controls.GetChildIndex(c));
            caja.Controls.SetChildIndex(fila, ult + 1);
        };
        // Primero las activas (y los separadores) en el orden guardado, después el resto
        var vistas = new HashSet<string>();
        foreach (var k in act) {
            if (k.StartsWith("sep")) { var pp = k.Split(':'); agregarSep(pp.Length > 1 ? pp[1] : "linea"); continue; }
            var m = todas.FirstOrDefault(x => x[0] == k); if (m == null || !vistas.Add(k)) continue;
            AgregarMetrica(caja, m, true, filas, flechas);
        }
        foreach (var m in todas) if (vistas.Add(m[0])) AgregarMetrica(caja, m, false, filas, flechas);
        campos.Add(() => new Dictionary<string, object> { { "metricas", filas.Where(x => x.Item3()).OrderBy(x => caja.Controls.GetChildIndex(x.Item1)).Select(x => (object)x.Item2()).ToArray() } });
        var agr = new LinkLabel { Text = "+  " + Idioma.T("Agregar separador"), AutoSize = true, LinkColor = cAcento, ActiveLinkColor = cAcento, LinkBehavior = LinkBehavior.HoverUnderline,
                                  Font = new Font("Segoe UI Semibold", 10f), Margin = new Padding(4, 8, 0, 2), BackColor = Color.Transparent };
        agr.LinkClicked += (s, e) => { agregarSep("linea"); Cambio(); };
        Ayuda(p, "Arrastrá cada fila (desde ⠿ o su nombre) para cambiar el orden en el panel. Los separadores se agregan con el botón de abajo y se borran con ✕.");
        p.Controls.Add(agr);
        Seccion(p, "Detalles");
        Check(p, "Separadores automáticos", "separadores_auto", "Las líneas que Radar PC pone solo entre CPU, GPU, RAM y red. Apagalo si preferís poner los tuyos.");
        Check(p, "Mostrar el modelo de CPU y GPU", "mostrar_modelos", "El nombre del procesador y de la placa de video de esta PC, al lado de CPU y GPU.");
        Seccion(p, "Juegos");
        Check(p, "Mostrar FPS en juegos", "mostrar_fps");
        var nj = new TextBox { Width = 230, Text = cfg.S("no_juegos"), BackColor = cPanel, ForeColor = cTxt, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10f) };
        nj.TextChanged += (s, e) => Cambio();
        Fila(p, "No son juegos", nj, "Si Radar PC confunde un programa con un juego, escribí su nombre acá (por ejemplo: wacos, rainmeter). Separá varios con comas.");
        campos.Add(() => new Dictionary<string, object> { { "no_juegos", nj.Text.Trim() } });
        Check(p, "Contar juegos del navegador", "juegos_en_navegador", "Apagado: un video en pantalla completa (Edge, Chrome, YouTube, VLC…) no activa el modo juego. Encendelo si jugás en el navegador.");
        Check(p, "Programas que más consumen: solo al jugar", "solo_juego_procesos", "Aparecen al abrir un juego y se ocultan al cerrarlo (si están activados en Qué mostrar).");
        Check(p, "Volumen y salida de audio: solo al jugar", "solo_juego_volumen");
        Check(p, "Modo juego compacto", "modo_juego", "Apagado: al jugar se ven el clima y todas tus métricas. Encendido: dentro de un juego el panel se achica a FPS, CPU, GPU, temperaturas y ping.");
        Combo(p, "Unidad de red", "unidad_red", new[] { new[] { "Megabits (Mbps)", "Mbps" }, new[] { "Megabytes (MB/s)", "MB/s" } });

        p = Pagina("Música");
        Seccion(p, "Reproductor");
        Check(p, "Mostrar lo que está sonando", "musica");
        Check(p, "Ignorar navegadores (YouTube, TikTok…)", "musica_ignorar_navegadores");
        Check(p, "Buscar la carátula en internet si falta", "musica_portada_internet");
        Check(p, "Mantener la música en pausa mientras el reproductor esté abierto", "musica_mantener_pausa", "Si pausás una canción, se sigue mostrando en el notch sin importar cuánto tiempo pase; solo desaparece cuando cerrás el reproductor. Si lo desactivás, se oculta al minuto de estar en pausa.");
        Seccion(p, "Letras");
        Check(p, "Mostrar letras sincronizadas", "musica_letra", "Las letras se buscan en LRCLIB.");
        Check(p, "Mostrar la letra en el notch del monitor que no estás usando", "musica_letra_notch", "La barra chica se expande y muestra la letra de la canción en el notch del otro monitor (solo con un reproductor, no desde el navegador). Requiere tener el notch en todos los monitores.");
        Numero(p, "Ajuste de la letra (ms)", "musica_letra_ajuste_ms", -5000, 5000, "Si la letra va atrasada poné un número positivo; si va adelantada, negativo.");

        p = Pagina("Clima");
        Seccion(p, "Clima");
        var chClima = Check(p, "Mostrar el clima", "clima", "Al activarlo te preguntamos en qué ciudad vivís.");
        chClima.CheckedChanged += (s, e) => {
            if (!chClima.Checked || !listo) return;
            if (cfg.Has("clima_lat") || ciudadElegida != null) return;
            var r = PedirCiudad(this, claro, cFondo, cPanel, cTxt, cGris, cAcento);
            if (r == null) { chClima.Checked = false; return; }   // si no elige ciudad, el clima queda apagado
            ciudadElegida = r; if (tbCiudad != null) tbCiudad.Text = r["name"].ToString();
            Cambio();
        };
        Seccion(p, "Ciudad");
        CiudadBuscador(p);
        Numero(p, "Actualizar cada (minutos)", "clima_cada_min", 10, 240);
        Check(p, "Fondo del clima animado", "clima_fondo_animado", "Detrás del clima: sol que brilla, nubes que pasan, lluvia, nieve o estrellas de noche, muy suaves.");
        Combo(p, "Animación de los íconos", "clima_animacion", new[] { new[] { "Cada tanto (recomendado)", "periodica" }, new[] { "Siempre animados", "continua" }, new[] { "Sin animación", "no" } });

        p = Pagina("Alarmas");
        Seccion(p, "Avisos");
        Check(p, "Sonido", "alarma_sonido");
        Check(p, "Notificación de Windows", "alarma_notificacion");
        Check(p, "Mostrar el panel al alertar", "alarma_mostrar_panel");
        Numero(p, "Segundos en crítico antes de avisar", "alarma_segundos", 1, 120);
        Seccion(p, "Límites (advertencia / crítico)");
        Limite(p, "Temperatura de CPU (°C)", "limite_cpu_temp", 80, 90);
        Limite(p, "Temperatura de GPU (°C)", "limite_gpu_temp", 80, 88);
        Limite(p, "Uso de CPU (%)", "limite_cpu_uso", 85, 97);
        Limite(p, "Uso de RAM (%)", "limite_ram_uso", 85, 95);
        Limite(p, "Uso de VRAM (%)", "limite_vram_uso", 90, 98);

        AcercaDe();
    }

    void Limite(VFlow p, string texto, string clave, int defA, int defC) {
        var par = cfg.Par(clave);
        var ch = new Interruptor { Acento = cAcento, Checked = par != null, BackColor = cFondo }; if (claro) ch.Apagado = cBorde;
        var a = new NumericUpDown { Minimum = 1, Maximum = 150, Width = 60, Value = par != null ? (decimal)par[0] : defA, BackColor = cFondo == Color.Black ? cNavSolido : cFondo, ForeColor = cTxt };
        var c = new NumericUpDown { Minimum = 1, Maximum = 150, Width = 60, Value = par != null ? (decimal)par[1] : defC, BackColor = cFondo == Color.Black ? cNavSolido : cFondo, ForeColor = cTxt };
        var pan = new VPanel { Width = 200, Height = 30, BackColor = cPanel };
        ch.Location = new Point(0, 3); a.Location = new Point(56, 3); c.Location = new Point(126, 3);
        pan.Controls.Add(ch); pan.Controls.Add(a); pan.Controls.Add(c);
        ch.CheckedChanged += (s, e) => Cambio(); a.ValueChanged += (s, e) => Cambio(); c.ValueChanged += (s, e) => Cambio();
        Fila(p, texto, pan);
        campos.Add(() => new Dictionary<string, object> { { clave, ch.Checked ? (object)new object[] { (int)a.Value, (int)c.Value } : null } });
    }

    Dictionary<string, object> ciudadElegida; TextBox tbCiudad;
    void CiudadBuscador(VFlow p) {
        var tb = tbCiudad = new TextBox { Width = 210, Text = cfg.S("ciudad"), BackColor = cFondo == Color.Black ? cNavSolido : cFondo, ForeColor = cTxt, BorderStyle = BorderStyle.FixedSingle };
        Fila(p, "Buscar ciudad", tb, "Escribí el nombre y elegí de la lista.");
        var lb = new ListBox { Width = AnchoTarjeta - 32, Height = 0, BackColor = cFondo == Color.Black ? cNavSolido : cFondo, ForeColor = cTxt, BorderStyle = BorderStyle.FixedSingle, Visible = false, Margin = new Padding(0, 0, 0, 6) };
        Destino(p).Controls.Add(lb);
        var res = new List<Dictionary<string, object>>();
        Dictionary<string, object> sel = null;
        var t = new System.Windows.Forms.Timer { Interval = 500 };
        tb.TextChanged += (s, e) => { t.Stop(); t.Start(); };
        t.Tick += (s, e) => {
            t.Stop(); string q = tb.Text.Trim(); if (q.Length < 2) { lb.Visible = false; return; }
            ThreadPool.QueueUserWorkItem(_ => {
                try {
                    using (var wc = new WebClientCorto(4000)) {
                        var r = new JavaScriptSerializer().DeserializeObject(wc.DownloadString("https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(q) + "&count=6&language=es")) as Dictionary<string, object>;
                        object o; var lista = r != null && r.TryGetValue("results", out o) ? (o as object[]) : null;
                        BeginInvoke((Action)(() => {
                            res.Clear(); lb.Items.Clear();
                            if (lista != null) foreach (Dictionary<string, object> x in lista) {
                                res.Add(x); object a1, pa;
                                lb.Items.Add(x["name"] + (x.TryGetValue("admin1", out a1) ? ", " + a1 : "") + (x.TryGetValue("country", out pa) ? " (" + pa + ")" : ""));
                            }
                            lb.Height = Math.Min(6, lb.Items.Count) * lb.ItemHeight + 6; lb.Visible = lb.Items.Count > 0;
                        }));
                    }
                } catch { }
            });
        };
        lb.Click += (s, e) => { if (lb.SelectedIndex < 0) return; sel = res[lb.SelectedIndex]; tb.Text = sel["name"].ToString(); t.Stop(); lb.Visible = false; Cambio(); };
        campos.Add(() => {
            if (sel == null) sel = ciudadElegida;
            if (sel == null) return new Dictionary<string, object>();
            return new Dictionary<string, object> { { "ciudad", sel["name"].ToString() }, { "clima_lat", sel["latitude"] }, { "clima_lon", sel["longitude"] } };
        });
    }

    void AcercaDe() {
        var p = Pagina("Acerca de");
        // Tarjeta del creador con degradé y la foto de Bindi con aro de color
        var tarj = new Tarjeta { Width = 500, Height = 196, Color1 = Color.FromArgb(claro ? 60 : 70, cAcento), Color2 = cPanel, Fondo = cFondo, Margin = new Padding(0, 0, 0, 6) };
        var foto = new PictureBox { Size = new Size(132, 132), Location = new Point(24, 32), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
        try {
            var st = typeof(Configuracion).Assembly.GetManifestResourceStream("bindi.jpg");
            if (st != null) { foto.Image = Image.FromStream(st); var gp = new GraphicsPath(); gp.AddEllipse(0, 0, 132, 132); foto.Region = new Region(gp); }
        } catch { }
        tarj.Aro = new Rectangle(19, 27, 142, 142); tarj.ColorAro = cAcento;
        tarj.Controls.Add(foto);
        tarj.Controls.Add(new Label { Text = "Ricardo Rueda", Font = new Font("Segoe UI Semibold", 22f), ForeColor = cTxt, AutoSize = true, Location = new Point(178, 36), BackColor = Color.Transparent });
        tarj.Controls.Add(new Label { Text = "Creador de Radar PC", Font = new Font("Segoe UI", 11.5f), ForeColor = cGris, AutoSize = true, Location = new Point(182, 80), BackColor = Color.Transparent });
        var mail = new LinkLabel { Text = "ricardorp2019@gmail.com", AutoSize = true, LinkColor = cAcento, ActiveLinkColor = cAcento, Font = new Font("Segoe UI Semibold", 12f), Location = new Point(181, 110), BackColor = Color.Transparent, LinkBehavior = LinkBehavior.HoverUnderline };
        mail.LinkClicked += (s, e) => Abrir("mailto:ricardorp2019@gmail.com");
        tarj.Controls.Add(mail);
        tarj.Controls.Add(new Label { Text = "🐾  Los ojitos del logo son los de Bindi,\n      la gatita que cuida tu PC.", Font = new Font("Segoe UI", 10f), ForeColor = cGris, AutoSize = true, Location = new Point(182, 142), BackColor = Color.Transparent });
        p.Controls.Add(tarj);

        var tApoyo = new Label { Text = "Apoyar el proyecto", Font = new Font("Segoe UI Semibold", 13f), ForeColor = cTxt, AutoSize = true, Margin = new Padding(0, 16, 0, 2) };
        p.Controls.Add(tApoyo);
        p.Controls.Add(new Label { Text = "Radar PC es gratis. Si te resulta útil, invitame un cafecito o contame tus ideas.", Font = new Font("Segoe UI", 10.5f), ForeColor = cGris, AutoSize = true, MaximumSize = new Size(500, 0), Margin = new Padding(0, 0, 0, 10) });
        var fila = new VFlow { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, BackColor = cFondo, Margin = new Padding(0) };
        var don = new BotonBonito { Text = "♥   Hacer una donación", Color1 = H("#FF4F8B"), Color2 = H("#FF8A4C"), Size = new Size(240, 50), Margin = new Padding(0, 0, 14, 0) };
        don.Click += (s, e) => Donaciones();
        var sug = new BotonBonito { Text = "✉   Enviar una sugerencia", Color1 = H("#2FA8E8"), Color2 = H("#7C6CFF"), Size = new Size(240, 50), Margin = new Padding(0) };
        sug.Click += (s, e) => {
            if (!Abrir("mailto:ricardorp2019@gmail.com?subject=" + Uri.EscapeDataString("Sugerencia para Radar PC v" + Programa.Version))) {
                try { Clipboard.SetText("ricardorp2019@gmail.com"); } catch { }
                MessageBox.Show(this, "No hay un programa de correo configurado. Copié la dirección ricardorp2019@gmail.com para que la pegues en tu correo.", "Radar PC");
            }
        };
        fila.Controls.Add(don); fila.Controls.Add(sug);
        p.Controls.Add(fila);

        p.Controls.Add(new Label { Text = "Actualizaciones", Font = new Font("Segoe UI Semibold", 13f), ForeColor = cTxt, AutoSize = true, Margin = new Padding(0, 20, 0, 2) });
        var eAct = new Label { Text = Idioma.T("Tenés la versión") + " " + Publicado.Corta(Programa.Version) + ".", Font = new Font("Segoe UI", 10.5f), ForeColor = cGris, AutoSize = true, MaximumSize = new Size(500, 0), Margin = new Padding(0, 0, 0, 10) };
        var bAct = new BotonBonito { Text = Idioma.T("Buscar actualizaciones"), Size = new Size(240, 44), Color1 = cPanel, Color2 = cPanel, SinBrillo = true, Contorno = cBorde, ForeColor = cTxt, Margin = new Padding(0) };
        bAct.Click += (s, e) => {
            if (Actualizador.Buscando) return; if (Actualizador.EnCurso) { ActualizarVentana.Abrir(true); return; }
            eAct.Text = Idioma.T("Buscando…");
            Actualizador.Buscar(() => { try { BeginInvoke((Action)(() => {
                var n = Actualizador.Nueva;
                eAct.Text = n != null ? Idioma.T("Hay una versión nueva") + ": " + Publicado.Corta(n.Version) + "." : Actualizador.Fallo ? Idioma.T("No se pudo buscar. Revisá internet y probá de nuevo.") : Idioma.T("Ya tenés la última versión") + ": " + Publicado.Corta(Programa.Version) + ".";
                if (n != null) ActualizarVentana.Abrir(true);
            })); } catch { } });
        };
        p.Controls.Add(eAct); p.Controls.Add(bAct);

        p.Controls.Add(new Label { Text = "Información", Font = new Font("Segoe UI Semibold", 13f), ForeColor = cTxt, AutoSize = true, Margin = new Padding(0, 20, 0, 4) });
        var ram = new Label { Font = new Font("Segoe UI", 10.5f), ForeColor = cTxt, AutoSize = true, Margin = new Padding(0, 0, 0, 2) };
        Action act = () => { try { ram.Text = "Memoria RAM que usa Radar PC:  " + Radar.MemoriaMB() + " MB"; } catch { } };
        act();
        var tr = new System.Windows.Forms.Timer { Interval = 2000 }; tr.Tick += (s, e) => act(); tr.Start();
        FormClosed += (s, e) => tr.Dispose();
        p.Controls.Add(ram);
        p.Controls.Add(new Label { Text = "Versión " + Programa.Version, Font = new Font("Segoe UI", 10.5f), ForeColor = cGris, AutoSize = true });
        var des = new LinkLabel { Text = "Desinstalar Radar PC…", AutoSize = true, LinkColor = H("#FF6B6B"), ActiveLinkColor = H("#FF6B6B"), Font = new Font("Segoe UI", 10.5f), Margin = new Padding(0, 6, 0, 0), LinkBehavior = LinkBehavior.HoverUnderline };
        des.LinkClicked += (s, e) => {
            string d = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "Desinstalar.exe");
            if (!File.Exists(d)) { MessageBox.Show(this, "No encontré el desinstalador. Volvé a ejecutar RadarPCSetup.exe y después desinstalá desde acá o desde Agregar o quitar programas.", "Radar PC"); return; }
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(d, "/uninstall") { UseShellExecute = true, Verb = "runas" }); } catch { }
        };
        p.Controls.Add(des);
        p.Controls.Add(new Label { Text = "Clima: Open-Meteo  ·  Letras: LRCLIB  ·  Sensores: LibreHardwareMonitor  ·  FPS: PresentMon",
                                   ForeColor = cGris, Font = new Font("Segoe UI", 9f), AutoSize = true, MaximumSize = new Size(500, 0), Margin = new Padding(0, 6, 0, 0) });
    }

    // Ventanita para elegir la ciudad del clima (búsqueda con sugerencias de Open-Meteo)
    public static Dictionary<string, object> PedirCiudad(IWin32Window duenio, bool claro, Color fondo, Color panel, Color txt, Color gris, Color acento) {
        if (fondo.ToArgb() == Color.Black.ToArgb()) fondo = Color.FromArgb(28, 29, 33);
        Dictionary<string, object> elegida = null;
        var w = new Form { Text = "¿Dónde vivís?", StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                           ShowInTaskbar = false, BackColor = fondo, ForeColor = txt, Font = new Font("Segoe UI", 10f), ClientSize = new Size(440, 330), AutoScaleMode = AutoScaleMode.Dpi };
        w.HandleCreated += (s, e) => Dwm.Estilo(w.Handle, !claro, "mica", false);
        w.Controls.Add(new Label { Text = "¿En qué ciudad vivís?", Font = new Font("Segoe UI Semibold", 15f), AutoSize = true, Location = new Point(22, 16) });
        w.Controls.Add(new Label { Text = "Escribí el nombre y elegí tu ciudad de la lista para ver el clima.", ForeColor = gris, AutoSize = true, MaximumSize = new Size(400, 0), Location = new Point(24, 52) });
        var tb = new TextBox { Location = new Point(24, 86), Width = 392, BackColor = panel, ForeColor = txt, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 11f) };
        var lb = new ListBox { Location = new Point(24, 122), Size = new Size(392, 140), BackColor = panel, ForeColor = txt, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f), IntegralHeight = false };
        var ok = new BotonBonito { Text = "Usar esta ciudad", Color1 = ColorTranslator.FromHtml("#2FA8E8"), Color2 = ColorTranslator.FromHtml("#7C6CFF"), Size = new Size(180, 40), Location = new Point(236, 276), Enabled = false };
        var no = new BotonBonito { Text = "Ahora no", Color1 = panel, Color2 = panel, Contorno = gris, SinBrillo = true, ForeColor = txt, Size = new Size(120, 40), Location = new Point(108, 276) };
        w.Controls.Add(tb); w.Controls.Add(lb); w.Controls.Add(ok); w.Controls.Add(no);
        var res = new List<Dictionary<string, object>>();
        var t = new System.Windows.Forms.Timer { Interval = 450 };
        tb.TextChanged += (s, e) => { t.Stop(); t.Start(); };
        t.Tick += (s, e) => {
            t.Stop(); string q = tb.Text.Trim(); if (q.Length < 2) return;
            ThreadPool.QueueUserWorkItem(_ => {
                try {
                    using (var wc = new WebClientCorto(4000)) {
                        var r = new JavaScriptSerializer().DeserializeObject(wc.DownloadString("https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(q) + "&count=8&language=es")) as Dictionary<string, object>;
                        object o; var lista = r != null && r.TryGetValue("results", out o) ? (o as object[]) : null;
                        w.BeginInvoke((Action)(() => {
                            res.Clear(); lb.Items.Clear(); ok.Enabled = false;
                            if (lista != null) foreach (Dictionary<string, object> x in lista) {
                                res.Add(x); object a1, pa;
                                lb.Items.Add(x["name"] + (x.TryGetValue("admin1", out a1) ? ", " + a1 : "") + (x.TryGetValue("country", out pa) ? " (" + pa + ")" : ""));
                            }
                            if (lb.Items.Count == 0) lb.Items.Add("No encontré esa ciudad. Probá con otro nombre.");
                        }));
                    }
                } catch { try { w.BeginInvoke((Action)(() => { lb.Items.Clear(); lb.Items.Add("Sin conexión a internet."); })); } catch { } }
            });
        };
        lb.SelectedIndexChanged += (s, e) => { ok.Enabled = lb.SelectedIndex >= 0 && lb.SelectedIndex < res.Count; ok.Invalidate(); };
        lb.DoubleClick += (s, e) => { if (ok.Enabled) { elegida = res[lb.SelectedIndex]; w.Close(); } };
        ok.Click += (s, e) => { if (ok.Enabled) { elegida = res[lb.SelectedIndex]; w.Close(); } };
        no.Click += (s, e) => w.Close();
        w.ShowDialog(duenio); t.Dispose(); w.Dispose();
        return elegida;
    }

    static bool Abrir(string u) { try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); return true; } catch { return false; } }

    void Donaciones() {
        var w = new Form { Text = "Donar a Radar PC", StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                           MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = cFondo, ForeColor = cTxt, Font = new Font("Segoe UI", 10f),
                           ClientSize = new Size(420, 210), AutoScaleMode = AutoScaleMode.Dpi };
        w.HandleCreated += (s, e) => Dwm.Estilo(w.Handle, !claro, efecto, false);
        w.Controls.Add(new Label { Text = "¡Gracias por apoyar el proyecto!", Font = new Font("Segoe UI Semibold", 13f), AutoSize = true, Location = new Point(22, 18) });
        var f = new VPanel { Location = new Point(22, 60), Size = new Size(376, 54), BackColor = cPanel };
        f.Controls.Add(new Label { Text = "Alias de Mercado Pago", ForeColor = cGris, Font = fA, AutoSize = true, Location = new Point(12, 6) });
        f.Controls.Add(new Label { Text = "ricardorueda2025", Font = new Font("Segoe UI Semibold", 10.5f), AutoSize = true, Location = new Point(12, 24) });
        var bc = new Button { Text = "Copiar", Width = 76, Height = 30, Location = new Point(290, 12), FlatStyle = FlatStyle.Flat, ForeColor = cAcento, Cursor = Cursors.Hand };
        bc.FlatAppearance.BorderColor = cAcento;
        bc.Click += (s, e) => { try { Clipboard.SetText("ricardorueda2025"); bc.Text = "¡Listo!"; } catch { } };
        f.Controls.Add(bc); w.Controls.Add(f);
        var caf = new Button { Text = "Invitame un Cafecito  ↗", Location = new Point(22, 124), Size = new Size(376, 42), FlatStyle = FlatStyle.Flat, BackColor = cAcento,
                               ForeColor = claro ? Color.White : Color.Black, Font = new Font("Segoe UI Semibold", 10f), Cursor = Cursors.Hand };
        caf.FlatAppearance.BorderSize = 0;
        caf.Click += (s, e) => Abrir("https://cafecito.app/nenelinux");
        w.Controls.Add(caf);
        w.ShowDialog(this); w.Dispose();
    }

    // ---------------------------------------------------------------- guardar
    bool Guardar() {
        try {
            string temaAntes = cfg.S("tema");
            var cambios = new Dictionary<string, object>();
            foreach (var f in campos) foreach (var kv in f()) cambios[kv.Key] = kv.Value;
            // Elegir una posición (o monitor) olvida el lugar donde se había arrastrado el panel
            if ((cambios.ContainsKey("posicion") && Convert.ToString(cambios["posicion"]) != cfg.S("posicion")) ||
                (cambios.ContainsKey("monitor_index") && Convert.ToString(cambios["monitor_index"]) != Convert.ToString(cfg.Crudo("monitor_index")))) { cambios["x"] = null; cambios["y"] = null; }
            cfg.SetVarios(cambios);
            Inicio.Aplicar(cfg.B("iniciar_con_windows"));
            if (alGuardar != null) alGuardar();
            return Convert.ToString(cambios.ContainsKey("tema") ? cambios["tema"] : temaAntes) != temaAntes
                || Convert.ToString(cambios.ContainsKey("efecto_ventana") ? cambios["efecto_ventana"] : efecto) != efecto;
        } catch (Exception e) { Log.Error("guardar: " + e); MessageBox.Show(this, "No se pudo guardar: " + e.Message, "Radar PC"); return false; }
    }
}

public static class Inicio {
    public static void Aplicar(bool on) {
        try {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) {
                if (on) k.SetValue("RadarPC", "\"" + Application.ExecutablePath + "\"");
                else if (k.GetValue("RadarPC") != null) k.DeleteValue("RadarPC");
            }
        } catch (Exception e) { Log.Error("inicio con Windows: " + e.Message); }
    }
}
