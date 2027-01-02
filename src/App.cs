// Radar PC — aplicación principal
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

public static class Programa {
    public const string Version = "2.0.0-beta.174";
    [STAThread]
    static void Main() {
        bool nuevo;
        using (var mx = new Mutex(true, "RadarPC_unico", out nuevo)) {
            if (!nuevo) return;   // ya está abierto
            try { Win.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => Log.Error("UI: " + e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Error("fatal: " + e.ExceptionObject);
            var app = new Radar();
            Application.Run();
        }
    }
}

// Devolver a Windows la memoria que el programa ya no usa (lo que muestra el Administrador de tareas)
public static class Memoria {
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
    public static void Liberar() {
        try { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1)); } catch { }
    }
}

public class Radar {
    Config cfg;
    OverlayForm form;
    DashPanel dash;
    NotifyIcon bandeja;
    ContextMenuStrip menu;
    System.Windows.Forms.Timer tDatos, tPantalla, tAnim;
    int animSeg = 0;
    DateTime horasHasta = DateTime.MinValue; bool movido;
    System.Windows.Forms.Timer tMem;
    // Igual que la columna "Memoria" del Administrador de tareas (conjunto de trabajo privado)
    static PerformanceCounter pcMem;
    public static long MemoriaMB() {
        var p = Process.GetCurrentProcess();
        try {
            if (pcMem == null) pcMem = new PerformanceCounter("Process", "Working Set - Private", p.ProcessName, true);
            long v0 = (long)(pcMem.NextValue() / 1048576); if (v0 > 0) return v0;
        } catch { }
        try {
            using (var pc = new PerformanceCounter("Process", "Working Set - Private", p.ProcessName, true)) { long v = (long)(pc.NextValue() / 1048576); if (v > 0) return v; }
            p.Refresh(); return p.WorkingSet64 / 1048576;
        } catch { p.Refresh(); return p.WorkingSet64 / 1048576; }
    }
    string aviso; DateTime avisoHasta = DateTime.MinValue; bool saludoPendiente;
    int estado = 0;            // 1 = hay un juego en pantalla completa
    bool notch = false;
    Rectangle panelHome;       // última posición "normal" del widget (para ver si lo tapan mientras se juega)
    MiniWidgets minis;         // widgets separados (CPU/GPU/red/discos) que aparecen al jugar si está activada la opción
    bool autoBarra = false; DateTime autoBarraDesde = DateTime.UtcNow;   // estado de la barra automática + desde cuándo la condición difiere (anti-parpadeo)
    // Mientras se juega, si una ventana tapa el widget en OTRO monitor (el 2°), se activa la barra de juego automáticamente.
    // Con histéresis: la condición tiene que mantenerse ~1,5 s antes de prender o apagar, para que no oscile.
    bool AutoBarraTapado() {
        try {
            if ((cfg.Has("modo_notch_tapado") && !cfg.B("modo_notch_tapado"))   // opción desactivada
                || estado != 1 || Screen.AllScreens.Length < 2 || panelHome.Width <= 0) {
                autoBarra = false; autoBarraDesde = DateTime.UtcNow; return false;   // al dejar de jugar vuelve enseguida
            }
            var sPanel = Screen.FromRectangle(panelHome);
            var sJuego = Screen.FromHandle(Notch.Fg());
            bool crudo = sJuego.DeviceName != sPanel.DeviceName   // el widget en un monitor distinto al del juego
                         && Debajo.Hay(panelHome, form.Handle);   // y tapado por una ventana
            if (crudo == autoBarra) { autoBarraDesde = DateTime.UtcNow; return autoBarra; }   // estable: sin cambios
            if ((DateTime.UtcNow - autoBarraDesde).TotalMilliseconds >= 1500) { autoBarra = crudo; autoBarraDesde = DateTime.UtcNow; }
            return autoBarra;
        } catch { autoBarra = false; return false; }
    }
    bool? topAplicado = null; Rectangle monJuego;   // en qué monitor está el juego
    bool parpadeo = false, forzarPorAlerta = false; bool? tbClaroAnt = null;
    Point? drag; Point dragOrigen;
    string presentMon;
    Dictionary<string, List<double>> hist = new Dictionary<string, List<double>>();
    Dictionary<string, int> niveles = new Dictionary<string, int>();
    List<string> alertas = new List<string>();
    Dictionary<string, DateTime> desde = new Dictionary<string, DateTime>(), ultimoAviso = new Dictionary<string, DateTime>();

    static readonly Dictionary<string, string[]> Etq = new Dictionary<string, string[]> {
        { "cpu_uso", new[] { "CPU", "%" } }, { "cpu_temp", new[] { "CPU temp", "°C" } },
        { "gpu_uso", new[] { "GPU", "%" } }, { "gpu_temp", new[] { "GPU temp", "°C" } },
        { "ram_uso", new[] { "RAM", "%" } }, { "ram_gb", new[] { "RAM usada", " GB" } },
        { "vram_uso", new[] { "VRAM", "%" } },
        { "red_bajada", new[] { "Bajada", " Mbps" } }, { "red_subida", new[] { "Subida", " Mbps" } },
        { "total_bajado", new[] { "Total bajado", "" } }, { "total_subido", new[] { "Total subido", "" } },
        { "ping", new[] { "Ping", " ms" } }, { "bateria", new[] { "Batería", "%" } },
        { "discos", new[] { "Disco", "%" } }, { "procesos", new[] { "Programas", "%" } },
        { "volumen", new[] { "Volumen", "%" } }, { "calendario", new[] { "Hoy", "" } },
    };
    // Filas que no son un solo número (batería, discos, programas)
    bool FilaEspecial(string m, Dictionary<string, double> d, ref bool primero) {
        if (m == "ping") {
            int pm = Notch.PingMs; if (pm < 0) return true;
            dash.AddRowMax("Ping", pm + " ms", -1, pm > 120 ? 2 : pm > 60 ? 1 : 0, null, true, false, 0); dash.Clave("ping"); primero = false; return true;
        }
        if (m == "bateria") {
            if (!d.ContainsKey("bateria")) return true;   // PC de escritorio: no se muestra
            double b = d["bateria"]; bool carga = d.ContainsKey("bateria_carga") && d["bateria_carga"] > 0;
            string det = carga ? Idioma.T("cargando") : d.ContainsKey("bateria_min") ? TiempoBat(d["bateria_min"]) : "";
            int nv = carga ? 0 : b < 15 ? 2 : b < 30 ? 1 : 0;
            dash.AddRowMax(Idioma.T("Batería") + (det != "" ? "\t" + det : ""), b.ToString("N0") + "%", b / 100.0, nv, null, false, !primero, 0); primero = false; return true;
        }
        if (m == "discos") {
            bool g = !primero;
            foreach (var x in Sensores.Discos) {
                string kt = "disco_temp_" + x.Nombre; bool hayT = d.ContainsKey(kt); double td = hayT ? d[kt] : 0;
                int nv = x.LibreGB < 10 || td >= 75 ? 2 : x.LibreGB < 30 || td >= 65 ? 1 : 0;
                dash.AddRowMax(Idioma.T("Disco") + " " + x.Nombre + "\t" + (hayT ? td.ToString("N0") + "°C  ·  " : "") + x.LibreGB.ToString("N0") + " " + Idioma.T("GB libres"), x.Usado.ToString("N0") + "%", x.Usado / 100.0, nv, null, false, g, 0);
                g = false; primero = false;
            }
            return true;
        }
        if (m == "procesos") {
            bool g = !primero;
            foreach (var x in Sensores.Top) {
                dash.AddRowMax(x.Nombre + "\t" + x.RamMB.ToString("N0") + " MB", x.Cpu.ToString("N0") + "%", -1, x.Cpu > 60 ? 2 : x.Cpu > 30 ? 1 : 0, null, true, g, 0);
                dash.Clave("proc:" + x.Nombre);
                g = false; primero = false;
            }
            return true;
        }
        if (m == "volumen") {
            int v = volCache; if (v < 0) return true;
            string dev = audioNombre;
            dash.AddRowMax(Idioma.T("Volumen") + (dev != "" ? "\t" + dev : ""), audioMudo ? Idioma.T("silenciado") : v + "%", audioMudo ? 0 : v / 100.0, 0, null, false, !primero, 0);
            dash.Clave("volumen"); primero = false; return true;
        }
        if (m == "calendario") {
            var hoy = DateTime.Now; var cult = Idioma.Ingles ? System.Globalization.CultureInfo.GetCultureInfo("en-US") : System.Globalization.CultureInfo.GetCultureInfo("es-AR");
            string f = hoy.ToString("dddd d MMM", cult); f = f.Substring(0, 1).ToUpper() + f.Substring(1);
            dash.AddRowMax(Idioma.T("Hoy"), f.TrimEnd('.'), -1, 0, null, true, !primero, 0);
            var fe = Feriados.Proximo();
            if (fe.Value != "") {
                int dias = (int)(fe.Key - DateTime.Today).TotalDays;
                string cuando = dias == 0 ? Idioma.T("hoy") : dias == 1 ? Idioma.T("mañana") : string.Format(Idioma.T("en {0} días"), dias);
                dash.AddRowMax(Idioma.T("Próximo feriado") + "\t" + fe.Value, fe.Key.ToString("dd/MM") + " · " + cuando, -1, 0, null, true, false, 0);
            }
            primero = false; return true;
        }
        return false;
    }
    bool SoloJuego(string m) { return !cfg.Has("solo_juego_" + m) || cfg.B("solo_juego_" + m); }
    int volCache = -1; string audioNombre = ""; bool audioMudo = false; DateTime audioLeido = DateTime.MinValue;
    void LeerAudio() {
        if ((DateTime.UtcNow - audioLeido).TotalMilliseconds < 900) return;
        audioLeido = DateTime.UtcNow;
        volCache = Audio.Volumen(); audioMudo = Audio.Silenciado(); audioNombre = Audio.Actual();
    }
    static string TiempoBat(double min) {
        int h = (int)(min / 60), mm = (int)(min % 60);
        return Idioma.T("quedan") + " " + (h > 0 ? h + " h " : "") + mm + " min";
    }

