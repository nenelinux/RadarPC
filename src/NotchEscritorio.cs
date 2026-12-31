// Radar PC — notch de escritorio (fuera de juegos): barra chiquita arriba que se despliega al pasar el mouse
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public partial class NotchEscritorio : Form {
    // ---------------------------------------------------------------- ventana en capas (transparencia por píxel)
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT pos, ref SZ size, IntPtr src, ref PT srcPos, int key, ref BLEND bl, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PT p);
    [StructLayout(LayoutKind.Sequential)] struct PT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct SZ { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }

    protected override CreateParams CreateParams {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80 | 0x8000000 | 0x8; return cp; }   // capas, herramienta, sin activar, siempre encima
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    // ---------------------------------------------------------------- estado
    Config cfg; Action abrirConfig, menuAudio;
    // Ancho de la barra chica: más ancha si muestra hora + temperaturas
    // Ancho objetivo de la barra chica según lo que se muestra (clima, red, temps). Al cambiar, el ancho real (CW) se anima con un pequeño rebote.
    float CWObjetivo { get { int n = (VerHora ? 1 : 0) + (VerClima ? 1 : 0) + (MostrarRed ? 2 : 0) + (MostrarTemps ? 2 : 0); int sep = (MostrarRed && VerClima ? 1 : 0) + (MostrarTemps && (MostrarRed || VerClima) ? 1 : 0); return Math.Max(360, 330 + n * 30 + sep * 16 + (ApagarActivo ? 104 : 0)); } }
    bool ApagarActivo { get { return apagarCuando != null; } }
    float cwMostrado = -1, cwVel; Timer tCw; DateTime cwTick;
    float CW { get { return cwMostrado > 0 ? cwMostrado : CWObjetivo; } }
    bool VerHora { get { return !cfg.Has("notch_hora") || cfg.B("notch_hora"); } }
    bool VerClima { get { return (!cfg.Has("notch_clima") || cfg.B("notch_clima")) && Clima.Actual != null; } }
    bool VerTemps { get { return cfg.Has("notch_temps") && cfg.B("notch_temps"); } }
    // Modo adaptativo: la barra chica muestra clima + velocidad de red siempre, y agrega CPU/GPU solo cuando
    // el panel grande queda tapado por una ventana (y no estás jugando). Al verse de nuevo el panel, las temps se van.
    bool Adaptativo { get { return !cfg.Has("notch_adaptativo") || cfg.B("notch_adaptativo"); } }
    bool MostrarRed { get { return Adaptativo; } }
    bool MostrarTemps { get { return Adaptativo ? (PanelTapado && !enJuego) : VerTemps; } }
    public static double TempCpu = -1, TempGpu = -1, RedBajada = -1, RedSubida = -1;
    public static bool PanelTapado = false;
    const float CH = 36, EW = 780, EH = 382, OREJA = 12;   // tamaños en px lógicos (colapsado, expandido, curvita de arriba)
    const float AltoLetra = 54;   // alto extra de la barra chica cuando muestra la letra de la canción (dos líneas)
    float letraK, letraObj; string letraActual = "", letraSaliente = ""; DateTime letraCambio = DateTime.MinValue, letraTick = DateTime.UtcNow; Timer tLetra;
    bool LetraActiva {
        get {
            if (cfg == null || !cfg.B("musica_letra") || (cfg.Has("musica_letra_notch") && !cfg.B("musica_letra_notch"))) return false;
            if (t > 0.03f || modoAviso || enJuego || !Habilitado) return false;   // solo con la barra chica (aunque esté escondido, para poder reaparecer)
            try { if (Monitor().Bounds.Contains(Cursor.Position)) return false; } catch { return false; }   // solo en el monitor que NO estás usando
            var md = Media.Actual;
            if (md == null || !md.Sonando || string.IsNullOrEmpty(md.Titulo) || Media.EsDeNavegador(md)) return false;   // solo desde un reproductor
            var l = Media.LineasLetra(md.Pos);
            return l != null && l.Length > 0 && !string.IsNullOrEmpty(l[0]);
        }
    }
    float t = 0, tObjetivo = 0; DateTime ultimoTick = DateTime.UtcNow, fuera = DateTime.MinValue;
    string pestana = "inicio"; bool fijado = false;
    Timer tAnim, tMouse; float esc = 1f; float dpiF = 1f;
    // Escala del notch adaptada al monitor: por defecto se limita a una fracción del ancho/alto de la pantalla,
    // así en monitores chicos (14", baja resolución) no se ve enorme. Se recalcula solo al cambiar de monitor.
    float EscalaMonitor(Screen m) {
        try {
            if (cfg != null && cfg.Has("notch_auto_escala") && !cfg.B("notch_auto_escala")) return dpiF;   // auto activado por defecto
            var b = m.Bounds;
            float baseW = EW + OREJA * 2, baseH = EH + SOM;
            float tope = Math.Min(b.Width * 0.42f / baseW, b.Height * 0.55f / baseH);   // el notch expandido no pasa ~42% del ancho ni ~55% del alto
            return Math.Max(Math.Min(dpiF, tope), dpiF * 0.55f);                        // ni más grande que lo natural (DPI), ni menos del 55%
        } catch { return dpiF; }
    }
    List<KeyValuePair<RectangleF, string>> zonas = new List<KeyValuePair<RectangleF, string>>();
    RectangleF zonaVolumen = RectangleF.Empty;
    RectangleF zonaProgreso = RectangleF.Empty; bool seekArr; double seekSeg, seekDur;
    bool? aleatorioLocal; string aleatorioCancion = "";   // el shuffle a veces no reporta estado; recordamos lo que elegiste por canción
    DashPanel iconos = new DashPanel();   // reutiliza los íconos del clima del panel
    float[] barras = new float[4];
    // Datos de audio guardados (preguntarle a Windows en cada cuadro hacía lenta la animación)
    int volC = -1; bool mudoC; string salidaC = ""; DateTime audioLeido = DateTime.MinValue;
    static readonly Random azar = new Random();
    string fuenteIconos = "Segoe MDL2 Assets";
    Color cFondo = Color.FromArgb(255, 0, 0, 0), cajaBase = Color.FromArgb(255, 24, 24, 27), caja2Base = Color.FromArgb(255, 36, 36, 40), cGris = Color.FromArgb(160, 164, 172), cRojo = Color.FromArgb(235, 60, 60);

    public NotchEscritorio(Config c, Action abrirConfig, Action menuAudio) {
        cfg = c; this.abrirConfig = abrirConfig; this.menuAudio = menuAudio;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true;
        Text = "Radar PC — Notch";
        using (var fc = new System.Drawing.Text.InstalledFontCollection())
            if (fc.Families.Any(f => f.Name == "Segoe Fluent Icons")) fuenteIconos = "Segoe Fluent Icons";
        tAnim = new Timer { Interval = 10 }; tAnim.Tick += (s, e) => Animar();
        tColor = new Timer { Interval = 40 }; tColor.Tick += (s, e) => {
            bool ne = (pestana == "notificaciones" && t >= 1 && !modoAviso && (DateTime.UtcNow - notiEntrada).TotalSeconds < 0.8) || (copEditId != null && (DateTime.UtcNow - copEditDesde).TotalSeconds < 0.35);
            bool lluvia = pestana == "clima" && t >= 1 && tabK >= 1 && !modoAviso && climaK > 0.4f && ClimaFondoAnim && ClimaPrecipita;
            bool revel = pestana == "clima" && t >= 1 && tabK >= 1 && !modoAviso && ClimaRevelando;
            // Clima a ~60fps mientras hay revelado o lluvia; el resto del tiempo a 40fps para no gastar CPU.
            int ivq = (lluvia || revel) ? 16 : 40; if (tColor.Interval != ivq) tColor.Interval = ivq;
            if (ne || lluvia || revel) marcoSucio = true;
            bool otros = (t > 0.02f && ColorAnimOn && !modoAviso && AccentEnTransicion) || (modoAviso && avisoMusica && (DateTime.UtcNow - likeDesde).TotalMilliseconds < 520) || (pestana == "inicio" && t >= 1 && !modoAviso && (DateTime.UtcNow - likeDesde).TotalMilliseconds < 520);
            // Durante el revelado tAnim ya repinta a ritmo del refresco: no pintar también acá (evita doble trabajo).
            if (Visible && (ne || lluvia || revel || otros) && !(tAnim.Enabled && (revel || otros) && !ne && !lluvia)) Pintar();
        }; tColor.Start();
        // Arrastrar archivos hasta el notch abre un notch chico con lo que se puede hacer con ellos
        AllowDrop = true;
        DragEnter += (s, e) => { if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effect = DragDropEffects.Copy; EmpezarArrastre(e.Data.GetData(DataFormats.FileDrop) as string[]); } else e.Effect = DragDropEffects.None; };
        DragOver += (s, e) => { if (!arrastrando) return; e.Effect = DragDropEffects.Copy; var pc = PointToClient(new Point(e.X, e.Y)); string z = ZonaEn(new PointF(pc.X / esc, pc.Y / esc)); if (z != arrHover) { arrHover = z; Pintar(); } avisoHasta = DateTime.UtcNow.AddSeconds(30); };
        DragLeave += (s, e) => { if (arrastrando) { arrHover = null; avisoHasta = DateTime.UtcNow.AddMilliseconds(500); Pintar(); } };
        DragDrop += (s, e) => {
            var pc = PointToClient(new Point(e.X, e.Y)); string z = ZonaEn(new PointF(pc.X / esc, pc.Y / esc));
            var farr = e.Data.GetData(DataFormats.FileDrop) as string[];
            arrastrando = false; arrHover = null;
            try { BeginInvoke((Action)(() => AccionArrastre(z, farr))); } catch { AccionArrastre(z, farr); }
        };
        tMouse = new Timer { Interval = 60 }; tMouse.Tick += (s, e) => RevisarMouse();
        tCw = new Timer { Interval = 16 }; tCw.Tick += (s, e) => AnimarCw();
        tLetra = new Timer { Interval = 16 }; tLetra.Tick += (s, e) => AnimarLetra();
        MouseClick += Clic; MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) Arrastre(e); };
        MouseMove += (s, e) => { if (e.Button == MouseButtons.Left) Arrastre(e); else Encima(e); };
        MouseWheel += (s, e) => { if (t >= 1 && pestana == "copiados") { copPag = Math.Max(0, copPag + (e.Delta < 0 ? 1 : -1)); ruedaCop = DateTime.UtcNow; Pintar(); } };
        MouseLeave += (s, e) => { OcultarVistaPrevia(); if (hoverZ != null) { hoverViejoR = hoverR; hoverViejoK = hoverK; hoverViejoEsTab = hoverEsTab; hoverZ = null; hoverK = 0; Cursor = Cursors.Default; tHover.Start(); } };
        MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && hoverZ != null && t >= 1) { pressR = hoverR; pressK = 1; pressEsTab = hoverEsTab; tHover.Start(); } };
        // Barra de brillo de Casa: se toca o se arrastra; el comando se manda cada tanto y al soltar
        MouseDown += (s, e) => {
            if (e.Button != MouseButtons.Left || t < 1 || modoAviso || tabK < 1 || pestana != "casa") return;
            var p = new PointF(e.X / esc, e.Y / esc);
            foreach (var b in barrasCasa) { var r = b.Key; if (p.X >= r.Left - 6 && p.X <= r.Right + 6 && p.Y >= r.Top - 10 && p.Y <= r.Bottom + 10) { barraArr = b.Value; rectArr = r; MoverBarra(p, false); return; } }
        };
        MouseUp += (s, e) => { if (barraArr != null) { MoverBarra(new PointF(e.X / esc, e.Y / esc), true); barraArr = null; } };
        MouseUp += (s, e) => { if (seekArr) SoltarSeek(); };
        // Arrastrar archivos de la Bandeja hacia afuera (Explorer, Claude, cualquier ventana)
        MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && t >= 1 && tabK >= 1 && !modoAviso && pestana == "bandeja") PrepararArrastreBandeja(e); };
        MouseMove += (s, e) => { if (e.Button == MouseButtons.Left && bandDragId != null) PosibleArrastreBandeja(e); };
        MouseUp += (s, e) => { bandDragId = null; };
        tHover = new Timer { Interval = 15 }; tHover.Tick += (s, e) => AnimarHover();
        tTab = new Timer { Interval = 10 }; tTab.Tick += (s, e) => {
            tabK = Math.Min(1f, (float)(DateTime.UtcNow - tabInicio).TotalSeconds / 0.34f);
            if (tabK >= 1) FinPill();
            if (!tAnim.Enabled) Pintar();   // si tAnim corre, él ya repinta: evitamos doble render por cuadro
        };
        HandleCreated += (s, e) => { using (var g = CreateGraphics()) dpiF = g.DpiX / 96f; esc = dpiF; };
    }
    public void SetConfig(Config c) { cfg = c; ActualizarTema(); }

    // ---------------------------------------------------------------- mostrar / ocultar
    public bool Habilitado { get { return !cfg.Has("notch_escritorio") || cfg.B("notch_escritorio"); } }
    // Escondido = invisible pero atento al borde de arriba (ventanas maximizadas o en pantalla completa que no son juegos)
    bool escondido = false, enJuego = false;
    public void Actualizar(bool juegoOPantallaCompleta) { Actualizar(juegoOPantallaCompleta, false); }
    public void Actualizar(bool juego, bool pantallaCompleta) {
        enJuego = juego;
        if (SoloLetra) {
            if (!Habilitado || juego) { if (Visible) { Hide(); } tMouse.Stop(); return; }
            tMouse.Start(); return;   // la visibilidad la maneja RevisarSoloLetra()
        }
        if (!Habilitado || juego) {
            escondido = false;
            if (Visible) { Hide(); tAnim.Stop(); t = 0; tObjetivo = 0; }
            tMouse.Stop(); return;
        }
        tMouse.Start();
        pcUlt = pantallaCompleta;
        bool maxim = TapaNotch(Monitor());
        bool abierto = t > 0 || tObjetivo > 0 || fijado;
        escondido = (pantallaCompleta || maxim) && !abierto;
        if (escondido) { if (Visible && visObj == 1) OcultarSuave(); return; }
        if (!Visible) MostrarSuave();
        else if (visObj == 0) MostrarSuave();
        else if (t == 0 && tObjetivo == 0) Pintar();   // refrescar hora, clima, portada
    }
    bool pcUlt; DateTime debajoLeido = DateTime.MinValue;
    // ¿Hay alguna ventana (maximizada o no) ocupando el lugar del notch?
    bool VentanaDebajo(Screen s) {
        if (cfg.Has("notch_ocultar_maximizada") && !cfg.B("notch_ocultar_maximizada")) return false;
        var m = s.Bounds; int w = (int)((CW + 30) * esc), h = (int)((CH + 4) * esc);
        return Debajo.Hay(new Rectangle(m.Left + (m.Width - w) / 2, m.Top, w, h), IsHandleCreated ? Handle : IntPtr.Zero);
    }
    // ¿Debe esconderse el notch en este monitor? Si hay una canción con letra mostrándose en el
    // monitor que NO estás usando, solo se esconde con una ventana MAXIMIZADA (pasa por encima de ventanas normales).
    bool TapaNotch(Screen s) {
        if (LetraActiva) return Debajo.HayMaximizada(s.Bounds, IsHandleCreated ? Handle : IntPtr.Zero);
        return VentanaDebajo(s);
    }
    // ---- aparecer / desaparecer suave (sube y se funde cuando una ventana pasa por debajo)
    float vis = 1, visObj = 1; bool suave; Timer tVis; DateTime visTick;
    void IniciarVis() {
        if (tVis == null) { tVis = new Timer { Interval = 15 }; tVis.Tick += (s, e) => {
            var ah = DateTime.UtcNow; float dt = (float)(ah - visTick).TotalSeconds; visTick = ah;
            float v = dt / (visObj > vis ? 0.32f : 0.24f);
            vis = visObj > vis ? Math.Min(1, vis + v) : Math.Max(0, vis - v);
            if (vis == 0 && visObj == 0) { tVis.Stop(); Hide(); return; }
            Pintar();
            if (vis == visObj) tVis.Stop();
        }; }
        visTick = DateTime.UtcNow; tVis.Start();
    }
    void OcultarSuave() { if (!Visible) return; visObj = 0; IniciarVis(); }
    void MostrarSuave() {
        if (IsDisposed || Disposing) return;
        visObj = 1;
        if (!Visible) { vis = 0; suave = true; Show(); suave = false; }
        IniciarVis();
    }
    protected override void OnVisibleChanged(EventArgs e) {
        base.OnVisibleChanged(e);
        if (Visible && !suave) { vis = visObj = 1; if (tVis != null) tVis.Stop(); }
    }
    Screen monActual;
    // Con "Todos los monitores" hay un notch por pantalla: cada uno queda fijo en la suya
    public int MonitorFijo = -9; public bool Secundario, SoloLetra; DateTime encimaDesde = DateTime.MinValue; bool revelado; DateTime reveladoFuera = DateTime.MinValue;
    public Screen MonitorActual() { try { return Monitor(); } catch { return Screen.PrimaryScreen; } }
    // Lleva el notch a ese monitor para mostrar un aviso ahí. False si está fijo en otro o abierto en otro
    public bool PasarA(Screen s) {
        if (s == null) return false;
        if (MonitorActual().DeviceName == s.DeviceName) return true;
        if (MonitorFijo >= 0 || !SigueMouse() || (t > 0 && !modoAviso)) return false;
        monActual = s; esc = EscalaMonitor(s); return true;
    }
    Screen Monitor() {
        var ps = Screen.AllScreens;
        if (MonitorFijo >= 0) return MonitorFijo < ps.Length ? ps[MonitorFijo] : Screen.PrimaryScreen;
        int i = cfg.Has("notch_monitor") ? cfg.I("notch_monitor") : -2;
        if (i == -3) i = -1;
        if (i == -2) {
            // Sigue al mouse: RevisarMouse elige el monitor (y lo muda a uno libre si el del cursor está tapado).
            if (monActual == null) monActual = Screen.FromPoint(Cursor.Position);
            return monActual;
        }
        return i >= 0 && i < ps.Length ? ps[i] : Screen.PrimaryScreen;
    }

    // ---------------------------------------------------------------- mouse
    // Abrir con el atajo de teclado: queda abierto hasta que el mouse entre y vuelva a salir (o 8 segundos)
    bool porAtajo; DateTime atajoHasta;
    public void AbrirPorAtajo() {
        if (!Habilitado || enJuego) return;
        porAtajo = true; atajoHasta = DateTime.UtcNow.AddSeconds(8);
        if (!Visible) Show();
        tMouse.Start(); tObjetivo = 1; IniciarAnim();
    }
    // Abre el notch en la solapa Inicio con la barra de búsqueda lista para escribir (atajo Alt+Espacio)
    public void AbrirBusquedaInicio() {
        if (!Habilitado || enJuego) return;
        // Interruptor: si ya está abierto en Inicio buscando, se cierra
        if (t > 0 && tObjetivo > 0 && !modoAviso && pestana == "inicio" && buscArch) { CerrarBuscador(); porAtajo = false; fijado = false; pendienteBuscar = false; tObjetivo = 0; IniciarAnim(); return; }
        if (modoAviso) { modoAviso = false; avisoMusica = false; arrastrando = false; avisoBoton = null; avisoAccion = null; }
        if (buscando || buscArch) CerrarBuscador();
        porAtajo = true; atajoHasta = DateTime.UtcNow.AddSeconds(12);
        if (!Visible) Show();
        tMouse.Start();
        if (t >= 1) { CambiarPestana("inicio"); AlternarBuscarArch(); }
        else { pestana = "inicio"; ActualizarGrande(); pendienteBuscar = true; tObjetivo = 1; IniciarAnim(); }
    }
    // Abre el notch directamente en la solapa Copiados (atajo Alt+S)
    public void AbrirPortapapeles() {
        if (!Habilitado || enJuego) return;
        // Alt+S es interruptor: si ya está abierto en Copiados, se cierra
        if (t > 0 && tObjetivo > 0 && !modoAviso && pestana == "copiados") { if (buscando) CerrarBuscador(); porAtajo = false; fijado = false; pendienteLupa = false; tObjetivo = 0; IniciarAnim(); return; }
        if (modoAviso) { modoAviso = false; avisoMusica = false; arrastrando = false; avisoBoton = null; avisoAccion = null; }   // descartar una notificación abierta
        if (buscando || buscArch) CerrarBuscador();
        porAtajo = true; atajoHasta = DateTime.UtcNow.AddSeconds(10);
        if (!Visible) Show();
        tMouse.Start();
        copSel = 0;   // Alt+S preselecciona el primer ítem para navegar con las flechas (tipo Ditto)
        if (t >= 1) { CambiarPestana("copiados"); if (!buscando) AlternarBuscador(); }   // abre la lupa y enfoca el buscador
        else { pestana = "copiados"; ActualizarGrande(); pendienteLupa = true; tObjetivo = 1; IniciarAnim(); }
    }
    // Abre el notch directamente en una solapa (lo usa la píldora de actividad)
    public void AbrirEn(string tab) {
        if (!Habilitado || enJuego) return;
        if (modoAviso) { modoAviso = false; avisoMusica = false; arrastrando = false; avisoBoton = null; avisoAccion = null; }
        if (buscando || buscArch) CerrarBuscador();
        porAtajo = true; atajoHasta = DateTime.UtcNow.AddSeconds(10);
        if (!Visible) Show();
        tMouse.Start();
        if (t >= 1) CambiarPestana(tab);
        else { pestana = tab; ActualizarGrande(); tObjetivo = 1; IniciarAnim(); }
    }
    // Rectángulo (en pantalla) de la barra chica del notch, para anclar la píldora de actividad a su costado
    public Rectangle BarraColapsadaRect() {
        try {
            if (!Habilitado || enJuego || escondido) return Rectangle.Empty;
            var m = Monitor().Bounds;
            int w = (int)((CW + OREJA * 2) * esc), h = (int)(CH * esc);
            int x = m.Left + (m.Width - w) / 2, y = m.Top + (int)(MargenIsla * esc);
            return new Rectangle(x, y, w, h);
        } catch { return Rectangle.Empty; }
    }
    bool SigueMouse() { return !cfg.Has("notch_monitor") || cfg.I("notch_monitor") == -2; }
    // Busca un monitor cuyo lugar del notch no esté tapado por una ventana (distinto de "evitar"). null si no hay.
    Screen MonitorLibre(Screen evitar) {
        foreach (var sc in Screen.AllScreens) {
            if (evitar != null && sc.DeviceName == evitar.DeviceName) continue;
            try { if (!VentanaDebajo(sc)) return sc; } catch { }
        }
        return null;
    }
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    bool vigilaCop, clicAntes;
    // Portapapeles abierto (Alt+S): un clic afuera o Esc lo cierran. Se miran las teclas y no el foco, porque el foco rebota al venir del atajo
    bool CerrarCopiadosAfuera(bool dentro) {
        if (t < 1 || tObjetivo != 1 || modoAviso || pestana != "copiados" || copEditId != null) { vigilaCop = false; return false; }   // editando un texto no se cierra: se perdería lo escrito
        int b1 = GetAsyncKeyState(1), b2 = GetAsyncKeyState(2), es = GetAsyncKeyState(0x1B);   // bit alto: apretado ahora; bit bajo: se apretó desde la última vez
        bool abajo = b1 < 0 || b2 < 0, clic = (abajo && !clicAntes) || (!abajo && ((b1 | b2) & 1) != 0); clicAntes = abajo;
        if (!vigilaCop) { vigilaCop = true; return false; }   // recién abierto: lo apretado antes no cuenta
        if (!(es < 0 || (es & 1) != 0) && !(clic && !dentro && !fijado)) return false;   // fijado con el alfiler, solo lo cierra Esc
        vigilaCop = false; if (buscando) CerrarBuscador(); CerrarAnimado(); return true;
    }
    void RevisarMouse() {
        if (IsDisposed || Disposing) { if (tMouse != null) tMouse.Stop(); return; }
        if (SoloLetra) { RevisarSoloLetra(); return; }
        PT p; GetCursorPos(out p);
        // Notificaciones de Windows
        if ((DateTime.UtcNow - avisoLeido).TotalMilliseconds > 400) { avisoLeido = DateTime.UtcNow; RevisarAvisos(); RevisarCancion(); }
        // Cerrado: elegir monitor y esconder/mudar según haya ventanas tapando
        if (t == 0 && tObjetivo == 0 && !fijado && Habilitado && !enJuego && (DateTime.UtcNow - debajoLeido).TotalMilliseconds > 300) {
            debajoLeido = DateTime.UtcNow;
            if (SigueMouse()) {
                var cur = Screen.FromPoint(Cursor.Position);
                bool curTapa = VentanaDebajo(cur) || pcUlt;
                // Si el monitor del mouse está tapado, mudarse a otro monitor libre; si no hay, esconderse.
                Screen destino = !curTapa ? cur : MonitorLibre(cur);
                if (destino == null) {
                    monActual = cur;
                    if (Visible && visObj == 1 && !revelado) { escondido = true; OcultarSuave(); return; }
                } else {
                    bool cambio = monActual == null || monActual.DeviceName != destino.DeviceName;
                    monActual = destino;
                    if (escondido) { escondido = false; MostrarSuave(); }
                    else if (cambio) Pintar();
                }
            } else {
                bool tapa = TapaNotch(Monitor()) || pcUlt;
                if (tapa && Visible && visObj == 1 && !revelado) { escondido = true; OcultarSuave(); return; }
                if (!tapa && escondido) { escondido = false; MostrarSuave(); }
            }
        }
        var mon = Monitor(); esc = EscalaMonitor(mon); var m = mon.Bounds;
        float w = Ancho() * esc, h = Alto() * esc, x = m.Left + (m.Width - w) / 2f;
        bool dentro = Visible && p.x >= x - 4 && p.x <= x + w + 4 && p.y >= m.Top && p.y <= m.Top + h + 6;
        if (!Visible) {
            // Escondido: si el mouse llega al borde de arriba (zona del centro), aparece y se abre entero
            bool arriba = p.y <= m.Top + 1 && p.x >= m.Left + m.Width * 0.25 && p.x <= m.Left + m.Width * 0.75;
            // Primero aparece solo la barrita; se despliega si el mouse se queda encima (igual que siempre)
            if (escondido && arriba) { escondido = false; revelado = true; reveladoFuera = DateTime.MinValue; encimaDesde = DateTime.UtcNow; t = 0; MostrarSuave(); }
            return;
        }
        if (modoAviso) {
            if (avisoContador && contAlCero != null) return;   // la cuenta regresiva termina sola: ni el mouse ni el vencimiento del aviso la pueden cortar
            if (dentro) avisoHasta = DateTime.UtcNow.AddSeconds(avisoCaptura ? 5 : 2);
            if (tObjetivo == 1 && DateTime.UtcNow > avisoHasta) { tObjetivo = 0; IniciarAnim(); }
            if (t == 1) Pintar();
            return;
        }
        // Tocar el borde de arriba también lo abre (aunque el mouse no esté justo sobre la barra)
        bool borde0 = p.y <= m.Top + 1 && p.x >= m.Left + m.Width * 0.3 && p.x <= m.Left + m.Width * 0.7;
        // Barrita que apareció por tocar el borde: si el mouse se va sin abrirla, se vuelve a esconder
        if (revelado && t == 0 && tObjetivo == 0) {
            if (dentro || borde0) reveladoFuera = DateTime.MinValue;
            else if (reveladoFuera == DateTime.MinValue) reveladoFuera = DateTime.UtcNow;
            else if ((DateTime.UtcNow - reveladoFuera).TotalMilliseconds > 700) { revelado = false; debajoLeido = DateTime.MinValue; }
        } else if (revelado && t > 0) reveladoFuera = DateTime.MinValue;
        bool borde = p.y <= m.Top + 1 && p.x >= m.Left + m.Width * 0.3 && p.x <= m.Left + m.Width * 0.7;
        // Se despliega recién después de dejar el mouse un rato encima: así se pueden mirar las temperaturas sin abrirlo
        if ((dentro || borde) && tObjetivo == 0) {
            if (visObj == 0) MostrarSuave();   // si estaba escondido, primero aparece la barrita
            if (encimaDesde == DateTime.MinValue) encimaDesde = DateTime.UtcNow;
            int ret = cfg.Has("notch_retardo_ms") ? cfg.I("notch_retardo_ms") : 1000;
            if ((DateTime.UtcNow - encimaDesde).TotalMilliseconds >= ret) { encimaDesde = DateTime.MinValue; tObjetivo = 1; IniciarAnim(); }
        } else if (!dentro && !borde) encimaDesde = DateTime.MinValue;
        if (CerrarCopiadosAfuera(dentro || SobrePopup(p))) return;
        if (porAtajo) { if (dentro || DateTime.UtcNow > atajoHasta) porAtajo = false; else { fuera = DateTime.MinValue; return; } }
        if (dentro || fijado || buscando || copEditId != null || SobrePopup(p) || (pestana == "copiados" && (DateTime.UtcNow - ruedaCop).TotalMilliseconds < 1300)) fuera = DateTime.MinValue;
        else if (tObjetivo == 1) {
            if (fuera == DateTime.MinValue) fuera = DateTime.UtcNow;
            else if ((DateTime.UtcNow - fuera).TotalMilliseconds > 450) { tObjetivo = 0; IniciarAnim(); }
        }
        if (Visible && t == 1 && pestana == "casa") Casa.Actualizar();
        RevisarRetardoPrevia();
        RevisarCw();
        RevisarLetra();
        // Barritas de sonido y progreso de la canción
        if (Visible && (t == 0 || t == 1)) {
            float nivel = Audio.Nivel();
            if ((DateTime.UtcNow - audioLeido).TotalMilliseconds > 500) { audioLeido = DateTime.UtcNow; volC = Audio.Volumen(); mudoC = Audio.Silenciado(); salidaC = Audio.Actual(); }
            for (int i = 0; i < barras.Length; i++) {
                float obj = nivel <= 0.01f ? 0.12f : Math.Min(1f, nivel * (0.6f + (float)azar.NextDouble() * 0.9f));
                barras[i] += (obj - barras[i]) * 0.5f;
            }
            if (t == 1) { if ((DateTime.UtcNow - ultimoRepinte).TotalMilliseconds > 500) Pintar(); }
            else if (nivel > 0.01f || barras.Any(b => b > 0.13f)) Pintar();
        }
    }
    Bitmap cacheExp, cacheCol;
    void FinPill() {
        tTab.Stop(); pillSolo = false; if (tabViejo != null) tabViejo.Dispose(); if (tabNuevo != null) tabNuevo.Dispose(); tabViejo = tabNuevo = null; LiberarCacheCont();
        if (pestCache != null) { pestCache.Dispose(); pestCache = null; pestClave = null; }   // el caché de iconos se rearma en la próxima transición (siempre fresco)
        if (dViejo != null) dViejo.Dispose(); if (dNuevo != null) dNuevo.Dispose(); dViejo = dNuevo = null;
        if (!tAnim.Enabled) TimerFino(false);
    }
    void IniciarAnim() {
        ultimoTick = DateTime.UtcNow;
        // El contenido se dibuja una sola vez al empezar y durante la animación solo se mueve y se funde
        try {
            if (cacheExp != null) cacheExp.Dispose(); if (cacheCol != null) cacheCol.Dispose();
            // Al abrir de cero, el contenido se dibuja ya con el alto final de la solapa (si no, entraba con pocas filas y después saltaba)
            if (t < 1) { grandeObj = DebeSerGrande ? 1 : 0; grandeK = grandeObj; climaObj = (!modoAviso && pestana == "clima") ? 1 : 0; climaK = climaObj; }
            float WF = EWm + OREJA * 2, WC = CW + OREJA * 2, HF = EHm;
            cacheExp = new Bitmap((int)Math.Ceiling(WF * esc), (int)Math.Ceiling(HF * esc), PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(cacheExp)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.ScaleTransform(esc, esc); var z = new List<KeyValuePair<RectangleF, string>>(zonas); var zv = zonaVolumen; var zp = zonaProgreso; DibujarExpandido(g, WF, HF); zonas = z; zonaVolumen = zv; zonaProgreso = zp; }
            cacheCol = new Bitmap((int)Math.Ceiling(WC * esc), (int)Math.Ceiling(CH * esc), PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(cacheCol)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.ScaleTransform(esc, esc); DibujarColapsado(g, WC); }
            if (dExp != null) dExp.Dispose(); if (dCol != null) dCol.Dispose();
            dExp = new DibImg(cacheExp); dCol = new DibImg(cacheCol);
        } catch { cacheExp = null; cacheCol = null; dExp = dCol = null; }
        TimerFino(true);
        tAnim.Start();
    }
    static readonly ImageAttributes[] atribAlfa = new ImageAttributes[21];
    static ImageAttributes Alfa(float a) {
        int i = (int)Math.Round(Math.Max(0, Math.Min(1, a)) * 20);
        if (atribAlfa[i] == null) { var ia = new ImageAttributes(); ia.SetColorMatrix(new ColorMatrix { Matrix33 = i / 20f }); atribAlfa[i] = ia; }
        return atribAlfa[i];
    }
    // Pega una imagen guardada con transparencia, centrada y recortada al cuerpo del notch
    void PegarCache(Graphics g, Bitmap c, float W, float H, float alfa, float dy) {
        var st = g.Save(); g.ResetTransform(); SinAclarar(g);
        g.SetClip(new RectangleF(OREJA * esc, 0, (W - OREJA * 2) * esc, H * esc));
        float x = (W * esc - c.Width) / 2f;
        g.DrawImage(c, new Rectangle((int)x, (int)(dy * esc), c.Width, c.Height), 0, 0, c.Width, c.Height, GraphicsUnit.Pixel, Alfa(alfa));
        g.Restore(st);
    }
    void Animar() {
        var ahora = DateTime.UtcNow; float dt = (float)(ahora - ultimoTick).TotalSeconds; ultimoTick = ahora;
        if (dt > 0.05f) dt = 0.05f;   // limitar el paso: un cuadro lento no hace saltar la animación (se ve más fluida bajo carga)
        float vel = dt / (tObjetivo > t ? 0.42f : 0.30f);   // abrir con calma, cerrar un poco más rápido
        t = tObjetivo > t ? Math.Min(tObjetivo, t + vel) : Math.Max(tObjetivo, t - vel);
        // agrandado fluido (Copiados / búsqueda). Al abrir de cero, arranca ya en el tamaño que toca.
        grandeObj = DebeSerGrande ? 1 : 0;
        if (t < 1) grandeK = grandeObj;
        else { float vg = dt / 0.34f; grandeK = grandeObj > grandeK ? Math.Min(grandeObj, grandeK + vg) : Math.Max(grandeObj, grandeK - vg); }
        climaObj = (!modoAviso && pestana == "clima") ? 1 : 0;
        if (climaObj > 0.5f && !climaAbiertoAnt) climaRevDesde = DateTime.UtcNow;   // arranca el revelado de las tarjetas
        climaAbiertoAnt = climaObj > 0.5f;
        if (t < 1) climaK = climaObj;
        else { float vc = dt / 0.30f; climaK = climaObj > climaK ? Math.Min(climaObj, climaK + vc) : Math.Max(climaObj, climaK - vc); }
        // Durante el saludo de bienvenida, seguir repintando la escritura; al terminar, cerrar solo
        if (avisoSaludo && tObjetivo == 1 && DateTime.UtcNow > avisoHasta) tObjetivo = 0;
        if (tabK < 1) { tabK = Math.Min(1f, (float)(ahora - tabInicio).TotalSeconds / 0.34f); if (tabK >= 1) FinPill(); }
        bool saludoEscribiendo = avisoSaludo && tObjetivo == 1;
        Pintar();
        if (grandeK == grandeObj && climaK == climaObj) LiberarCacheCont();
        bool editAnim = copEditId != null && (DateTime.UtcNow - copEditDesde).TotalSeconds < 0.4;
        bool revelandoClima = pestana == "clima" && ClimaRevelando;   // el revelado se mueve a ritmo del refresco, no a 25fps
        if (t == tObjetivo && grandeK == grandeObj && climaK == climaObj && !saludoEscribiendo && !editAnim && !revelandoClima) {
            tAnim.Stop(); if (!tTab.Enabled) TimerFino(false);
            // Al cerrarse el notch, la caja fuerte se bloquea sola (hay que volver a poner el PIN)
            if (t == 0 && (buscando || buscArch)) CerrarBuscador();
            if (t == 0) OcultarCmd();
            if (t >= 1 && pendienteBuscar) { pendienteBuscar = false; try { AlternarBuscarArch(); } catch { } }   // enfocar la búsqueda al terminar de abrir (Alt+Espacio)
            if (t >= 1 && pendienteLupa) { pendienteLupa = false; try { if (!buscando && pestana == "copiados") AlternarBuscador(); } catch { } }   // enfocar la lupa al abrir Copiados (Alt+S)
            // Si se abrió desde el borde sobre una ventana maximizada o en pantalla completa, al cerrarse vuelve a esconderse
            if (t == 0 && contCerrando) {
                contCerrando = false; avisoContador = false; modoAviso = false;
                escondido = true; if (Visible) OcultarSuave();   // el notch se oculta al empezar a grabar
                DispararContador();
            }
            if (t == 0 && modoAviso) { modoAviso = false; avisoMusica = false; arrastrando = false; avisoSaludo = false; avisoContador = false; avisoCaptura = false; avisoDelay = false; avisoGrab = false; delayCap = null; avisoBoton = null; avisoAccion = null; IniciarAnim(); tAnim.Stop(); }
            if (t == 0 && !fijado && Habilitado && !enJuego && (Win.FullscreenState(Handle) == 1 || VentanaDebajo(Monitor())))
                { escondido = true; revelado = false; OcultarSuave(); }
        }
    }
    static float Suave(float x) { return 1 - (float)Math.Pow(1 - x, 3); }
    static float SuaveIO(float x) { x = Math.Max(0, Math.Min(1, x)); return x * x * x * (x * (x * 6 - 15) + 10); }   // ease-in-out (smootherstep): entra y sale suave, sin arranque brusco
    // Curvas: al abrir, un rebote chiquito al final (como un resorte); al cerrar, entra y sale suave
    static float Resorte(float x) { x = Math.Max(0, Math.Min(1, x)); const float c1 = 1.15f, c3 = c1 + 1; return 1 + c3 * (float)Math.Pow(x - 1, 3) + c1 * (float)Math.Pow(x - 1, 2); }
    static float EntraSale(float x) { x = Math.Max(0, Math.Min(1, x)); return x < 0.5f ? 4 * x * x * x : 1 - (float)Math.Pow(-2 * x + 2, 3) / 2; }
    float Curva(float x) { return tObjetivo >= 0.5f ? Resorte(x) : EntraSale(x); }
    // Primero se ensancha y después baja (y al cerrar, al revés)
    float KAncho() { return Curva(Math.Min(1f, t * 1.3f)); }
    float KAlto() { return Curva(Math.Max(0f, (t - 0.12f) / 0.88f)); }
    // Tamaño desplegado: el normal o el del aviso (notificaciones de Windows)
    const float AW = 466, AH = 74;
    float EWm { get { return modoAviso ? (avisoContador ? 360 : avisoDelay ? 420 : avisoGrab ? 470 : avisoCaptura ? 560 : avisoSaludo ? 300 : avisoMusica ? 620 : arrastrando ? 620 : AW) : EW; } }
    bool buscando; string busqueda = ""; BuscadorNotch buscForm;
    bool buscArch; string busqArch = ""; List<string> archRes = new List<string>(); int archGen; int archPag; bool pendienteBuscar; bool pendienteLupa;
    float grandeK, grandeObj;   // 0 normal, 1 agrandado (Copiados o búsqueda); se anima para que crezca fluido
    float climaK, climaObj;     // 0 normal, 1 alto de la solapa Clima; se anima igual que grandeK para que la transición sea fluida
    DateTime climaRevDesde = DateTime.MinValue; bool climaAbiertoAnt;   // revelado de las tarjetas del clima al abrir la solapa
    const float ClimaRevDur = 0.9f;
    // Progreso 0→1 (suave) del revelado de las tarjetas del clima; 1 cuando ya terminó
    internal float ClimaAp { get { if (pestana != "clima" || climaRevDesde == DateTime.MinValue) return 1f; float s = (float)(DateTime.UtcNow - climaRevDesde).TotalSeconds; float p = Math.Max(0f, Math.Min(1f, s / ClimaRevDur)); return p * p * (3 - 2 * p); } }
    internal bool ClimaRevelando { get { return pestana == "clima" && climaRevDesde != DateTime.MinValue && (DateTime.UtcNow - climaRevDesde).TotalSeconds < ClimaRevDur + 0.05; } }
    bool DebeSerGrande { get { return !modoAviso && (pestana == "copiados" || pestana == "sistema" || (buscando && PuedeBuscar) || buscArch); } }
    void ActualizarGrande() { grandeObj = DebeSerGrande ? 1 : 0; climaObj = (!modoAviso && pestana == "clima") ? 1 : 0; if ((grandeK != grandeObj || climaK != climaObj) && Visible) { ultimoTick = DateTime.UtcNow; tAnim.Start(); } }
    bool PuedeBuscar { get { return pestana == "copiados"; } }
    float EHm { get {
        if (modoAviso) return avisoContador ? 112 : avisoDelay ? 120 : avisoGrab ? 122 : avisoCaptura ? 142 : avisoSaludo ? 76 : avisoMusica ? CH + AltoLetra : arrastrando ? 150 : AH;
        // Copiados crece con grandeK; Clima suma alto con climaK. Ambos animados para que la transición sea fluida.
        float hm = Monitor().Bounds.Height / esc;   // Sistema: alto suficiente para los botones y 10 procesos, también en monitores chicos
        float alto = pestana == "sistema" ? Math.Min(Math.Max(hm * 0.62f, Math.Min(hm * 0.82f, 620)), 740) : Math.Min(Monitor().Bounds.Height * 0.56f / esc, 760);
        float grande = (alto - EH) * SuaveIO(Math.Max(0, Math.Min(1, grandeK)));
        float extraClima = 150f * SuaveIO(Math.Max(0, Math.Min(1, climaK)));
        return EH + Math.Max(grande, extraClima);
    } }
    float Ancho() { return CW + (EWm - CW) * KAncho() + OREJA * 2; }
    float Alto() { float a = CH + (EHm - CH) * KAlto(); if (t < 0.02f && letraK > 0.001f) a += AltoLetra * Suave(letraK); else if (modoAviso && avisoMusica && letraK > 0.001f) a = Math.Max(a, CH + AltoLetra * Suave(letraK)); return a; }   // de la letra al aviso de canción (mismo alto) no se achica en el medio

    void Clic(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right && t >= 1 && pestana == "casa") {
            var pr = new PointF(e.X / esc, e.Y / esc);
            foreach (var z in zonas) if (z.Key.Contains(pr) && z.Value.StartsWith("casa:")) {
                var d = Casa.Lista.FirstOrDefault(x => x.Id == z.Value.Substring(5)); if (d == null) return;
                if (d.Origen == "grupo") { Cerrar(); new GrupoVentana(d).Show(); return; }
                fijado = true; string n = Pregunta.Texto(Idioma.T("Nombre del dispositivo"), d.Nombre); fijado = false;
                if (!string.IsNullOrWhiteSpace(n)) Casa.Renombrar(d, n.Trim());
                return;
            }
        }
        // Clic en la barra cerrada: abrir al instante (sin esperar el delay del hover)
        if (e.Button == MouseButtons.Left && !modoAviso && tObjetivo == 0 && !escondido && Habilitado && !enJuego) {
            encimaDesde = DateTime.MinValue; porAtajo = false; tMouse.Start(); tObjetivo = 1; IniciarAnim(); return;
        }
        if (e.Button != MouseButtons.Left || t < 1) return;

        if (modoAviso) {
            var pa = new PointF(e.X / esc, e.Y / esc);
            foreach (var z in zonas) if (z.Key.Contains(pa) && (z.Value.StartsWith("am_") || z.Value.StartsWith("cap_") || z.Value.StartsWith("cont_") || z.Value.StartsWith("del_") || z.Value.StartsWith("grab_"))) { Accion(z.Value); return; }
            foreach (var z in zonas) if (z.Key.Contains(pa) && z.Value == "aviso_boton") { var ac = avisoAccion; avisoHasta = DateTime.MinValue; if (ac != null) try { ac(); } catch { } return; }
            avisoHasta = DateTime.MinValue; return;
        }
        if (tabK < 1) return;
        var p = new PointF(e.X / esc, e.Y / esc);
        foreach (var z in zonas) if (z.Key.Contains(p)) { Accion(z.Value); return; }
    }
    Dispositivo barraArr; RectangleF rectArr; DateTime barraEnvio = DateTime.MinValue; int barraUlt = -1;
    void MoverBarra(PointF p, bool final) {
        int v = (int)Math.Round(Math.Max(0.01f, Math.Min(1, (p.X - rectArr.Left) / rectArr.Width)) * 100);
        Casa.Previa(barraArr, v);
        if (final || (DateTime.UtcNow - barraEnvio).TotalMilliseconds > 200) {
            if (v != barraUlt || final) { Casa.PonerBrillo(barraArr, v); barraUlt = v; }
            barraEnvio = DateTime.UtcNow;
        }
        Pintar();
    }
    string bandDragId; Point bandDragIni;
    void PrepararArrastreBandeja(MouseEventArgs e) {
        bandDragId = null; var p = new PointF(e.X / esc, e.Y / esc);
        foreach (var z in zonas) if (z.Key.Contains(p) && z.Value.StartsWith("band_open:")) { bandDragId = z.Value.Substring(10); bandDragIni = e.Location; return; }
    }
    void PosibleArrastreBandeja(MouseEventArgs e) {
        if (bandDragId == null) return;
        if (Math.Abs(e.X - bandDragIni.X) < 6 && Math.Abs(e.Y - bandDragIni.Y) < 6) return;
        var id = bandDragId; bandDragId = null;
        var it = BandejaArchivos.Lista().FirstOrDefault(z => z.Id == id); if (it == null) return;
        string ruta = BandejaArchivos.RutaArchivo(it); if (!System.IO.File.Exists(ruta)) return;
        bool antesFij = fijado; fijado = true;   // que no se cierre el notch mientras arrastro
        try { var data = new DataObject(DataFormats.FileDrop, new string[] { ruta }); DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); }
        catch (Exception ex) { Log.Error("drag bandeja: " + ex.Message); }
        finally { fijado = antesFij; }
    }
    void Arrastre(MouseEventArgs e) {
        if (barraArr != null) { MoverBarra(new PointF(e.X / esc, e.Y / esc), false); return; }
        if (t < 1) return;
        var p = new PointF(e.X / esc, e.Y / esc);
        // Barra de progreso de la canción: arrastrar para adelantar/retroceder (se confirma al soltar)
        if (seekArr || (!zonaProgreso.IsEmpty && pestana == "inicio" && p.Y >= zonaProgreso.Top - 12 && p.Y <= zonaProgreso.Bottom + 12 && p.X >= zonaProgreso.Left - 10 && p.X <= zonaProgreso.Right + 10)) {
            var md2 = Media.Actual; if (md2 == null || md2.Dur <= 0) { seekArr = false; return; }
            seekArr = true; seekDur = md2.Dur;
            seekSeg = Math.Max(0, Math.Min(1, (p.X - zonaProgreso.Left) / zonaProgreso.Width)) * seekDur;
            Pintar(); return;
        }
        if (zonaVolumen.IsEmpty) return;
        if (p.Y < zonaVolumen.Top - 6 || p.Y > zonaVolumen.Bottom + 6 || p.X < zonaVolumen.Left - 6 || p.X > zonaVolumen.Right + 6) return;
        int v = (int)Math.Round(Math.Max(0, Math.Min(1, (p.X - zonaVolumen.Left) / zonaVolumen.Width)) * 100);
        Audio.Fijar(v); volC = v; mudoC = false; Pintar();
    }
    void SoltarSeek() {
        if (!seekArr) return;
        seekArr = false;
        try { Media.Buscar(seekSeg); } catch { }
        Pintar();
    }
    void Accion(string a) {
        switch (a) {
            case "inicio": case "clima": case "calendario": case "recordatorios": case "notas": case "notificaciones": case "casa": case "copiados": case "bandeja": case "sistema": if (a == "copiados") copPag = 0; if (a == "casa") Casa.Actualizar(Casa.Lista.Count == 0); CambiarPestana(a); break;
            case "casa_barra": break;
            case "cop_borrar": if (MessageBox.Show(Idioma.T("¿Borrar los copiados no anclados? Los anclados se mantienen."), "Radar PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) Portapapeles.Borrar(); copPag = 0; Pintar(); break;
            case "coped_guardar": GuardarEdicionCopiado(false); break;
            case "coped_copiar": GuardarEdicionCopiado(true); break;
            case "coped_cancelar": CerrarEdicionCopiado(); break;
            case "cop_ant": copPag = Math.Max(0, copPag - 1); Pintar(); break;
            case "cop_sig": copPag++; Pintar(); break;
            case "am_prev": case "am_play": case "am_next": Media.Accion(a.Substring(3), () => { try { BeginInvoke((Action)Pintar); } catch { } }); avisoHasta = DateTime.UtcNow.AddSeconds(4); break;   // la barra de brillo se maneja al arrastrar
            case "am_abrir": AbrirAppMusica(); avisoHasta = DateTime.MinValue; break;
            case "casa_buscar": Casa.Actualizar(true); break;
            case "casa_grupo": Cerrar(); new GrupoVentana(null).Show(); break;
            case "casa_apagar": foreach (var d in Casa.Lista.Where(z => z.Encendido && z.EnLinea)) Casa.Encender(d, false); break;
            case "casa_pag+": casaPag++; Pintar(); break;
            case "casa_pag-": casaPag = Math.Max(0, casaPag - 1); Pintar(); break;
            case "ocr_traducir": Traducir(); break;
            case "ocr_copiar_orig": try { Clipboard.SetText(ocrTxt); } catch { } Destello("Original copiado"); break;
            case "ocr_copiar_trad": try { Clipboard.SetText(ocrTrad); } catch { } Destello("Traducción copiada"); break;
            case "ocr_ver": Cerrar(); new TextoReconocido(ocrTrad ?? ocrTxt).Show(); break;
            case "ocr_cerrar": ocrTxt = null; ocrTrad = null; Pintar(); break;
            case "nota_nueva": Cerrar(); new NotaVentana(cfg, null, null).Show(); break;
            case "mes_ant": mesVista = mesVista.AddMonths(-1); Pintar(); break;
            case "mes_sig": mesVista = mesVista.AddMonths(1); Pintar(); break;
            case "hoy": mesVista = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); diaSel = DateTime.Today; Pintar(); break;
            case "rec_nuevo": Cerrar(); new NuevoRecordatorio(cfg, diaSel, null).Show(); break;
            case "gcal_abrir": Cerrar(); Abrir("https://calendar.google.com/calendar/r/day/" + diaSel.Year + "/" + diaSel.Month + "/" + diaSel.Day); break;
            case "gcal_nuevo": Cerrar(); Abrir("https://calendar.google.com/calendar/render?action=TEMPLATE&dates=" + diaSel.ToString("yyyyMMdd") + "T090000/" + diaSel.ToString("yyyyMMdd") + "T100000"); break;
            case "tmp5": Temporizador.Iniciar(5, Idioma.T("Temporizador"), false); Pintar(); break;
            case "tmp10": Temporizador.Iniciar(10, Idioma.T("Temporizador"), false); Pintar(); break;
            case "tmp15": Temporizador.Iniciar(15, Idioma.T("Temporizador"), false); Pintar(); break;
            case "tmp30": Temporizador.Iniciar(30, Idioma.T("Temporizador"), false); Pintar(); break;
            case "tmp25": Temporizador.Iniciar(25, Idioma.T("Pomodoro"), true); Pintar(); break;
            case "tmp_cancelar": Temporizador.Cancelar(); Pintar(); break;
            case "fijar": fijado = !fijado; Pintar(); break;
            case "config": if (abrirConfig != null) abrirConfig(); break;
            case "prev": case "play": case "next": Media.Accion(a, () => { try { BeginInvoke((Action)Pintar); } catch { } }); break;
            case "shuffle": { var m = Media.Actual; bool actual = aleatorioLocal ?? (m != null && m.Aleatorio); aleatorioLocal = !actual; if (m != null) aleatorioCancion = m.Titulo; Media.Accion("shuffle", () => { try { BeginInvoke((Action)Pintar); } catch { } }); Pintar(); } break;
            case "mute": Audio.AlternarSilencio(); mudoC = !mudoC; Pintar(); break;
            case "salida": if (menuAudio != null) menuAudio(); break;
            case "area": PedirDelay(() => Capturas.Area(), seg => Capturas.AreaConDemora(seg)); break;
            case "pantalla": { var mon = Monitor(); PedirDelay(() => Capturas.Pantalla(mon)); } break;
            case "carpeta": Capturas.AbrirCarpeta(); break;
            case "ventana": PedirDelay(() => Capturas.Ventana()); break;
            case "del_0": { var c = delayCap; delayCap = null; avisoDelay = false; modoAviso = false; Cerrar(); if (c != null) try { c(); } catch { } } break;
            case "del_3": ElegirDemora(3); break;
            case "del_5": ElegirDemora(5); break;
            case "del_cancel": delayCap = null; avisoDelay = false; modoAviso = false; avisoHasta = DateTime.MinValue; tObjetivo = 0; IniciarAnim(); break;
            case "grab_full": avisoGrab = false; modoAviso = false; Cerrar(); Capturas.Grabar(); break;
            case "grab_parte": avisoGrab = false; modoAviso = false; Cerrar(); Capturas.GrabarArea(); break;
            case "grab_cancel": avisoGrab = false; modoAviso = false; avisoHasta = DateTime.MinValue; tObjetivo = 0; IniciarAnim(); break;
            case "texto": Cerrar(); Capturas.Texto(); break;
            case "editar": Cerrar(); Capturas.EditarUltima(); break;
            case "que_suena": QueSuena(); break;
            case "grabar": if (Capturas.Grabando) { Cerrar(); Capturas.Grabar(); } else PedirGrab(); break;
            case "cap_editar": { var r = capRuta; CerrarAvisoCaptura(); if (!string.IsNullOrEmpty(r)) try { EditorCaptura.Abrir(r); } catch { } break; }
            case "cap_texto": try { using (var b = new Bitmap(capRuta)) Ocr.LeerYMostrar(b, this); } catch { } avisoHasta = DateTime.UtcNow.AddSeconds(3); break;
            case "cap_carpeta": try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + capRuta + "\""); } catch { } CerrarAvisoCaptura(); break;
            case "cap_borrar": try { System.IO.File.Delete(capRuta); System.Windows.Forms.Clipboard.Clear(); } catch { } if (Capturas.Avisar != null) Capturas.Avisar(Idioma.T("Captura borrada.")); CerrarAvisoCaptura(); break;
            case "cap_cerrar": CerrarAvisoCaptura(); break;
            case "cont_cancelar": CancelarContador(); break;
            case "sis_cmd": MostrarCmd(true); break;
            case "sis_admin": cmdAdmin = !cmdAdmin; Pintar(); break;
            case "sis_run": EjecutarCmd(); break;
            case "sis_tema": System.Threading.Tasks.Task.Run(() => { try { SistemaWin.AlternarTema(); } catch { } }); sisTemaClaro = !sisTemaClaro; sisLeido = DateTime.MinValue; Pintar(); break;
            case "sis_min_menos": apagarMin = Math.Max(1, apagarMin - (apagarMin > 15 ? 5 : 1)); Pintar(); break;
            case "sis_min_mas": apagarMin = Math.Min(600, apagarMin + (apagarMin >= 15 ? 5 : 1)); Pintar(); break;
            case "sis_modo_apagar": apagarModo = 0; Pintar(); break;
            case "sis_modo_reiniciar": apagarModo = 1; Pintar(); break;
            case "sis_modo_suspender": apagarModo = 2; Pintar(); break;
            case "sis_captura": apagarCaptura = !apagarCaptura; Pintar(); break;
            case "sis_programar": ProgramarApagado(); break;
            case "sis_cancelar_apagado": CancelarApagado(); break;
            case "sis_ver_captura": VerUltimaCapturaApagado(); break;
            case "clima_act": Clima.Forzar(); break;
            case "clima_horas": climaPorDia = false; Pintar(); break;
            case "clima_semana": climaPorDia = true; Pintar(); break;
            case "clima_vista": climaPorDia = !climaPorDia; Pintar(); break;
            case "buscar_toggle": AlternarBuscador(); break;
            case "buscar_abrir": if (!buscando) AlternarBuscador(); break;
            case "buscar_borrar": CerrarBuscador(); AlternarBuscador(); break;   // vacía el texto y sigue listo para escribir
            case "buscar_cerrar": CerrarBuscador(); break;
            case "band_add": AgregarABandeja(); break;
            case "acc_add": AgregarAcceso(); break;
            case "noti_borrar": Notificaciones.Borrar(); Pintar(); break;
            case "arch_abrir": AlternarBuscarArch(); break;
            case "arch_cerrar": CerrarBuscador(); break;
            case "arch_ant": archPag = Math.Max(0, archPag - 1); Pintar(); break;
            case "arch_sig": archPag++; Pintar(); break;
            case "band_ant": bandejaPag = Math.Max(0, bandejaPag - 1); Pintar(); break;
            case "band_sig": bandejaPag++; Pintar(); break;
            default:
                if (a.StartsWith("dia:")) { diaSel = DateTime.ParseExact(a.Substring(4), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); Pintar(); }
                else if (a.StartsWith("cop:")) { var it = Portapapeles.Lista().FirstOrDefault(z => z.Id == a.Substring(4)); if (it != null) { Portapapeles.Copiar(it); if (buscando) CerrarBuscador(); CerrarAnimado(); } }
                else if (a.StartsWith("copx:")) { Portapapeles.Quitar(a.Substring(5)); Pintar(); }
                else if (a.StartsWith("cop_fijar:")) { Portapapeles.Fijar(a.Substring(10)); Pintar(); }
                else if (a.StartsWith("cop_editar:")) { AbrirEdicionCopiado(a.Substring(11)); }
                else if (a.StartsWith("cop_bandeja:")) { var it = Portapapeles.Lista().FirstOrDefault(z => z.Id == a.Substring(12)); if (it != null) { int n = 0; foreach (var ru in Portapapeles.RutasParaBandeja(it)) { try { if (BandejaArchivos.Guardar(ru) != null) n++; } catch { } } Destello(n > 0 ? "Guardado en la Bandeja" : "No se pudo agregar"); } }
                else if (a.StartsWith("acc:")) { int ai; if (int.TryParse(a.Substring(4), out ai)) { var la = Accesos(); if (ai >= 0 && ai < la.Count) LanzarAcceso(la[ai]); } }
                else if (a.StartsWith("proc_")) ClicProc(a);
                else if (a.StartsWith("noti_x:")) { Notificaciones.Quitar(a.Substring(7)); Pintar(); }
                else if (a.StartsWith("band_open:")) { AbrirBandeja(a.Substring(10)); }
                else if (a.StartsWith("band_carpeta:")) { AbrirCarpetaBandeja(a.Substring(13)); }
                else if (a.StartsWith("band_exp:")) { ExportarBandeja(a.Substring(9)); }
                else if (a.StartsWith("band_del:")) { BandejaArchivos.Borrar(a.Substring(9)); Pintar(); }
                else if (a.StartsWith("arch_abrir:")) { AbrirArchivoRes(int.Parse(a.Substring(11))); }
                else if (a.StartsWith("arch_carpeta:")) { AbrirCarpetaRes(int.Parse(a.Substring(13))); }
                else if (a.StartsWith("casa:")) { var d = Casa.Lista.FirstOrDefault(z => z.Id == a.Substring(5)); if (d != null && d.EnLinea) Casa.Alternar(d); }
                else if (a.StartsWith("casa_color:")) {
                    var pp = a.Substring(11); int k = pp.LastIndexOf(':'); var d = Casa.Lista.FirstOrDefault(z => z.Id == pp.Substring(0, k));
                    var col = ColoresCasa[int.Parse(pp.Substring(k + 1))];
                    if (d != null) Casa.PonerColor(d, col.Envio, col.Temp);
                }
                else if (a.StartsWith("nota:")) { var n = Notas.Lista(cfg).FirstOrDefault(z => z.Id == a.Substring(5)); if (n != null) { Cerrar(); new NotaVentana(cfg, n, null).Show(); } }
                else if (a.StartsWith("nota_borrar:")) { var n = Notas.Lista(cfg).FirstOrDefault(z => z.Id == a.Substring(12)); if (n != null) Notas.Borrar(cfg, n); Pintar(); }
                else if (a.StartsWith("rec_borrar:")) { int i = int.Parse(a.Substring(11)); var l = Recordatorios.Lista(cfg); if (i < l.Count) Recordatorios.Borrar(cfg, l[i]); Pintar(); }
                break;
        }
    }
    static void Abrir(string url) { try { System.Diagnostics.Process.Start(url); } catch { } }
    DateTime mesVista = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), diaSel = DateTime.Today;
    void Cerrar() { CerrarPreviasYa(); if (copEditId != null) CerrarEdicionCopiado(); fijado = false; tObjetivo = 0; t = 0; tAnim.Stop(); Pintar(); }
    // Cierra con animación (se usa al elegir un ítem del portapapeles)
    void CerrarAnimado() { CerrarPreviasYa(); if (copEditId != null) CerrarEdicionCopiado(); fijado = false; porAtajo = false; pendienteLupa = false; tObjetivo = 0; IniciarAnim(); }
    // Oculta YA la vista previa y la ventanita de acciones (sin el retardo de gracia), al elegir un ítem o cerrar el notch
    void CerrarPreviasYa() {
        prevPend = null; prevMostrado = null;
        try { if (vistaPrevia != null && !vistaPrevia.IsDisposed) vistaPrevia.Ocultar(); } catch { }
        try { if (accionCarpeta != null && !accionCarpeta.IsDisposed) accionCarpeta.Ocultar(); } catch { }
    }

    // ---------------------------------------------------------------- dibujo
    // Para probar el dibujo sin mostrar la ventana
    public Bitmap Vista(float tt, string pest) { return Vista(tt, pest, tt); }
    public Bitmap Vista(float tt, string pest, float objetivo) {
        t = tt; tObjetivo = objetivo; pestana = pest; esc = 1;
        float W = Ancho(), H = Alto(); var bmp = new Bitmap((int)Math.Ceiling(W), (int)Math.Ceiling(H + SOM), PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;   // el notch es negro opaco: el texto se dibuja con ClearType, igual que Windows
            DibujarCuerpo(g, W, H); zonas.Clear();
            if (t == 0) DibujarColapsado(g, W); else if (t >= 1) DibujarExpandido(g, W, H);
            else {
                float aCol = 1 - Math.Min(1f, t / 0.18f), aExp = Math.Max(0f, Math.Min(1f, (t - 0.45f) / 0.5f)); aExp = aExp * aExp * (3 - 2 * aExp);
                if (aCol > 0.01f) Capa(g, bmp.Width, bmp.Height, aCol, 0, gc => DibujarColapsado(gc, W));
                float WF = EW + OREJA * 2;
                if (aExp > 0.01f) Capa(g, bmp.Width, bmp.Height, aExp, (1 - aExp) * -10f, gc => { gc.SetClip(new RectangleF(OREJA, 0, W - OREJA * 2, H)); gc.TranslateTransform((W - WF) / 2f, 0); DibujarExpandido(gc, WF, EH); });
            }
        }
        return bmp;
    }
    // Cuadro guardado del notch abierto: el brillo del mouse se dibuja encima sin volver a dibujar todo
    Bitmap marco; bool marcoSucio = true; DateTime ultimoRepinte = DateTime.MinValue;
    public bool Abierto { get { return t > 0 || tObjetivo > 0; } }
    public void Pintar() { marcoSucio = true; Dibujar(); }
    // Un solo lienzo que se reutiliza (crear un bitmap nuevo en cada cuadro de la animación gastaba memoria y tiempo)
    Bitmap lienzo;
    Bitmap Lienzo(int w, int h) {
        // Se crea del tamaño máximo una vez: durante la animación el notch cambia de tamaño en cada cuadro
        if (lienzo == null || lienzo.Width < w || lienzo.Height < h) {
            if (lienzo != null) lienzo.Dispose();
            lienzo = new Bitmap(Math.Max(w, (int)Math.Ceiling((EW + OREJA * 2 + 8) * esc)), Math.Max(h, (int)Math.Ceiling((EH + SOM + 8) * esc)), PixelFormat.Format32bppPArgb);
        }
        return lienzo;
    }
    void PintarRapido() { Dibujar(); }
    // --- Medidor de rendimiento del propio notch (diagnóstico) ---
    System.Diagnostics.Stopwatch swDib = System.Diagnostics.Stopwatch.StartNew(); DateTime fpsLast = DateTime.MinValue; double fpsSuav, dibSuav;
    bool DebugFps { get { return cfg != null && cfg.Has("notch_fps_debug") && cfg.B("notch_fps_debug"); } }
    void DibujarMedidor(Graphics g, float W) {
        if (!DebugFps) return;
        string s = RefrescoHz() + " Hz   " + (fpsSuav > 0 ? fpsSuav.ToString("0") : "—") + " fps   " + (dibSuav > 0 ? dibSuav.ToString("0.0") : "—") + " ms";
        using (var f = F(10f, true)) { var sz = g.MeasureString(s, f); var r = new RectangleF(W / 2 - sz.Width / 2 - 8, 3, sz.Width + 16, 16); using (var b = new SolidBrush(Color.FromArgb(180, 0, 0, 0))) using (var pth = Redondo(r, 8)) g.FillPath(b, pth); Texto(g, s, f, dibSuav > 12 ? cRojo : ColorTranslator.FromHtml("#45B05E"), r.X + 8, r.Y + 1); }
    }
    void Dibujar() {
        if (!Visible || IsDisposed) return;
        ActualizarTema();
        esc = EscalaMonitor(Monitor());   // adaptar al monitor actual (cambia solo si se conecta/desconecta un monitor distinto)
        var _now = DateTime.UtcNow;
        if (fpsLast != DateTime.MinValue) { double dtf = (_now - fpsLast).TotalMilliseconds; if (dtf > 0.1) fpsSuav = fpsSuav <= 0 ? 1000.0 / dtf : fpsSuav * 0.9 + (1000.0 / dtf) * 0.1; }
        fpsLast = _now; swDib.Restart();
        float W = Ancho(), H = Alto(), HV = H + SOM;   // HV: con el margen de la sombra
        int pw = Math.Max(1, (int)Math.Ceiling(W * esc)), ph = Math.Max(1, (int)Math.Ceiling(HV * esc));
        ultimoRepinte = DateTime.UtcNow;
        // Transición de solapa de distinto alto: el notch crece/encoge y el contenido (cacheado al tamaño final) se revela.
        // Cada cuadro es cuerpo + tinte + un blit del contenido recortado + píldora -> fluido a ~100 FPS.
        bool animAlto = t >= 1 && !modoAviso && (pillSolo || grandeK != grandeObj || climaK != climaObj);
        if (animAlto && cacheCont != null) {
            // La ventana se mantiene SIEMPRE en el tamaño FINAL (el de cacheCont): no se redimensiona por cuadro
            // (redimensionar la ventana en capas en cada cuadro era lo que laguéaba). Solo crece el cuerpo adentro.
            int pwT = Math.Max(cacheCont.Width, animPw), phT = Math.Max(cacheCont.Height, animPh);
            float WT = pwT / esc, HVT = phT / esc;
            var bmpp = Lienzo(pwT, phT);
            using (var g = Graphics.FromImage(bmpp)) {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.CompositingQuality = CompositingQuality.HighQuality;
                g.ScaleTransform(esc, esc);
                DibujarCuerpoReal(g, W, H, false);   // cuerpo SIN sombra durante la animación (la sombra es lo más caro); vuelve al terminar
                zonas.Clear(); zonaVolumen = RectangleF.Empty; zonaProgreso = RectangleF.Empty; barrasCasa.Clear();
                DibujarTinte(g, W, H);   // tinte plano (sin degradados) durante la animación
                // blit del contenido cacheado, recortado al cuerpo actual y debajo de las pestañas (revelado por el alto)
                using (var cuerpo = FormaCuerpo(W, H, RadioCuerpo())) g.SetClip(cuerpo);
                g.SetClip(new RectangleF(0, 50, W, Math.Max(0, H - 50)), CombineMode.Intersect);
                g.ResetTransform(); var calidad = g.CompositingQuality; SinAclarar(g);
                if (tabK < 1) {
                    // El contenido entra deslizándose desde el costado y con un fundido (animación en TODAS las solapas, también las de distinto alto)
                    float e2 = EntraSale(tabK); int dx = (int)(tabDir * 44 * (1 - e2) * esc);
                    g.DrawImage(cacheCont, new Rectangle(dx, 0, cacheCont.Width, cacheCont.Height), 0, 0, cacheCont.Width, cacheCont.Height, GraphicsUnit.Pixel, Alfa(Math.Min(1f, 0.35f + e2)));
                } else g.DrawImageUnscaled(cacheCont, 0, 0);
                g.CompositingQuality = calidad; g.ResetClip();
                g.ScaleTransform(esc, esc);
                float e = EntraSale(tabK); var pill = Mezcla(pillDesde, pillHasta, e);
                DibujarPestanas(g, W, pill); DibujarHover(g);
            }
            Aplicar(bmpp, WT, HVT);
            return;
        }
        if (!marcoSucio && marco != null && t >= 1 && tabK >= 1 && !modoAviso && marco.Width == pw && marco.Height == ph) {
            var bmp = Lienzo(pw, ph);
            using (var g = Graphics.FromImage(bmp)) {
                g.CompositingMode = CompositingMode.SourceCopy; g.DrawImageUnscaled(marco, 0, 0); g.CompositingMode = CompositingMode.SourceOver;
                g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(esc, esc); DibujarHover(g);
            }
            Aplicar(bmp, W, HV);
            return;
        }
        marcoSucio = false;
        {
            var bmp = Lienzo(pw, ph);
            using (var g = Graphics.FromImage(bmp)) {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;   // el notch es negro opaco: el texto se dibuja con ClearType, igual que Windows
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(esc, esc);
                DibujarCuerpo(g, W, H);
                zonas.Clear(); zonaVolumen = RectangleF.Empty; zonaProgreso = RectangleF.Empty; barrasCasa.Clear();
                float k = Suave(t);
                // ClearType (el suavizado de Windows) sobre el negro opaco: letras nítidas y suaves
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.CompositingQuality = CompositingQuality.HighQuality;
                if (t == 0) {
                    // La barra chica se dibuja igual que en la vista previa: suavizado en escala de grises
                    // (ClearType sobre una ventana transparente deja las letras finitas y serruchadas)
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    DibujarColapsado(g, W);
                }
                else if (t >= 1) {
                    if (tabK < 1 && tabViejo != null && tabNuevo != null && !modoAviso) {
                        // Cambio de solapa: la píldora se desliza y el contenido se cruza de costado
                        float e = EntraSale(tabK);
                        var pill = Mezcla(pillDesde, pillHasta, e);
                        DibujarTinte(g, W, H);
                        DibujarPestanas(g, W, pill);
                        var area = new RectangleF(OREJA + 6, 52, W - OREJA * 2 - 12, H - 52 - 6);
                        if (dViejo != null && dNuevo != null) {
                            Mezclar(dViejo, -tabDir * 46 * e * esc, 0, Math.Max(0, 1 - e * 1.8f), area);
                            Mezclar(dNuevo, tabDir * 46 * (1 - e) * esc, 0, Math.Min(1, e * 1.3f), area);
                        } else {
                            PegarDesplazado(g, tabViejo, -tabDir * 46 * e, Math.Max(0, 1 - e * 1.8f), area);
                            PegarDesplazado(g, tabNuevo, tabDir * 46 * (1 - e), Math.Min(1, e * 1.3f), area);
                        }
                    } else {
                        DibujarExpandido(g, W, H);
                        if (!modoAviso) {
                            g.Flush();
                            if (marco == null || marco.Width != pw || marco.Height != ph) { if (marco != null) marco.Dispose(); marco = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb); }
                            using (var gm = Graphics.FromImage(marco)) { gm.CompositingMode = CompositingMode.SourceCopy; gm.DrawImageUnscaled(bmp, 0, 0); }
                        }
                        DibujarHover(g);
                    }
                }
                else {
                    // Barra chica: se desvanece al empezar a abrir (y aparece al terminar de cerrar)
                    float aCol = 1 - Math.Min(1f, t / 0.18f);
                    // Contenido grande: entra con un fundido y bajando unos píxeles
                    float aExp = Math.Max(0f, Math.Min(1f, (t - 0.45f) / 0.5f)); aExp = aExp * aExp * (3 - 2 * aExp);
                    if (dCol != null && dExp != null) {
                        var clip = new RectangleF(OREJA, 0, W - OREJA * 2, H);
                        if (aCol > 0.03f) Mezclar(dCol, (W * esc - dCol.W) / 2f, 0, aCol, clip);
                        if (aExp > 0.03f) Mezclar(dExp, (W * esc - dExp.W) / 2f, (1 - aExp) * -10f * esc, aExp, clip);
                    } else if (cacheCol != null && cacheExp != null) {
                        if (aCol > 0.03f) PegarCache(g, cacheCol, W, H, aCol, 0);
                        if (aExp > 0.03f) PegarCache(g, cacheExp, W, H, aExp, (1 - aExp) * -10f);
                    } else {
                        if (aCol > 0.01f) Capa(g, pw, ph, aCol, 0, gc => DibujarColapsado(gc, W));
                        if (aExp > 0.01f) {
                            float WF = EWm + OREJA * 2;
                            Capa(g, pw, ph, aExp, (1 - aExp) * -10f, gc => { gc.SetClip(new RectangleF(OREJA, 0, W - OREJA * 2, H)); gc.TranslateTransform((W - WF) / 2f, 0); DibujarExpandido(gc, WF, EHm); });
                        }
                    }
                }
            }
            Aplicar(bmp, W, HV);
        }
    }
    // Dibuja algo en una capa aparte y la pega con transparencia (para los fundidos)
    void Capa(Graphics g, int pw, int ph, float alfa, float dy, Action<Graphics> dibujar) {
        using (var capa = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb)) {
            using (var gc = Graphics.FromImage(capa)) {
                gc.SmoothingMode = SmoothingMode.AntiAlias; gc.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                gc.ScaleTransform(esc, esc); gc.TranslateTransform(0, dy);
                dibujar(gc);
            }
            var cm = new ColorMatrix { Matrix33 = alfa };
            using (var ia = new ImageAttributes()) {
                ia.SetColorMatrix(cm);
                var st = g.Save(); g.ResetTransform(); SinAclarar(g);
                g.DrawImage(capa, new Rectangle(0, 0, pw, ph), 0, 0, pw, ph, GraphicsUnit.Pixel, ia);
                g.Restore(st);
            }
        }
    }
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI bmi, uint usage, out IntPtr bits, IntPtr sec, uint off);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void CopiarMem(IntPtr d, IntPtr s, IntPtr n);
    // ---- Mezcla rápida por GDI (AlphaBlend): mucho más veloz que GDI+ con ColorMatrix, así las animaciones van a 60 cuadros
    [DllImport("msimg32.dll")] static extern bool AlphaBlend(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int sw, int sh, BLEND bf);
    [DllImport("gdi32.dll")] static extern int IntersectClipRect(IntPtr dc, int l, int t, int r, int b);
    [DllImport("gdi32.dll")] static extern int SelectClipRgn(IntPtr dc, IntPtr rgn);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    struct DEVMODE {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public uint dmFields;
        public int dmPositionX, dmPositionY; public uint dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels; public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
    // Hz real del monitor donde está el notch (para marcar el ritmo de las animaciones a su refresco)
    int RefrescoHz() {
        try {
            var dm = new DEVMODE { dmDeviceName = "", dmFormName = "" }; dm.dmSize = (ushort)System.Runtime.InteropServices.Marshal.SizeOf(typeof(DEVMODE));
            if (EnumDisplaySettings(Monitor().DeviceName, -1, ref dm) && dm.dmDisplayFrequency > 1) return (int)dm.dmDisplayFrequency;
        } catch { }
        return 60;
    }
    int ritmoIv = -1;
    // Ajusta el intervalo de los timers de animación al refresco del monitor (170 Hz -> ~6 ms, 75 Hz -> ~13 ms, 60 Hz -> ~16 ms)
    void AjustarRitmo() {
        int hz = RefrescoHz();
        int iv = Math.Max(6, Math.Min(16, (int)Math.Round(1000.0 / Math.Max(45, hz))));
        if (iv == ritmoIv) return; ritmoIv = iv;
        try { tAnim.Interval = iv; tTab.Interval = iv; if (tCw != null) tCw.Interval = iv; if (tLetra != null) tLetra.Interval = iv; } catch { }
    }
    class DibImg : IDisposable {
        public IntPtr Dc, Bmp, Viejo; public int W, H;
        public DibImg(Bitmap b) {
            W = b.Width; H = b.Height;
            IntPtr sc = GetDCs(IntPtr.Zero); Dc = CreateCompatibleDC(sc); ReleaseDCs(IntPtr.Zero, sc);
            var bi = new BMI { Size = 40, W = W, H = -H, Planes = 1, Bits = 32 }; IntPtr bits;
            Bmp = CreateDIBSection(Dc, ref bi, 0, out bits, IntPtr.Zero, 0); Viejo = SelectObject(Dc, Bmp);
            var bd = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try { for (int y = 0; y < H; y++) CopiarMem((IntPtr)((long)bits + (long)y * W * 4), (IntPtr)((long)bd.Scan0 + (long)y * bd.Stride), (IntPtr)(W * 4)); }
            finally { b.UnlockBits(bd); }
        }
        public void Dispose() { if (Dc != IntPtr.Zero) { SelectObject(Dc, Viejo); DeleteObject(Bmp); DeleteDC(Dc); Dc = IntPtr.Zero; } }
    }
    [DllImport("user32.dll", EntryPoint = "GetDC")] static extern IntPtr GetDCs(IntPtr h);
    [DllImport("user32.dll", EntryPoint = "ReleaseDC")] static extern int ReleaseDCs(IntPtr h, IntPtr dc);
    List<Action<IntPtr>> mezclas = new List<Action<IntPtr>>();
    // Encola una imagen para mezclarla sobre el cuadro, ya en el DIB, justo antes de mostrarlo
    void Mezclar(DibImg d, float x, float y, float alfa, RectangleF clip) {
        if (d == null || alfa <= 0.02f) return;
        int ix = (int)Math.Round(x), iy = (int)Math.Round(y); byte a = (byte)(255 * Math.Min(1, alfa));
        Rectangle c = Rectangle.Round(new RectangleF(clip.X * esc, clip.Y * esc, clip.Width * esc, clip.Height * esc));
        mezclas.Add(dc => {
            IntersectClipRect(dc, c.Left, c.Top, c.Right, c.Bottom);
            AlphaBlend(dc, ix, iy, d.W, d.H, d.Dc, 0, 0, d.W, d.H, new BLEND { Op = 0, Flags = 0, Alpha = a, Format = 1 });
            SelectClipRgn(dc, IntPtr.Zero);
        });
    }
    DibImg dExp, dCol, dViejo, dNuevo;
    bool resolucionAlta;
    void TimerFino(bool on) { try { if (on) { AjustarRitmo(); if (!resolucionAlta) { timeBeginPeriod(1); resolucionAlta = true; } } else if (!on && resolucionAlta) { timeEndPeriod(1); resolucionAlta = false; } } catch { } }
    [StructLayout(LayoutKind.Sequential)] struct BMI { public int Size, W, H; public short Planes, Bits; public int Comp, SizeImg, XP, YP, Used, Imp, Pal; }
    IntPtr dibDC = IntPtr.Zero, dib = IntPtr.Zero, dibViejo = IntPtr.Zero, dibBits = IntPtr.Zero; int dibW, dibH;
    // Reutiliza el mismo bitmap de Windows (crear uno por cuadro era lento); solo se agranda si hace falta
    void Aplicar(Bitmap bmp, float W, float H) {
        var m = Monitor().Bounds;
        int w = Math.Min(bmp.Width, Math.Max(1, (int)Math.Ceiling(W * esc))), h = Math.Min(bmp.Height, Math.Max(1, (int)Math.Ceiling(H * esc)));
        if (dib == IntPtr.Zero || w > dibW || h > dibH) {
            if (dib != IntPtr.Zero) { SelectObject(dibDC, dibViejo); DeleteObject(dib); }
            if (dibDC == IntPtr.Zero) { IntPtr sc = GetDC(IntPtr.Zero); dibDC = CreateCompatibleDC(sc); ReleaseDC(IntPtr.Zero, sc); }
            dibW = Math.Max(w, (int)((EW + OREJA * 2 + 40) * esc)); dibH = Math.Max(h, (int)((EH + 40) * esc));
            var bi = new BMI { Size = 40, W = dibW, H = -dibH, Planes = 1, Bits = 32 };
            dib = CreateDIBSection(dibDC, ref bi, 0, out dibBits, IntPtr.Zero, 0);
            dibViejo = SelectObject(dibDC, dib);
        }
        var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try { for (int y = 0; y < h; y++) CopiarMem((IntPtr)((long)dibBits + (long)y * dibW * 4), (IntPtr)((long)bd.Scan0 + (long)y * bd.Stride), (IntPtr)(w * 4)); }
        finally { bmp.UnlockBits(bd); }
        if (mezclas.Count > 0) { foreach (var mz in mezclas) try { mz(dibDC); } catch { } mezclas.Clear(); }
        IntPtr pantalla = GetDC(IntPtr.Zero);
        try {
            float kv = EntraSale(vis);
            var pos = new PT { x = m.Left + (int)((m.Width - w) / 2), y = m.Top + (int)(MargenIsla * esc) - (int)((1 - kv) * h * 0.9f) };
            var sz = new SZ { cx = w, cy = h }; var src = new PT();
            var bl = new BLEND { Op = 0, Flags = 0, Alpha = (byte)(255 * Math.Max(0, Math.Min(1, kv))), Format = 1 };
            UpdateLayeredWindow(Handle, pantalla, ref pos, ref sz, dibDC, ref src, 0, ref bl, 2);
            double _ms = swDib.Elapsed.TotalMilliseconds; dibSuav = dibSuav <= 0 ? _ms : dibSuav * 0.9 + _ms * 0.1;
        } finally { ReleaseDC(IntPtr.Zero, pantalla); }
        if (buscando || buscArch) UbicarBuscador();
        GestionCmd();
    }
    // Cuerpo negro con "orejitas" curvas arriba, como el notch de una Mac
    // Sombra suave debajo del notch, como en macOS (se dibuja en un margen de SOM píxeles bajo el cuerpo)
    const float SOM = 34;
    bool Island { get { return cfg.S("notch_estilo") == "island"; } }
    float MargenIsla { get { return Island ? 12f : 0f; } }
    float RadioCuerpo() { return CH / 2 + (30 - CH / 2) * Math.Max(0, Math.Min(1, KAlto())); }
    GraphicsPath FormaCuerpo(float W, float H, float r) {
        var p = new GraphicsPath(); float x0 = OREJA, x1 = W - OREJA;
        if (Island) {
            float rt = Math.Min(Math.Min(r, 22f), (H - 2) / 2);
            p.AddArc(x0, 0, rt * 2, rt * 2, 180, 90); p.AddArc(x1 - rt * 2, 0, rt * 2, rt * 2, 270, 90);
            p.AddArc(x1 - r * 2, H - r * 2, r * 2, r * 2, 0, 90); p.AddArc(x0, H - r * 2, r * 2, r * 2, 90, 90); p.CloseFigure();
            return p;
        }
        p.AddLine(x0, 0, x1, 0); p.AddLine(x1, 0, x1, H - r); p.AddArc(x1 - r * 2, H - r * 2, r * 2, r * 2, 0, 90); p.AddArc(x0, H - r * 2, r * 2, r * 2, 90, 90); p.CloseFigure();
        return p;
    }
    bool Animando { get { return (t > 0 && t < 1) || tabK < 1 || grandeK != grandeObj || climaK != climaObj; } }
    Bitmap cuerpoCache; string cuerpoClave;
    void DibujarCuerpo(Graphics g, float W, float H) {
        // Cuando el notch está quieto y abierto, el cuerpo y la sombra no cambian: se dibujan una vez y se reusan.
        // Así, al tocar el teclado del PIN o escribir, no se recalcula la sombra (12 capas) en cada toque.
        // El cuerpo y la sombra no dependen de la solapa ni del deslizamiento horizontal: solo del tamaño.
        // Así que también se cachea DURANTE el cambio de solapa (antes se redibujaba la sombra en cada cuadro -> tirón).
        bool quieto = t >= 1 && KAlto() >= 1 && !modoAviso && grandeK == grandeObj && climaK == climaObj;
        if (quieto) {
            int pw = Math.Max(1, (int)Math.Ceiling(W * esc)), ph = Math.Max(1, (int)Math.Ceiling((H + SOM) * esc));
            string clave = pw + "x" + ph + "|" + (Island ? "i" : "n") + "|" + TemaH;
            if (cuerpoCache == null || cuerpoClave != clave) {
                if (cuerpoCache != null) cuerpoCache.Dispose();
                cuerpoCache = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb); cuerpoClave = clave;
                using (var gc = Graphics.FromImage(cuerpoCache)) { gc.SmoothingMode = SmoothingMode.AntiAlias; gc.ScaleTransform(esc, esc); DibujarCuerpoReal(gc, W, H); }
            }
            var st = g.Save(); g.ResetTransform(); g.DrawImageUnscaled(cuerpoCache, 0, 0); g.Restore(st);
            return;
        }
        DibujarCuerpoReal(g, W, H);
    }
    void DibujarCuerpoReal(Graphics g, float W, float H) { DibujarCuerpoReal(g, W, H, true); }
    void DibujarCuerpoReal(Graphics g, float W, float H, bool conSombra) {
        float r = RadioCuerpo();
        float abierto = Math.Max(0, Math.Min(1, KAlto()));
        int capas = Animando ? 4 : 12;
        if (conSombra) for (int i = capas; i >= 1; i--) {
            float k = i / (float)capas;
            float d = k * (16 + 14 * abierto);                 // se alarga hacia abajo: parece que flota
            int a = (int)((24 + 14 * abierto) * (1 - k) * 12f / capas + 3);
            using (var ps = new GraphicsPath()) {
                var rr = new RectangleF(OREJA + 10 - d * 0.35f, Island ? d * 0.4f : -1, W - OREJA * 2 - 20 + d * 0.7f, H + d - (Island ? d * 0.4f : 0));
                float rs = r + d * 0.6f;
                if (Island) { float rtt = Math.Min(rs, 24f); ps.AddArc(rr.X, rr.Y, rtt * 2, rtt * 2, 180, 90); ps.AddArc(rr.Right - rtt * 2, rr.Y, rtt * 2, rtt * 2, 270, 90); }
                else { ps.AddLine(rr.X, rr.Y, rr.Right, rr.Y); }
                ps.AddArc(rr.Right - rs * 2, rr.Bottom - rs * 2, rs * 2, rs * 2, 0, 90); ps.AddArc(rr.X, rr.Bottom - rs * 2, rs * 2, rs * 2, 90, 90); ps.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb(a, 0, 0, 0))) g.FillPath(b, ps);
            }
        }
        if (Island) {
            using (var p = FormaCuerpo(W, H, r)) using (var b = PincelCuerpo(H)) g.FillPath(b, p);
        } else using (var p = new GraphicsPath()) {
            float x0 = OREJA, x1 = W - OREJA;
            p.AddLine(0, 0, W, 0);
            p.AddArc(x1, 0, OREJA * 2, OREJA * 2, 270, -90);            // oreja derecha
            p.AddLine(x1, OREJA, x1, H - r);
            p.AddArc(x1 - r * 2, H - r * 2, r * 2, r * 2, 0, 90);
            p.AddLine(x1 - r, H, x0 + r, H);
            p.AddArc(x0, H - r * 2, r * 2, r * 2, 90, 90);
            p.AddLine(x0, H - r, x0, OREJA);
            p.AddArc(x0 - OREJA * 2, 0, OREJA * 2, OREJA * 2, 0, -90);  // oreja izquierda
            p.CloseFigure();
            using (var b = PincelCuerpo(H)) {
                // Pegado al borde de arriba: pinto el cuerpo una vez corrido 1px hacia arriba (queda recortado por
                // el borde del bitmap) para que la primera fila visible sea 100% opaca y no quede una costura clara.
                var st = g.Save(); g.TranslateTransform(0f, -1f); g.FillPath(b, p); g.Restore(st);
                g.FillPath(b, p);
            }
        }
        Paisaje(g, W, H, r);
    }
    static string fuenteTexto;
    static string FuenteTexto() {
        if (fuenteTexto == null) using (var fc = new System.Drawing.Text.InstalledFontCollection())
            fuenteTexto = fc.Families.Any(f => f.Name == "Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        return fuenteTexto;
    }
    // Las fuentes se crean una sola vez y se reutilizan (crear una por cada texto, en cada cuadro, hacía lenta la animación).
    // Fuente se usa igual que un Font (se convierte sola) y su Dispose no hace nada, así los "using" de siempre siguen andando.
    public sealed class Fuente : IDisposable {
        public readonly Font Font; public Fuente(Font f) { Font = f; }
        public static implicit operator Font(Fuente f) { return f.Font; }
        public void Dispose() { }
    }
    static readonly Dictionary<string, Fuente> fuentes = new Dictionary<string, Fuente>();
    static Fuente Cache(string clave, Func<Font> crear) {
        Fuente f; if (!fuentes.TryGetValue(clave, out f)) { f = new Fuente(crear()); fuentes[clave] = f; } return f;
    }
    Fuente F(float tam, bool negrita = false) {
        string b = FuenteTexto();
        return Cache("t" + tam + negrita, () => {
            if (negrita) { try { var f = new Font(b + " Semibold", tam, GraphicsUnit.Pixel); if (f.Name.Contains("Semibold")) return f; f.Dispose(); } catch { } return new Font(b, tam, FontStyle.Bold, GraphicsUnit.Pixel); }
            return new Font(b, tam, GraphicsUnit.Pixel);
        });
    }
    Fuente FI(float tam) { string fi = fuenteIconos; return Cache("i" + fi + tam, () => new Font(fi, tam, GraphicsUnit.Pixel)); }
    static readonly StringFormat sfCentro = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    // Pinceles sólidos cacheados por color (se reutilizan; no se descartan). Menos asignaciones por cuadro.
    static readonly Dictionary<int, SolidBrush> pincelCache = new Dictionary<int, SolidBrush>();
    static SolidBrush Pincel(Color c) {
        int k = c.ToArgb(); SolidBrush b;
        if (pincelCache.TryGetValue(k, out b)) return b;
        // Acotar el caché: las animaciones (fundidos, alphas) generan muchos colores distintos; si no, crecería sin fin en sesiones largas.
        if (pincelCache.Count >= 512) { foreach (var v in pincelCache.Values) { try { v.Dispose(); } catch { } } pincelCache.Clear(); }
        b = new SolidBrush(c); pincelCache[k] = b; return b;
    }
    static readonly Dictionary<string, GraphicsPath> iconoPath = new Dictionary<string, GraphicsPath>();
    static readonly Dictionary<string, PointF> iconoCen = new Dictionary<string, PointF>();
    static FontFamily famIconos; static string famIconosNom;
    void Icono(Graphics g, string glifo, float cx, float cy, float tam, Color c) {
        c = Tinta(c, cx, cy);
        // Centrado exacto: medimos el glifo real y lo ubicamos por su centro (DrawString lo dejaba corrido arriba-izquierda).
        string clave = fuenteIconos + "|" + glifo + "|" + tam.ToString("0.0");
        GraphicsPath gp; PointF cen;
        if (!iconoPath.TryGetValue(clave, out gp)) {
            gp = null;
            try {
                if (famIconos == null || famIconosNom != fuenteIconos) { if (famIconos != null) try { famIconos.Dispose(); } catch { } famIconos = new FontFamily(fuenteIconos); famIconosNom = fuenteIconos; }
                var p2 = new GraphicsPath();
                p2.AddString(glifo, famIconos, 0, tam, PointF.Empty, StringFormat.GenericTypographic);   // em = tam: mismo tamaño que antes (DrawString con fuente de tam px); solo cambia el centrado
                var b = p2.GetBounds();
                if (b.Width > 0.5f && b.Height > 0.5f) { gp = p2; iconoCen[clave] = new PointF(b.X + b.Width / 2f, b.Y + b.Height / 2f); }
                else p2.Dispose();
            } catch { gp = null; }
            iconoPath[clave] = gp;
        }
        if (gp != null && iconoCen.TryGetValue(clave, out cen)) {
            var st = g.Save(); g.TranslateTransform(cx - cen.X, cy - cen.Y); g.FillPath(Pincel(c), gp); g.Restore(st); return;
        }
        using (var f = FI(tam))   // respaldo si no se pudo medir (p.ej. falta la fuente de íconos)
            g.DrawString(glifo, f, Pincel(c), new RectangleF(cx - tam, cy - tam, tam * 2, tam * 2), sfCentro);
    }
    static GraphicsPath Redondo(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }
    // Tarjetas planas estilo Android: color tonal parejo, esquinas bien redondeadas, sin degradé ni borde
    void Caja(Graphics g, RectangleF r, Color c, float rad = 14) {
        rad = Math.Max(rad, Math.Min(22, Math.Min(r.Width, r.Height) / 2));
        if (TemaH > 0 && !sobreFoto) {
            if (r.Height < 9) { if (GrisFijo(c)) c = Hueco(c); else if (TemaH == 1 && c.R == 255 && c.G == 255 && c.B == 255) c = c.A == 255 ? Color.FromArgb(40, 52, 78) : Hueco(c); }
            else if (GrisFijo(c)) c = Vidrio(1);
            if (TemaH == 1 && r.Height >= 9) Superficie(r, c.A > 140 && c.GetBrightness() < 0.72f && c.R + c.G + c.B < 560);
        }
        using (var p = Redondo(r, rad)) {
            var q = g.CompositingQuality; if (!sobreFoto && c.A < 255) SinAclarar(g);
            g.FillPath(Pincel(c), p);
            if (TemaH > 0 && r.Height > 28 && r.Width > 60 && c.R == 255 && c.G == 255 && c.B == 255) using (var l = new Pen(Color.FromArgb(TemaH == 1 ? 150 : 22, 255, 255, 255), 1f)) g.DrawPath(l, p);   // filo del vidrio
            g.CompositingQuality = q;
        }
    }
    void Texto(Graphics g, string s, Font f, Color c, float x, float y) { c = Tinta(c, x + 3, y + 7); using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y); }
    static readonly StringFormat[] sfTexto = CrearSfTexto();
    static StringFormat[] CrearSfTexto() {
        var a = new StringFormat[4];
        for (int i = 0; i < 4; i++) { bool centro = (i & 1) != 0, envolver = (i & 2) != 0;
            a[i] = new StringFormat { Alignment = centro ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = envolver ? 0 : StringFormatFlags.NoWrap }; }
        return a;
    }
    void TextoC(Graphics g, string s, Font f, Color c, RectangleF r, bool centro = true, bool envolver = false) {
        c = Tinta(c, r.X + r.Width / 2, r.Y + r.Height / 2); g.DrawString(s, f, Pincel(c), r, sfTexto[(centro ? 1 : 0) | (envolver ? 2 : 0)]);
    }
    void Zona(RectangleF r, string a) { zonas.Add(new KeyValuePair<RectangleF, string>(r, a)); }

    // ---- barra chica: portada, hora, clima y barritas de sonido
    // Anima el ancho de la barra chica cuando cambia lo que muestra (p.ej. aparecen/desaparecen las temperaturas). Rebote suave; separado del resto de animaciones.
    void RevisarCw() {
        float obj = CWObjetivo;
        if (cwMostrado < 0) { cwMostrado = obj; return; }
        if (t > 0.02f || tObjetivo > 0) { cwMostrado = obj; cwVel = 0; if (tCw.Enabled) tCw.Stop(); return; }   // abierto o abriéndose: sin rebote de ancho
        if (Math.Abs(cwMostrado - obj) > 0.5f || Math.Abs(cwVel) > 1f) { if (!tCw.Enabled) { cwTick = DateTime.UtcNow; tCw.Start(); } }
    }
    void AnimarCw() {
        var ahora = DateTime.UtcNow; float dt = (float)Math.Min(0.03, (ahora - cwTick).TotalSeconds); cwTick = ahora;
        float obj = CWObjetivo;
        // resorte sub-amortiguado: crece/encoge con un pequeño rebote
        float damp = obj > cwMostrado ? 34f : 22f;   // creciendo: sin rebote; encogiendo: rebote suave
        float fuerza = 220f * (obj - cwMostrado) - damp * cwVel;
        cwVel += fuerza * dt; cwMostrado += cwVel * dt;
        if (Math.Abs(obj - cwMostrado) < 0.4f && Math.Abs(cwVel) < 2f) { cwMostrado = obj; cwVel = 0; tCw.Stop(); }
        if (t < 0.02f && !modoAviso) PintarRapido();
    }
    // ---- Cuenta regresiva de grabación dentro del notch (se expande, cuenta 4→1 y al terminar oculta el notch y arranca a grabar)
    bool avisoContador, contCerrando, avisoCaptura; int contNum; DateTime contPaso; Action contAlCero; Timer tCont; GanchoTecla ganchoEsc; string contTitulo = "Grabando en…";
    string capRuta; Bitmap capMini;
    public void IniciarContadorGrab(Action alCero) { IniciarContador(3, Idioma.T("Grabando en…"), alCero); }
    public void IniciarContadorCaptura(int segundos, Action alCero) {
        if (!Habilitado || enJuego) { Capturas.Esperar(segundos, alCero); return; }   // sin notch a la vista: se espera igual
        IniciarContador(segundos, Idioma.T("Captura en…"), alCero);
    }
    public void IniciarContador(int segundos, string titulo, Action alCero) {
        if (!Habilitado || enJuego) { if (alCero != null) try { alCero(); } catch { } return; }
        contTitulo = titulo; contAlCero = alCero; contNum = Math.Max(1, segundos); contPaso = DateTime.UtcNow;
        avisoMusica = false; avisoSaludo = false; arrastrando = false; avisoContador = true;
        avisoBoton = null; avisoAccion = null; modoAviso = true; hoverZ = null;
        avisoInicio = DateTime.UtcNow; avisoHasta = DateTime.MaxValue;
        if (!Visible) { escondido = false; MostrarSuave(); } else if (visObj == 0) MostrarSuave();
        tObjetivo = 1; IniciarAnim();
        if (tCont == null) { tCont = new Timer { Interval = 33 }; tCont.Tick += (s, e) => AnimarContador(); }
        tCont.Start();
        try { if (ganchoEsc != null) ganchoEsc.Dispose(); ganchoEsc = new GanchoTecla(0x1B, () => { try { BeginInvoke((Action)CancelarContador); } catch { } }); } catch { }
    }
    void SoltarEsc() { try { if (ganchoEsc != null) { ganchoEsc.Dispose(); ganchoEsc = null; } } catch { } }
    bool avisoDelay; Action delayCap; Action<int> delayCon;   // chooser de demora al tocar un botón de captura
    // cap: la captura; con: qué hacer si se elige una demora (si es null, cuenta regresiva y después cap)
    void PedirDelay(Action cap, Action<int> con = null) {
        delayCap = cap; delayCon = con;
        avisoMusica = false; avisoSaludo = false; arrastrando = false; avisoContador = false; avisoCaptura = false; avisoDelay = true;
        avisoBoton = null; avisoAccion = null; modoAviso = true; hoverZ = null;
        avisoInicio = DateTime.UtcNow; avisoHasta = DateTime.UtcNow.AddSeconds(8);
        if (!Visible) { escondido = false; MostrarSuave(); }
        tObjetivo = 1; IniciarAnim();
    }
    void ElegirDemora(int seg) {
        var c = delayCap; var con = delayCon; delayCap = null; delayCon = null; avisoDelay = false; modoAviso = false;
        if (con != null) { Cerrar(); con(seg); }
        else IniciarContadorCaptura(seg, c);
    }
    void DibujarAvisoDelay(Graphics g, float W, float H) {
        using (var f = F(15f, true)) TextoC(g, Idioma.T("¿Con cuánta demora?"), f, Color.White, new RectangleF(0, 20, W, 24));
        string[][] ops = { new[] { "del_0", "Ahora" }, new[] { "del_3", "3 s" }, new[] { "del_5", "5 s" } };
        float bw = 110, gap = 12, total = bw * 3 + gap * 2, x0 = (W - total) / 2f, yb = 60;
        for (int i = 0; i < 3; i++) {
            var rb = new RectangleF(x0 + i * (bw + gap), yb, bw, 40);
            Caja(g, rb, hoverZ == ops[i][0] ? cCaja2 : (i == 0 ? TabCol : cCaja), 12);
            using (var f = F(13f, true)) TextoC(g, Idioma.T(ops[i][1]), f, Color.White, rb);
            Zona(rb, ops[i][0]);
        }
        var rx = new RectangleF(W - 36, 12, 24, 24); Icono(g, "\uE711", rx.X + 12, rx.Y + 12, 10, Color.FromArgb(150, 154, 162)); Zona(rx, "del_cancel");
    }
    bool avisoGrab;   // chooser al tocar Grabar: pantalla completa o una parte
    void PedirGrab() {
        avisoMusica = false; avisoSaludo = false; arrastrando = false; avisoContador = false; avisoCaptura = false; avisoDelay = false; avisoGrab = true;
        avisoBoton = null; avisoAccion = null; modoAviso = true; hoverZ = null;
        avisoInicio = DateTime.UtcNow; avisoHasta = DateTime.UtcNow.AddSeconds(8);
        if (!Visible) { escondido = false; MostrarSuave(); }
        tObjetivo = 1; IniciarAnim();
    }
    void DibujarAvisoGrab(Graphics g, float W, float H) {
        using (var f = F(15f, true)) TextoC(g, Idioma.T("¿Qué querés grabar?"), f, Color.White, new RectangleF(0, 20, W, 24));
        string[][] ops = { new[] { "grab_full", "\uE7C8", "Pantalla completa" }, new[] { "grab_parte", "\uE7A8", "Una parte" } };
        float bw = 196, gap = 12, total = bw * 2 + gap, x0 = (W - total) / 2f, yb = 60;
        for (int i = 0; i < 2; i++) {
            var rb = new RectangleF(x0 + i * (bw + gap), yb, bw, 42);
            Caja(g, rb, hoverZ == ops[i][0] ? cCaja2 : (i == 0 ? TabCol : cCaja), 12);
            Icono(g, ops[i][1], rb.X + 28, rb.Y + 21, 14, Color.White);
            using (var f = F(13f, true)) Texto(g, Idioma.T(ops[i][2]), f, Color.White, rb.X + 46, rb.Y + 12);
            Zona(rb, ops[i][0]);
        }
        var rx = new RectangleF(W - 36, 12, 24, 24); Icono(g, "\uE711", rx.X + 12, rx.Y + 12, 10, Color.FromArgb(150, 154, 162)); Zona(rx, "grab_cancel");
    }
    void CancelarContador() {
        if (!avisoContador) return;
        contAlCero = null;   // que NO arranque la grabación
        Capturas.CancelarCuentaGrab();   // liberar el candado de grabación (si era la cuenta de grabar)
        if (tCont != null) tCont.Stop();
        SoltarEsc();
        contCerrando = true; avisoHasta = DateTime.MinValue; tObjetivo = 0; IniciarAnim();   // cierre animado, sin grabar
    }
    void AnimarContador() {
        if (!avisoContador && contAlCero == null) { tCont.Stop(); return; }
        if ((DateTime.UtcNow - contPaso).TotalSeconds >= 1.0) {
            contNum--; contPaso = DateTime.UtcNow;
            if (contNum < 1) { FinContador(); return; }
        }
        if (avisoContador && t > 0.5f) Pintar();   // mientras está desplegado, repintar para el anillo
    }
    void FinContador() {
        tCont.Stop();
        SoltarEsc();
        contCerrando = true; avisoHasta = DateTime.MinValue;
        tObjetivo = 0; IniciarAnim();   // cierre animado; al terminar (hook en Animar) se oculta y arranca a grabar
        // Respaldo: si otra cosa abre el notch justo ahora, el cierre no termina nunca; la captura o la grabación salen igual
        var r = new Timer { Interval = 900 };
        r.Tick += (s, e) => { r.Stop(); r.Dispose(); if (contNum < 1) { contCerrando = false; avisoContador = false; DispararContador(); } };
        r.Start();
    }
    void DispararContador() {
        var a = contAlCero; contAlCero = null;
        if (a != null) try { a(); } catch (Exception e) { Log.Error("cuenta regresiva: " + e.Message); }
    }
    void DibujarContador(Graphics g, float W, float H) {
        float cy = H / 2f, r = 22, cx = 44;
        float tp = (float)Math.Max(0, Math.Min(1, (DateTime.UtcNow - contPaso).TotalSeconds / 1.0));
        // Anillo pequeño con el número
        using (var pa = new Pen(Tinta(Color.FromArgb(55, 255, 255, 255)), 3f)) g.DrawEllipse(pa, cx - r, cy - r, r * 2, r * 2);
        using (var pp = new Pen(contNum <= 1 ? ColorTranslator.FromHtml("#FF4D4D") : ColorTranslator.FromHtml("#0A84FF"), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(pp, cx - r, cy - r, r * 2, r * 2, -90, -(float)(360.0 * (1 - tp)));
        float pulso = 1f - 0.1f * Suave(Math.Min(1f, tp * 3f));
        using (var f = F(19f * pulso, true)) TextoC(g, contNum.ToString(), f, Color.White, new RectangleF(cx - r, cy - r, r * 2, r * 2));
        // Mensaje
        float tx = cx + r + 16;
        using (var f = F(13.5f, true)) Texto(g, contTitulo, f, Color.White, tx, cy - 20);
        using (var f = F(10.5f)) Texto(g, Idioma.T("Cancelar con Esc"), f, Color.FromArgb(165, 170, 180), tx, cy + 2);
        // Botón Cancelar
        float bw = 116, bh = 34; var rb = new RectangleF(W - bw - 20, cy - bh / 2, bw, bh);
        Caja(g, rb, hoverZ == "cont_cancelar" ? cCaja2 : cCaja, 17);
        Icono(g, "\uE711", rb.X + 20, rb.Y + bh / 2, 11, Color.FromArgb(230, 120, 120));
        using (var f = F(12.5f, true)) Texto(g, Idioma.T("Cancelar"), f, Color.White, rb.X + 36, rb.Y + bh / 2 - 9);
        Zona(rb, "cont_cancelar");
    }
    // ---- Aviso de "Captura guardada" dentro del notch (miniatura + Editar / Texto / Carpeta / Borrar), con animación de abrir/cerrar.
    public void AvisoCapturaGuardada(string ruta) {
        if (!Habilitado || enJuego) return;
        if (t > 0 && !modoAviso) return;   // no interrumpir el notch abierto
        Bitmap mini = null;
        try { using (var b = Image.FromFile(ruta)) { float k = Math.Min(190f / b.Width, 104f / b.Height); mini = new Bitmap(b, Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k))); } } catch { }
        if (capMini != null && capMini != mini) { try { capMini.Dispose(); } catch { } }
        capRuta = ruta; capMini = mini;
        avisoMusica = false; avisoSaludo = false; arrastrando = false; avisoContador = false; avisoCaptura = true;
        avisoBoton = null; avisoAccion = null; avisoMini = null; hoverZ = null; modoAviso = true;
        avisoInicio = DateTime.UtcNow; avisoHasta = avisoInicio.AddSeconds(5);
        if (!Visible) { escondido = false; Show(); }
        tObjetivo = 1; IniciarAnim();
    }
    void CerrarAvisoCaptura() { avisoCaptura = false; modoAviso = false; avisoHasta = DateTime.MinValue; tObjetivo = 0; IniciarAnim(); }
    void DibujarAvisoCaptura(Graphics g, float W, float H) {
        float x0 = OREJA + 16, thW = 184, thH = H - 32;   // miniatura a la izquierda, con margen parejo
        var caja = new RectangleF(x0, 16, thW, thH);
        if (capMini != null) lock (capMini) {
            float ka = Math.Min(thW / capMini.Width, thH / capMini.Height), mw = capMini.Width * ka, mh = capMini.Height * ka;
            var rm = new RectangleF(caja.X + (thW - mw) / 2f, caja.Y + (thH - mh) / 2f, mw, mh);
            using (var pth = Redondo(rm, 10)) { var c = g.Clip; g.SetClip(pth); var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(capMini, rm); g.InterpolationMode = im; g.Clip = c; using (var pn = new Pen(Color.FromArgb(50, 255, 255, 255), 1f)) g.DrawPath(pn, pth); }
        }
        float tx = x0 + thW + 22, derecha = W - OREJA - 16;
        using (var f1 = F(16f, true)) TextoC(g, Idioma.T("¡Captura lista!"), f1, Color.White, new RectangleF(tx, 18, derecha - tx, 24));
        using (var f2 = F(11.5f)) TextoC(g, System.IO.Path.GetFileName(capRuta ?? ""), f2, Color.FromArgb(150, 154, 162), new RectangleF(tx, 44, derecha - tx, 18));
        // Botones: ícono arriba en un círculo tenue de su color, etiqueta abajo; borde sutil.
        var defs = new[] { new[] { "cap_editar", "\uE70F", "Editar", "#4FA8FF" }, new[] { "cap_texto", "\uE8D2", "Texto", "#4FD08C" }, new[] { "cap_carpeta", "\uE838", "Carpeta", "#F2C14E" }, new[] { "cap_borrar", "\uE74D", "Borrar", "#F2585B" } };
        int nb = defs.Length; float gap = 10, by = 76, bh = H - by - 14;
        float bw = (derecha - tx - gap * (nb - 1)) / nb;
        float bx = tx;
        foreach (var d in defs) {
            var r = new RectangleF(bx, by, bw, bh); var ac = ColorTranslator.FromHtml(d[3]);
            using (var pb = Redondo(r, 12)) using (var b = new SolidBrush(TemaH > 0 ? Vidrio(TemaH == 1 ? 1 : 0) : Color.FromArgb(30, 31, 36))) Velo(g, b, pb);
            float ccx = r.X + r.Width / 2f, icy = r.Y + 16;
            using (var cb = new SolidBrush(Color.FromArgb(38, ac))) g.FillEllipse(cb, ccx - 13, icy - 13, 26, 26);
            Icono(g, d[1], ccx, icy, 13, ac);
            using (var f3 = F(11f, true)) TextoC(g, Idioma.T(d[2]), f3, Color.FromArgb(235, 238, 244), new RectangleF(r.X, r.Bottom - 22, r.Width, 18));
            Zona(r, d[0]); bx += bw + gap;
        }
        var rc = new RectangleF(W - OREJA - 32, 12, 24, 24);
        Icono(g, "\uE711", rc.X + 12, rc.Y + 12, 10, Color.FromArgb(150, 154, 162)); Zona(rc, "cap_cerrar");
        Zona(caja, "cap_editar");   // clic en la miniatura también edita
    }
    void DibujarColapsado(Graphics g, float W) {
        superficies.Clear(); sobreFoto = false;
        float x0 = OREJA + 14, x1 = W - OREJA - 14, cy = CH / 2;
        var por = Media.Portada; var md = Media.Actual;
        var rp = new RectangleF(x0, cy - 12, 24, 24);
        if (por != null && md != null && md.Titulo != "") {
            using (var p = Redondo(rp, 6)) { var c = g.Clip; g.SetClip(p); lock (por) g.DrawImage(por, rp); g.Clip = c; }
        } else Icono(g, "\uE8D6", rp.X + 12, cy, 15, cGris);
        // Centro: hora, clima y temperaturas (lo que esté activado); el temporizador siempre se ve
        var ic = Clima.Actual;
        var piezas = new List<Action<float>>(); var anchos = new List<float>();
        using (var fh = F(15, true)) using (var fc = F(11, true)) {
            if (Temporizador.Activo) {
                // Actividad viva estilo isla dinámica: anillo de progreso + tiempo restante
                string hora = Temporizador.Restante(); float wh = g.MeasureString(hora, fh).Width; float ring = 22;
                anchos.Add(ring + 7 + wh);
                piezas.Add(px => {
                    float r = 8.5f, ccx = px + ring / 2f, ccy = cy;
                    using (var bp = new Pen(Color.FromArgb(70, 120, 128, 150), 3f)) g.DrawEllipse(bp, ccx - r, ccy - r, 2 * r, 2 * r);
                    float sweep = (float)(360.0 * Temporizador.FraccionRestante);
                    Color rc = Temporizador.Descanso ? ColorTranslator.FromHtml("#45B05E") : ColorTranslator.FromHtml("#3FA8D8");
                    if (sweep > 0.5f) using (var pp = new Pen(rc, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pp, ccx - r, ccy - r, 2 * r, 2 * r, -90, -sweep);
                    Texto(g, hora, fh, Color.White, px + ring + 7, cy - 11);
                });
            } else if (VerHora) {
                string hora = DateTime.Now.ToString("H:mm"); float wh = g.MeasureString(hora, fh).Width;
                anchos.Add(wh); piezas.Add(px => Texto(g, hora, fh, Color.White, px, cy - 11));
            }
            if (VerClima && ic != null) {
                string tc = Math.Round(ic.Temp) + "°"; float wt = g.MeasureString(tc, fh).Width;
                anchos.Add(20 + wt); piezas.Add(px => { iconos.DrawWeatherIcon(g, ic.Kind, px + 8, cy, 15); Texto(g, tc, fh, Color.White, px + 18, cy - 11); });
            }
            Action agSep = () => { anchos.Add(4); piezas.Add(px => { using (var bs = new SolidBrush(Tinta(Color.FromArgb(95, 255, 255, 255)))) g.FillEllipse(bs, px, cy - 2, 4, 4); }); };
            if (MostrarRed && VerClima && ic != null) agSep();   // clima | red
            var redItems = new[] { new { A = "\u2193", V = RedBajada }, new { A = "\u2191", V = RedSubida } };
            if (MostrarRed) for (int ri = 0; ri < redItems.Length; ri++) {
                var par = redItems[ri]; double v = Math.Max(0, par.V) / 8.0;   // Mbps -> MB/s (megabytes, como un gestor de descargas)
                string etq = par.A, val = v >= 100 ? v.ToString("N0") : v.ToString("N1"), un = ri == redItems.Length - 1 ? " MB/s" : "";
                float wa = g.MeasureString(etq, fh).Width, wv = g.MeasureString(val, fh).Width, wu = un == "" ? 0 : g.MeasureString(un, fc).Width;
                anchos.Add(wa + 4 + wv + wu + 1);
                piezas.Add(px => { Texto(g, etq, fh, cGris, px, cy - 11); Texto(g, val, fh, Color.White, px + wa + 4, cy - 11); if (un != "") Texto(g, un, fc, cGris, px + wa + 4 + wv + 1, cy - 6); });
            }
            if (MostrarTemps && (MostrarRed || (VerClima && ic != null))) agSep();   // red | temperaturas
            if (MostrarTemps) foreach (var par in new[] { new { N = "CPU", V = TempCpu }, new { N = "GPU", V = TempGpu } }) {
                if (par.V <= 0) continue;
                string nv = par.N, tv = Math.Round(par.V) + "°";
                float wn = g.MeasureString(nv, fc).Width, wv = g.MeasureString(tv, fh).Width;
                Color cv = par.V >= 85 ? cRojo : par.V >= 70 ? ColorTranslator.FromHtml("#FF9F43") : Color.White;
                anchos.Add(wn + wv + 6); piezas.Add(px => { Texto(g, nv, fc, cGris, px, cy - 7); Texto(g, tv, fh, cv, px + wn + 6, cy - 11); });
            }
            // Temporizador de apagado / reinicio: anillo que se va completando + tiempo restante
            if (ApagarActivo) {
                if (anchos.Count > 0) agSep();
                var rem = apagarCuando.Value - DateTime.Now; if (rem < TimeSpan.Zero) rem = TimeSpan.Zero;
                double tot = (apagarCuando.Value - apagarDesde).TotalSeconds; if (tot < 1) tot = 1;
                float frac = (float)Math.Max(0, Math.Min(1, 1 - rem.TotalSeconds / tot));   // crece a medida que pasa el tiempo
                string txt = ((int)rem.TotalMinutes) + ":" + rem.Seconds.ToString("00");
                float wh = g.MeasureString(txt, fh).Width; float ring = 22;
                Color rc = apagarModo == 2 ? ColorTranslator.FromHtml("#5CA0E0") : apagarModo == 1 ? ColorTranslator.FromHtml("#E08A3C") : ColorTranslator.FromHtml("#FF4D4D");
                anchos.Add(ring + 8 + wh + 1);
                piezas.Add(px => {
                    float r = 9f, ccx = px + ring / 2f, ccy = cy;
                    using (var bp = new Pen(Color.FromArgb(70, 120, 128, 150), 3f)) g.DrawEllipse(bp, ccx - r, ccy - r, 2 * r, 2 * r);
                    float sweep = 360f * frac;
                    if (sweep > 0.5f) using (var pp = new Pen(rc, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pp, ccx - r, ccy - r, 2 * r, 2 * r, -90, sweep);
                    Icono(g, apagarModo == 2 ? "\uE708" : apagarModo == 1 ? "\uE72C" : "\uE7E8", ccx, ccy, 8, rc);
                    Texto(g, txt, fh, Color.White, px + ring + 8, cy - 11);
                });
            }
            float sep = 18, total = anchos.Sum() + sep * Math.Max(0, anchos.Count - 1);
            float limIzq = OREJA + 14 + 24 + 20, limDer = W - OREJA - 14 - 26 - 20;   // deja aire para la carátula (izq) y las barritas de sonido (der)
            float xc = (limIzq + limDer) / 2 - total / 2;
            for (int i = 0; i < piezas.Count; i++) { piezas[i](xc); xc += anchos[i] + sep; }
        }
        // Barritas de sonido (rojas cuando suena algo)
        bool suena = md != null && md.Sonando;
        for (int i = 0; i < barras.Length; i++) {
            float h = Math.Max(3, (suena ? barras[i] : 0.15f) * 18), bx = x1 - 26 + i * 7;
            using (var p = Redondo(new RectangleF(bx, cy - h / 2, 3.5f, h), 1.75f)) using (var b = new SolidBrush(suena ? cRojo : Color.FromArgb(90, 90, 96))) g.FillPath(b, p);
        }
        DibujarLetraColapsada(g, W);   // letra de la canción (monitor inactivo), debajo de la barra
        DibujarMedidor(g, W);
    }

    // ---- notch desplegado
    void DibujarExpandido(Graphics g, float W, float H) {
        superficies.Clear(); sobreFoto = false;
        if (modoAviso) { if (avisoContador) DibujarContador(g, W, H); else if (avisoDelay) DibujarAvisoDelay(g, W, H); else if (avisoGrab) DibujarAvisoGrab(g, W, H); else if (avisoCaptura) DibujarAvisoCaptura(g, W, H); else if (avisoSaludo) DibujarSaludo(g, W, H); else if (avisoMusica) { sobreFoto = true; try { DibujarAvisoMusica(g, W, H); } finally { sobreFoto = false; } } else if (arrastrando) DibujarArrastre(g, W, H); else DibujarAviso(g, W, H); return; }
        if (ColorAnimOn && TemaH == 0) DibujarColorAnim(g, W, H); else DibujarTinte(g, W, H);
        DibujarPestanas(g, W, RectangleF.Empty);
        DibujarContenido(g, W, H);
        DibujarMedidor(g, W);
    }
    static readonly string[][] Tabs = { new[] { "inicio", "\uE80F", "Inicio" }, new[] { "clima", "\uE753", "Clima" }, new[] { "calendario", "\uE787", "Calendario" }, new[] { "recordatorios", "\uE823", "Recordatorios" }, new[] { "notas", "\uE70B", "Notas" }, new[] { "copiados", "\uE77F", "Copiados" }, new[] { "bandeja", "\uE7B8", "Bandeja" }, new[] { "casa", "\uE82F", "Casa" }, new[] { "sistema", "\uE713", "Sistema" } };
    // La solapa Casa viene apagada (pocos usuarios tienen luces inteligentes); se activa en Configuración
    string[][] TabsVis() {
        bool casa = cfg.Has("notch_casa") && cfg.B("notch_casa"), cop = !cfg.Has("portapapeles") || cfg.B("portapapeles");
        bool caja = cfg.Has("notch_bandeja") && cfg.B("notch_bandeja");
        bool sis = !cfg.Has("notch_sistema") || cfg.B("notch_sistema");
        return Tabs.Where(z => (z[0] != "casa" || casa) && (z[0] != "copiados" || cop) && (z[0] != "bandeja" || caja) && (z[0] != "sistema" || sis)).ToArray();
    }
    Dictionary<string, RectangleF> rectTabs = new Dictionary<string, RectangleF>();
    // Cada solapa tiene su color: tiñe la píldora, el resplandor, el borde y las tarjetas, así se sabe al instante dónde estás
    static readonly Dictionary<string, Color> ColTab = new Dictionary<string, Color> {
        { "inicio", ColorTranslator.FromHtml("#3B6FE0") }, { "clima", ColorTranslator.FromHtml("#3FA8D8") }, { "calendario", ColorTranslator.FromHtml("#E0574E") },
        { "recordatorios", ColorTranslator.FromHtml("#E08A3C") }, { "notas", ColorTranslator.FromHtml("#D8B43C") }, { "notificaciones", ColorTranslator.FromHtml("#5CA0E0") },
        { "copiados", ColorTranslator.FromHtml("#8A5CD0") }, { "bandeja", ColorTranslator.FromHtml("#3FAE9C") }, { "casa", ColorTranslator.FromHtml("#D85C9E") }, { "sistema", ColorTranslator.FromHtml("#6E7B8B") } };
    Color TabCol { get { if (TemaH > 0 && pestana == "sistema") return Color.FromArgb(58, 124, 200);   // el gris azulado de Sistema se perdía contra el paisaje
        Color c; return ColTab.TryGetValue(pestana ?? "", out c) ? c : ColTab["inicio"]; } }
    // Fondos de los botones: se pueden tintar con el color del fondo de pantalla (opción "botones_wallpaper")
    bool BotonesWallpaper { get { return !cfg.Has("botones_wallpaper") || cfg.B("botones_wallpaper"); } }
    public Color Tinte(Color baseCol, float k) {
        if (TemaH > 0 || cfg.S("tema") == "claro") return baseCol;
        string manual = cfg.S("color_botones");   // color fijo elegido por el usuario (tiene prioridad)
        if (!string.IsNullOrEmpty(manual)) { try { return Mezcla(baseCol, ColorTranslator.FromHtml(manual), 0.5f); } catch { } }
        if (BotonesWallpaper && !Acento.C1.IsEmpty) return Mezcla(baseCol, Acento.C1, k);   // si no, el color del wallpaper
        return baseCol;
    }
    Color cCaja { get { return TemaH > 0 ? Vidrio(0) : Tinte(cajaBase, 0.22f); } }
    Color cCaja2 { get { return TemaH > 0 ? Vidrio(1) : Tinte(caja2Base, 0.28f); } }
    // Resplandor del color de la solapa que baja desde arriba, tinte abajo y borde finito (como la vista previa)
    // Resplandor muy sutil del color de la solapa (recortado a la forma redondeada del notch). Se guarda dibujado para no frenar las animaciones
    Bitmap tinteCache; string tinteClave;
    void DibujarTinte(Graphics g, float W, float H) {
        if (TemaH > 0) return;
        string clave = pestana + "|" + W + "|" + H + "|" + esc;
        if (tinteCache == null || tinteClave != clave) {
            if (tinteCache != null) tinteCache.Dispose();
            tinteCache = new Bitmap((int)Math.Ceiling(W * esc), (int)Math.Ceiling(H * esc), PixelFormat.Format32bppPArgb); tinteClave = clave;
            using (var gt = Graphics.FromImage(tinteCache)) {
                gt.SmoothingMode = SmoothingMode.AntiAlias; gt.ScaleTransform(esc, esc);
                var c = TabCol;
                using (var cuerpo = FormaCuerpo(W, H, RadioCuerpo())) gt.SetClip(cuerpo);
                using (var b = new SolidBrush(Color.FromArgb(0, c))) gt.FillRectangle(b, 0, 0, W, H);   // estilo Android: un tono parejo, sin brillos
            }
        }
        var st = g.Save(); g.ResetTransform(); g.DrawImageUnscaled(tinteCache, 0, 0); g.Restore(st);
    }
    // Degradé de color que llena el cuerpo del notch y va cambiando de tono (detrás de las tarjetas, más fuerte abajo)
    void DibujarColorAnim(Graphics g, float W, float H) {
        var c = AccentAnim();
        var cl = g.Clip; using (var cuerpo = FormaCuerpo(W, H, RadioCuerpo())) g.SetClip(cuerpo);
        // Una luz circular que nace en la base del notch y sube: más intensa abajo, se apaga hacia arriba
        float cx = W / 2f, cy = H + H * 0.05f;          // centro justo debajo del borde inferior
        float rx = W * 0.70f, ry = H * 0.72f;              // la luz llega hasta ~la mitad del notch, no hasta arriba
        using (var gp = new GraphicsPath()) {
            gp.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
            using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(84, c), SurroundColors = new[] { Color.FromArgb(0, c) } }) { pb.CenterPoint = new PointF(cx, cy); g.FillPath(pb, gp); }
        }
        // núcleo un poco más vivo, bien abajo al centro
        using (var gp = new GraphicsPath()) {
            float r2 = W * 0.34f;
            gp.AddEllipse(cx - r2, cy - r2 * 1.0f, r2 * 2, r2 * 2.0f);
            using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(46, c), SurroundColors = new[] { Color.FromArgb(0, c) } }) { pb.CenterPoint = new PointF(cx, cy); g.FillPath(pb, gp); }
        }
        g.Clip = cl;
    }
    void Pildora(Graphics g, RectangleF r) {
        // Puntito debajo del nombre, con el color animado
        var c = ColorAnimOn ? AccentAnim() : TabCol; float d = 6;
        using (var gp = new GraphicsPath()) { gp.AddEllipse(r.X + r.Width / 2 - d, r.Bottom + 1 - d, d * 2, d * 2); using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(70, c), SurroundColors = new[] { Color.FromArgb(0, c) } }) g.FillPath(pb, gp); }
        using (var b = new SolidBrush(c)) g.FillEllipse(b, r.X + r.Width / 2 - d / 2, r.Bottom, d, d);
    }
    // pill vacía = píldora quieta en la solapa elegida; si no, se dibuja donde diga la animación.
    // Estilo macOS: control segmentado; si no entran todas con nombre, las otras muestran solo su ícono (de su color)
    Timer tColor;
    bool ColorAnimOn { get { return !cfg.Has("notch_color") || cfg.B("notch_color"); } }
    // El color del notch es el de la solapa actual, y hace una transición suave al cambiar de solapa
    Color accentCur = ColorTranslator.FromHtml("#3B6FE0"); DateTime accentT = DateTime.UtcNow;
    Color AccentAnim() {
        Color target; if (!ColTab.TryGetValue(pestana ?? "inicio", out target)) target = ColTab["inicio"];
        var now = DateTime.UtcNow; double dt = (now - accentT).TotalSeconds; accentT = now;
        float k = 1f - (float)Math.Exp(-dt / 0.16);   // constante de tiempo ~0,16 s
        accentCur = Mezcla(accentCur, target, Math.Max(0, Math.Min(1, k)));
        return accentCur;
    }
    bool AccentEnTransicion { get { Color t2; if (!ColTab.TryGetValue(pestana ?? "inicio", out t2)) t2 = ColTab["inicio"]; return Math.Abs(accentCur.R - t2.R) + Math.Abs(accentCur.G - t2.G) + Math.Abs(accentCur.B - t2.B) > 6; } }
    static Graphics gMedir; static Bitmap bmpMedir;
    Graphics Medidor() { if (gMedir == null) { bmpMedir = new Bitmap(1, 1); gMedir = Graphics.FromImage(bmpMedir); } return gMedir; }
    // Calcula la posición de cada solapa: la activa es ancha (ícono + texto), el resto son cuadritos de ícono.
    Dictionary<string, RectangleF> LayoutTabs(Graphics g, string activa, float W, out float iconCell, out float textW, out string etiqueta) {
        float x0 = OREJA + 20, x1 = W - OREJA - 18, y = 13, alto = 32;
        var vis = TabsVis();
        var at = vis.FirstOrDefault(z => z[0] == activa);
        etiqueta = at != null ? Idioma.T(at[2]) : "";
        using (var f = F(13.5f, true)) textW = g.MeasureString(etiqueta, f).Width;
        float disp = (x1 - 84) - x0, gap = 4, pad = 16; iconCell = 38; float wideW = iconCell + textW + pad;
        float need = wideW + (vis.Length - 1) * (iconCell + gap);
        if (need > disp && vis.Length > 1) iconCell = Math.Max(26, (disp - wideW - (vis.Length - 1) * gap) / (vis.Length - 1));
        var d = new Dictionary<string, RectangleF>(); float px = x0;
        foreach (var tab in vis) { float tw = tab[0] == activa ? iconCell + textW + pad : iconCell; d[tab[0]] = new RectangleF(px, y, tw, alto); px += tw + gap; }
        return d;
    }
    void DibujarPestanas(Graphics g, float W, RectangleF pill) {
        if (!TabsVis().Any(z => z[0] == pestana)) pestana = "inicio";
        float iconCell, textW; string etiqueta;
        rectTabs = LayoutTabs(g, pestana, W, out iconCell, out textW, out etiqueta);
        Pildora(g, pill.IsEmpty ? rectTabs[pestana] : pill);
        bool trans = !pill.IsEmpty;   // durante la transición los iconos no cambian: se cachean y solo se mueve la píldora
        if (trans) {
            string clave = (int)Math.Ceiling(W * esc) + "|" + pestana + "|" + (fijado ? 1 : 0) + "|" + TabsVis().Length + "|" + esc + "|" + TemaH;
            if (pestCache == null || pestClave != clave) {
                if (pestCache != null) pestCache.Dispose();
                int pw = Math.Max(1, (int)Math.Ceiling(W * esc)), phh = Math.Max(1, (int)Math.Ceiling(50 * esc));
                pestCache = new Bitmap(pw, phh, PixelFormat.Format32bppPArgb); pestClave = clave;
                using (var gc = Graphics.FromImage(pestCache)) { gc.SmoothingMode = SmoothingMode.AntiAlias; gc.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; gc.ScaleTransform(esc, esc); DibujarIconosPestanas(gc, W, iconCell, etiqueta, true, false); }
            }
            var st = g.Save(); g.ResetTransform(); g.DrawImageUnscaled(pestCache, 0, 0); g.Restore(st);
            DibujarIconosPestanas(g, W, iconCell, etiqueta, false, true);   // solo registra las zonas (barato), sin dibujar
        } else DibujarIconosPestanas(g, W, iconCell, etiqueta, true, true);
    }
    Bitmap pestCache; string pestClave;
    void DibujarIconosPestanas(Graphics g, float W, float iconCell, string etiqueta, bool dibujar, bool zonas) {
        float x1 = W - OREJA - 18, y = 13, alto = 32;
        foreach (var tab in TabsVis()) {
            var r = rectTabs[tab[0]]; bool act = tab[0] == pestana;
            if (dibujar) {
                var ci = act ? Color.White : cGris;
                if (act) {
                    Icono(g, tab[1], r.X + iconCell / 2 + 3, r.Y + alto / 2, 16f, ci);
                    using (var f = F(13.5f, true)) Texto(g, etiqueta, f, ci, r.X + iconCell + 4, r.Y + alto / 2 - 10);
                } else Icono(g, tab[1], r.X + r.Width / 2, r.Y + alto / 2, 16f, ci);
            }
            if (zonas) Zona(r, tab[0]);
        }
        var rf = new RectangleF(x1 - 76, y - 1, 34, 34);
        if (dibujar) { if (fijado) Caja(g, rf, cCaja2, 17); Icono(g, fijado ? "\uE840" : "\uE718", rf.X + 17, rf.Y + 17, 15, fijado ? Color.White : cGris); }
        if (zonas) Zona(rf, "fijar");
        var rc = new RectangleF(x1 - 36, y - 1, 34, 34);
        if (dibujar) Icono(g, "\uE713", rc.X + 17, rc.Y + 17, 15, cGris);
        if (zonas) Zona(rc, "config");
    }
    void DibujarContenido(Graphics g, float W, float H) {
        superficies.Clear(); sobreFoto = false;
        float x0 = OREJA + 18, x1 = W - OREJA - 18, y = 58;
        if (pestana == "clima") DibujarSoloClima(g, x0, y, x1 - x0, H - y - 16);
        else if (pestana == "calendario") DibujarCalendario(g, x0, y, x1 - x0, H - y - 16);
        else if (pestana == "recordatorios") DibujarRecordatorios(g, x0, y, x1 - x0, H - y - 16);
        else if (pestana == "notas") DibujarNotas(g, x0, y, x1 - x0, H - y - 16);
        else if (pestana == "notificaciones") DibujarNotificaciones(g, x0, y, x1 - x0, H - y - 16);
        else if (pestana == "casa") DibujarCasa(g, x0, y, x1 - x0, H - y - 16);
        else if (pestana == "copiados") DibujarCopiados(g, x0, y, x1 - x0, H - y - 16);
        else if (pestana == "bandeja") DibujarBandeja(g, x0, y, x1 - x0, H - y - 16);
        else if (pestana == "sistema") DibujarSistema(g, x0, y, x1 - x0, H - y - 16);
        else DibujarInicio(g, x0, y, x1 - x0, H - y - 16);
    }
    static Color Mezcla(Color a, Color b, float k) { k = Math.Max(0, Math.Min(1, k)); return Color.FromArgb((int)(a.A + (b.A - a.A) * k), (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k)); }
    static RectangleF Mezcla(RectangleF a, RectangleF b, float k) { return new RectangleF(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Width + (b.Width - a.Width) * k, a.Height + (b.Height - a.Height) * k); }

    // ---------------------------------------------------------------- transición entre solapas
    float tabK = 1; int tabDir = 1; Bitmap tabViejo, tabNuevo; RectangleF pillDesde, pillHasta; DateTime tabInicio; Timer tTab; bool pillSolo; Bitmap cacheCont; int animPw, animPh;
    // Cachea cuerpo + tinte + contenido (sin pestañas) para animar solo la píldora encima
    // Renderiza SOLO el contenido (sin cuerpo ni pestañas) al tamaño FINAL de la solapa destino.
    // Durante la animación de alto se "revela" con un recorte creciente, así cada cuadro es un blit barato (fluido).
    void LiberarCacheCont() { if (!pillSolo && grandeK == grandeObj && climaK == climaObj && cacheCont != null) { cacheCont.Dispose(); cacheCont = null; } }
    void ConstruirCacheCont() {
        try {
            float gk = grandeK, ck = climaK;
            grandeK = grandeObj; climaK = climaObj;   // tamaño final
            float W = Ancho(), H = Alto(), HV = H + SOM;
            int pw = Math.Max(1, (int)Math.Ceiling(W * esc)), ph = Math.Max(1, (int)Math.Ceiling(HV * esc));
            if (cacheCont == null || cacheCont.Width != pw || cacheCont.Height != ph) { if (cacheCont != null) cacheCont.Dispose(); cacheCont = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb); }
            using (var g = Graphics.FromImage(cacheCont)) {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.CompositingQuality = CompositingQuality.HighQuality;
                g.ScaleTransform(esc, esc);
                var z0 = new List<KeyValuePair<RectangleF, string>>(zonas); var zv = zonaVolumen; var zp = zonaProgreso;
                DibujarContenido(g, W, H);
                zonas = z0; zonaVolumen = zv; zonaProgreso = zp;
            }
            grandeK = gk; climaK = ck;   // volver al valor actual (anima desde acá)
        } catch { if (cacheCont != null) { cacheCont.Dispose(); cacheCont = null; } }
    }
    Bitmap FotoContenido() {
        float W = EW + OREJA * 2, H = EH;
        var b = new Bitmap((int)Math.Ceiling(W * esc), (int)Math.Ceiling(H * esc), PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(b)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(esc, esc);
            // Fondo transparente: así durante el cambio de solapa se sigue viendo el resplandor de color
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            DibujarContenido(g, W, H);
        }
        return b;
    }
    DateTime notiEntrada = DateTime.MinValue;
    void CambiarPestana(string a) {
        if (a == pestana) return;
        if (verProc) CerrarProcesos();
        if (a != "copiados") copSel = -1;   // limpiar la selección de teclado al salir de Copiados
        OcultarVistaPrevia();
        if (copEditId != null) CerrarEdicionCopiado();
        if (a == "notificaciones") notiEntrada = DateTime.UtcNow;
        if (buscando) CerrarBuscador();
        int iv = Array.FindIndex(Tabs, z => z[0] == pestana), inu = Array.FindIndex(Tabs, z => z[0] == a);
        // Píldora: deslizamiento entre la solapa vieja y la nueva (incluso cuando el contenido cambia de alto, donde no se puede deslizar el contenido)
        float Wtab = EWm + OREJA * 2; var gm = Medidor(); float ic0, tw0; string e0;
        var layV = LayoutTabs(gm, pestana, Wtab, out ic0, out tw0, out e0); pillDesde = layV.ContainsKey(pestana) ? layV[pestana] : RectangleF.Empty;
        // Si cambia el alto (copiados/clima/calendario) o el notch está animándose: solo desliza la píldora, el contenido cambia directo
        bool distintoAlto = t < 1 || modoAviso || pestana == "copiados" || a == "copiados" || pestana == "clima" || a == "clima" || pestana == "calendario" || a == "calendario" || pestana == "sistema" || a == "sistema";
        if (distintoAlto) {
            pestana = a; bandejaPag = 0; copPag = 0;
            var layN0 = LayoutTabs(gm, a, Wtab, out ic0, out tw0, out e0); pillHasta = layN0.ContainsKey(a) ? layN0[a] : pillDesde;
            if (tabViejo != null) { tabViejo.Dispose(); tabViejo = null; } if (tabNuevo != null) { tabNuevo.Dispose(); tabNuevo = null; }
            int phAntes = Math.Max(1, (int)Math.Ceiling((Alto() + SOM) * esc)), pwAntes = Math.Max(1, (int)Math.Ceiling(Ancho() * esc));
            ActualizarGrande();   // fija los objetivos de alto y arranca tAnim para animar el alto
            if (t >= 1 && !modoAviso) {
                ConstruirCacheCont();   // contenido al tamaño final (se revela al crecer)
                // ventana fija en el alto máximo de la transición (no se redimensiona por cuadro)
                animPh = Math.Max(phAntes, cacheCont != null ? cacheCont.Height : phAntes);
                animPw = Math.Max(pwAntes, cacheCont != null ? cacheCont.Width : pwAntes);
                pillSolo = cacheCont != null; tabDir = inu >= iv ? 1 : -1; tabK = 0; tabInicio = DateTime.UtcNow; TimerFino(true); tTab.Start();
            }
            Pintar(); return;
        }
        if (tabViejo != null) tabViejo.Dispose(); if (tabNuevo != null) tabNuevo.Dispose();
        var z0 = new List<KeyValuePair<RectangleF, string>>(zonas);
        try {
            tabViejo = FotoContenido();
            pestana = a;
            tabNuevo = FotoContenido();
            if (dViejo != null) dViejo.Dispose(); if (dNuevo != null) dNuevo.Dispose();
            dViejo = new DibImg(tabViejo); dNuevo = new DibImg(tabNuevo);
            var layN = LayoutTabs(gm, a, Wtab, out ic0, out tw0, out e0); pillHasta = layN.ContainsKey(a) ? layN[a] : pillDesde;
        } catch { tabViejo = tabNuevo = null; pestana = a; }
        zonas = z0; pillSolo = false;
        tabDir = inu >= iv ? 1 : -1; tabK = 0; tabInicio = DateTime.UtcNow;
        hoverZ = null; hoverK = 0; hoverViejoK = 0;
        TimerFino(true); tTab.Start(); Pintar();
    }
    void PegarDesplazado(Graphics g, Bitmap c, float dx, float alfa, RectangleF clip) {
        if (alfa <= 0.02f) return;
        var st = g.Save(); g.ResetTransform(); SinAclarar(g);
        using (var cp = Redondo(new RectangleF(clip.X * esc, clip.Y * esc, clip.Width * esc, clip.Height * esc), 16 * esc)) g.SetClip(cp);
        g.DrawImage(c, new Rectangle((int)(dx * esc), 0, c.Width, c.Height), 0, 0, c.Width, c.Height, GraphicsUnit.Pixel, Alfa(alfa));
        g.Restore(st);
    }

    // ---------------------------------------------------------------- brillo al pasar el mouse y al tocar
    string hoverZ; RectangleF hoverR, hoverViejoR, pressR; float hoverK, hoverViejoK, pressK; Timer tHover; bool hoverEsTab, hoverViejoEsTab, pressEsTab;
    void Encima(MouseEventArgs e) {
        if (t < 1 || modoAviso || tabK < 1) return;
        var p = new PointF(e.X / esc, e.Y / esc);
        string z = null; RectangleF r = RectangleF.Empty;
        for (int i = zonas.Count - 1; i >= 0; i--) if (zonas[i].Key.Contains(p)) { z = zonas[i].Value; r = zonas[i].Key; break; }
        if (z == hoverZ && r == hoverR) return;
        if (hoverZ != null) { hoverViejoR = hoverR; hoverViejoK = hoverK; hoverViejoEsTab = hoverEsTab; }
        hoverZ = z; hoverR = r; hoverK = 0; hoverEsTab = z != null && Tabs.Any(tt => tt[0] == z);
        Cursor = z != null ? Cursors.Hand : Cursors.Default;
        tHover.Start();
        ActualizarVistaPrevia(e.Location);
    }
    VistaPrevia vistaPrevia; AccionCarpeta accionCarpeta;
    // Según el ítem bajo el mouse en Copiados: foto → ventanita de vista previa; carpeta → ventanita con "Abrir carpeta" / "Copiar ruta"
    // Retardo de ~1.5s antes de mostrar la vista previa / la ventanita de acciones
    string prevPend, prevMostrado; Point prevPendCli; DateTime prevPendDesde = DateTime.MinValue;
    const double RETARDO_PREVIA = 1500;
    void ActualizarVistaPrevia(Point cli) {
        string hz = (pestana == "copiados" && t >= 1 && !modoAviso && hoverZ != null && hoverZ.StartsWith("cop:")) ? hoverZ : null;
        if (hz == null) { if (prevMostrado != null || prevPend != null) OcultarVistaPrevia(); prevPend = null; prevMostrado = null; return; }
        if (hz == prevMostrado) { prevPendCli = cli; MostrarItemPrevia(hz, cli); return; }   // ya visible: seguir la posición
        if (hz == prevPend) { prevPendCli = cli; return; }                                    // esperando el retardo
        if (prevMostrado != null) OcultarVistaPrevia();                                        // ítem nuevo: ocultar lo anterior y contar de cero
        prevMostrado = null; prevPend = hz; prevPendCli = cli; prevPendDesde = DateTime.UtcNow;
    }
    // Chequeo periódico (desde RevisarMouse): muestra lo pendiente una vez pasado el retardo
    void RevisarRetardoPrevia() {
        if (prevPend != null && prevMostrado == null && (DateTime.UtcNow - prevPendDesde).TotalMilliseconds >= RETARDO_PREVIA) {
            prevMostrado = prevPend; prevPend = null;
            try { MostrarItemPrevia(prevMostrado, prevPendCli); } catch { }
        }
    }
    void MostrarItemPrevia(string hz, Point cli) {
        ItemCopiado it = Portapapeles.Obtener(hz.Substring(4));
        bool fotoArch = it != null && it.EsArchivo && Portapapeles.EsFotoArchivo(it);   // archivo de imagen en disco (tiene carpeta)
        bool clipImg = it != null && it.EsImagen && !it.EsArchivo;                       // imagen copiada al portapapeles (sin archivo externo)
        bool carpeta = it != null && it.EsArchivo && !Portapapeles.EsFotoArchivo(it);    // carpetas y archivos no-imagen
        // Imagen copiada al portapapeles con su .png guardado: ventanita con previsualización grande + botón para abrir la carpeta de destino.
        string rutaClip = clipImg ? Portapapeles.RutaImagenCopiada(it) : null;
        bool clipConArchivo = rutaClip != null;
        // Imagen del portapapeles sin .png (raro): vista previa grande (tooltip transparente)
        if (clipImg && !clipConArchivo) {
            Bitmap pv = null; try { pv = Portapapeles.PreviewDe(it); } catch { }
            if (pv != null) { try { if (vistaPrevia == null || vistaPrevia.IsDisposed) vistaPrevia = new VistaPrevia(); vistaPrevia.Mostrar(pv, Idioma.T("Imagen") + "  " + it.Texto, PointToScreen(cli)); } catch { } }
            else try { if (vistaPrevia != null && !vistaPrevia.IsDisposed) vistaPrevia.Ocultar(); } catch { }
        } else try { if (vistaPrevia != null && !vistaPrevia.IsDisposed) vistaPrevia.Ocultar(); } catch { }
        // Carpetas, archivos no-imagen, fotos-archivo e imágenes copiadas: ventanita con botones (fotos e imágenes con miniatura arriba)
        if (carpeta || fotoArch || clipConArchivo) {
            try {
                if (accionCarpeta == null || accionCarpeta.IsDisposed) accionCarpeta = new AccionCarpeta();
                Bitmap mini = null; if (fotoArch || clipConArchivo) try { mini = Portapapeles.PreviewDe(it); } catch { }
                string ruta = clipConArchivo ? rutaClip : it.Archivo.Split('\n')[0];
                accionCarpeta.Mostrar(ruta, it.Texto, clipConArchivo ? false : it.EsCarpeta, mini, clipConArchivo, PointToScreen(cli));
            } catch { }
        } else try { if (accionCarpeta != null && !accionCarpeta.IsDisposed) accionCarpeta.PedirOcultar(); } catch { }
    }
    void OcultarVistaPrevia() {
        prevPend = null; prevMostrado = null;
        try { if (vistaPrevia != null && !vistaPrevia.IsDisposed) vistaPrevia.Ocultar(); } catch { }
        try { if (accionCarpeta != null && !accionCarpeta.IsDisposed) accionCarpeta.PedirOcultar(); } catch { }
    }
    void AnimarHover() {
        bool sigue = false;
        if (hoverZ != null && hoverK < 1) { hoverK = Math.Min(1, hoverK + 0.16f); sigue = true; }
        if (hoverViejoK > 0) { hoverViejoK = Math.Max(0, hoverViejoK - 0.12f); sigue = true; }
        if (pressK > 0) { pressK = Math.Max(0, pressK - 0.07f); sigue = true; }
        PintarRapido();
        if (!sigue) tHover.Stop();
    }
    void DibujarHover(Graphics g) {
        if (t < 1 || modoAviso) return;
        Action<RectangleF, float, int> luz = (r, k, a) => {
            if (k <= 0.01f || r.IsEmpty) return;
            float rad = Math.Min(14, Math.Min(r.Width, r.Height) / 2);
            using (var p = Redondo(r, rad)) {
                using (var b = new SolidBrush(TemaH == 1 ? Color.FromArgb((int)(a * k), 30, 50, 90) : Color.FromArgb((int)(a * k), 255, 255, 255))) Velo(g, b, p);
            }
        };
        float kk = Suave(hoverK);
        if (hoverZ != null && !hoverEsTab) luz(hoverR, kk, 16);   // sin burbuja en las solapas: solo queda el punto de color
        if (!hoverViejoEsTab) luz(hoverViejoR, hoverViejoK, 16);
        if (!pressEsTab) luz(pressR, pressK, 46);
    }

    // ---------------------------------------------------------------- avisos de Windows (descargas, mensajes…)
    bool modoAviso, toastVisible; DateTime avisoHasta, avisoInicio, avisoLeido = DateTime.MinValue;
    string avisoApp = "", avisoTitulo = "", avisoTexto = "";
    // ---- Canción nueva: aviso con la carátula de fondo y los botones de la música
    bool avisoMusica; string ultimaCancion; DateTime likeDesde = DateTime.MinValue;
    void RevisarCancion() {
        if (Capturas.Grabando) return;   // al grabar, el grabador registra una sesión de media: no mostrar el aviso de "canción nueva"
        var md = Media.Actual;
        if (md == null || string.IsNullOrEmpty(md.Titulo)) return;
        string clave = md.Titulo + "|" + md.Artista;
        if (clave == ultimaCancion) return;
        bool primera = ultimaCancion == null; ultimaCancion = clave;
        if (primera || !md.Sonando || Secundario) return;
        if (cfg.Has("notch_aviso_musica") && !cfg.B("notch_aviso_musica")) return;
        if (Media.EsDeNavegador(md)) return;   // no avisar con videos del navegador (YouTube, TikTok, etc.)
        if (!Habilitado || enJuego || (t > 0 && !modoAviso)) return;
        avisoMusica = true; avisoTitulo = md.Titulo; avisoApp = md.Artista; avisoTexto = md.App;
        Notificaciones.Agregar(md.Titulo, md.Artista + (md.App != "" ? "  ·  " + md.App : ""), "\uE8D6", true);
        avisoInicio = DateTime.UtcNow; avisoHasta = avisoInicio.AddSeconds(5);
        if (modoAviso && t > 0) { IniciarAnim(); return; }
        modoAviso = true; hoverZ = null;
        if (!Visible) Show();
        tObjetivo = 1; IniciarAnim();
    }
    // Color más vivo de la carátula (se calcula una vez por carátula)
    Bitmap colorDe; Color colorCar = ColorTranslator.FromHtml("#2FA8E8");
    Color ColorDeCaratula(Bitmap por) {
        if (por == null) return ColorTranslator.FromHtml("#2FA8E8");
        if (por == colorDe) return colorCar;
        colorDe = por;
        try {
            using (var chico = new Bitmap(16, 16)) {
                lock (por) using (var g = Graphics.FromImage(chico)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(por, 0, 0, 16, 16); }
                double r = 0, gg = 0, b = 0, peso = 0;
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) {
                    var c = chico.GetPixel(x, y);
                    float sat = c.GetSaturation(), bri = c.GetBrightness();
                    double w = sat * sat * (bri > 0.15 && bri < 0.92 ? 1 : 0.05) + 0.001;
                    r += c.R * w; gg += c.G * w; b += c.B * w; peso += w;
                }
                var col = Color.FromArgb((int)(r / peso), (int)(gg / peso), (int)(b / peso));
                // Que no quede ni muy oscuro ni gris: se aviva un poco
                float h = col.GetHue(), sa = Math.Max(0.55f, col.GetSaturation()), l = Math.Max(0.45f, Math.Min(0.62f, col.GetBrightness()));
                colorCar = DesdeHsl(h, sa, l);
            }
        } catch { colorCar = ColorTranslator.FromHtml("#2FA8E8"); }
        return colorCar;
    }
    static Color DesdeHsl(float h, float s, float l) {
        Func<float, float, float, float> f = (p, q, t) => { if (t < 0) t += 1; if (t > 1) t -= 1; if (t < 1f / 6) return p + (q - p) * 6 * t; if (t < 0.5f) return q; if (t < 2f / 3) return p + (q - p) * (2f / 3 - t) * 6; return p; };
        float q2 = l < 0.5f ? l * (1 + s) : l + s - l * s, p2 = 2 * l - q2, hh = h / 360f;
        return Color.FromArgb((int)(255 * f(p2, q2, hh + 1f / 3)), (int)(255 * f(p2, q2, hh)), (int)(255 * f(p2, q2, hh - 1f / 3)));
    }
    // ---------------------------------------------------------------- historial del portapapeles
    int copPag = 0; DateTime ruedaCop = DateTime.MinValue;
    int copSel = -1, copFilas = 1, copPorPag = 2;   // navegación con teclado (tipo Ditto): ítem seleccionado + geometría de la grilla
    // Mover la selección con las flechas (dLin = arriba/abajo dentro de la columna; dCol = saltar de columna). Devuelve true si lo manejó.
    public bool NavegarCopiados(int dLin, int dCol) {
        if (pestana != "copiados" || modoAviso || t < 1) return false;
        var l = Filtrar(Portapapeles.Lista(), z => z.Texto); if (l.Count == 0) return false;
        if (copSel < 0) copSel = 0; else copSel += dLin + dCol * Math.Max(1, copFilas);
        copSel = Math.Max(0, Math.Min(l.Count - 1, copSel));
        copPag = copSel / Math.Max(1, copPorPag);
        Pintar(); return true;
    }
    // Enter: elegir (volver a copiar) el ítem seleccionado y cerrar
    public bool ElegirCopiadoSeleccionado() {
        if (pestana != "copiados" || modoAviso || t < 1) return false;
        var l = Filtrar(Portapapeles.Lista(), z => z.Texto); if (copSel < 0 || copSel >= l.Count) return false;
        var elegido = l[copSel]; Portapapeles.Copiar(elegido); if (buscando) CerrarBuscador(); CerrarAnimado(); return true;
    }
    // El mouse está sobre la vista previa flotante o la ventanita de acciones del notch
    bool SobrePopup(PT p) {
        try { if (vistaPrevia != null && !vistaPrevia.IsDisposed && vistaPrevia.Visible && vistaPrevia.Bounds.Contains(p.x, p.y)) return true; } catch { }
        try { if (accionCarpeta != null && !accionCarpeta.IsDisposed && accionCarpeta.Visible && accionCarpeta.Bounds.Contains(p.x, p.y)) return true; } catch { }
        return false;
    }
    // ---------------------------------------------------------------- Caja fuerte (contraseñas con PIN)
    // ---- Buscador dentro del notch (lupa). Filtra la lista y, mientras busca, el notch se agranda.
    List<T> Filtrar<T>(List<T> lista, Func<T, string> texto) {
        if (!buscando || busqueda.Trim() == "") return lista;
        var qs = busqueda.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return lista.Where(e => { string t = (texto(e) ?? "").ToLowerInvariant(); return qs.All(q => t.Contains(q)); }).ToList();
    }
    void DibujarBarraBusqueda(Graphics g, float x, float y, float w) {
        var r = new RectangleF(x, y, w, 38); Caja(g, r, cCaja, 12);
        Icono(g, "\uE721", r.X + 22, r.Y + 19, 14, cGris);
        if (busqueda == "") using (var f = F(14)) TextoC(g, Idioma.T("Escribí para buscar…"), f, cGris, new RectangleF(r.X + 42, r.Y, r.Width - 90, 38), false);
        var rx = new RectangleF(r.Right - 38, r.Y + 7, 24, 24); if (busqueda != "") { Icono(g, "\uE711", rx.X + 12, rx.Y + 12, 11, cGris); Zona(rx, "buscar_borrar"); }
    }
    void AlternarBuscador() {
        if (buscando) { CerrarBuscador(); return; }
        buscando = true; buscAbierta = DateTime.UtcNow; busqueda = ""; bandejaPag = 0; copPag = 0;
        ActualizarGrande(); Pintar();
        try { if (buscForm == null || buscForm.IsDisposed) buscForm = new BuscadorNotch(this); buscForm.Mostrar(); UbicarBuscador(); } catch { }
    }
    DateTime buscAbierta = DateTime.MinValue;
    // Esc en la búsqueda (archivos con Alt+Espacio o lupa del portapapeles con Alt+S): cierra la búsqueda y todo el notch
    public void EscBusqueda() {
        CerrarBuscador();
        porAtajo = false; fijado = false; pendienteBuscar = false; pendienteLupa = false; tObjetivo = 0; IniciarAnim();
    }
    // Clic afuera: si estaba la búsqueda de archivos abierta, cerrar el notch (no dejarlo abierto sin usar)
    public void BusquedaPerdioFoco() {
        // Solo la búsqueda de archivos (Alt+Espacio) se cierra al perder el foco.
        // La lupa del portapapeles (Alt+S) NO: el foco rebota al venir del atajo global y cerraba la solapa sola.
        // El portapapeles se cierra con Alt+S de nuevo, Esc, un clic afuera (ver CerrarCopiadosAfuera), tocando otra solapa o un ítem.
        if (!buscArch) return;
        if ((DateTime.UtcNow - buscAbierta).TotalMilliseconds < 900) return;
        try { BeginInvoke((Action)(() => { if (!buscArch) return; CerrarBuscador(); porAtajo = false; fijado = false; pendienteBuscar = false; pendienteLupa = false; tObjetivo = 0; IniciarAnim(); })); } catch { }
    }
    public void CerrarBuscador() {
        buscando = false; busqueda = ""; buscArch = false; busqArch = ""; archGen++;
        try { if (buscForm != null && !buscForm.IsDisposed) buscForm.Ocultar(); } catch { }
        ActualizarGrande(); Pintar();
    }
    public void TextoBusqueda(string t) { if (buscArch) { busqArch = t ?? ""; LanzarBusquedaArch(); return; } busqueda = t ?? ""; bandejaPag = 0; copPag = 0; copSel = 0; Pintar(); }
    void UbicarBuscador() {
        if (buscForm == null || buscForm.IsDisposed || (!buscando && !buscArch)) return;
        var m = Monitor().Bounds; float w = Ancho() * esc, h = Alto() * esc;
        int sx = (int)(m.Left + (m.Width - w) / 2f), sy = m.Top;
        float bx = (OREJA + 18) * esc, bw = (Ancho() - (OREJA + 18) * 2) * esc;
        float by = buscArch ? 58 * esc : (58 + 40) * esc;
        buscForm.Colores(Solido(cCaja, by / esc + 19), LetraCampo);   // del mismo color que la barra, también cuando se tiñe con el fondo de pantalla
        buscForm.Bounds = new Rectangle(sx + (int)bx + (int)(42 * esc), sy + (int)by + (int)(6 * esc), (int)bw - (int)(90 * esc), (int)(26 * esc));
    }
    // ---------------------------------------------------------------- Bandeja: archivos y fotos que más usás (sin PIN)
    int bandejaPag;
    void VacioCaja(Graphics g, float x, float yc, float w, float hc, string glifo, string msg) {
        var re = new RectangleF(x, yc, w, hc); Caja(g, re, cCaja, 18);
        bool buscVacio = buscando && busqueda.Trim() != "";
        Icono(g, buscVacio ? "\uE721" : glifo, re.X + re.Width / 2, re.Y + hc / 2 - 34, 30, cGris);
        using (var f = F(13)) TextoC(g, buscVacio ? Idioma.T("No hay resultados") : Idioma.T(msg), f, cGris, new RectangleF(re.X + 30, re.Y + hc / 2 + 10, re.Width - 60, 40), true, true);
    }
    void Paginador(Graphics g, float x, float y, float w, float h, int pags, string ant, string sig) {
        if (pags <= 1) return;
        float py = y + h - 24;
        using (var f = F(11.5f)) TextoC(g, (bandejaPag + 1) + " / " + pags, f, cGris, new RectangleF(x + w / 2 - 40, py, 80, 22));
        var ra2 = new RectangleF(x + w / 2 - 74, py, 26, 22); Icono(g, "\uE76B", ra2.X + 13, ra2.Y + 11, 10, cGris); Zona(ra2, ant);
        var rn = new RectangleF(x + w / 2 + 48, py, 26, 22); Icono(g, "\uE76C", rn.X + 13, rn.Y + 11, 10, cGris); Zona(rn, sig);
    }
    static string IconoArchivo(string n) {
        string e = (Path.GetExtension(n) ?? "").ToLowerInvariant();
        if (e == ".pdf") return "\uEA90";
        if (e == ".doc" || e == ".docx" || e == ".txt" || e == ".rtf") return "\uE8A5";
        if (e == ".zip" || e == ".rar" || e == ".7z") return "\uF012";
        if (e == ".mp3" || e == ".wav" || e == ".flac") return "\uE8D6";
        if (e == ".mp4" || e == ".mkv" || e == ".avi" || e == ".mov") return "\uE714";
        return "\uE7C3";
    }
    static string Tam(long b) {
        if (b < 1024) return b + " B";
        if (b < 1024 * 1024) return (b / 1024) + " KB";
        return (b / (1024.0 * 1024)).ToString("0.0") + " MB";
    }
    // ---------------------------------------------------------------- texto copiado con OCR (+ traducir)
    string ocrTxt, ocrTrad, ocrOrigen = "en", ocrEstado = ""; DateTime ocrHora, destelloHasta; string destello = "";
    public bool MostrarOcr(string txt) {
        if (!Habilitado || enJuego || string.IsNullOrWhiteSpace(txt)) return false;
        ocrTxt = txt.Trim(); ocrTrad = null; ocrEstado = ""; ocrHora = DateTime.UtcNow; ocrOrigen = Traductor.Detectar(ocrTxt);
        modoAviso = false; pestana = "inicio";
        porAtajo = true; atajoHasta = DateTime.UtcNow.AddSeconds(10);
        if (!Visible) Show();
        tMouse.Start(); if (t >= 1) Pintar(); else { tObjetivo = 1; IniciarAnim(); }
        return true;
    }
    void Traducir() {
        if (ocrTxt == null || ocrEstado == "traduciendo") return;
        string destino = ocrOrigen == "es" ? "en" : "es";
        ocrEstado = "traduciendo"; Pintar();
        string original = ocrTxt;
        Traductor.Traducir(original, ocrOrigen, destino, (res, err) => {
            try { BeginInvoke((Action)(() => {
                if (ocrTxt != original) return;
                if (err != null) { ocrEstado = "error"; Log.Error("traducir: " + err); }
                else { ocrTrad = res; ocrEstado = ""; try { Clipboard.SetText(res); } catch { } }
                Pintar();
            })); } catch { }
        });
    }
    void Destello(string s) { destello = s; destelloHasta = DateTime.UtcNow.AddSeconds(1.6); Pintar(); }
    void DibujarOcr(Graphics g, RectangleF r) {
        // Encabezado
        var rk = new RectangleF(r.X + 16, r.Y + 16, 26, 26);
        using (var b = new SolidBrush(Color.FromArgb(46, 76, 208, 125))) g.FillEllipse(b, rk);
        Icono(g, "\uE73E", rk.X + 13, rk.Y + 13, 12, ColorTranslator.FromHtml("#4CD07D"));
        string tit = ocrTrad != null ? Idioma.T(ocrOrigen == "es" ? "Traducción al inglés" : "Traducción al español") : Idioma.T("Texto copiado");
        using (var f = F(15, true)) TextoC(g, tit, f, Color.White, new RectangleF(rk.Right + 10, rk.Y, r.Width - 150, 26), false);
        // Idioma detectado
        string chip = Idioma.T(ocrOrigen == "es" ? "Español" : "Inglés");
        using (var f = F(11)) {
            float cw = g.MeasureString(chip, f).Width + 16;
            var rc = new RectangleF(r.Right - 52 - cw, rk.Y + 2, cw, 22);
            using (var p = Redondo(rc, 11)) using (var b = new SolidBrush(Hueco(Color.FromArgb(255, 32, 33, 38)))) Velo(g, b, p);
            TextoC(g, chip, f, cGris, rc);
        }
        var rx = new RectangleF(r.Right - 42, rk.Y - 2, 30, 30); Icono(g, "\uE711", rx.X + 15, rx.Y + 15, 12, cGris); Zona(rx, "ocr_cerrar");
        // Texto (con un fundido abajo si es largo)
        var rt = new RectangleF(r.X + 18, rk.Bottom + 12, r.Width - 36, r.Height - (rk.Bottom + 12 - r.Y) - 62);
        string mostrar = ocrEstado == "traduciendo" ? null : (ocrTrad ?? ocrTxt);
        if (mostrar != null) {
            using (var f = F(13)) using (var b = new SolidBrush(Tinta(Color.FromArgb(225, 228, 234)))) using (var sf = new StringFormat { Trimming = StringTrimming.Word }) g.DrawString(mostrar, f, b, rt, sf);
            if (TemaH == 0) using (var lg = new LinearGradientBrush(new PointF(0, rt.Bottom - 26), new PointF(0, rt.Bottom + 1), Color.FromArgb(0, cCaja), Color.FromArgb(255, cCaja))) g.FillRectangle(lg, rt.X, rt.Bottom - 26, rt.Width, 27);
        } else {
            // Renglones "fantasma" que brillan mientras traduce
            float fase = (float)((DateTime.UtcNow.TimeOfDay.TotalMilliseconds % 1200) / 1200.0);
            for (int i = 0; i < 4; i++) {
                var rl = new RectangleF(rt.X, rt.Y + 4 + i * 22, rt.Width * (i == 3 ? 0.55f : 0.92f - i * 0.08f), 11);
                int a = 30 + (int)(26 * Math.Abs(Math.Sin((fase + i * 0.18) * Math.PI)));
                using (var p = Redondo(rl, 5.5f)) using (var b = new SolidBrush(Tinta(Color.FromArgb(a, 255, 255, 255)))) Velo(g, b, p);
            }
        }
        if (ocrEstado == "error") using (var f = F(12)) TextoC(g, Idioma.T("No se pudo traducir. Revisá la conexión a internet."), f, cRojo, new RectangleF(rt.X, rt.Bottom - 18, rt.Width, 18), false);
        // Botones
        float yb = r.Bottom - 50, xb = r.X + 16;
        Func<string, string, string, bool, float> boton = (txt, glifo, accion, principal) => {
            using (var f = F(12.5f, true)) {
                float bw = g.MeasureString(txt, f).Width + 46;
                var rb = new RectangleF(xb, yb, bw, 36);
                using (var p = Redondo(rb, 18)) {
                    if (principal) Superficie(rb, true);
                    if (principal) using (var b = new LinearGradientBrush(rb, ColorTranslator.FromHtml("#2FA8E8"), ColorTranslator.FromHtml("#7C6CFF"), 0f)) g.FillPath(b, p);
                    else { using (var b = new SolidBrush(Hueco(Color.FromArgb(255, 32, 33, 38)))) Velo(g, b, p); }
                }
                Icono(g, glifo, rb.X + 20, rb.Y + 18, 13, Color.White);
                Texto(g, txt, f, Color.White, rb.X + 33, rb.Y + 9);
                Zona(rb, accion); xb += bw + 8;
                return bw;
            }
        };
        if (ocrTrad == null) {
            boton(ocrEstado == "traduciendo" ? Idioma.T("Traduciendo…") : Idioma.T(ocrOrigen == "es" ? "Traducir al inglés" : "Traducir al español"), "\uE8C1", "ocr_traducir", true);
            boton(Idioma.T("Ver todo"), "\uE8A7", "ocr_ver", false);
        } else {
            boton(Idioma.T("Copiar traducción"), "\uE8C8", "ocr_copiar_trad", true);
            boton(Idioma.T("Copiar original"), "\uE8C8", "ocr_copiar_orig", false);
            boton(Idioma.T("Ver todo"), "\uE8A7", "ocr_ver", false);
        }
        if (DateTime.UtcNow < destelloHasta) using (var f = F(12)) TextoC(g, "✓ " + Idioma.T(destello), f, ColorTranslator.FromHtml("#4CD07D"), new RectangleF(xb + 4, yb, r.Right - xb - 16, 36), false);
    }

    void DibujarResultadosArch(Graphics g, float x, float y, float w, float h) {
        if (busqArch.Trim().Length < 2) { var re = new RectangleF(x, y, w, h); Caja(g, re, cCaja, 16); using (var f = F(13)) TextoC(g, Idioma.T("Escribí el nombre de un archivo para buscarlo en tu PC."), f, cGris, re, true, true); return; }
        lock (archRes) {
            if (archRes.Count == 0) { var re = new RectangleF(x, y, w, h); Caja(g, re, cCaja, 16); Icono(g, "\uE721", re.X + re.Width / 2, re.Y + h / 2 - 20, 26, cGris); using (var f = F(13)) TextoC(g, (archBuscando ? Idioma.T("Buscando…") : Idioma.T("No se encontraron archivos")) + (archRevisados > 0 ? "  ·  " + archRevisados.ToString("N0") + " " + Idioma.T("archivos revisados") : ""), f, cGris, new RectangleF(re.X, re.Y + h / 2 + 10, re.Width, 20)); return; }
            float rh = 46, gap = 6; int filas = Math.Max(1, (int)((h - 24) / (rh + gap)));
            int pags = Math.Max(1, (archRes.Count + filas - 1) / filas); archPag = Math.Max(0, Math.Min(archPag, pags - 1));
            var vis = archRes.Skip(archPag * filas).Take(filas).ToList();
            for (int i = 0; i < vis.Count; i++) {
                string ruta = vis[i]; var r = new RectangleF(x, y + i * (rh + gap), w, rh); Caja(g, r, cCaja, 12);
                var rc = new RectangleF(r.X + 8, r.Y + 7, 32, 32);
                Bitmap ib; lock (iconCache) iconCache.TryGetValue(ClaveIcono(ruta), out ib); bool esImg = EsImagen(ruta);
                if (ib != null) {
                    if (esImg) { using (var p = Redondo(rc, 8)) { var cl = g.Clip; g.SetClip(p); float ka = Math.Max(rc.Width / ib.Width, rc.Height / ib.Height), iw = ib.Width * ka, ih = ib.Height * ka; g.DrawImage(ib, rc.X + (rc.Width - iw) / 2, rc.Y + (rc.Height - ih) / 2, iw, ih); g.Clip = cl; } }
                    else g.DrawImage(ib, rc.X + (rc.Width - Math.Min(rc.Width, ib.Width)) / 2, rc.Y + (rc.Height - Math.Min(rc.Height, ib.Height)) / 2, Math.Min(rc.Width, ib.Width), Math.Min(rc.Height, ib.Height));
                } else { Caja(g, rc, cCaja2, 15); Icono(g, IconoArchivo(ruta), rc.X + 16, rc.Y + 16, 13, cGris); }
                using (var f = F(13.5f, true)) TextoC(g, ruta.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(ruta) : Path.GetFileName(ruta), f, Color.White, new RectangleF(r.X + 48, r.Y + 5, r.Width - 110, 20), false);
                using (var f = F(11)) TextoC(g, Path.GetDirectoryName(ruta), f, cGris, new RectangleF(r.X + 48, r.Y + 24, r.Width - 110, 16), false);
                var rf = new RectangleF(r.Right - 44, r.Y + 8, 34, 30); Caja(g, rf, cCaja2, 10); Icono(g, "\uE838", rf.X + 17, rf.Y + 15, 13, cGris); Zona(rf, "arch_carpeta:" + i);
                Zona(new RectangleF(r.X, r.Y, r.Width - 50, rh), "arch_abrir:" + i);
            }
            if (pags > 1) {
                float py = y + h - 22;
                using (var f = F(11.5f)) TextoC(g, (archPag + 1) + " / " + pags, f, cGris, new RectangleF(x + w / 2 - 40, py, 80, 20));
                var ra = new RectangleF(x + w / 2 - 74, py, 26, 20); Icono(g, "\uE76B", ra.X + 13, ra.Y + 10, 10, cGris); Zona(ra, "arch_ant");
                var rn = new RectangleF(x + w / 2 + 48, py, 26, 20); Icono(g, "\uE76C", rn.X + 13, rn.Y + 10, 10, cGris); Zona(rn, "arch_sig");
            }
        }
    }
    bool archBuscando; int archRevisados;
    readonly Dictionary<string, Bitmap> iconCache = new Dictionary<string, Bitmap>();
    static string ClaveIcono(string ruta) { string ext = (Path.GetExtension(ruta) ?? "").ToLowerInvariant(); return EsImagen(ruta) || ext == ".exe" || ext == ".lnk" || ext == ".ico" ? ruta : ext; }
    Bitmap IconoArchivoBmp(string ruta) {
        string key = ClaveIcono(ruta); bool img = EsImagen(ruta);
        lock (iconCache) { Bitmap b; if (iconCache.TryGetValue(key, out b)) return b; }
        Bitmap bmp = null;
        if (img && MotorBusqueda.SoloEnLaNube(ruta)) { lock (iconCache) iconCache[key] = null; return null; }   // no descargar de OneDrive solo para la miniatura
        try {
            if (img) { using (var o = System.Drawing.Image.FromFile(ruta)) { float k = Math.Min(1f, 72f / Math.Max(o.Width, o.Height)); bmp = new Bitmap(Math.Max(1, (int)(o.Width * k)), Math.Max(1, (int)(o.Height * k))); using (var gg = Graphics.FromImage(bmp)) { gg.InterpolationMode = InterpolationMode.HighQualityBicubic; gg.DrawImage(o, 0, 0, bmp.Width, bmp.Height); } } }
            else { using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(ruta)) if (ic != null) bmp = ic.ToBitmap(); }
        } catch { }
        lock (iconCache) iconCache[key] = bmp;
        return bmp;
    }
    void AlternarBuscarArch() {
        if (buscArch) { CerrarBuscador(); return; }
        buscArch = true; busqArch = ""; archPag = 0; lock (archRes) archRes.Clear();
        ActualizarGrande(); Pintar();
        buscAbierta = DateTime.UtcNow;
        try { if (buscForm == null || buscForm.IsDisposed) buscForm = new BuscadorNotch(this); buscForm.Mostrar(); UbicarBuscador(); } catch { }
    }
    void LanzarBusquedaArch() {
        int g = ++archGen; archBuscando = true;
        if (busqArch.Trim().Length < 2) { lock (archRes) archRes.Clear(); archBuscando = false; Pintar(); return; }
        archPag = 0; archRevisados = 0; bool primero = true; Pintar();
        MotorBusqueda.Buscar(busqArch, () => g == archGen, r => {
            try { BeginInvoke((Action)(() => {
                if (g != archGen) return;
                archRevisados = r.Revisados; archBuscando = !r.Fin;
                if (r.Archivos.Count > 0 || r.Fin || primero) lock (archRes) { archRes.Clear(); archRes.AddRange(r.Archivos); }
                primero = false; Pintar();
            })); } catch { }
            // Íconos y miniaturas después de mostrar los resultados, en segundo plano
            bool nuevo = false;
            foreach (var ru in r.Archivos.Take(24)) { if (g != archGen) return; bool hay; lock (iconCache) hay = iconCache.ContainsKey(ClaveIcono(ru)); if (!hay) { try { IconoArchivoBmp(ru); nuevo = true; } catch { } } }
            if (nuevo) try { BeginInvoke((Action)(() => { if (g == archGen) Pintar(); })); } catch { }
        });
    }
    void AbrirArchivoRes(int idx) {
        string ruta; lock (archRes) { if (idx < 0 || idx >= archRes.Count) return; ruta = archRes[idx]; }
        try { System.Diagnostics.Process.Start(ruta); } catch (Exception e) { Log.Error("abrir archivo res: " + e.Message); }
        CerrarBuscador(); Cerrar();
    }
    void AbrirCarpetaRes(int idx) {
        string ruta; lock (archRes) { if (idx < 0 || idx >= archRes.Count) return; ruta = archRes[idx]; }
        try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + ruta + "\""); } catch { }
        CerrarBuscador(); Cerrar();
    }
    // ---- Accesos directos a apps (lanzador en la solapa Inicio)
    readonly Dictionary<string, Bitmap> iconoApp = new Dictionary<string, Bitmap>();
    List<string> Accesos() { var l = new List<string>(); if (cfg != null) foreach (var s in cfg.S("accesos").Split('\n')) if (s.Trim() != "") l.Add(s.Trim()); return l; }
    Bitmap IconoApp(string ruta) {
        Bitmap b; if (iconoApp.TryGetValue(ruta, out b)) return b;
        string real = ruta;
        // Si es un acceso directo (.lnk), tomamos el ícono del programa de destino (así no sale la flecha de acceso directo)
        if (ruta.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { var dest = DestinoLnk(ruta); if (!string.IsNullOrEmpty(dest) && System.IO.File.Exists(dest)) real = dest; }
        try { if (System.IO.File.Exists(real)) using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(real)) b = ic.ToBitmap(); } catch { b = null; }
        iconoApp[ruta] = b; return b;
    }
    static string DestinoLnk(string lnk) {
        try {
            var t = Type.GetTypeFromProgID("WScript.Shell"); if (t == null) return null;
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            return sc == null ? null : sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null) as string;
        } catch { return null; }
    }
    void AgregarAcceso() {
        try { fijado = true; using (var d = new OpenFileDialog { Filter = Idioma.T("Programas") + "|*.exe;*.lnk|" + Idioma.T("Todos los archivos") + "|*.*", Title = Idioma.T("Elegí un programa o acceso directo") }) {
            if (d.ShowDialog() == DialogResult.OK) { var l = Accesos(); if (!l.Contains(d.FileName)) l.Add(d.FileName); cfg.Set("accesos", string.Join("\n", l.Take(16))); cfg.Guardar(); }
        } } catch (Exception ex) { Log.Error("agregar acceso: " + ex.Message); } finally { fijado = false; }
        Pintar();
    }
    void LanzarAcceso(string ruta) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ruta) { UseShellExecute = true }); Cerrar(); } catch (Exception e) { Log.Error("lanzar acceso: " + e.Message); } }
    void QuitarAcceso(int i) { var l = Accesos(); if (i >= 0 && i < l.Count) { iconoApp.Remove(l[i]); l.RemoveAt(i); cfg.Set("accesos", string.Join("\n", l)); cfg.Guardar(); Pintar(); } }
    void DibujarInicio(Graphics g, float x, float y, float w, float h) {
        // Barra de búsqueda de archivos arriba
        var rbar = new RectangleF(x, y, w, 40); Caja(g, rbar, cCaja, 12);
        if (buscArch) using (var pp = Redondo(rbar, 12)) using (var pn = new Pen(Color.FromArgb(150, ColTab["inicio"]), 1.6f)) g.DrawPath(pn, pp);
        Icono(g, "\uE721", rbar.X + 22, rbar.Y + 20, 14, buscArch ? Color.White : cGris);
        if (busqArch == "") using (var f = F(14)) TextoC(g, Idioma.T("Buscar archivos en tu PC…"), f, cGris, new RectangleF(rbar.X + 44, rbar.Y, rbar.Width - 90, 40), false);
        if (buscArch) { var rc = new RectangleF(rbar.Right - 38, rbar.Y + 8, 24, 24); Icono(g, "\uE711", rc.X + 12, rc.Y + 12, 11, cGris); Zona(rc, "arch_cerrar"); }
        Zona(rbar, "arch_abrir");
        y += 48; h -= 48;
        if (buscArch) { DibujarResultadosArch(g, x, y, w, h); return; }
        float wm = w * 0.6f, hm = h - 62;
        var rm = new RectangleF(x, y, wm, hm);
        Caja(g, rm, cCaja, 18);
        var md = Media.Actual; var por = Media.Portada;
        if (ocrTxt != null && (DateTime.UtcNow - ocrHora).TotalMinutes > 5) { ocrTxt = null; ocrTrad = null; }
        if (ocrTxt != null) DibujarOcr(g, rm);
        else if (md != null && md.Titulo != "") {
            // La carátula rellena todo el cuadro (recortada al centro, sin deformarse)
            var cl = g.Clip; using (var p = Redondo(rm, 22)) g.SetClip(p);
            if (por != null) {
                lock (por) {
                    float ka = Math.Max(rm.Width / por.Width, rm.Height / por.Height);
                    float iw = por.Width * ka, ih = por.Height * ka;
                    var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(por, rm.X + (rm.Width - iw) / 2, rm.Y + (rm.Height - ih) / 2, iw, ih);
                    g.InterpolationMode = im;
                }
            } else Icono(g, "\uE8D6", rm.X + rm.Width / 2, rm.Y + rm.Height / 2 - 30, 34, cGris);
            // Sombra de abajo para que el texto y los botones se lean sobre cualquier carátula
            var rsom = new RectangleF(rm.X, rm.Y + rm.Height * 0.38f, rm.Width, rm.Height * 0.62f + 1);
            using (var lg = new LinearGradientBrush(new PointF(0, rsom.Y - 1), new PointF(0, rsom.Bottom), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(215, 0, 0, 0))) g.FillRectangle(lg, rsom);
            g.Clip = cl;
            sobreFoto = por != null;   // encima de la carátula las letras quedan blancas
            if (por == null) Superficie(rm, true);
            float px0 = rm.X + 20, pw0 = rm.Width - 40;
            // Progreso (abajo de todo)
            float yb = rm.Bottom - 22;
            double pos = md.Pos, dur = md.Dur;
            if (md.Sonando && pos >= 0) pos += (DateTime.UtcNow - md.Leido).TotalSeconds;   // md.Leido está en UTC: usar UtcNow (antes DateTime.Now metía el offset horario y la barra saltaba al dar play)
            bool hayProg = dur > 0 && pos >= 0;
            if (hayProg) {
                if (seekArr) { pos = seekSeg; if (seekDur > 0) dur = seekDur; }
                float k = (float)Math.Max(0, Math.Min(1, pos / dur));
                var rb = new RectangleF(px0 + 40, yb, pw0 - 80, 5); zonaProgreso = rb;
                Caja(g, rb, Color.FromArgb(90, 255, 255, 255), 2.5f);
                Caja(g, new RectangleF(rb.X, rb.Y, Math.Max(5, rb.Width * k), 5), Color.White, 2.5f);
                float kr = seekArr ? 7f : 5f, kcx = rb.X + rb.Width * k, kcy = rb.Y + 2.5f;
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kcx - kr, kcy - kr, kr * 2, kr * 2);
                using (var f3 = F(11)) { var tw0 = g.MeasureString(Tiempo(pos), f3).Width; Texto(g, Tiempo(pos), f3, Color.FromArgb(220, 255, 255, 255), rb.X - tw0 - 8, yb - 7); Texto(g, Tiempo(dur), f3, Color.FromArgb(220, 255, 255, 255), rb.Right + 8, yb - 7); }
            } else zonaProgreso = RectangleF.Empty;
            // Título y artista abajo a la izquierda, controles abajo a la derecha
            float yc = (hayProg ? yb - 22 : rm.Bottom - 16) - 40;
            float gpc = 6;
            var rnext = new RectangleF(rm.Right - 20 - 36, yc + 2, 36, 36); SimboloMedia(g, "next", rnext.X + 18, rnext.Y + 18, 7.5f, Color.White); Zona(rnext, "next");
            var rplay = new RectangleF(rnext.X - gpc - 44, yc - 2, 44, 44);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, rplay);
            SimboloMedia(g, md.Sonando ? "pausa" : "play", rplay.X + 22, rplay.Y + 22, 8f, Color.FromArgb(20, 20, 22)); Zona(rplay, "play");
            var rprev = new RectangleF(rplay.X - gpc - 36, yc + 2, 36, 36); SimboloMedia(g, "prev", rprev.X + 18, rprev.Y + 18, 7.5f, Color.White); Zona(rprev, "prev");
            // Shuffle solo si el reproductor es compatible (reporta el control de aleatorio a Windows). Aeri/YouTube Music no lo exponen, así que queda oculto.
            bool verShuf = md.PuedeAleatorio;
            var rshuf = new RectangleF(rprev.X - gpc - 30, yc + 3, 30, 34);
            if (verShuf) {
                if (aleatorioCancion != md.Titulo) { aleatorioCancion = md.Titulo; aleatorioLocal = null; }   // al cambiar de canción, volvemos al estado reportado
                bool aleat = aleatorioLocal ?? md.Aleatorio;
                Icono(g, "\uE8B1", rshuf.X + 15, rshuf.Y + 17, 13, aleat ? Color.White : Color.FromArgb(135, 255, 255, 255));
                if (aleat) using (var b = new SolidBrush(ColTab["inicio"])) g.FillEllipse(b, rshuf.X + 15 - 2.5f, rshuf.Bottom - 2, 5, 5);
                Zona(rshuf, "shuffle");
            }
            float tw = (verShuf ? rshuf.X : rprev.X) - 12 - px0;
            using (var f1 = F(17, true)) TextoC(g, md.Titulo, f1, Color.White, new RectangleF(px0, yc - 2, tw, 24), false);
            using (var f2 = F(13)) TextoC(g, md.Artista + (md.App != "" ? "  ·  " + md.App : ""), f2, Color.FromArgb(215, 255, 255, 255), new RectangleF(px0, yc + 22, tw, 18), false);
            sobreFoto = false;
        } else {
            Icono(g, "\uE8D6", rm.X + rm.Width / 2, rm.Y + rm.Height / 2 - 14, 30, cGris);
            using (var f = F(13)) TextoC(g, Idioma.T("No hay nada sonando"), f, cGris, new RectangleF(rm.X, rm.Y + rm.Height / 2 + 12, rm.Width, 20));
        }
        // Volumen y salida
        var rv = new RectangleF(x, rm.Bottom + 10, wm, 52);
        Caja(g, rv, cCaja, 16);
        if (audioLeido == DateTime.MinValue) { audioLeido = DateTime.UtcNow; volC = Audio.Volumen(); mudoC = Audio.Silenciado(); salidaC = Audio.Actual(); }
        int vol = volC; bool mudo = mudoC;
        var rmu = new RectangleF(rv.X + 10, rv.Y + 9, 34, 34); Icono(g, mudo ? "\uE74F" : "\uE767", rmu.X + 17, rmu.Y + 17, 16, Color.White); Zona(rmu, "mute");
        var rs = new RectangleF(rv.X + 52, rv.Y + 24, 130, 5); zonaVolumen = rs;
        Caja(g, rs, Color.FromArgb(70, 72, 80), 2.5f);
        if (vol > 0) Caja(g, new RectangleF(rs.X, rs.Y, Math.Max(5, rs.Width * vol / 100f), rs.Height), Color.White, 2.5f);
        using (var b = new SolidBrush(TemaH == 1 ? Color.FromArgb(40, 52, 78) : Color.White)) g.FillEllipse(b, rs.X + rs.Width * Math.Max(0, vol) / 100f - 6, rs.Y - 4, 12, 12);
        using (var f = F(13, true)) Texto(g, Math.Max(0, vol).ToString(), f, Color.White, rs.Right + 12, rv.Y + 16);
        var rsal = new RectangleF(rs.Right + 48, rv.Y + 9, rv.Right - rs.Right - 58, 34);
        Caja(g, rsal, cCaja2, 12);
        Icono(g, "\uE7F5", rsal.X + 16, rsal.Y + 17, 14, cGris);
        using (var f = F(12.5f)) TextoC(g, salidaC, f, Color.White, new RectangleF(rsal.X + 30, rsal.Y, rsal.Width - 52, rsal.Height), false);
        Icono(g, "\uE70D", rsal.Right - 14, rsal.Y + 17, 10, cGris); Zona(rsal, "salida");
        // Herramientas (capturas)
        float xb = x + wm + 12, wb = (w - wm - 12 - 10) / 2, hb = (h - 30) / 4f;
        var botones = new[] {
            new[] { "area", "\uE7A8", "Área", "Elegí una zona", "#3D9BFF" }, new[] { "pantalla", "\uE7F4", "Pantalla", "Todo el monitor", "#8C6CFF" },
            new[] { "ventana", "\uE737", "Ventana", "Elegí cuál", "#2CC5B0" }, new[] { "texto", "\uE8D2", "Copiar texto", "OCR de una zona", "#4CD07D" },
            new[] { "editar", "\uE70F", "Editar última", "Abrir el editor", "#FF9F43" }, new[] { "carpeta", "\uE838", "Mis capturas", "Abrir la carpeta", "#F5C542" },
            new[] { "que_suena", "\uE8D6", "¿Qué suena?", "Artista y tema", "#FF6FB1" },
            Capturas.Grabando ? new[] { "grabar", "\uE71A", "Detener", "Terminar la grabación", "#FF4D4D" } : new[] { "grabar", "\uE7C8", "Grabar", "Pantalla o un área", "#FF4D4D" } };
        for (int i = 0; i < botones.Length; i++) {
            var bt = botones[i]; Color ac = ColorTranslator.FromHtml(bt[4]);
            var r = new RectangleF(xb + (i % 2) * (wb + 10), y + (i / 2) * (hb + 10), wb, hb);
            Caja(g, r, cCaja, 16);
            // Ícono dentro de un cuadradito de color
            var ri = new RectangleF(r.X + 10, r.Y + (hb - 32) / 2, 32, 32);
            using (var p = Redondo(ri, ri.Width / 2)) using (var b = new SolidBrush(Color.FromArgb(38, ac))) g.FillPath(b, p);
            Icono(g, bt[1], ri.X + 16, ri.Y + 16, 15, Mezcla(ac, Color.White, 0.25f));
            using (var f = F(12.5f, true)) TextoC(g, Idioma.T(bt[2]), f, Color.White, new RectangleF(r.X + 50, r.Y + hb / 2 - 18, r.Width - 54, 19), false);
            using (var f = F(10.5f)) TextoC(g, Idioma.T(bt[3]), f, cGris, new RectangleF(r.X + 50, r.Y + hb / 2 + 1, r.Width - 54, 16), false);
            Zona(r, bt[0]);
        }
    }
    static string Tiempo(double s) { if (s < 0) s = 0; return ((int)s / 60) + ":" + ((int)s % 60).ToString("00"); }


    // ---- Recordatorios: lista de los próximos, temporizador rápido y botón para crear
    void DibujarRecordatorios(Graphics g, float x, float y, float w, float h) {
        float wl = w * 0.62f; var rl = new RectangleF(x, y, wl, h); Caja(g, rl, cCaja, 18);
        using (var f = F(16, true)) Texto(g, Idioma.T("Próximos recordatorios"), f, Color.White, rl.X + 16, rl.Y + 12);
        var rn = new RectangleF(rl.Right - 122, rl.Y + 10, 108, 30);
        Superficie(rn, true);
        using (var p = Redondo(rn, 15)) using (var b = new LinearGradientBrush(rn, Color.FromArgb(47, 168, 232), Color.FromArgb(124, 108, 255), 0f)) g.FillPath(b, p);
        using (var f = F(12.5f, true)) TextoC(g, "+  " + Idioma.T("Nuevo"), f, Color.White, rn); Zona(rn, "rec_nuevo");
        var recs = Recordatorios.Lista(cfg);
        var cult = Idioma.Ingles ? System.Globalization.CultureInfo.GetCultureInfo("en-US") : System.Globalization.CultureInfo.GetCultureInfo("es-AR");
        float yy = rl.Y + 52;
        if (recs.Count == 0) {
            Icono(g, "\uEA8F", rl.X + rl.Width / 2, rl.Y + rl.Height / 2 - 6, 28, Color.FromArgb(70, 72, 80));
            using (var f = F(13)) TextoC(g, Idioma.T("No tenés recordatorios. Tocá + Nuevo para crear uno."), f, cGris, new RectangleF(rl.X, rl.Y + rl.Height / 2 + 22, rl.Width, 20));
        }
        for (int i = 0; i < recs.Count && yy < rl.Bottom - 46; i++) {
            var r = recs[i]; var ri = new RectangleF(rl.X + 12, yy, rl.Width - 24, 46); Caja(g, ri, cCaja2, 12);
            string cuando = r.Cuando.Date == DateTime.Today ? Idioma.T("Hoy") + " " + r.Cuando.ToString("H:mm") : r.Cuando.Date == DateTime.Today.AddDays(1) ? Idioma.T("Mañana") + " " + r.Cuando.ToString("H:mm") : r.Cuando.ToString("ddd d MMM · H:mm", cult);
            using (var f = F(13, true)) TextoC(g, r.Texto, f, Color.White, new RectangleF(ri.X + 14, ri.Y + 4, ri.Width - 60, 20), false);
            using (var f = F(11.5f)) Texto(g, cuando, f, Color.FromArgb(110, 180, 255), ri.X + 14, ri.Y + 24);
            var rb = new RectangleF(ri.Right - 38, ri.Y + 8, 30, 30); Icono(g, "\uE74D", rb.X + 15, rb.Y + 15, 13, Color.FromArgb(235, 90, 90)); Zona(rb, "rec_borrar:" + i);
            yy += 54;
        }
        // Temporizador
        float xr = x + wl + 12, wr = w - wl - 12;
        var rt = new RectangleF(xr, y, wr, h); Caja(g, rt, cCaja, 18);
        using (var f = F(16, true)) Texto(g, Idioma.T("Temporizador"), f, Color.White, rt.X + 16, rt.Y + 12);
        if (Temporizador.Activo) {
            using (var f = new Font(FuenteTexto(), 44, FontStyle.Bold, GraphicsUnit.Pixel)) TextoC(g, Temporizador.Restante(), f, Color.White, new RectangleF(rt.X, rt.Y + 54, rt.Width, 60));
            using (var f = F(12.5f)) TextoC(g, Temporizador.Pomodoro ? Idioma.T("Pomodoro") + (Temporizador.Descanso ? " · " + Idioma.T("descanso") : "") : Temporizador.Texto, f, cGris, new RectangleF(rt.X + 10, rt.Y + 118, rt.Width - 20, 20));
            var rc = new RectangleF(rt.X + 16, rt.Bottom - 56, rt.Width - 32, 40); Caja(g, rc, cCaja2, 14);
            using (var f = F(13, true)) TextoC(g, Idioma.T("Cancelar"), f, Color.FromArgb(255, 120, 120), rc); Zona(rc, "tmp_cancelar");
        } else {
            float by = rt.Y + 52;
            // 4 tiempos rápidos en grilla 2x2
            var mins = new[] { new[] { "tmp5", "5 min" }, new[] { "tmp10", "10 min" }, new[] { "tmp15", "15 min" }, new[] { "tmp30", "30 min" } };
            float gap = 10, cw2 = (rt.Width - 32 - gap) / 2;
            for (int i = 0; i < mins.Length; i++) {
                float bx = rt.X + 16 + (i % 2) * (cw2 + gap), byy = by + (i / 2) * 52;
                var rb = new RectangleF(bx, byy, cw2, 44); Caja(g, rb, cCaja2, 14);
                Icono(g, "\uE916", rb.X + 18, rb.Y + 22, 13, Color.FromArgb(255, 159, 67));
                using (var f = F(13, true)) Texto(g, Idioma.T(mins[i][1]), f, Color.White, rb.X + 34, rb.Y + 13);
                Zona(rb, mins[i][0]);
            }
            by += 2 * 52 + 2;
            // Pomodoro, ancho completo
            var rp = new RectangleF(rt.X + 16, by, rt.Width - 32, 44); Caja(g, rp, cCaja2, 14);
            Icono(g, "\uE916", rp.X + 22, rp.Y + 22, 14, Color.FromArgb(255, 159, 67));
            using (var f = F(13, true)) TextoC(g, Idioma.T("Pomodoro 25/5"), f, Color.White, new RectangleF(rp.X + 40, rp.Y, rp.Width - 44, rp.Height), false);
            Zona(rp, "tmp25"); by += 52;
            using (var f = F(11)) TextoC(g, Idioma.T("Al terminar suena y te avisa."), f, cGris, new RectangleF(rt.X + 16, by + 4, rt.Width - 32, 18), false);
        }
    }

    // ---- Notas: tarjetitas de colores (como post-its)
    // ---- Centro de notificaciones: avisos recientes apilados, con entrada escalonada animada
    void DibujarNotificaciones(Graphics g, float x, float y, float w, float h) {
        using (var f = F(16, true)) Texto(g, Idioma.T("Notificaciones"), f, Color.White, x + 4, y + 4);
        var lista = Notificaciones.Lista();
        if (lista.Count > 0) {
            using (var f = F(12.5f, true)) { float bw = g.MeasureString(Idioma.T("Borrar todo"), f).Width + 40; var rb = new RectangleF(x + w - bw, y, bw, 30); Caja(g, rb, cCaja, 15); Icono(g, "\uE74D", rb.X + 17, rb.Y + 15, 12, cGris); Texto(g, Idioma.T("Borrar todo"), f, Color.White, rb.X + 30, rb.Y + 7); Zona(rb, "noti_borrar"); }
        }
        float yy = y + 44, hc = h - 44;
        if (lista.Count == 0) {
            var re = new RectangleF(x, yy, w, hc); Caja(g, re, cCaja, 18);
            Icono(g, "\uED0C", re.X + re.Width / 2, re.Y + hc / 2 - 28, 28, cGris);
            using (var f = F(13)) TextoC(g, Idioma.T("Acá se guardan los avisos de música, capturas, grabaciones y alertas."), f, cGris, new RectangleF(re.X + 60, re.Y + hc / 2, re.Width - 120, 40), true, true);
            return;
        }
        float rh = 62, gap = 7; int filas = Math.Max(1, (int)((hc - 4) / (rh + gap))), porPag = filas * 2;
        float cw = (w - 10) / 2;
        float te = (float)(DateTime.UtcNow - notiEntrada).TotalSeconds;
        var vis = lista.Take(porPag).ToList();
        var clArea = g.Clip; g.SetClip(new RectangleF(x, yy, w, hc));
        for (int i = 0; i < vis.Count; i++) {
            var it = vis[i];
            // entrada escalonada: cada tarjeta entra deslizando desde la derecha
            float e = Math.Max(0, Math.Min(1, (te - i * 0.045f) / 0.32f)); e = e * e * (3 - 2 * e);
            float dx = (1 - e) * 34f;
            var r = new RectangleF(x + (i / filas) * (cw + 10) + dx, yy + (i % filas) * (rh + gap), cw, rh);
            Caja(g, r, cCaja, 12);
            var clIt = g.Clip; using (var fi = Redondo(new RectangleF(r.X, r.Y, r.Width, r.Height), 12)) g.SetClip(fi);
            var ac = it.EsMusica ? ColTab["clima"] : ColTab["notificaciones"];
            var ri = new RectangleF(r.X + 10, r.Y + rh / 2 - 16, 32, 32); using (var pth = Redondo(ri, 16)) using (var b = new SolidBrush(Color.FromArgb(40, ac))) g.FillPath(b, pth);
            Icono(g, it.Glifo, ri.X + 16, ri.Y + 16, 14, Mezcla(ac, Color.White, 0.3f));
            float tx = ri.Right + 12;
            using (var f = F(13.5f, true)) TextoC(g, it.Titulo, f, Color.White, new RectangleF(tx, r.Y + 8, r.Right - tx - 70, 20), false);
            using (var f = F(12)) TextoC(g, it.Texto, f, cGris, new RectangleF(tx, r.Y + 30, r.Right - tx - 70, 18), false);
            string cuando = (DateTime.Now - it.Cuando).TotalMinutes < 1 ? Idioma.T("ahora") : (DateTime.Now - it.Cuando).TotalHours < 1 ? (int)(DateTime.Now - it.Cuando).TotalMinutes + " min" : it.Cuando.ToString("H:mm");
            using (var f = F(11)) TextoC(g, cuando, f, cGris, new RectangleF(r.Right - 66, r.Y, 40, rh));
            var rx = new RectangleF(r.Right - 26, r.Y + rh / 2 - 12, 22, 24); Icono(g, "\uE711", rx.X + 11, rx.Y + 12, 10, cGris); Zona(rx, "noti_x:" + it.Id);
            g.Clip = clIt;
        }
        g.Clip = clArea;
    }
    void DibujarNotas(Graphics g, float x, float y, float w, float h) {
        var notas = Notas.Lista(cfg);
        using (var f = F(16, true)) Texto(g, Idioma.T("Mis notas"), f, Color.White, x + 4, y + 4);
        var rn = new RectangleF(x + w - 130, y, 128, 32);
        Superficie(rn, true);
        using (var p = Redondo(rn, 16)) using (var b = new LinearGradientBrush(rn, Color.FromArgb(47, 168, 232), Color.FromArgb(124, 108, 255), 0f)) g.FillPath(b, p);
        using (var f = F(12.5f, true)) TextoC(g, "+  " + Idioma.T("Nueva nota"), f, Color.White, rn); Zona(rn, "nota_nueva");
        y += 44; h -= 44;
        if (notas.Count == 0) {
            var rv = new RectangleF(x, y, w, h); Caja(g, rv, cCaja, 18);
            Icono(g, "\uE70B", rv.X + rv.Width / 2, rv.Y + rv.Height / 2 - 14, 30, Color.FromArgb(70, 72, 80));
            using (var f = F(13)) TextoC(g, Idioma.T("Todavía no hay notas. Tocá + Nueva nota para escribir una."), f, cGris, new RectangleF(rv.X, rv.Y + rv.Height / 2 + 16, rv.Width, 20));
            return;
        }
        int cols = 3, filas = 2; float cw = (w - (cols - 1) * 12) / cols, ch = (h - (filas - 1) * 12) / filas;
        var cult = Idioma.Ingles ? System.Globalization.CultureInfo.GetCultureInfo("en-US") : System.Globalization.CultureInfo.GetCultureInfo("es-AR");
        for (int i = 0; i < Math.Min(notas.Count, cols * filas); i++) {
            var n = notas[i]; var r = new RectangleF(x + (i % cols) * (cw + 12), y + (i / cols) * (ch + 12), cw, ch);
            Color c = Notas.Colores[Math.Max(0, Math.Min(Notas.Colores.Length - 1, n.Color))];
            // Toda la tarjeta del color de la nota (como un post-it), con el borde redondeado
            using (var p = Redondo(r, 16)) {
                using (var lg = new LinearGradientBrush(new PointF(0, r.Top - 1), new PointF(0, r.Bottom + 1), Color.FromArgb(255, Math.Min(255, c.R + 18), Math.Min(255, c.G + 18), Math.Min(255, c.B + 18)), c)) g.FillPath(lg, p);
            }
            Color tinta = Color.FromArgb(34, 30, 26), tenue = Color.FromArgb(150, 34, 30, 26);
            var ctxt = g.TextRenderingHint; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (var f = F(13.5f, true)) TextoC(g, n.Texto, f, tinta, new RectangleF(r.X + 14, r.Y + 12, r.Width - 28, r.Height - 48), false, true);
            using (var f = F(10.5f)) Texto(g, n.Creada.ToString("d MMM", cult), f, tenue, r.X + 14, r.Bottom - 26);
            if (n.Recordar.HasValue && n.Recordar.Value > DateTime.Now) {
                string rt = n.Recordar.Value.Date == DateTime.Today ? n.Recordar.Value.ToString("H:mm") : n.Recordar.Value.ToString("d MMM H:mm", cult);
                var rr = new RectangleF(r.X + 64, r.Bottom - 30, 22 + rt.Length * 7.2f, 22);
                using (var pp = Redondo(rr, 11)) using (var b = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillPath(b, pp);
                Icono(g, "\uEA8F", rr.X + 11, rr.Y + 11, 10, tinta);
                using (var f = F(10.5f, true)) Texto(g, rt, f, tinta, rr.X + 20, rr.Y + 3);
            }
            g.TextRenderingHint = ctxt;
            var rb = new RectangleF(r.Right - 34, r.Bottom - 32, 26, 26); Icono(g, "\uE74D", rb.X + 13, rb.Y + 13, 11, Color.FromArgb(170, 150, 30, 30));
            Zona(rb, "nota_borrar:" + n.Id);
            Zona(r, "nota:" + n.Id);
        }
        if (notas.Count > cols * filas) using (var f = F(11)) Texto(g, "+" + (notas.Count - cols * filas) + " " + Idioma.T("más"), f, cGris, x + w - 200, y - 36);
    }

    static string PuntoCardinal(double d) {
        string[] n = { "Norte", "Noreste", "Este", "Sureste", "Sur", "Suroeste", "Oeste", "Noroeste" };
        return Idioma.T("Desde el") + " " + Idioma.T(n[(int)Math.Round(((d % 360) + 360) % 360 / 45) % 8]);
    }
}

// ============================================================ Capturas de pantalla
public static class Capturas {
    public static Action<string> Avisar;   // muestra una notificación (lo conecta la app)
    public static Control UI;              // para volver al hilo de la ventana
    public static string Ultima;
    public static string CarpetaElegida;   // la que eligió el usuario en Configuración (vacío = Imágenes de la PC)
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    public static void EnUI(Action a) { if (UI != null && UI.IsHandleCreated) UI.BeginInvoke(a); else a(); }
    public static string Carpeta {
        get {
            string c = CarpetaElegida;
            if (string.IsNullOrEmpty(c)) {
                // La carpeta Imágenes de la PC (no la de OneDrive, aunque OneDrive esté respaldando Imágenes)
                c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures", "Radar PC");
            }
            Directory.CreateDirectory(c); return c;
        }
    }
    public static void AbrirCarpeta() { try { System.Diagnostics.Process.Start("explorer.exe", "\"" + Carpeta + "\""); } catch { } }
    static void Guardar(Bitmap b, Screen donde) {
        string f = Path.Combine(Carpeta, "Captura " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".png");
        b.Save(f, ImageFormat.Png); Ultima = f;
        try { Clipboard.SetImage(b); } catch { }
        // Aviso con la miniatura y las opciones (dentro del notch si se puede; si no, la ventana flotante de respaldo)
        try { if (VistaCapturaNotch != null) VistaCapturaNotch(f, donde ?? Screen.PrimaryScreen); else VistaCaptura.Mostrar(f, donde ?? Screen.PrimaryScreen); }
        catch { if (Avisar != null) Avisar(Idioma.T("Captura guardada en Imágenes\\Radar PC y copiada al portapapeles.")); }
    }
    static Bitmap Tomar(Rectangle r) {
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
        return b;
    }
    // Esperar un instante para que el notch ya no aparezca en la captura
    static void Luego(Action a) { var t = new Timer { Interval = 220 }; t.Tick += (s, e) => { t.Stop(); t.Dispose(); a(); }; t.Start(); }
    public static void Pantalla(Screen s) {
        Luego(() => { try { using (var b = Tomar(s.Bounds)) Guardar(b, s); } catch (Exception e) { Log.Error("captura: " + e.Message); } });
    }
    // Elegir qué ventana capturar: se resalta la que está bajo el mouse y se captura con un clic
    public static void Ventana() {
        Luego(() => {
            try {
                var v = SystemInformation.VirtualScreen;
                var foto = Tomar(v);
                var sel = new SeleccionVentana(foto, v);
                sel.FormClosed += (s, e) => {
                    if (sel.Elegida != IntPtr.Zero) {
                        Bitmap b = SeleccionVentana.CapturarVentana(sel.Elegida, sel.Rect, foto, v);
                        if (b != null) using (b) Guardar(b, Screen.FromRectangle(sel.Rect));
                    }
                    foto.Dispose();
                };
                sel.Show(); sel.Activate();
            } catch (Exception e) { Log.Error("captura de ventana: " + e.Message); }
        });
    }
    // La ventana que estaba usando (el notch no le quita el foco)
    public static void VentanaActiva() {
        IntPtr h = GetForegroundWindow();
        Luego(() => {
            try {
                RECT r; if (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0) GetWindowRect(h, out r);
                var rc = Rectangle.FromLTRB(r.L, r.T, r.R, r.B); rc.Intersect(SystemInformation.VirtualScreen);
                if (rc.Width < 10 || rc.Height < 10) { Area(); return; }
                using (var b = Tomar(rc)) Guardar(b, Screen.FromRectangle(rc));
            } catch (Exception e) { Log.Error("captura de ventana: " + e.Message); }
        });
    }
    public static void Area() { Elegir(false); }
    public static Action<Screen, int, Action> ContadorCaptura;   // lo conecta la app: cuenta regresiva en el notch de ese monitor
    public static void Esperar(int segundos, Action a) { var t = new Timer { Interval = Math.Max(1, segundos * 1000) }; t.Tick += (s, e) => { t.Stop(); t.Dispose(); if (a != null) a(); }; t.Start(); }
    // Área con demora: primero se elige la zona, después corre la cuenta (tiempo para abrir un menú, por ejemplo) y se captura sola
    public static void AreaConDemora(int segundos) {
        Luego(() => {
            try {
                var v = SystemInformation.VirtualScreen;
                var foto = Tomar(v);
                var sel = new SeleccionArea(foto, v);
                sel.FormClosed += (s, e) => {
                    foto.Dispose();
                    if (sel.Elegido.Width <= 3 || sel.Elegido.Height <= 3) return;   // cancelado
                    var region = new Rectangle(sel.Elegido.X + v.X, sel.Elegido.Y + v.Y, sel.Elegido.Width, sel.Elegido.Height);
                    region.Intersect(v);
                    var mon = Screen.FromRectangle(region);
                    Action tomar = () => Luego(() => { try { using (var b = Tomar(region)) Guardar(b, mon); } catch (Exception ex) { Log.Error("captura con demora: " + ex.Message); } });
                    if (ContadorCaptura != null) ContadorCaptura(mon, segundos, tomar); else Esperar(segundos, tomar);
                };
                sel.Show(); sel.Activate();
            } catch (Exception e) { Log.Error("captura con demora: " + e.Message); }
        });
    }
    // Elegir una zona y leer el texto que hay en ella (no guarda imagen)
    public static void Texto() { Elegir(true); }
    static void Elegir(bool soloTexto) {
        Luego(() => {
            try {
                var v = SystemInformation.VirtualScreen;
                var foto = Tomar(v);
                var sel = new SeleccionArea(foto, v, soloTexto);
                sel.FormClosed += (s, e) => {
                    if (sel.Elegido.Width > 3 && sel.Elegido.Height > 3)
                        using (var b = foto.Clone(sel.Elegido, foto.PixelFormat)) {
                            if (soloTexto) Ocr.LeerYMostrar(b, UI);
                            else Guardar(b, Screen.FromRectangle(new Rectangle(sel.Elegido.X + v.X, sel.Elegido.Y + v.Y, sel.Elegido.Width, sel.Elegido.Height)));
                        }
                    foto.Dispose();
                };
                sel.Show(); sel.Activate();
            } catch (Exception e) { Log.Error("captura de área: " + e.Message); }
        });
    }
    // ---- Selector de color: la pantalla queda congelada con una lupa; un clic copia el color
    public static void Color() {
        Luego(() => {
            try {
                var v = SystemInformation.VirtualScreen; var foto = Tomar(v);
                var sel = new SeleccionColor(foto, v);
                sel.FormClosed += (s, e) => {
                    if (sel.Elegido.HasValue) {
                        var c = sel.Elegido.Value; string hex = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
                        try { Clipboard.SetText(hex); } catch { }
                        if (Avisar != null) Avisar(Idioma.T("Color copiado") + ": " + hex + "  ·  rgb(" + c.R + ", " + c.G + ", " + c.B + ")");
                    }
                    foto.Dispose();
                };
                sel.Show(); sel.Activate();
            } catch (Exception e) { Log.Error("selector de color: " + e.Message); }
        });
    }
    // ---- Grabar la pantalla: grabadora propia (MP4), ya no depende de la Xbox Game Bar
    public static bool Grabando { get { return Grabadora.Grabando; } }
    public static Action<string, string, double, string, string, Action> AvisoNotch;   // título, texto, segundos, ícono, botón, acción
    static bool contandoGrab;
    public static Screen MonitorGrab;   // monitor donde se está grabando: contador, ventanita y aviso final salen ahí
    public static void CancelarCuentaGrab() { contandoGrab = false; }   // al cancelar la cuenta regresiva, liberar para poder grabar de nuevo
    public static Action<Action> ContadorGrab;   // lo conecta la app: muestra la cuenta regresiva dentro del notch
    public static Action<string, Screen> VistaCapturaNotch;   // lo conecta la app: muestra el aviso de captura dentro del notch
    public static void Grabar() {
        Luego(() => {
            if (Grabadora.Grabando) { Grabadora.Detener(); return; }
            if (contandoGrab) return;   // ya hay una cuenta regresiva en curso
            contandoGrab = true;
            Screen monG = Screen.FromPoint(Cursor.Position); MonitorGrab = monG;   // monitor activo al pedir la grabación
            Action empezar = () => {
                contandoGrab = false;
                try { Grabadora.Empezar(monG.Bounds); } catch (Exception e) { if (Avisar != null) Avisar(Idioma.T("No se pudo empezar a grabar") + ": " + e.Message); return; }
                try { ControlGrabacion.Mostrar(); } catch { }   // ventanita Terminar/Esc, excluida de la captura
            };
            if (ContadorGrab != null) ContadorGrab(empezar);   // cuenta regresiva dentro del notch
            else ContadorGrabacion.Mostrar(empezar);           // respaldo: overlay centrado
        });
    }
    // Grabar solo una parte de la pantalla: primero se elige el área, luego la cuenta regresiva y graba esa región
    public static void GrabarArea() {
        Luego(() => {
            if (Grabadora.Grabando) { Grabadora.Detener(); return; }
            try {
                var v = SystemInformation.VirtualScreen;
                var foto = Tomar(v);
                var sel = new SeleccionArea(foto, v);
                sel.FormClosed += (s, e) => {
                    foto.Dispose();
                    if (sel.Elegido.Width <= 6 || sel.Elegido.Height <= 6) return;   // cancelado o selección muy chica
                    var region = new Rectangle(sel.Elegido.X + v.X, sel.Elegido.Y + v.Y, sel.Elegido.Width, sel.Elegido.Height);
                    if (contandoGrab) return;
                    contandoGrab = true;
                    MonitorGrab = Screen.FromRectangle(region);   // contador, ventanita y aviso final salen en el monitor del área grabada
                    Action empezar = () => {
                        contandoGrab = false;
                        try { Grabadora.Empezar(region); ControlGrabacion.Mostrar(); } catch (Exception ex) { if (Avisar != null) Avisar(Idioma.T("No se pudo empezar a grabar") + ": " + ex.Message); }
                    };
                    if (ContadorGrab != null) ContadorGrab(empezar); else ContadorGrabacion.Mostrar(empezar);
                };
                sel.Show(); sel.Activate();
            } catch (Exception e) { Log.Error("grabar área: " + e.Message); }
        });
    }
    public static void AbrirGrabaciones() {
        try { System.Diagnostics.Process.Start("explorer.exe", "\"" + Grabadora.Carpeta() + "\""); } catch { }
    }
    public static void EditarUltima() {
        string f = Ultima;
        if (f == null || !File.Exists(f)) {
            try { f = new DirectoryInfo(Carpeta).GetFiles("*.png").OrderByDescending(x => x.LastWriteTimeUtc).Select(x => x.FullName).FirstOrDefault(); } catch { }
        }
        if (f != null) EditorCaptura.Abrir(f); else if (Avisar != null) Avisar(Idioma.T("Todavía no hay capturas."));
    }
}