    public Radar() {
        // Tema automático: si Windows o el fondo de pantalla cambian, se vuelve a aplicar
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => { try { form.BeginInvoke((Action)RevisarTema); } catch { } };
        var tTema = new System.Windows.Forms.Timer { Interval = 15000 }; tTema.Tick += (s, e) => RevisarTema(); tTema.Start();
        bool primeraVez = !File.Exists(Config.Ruta);
        cfg = Config.Cargar();
        Idioma.Ingles = cfg.S("idioma") == "en";
        OrdenarVram();
        // La dirección secreta del calendario se guarda cifrada (antes quedaba a la vista en config.json)
        try { string ics = cfg.S("google_ics"); if (ics != "" && !ics.StartsWith("dpapi:")) cfg.SetVarios(new Dictionary<string, object> { { "google_ics", Secretos.Proteger(ics) } }); } catch { }
        // La conexión con la cuenta de Google ya no existe: borrar el permiso que haya quedado guardado
        if (cfg.S("google_token") != "" || cfg.S("google_correo") != "") cfg.SetVarios(new Dictionary<string, object> { { "google_token", "" }, { "google_correo", "" } });   // de una función vieja
        if (!cfg.B("notch_monitor_v2")) cfg.SetVarios(new Dictionary<string, object> { { "notch_monitor", -2 }, { "notch_monitor_v2", true } });
        // Programas y volumen: activados, pero solo mientras se juega (una sola vez)
        if (!cfg.B("solo_juego_v1")) {
            var l = cfg.Lista("metricas");
            foreach (var m in new[] { "procesos", "volumen" }) if (!l.Contains(m)) l.Add(m);
            cfg.SetVarios(new Dictionary<string, object> { { "metricas", l.Cast<object>().ToArray() }, { "solo_juego_procesos", true }, { "solo_juego_volumen", true }, { "solo_juego_v1", true } });
        }
        // El modo juego compacto pasa a ser opcional (apagado): al jugar se ve el clima y todas las métricas, como antes
        // La solapa Casa viene apagada solo en instalaciones limpias; quien ya usaba Radar PC la conserva
        if (!cfg.B("notch_casa_v1")) cfg.SetVarios(new Dictionary<string, object> { { "notch_casa", !Config.Nueva || cfg.B("notch_casa") }, { "notch_casa_v1", true } });
        if (!cfg.B("notch_bandeja_v1")) cfg.SetVarios(new Dictionary<string, object> { { "notch_bandeja", cfg.B("notch_caja") || cfg.B("notch_bandeja") }, { "notch_bandeja_v1", true } });
        if (!cfg.B("esquina_v1")) cfg.SetVarios(new Dictionary<string, object> { { "esquina_activa", Config.Nueva ? cfg.S("esquina_activa") : "abajo_der" }, { "esquina_v1", true } });
        if (!cfg.B("notch_barra_v1")) cfg.SetVarios(new Dictionary<string, object> { { "notch_hora", false }, { "notch_clima", true }, { "notch_temps", true }, { "notch_barra_v1", true } });
        // La ventana de Configuración se ve normal (sin acrílico ni mica), una sola vez para quien ya lo tenía puesto
        if (!cfg.B("efecto_ventana_v1")) cfg.SetVarios(new Dictionary<string, object> { { "efecto_ventana", "ninguno" }, { "efecto_ventana_v1", true } });
        if (!cfg.B("estilo_notch_juego_v1")) cfg.SetVarios(new Dictionary<string, object> { { "estilo_notch_juego", "tira" }, { "estilo_notch_juego_v1", true } });
        if (!cfg.B("modo_juego_v2")) cfg.SetVarios(new Dictionary<string, object> { { "modo_juego", false }, { "modo_juego_v2", true } });
        if (!cfg.B("anim_widget_off_v102")) cfg.SetVarios(new Dictionary<string, object> { { "clima_animacion", "no" }, { "anim_widget_off_v102", true } });   // apagar la animación del clima en el widget del escritorio
        if (primeraVez) { var t0 = new System.Windows.Forms.Timer { Interval = 1500 }; t0.Tick += (s, e) => { t0.Stop(); t0.Dispose(); Asistente(); }; t0.Start(); }
        else saludoPendiente = true;   // el saludo se muestra dentro del notch, apenas se crea
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        // PresentMon (FPS): junto al exe o en la instalación de Monitor Overlay
        foreach (var dir in new[] { Path.Combine(baseDir, "presentmon"),
                 Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"MonitorOverlay\presentmon") }) {
            try { if (Directory.Exists(dir)) { presentMon = Directory.GetFiles(dir, "PresentMon*.exe", SearchOption.AllDirectories).FirstOrDefault(f => !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), "Service|Setup|Installer")); if (presentMon != null) break; } } catch { }
        }
        // Sensores de temperatura: abrir LibreHardwareMonitor con la tarea del instalador (sin pedir permisos)
        try {
            if (Process.GetProcessesByName("LibreHardwareMonitor").Length == 0) {
                var pr = Process.Start(new ProcessStartInfo("schtasks.exe", "/Run /TN \"RadarPC Sensores\"") { CreateNoWindow = true, UseShellExecute = false });
                pr.WaitForExit(5000);
                if (pr.ExitCode != 0)   // instalación vieja de Monitor Overlay
                    Process.Start(new ProcessStartInfo("schtasks.exe", "/Run /TN \"MonitorOverlay Sensores\"") { CreateNoWindow = true, UseShellExecute = false });
            }
        } catch { }
        Sensores.IntervaloMs = Math.Max(500, cfg.I("refresco_ms"));
        Sensores.Iniciar();
        Media.Cfg = cfg; Clima.Cfg = cfg;
        Media.Iniciar(); Clima.Iniciar();

        form = new OverlayForm();
        form.FormBorderStyle = FormBorderStyle.None; form.ShowInTaskbar = false; form.StartPosition = FormStartPosition.Manual;
        form.Text = "Radar PC";
        form.Icon = Icono();
        CrearMenu();
        bandeja = new NotifyIcon { Icon = IconoBandeja(), Text = "Radar PC v" + Programa.Version, Visible = true, ContextMenuStrip = menu };
        bandeja.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) MostrarPanel(); };
        bandeja.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) AbrirConfiguracion(); };
        form.DoubleClick += (s, e) => AbrirConfiguracion();
        form.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && !cfg.B("anclado")) { drag = Cursor.Position; dragOrigen = form.Location; } };
        form.MouseMove += (s, e) => { if (drag.HasValue && e.Button == MouseButtons.Left) { var c = Cursor.Position; form.Location = new Point(dragOrigen.X + c.X - drag.Value.X, dragOrigen.Y + c.Y - drag.Value.Y); } };
        form.MouseUp += (s, e) => {
            if (drag.HasValue && e.Button == MouseButtons.Left) {
                var c = Cursor.Position;
                movido = Math.Abs(c.X - drag.Value.X) + Math.Abs(c.Y - drag.Value.Y) > 3;
                if (movido) { cfg.Set("x", form.Left); cfg.Set("y", form.Top); }
            }
            drag = null;
        };
        form.MouseClick += (s, e) => { if (dash != null && e.Button == MouseButtons.Left) { if (movido) { movido = false; return; }   // fue un arrastre, no un clic
            string h = dash.HitTestGlass(e.X, e.Y);
            if (h == "clima") {   // tocar el clima alterna entre la semana y las próximas horas (vuelve solo a los 30 s)
                dash.VerHoras = !dash.VerHoras; horasHasta = DateTime.UtcNow.AddSeconds(30);
                dash.Done(); Pintar(); return;
            }
            if (h == "volumen") { MenuAudio(); return; }
            if (h == "temporizador") { new TemporizadorVentana().Show(); return; }
            if (h.StartsWith("proc:")) { Programas.Cerrar(form, h.Substring(5)); return; }
            if (h.StartsWith("fila:")) { string k = h.Substring(5); if (Historial.Claves.Contains(k)) HistorialVentana.Abrir(k); return; }
            if (!string.IsNullOrEmpty(h)) Media.Accion(h, () => { try { form.BeginInvoke((Action)(() => Actualizar())); } catch { } }); } };
        form.ContextMenuStrip = menu;
        // Rueda del mouse sobre la fila de volumen: subir o bajar
        form.MouseWheel += (s, e) => {
            if (dash == null) return;
            if (dash.HitTestGlass(e.X, e.Y) == "volumen") { Audio.Cambiar(e.Delta > 0 ? 2 : -2); audioLeido = DateTime.MinValue; Actualizar(); }
        };
        form.FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; form.Hide(); } };

        Construir();
        form.Show(); form.Hide();   // crear la ventana
        Posicionar();
        tDatos = new System.Windows.Forms.Timer { Interval = Math.Max(500, cfg.I("refresco_ms")) };
        tDatos.Tick += (s, e) => { try { Actualizar(); } catch (Exception ex) { Log.Error("Actualizar: " + ex); } };
        tPantalla = new System.Windows.Forms.Timer { Interval = 1000 };
        tPantalla.Tick += (s, e) => { try { Chequear(); } catch (Exception ex) { Log.Error("Chequear: " + ex); } };
        // Animación de los íconos del clima: "periodica" (3 s cada 20 s), "continua" o "no"
        tAnim = new System.Windows.Forms.Timer { Interval = 1000 };
        tAnim.Tick += (s, e) => {
            try {
                if (dash == null) return;
                if (notch) { dash.GlassHwnd = IntPtr.Zero; if (dash.Animando) dash.DetenerAnim(); return; }
                dash.GlassHwnd = form.Handle;
                string modo = cfg.S("clima_animacion");
                if (modo == "no" || Clima.Actual == null || !form.Visible) { if (dash.Animando) dash.DetenerAnim(); return; }
                if (modo == "continua") { if (!dash.Animando) dash.Animar(0, true); return; }
                if (++animSeg >= 20) { animSeg = 0; dash.Animar(3000, false); }
            } catch { }
        };
        // Memoria que usa Radar PC (se ve en el cartelito de la bandeja y en Acerca de)
        tMem = new System.Windows.Forms.Timer { Interval = 5000 };
        int ciclos = 0;
        // Devolver memoria a Windows cada 5 minutos (y no con el notch abierto): hacerlo seguido obligaba a recargarla y trababa las animaciones
        tMem.Tick += (s, e) => { if (++ciclos % 60 == 0 && (notchEsc == null || !notchEsc.Abierto)) Memoria.Liberar(); try { bandeja.Text = "Radar PC v" + Programa.Version + " · RAM " + MemoriaMB() + " MB"; } catch { } };
        tMem.Start();
        Memoria.Liberar();
        if (cfg.S("version_vista") == "") cfg.Set("version_vista", Config.Nueva ? Programa.Version : "2.0.0-beta.148");   // 148: la última sin actualizaciones
        var tAct = new System.Windows.Forms.Timer { Interval = 10000 }; tAct.Tick += (s, e) => { try { RevisarActualizacion(); } catch (Exception ex) { Log.Error("actualizaciones: " + ex); } }; tAct.Start();
        // Una sola vez, a los 15 minutos de usarlo: la solapa Casa existe, pero viene apagada porque no todos tienen luces inteligentes
        if (!cfg.B("casa_contada")) {
            var tCasa = new System.Windows.Forms.Timer { Interval = 900000 };
            tCasa.Tick += (s, e) => {
                try {
                    if (cfg.B("notch_casa") || cfg.B("casa_contada")) { tCasa.Stop(); cfg.Set("casa_contada", true); return; } if (notchEsc == null) return;
                    if (notchEsc.AvisoRadar(Idioma.T("¿Tenés luces inteligentes?"), Idioma.T("Manejalas desde acá, en Casa."), 12, "\uEA80", Idioma.T("Activar Casa"), () => { cfg.Set("notch_casa", true); Recargar(); })) { tCasa.Stop(); cfg.Set("casa_contada", true); }
                } catch (Exception ex) { Log.Error("aviso casa: " + ex.Message); }
            }; tCasa.Start();
        }
        tDatos.Start(); tPantalla.Start(); tAnim.Start();
        Chequear();
    }

    Icon Icono() { try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return SystemIcons.Application; } }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    // Icono monocromático (blanco, plano) para la bandeja del sistema, para que combine con el resto de los iconos
    // ¿La barra de tareas de Windows está en tema claro? (para que el ícono se vea)
    bool TaskbarClaro() {
        try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) { var v = k != null ? k.GetValue("SystemUsesLightTheme") : null; if (v is int) return (int)v == 1; } } catch { }
        return false;
    }
    // Ícono de bandeja: los ojitos de Bindi, planos, blancos o negros según el tema del sistema
    Icon IconoBandeja() {
        try {
            Color col = TaskbarClaro() ? Color.FromArgb(28, 28, 30) : Color.White;
            int s = 32;
            using (var bmp = new Bitmap(s, s)) {
                using (var g = Graphics.FromImage(bmp)) {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
                    // Ícono plano: un velocímetro (monitor de rendimiento)
                    using (var b = new SolidBrush(col)) {
                        float cx = 16f, cy = 22.5f, r = 13f;
                        using (var pen = new Pen(col, 3.6f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                            g.DrawArc(pen, cx - r, cy - r, 2 * r, 2 * r, 180, 180);   // arco superior
                        double ang = Math.PI * (1 + 0.72);                            // aguja apuntando arriba a la derecha
                        float nx = cx + (float)Math.Cos(ang) * (r - 2f), ny = cy + (float)Math.Sin(ang) * (r - 2f);
                        using (var pen = new Pen(col, 3.1f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                            g.DrawLine(pen, cx, cy, nx, ny);
                        g.FillEllipse(b, cx - 2.9f, cy - 2.9f, 5.8f, 5.8f);           // eje
                    }
                }
                IntPtr h = bmp.GetHicon();
                try { using (var tmp = Icon.FromHandle(h)) return (Icon)tmp.Clone(); }
                finally { DestroyIcon(h); }
            }
        } catch { return Icono(); }
    }
    // Temas de colores listos (solo con el tema oscuro). "personal" usa los colores elegidos a mano.
    static readonly Dictionary<string, string[]> Paletas = new Dictionary<string, string[]> {
        //                      fondo      texto      etiqueta   acento 1   acento 2
        { "bindi",     new[] { "#16120B", "#FFF6E5", "#CDB98F", "#E8B23A", "#8BC34A" } },
        { "neon",      new[] { "#0B0820", "#F5F3FF", "#A79CD9", "#FF3EA5", "#00E5FF" } },
        { "minimal",   new[] { "#111111", "#EDEDED", "#9A9A9A", "#EDEDED", "#8A8A8A" } },
        { "oceano",    new[] { "#071A24", "#E6F7FF", "#8FB8C9", "#2EC4B6", "#3A86FF" } },
        { "atardecer", new[] { "#1E0F14", "#FFF1EB", "#D7A99A", "#FF7A59", "#FFC15E" } },
    };
    static readonly string[] ClavesPaleta = { "color_fondo", "color_texto", "color_etiqueta", "color_acento1", "color_acento2" };
    string[] PaletaActiva() {
        if (cfg.S("tema") == "claro" || !cfg.Has("paleta")) return null;
        string[] p; return Paletas.TryGetValue(cfg.S("paleta"), out p) ? p : null;
    }
    // Tema "Horizonte": colores propios del panel y de los mini widgets, sin tocar los que eligió el usuario
    bool Horizonte { get { return cfg.S("estilo_panel").StartsWith("horizonte"); } }   // claro, gris o negro
    bool Vidrio { get { return cfg.S("estilo_panel") == "transparente"; } }   // el fondo desenfocado, igual que en el notch
    int TonoH { get { return DashPanel.TonoDe(cfg.S("estilo_panel")); } }
    Color CBarra(string k) { return C(k, false); }   // la barra de juego sigue con los colores de siempre
    Color C(string k, bool panel = true) {
        if (panel && Horizonte) { string hz = DashPanel.ColorHorizonte(k, TonoH); if (hz != null) return DashPanel.Hex(hz); }
        if (panel && Vidrio) { string vz = k == "color_texto" ? "#FFFFFF" : k == "color_etiqueta" ? "#DDE0E6" : k == "color_fondo" ? "#141416" : k == "color_advertencia" ? "#FFC46B" : k == "color_critico" ? "#FF9C92" : null; if (vz != null) return DashPanel.Hex(vz); }
        var p = PaletaActiva();
        if (p != null) { int i = Array.IndexOf(ClavesPaleta, k); if (i >= 0) return DashPanel.Hex(p[i]); }
        return DashPanel.Hex(cfg.S(k));
    }

    // ---------------------------------------------------------------- actualizaciones
    // Solo avisa: la actualización empieza cuando la persona toca el botón. El aviso vuelve cada vez que se prende la PC (o al otro día) hasta que actualiza.
    DateTime proxBusqueda = DateTime.UtcNow.AddSeconds(25); string versionAvisada = ""; bool novPedida; ToolStripMenuItem itAct;
    void RevisarActualizacion() {
        // Recién actualizado: una ventana con lo que cambió, una sola vez. Queda hasta que se cierra, así no se pierde.
        if (cfg.S("version_vista") != Programa.Version) {
            if (!Publicado.EsMasNueva(Programa.Version, cfg.S("version_vista"))) { cfg.Set("version_vista", Programa.Version); return; }
            if (!novPedida) { novPedida = true; proxBusqueda = DateTime.UtcNow.AddHours(1); Actualizador.Buscar(); return; }
            if (Actualizador.Buscando || estado == 1 || ActualizarVentana.Visible_) return;
            var u = Actualizador.Ultima; ActualizarVentana.Novedades(u != null && u.Version == Programa.Version ? u : new Publicado { Version = Programa.Version });
            cfg.Set("version_vista", Programa.Version); return;
        }
        if (!cfg.B("avisar_actualizaciones") || !Actualizador.Instalado) return;
        if (DateTime.UtcNow >= proxBusqueda && !Actualizador.Buscando) { proxBusqueda = DateTime.UtcNow.AddHours(1); Actualizador.Buscar(() => { if (Actualizador.Fallo) proxBusqueda = DateTime.UtcNow.AddMinutes(10); }); return; }
        var n = Actualizador.Nueva; if (n == null || Actualizador.EnCurso || ActualizarVentana.Visible_) return;
        string hoy = n.Version + " " + DateTime.Today.ToString("yyyyMMdd"); if (versionAvisada == hoy) return;
        if (Win.FullscreenState(form.Handle) == 1 || Actualizador.MinutosSinUso() > 3) return;   // ni encima de un juego o un video, ni cuando no hay nadie
        versionAvisada = hoy; ActualizarVentana.Abrir(false);
    }
    void CrearMenu() {
        menu = new ContextMenuStrip();
        itAct = new ToolStripMenuItem("Actualizar") { Visible = false }; itAct.Font = new Font(itAct.Font, FontStyle.Bold); itAct.Click += (s, e) => ActualizarVentana.Abrir(true); menu.Items.Add(itAct);
        menu.Opening += (s, e) => { var n = Actualizador.Nueva; itAct.Visible = n != null && Actualizador.Instalado; if (n != null) itAct.Text = Idioma.T("Actualizar a la") + " " + Publicado.Corta(n.Version); };
        menu.Items.Add("Buscar archivos…", null, (s, e) => BuscadorArchivos.Abrir());
        var conf = menu.Items.Add("Configuración…", null, (s, e) => AbrirConfiguracion());
        conf.Font = new Font(conf.Font, FontStyle.Bold);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Mostrar / ocultar", null, (s, e) => AlternarMostrar());
        var siempre = new ToolStripMenuItem("Mostrar siempre (no solo en juegos)") { CheckOnClick = true, Checked = cfg.B("mostrar_siempre") };
        siempre.Click += (s, e) => { cfg.Set("mostrar_siempre", siempre.Checked); Chequear(); };
        menu.Items.Add(siempre);
        var nt = new ToolStripMenuItem("Modo notch al jugar") { CheckOnClick = true, Checked = cfg.B("modo_notch") };
        nt.Click += (s, e) => { cfg.Set("modo_notch", nt.Checked); };
        menu.Items.Add(nt);
        var top = new ToolStripMenuItem("Siempre encima") { CheckOnClick = true, Checked = cfg.B("siempre_encima") };
        var bajo = new ToolStripMenuItem("Debajo de todo") { CheckOnClick = true, Checked = DebajoDeTodo };
        top.Click += (s, e) => { cfg.Set("siempre_encima", top.Checked); if (top.Checked) { cfg.Set("debajo_de_todo", false); bajo.Checked = false; } topAplicado = null; };
        bajo.Click += (s, e) => { cfg.Set("debajo_de_todo", bajo.Checked); if (bajo.Checked) { cfg.Set("siempre_encima", false); top.Checked = false; } topAplicado = null; };
        menu.Items.Add(top);
        menu.Items.Add(bajo);
        var anclar = new ToolStripMenuItem("Anclar widget (evitar moverlo)") { CheckOnClick = true, Checked = cfg.B("anclado") };
        anclar.Click += (s, e) => { cfg.Set("anclado", anclar.Checked); };
        menu.Items.Add(anclar);
        var brillo = new ToolStripMenuItem("Brillo del widget");
        foreach (var o in new[] { new KeyValuePair<string, double>("Mucho más oscuro", -0.8), new KeyValuePair<string, double>("Un poco más oscuro", -0.4), new KeyValuePair<string, double>("Normal", 0), new KeyValuePair<string, double>("Un poco más claro", 0.4), new KeyValuePair<string, double>("Mucho más claro", 0.8) }) {
            double v = o.Value; var it = new ToolStripMenuItem(o.Key) { Tag = v };
            it.Click += (s, e) => { cfg.Set("brillo_panel", v); Pintar(); };
            brillo.DropDownItems.Add(it);
        }
        brillo.DropDownOpening += (s, e) => { foreach (ToolStripMenuItem it in brillo.DropDownItems) it.Checked = Math.Abs((double)it.Tag - Luz) < 0.01; };
        Idioma.Traducir(brillo.DropDownItems);
        menu.Items.Add(brillo);
        menu.Items.Add("Restablecer posición", null, (s, e) => { cfg.Set("x", null); cfg.Set("y", null); Posicionar(); });
        menu.Items.Add(new ToolStripSeparator());
        var itNotch = new ToolStripMenuItem("Notch de escritorio") { Checked = !cfg.Has("notch_escritorio") || cfg.B("notch_escritorio") };
        itNotch.Click += (s, e) => {
            bool v = !itNotch.Checked; itNotch.Checked = v;
            cfg.SetVarios(new Dictionary<string, object> { { "notch_escritorio", v } });
            if (notchEsc != null) { notchEsc.SetConfig(cfg); notchEsc.Actualizar(estado == 1); SincronizarNotches(estado == 1, false); }
        Capturas.CarpetaElegida = cfg.S("carpeta_capturas");
        if (notchEsc != null) ActivarAtajos();
        };
        menu.Items.Add(itNotch);
        menu.Items.Add("Capturar un área", null, (s, e) => Capturas.Area());
        menu.Items.Add("Historial…", null, (s, e) => HistorialVentana.Abrir(null));
        menu.Items.Add("Temporizador…", null, (s, e) => new TemporizadorVentana().Show());
        menu.Items.Add("Asistente de inicio…", null, (s, e) => Asistente());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Abrir carpeta de configuración", null, (s, e) => { try { Process.Start("explorer.exe", Config.Carpeta); } catch { } });
        menu.Items.Add("Recargar configuración", null, (s, e) => Recargar());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Radar PC v" + Programa.Version).Enabled = false;
        menu.Items.Add("Salir", null, (s, e) => Salir());
        Idioma.Traducir(menu.Items);
    }
    void Asistente() {
        using (var b = new Bienvenida(cfg)) if (b.ShowDialog() == DialogResult.OK) Recargar();
    }

    void MenuAudio() {
        var m = new ContextMenuStrip(); string act = Audio.IdActual();
        foreach (var x in Audio.Salidas()) {
            var id = x.Key; var it = new ToolStripMenuItem(x.Value) { Checked = id == act };
            it.Click += (s, e) => { Audio.Elegir(id); audioLeido = DateTime.MinValue; Actualizar(); };
            m.Items.Add(it);
        }
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(Audio.Silenciado() ? Idioma.T("Quitar silencio") : Idioma.T("Silenciar"), null, (s, e) => { Audio.AlternarSilencio(); audioLeido = DateTime.MinValue; Actualizar(); });
        m.Show(Cursor.Position);
    }

    void AbrirConfiguracion() {
        var ab = Configuracion.Abierta;
        if (ab != null && !ab.IsDisposed) {
            try {
                if (!ab.Visible) ab.Show();
                if (ab.WindowState == FormWindowState.Minimized) ab.WindowState = FormWindowState.Normal;
                // Si quedó fuera de las pantallas (por ejemplo, en un monitor que ya no está), se trae al centro
                if (!Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(ab.Bounds))) ab.Location = new Point(Screen.PrimaryScreen.WorkingArea.X + (Screen.PrimaryScreen.WorkingArea.Width - ab.Width) / 2, Screen.PrimaryScreen.WorkingArea.Y + (Screen.PrimaryScreen.WorkingArea.Height - ab.Height) / 2);
                ab.TopMost = true; ab.Activate(); ab.TopMost = false; return;
            } catch { try { ab.Dispose(); } catch { } Configuracion.Abierta = null; }
        }
        Configuracion.Abierta = null;
        try {
            var c = new Configuracion(Config.Cargar(), () => { try { form.BeginInvoke((Action)Recargar); } catch { } });
            c.StartPosition = FormStartPosition.CenterScreen; c.Show(); c.TopMost = true; c.Activate(); c.TopMost = false;
        } catch (Exception ex) {
            Configuracion.Abierta = null;
            string log = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RadarPC", "error-configuracion.txt");
            try { System.IO.File.WriteAllText(log, DateTime.Now + "\r\n" + ex); } catch { }
            MessageBox.Show("No se pudo abrir la configuración:\n\n" + ex.Message + "\n\nEl detalle quedó guardado en:\n" + log, "Radar PC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // La VRAM es la memoria de la placa de video: va junto a la GPU (una sola vez, después se respeta el orden que elija el usuario)
    void OrdenarVram() {
        if (cfg.B("orden_vram_ok")) return;
        var l = cfg.Lista("metricas");
        if (l.Contains("vram_uso")) {
            l.Remove("vram_uso");
            int i = l.IndexOf("gpu_temp"); if (i < 0) i = l.IndexOf("gpu_uso");
            if (i >= 0) l.Insert(i + 1, "vram_uso"); else l.Add("vram_uso");
        }
        cfg.SetVarios(new Dictionary<string, object> { { "metricas", l.Cast<object>().ToArray() }, { "orden_vram_ok", true } });
    }

    string temaAnt;
    void RevisarTema() {
        string t = cfg.S("tema");
        if (temaAnt != null && t != temaAnt) { temaAnt = t; Recargar(); return; }
        temaAnt = t;
    }

    void Recargar() {
        cfg = Config.Cargar();
        if (notchEsc != null) { notchEsc.SetConfig(cfg); notchEsc.Actualizar(estado == 1); }
        foreach (var n in notchExtras) n.SetConfig(cfg);
        SincronizarNotches(estado == 1, false);
        if (minis != null) minis.SetConfig(cfg);
        Idioma.Ingles = cfg.S("idioma") == "en";
        Media.Cfg = cfg; Clima.Cfg = cfg; Clima.Forzar();
        Sensores.IntervaloMs = Math.Max(500, cfg.I("refresco_ms"));
        Construir(); topAplicado = null;
        var viejo = menu; CrearMenu(); bandeja.ContextMenuStrip = menu; form.ContextMenuStrip = menu; viejo.Dispose();
        Pintar(); Posicionar(); Chequear();
    }

    void Salir() {
        try { FondoJuego.Restaurar(); } catch { }   // por si se cierra jugando, sacar el fondo negro
        try { FpsMon.Stop(); } catch { }
        try { Notch.PingDetener(); } catch { }
        try { tDatos.Stop(); tPantalla.Stop(); tAnim.Stop(); } catch { }
        bandeja.Visible = false; bandeja.Dispose();
        Application.Exit();
    }

    // Clic izquierdo en la bandeja: SOLO mostrar el panel (nunca ocultarlo por accidente).
    // "Debajo de todo" viene activado de fábrica: queda detrás de todas las ventanas salvo que lo apagues
    bool DebajoDeTodo { get { return !cfg.Has("debajo_de_todo") || cfg.B("debajo_de_todo"); } }
    void MostrarPanel() {
        if (!cfg.B("mostrar_siempre")) { AlternarMostrar(); return; }
        try { if (!form.Visible) Aparecer(); else if (DebajoDeTodo) Win.SetBottom(form.Handle); else Win.SetTop(form.Handle, true); } catch { }
    }
    void AlternarMostrar() {
        bool v = !cfg.B("mostrar_siempre");
        cfg.Set("mostrar_siempre", v);
        foreach (ToolStripItem i in menu.Items) { var mi = i as ToolStripMenuItem; if (mi != null && mi.Text.StartsWith("Mostrar siempre")) mi.Checked = v; }
        Chequear();
    }

    void Construir() {
        if (dash != null) dash.Dispose();
        dash = new DashPanel();
        dash.Horizonte = Horizonte; dash.Tono = TonoH; dash.Vidrio = Vidrio;
        dash.BackColor = !Horizonte && !Vidrio && cfg.S("tema") == "claro" ? DashPanel.Hex("#F4F6F9") : C("color_fondo");
        dash.Title = cfg.S("titulo"); dash.FontName = cfg.S("fuente_etiqueta");
        dash.PanelWidth = cfg.I("ancho_panel"); dash.Escala = EscalaAutoPanel((float)Math.Max(0.5, cfg.D("escala")));
        dash.CText = C("color_texto"); dash.CLabel = C("color_etiqueta");
        if (textoOscuro) ColoresTexto(true);
        dash.CAccent1 = C("color_acento1"); dash.CAccent2 = C("color_acento2");
        dash.CWarn = C("color_advertencia"); dash.CCrit = C("color_critico"); dash.CTrack = C("color_pista");
        foreach (var m in cfg.Lista("metricas")) if (Etq.ContainsKey(m)) dash.AddRow(Etq[m][0], "--", -1, 0, null, false, false);
        dash.Done();
    }

    void Posicionar() {
        var tam = TamPanel();
        if (cfg.Has("x") && cfg.Has("y")) {
            var pt = new Point(cfg.I("x"), cfg.I("y"));
            if (Screen.AllScreens.Any(sc => sc.Bounds.Contains(pt))) { form.Location = pt; return; }
        }
        var pant = Screen.AllScreens.OrderBy(sc => sc.Primary ? 0 : 1).ToArray();
        var b = pant[Math.Min(Math.Max(0, cfg.I("monitor_index")), pant.Length - 1)].WorkingArea;   // sin la barra de tareas
        int mg = cfg.I("margen") - (cfg.B("sombra") ? 18 : 0);   // el margen se mide desde el borde visible, no desde la sombra
        string pos = cfg.S("posicion");
        int x = pos.Contains("izquierda") ? b.Left + mg : pos.Contains("derecha") ? b.Right - tam.Width - mg : b.Left + (b.Width - tam.Width) / 2;
        int y = pos.Contains("arriba") ? b.Top + mg : pos.Contains("abajo") ? b.Bottom - tam.Height - mg : b.Top + (b.Height - tam.Height) / 2;
        // Si el notch está en esa misma esquina, el widget le deja el lugar
        try {
            string ln = cfg.S("notch_lugar"), ladoN = ln.EndsWith("_izq") ? "izquierda" : ln.EndsWith("_der") ? "derecha" : "centro"; bool abajoN = ln.StartsWith("esquina"); int mon = cfg.Has("notch_monitor") ? cfg.I("notch_monitor") : -2;
            bool ahi = mon == -2 || mon == -3 || (mon >= 0 && mon < Screen.AllScreens.Length ? Screen.AllScreens[mon] : Screen.PrimaryScreen).WorkingArea == b;
            if (cfg.B("notch_escritorio") && ahi && ln != "arriba" && pos.Contains(ladoN) && pos.Contains(abajoN ? "abajo" : "arriba")) {
                int corre = NotchEscritorio.AltoBarra(cfg, Screen.FromRectangle(b)); y += abajoN ? -corre : corre;
            }
        } catch (Exception ex) { Log.Error("lugar del widget: " + ex.Message); }
        form.Location = new Point(x, y);
    }
    Size TamPanel() { int s = cfg.B("sombra") ? 18 : 0; return new Size(dash.Width + 2 * s, dash.Height + 2 * s); }

    // ---------------------------------------------------------------- pantalla completa / visibilidad
    DateTime juegoDesde = DateTime.MinValue;
    static readonly string[] NoJuegos = { "snippingtool", "screenclippinghost", "screensketch", "sharex", "lightshot", "greenshot", "snagit32", "snagiteditor",
        "explorer", "shellexperiencehost", "startmenuexperiencehost", "searchhost", "searchapp", "lockapp", "textinputhost", "gamebar", "gamebarftserver",
        "applicationframehost", "radarpc", "obs64", "flameshot", "picpick", "monosnap", "screentogif" };
    // Navegadores y reproductores de video: un video en pantalla completa no es un juego
    static readonly string[] Navegadores = { "msedge", "chrome", "firefox", "opera", "opera_gx", "brave", "vivaldi", "arc", "iexplore", "waterfox", "librewolf",
        "vlc", "mpc-hc", "mpc-hc64", "mpc-be", "mpc-be64", "potplayermini", "potplayermini64", "kmplayer", "wmplayer", "video.ui", "microsoft.media.player", "mpv",
        "netflix", "disneyplus", "primevideo", "stremio", "plex", "kodi", "spotify", "whatsapp", "telegram", "discord", "obs64", "powerpnt", "acrord32", "msedgewebview2" };
    static readonly string[] PrefijosNoJuegos = { "wacos", "rainmeter", "wallpaper32", "wallpaper64", "wallpaperengine", "lively", "seelen", "yasb", "nexus", "objectdock",
        "rocketdock", "startallback", "explorerpatcher", "translucenttb", "taskbarx", "roundedtb", "droptop", "fancywm", "komorebi", "glazewm" };
    bool NoEsJuego() {
        try {
            int pid = FpsMon.ForegroundPid();
            if (pid <= 0) return true;
            string n = Process.GetProcessById(pid).ProcessName.ToLowerInvariant();
            if (NoJuegos.Contains(n)) return true;
            // Programas que imitan otro sistema o cambian el escritorio (WacOS, Rainmeter, Wallpaper Engine…) no son juegos
            foreach (var pre in PrefijosNoJuegos) if (n.StartsWith(pre)) return true;
            if (Navegadores.Contains(n) && !cfg.B("juegos_en_navegador")) return true;
            // Y los que el usuario agregó en Configuración → Métricas → Juegos
            foreach (var x in cfg.S("no_juegos").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)) {
                string t = x.Trim().ToLowerInvariant(); if (t.EndsWith(".exe")) t = t.Substring(0, t.Length - 4);
                if (t != "" && (n == t || n.StartsWith(t))) return true;
            }
            return false;
        } catch { return false; }
    }

    NotchEscritorio notchEsc;

    Atajos atajos; GanchoTeclado ganchoPortapapeles; GanchoDobleAlt ganchoDobleAlt;
    // "Todos los monitores": el notch principal va en la pantalla principal y se crea uno más por cada otra pantalla
    List<NotchEscritorio> notchExtras = new List<NotchEscritorio>();
    List<NotchEscritorio> notchLetras = new List<NotchEscritorio>();
    // El notch que vive en el monitor donde se está grabando (para que contador y aviso final salgan ahí)
    // Recordatorios: de a uno, y cada uno queda en el notch hasta que se toca o pasa un buen rato. Si la PC estaba apagada, suspendida o bloqueada, se avisa al volver
    readonly DateTime arranque = DateTime.UtcNow; DateTime recProximo = DateTime.MinValue, recEspera = DateTime.MinValue; bool bloqueada, escuchaBloqueo;
    void RevisarRecordatorios() {
        if (!escuchaBloqueo) {
            escuchaBloqueo = true;
            try { Microsoft.Win32.SystemEvents.SessionSwitch += (s, e) => { if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) bloqueada = true; else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) { bloqueada = false; recProximo = DateTime.UtcNow.AddSeconds(3); } }; } catch { }
        }
        if (bloqueada || DateTime.UtcNow < recProximo || (DateTime.UtcNow - arranque).TotalSeconds < 15) return;   // recién prendida: primero que termine de aparecer el escritorio
        var l = Recordatorios.Vencidos(cfg); if (l.Count == 0) { recEspera = DateTime.MinValue; return; }
        var r = l[0]; double tarde = (DateTime.Now - r.Cuando).TotalMinutes; bool atrasado = tarde > 3; var n = notchEsc;
        string hora = r.Cuando.ToString("H:mm"), dia = r.Cuando.Date == DateTime.Today ? Idioma.T("hoy") : r.Cuando.Date == DateTime.Today.AddDays(-1) ? Idioma.T("ayer") : r.Cuando.ToString("d MMM", System.Globalization.CultureInfo.GetCultureInfo(Idioma.Ingles ? "en-US" : "es-AR")).Replace(".", "");
        string sub = atrasado ? Idioma.T("Atrasado, era para") + " " + dia + ", " + hora : Idioma.T("Recordatorio de las") + " " + hora;
        Action posponer = () => { try { Recordatorios.Agregar(cfg, DateTime.Now.AddMinutes(10), r.Texto); } catch { } };
        bool ok = n != null && n.AvisoRecordatorio(r.Texto, sub, atrasado ? 600 : 90, posponer);
        if (!ok && n != null && n.Ocupado) {   // el notch está abierto o mostrando otro aviso: se espera un poco
            if (recEspera == DateTime.MinValue) recEspera = DateTime.UtcNow; if ((DateTime.UtcNow - recEspera).TotalSeconds < 90 || n.MostrandoRecordatorio) return;
        }
        recEspera = DateTime.MinValue; recProximo = DateTime.UtcNow.AddSeconds(2);
        if (!ok) try { bandeja.ShowBalloonTip(15000, sub, r.Texto, ToolTipIcon.Info); } catch { }
        Recordatorios.Hecho(cfg, r); aviso = "🔔  " + r.Texto; avisoHasta = DateTime.UtcNow.AddSeconds(30);
        try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
        if (!form.Visible && !notch) Aparecer();
    }
    NotchEscritorio NotchGrab() { return NotchEn(Capturas.MonitorGrab); }
    NotchEscritorio NotchEn(Screen s) {
        if (s != null) {
            try { if (notchEsc != null && notchEsc.MonitorActual().DeviceName == s.DeviceName) return notchEsc; } catch { }
            foreach (var n in notchExtras) { try { if (n.MonitorActual().DeviceName == s.DeviceName) return n; } catch { } }
        }
        return notchEsc;
    }
    void SincronizarNotches(bool juego, bool pc) {
        if (notchEsc == null) return;
        bool todos = cfg.I("notch_monitor") == -3;
        var ps = Screen.AllScreens;
        int prim = Array.FindIndex(ps, sc => sc.Primary);
        notchEsc.MonitorFijo = todos ? prim : -9;
        var quiero = todos ? Enumerable.Range(0, ps.Length).Where(i => i != prim).ToList() : new List<int>();
        foreach (var n in notchExtras.Where(n => !quiero.Contains(n.MonitorFijo)).ToList()) { notchExtras.Remove(n); try { n.Close(); n.Dispose(); } catch { } }
        foreach (int i in quiero) if (!notchExtras.Any(n => n.MonitorFijo == i))
            notchExtras.Add(new NotchEscritorio(cfg, () => AbrirConfiguracion(), () => MenuAudio()) { MonitorFijo = i, Secundario = true });
        foreach (var n in notchExtras) { try { n.Actualizar(juego, pc); } catch (Exception ex) { Log.Error("notch extra: " + ex.Message); } }
        // Notch dedicado a la letra: solo en modo "sigue al mouse" con varios monitores, cuando la letra está activada.
        bool quiereLetra = !todos && ps.Length > 1 && cfg.B("musica_letra") && (!cfg.Has("musica_letra_notch") || cfg.B("musica_letra_notch"));
        var monLetra = quiereLetra ? Enumerable.Range(0, ps.Length).ToList() : new List<int>();
        foreach (var n in notchLetras.Where(n => !monLetra.Contains(n.MonitorFijo)).ToList()) { notchLetras.Remove(n); try { n.Close(); n.Dispose(); } catch { } }
        foreach (int i in monLetra) if (!notchLetras.Any(n => n.MonitorFijo == i))
            notchLetras.Add(new NotchEscritorio(cfg, () => AbrirConfiguracion(), () => MenuAudio()) { MonitorFijo = i, Secundario = true, SoloLetra = true });
        foreach (var n in notchLetras) { try { n.SetConfig(cfg); n.Actualizar(juego, pc); } catch (Exception ex) { Log.Error("notch letra: " + ex.Message); } }
    }
    void ActivarAtajos() {
        if (atajos != null) { atajos.Dispose(); atajos = null; }
        if (cfg.Has("atajos") && !cfg.B("atajos")) return;
        try {
            atajos = new Atajos();
            atajos.Agregar('A', () => Capturas.Area());
            atajos.Agregar('W', () => Capturas.Ventana());
            atajos.Agregar('T', () => Capturas.Texto());
            atajos.Agregar('N', () => { if (notchEsc != null) notchEsc.AbrirPorAtajo(); });
            atajos.Agregar('C', () => Capturas.Color());
            atajos.Agregar('R', () => Capturas.Grabar());
            atajos.Agregar('F', () => BuscadorArchivos.Abrir());
            atajos.AgregarAlt(' ', () => { try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.AbrirBusquedaInicio(); })); } catch { } });   // Alt+Espacio: Inicio + buscar
            if (ganchoPortapapeles != null) { ganchoPortapapeles.Dispose(); ganchoPortapapeles = null; }
            ganchoPortapapeles = new GanchoTeclado('S', () => { try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.AbrirPortapapeles(); })); } catch { } });
            if (ganchoDobleAlt != null) { ganchoDobleAlt.Dispose(); ganchoDobleAlt = null; }
            ganchoDobleAlt = new GanchoDobleAlt(() => { try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.AbrirSistemaCmd(); })); } catch { } });   // doble Alt: solapa Sistema + CMD
            if (atajos.Fallaron.Count > 0) Log.Error("atajos ocupados por otro programa: " + string.Join(", ", atajos.Fallaron));
        } catch (Exception e) { Log.Error("atajos: " + e.Message); }
    }
    void Chequear() {
        int e = Win.FullscreenState(form.Handle);
        if (e == -1) return;
        int eCrudo = e;
        // Herramientas de captura, menú Inicio, Alt+Tab, etc. ocupan toda la pantalla pero no son juegos
        if (e == 1 && NoEsJuego()) e = 0;
        // Un juego tiene que seguir en pantalla completa 2 segundos (evita parpadeos por ventanas fugaces)
        if (e == 1 && estado != 1) {
            if (juegoDesde == DateTime.MinValue) juegoDesde = DateTime.UtcNow;
            if ((DateTime.UtcNow - juegoDesde).TotalSeconds < 2) e = 0;
        } else if (e != 1) juegoDesde = DateTime.MinValue;
        estado = e;
        // Notch de escritorio: se esconde en juegos y con cualquier cosa en pantalla completa (videos, presentaciones)
        try {
            if (notchEsc == null) {
                notchEsc = new NotchEscritorio(cfg, () => AbrirConfiguracion(), () => MenuAudio());
                if (saludoPendiente) { saludoPendiente = false; var ns = notchEsc; var ts = new System.Windows.Forms.Timer { Interval = 500 }; ts.Tick += (s2, e2) => { ts.Stop(); ts.Dispose(); try { ns.MostrarSaludo(); } catch { } }; ts.Start(); }
                Capturas.UI = form; Capturas.CarpetaElegida = cfg.S("carpeta_capturas");
                BentoJuego.Datos = DatosDeBento; BentoJuego.AlCambiar = () => { try { form.BeginInvoke((Action)Chequear); } catch { } };
                minis = new MiniWidgets(cfg, () => form.Bounds, ConfigurarMini) { Terminado = RestaurarPanel };
                ActivarAtajos();
                EsquinaActiva.Iniciar(cfg, () => estado == 1);
                Sincro.Cfg = () => cfg; Sincro.Ventana = form; Sincro.Ocupado = () => (notchEsc != null && notchEsc.EscribiendoNota) || notchExtras.Any(n => n.EscribiendoNota); Sincro.Cambio = () => { if (notchEsc != null) notchEsc.Pintar(); foreach (var n in notchExtras) n.Pintar(); };
                var tSinc = new System.Windows.Forms.Timer { Interval = 2000 }; tSinc.Tick += (s9, e9) => Sincro.Tick(); tSinc.Start();
                Casa.Cfg = cfg; Casa.Cambio = () => { try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.Pintar(); foreach (var n in notchExtras) n.Pintar(); })); } catch { } };
                Portapapeles.Iniciar(cfg); Portapapeles.Cambio = () => { try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.Pintar(); })); } catch { } };
                Notificaciones.Cambio = () => { try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.Pintar(); })); } catch { } };
                Ocr.AlNotch = txt => notchEsc != null && notchEsc.MostrarOcr(txt);
                Capturas.Avisar = msg => { try { bandeja.ShowBalloonTip(5000, "Radar PC", msg, ToolTipIcon.Info); } catch { } };
                Capturas.ContadorCaptura = (mon, seg, alCero) => { try { form.BeginInvoke((Action)(() => { var n = NotchEn(mon); if (n != null) n.IniciarContadorCaptura(seg, alCero); else Capturas.Esperar(seg, alCero); })); } catch { Capturas.Esperar(seg, alCero); } };
                Capturas.ContadorGrab = alCero => { try { form.BeginInvoke((Action)(() => { var n = NotchGrab(); if (n != null) n.IniciarContadorGrab(alCero); else alCero(); })); } catch { try { alCero(); } catch { } } };
                // El aviso sale en el monitor donde se hizo la captura; si el notch está fijo en otro, se usa la ventanita flotante
                Capturas.VistaCapturaNotch = (ruta, mon) => { try { form.BeginInvoke((Action)(() => {
                    var n = NotchEn(mon);
                    if (n == null || (n.Habilitado && estado != 1 && !n.PasarA(mon))) VistaCaptura.Mostrar(ruta, mon); else n.AvisoCapturaGuardada(ruta);
                })); } catch { } };
                CapturasWin.Activo = () => cfg.B("notch_capturas");
                CapturasWin.AlNotch = (ruta, mini) => { try { form.BeginInvoke((Action)(() => {
                    var mon = Screen.FromPoint(Cursor.Position); var n = NotchEn(mon);   // Windows no dice en qué pantalla fue: vale la del mouse
                    if (n != null) n.PasarA(mon);
                    if (n != null) n.AvisoCaptura(Idioma.T("Captura de pantalla"), Path.GetFileName(ruta), mini, Idioma.T("Abrir carpeta"), () => { try { Process.Start("explorer.exe", "/select,\"" + ruta + "\""); } catch { } });
                    else mini.Dispose();
                })); } catch { } };
                CapturasWin.Iniciar();
                Capturas.AvisoNotch = (ti, tx, seg, gl, bt, ac) => {
                    try { form.BeginInvoke((Action)(() => {
                        if (notchEsc == null || !notchEsc.AvisoRadar(ti, tx, seg, gl, bt, ac)) try { bandeja.ShowBalloonTip((int)(seg * 1000), ti, tx, ToolTipIcon.Info); } catch { }
                    })); } catch { }
                };
                Grabadora.Terminado = ruta => { try { form.BeginInvoke((Action)(() => {
                    Action abrir = () => { try { Process.Start("explorer.exe", "/select,\"" + ruta + "\""); } catch { } };
                    if (cfg.B("recortar_al_grabar")) { EditorVideo.Abrir(ruta); return; }   // se abre para recortar; el video ya quedó guardado
                    var n = NotchGrab();
                    if (n == null || !n.AvisoRadar(Idioma.T("Grabación guardada"), Path.GetDirectoryName(ruta) + "\\" + Path.GetFileName(ruta), 8, "\uE714", "Abrir carpeta", abrir))
                        try { bandeja.ShowBalloonTip(8000, Idioma.T("Grabación guardada"), Path.GetFileName(ruta), ToolTipIcon.Info); } catch { }
                })); } catch { } };
                Grabadora.Error = msg => { try { form.BeginInvoke((Action)(() => {
                    var n = NotchGrab();
                    if (n == null || !n.AvisoRadar(Idioma.T("No se pudo guardar la grabación"), msg, 6, "\uE783", null, null))
                        try { bandeja.ShowBalloonTip(6000, Idioma.T("No se pudo guardar la grabación"), msg, ToolTipIcon.Warning); } catch { }
                })); } catch { } };
                Portapapeles.TextoCopiado = txt => {
                    string una = System.Text.RegularExpressions.Regex.Replace(txt.Trim(), @"\s+", " ");
                    if (una.Length > 90) una = una.Substring(0, 90) + "…";
                    try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.AvisoRadar(Idioma.T("Texto copiado"), una, 3.5, "\uE8C8", "Guardar en Notas", () => { Notas.DesdeTexto(cfg, txt); notchEsc.AvisoRadar(Idioma.T("Guardado en Notas"), una, 2, "\uE70B", null, null, Color.FromArgb(186, 146, 30), Color.FromArgb(235, 190, 70)); }); })); } catch { }
                };
                Portapapeles.ImagenCopiada = (mini, tam) => {
                    try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.AvisoImagen(Idioma.T("Imagen copiada"), tam, mini); else mini.Dispose(); })); } catch { }
                };
                Portapapeles.ArchivosCopiados = (f, cortar) => {
                    string ti = f.Length == 1 ? Idioma.T(cortar ? "Archivo cortado" : "Archivo copiado") : f.Length + " " + Idioma.T(cortar ? "archivos cortados" : "archivos copiados");
                    string tx = f.Length == 1 ? Path.GetFileName(f[0]) : string.Join(", ", f.Take(3).Select(Path.GetFileName)) + (f.Length > 3 ? "…" : "");
                    string ext = f.Length == 1 ? Path.GetExtension(f[0]).ToLowerInvariant() : "";
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif") {
                        Bitmap mini = null; try { using (var im = Image.FromFile(f[0])) mini = Portapapeles.Miniatura(im); } catch { }
                        if (mini != null) { try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.AvisoImagen(ti, tx, mini); else mini.Dispose(); })); } catch { } return; }
                    }
                    try { form.BeginInvoke((Action)(() => { if (notchEsc != null) notchEsc.AvisoRadar(ti, tx, 2, cortar ? "\uE8C6" : "\uE8C8", null, null); })); } catch { }
                };
            }
            Media.NotchActivo = notchEsc.Habilitado;
            notchEsc.Actualizar(estado == 1, eCrudo == 1);
            SincronizarNotches(estado == 1, eCrudo == 1);
        } catch (Exception ex) { Log.Error("notch escritorio: " + ex.Message); }
        // Widgets separados al jugar (si está activada la opción): al entrar en juego se separan, al cerrarlo se unen
        bool jugando = SesionJuego.Sigue(eCrudo == 1, estado == 1, FpsMon.ForegroundPid());   // sigue en Alt+Tab, hasta que el juego se cierra
        if (jugando && estado == 1) { IntPtr fj = Notch.Fg(); if (fj != IntPtr.Zero && FpsMon.ForegroundPid() == SesionJuego.Pid) monJuego = Screen.FromHandle(fj).Bounds; }
        var monBento = jugando ? BentoJuego.Monitor(cfg, monJuego) : Rectangle.Empty;   // con dos monitores, un tablero en el que no tiene el juego
        if (minis != null) { try { minis.Juego(jugando && monBento.IsEmpty); } catch (Exception exm) { Log.Error("minis: " + exm.Message); } }
        if (minis != null && minis.Activo && jugando) {
            IntPtr fg = Notch.Fg(); int pf = FpsMon.ForegroundPid();
            if (fg != IntPtr.Zero && pf > 0) {
                var mf = Screen.FromHandle(fg).Bounds; bool esJuego = pf == SesionJuego.Pid; if (esJuego && estado == 1) monJuego = mf;
                minis.Ordenar(monJuego, esJuego || mf != monJuego);   // otra ventana adelante en el mismo monitor: el juego ya no se ve
            }
        } else if (!jugando) monJuego = Rectangle.Empty;
        if (!monBento.IsEmpty) Notch.PingIniciar(cfg.S("ping_host"));
        FondoJuego.Juego(cfg, jugando, monBento);   // el fondo para jugar, en todos los monitores
        bool miniActivo = minis != null && minis.Activo || !monBento.IsEmpty;
        bool habia = conBento; conBento = !monBento.IsEmpty; if (habia && !conBento && !miniActivo) RestaurarPanel();
        bool mostrar = (cfg.B("mostrar_siempre") || estado == 1 || forzarPorAlerta) && !miniActivo;   // con minis activos, el panel unido se oculta
        if (mostrar && !form.Visible) { Aparecer(); }
        else if (!mostrar && form.Visible) form.Hide();
        if (notch && estado != 1) SalirNotch();
        if (form.Visible && !notch) {
            if (DebajoDeTodo) { if (!FondoJuego.Activo) Win.SetBottom(form.Handle); topAplicado = null; }
            else { bool top = cfg.B("siempre_encima"); if (top || topAplicado != top) { Win.SetTop(form.Handle, top); topAplicado = top; } }
        }
        // Si cambia el tema de Windows (barra de tareas clara/oscura), rehago el ícono para que se vea
        try { bool tc = TaskbarClaro(); if (tbClaroAnt == null || tbClaroAnt.Value != tc) { tbClaroAnt = tc; if (bandeja != null) { var vi = IconoBandeja(); var ant = bandeja.Icon; bandeja.Icon = vi; if (ant != null) ant.Dispose(); } } } catch { }
    }

    // ---------------------------------------------------------------- datos
    void Actualizar() {
        var d = Sensores.Ultimo;
        Alarmas(d);
        Chequear();
        if (minis != null) { try { minis.Refrescar(); } catch { } }   // actualizar valores de los widgets separados
        if (presentMon != null && cfg.B("mostrar_fps")) {
            try {
                int pidSes = SesionJuego.Pid;   // con el mouse en otro monitor el juego sigue a la vista: se sigue midiendo
                if (estado == 1 || pidSes > 0) {
                    int pid = estado == 1 ? FpsMon.ForegroundPid() : pidSes;
                    if (pid > 0 && pid != Process.GetCurrentProcess().Id) { FpsMon.Ensure(presentMon, pid, estado == 1); double f = FpsMon.Value(); if (f > 0) d["fps"] = f; }
                } else FpsMon.Stop();
            } catch { }
        }
        fpsUlt = d.ContainsKey("fps") ? d["fps"] : -1;   // para el mini-widget de FPS
        if (fpsUlt > 0) fpsMin.Add(new KeyValuePair<DateTime, double>(DateTime.UtcNow, fpsUlt));
        fpsMin.RemoveAll(z => (DateTime.UtcNow - z.Key).TotalSeconds > 60);
        foreach (var k in new[] { "cpu_uso", "cpu_temp", "gpu_uso", "gpu_temp", "ram_uso", "vram_uso", "red_bajada", "red_subida", "fps", "ram_libre", "placa_temp", "total_bajado", "total_subido" }.Concat(d.Keys.Where(z => z.StartsWith("disco_temp_")))) {
            if (!d.ContainsKey(k)) continue;
            if (!hist.ContainsKey(k)) hist[k] = new List<double>();
            hist[k].Add(d[k]); while (hist[k].Count > 40) hist[k].RemoveAt(0);
        }
        FondoJuego.Actualizar();
        NotchEscritorio.TempCpu = d.ContainsKey("cpu_temp") ? d["cpu_temp"] : -1; NotchEscritorio.TempGpu = d.ContainsKey("gpu_temp") ? d["gpu_temp"] : -1;
        NotchEscritorio.RedBajada = d.ContainsKey("red_bajada") ? d["red_bajada"] : -1; NotchEscritorio.RedSubida = d.ContainsKey("red_subida") ? d["red_subida"] : -1;
        // ¿El panel grande está tapado por una ventana? (para el notch adaptativo). No aplica jugando.
        try {
            bool jug = estado == 1;
            bool visible = form.Visible && form.WindowState != FormWindowState.Minimized && !Debajo.Hay(form.Bounds, form.Handle);
            NotchEscritorio.PanelTapado = !jug && !visible;
        } catch { NotchEscritorio.PanelTapado = false; }
        try { Historial.Agregar(d); } catch { }
        // Recordatorios que llegaron
        try {
            RevisarRecordatorios();
        } catch (Exception ex) { Log.Error("recordatorios: " + ex.Message); }
        string fin = Temporizador.Chequear();
        if (fin != null) {
            aviso = "⏱  " + fin; avisoHasta = DateTime.UtcNow.AddSeconds(20);
            try { bandeja.ShowBalloonTip(10000, "Radar PC", fin, ToolTipIcon.Info); } catch { }
            try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
            if (!form.Visible && !notch) Aparecer();
        }
        if (!form.Visible) return;
        parpadeo = !parpadeo;
        if (conBento || minis != null && minis.Activo) return;   // en modo widgets separados, no se dibuja el panel unido ni la barra de juego
        if (estado == 1 && (cfg.B("modo_notch") || AutoBarraTapado())) { DibujarNotch(d); return; }
        if (notch) SalirNotch();
        DibujarPanel(d);
        if (!notch) panelHome = form.Bounds;   // recordar dónde está el widget para el chequeo de "tapado" al jugar
    }

    string Formato(string m, Dictionary<string, double> d) {
        if (!d.ContainsKey(m)) return "N/D";
        double v = d[m];
        if (m.StartsWith("total_")) return v >= 1073741824 ? (v / 1073741824).ToString("N2") + " GB" : (v / 1048576).ToString("N0") + " MB";
        string u = Etq[m][1];
        if (m.StartsWith("red_") && cfg.S("unidad_red") == "MB/s") { v /= 8; u = " MB/s"; }
        int dec = (m == "ram_gb" || m.StartsWith("red_")) ? 1 : 0;
        return v.ToString("N" + dec) + u;
    }
    int Nv(string k) { int n; return niveles.TryGetValue(k, out n) ? n : 0; }

    void DibujarPanel(Dictionary<string, double> d) {
        if (dash.VerHoras && DateTime.UtcNow > horasHasta) dash.VerHoras = false;
        dash.Header = cfg.B("mostrar_encabezado");
        dash.Horizonte = Horizonte; dash.Tono = TonoH; dash.Vidrio = Vidrio; dash.Claro = Vidrio ? false : Horizonte ? TonoH == 0 : cfg.S("tema") == "claro" || textoOscuro;
        var mi = Media.Actual;
        // El panel respeta sus propias opciones aunque el notch esté leyendo la música
        if (mi != null && (!cfg.B("musica") || (cfg.B("musica_ignorar_navegadores") && Media.EsDeNavegador(mi)))) mi = null;
        if (mi != null) {
            dash.MShow = true; dash.MPlaying = mi.Sonando; dash.MTitle = mi.Titulo; dash.MArtist = mi.Artista; dash.MApp = mi.App;
            double pos = mi.Pos; if (pos >= 0 && mi.Sonando) pos = Math.Min(mi.Dur, pos + (DateTime.UtcNow - mi.Leido).TotalSeconds);
            dash.MPos = pos; dash.MDur = mi.Dur; dash.MShuffle = mi.Aleatorio; dash.MRepeat = mi.Repetir;
            dash.MArt = Media.Portada;
            string[] lin = cfg.B("musica_letra") ? Media.LineasLetra(pos) : null;
            if (lin != null) { dash.MLyrics = true; dash.MLine1 = lin[0]; dash.MLine2 = lin[1]; } else dash.MLyrics = false;
        } else { dash.MShow = false; dash.MArt = null; dash.MLyrics = false; }
        if ((cfg.B("acento_auto") || !cfg.Has("botones_wallpaper") || cfg.B("botones_wallpaper")) && cfg.S("tema") != "claro") { Acento.Actualizar(); }
        if (!Horizonte && cfg.B("acento_auto") && cfg.S("tema") != "claro" && PaletaActiva() == null && !Acento.C1.IsEmpty) { dash.CAccent1 = Acento.C1; dash.CAccent2 = Acento.C2; }
        else { dash.CAccent1 = C("color_acento1"); dash.CAccent2 = C("color_acento2"); }
        if (Vidrio) { dash.CAccent1 = MezclaC(dash.CAccent1, Color.White, 0.5f); dash.CAccent2 = MezclaC(dash.CAccent2, Color.White, 0.5f); dash.CTrack = Color.FromArgb(60, 255, 255, 255); }
        // Contraste automático: sobre fondo claro también se oscurecen las líneas de los gráficos (el texto lo maneja TextoSegunFondo).
        // Se aplica cada cuadro para que no se pise con el reseteo de arriba.
        if (textoOscuro) { dash.CAccent1 = MezclaC(dash.CAccent1, Color.Black, 0.5f); dash.CAccent2 = MezclaC(dash.CAccent2, Color.Black, 0.5f); }
        var ic = Clima.Actual;
        if (ic != null) { dash.SetCurrent(ic.Temp, ic.Kind, Idioma.T(ic.Desc), ic.Extra); dash.SetWeather(ic.Titulo, Idioma.Ingles ? ic.Dias.Select(Idioma.T).ToArray() : ic.Dias, ic.Tipos, ic.Max, ic.Min); dash.SetHours(ic.Horas, ic.TiposHora, ic.TempHora, ic.LluviaHora); } else dash.ClearWeather();
        // El modo "solo clima" no depende de que el clima ya haya cargado (si no, al abrir se veían todas las métricas)
        bool soloClima = cfg.B("solo_clima_fuera_de_juego") && estado != 1 && (ic != null || cfg.B("clima"));
        // Modo juego: dentro de un juego, solo lo importante (FPS, CPU, GPU, temperaturas y ping)
        bool modoJuego = estado == 1 && cfg.B("modo_juego");
        if (modoJuego) { dash.MShow = false; dash.MArt = null; dash.MLyrics = false; dash.ClearWeather(); }
        var lista = cfg.Lista("metricas");
        if (modoJuego) lista = new List<string> { "cpu_uso", "cpu_temp", "gpu_uso", "gpu_temp", "ping" };
        if (lista.Contains("ping")) Notch.PingIniciar(cfg.S("ping_host"));
        Sensores.QuiereTop = lista.Contains("procesos") && (estado == 1 || !SoloJuego("procesos"));
        dash.LluviaAnimada = !cfg.Has("clima_fondo_animado") || cfg.B("clima_fondo_animado");
        dash.Clear();
        bool bloques = cfg.S("estilo_panel") != "paneles";   // Clásico y Horizonte: datos en bloques y totales al lado de la velocidad
        dash.Bloques = bloques; dash.Bloque("fps");
        bool primero = true;
        if (d.ContainsKey("fps")) {
            double fv = d["fps"]; int nf = fv < 30 ? 2 : fv < 50 ? 1 : 0;
            dash.AddRowMax("FPS", fv.ToString("N0"), -1, nf, hist.ContainsKey("fps") ? hist["fps"].ToArray() : null, false, false, 0);
            primero = false;
        }
        dash.SepAuto = !cfg.Has("separadores_auto") || cfg.B("separadores_auto");
        if (ic == null && cfg.B("clima") && !modoJuego) { dash.AddRowMax(Idioma.T("Clima"), Idioma.T("cargando…"), -1, 0, null, true, false, 0); primero = false; }
        dash.Paneles = cfg.S("estilo_panel") == "paneles";
        foreach (var m in lista) {
            if (m.StartsWith("sep")) { var pp = m.Split(':'); dash.SepPendiente = pp.Length > 1 ? pp[1] : "linea"; continue; }
            if (!Etq.ContainsKey(m)) continue;
            dash.Bloque(m == "calendario" ? "fecha" : m.StartsWith("cpu_") || m.StartsWith("gpu_") || m.StartsWith("ram_") || m.StartsWith("vram_") ? "equipo" : m.StartsWith("red_") || m.StartsWith("total_") || m == "ping" ? "red" : m);
            // El total va al lado de la velocidad, no en un renglón aparte
            if (bloques && ((m == "total_bajado" && lista.Contains("red_bajada")) || (m == "total_subido" && lista.Contains("red_subida")))) continue;
            // Las que el usuario marcó "solo al jugar" no se muestran fuera de un juego
            if (estado != 1 && ((m == "procesos" && SoloJuego("procesos")) || (m == "volumen" && SoloJuego("volumen")))) continue;
            bool nueva = m == "ping" || m == "bateria" || m == "discos" || m == "procesos" || m == "volumen" || m.StartsWith("sep")
                         || (m == "calendario" && (!cfg.Has("solo_clima_calendario") || cfg.B("solo_clima_calendario")))
                         || ((m == "cpu_temp" || m == "gpu_temp") && (!cfg.Has("solo_clima_temps") || cfg.B("solo_clima_temps")));
            if (soloClima && !nueva && !(cfg.B("solo_clima_red") && (m.StartsWith("red_") || m.StartsWith("total_")))) continue;
            if (m == "volumen") LeerAudio();
            if (FilaEspecial(m, d, ref primero)) continue;
            bool gap = !primero && (m == "gpu_uso" || m == "ram_uso" || m == "red_bajada" || m == "total_bajado");
            primero = false;
            bool compact = m.StartsWith("total_") || m == "ram_gb";
            double[] h = null; double hmax = 0;
            if (!compact && hist.ContainsKey(m)) { h = hist[m].ToArray(); if (!m.StartsWith("red_")) hmax = 100; }
            string et = Idioma.T(Etq[m][0]);
            if (cfg.B("mostrar_modelos")) {
                if (m == "cpu_uso" && Sensores.CpuNombre != "") et += "\t" + Sensores.CpuNombre;
                if (m == "gpu_uso" && Sensores.GpuNombre != "") et += "\t" + Sensores.GpuNombre;
            }
            string tot = m == "red_bajada" ? "total_bajado" : m == "red_subida" ? "total_subido" : "";
            if (bloques && tot != "" && lista.Contains(tot) && d.ContainsKey(tot)) et += "\t" + Idioma.T("total") + " " + Formato(tot, d);
            dash.AddRowMax(et, Formato(m, d), -1, Nv(m), h, compact, gap, hmax);
            dash.Clave(m);
            if (m.StartsWith("red_") && SinTrafico(m, d)) dash.EnReposo();
            if (h != null) { if (m.EndsWith("_temp")) dash.Termica(); else if (m.EndsWith("_uso")) dash.DeUso(); }
        }
        dash.Bloque("temporizador");
        if (Temporizador.Activo) {
            string tt = Temporizador.Pomodoro ? Idioma.T("Pomodoro") + (Temporizador.Descanso ? " · " + Idioma.T("descanso") : "") : Temporizador.Texto;
            dash.AddRowMax("⏱  " + tt, Temporizador.Restante(), -1, 0, null, true, true, 0); dash.Clave("temporizador");
        }
        var todasAl = new List<string>(alertas);
        if (aviso != null && DateTime.UtcNow < avisoHasta) todasAl.Insert(0, aviso);
        dash.Alert = todasAl.Count > 0 ? "⚠  " + string.Join("\n⚠  ", todasAl) : "";
        dash.Blink = parpadeo;
        dash.Done();
        Pintar();
    }

    // Letras oscuras sobre vidrio claro: con menos opacidad no se leerían sobre un fondo negro
    int AlfaHorizonte(int alfa) { return Math.Max(TonoH == 0 ? 225 : 243, alfa); }   // los oscuros, casi opacos: si no, el color de atrás los ensucia
    // El velo ya viene en la imagen desenfocada; "Brillo del widget" lo aclara o lo oscurece
    int AlfaVidrio(bool hay) { return hay ? 1 + (int)(Math.Abs(Luz) * (Luz > 0 ? 50 : 130)) : 225; }
    float Luz { get { return cfg.Has("brillo_panel") ? (float)Math.Max(-1, Math.Min(1, cfg.D("brillo_panel"))) : 0; } }   // más oscuro (-1) o más claro (1)
    void Pintar() {
        if (notch || dash == null || !form.IsHandleCreated) return;
        int alfa = (int)(Math.Max(0.05, Math.Min(1.0, cfg.D("transparencia_vidrio"))) * 255);
        dash.Sombra = cfg.B("sombra") ? 18 : 0;
        dash.Borde = cfg.B("borde_panel");
        dash.Relieve = !Vidrio && (!cfg.Has("relieve") || cfg.B("relieve"));
        // Animación de alto: cuando cambia el contenido (abrir/cerrar un juego agrega o quita ítems),
        // el panel crece/encoge de a poco en vez de saltar. Se renderiza a una altura intermedia.
        int objetivo = dash.Size.Height;
        if (panelAlto < 0) { panelAlto = objetivo; panelAltoObj = objetivo; }
        if (objetivo != panelAltoObj) {
            bool anim = (!cfg.Has("animacion_entrada") || cfg.B("animacion_entrada")) && form.Visible && !notch;
            if (anim && Math.Abs(objetivo - panelAlto) > 14) AnimarAlto(panelAlto, objetivo);
            else { panelAlto = objetivo; panelAltoObj = objetivo; }
        }
        int realH = dash.Size.Height;
        bool usarAnim = panelAlto >= 0 && panelAlto != realH;
        if (usarAnim) dash.Size = new Size(dash.Width, Math.Max(1, panelAlto));
        var tam = TamPanel();
        if (form.Size != tam) form.Size = tam;
        if (!animandoAlto) FondoPanel();   // durante la animación de alto NO re-capturar el fondo (eso recapturaba la pantalla por cuadro y causaba los tirones): se reusa el ya capturado al alto final
        dash.Luz = Luz;
        if (Vidrio) { alfa = AlfaVidrio(dash.Backdrop != null); dash.BackColor = Luz > 0 ? Color.White : DashPanel.Hex("#141416"); dash.Luz = 0; }
        else if (Horizonte) alfa = AlfaHorizonte(alfa);
        else {
            if (dash.Backdrop != null) alfa = (int)(alfa * 0.7);   // con efecto, el tinte deja ver más el desenfoque
            alfa = DashPanel.AlfaConLuz(alfa, dash.BackColor, Luz);
        }
        dash.GlassAlpha = alfa;
        TextoSegunFondo(alfa);
        using (var bmp = dash.RenderBitmap(alfa)) Glass.Apply(form.Handle, bmp);
        if (usarAnim) dash.Size = new Size(dash.Width, realH);   // restaurar el alto real para el layout
    }
    // ---- animación de alto del panel (expandir/colapsar) ----
    System.Windows.Forms.Timer tAlto; DateTime altoDesde; int altoIni; int panelAlto = -1, panelAltoObj = -1; bool animandoAlto;
    void AnimarAlto(int desde, int hasta) {
        altoIni = desde; panelAltoObj = hasta; altoDesde = DateTime.UtcNow;
        try { FondoPanel(); } catch { }   // capturar el fondo UNA sola vez, al alto final, y reusarlo durante toda la animación
        animandoAlto = true;
        if (tAlto == null) {
            tAlto = new System.Windows.Forms.Timer { Interval = 15 };
            tAlto.Tick += (s, e) => {
                double t = Math.Min(1, (DateTime.UtcNow - altoDesde).TotalMilliseconds / 300.0);
                double k = 1 - Math.Pow(1 - t, 3);   // arranca rápido y frena suave
                panelAlto = (int)Math.Round(altoIni + (panelAltoObj - altoIni) * k);
                try { Pintar(); } catch { }
                if (t >= 1) { tAlto.Stop(); panelAlto = panelAltoObj; animandoAlto = false; try { Pintar(); } catch { } }
            };
        }
        tAlto.Stop(); tAlto.Start();
    }

    // ---------------------------------------------------------------- aparecer suave
    System.Windows.Forms.Timer tFade; DateTime fadeDesde;
    void Aparecer() {
        bool anim = !cfg.Has("animacion_entrada") || cfg.B("animacion_entrada");
        if (!anim || notch) { Glass.Alfa = 255; form.Show(); if (!notch && DebajoDeTodo) Win.SetBottom(form.Handle); Pintar(); return; }
        Glass.Alfa = 0; form.Show(); if (DebajoDeTodo) Win.SetBottom(form.Handle); Pintar();
        try { int h = dash.Size.Height; if (h > 60) AnimarAlto((int)(h * 0.82), h); } catch { }   // al abrir: además del fundido, el panel crece un poco
        fadeDesde = DateTime.UtcNow;
        if (tFade == null) {
            tFade = new System.Windows.Forms.Timer { Interval = 15 };
            tFade.Tick += (s, e) => {
                double t = Math.Min(1, (DateTime.UtcNow - fadeDesde).TotalMilliseconds / 260.0);
                double k = 1 - Math.Pow(1 - t, 3);   // arranca rápido y frena suave
                Glass.Alfa = (byte)(255 * k);
                try { Glass.Reaplicar(form.Handle); } catch { }
                if (t >= 1) { tFade.Stop(); Glass.Alfa = 255; }
            };
        }
        tFade.Start();
    }

    // ---------------------------------------------------------------- texto oscuro sobre fondos claros
    bool textoOscuro = false; double lumFondo = -1; DateTime lumLeida = DateTime.MinValue; string lumFirma = "";
    void TextoSegunFondo(int alfa) {
        bool auto = !cfg.Has("texto_auto") || cfg.B("texto_auto");
        if (!auto || Horizonte || Vidrio || cfg.S("tema") == "claro") { if (textoOscuro) { textoOscuro = false; ColoresTexto(false); } return; }
        // Brillo de lo que hay detrás: la captura del Acrílico o, si no, el fondo de pantalla
        double fondo = -1;
        if (dash.Backdrop != null && modoCaptura == "acrilico" && Glass.LastLum >= 0) fondo = Glass.LastLum;
        else {
            try {
                string ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
                string f = File.Exists(ruta) ? ruta + "|" + File.GetLastWriteTimeUtc(ruta).Ticks : "";
                if (f != "" && (f != lumFirma || (DateTime.UtcNow - lumLeida).TotalMinutes > 5)) {
                    var c = Glass.AvgFromFile(ruta);
                    lumFondo = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0; lumFirma = f; lumLeida = DateTime.UtcNow;
                }
                fondo = lumFondo;
            } catch { }
        }
        if (fondo < 0) return;
        // Lo que ve el ojo: el tinte del panel encima del fondo
        var oscuroBase = DashPanel.ConLuz(C("color_fondo"), Luz);   // siempre con el tinte oscuro de base, así la decisión no se da vuelta sola
        double a = alfa / 255.0, bgc = (0.2126 * oscuroBase.R + 0.7152 * oscuroBase.G + 0.0722 * oscuroBase.B) / 255.0;
        double visto = a * bgc + (1 - a) * fondo;
        bool oscuro = textoOscuro ? visto > 0.42 : visto > 0.52;   // con margen, para que no cambie a cada rato
        if (oscuro != textoOscuro) { textoOscuro = oscuro; ColoresTexto(oscuro); }
    }
    static Color MezclaC(Color a, Color b, float k) { return Color.FromArgb(a.A, (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k)); }
    double fpsUlt = -1;
    readonly List<KeyValuePair<DateTime, double>> fpsMin = new List<KeyValuePair<DateTime, double>>();   // FPS del último minuto (promedio y mínimo)
    // Deja un DashPanel con el MISMO estilo que el widget grande y SOLO las filas del tipo pedido (para los mini-widgets al jugar).
    bool conBento;
    DatosBento DatosDeBento() {
        var d = Sensores.Ultimo; double fv = fpsUlt > 0 ? fpsUlt : fpsMin.Count > 0 ? fpsMin[fpsMin.Count - 1].Value : -1;
        return new DatosBento { Fps = fv, FpsProm = fpsMin.Count > 0 ? fpsMin.Average(z => z.Value) : -1, FpsMin = fpsMin.Count > 0 ? fpsMin.Min(z => z.Value) : -1, Ping = Notch.PingMs, Clima = Clima.Actual, Discos = Sensores.Discos, Fuente = cfg.S("fuente_etiqueta") != "" ? cfg.S("fuente_etiqueta") : "Segoe UI",
            Texto = k => Formato(k, d), Valor = k => d.ContainsKey(k) ? d[k] : -1, Historia = Historia, Nivel = Nv };
    }
    void ConfigurarMini(DashPanel p, string tipo) {
        var d = Sensores.Ultimo;
        p.BackColor = dash.BackColor; p.Escala = dash.Escala; p.FontName = dash.FontName; p.PanelWidth = dash.PanelWidth;
        p.Sombra = dash.Sombra; p.Borde = dash.Borde; p.Relieve = dash.Relieve;
        p.Claro = dash.Claro; p.CText = dash.CText; p.CLabel = dash.CLabel; p.CAccent1 = dash.CAccent1; p.CAccent2 = dash.CAccent2;
        p.Vidrio = dash.Vidrio; p.Horizonte = dash.Horizonte; p.Tono = dash.Tono; p.CWarn = dash.CWarn; p.CCrit = dash.CCrit; p.CTrack = dash.CTrack;
        p.Paneles = dash.Paneles; p.SepAuto = dash.SepAuto; p.Header = false; p.Title = "";
        p.MShow = false; p.MArt = null; p.MLyrics = false; p.ClearWeather(); p.Clear();
        int alfa = (int)(Math.Max(0.05, Math.Min(1.0, cfg.D("transparencia_vidrio"))) * 255);
        p.Luz = Luz;
        if (Vidrio) { alfa = AlfaVidrio(p.Backdrop != null); p.Luz = 0; } else if (Horizonte) alfa = AlfaHorizonte(alfa); else alfa = DashPanel.AlfaConLuz(p.Backdrop != null ? (int)(alfa * 0.7) : alfa, p.BackColor, Luz);
        p.GlassAlpha = alfa;
        bool propio = MiniWidgets.FondoPropio(cfg);
        if (propio) {
            p.Backdrop = null; p.GlassAlpha = 255; p.Borde = true;
            if (cfg.S("tema") != "claro") {
                // Gris oscuro que se despega del negro. "Brillo del widget" también vale acá, con menos recorrido hacia lo oscuro para que no desaparezca
                p.Claro = false; p.CText = C("color_texto"); p.CLabel = C("color_etiqueta"); p.BackColor = DashPanel.Hex("#1B1D22"); p.Luz = Luz < 0 ? Luz * 0.5f : Luz;
            }
        }
        if (tipo == "clima") {
            var ic = Clima.Actual;
            if (ic != null) { p.SetCurrent(ic.Temp, ic.Kind, Idioma.T(ic.Desc), ic.Extra); p.SetWeather(ic.Titulo, Idioma.Ingles ? ic.Dias.Select(Idioma.T).ToArray() : ic.Dias, ic.Tipos, ic.Max, ic.Min); p.SetHours(ic.Horas, ic.TiposHora, ic.TempHora, ic.LluviaHora); }
            p.LluviaAnimada = !cfg.Has("clima_fondo_animado") || cfg.B("clima_fondo_animado");
            return;
        }
        Action<string, bool> fila = (m, gap) => {
            double[] h = hist.ContainsKey(m) ? hist[m].ToArray() : null; double hmax = (h != null && !m.StartsWith("red_")) ? 100 : 0;
            string et = Idioma.T(Etq[m][0]);
            if (cfg.B("mostrar_modelos")) { if (m == "cpu_uso" && Sensores.CpuNombre != "") et += "\t" + Sensores.CpuNombre; if (m == "gpu_uso" && Sensores.GpuNombre != "") et += "\t" + Sensores.GpuNombre; }
            p.AddRowMax(et, Formato(m, d), -1, Nv(m), h, false, gap, hmax); p.Clave(m);
            if (m.StartsWith("red_") && SinTrafico(m, d)) p.EnReposo();
        };
        // Uso y temperatura en un solo gráfico, cada uno con su color
        Action<string, string> combinada = (uso, temp) => {
            string et = Idioma.T(Etq[uso][0]), mod = uso == "cpu_uso" ? Sensores.CpuNombre : Sensores.GpuNombre;
            p.AddRowMax(et + (cfg.B("mostrar_modelos") && mod != "" ? "\t" + mod : ""), Formato(uso, d), -1, Nv(uso), null, false, false, 0); p.Clave(uso); p.Punto(p.ColorUso);
            p.AddRowMax(Idioma.T("Temperatura"), Formato(temp, d), -1, Nv(temp), Historia(uso), false, false, 100); p.Clave(temp);
            p.Punto(p.ColorTemp(Nv(temp))); p.SegundaTermica(Historia(temp), p.ColorTemp(Nv(temp)));
        };
        bool pan = p.Paneles;   // el estilo Paneles sigue con un recuadro por dato
        if (!pan && (tipo == "cpu" || tipo == "gpu") && Historia(tipo + "_uso").Length > 1) combinada(tipo + "_uso", tipo + "_temp");
        else if (tipo == "cpu") { fila("cpu_uso", false); fila("cpu_temp", false); }
        else if (tipo == "gpu") { fila("gpu_uso", false); fila("gpu_temp", false); }
        else if (tipo == "red") { fila("red_bajada", false); fila("red_subida", false); }
        else if (tipo == "fps") {
            double fv = fpsUlt; if (fv < 0 && hist.ContainsKey("fps") && hist["fps"].Count > 0) fv = hist["fps"][hist["fps"].Count - 1];
            int nf = fv < 30 ? 2 : fv < 50 ? 1 : 0;
            p.AddRowMax("FPS", fv >= 0 ? fv.ToString("N0") : "\u2014", -1, nf, hist.ContainsKey("fps") ? hist["fps"].ToArray() : null, false, false, propio && hist.ContainsKey("fps") && hist["fps"].Count > 0 ? Math.Max(1, hist["fps"].Max() * 1.25) : 0);   // con aire arriba: si no, unos FPS parejos llenan todo el gráfico
            if (fpsMin.Count > 1) p.Pie(fpsMin.Average(z => z.Value).ToString("N0") + "\t" + fpsMin.Min(z => z.Value).ToString("N0"));   // del último minuto
        } else if (tipo == "disco" && !pan) {
            foreach (var x in Sensores.Discos) {
                string kt = "disco_temp_" + x.Nombre; bool hayT = d.ContainsKey(kt); double t = hayT ? d[kt] : 0;
                int nv = x.Usado >= 90 || t >= 75 ? 2 : x.Usado >= 75 || t >= 65 ? 1 : 0;
                p.AddRowMax(Idioma.T("Disco") + " " + x.Nombre + "\t" + (hayT ? t.ToString("N0") + "°C  ·  " : "") + x.LibreGB.ToString("N0") + " " + Idioma.T("GB libres"), x.Usado.ToString("N0") + "%", x.Usado / 100.0, nv, null, false, false, 0);
            }
        } else if (tipo == "disco") {
            foreach (var x in Sensores.Discos) {
                int nv = x.Usado >= 90 ? 2 : x.Usado >= 75 ? 1 : 0; p.AddRowMax(Idioma.T("Disco") + " " + x.Nombre + "\t" + x.LibreGB.ToString("N0") + " " + Idioma.T("GB libres"), x.Usado.ToString("N0") + "%", x.Usado / 100.0, nv, null, false, false, 0);
                string kt = "disco_temp_" + x.Nombre; if (!d.ContainsKey(kt)) continue;   // discos sin sensor (USB, algunos RAID): solo el espacio
                double t = d[kt]; p.AddRowMax(Idioma.T("Temperatura") + " " + x.Nombre, t.ToString("N0") + "°C", -1, t >= 75 ? 2 : t >= 65 ? 1 : 0, Historia(kt), false, false, 100); p.Clave("disco_temp");
            }
        } else if (tipo == "ram") {
            if (!d.ContainsKey("ram_gb")) return;
            if (!pan) { p.AddRowMax(Idioma.T("RAM disponible"), d["ram_libre_gb"].ToString("N1") + " GB", -1, 0, null, false, false, 0); p.Clave("ram_uso"); }
            p.AddRowMax(Idioma.T("RAM usada") + "\t" + d["ram_uso"].ToString("N0") + "% " + Idioma.T("de") + " " + d["ram_total_gb"].ToString("N0") + " GB", d["ram_gb"].ToString("N1") + " GB", -1, Nv("ram_uso"), Historia("ram_uso"), false, false, 100); p.Clave("ram_uso");
            p.DeUso();
            if (pan) { p.AddRowMax(Idioma.T("RAM disponible"), d["ram_libre_gb"].ToString("N1") + " GB", -1, 0, Historia("ram_libre"), false, false, 100); p.Clave("ram_uso"); }
        } else if (tipo == "placa") {
            bool hay = d.ContainsKey("placa_temp"); double t = hay ? d["placa_temp"] : 0;
            string mod = cfg.B("mostrar_modelos") && Sensores.PlacaNombre != "" ? "\t" + Sensores.PlacaNombre : "";
            p.AddRowMax(Idioma.T("Placa madre") + mod, hay ? t.ToString("N0") + "°C" : "N/D", -1, t >= 80 ? 2 : t >= 70 ? 1 : 0, Historia("placa_temp"), false, false, 100); p.Clave("placa_temp"); if (hay) p.Termica();
        } else if (tipo == "totales") {
            foreach (var m in new[] { "total_bajado", "total_subido" }) {
                if (!pan) { p.AddRowMax(Idioma.T(Etq[m][0]), d.ContainsKey(m) ? (d[m] / 1048576).ToString("N0") + " MB" : "N/D", -1, 0, null, false, false, 0); p.Clave(m); p.NumeroGrande(); continue; }
                double[] h = Historia(m); double min = h.Length > 0 ? h.Min() : 0;   // el gráfico muestra cuánto fue sumando
                p.AddRowMax(Idioma.T(Etq[m][0]), d.ContainsKey(m) ? (d[m] / 1048576).ToString("N0") + " MB" : "N/D", -1, 0, h.Select(v => (v - min) / 1048576).ToArray(), false, false, 0); p.Clave(m);
            }
        }
    }
    static bool SinTrafico(string m, Dictionary<string, double> d) { return !d.ContainsKey(m) || d[m] < 0.1; }   // en Mbps
    double[] Historia(string k) { return hist.ContainsKey(k) ? hist[k].ToArray() : new double[0]; }
    // Al cerrar el juego: el widget grande vuelve entero, en su lugar y con su tamaño, aunque el juego haya cambiado la resolución
    void RestaurarPanel() {
        if (estado == 1 || conBento) return;
        try {
            if (tAlto != null) tAlto.Stop();
            if (tFade != null) tFade.Stop();
            Glass.Alfa = 255; animandoAlto = false; panelAlto = -1; panelAltoObj = -1; ultimaCaptura = DateTime.MinValue; topAplicado = null;
            if (notch) SalirNotch();
            Posicionar(); dash.Escala = EscalaAutoPanel((float)Math.Max(0.5, cfg.D("escala")));
            DibujarPanel(Sensores.Ultimo); Posicionar();
            if (cfg.B("mostrar_siempre") || forzarPorAlerta) { if (!form.Visible) Aparecer(); else Pintar(); }
            panelHome = form.Bounds;
        } catch (Exception e) { Log.Error("restaurar panel: " + e.Message); }
    }
    // Autoescalado del panel grande según el monitor: en pantallas chicas se achica un poco para no verse enorme.
    float EscalaAutoPanel(float escManual) {
        if (cfg.Has("panel_auto_escala") && !cfg.B("panel_auto_escala")) return escManual;   // activado por defecto
        try {
            var s = Screen.FromHandle(form.Handle).Bounds;
            float f = Math.Max(0.7f, Math.Min(1f, s.Height / 1080f));   // ref 1080 de alto; no agranda, y no baja de 70%
            return escManual * f;
        } catch { return escManual; }
    }
    void ColoresTexto(bool oscuro) {
        // Sobre fondo claro el vidrio también se aclara (como un Acrílico claro) y las letras pasan a oscuras
        if (oscuro) { dash.CText = DashPanel.Hex("#101418"); dash.CLabel = DashPanel.Hex("#2E3742"); dash.BackColor = DashPanel.Hex("#F4F6F9"); }
        else { dash.CText = C("color_texto"); dash.CLabel = C("color_etiqueta"); dash.BackColor = C("color_fondo"); }
    }

    // ---------------------------------------------------------------- efecto del panel (Acrílico / Mica)
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmFlush(); DateTime ultimaCaptura = DateTime.MinValue; Rectangle rectCaptura; string modoCaptura = "";
    Bitmap micaFull; string micaFirma = "", nivelAnt = "";
    int Nivel() { int n = cfg.Has("nivel_desenfoque") ? cfg.I("nivel_desenfoque") : 14; return Math.Max(2, Math.Min(40, n)); }
    void FondoPanel() {
        string ef = cfg.Has("efecto_panel") ? cfg.S("efecto_panel") : "acrilico";
        int s = dash.Sombra;
        // Toda la ventana (panel + margen de la sombra), así el desenfoque llega hasta los bordes
        var r = new Rectangle(form.Left, form.Top, dash.Width + 2 * s, dash.Height + 2 * s);
        if ((ef == "ninguno" && !Vidrio) || !form.Visible) { if (dash.Backdrop != null) { var b = dash.Backdrop; dash.Backdrop = null; b.Dispose(); } modoCaptura = ef; return; }
        if (Vidrio) {
            bool delante = !DebajoDeTodo; string fv = "vidrio" + delante + (delante ? "" : FondoVidrio.Version); if (dash.Backdrop != null && r == rectCaptura && fv == modoCaptura && (!delante || (DateTime.UtcNow - ultimaCaptura).TotalSeconds < 5)) return; Bitmap nv = null;
            try {
                if (!delante) nv = FondoVidrio.Recorte(r);
                else if (SetWindowDisplayAffinity(form.Handle, 0x11)) { DwmFlush(); DwmFlush(); try { nv = FondoVidrio.RecortePantalla(r); } finally { SetWindowDisplayAffinity(form.Handle, 0); } }
            } catch (Exception e) { Log.Error("fondo del widget: " + e.Message); }
            if (nv != null) { var va = dash.Backdrop; dash.Backdrop = nv; if (va != null) va.Dispose(); ultimaCaptura = DateTime.UtcNow; rectCaptura = r; modoCaptura = fv; } return;
        }
        string firmaNivel = ef + Nivel(); if (firmaNivel != nivelAnt) { nivelAnt = firmaNivel; micaFirma = ""; ultimaCaptura = DateTime.MinValue; }
        bool vencido = (DateTime.UtcNow - ultimaCaptura).TotalSeconds >= (ef == "acrilico" ? 5 : 30);
        if (!vencido && r == rectCaptura && ef == modoCaptura && dash.Backdrop != null) return;
        Bitmap nuevo = null;
        try {
            if (ef == "acrilico") {
                // Ocultar el panel solo durante el instante de la captura (así sigue saliendo en tus capturas de pantalla)
                if (SetWindowDisplayAffinity(form.Handle, 0x11)) {
                    DwmFlush(); DwmFlush();
                    try { nuevo = Glass.CaptureBlur(r, Nivel()); }
                    finally { SetWindowDisplayAffinity(form.Handle, 0); }
                }
            } else nuevo = MicaRecorte(r);
        } catch (Exception e) { Log.Error("efecto panel: " + e.Message); }
        // Si la captura del efecto falló (handle inválido u otro), NO borrar el fondo anterior: se mantiene y se reintenta en el próximo ciclo.
        if (nuevo != null) {
            var viejo = dash.Backdrop; dash.Backdrop = nuevo; if (viejo != null) viejo.Dispose();
            ultimaCaptura = DateTime.UtcNow; rectCaptura = r; modoCaptura = ef;
        } else { ultimaCaptura = DateTime.UtcNow.AddSeconds(-4); }   // reintentar pronto
    }
    // Mica: el fondo de pantalla, muy desenfocado, en la parte que queda detrás del panel
    Bitmap MicaRecorte(Rectangle r) {
        string ruta = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
        if (!File.Exists(ruta)) return null;
        var sc = Screen.FromRectangle(r).Bounds;
        int dv = Math.Max(16, Nivel() * 3);   // Mica: fondo de pantalla muy desenfocado
        string f = ruta + "|" + File.GetLastWriteTimeUtc(ruta).Ticks + "|" + sc + "|" + dv;
        if (f != micaFirma || micaFull == null) {
            if (micaFull != null) micaFull.Dispose();
            using (var ms = new MemoryStream(File.ReadAllBytes(ruta))) using (var img = Image.FromStream(ms)) {
                // "Rellenar": escalar para cubrir la pantalla y centrar; reducido 24 veces = desenfoque fuerte
                int w = Math.Max(1, sc.Width / dv), h = Math.Max(1, sc.Height / dv);
                micaFull = new Bitmap(w, h);
                double k = Math.Max((double)sc.Width / img.Width, (double)sc.Height / img.Height);
                double iw = img.Width * k / dv, ih = img.Height * k / dv;
                using (var g = Graphics.FromImage(micaFull)) {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, (float)((w - iw) / 2), (float)((h - ih) / 2), (float)iw, (float)ih);
                }
            }
            micaFirma = f;
        }
        var outp = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(outp)) {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            var src = new RectangleF((r.Left - sc.Left) / (float)dv, (r.Top - sc.Top) / (float)dv, r.Width / (float)dv, r.Height / (float)dv);
            using (var ia = new System.Drawing.Imaging.ImageAttributes()) {
                ia.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.DrawImage(micaFull, new Rectangle(0, 0, r.Width, r.Height), src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
        }
        return outp;
    }

    void DibujarNotch(Dictionary<string, double> d) {
        if (cfg.S("estilo_notch_juego") != "clasico") { DibujarTira(d); return; }
        var et = new List<string>(); var va = new List<string>(); var ni = new List<int>();
        if (d.ContainsKey("fps")) { double fv = d["fps"]; et.Add("FPS"); va.Add(fv.ToString("N0")); ni.Add(fv < 30 ? 2 : fv < 50 ? 1 : 0); }
        foreach (var p in new[] { new[] { "CPU", "cpu_uso", "cpu_temp" }, new[] { "GPU", "gpu_uso", "gpu_temp" } }) {
            var partes = new List<string>();
            if (d.ContainsKey(p[1])) partes.Add(d[p[1]].ToString("N0") + "%");
            if (d.ContainsKey(p[2])) partes.Add(d[p[2]].ToString("N0") + "°");
            if (partes.Count > 0) { et.Add(p[0]); va.Add(string.Join("  ", partes)); ni.Add(Math.Max(Nv(p[1]), Nv(p[2]))); }
        }
        if (d.ContainsKey("ram_uso")) { et.Add("RAM"); va.Add(d["ram_uso"].ToString("N0") + "%"); ni.Add(Nv("ram_uso")); }
        Notch.PingIniciar(cfg.S("ping_host"));
        int pm = Notch.PingMs;
        et.Add("PING"); va.Add(pm >= 0 ? pm + " ms" : "--"); ni.Add(pm > 150 || pm < 0 ? 2 : pm > 80 ? 1 : 0);
        if (d.ContainsKey("red_bajada")) { et.Add("↓"); va.Add(Formato("red_bajada", d)); ni.Add(0); }
        if (alertas.Count > 0) { et.Add("⚠"); va.Add(alertas[0]); ni.Add(2); }
        int alfa = (int)(Math.Max(0.2, Math.Min(1.0, cfg.D("opacidad_notch"))) * 255);
        Notch.Borde = cfg.B("borde_notch");
        Notch.Ojos = !cfg.Has("ojos_bindi") || cfg.B("ojos_bindi");
        Notch.Preocupado = alertas.Count > 0 || ni.Any(x => x >= 2);
        ultimoNotch = d; Parpadeo();
        using (var bmp = Notch.Render(et.ToArray(), va.ToArray(), ni.ToArray(), (float)Math.Max(0.5, cfg.D("escala")), cfg.S("tema") == "claro", alfa,
                                      CBarra("color_acento1"), CBarra("color_advertencia"), CBarra("color_critico"), cfg.S("fuente_etiqueta"))) {
            var sc = Screen.FromHandle(Notch.Fg()).Bounds;
            form.Size = bmp.Size;
            form.Location = new Point(sc.Left + (sc.Width - bmp.Width) / 2, sc.Top);
            Glass.Apply(form.Handle, bmp);
        }
        if (!notch) { notch = true; Notch.ClickThrough(form.Handle, true); }
        Win.SetTop(form.Handle, true);
    }

    // Barra de juego estilo "tira": FPS · CPU · GPU (uso y temperatura) · RAM · bajada · subida · hora
    static string Velocidad(double mbps) {
        double b = mbps * 125000;   // Mbps → bytes por segundo
        if (b < 1024) return b.ToString("N0") + " B/s";
        if (b < 1048576) return (b / 1024).ToString(b < 102400 ? "N1" : "N0") + " KB/s";
        return (b / 1048576).ToString("N1") + " MB/s";
    }
    void DibujarTira(Dictionary<string, double> d) {
        var it = new List<Notch.Item>();
        if (d.ContainsKey("fps")) { double fv = d["fps"]; it.Add(new Notch.Item { Etq = "FPS", Val = fv.ToString("N0"), Nivel = fv < 30 ? 2 : fv < 50 ? 1 : 0 }); }
        if (d.ContainsKey("cpu_uso")) it.Add(new Notch.Item { Etq = "CPU", Val = d["cpu_uso"].ToString("N0") + "%", Barra = d["cpu_uso"], Nivel = Math.Max(Nv("cpu_uso"), Nv("cpu_temp")), Extra = d.ContainsKey("cpu_temp") ? d["cpu_temp"].ToString("N0") + "°" : null });
        if (d.ContainsKey("gpu_uso")) it.Add(new Notch.Item { Etq = "GPU", Val = d["gpu_uso"].ToString("N0") + "%", Barra = d["gpu_uso"], Nivel = d["gpu_uso"] >= 95 ? 2 : Math.Max(Nv("gpu_uso"), Nv("gpu_temp")), Extra = d.ContainsKey("gpu_temp") ? d["gpu_temp"].ToString("N0") + "°" : null });
        if (d.ContainsKey("ram_uso")) it.Add(new Notch.Item { Etq = "RAM", Val = d["ram_uso"].ToString("N0") + "%", Barra = d["ram_uso"], Nivel = Nv("ram_uso") });
        if (d.ContainsKey("red_bajada")) it.Add(new Notch.Item { Etq = "↓", Val = Velocidad(d["red_bajada"]) });
        if (d.ContainsKey("red_subida")) it.Add(new Notch.Item { Etq = "↑", Val = Velocidad(d["red_subida"]) });
        if (alertas.Count > 0) it.Add(new Notch.Item { Etq = "⚠", Val = alertas[0], Nivel = 2 });
        int alfa = (int)(Math.Max(0.2, Math.Min(1.0, cfg.D("opacidad_notch"))) * 255);
        ultimoNotch = d; Parpadeo();
        using (var bmp = Notch.RenderTira(it, (float)Math.Max(0.5, cfg.D("escala")), alfa, CBarra("color_advertencia"), CBarra("color_critico"), DateTime.Now.ToString("t"))) {
            var sc = Screen.FromHandle(Notch.Fg()).Bounds;
            form.Size = bmp.Size;
            form.Location = new Point(sc.Left + (sc.Width - bmp.Width) / 2, sc.Top);
            Glass.Apply(form.Handle, bmp);
        }
        if (!notch) { notch = true; Notch.ClickThrough(form.Handle, true); }
        Win.SetTop(form.Handle, true);
    }

    // Los ojos de Bindi parpadean cada tanto (abierto → medio → cerrado → medio → abierto)
    Dictionary<string, double> ultimoNotch; System.Windows.Forms.Timer tOjos; int pasoOjos = -1; DateTime proximoParpadeo = DateTime.MinValue;
    static readonly Random azar = new Random();
    static readonly int[] Secuencia = { 1, 2, 2, 1, 0 };
    void Parpadeo() {
        if (!Notch.Ojos) return;
        if (tOjos == null) {
            tOjos = new System.Windows.Forms.Timer { Interval = 45 };
            tOjos.Tick += (s, e) => {
                if (!notch || ultimoNotch == null) { tOjos.Stop(); pasoOjos = -1; Notch.OjosEstado = 0; return; }
                pasoOjos++;
                if (pasoOjos >= Secuencia.Length) { tOjos.Stop(); pasoOjos = -1; Notch.OjosEstado = 0; return; }
                Notch.OjosEstado = Secuencia[pasoOjos];
                try { DibujarNotch(ultimoNotch); } catch { }
            };
        }
        if (pasoOjos < 0 && DateTime.UtcNow >= proximoParpadeo) {
            if (proximoParpadeo != DateTime.MinValue) { pasoOjos = -1; tOjos.Start(); }
            proximoParpadeo = DateTime.UtcNow.AddMilliseconds(2500 + azar.Next(4500));
        }
    }

    void SalirNotch() {
        if (!notch) return;
        notch = false;
        try { Notch.ClickThrough(form.Handle, false); Notch.PingDetener(); } catch { }
        topAplicado = null;
        Pintar(); Posicionar();
    }

    // ---------------------------------------------------------------- alarmas
    bool Condicion(string k, bool activa, double seg) {
        if (!activa) { desde.Remove(k); return false; }
        var ahora = DateTime.UtcNow;
        if (!desde.ContainsKey(k)) desde[k] = ahora;
        return (ahora - desde[k]).TotalSeconds >= seg;
    }
    void Alarmas(Dictionary<string, double> d) {
        niveles.Clear();
        var nuevas = new List<KeyValuePair<string, string>>();
        foreach (var m in new[] { "cpu_temp", "gpu_temp", "cpu_uso", "ram_uso", "vram_uso" }) {
            var lim = cfg.Par("limite_" + m);
            if (lim == null || !d.ContainsKey(m)) continue;
            double v = d[m]; int n = v >= lim[1] ? 2 : v >= lim[0] ? 1 : 0;
            niveles[m] = n;
            if (Condicion(m, n == 2, cfg.D("alarma_segundos")))
                nuevas.Add(new KeyValuePair<string, string>(m, Etq[m][0] + " en " + Math.Round(v) + Etq[m][1].Trim() + " (límite " + lim[1] + ")"));
        }
        alertas = nuevas.Select(x => x.Value).ToList();
        forzarPorAlerta = nuevas.Count > 0 && cfg.B("alarma_mostrar_panel");
        var ahora = DateTime.UtcNow; var avisar = new List<string>();
        foreach (var n in nuevas) {
            DateTime u;
            if (!ultimoAviso.TryGetValue(n.Key, out u) || (ahora - u).TotalSeconds >= cfg.D("alarma_repetir_cada_s")) { ultimoAviso[n.Key] = ahora; avisar.Add(n.Value); }
        }
        foreach (var k in ultimoAviso.Keys.ToList()) if (!nuevas.Any(x => x.Key == k)) ultimoAviso.Remove(k);
        if (avisar.Count > 0) {
            if (cfg.B("alarma_sonido")) System.Media.SystemSounds.Hand.Play();
            if (cfg.B("alarma_notificacion")) bandeja.ShowBalloonTip(8000, "Radar PC - Alerta", string.Join("\n", avisar), ToolTipIcon.Warning);
        }
    }
}
