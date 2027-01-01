// Radar PC — instalador y desinstalador (un solo archivo: RadarPCSetup.exe)
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalador de Radar PC")]
[assembly: AssemblyProduct("Radar PC")]
[assembly: AssemblyCompany("Ricardo Rueda")]
[assembly: AssemblyCopyright("© 2026 Ricardo Rueda")]
[assembly: AssemblyVersion("2.0.0.19")]
[assembly: AssemblyFileVersion("2.0.0.19")]
[assembly: AssemblyInformationalVersion("2.0.0-beta.147")]

public static class Setup {
    public const string Version = "2.0.0-beta.147";
    public const string Tarea = "RadarPC Sensores";
    public static string Destino { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RadarPC"); } }
    const string ClaveDesinstalar = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\RadarPC";

    [STAThread]
    static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool desinstalar = args.Any(a => a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase));
        Application.Run(new Ventana(desinstalar));
    }

    // ---------------------------------------------------------------- utilidades
    public static int Ejecutar(string exe, string args, int esperaMs = 60000) {
        try {
            var p = Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            p.WaitForExit(esperaMs); return p.HasExited ? p.ExitCode : -1;
        } catch { return -1; }
    }
    public static int PowerShell(string script) {
        string b64 = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes("$ErrorActionPreference='SilentlyContinue'\n" + script));
        return Ejecutar("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + b64);
    }
    public static void Cerrar(params string[] nombres) {
        foreach (var n in nombres) foreach (var p in Process.GetProcessesByName(n)) { try { p.Kill(); p.WaitForExit(5000); } catch { } }
    }
    static string MenuDesinstalar { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Desinstalar Radar PC.lnk"); } }
    static void AccesoArgs(string ruta, string destino, string args, string carpeta, string desc) {
        try {
            var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
            object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { ruta });
            var lt = lnk.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { destino });
            lt.InvokeMember("Arguments", BindingFlags.SetProperty, null, lnk, new object[] { args });
            lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { carpeta });
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { desc });
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        } catch { }
    }
    static void Acceso(string ruta, string destino, string carpeta, string desc) {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta));
            var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
            object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { ruta });
            var lt = lnk.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { destino });
            lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { carpeta });
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { desc });
            lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { destino + ",0" });
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        } catch { }
    }
    static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Radar PC.lnk"); } }
    static string Escritorio { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Radar PC.lnk"); } }

    // ---------------------------------------------------------------- instalar
    public static void Instalar(bool escritorio, bool inicio, bool reemplazarViejo, Action<int, string> paso) {
        string usuario = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
        paso(5, "Cerrando Radar PC y los sensores…");
        Cerrar("RadarPC", "LibreHardwareMonitor", "PresentMon-2.6.1-x64");
        Ejecutar("schtasks.exe", "/End /TN \"" + Tarea + "\"");
        if (reemplazarViejo) {
            paso(10, "Apagando Monitor Overlay…");
            Ejecutar("schtasks.exe", "/End /TN \"MonitorOverlay Sensores\"");
            Ejecutar("schtasks.exe", "/Change /TN \"MonitorOverlay Sensores\" /DISABLE");
            foreach (var p in Process.GetProcessesByName("powershell")) { try { if (p.MainWindowTitle == "" && ProcesoUsa(p, "overlay.ps1")) p.Kill(); } catch { } }
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) if (k != null && k.GetValue("MonitorOverlay") != null) k.DeleteValue("MonitorOverlay"); } catch { }
        }

        paso(20, "Copiando archivos…");
        Directory.CreateDirectory(Destino);
        using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        using (var zip = new ZipArchive(st, ZipArchiveMode.Read)) {
            int i = 0, n = zip.Entries.Count;
            foreach (var e in zip.Entries) {
                string ruta = Path.GetFullPath(Path.Combine(Destino, e.FullName));
                if (!ruta.StartsWith(Destino + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;   // nada fuera de la carpeta
                if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(ruta); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(ruta));
                for (int intento = 0; ; intento++) {
                    try { e.ExtractToFile(ruta, true); break; }
                    catch (IOException) { if (intento >= 5) throw; Thread.Sleep(600); }
                }
                paso(20 + 50 * ++i / Math.Max(1, n), "Copiando " + e.Name + "…");
            }
        }
        // El propio instalador queda como desinstalador
        try { File.Copy(Application.ExecutablePath, Path.Combine(Destino, "Desinstalar.exe"), true); } catch { }

        paso(75, "Preparando los sensores de temperatura…");
        string lhm = Path.Combine(Destino, @"lhm\LibreHardwareMonitor.exe");
        PowerShell(
            "$a = New-ScheduledTaskAction -Execute '" + lhm.Replace("'", "''") + "' -WorkingDirectory '" + Path.GetDirectoryName(lhm).Replace("'", "''") + "'\n" +
            "$p = New-ScheduledTaskPrincipal -UserId '" + usuario.Replace("'", "''") + "' -LogonType Interactive -RunLevel Highest\n" +
            "$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew\n" +
            "Register-ScheduledTask -TaskName '" + Tarea + "' -Action $a -Principal $p -Settings $s -Force | Out-Null");

        paso(82, "Dando permiso para medir los FPS…");
        PowerShell("Add-LocalGroupMember -SID 'S-1-5-32-559' -Member '" + usuario.Replace("'", "''") + "'");

        paso(88, "Creando accesos directos…");
        string exe = Path.Combine(Destino, "RadarPC.exe");
        // "Enviar al celular": deja que los equipos de la misma red local (y solo esos) se conecten con Radar PC, sin que Windows pregunte
        Ejecutar("netsh.exe", "advfirewall firewall delete rule name=all program=\"" + exe + "\"");
        Ejecutar("netsh.exe", "advfirewall firewall add rule name=\"Radar PC\" dir=in action=allow protocol=TCP remoteip=localsubnet profile=any program=\"" + exe + "\"");
        Acceso(Menu, exe, Destino, "Monitor de rendimiento");
        if (escritorio) Acceso(Escritorio, exe, Destino, "Monitor de rendimiento"); else try { File.Delete(Escritorio); } catch { }
        try {
            using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {
                if (inicio) k.SetValue("RadarPC", "\"" + exe + "\""); else if (k.GetValue("RadarPC") != null) k.DeleteValue("RadarPC");
            }
            // Que Radar PC recuerde la opción
            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RadarPC");
            string cfg = Path.Combine(cfgDir, "config.json");
            if (File.Exists(cfg)) {
                string j = File.ReadAllText(cfg);
                j = System.Text.RegularExpressions.Regex.Replace(j, "\"iniciar_con_windows\"\\s*:\\s*(true|false)", "\"iniciar_con_windows\":" + (inicio ? "true" : "false"));
                File.WriteAllText(cfg, j);
            } else { Directory.CreateDirectory(cfgDir); File.WriteAllText(cfg, "{\"iniciar_con_windows\":" + (inicio ? "true" : "false") + "}"); }
        } catch { }

        paso(94, "Registrando en Agregar o quitar programas…");
        string des = Path.Combine(Destino, "Desinstalar.exe");
        if (!File.Exists(des)) try { File.Copy(Application.ExecutablePath, des, true); } catch { }
        AccesoArgs(MenuDesinstalar, des, "/uninstall", Destino, "Desinstalar Radar PC");
        foreach (var raiz in new[] { Registry.LocalMachine, Registry.CurrentUser }) try {
        using (var k = raiz.CreateSubKey(ClaveDesinstalar)) {
            k.SetValue("DisplayName", "Radar PC");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", "Ricardo Rueda");
            k.SetValue("DisplayIcon", exe);
            k.SetValue("InstallLocation", Destino);
            k.SetValue("UninstallString", "\"" + Path.Combine(Destino, "Desinstalar.exe") + "\" /uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("URLInfoAbout", "mailto:ricardorp2019@gmail.com");
            long kb = 0; try { kb = new DirectoryInfo(Destino).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024; } catch { }
            k.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
        }
        break; } catch { }   // si la máquina no deja escribir en HKLM (PC de trabajo), queda registrado para el usuario
        paso(100, "¡Listo!");
    }

    static bool ProcesoUsa(Process p, string texto) {
        try {
            using (var s = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + p.Id))
                foreach (var o in s.Get()) { var c = o["CommandLine"] as string; if (c != null && c.IndexOf(texto, StringComparison.OrdinalIgnoreCase) >= 0) return true; }
        } catch { }
        return false;
    }

    // Abrir Radar PC sin permisos de administrador (como lo abriría el usuario)
    public static void AbrirApp() {
        try { Process.Start("explorer.exe", "\"" + Path.Combine(Destino, "RadarPC.exe") + "\""); } catch { }
    }

    // ---------------------------------------------------------------- desinstalar
    public static void Desinstalar(bool borrarConfig, Action<int, string> paso) {
        paso(10, "Cerrando Radar PC…");
        Cerrar("RadarPC", "LibreHardwareMonitor", "PresentMon-2.6.1-x64");
        paso(30, "Quitando la tarea de sensores y el inicio automático…");
        Ejecutar("schtasks.exe", "/Delete /TN \"" + Tarea + "\" /F");
        Ejecutar("netsh.exe", "advfirewall firewall delete rule name=all program=\"" + Path.Combine(Destino, "RadarPC.exe") + "\"");
        try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) if (k != null && k.GetValue("RadarPC") != null) k.DeleteValue("RadarPC"); } catch { }
        paso(50, "Borrando accesos directos…");
        try { File.Delete(Menu); } catch { } try { File.Delete(Escritorio); } catch { } try { File.Delete(MenuDesinstalar); } catch { }
        try { Registry.LocalMachine.DeleteSubKeyTree(ClaveDesinstalar, false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(ClaveDesinstalar, false); } catch { }
        if (borrarConfig) try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RadarPC"), true); } catch { }
        paso(70, "Borrando archivos…");
        foreach (var f in Directory.Exists(Destino) ? Directory.GetFileSystemEntries(Destino) : new string[0]) {
            if (string.Equals(f, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
            try { if (Directory.Exists(f)) Directory.Delete(f, true); else File.Delete(f); } catch { }
        }
        // El desinstalador no puede borrarse a sí mismo mientras corre: lo borra cmd unos segundos después
        try {
            Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 3 /nobreak >nul & rmdir /s /q \"" + Destino + "\"")
                { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Path.GetTempPath() });
        } catch { }
        paso(100, "Radar PC se desinstaló.");
    }

    public static bool HayMonitorOverlay() {
        try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) if (k != null && k.GetValue("MonitorOverlay") != null) return true; } catch { }
        return Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorOverlay"));
    }
}

// ---------------------------------------------------------------- ventana
public class Ventana : Form {
    bool desinstalar;
    Color fondo = ColorTranslator.FromHtml("#1C1D21"), panel = ColorTranslator.FromHtml("#25262B"), gris = ColorTranslator.FromHtml("#A3AEBB"), acento = ColorTranslator.FromHtml("#4FC3F7");
    CheckBox chEsc, chInicio, chViejo, chConfig, chAbrir;
    Boton bPrincipal, bCancelar; Label lEstado; Barra barra;
    bool terminado = false;

    public Ventana(bool desinstalar) {
        this.desinstalar = desinstalar;
        Text = desinstalar ? "Desinstalar Radar PC" : "Instalar Radar PC";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(520, 400); BackColor = fondo; ForeColor = Color.White; Font = new Font("Segoe UI", 10f);
        HandleCreated += (s, e) => { int v = 1; try { DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { } int r = 2; try { DwmSetWindowAttribute(Handle, 33, ref r, 4); } catch { } };

        var logo = new PictureBox { Size = new Size(64, 64), Location = new Point(28, 26), SizeMode = PictureBoxSizeMode.Zoom };
        try { logo.Image = Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap(); var st = typeof(Ventana).Assembly.GetManifestResourceStream("logo.png"); if (st != null) logo.Image = Image.FromStream(st); } catch { }
        Controls.Add(logo);
        Controls.Add(new Label { Text = "Radar PC", Font = new Font("Segoe UI Semibold", 22f), AutoSize = true, Location = new Point(104, 22) });
        Controls.Add(new Label { Text = (desinstalar ? "Desinstalador" : "Instalador") + " · versión " + Setup.Version, ForeColor = gris, AutoSize = true, Location = new Point(108, 64) });

        int y = 118;
        if (!desinstalar) {
            Controls.Add(new Label { Text = "Se va a instalar en:  " + Setup.Destino, ForeColor = gris, AutoSize = true, MaximumSize = new Size(470, 0), Location = new Point(30, y) }); y += 34;
            chEsc = Check("Crear acceso directo en el escritorio", true, ref y);
            chInicio = Check("Iniciar Radar PC con Windows", true, ref y);
            if (Setup.HayMonitorOverlay()) chViejo = Check("Reemplazar Monitor Overlay (lo quita del inicio)", true, ref y);
            chAbrir = Check("Abrir Radar PC al terminar", true, ref y);
        } else {
            Controls.Add(new Label { Text = "Se va a quitar Radar PC de esta computadora, junto con sus accesos directos, la tarea de sensores y el inicio automático.", ForeColor = gris, AutoSize = true, MaximumSize = new Size(460, 0), Location = new Point(30, y) }); y += 60;
            chConfig = Check("Borrar también mi configuración", false, ref y);
        }
        lEstado = new Label { Text = "", ForeColor = gris, AutoSize = false, Size = new Size(460, 22), Location = new Point(30, 290) };
        barra = new Barra { Location = new Point(30, 316), Size = new Size(460, 8), Visible = false, Acento = acento, Pista = panel };
        Controls.Add(lEstado); Controls.Add(barra);

        bPrincipal = new Boton { Text = desinstalar ? "Desinstalar" : "Instalar", Size = new Size(150, 42), Location = new Point(340, 340), Color1 = desinstalar ? ColorTranslator.FromHtml("#FF4F6B") : ColorTranslator.FromHtml("#2FA8E8"), Color2 = desinstalar ? ColorTranslator.FromHtml("#FF8A4C") : ColorTranslator.FromHtml("#7C6CFF") };
        bCancelar = new Boton { Text = "Cancelar", Size = new Size(120, 42), Location = new Point(210, 340), Color1 = panel, Color2 = panel, Contorno = ColorTranslator.FromHtml("#3A3C44") };
        bPrincipal.Click += (s, e) => Empezar();
        bCancelar.Click += (s, e) => Close();
        Controls.Add(bPrincipal); Controls.Add(bCancelar);
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

    CheckBox Check(string t, bool v, ref int y) {
        var c = new CheckBox { Text = t, Checked = v, AutoSize = true, Location = new Point(30, y), ForeColor = Color.White, Cursor = Cursors.Hand };
        Controls.Add(c); y += 32; return c;
    }

    void Empezar() {
        if (terminado) { if (chAbrir != null && chAbrir.Checked) Setup.AbrirApp(); Close(); return; }
        bPrincipal.Enabled = bCancelar.Enabled = false;
        foreach (Control c in Controls) if (c is CheckBox) c.Enabled = false;
        barra.Visible = true;
        Action<int, string> paso = (p, t) => BeginInvoke((Action)(() => { barra.Valor = p; barra.Invalidate(); lEstado.Text = t; }));
        bool esc = chEsc != null && chEsc.Checked, ini = chInicio != null && chInicio.Checked, viejo = chViejo != null && chViejo.Checked, conf = chConfig != null && chConfig.Checked;
        new Thread(() => {
            string error = null;
            try { if (desinstalar) Setup.Desinstalar(conf, paso); else Setup.Instalar(esc, ini, viejo, paso); }
            catch (Exception ex) { error = ex.Message; }
            BeginInvoke((Action)(() => {
                terminado = true;
                if (error != null) { lEstado.ForeColor = ColorTranslator.FromHtml("#FF6B6B"); lEstado.Text = "Error: " + error; bPrincipal.Text = "Cerrar"; }
                else bPrincipal.Text = desinstalar ? "Cerrar" : "Terminar";
                bPrincipal.Enabled = true; bPrincipal.Invalidate();
            }));
        }) { IsBackground = true }.Start();
    }
}

public class Barra : Control {
    public int Valor; public Color Acento, Pista;
    public Barra() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent.BackColor);
        using (var b = new SolidBrush(Pista)) Redondo(g, b, new RectangleF(0, 0, Width - 1, Height - 1));
        float w = (Width - 1) * Math.Max(0, Math.Min(100, Valor)) / 100f;
        if (w > Height) using (var b = new SolidBrush(Acento)) Redondo(g, b, new RectangleF(0, 0, w, Height - 1));
    }
    static void Redondo(Graphics g, Brush b, RectangleF r) {
        using (var gp = new GraphicsPath()) { float d = r.Height; gp.AddArc(r.X, r.Y, d, d, 90, 180); gp.AddArc(r.Right - d, r.Y, d, d, 270, 180); gp.CloseFigure(); g.FillPath(b, gp); }
    }
}

public class Boton : Control {
    public Color Color1, Color2, Contorno = Color.Empty; bool encima;
    public Boton() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Cursor = Cursors.Hand; Font = new Font("Segoe UI Semibold", 10.5f); ForeColor = Color.White; }
    protected override void OnMouseEnter(EventArgs e) { encima = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { encima = false; Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent.BackColor);
        var r = new RectangleF(1, 1, Width - 3, Height - 3); float d = r.Height;
        using (var gp = new GraphicsPath()) {
            gp.AddArc(r.X, r.Y, d, d, 90, 180); gp.AddArc(r.Right - d, r.Y, d, d, 270, 180); gp.CloseFigure();
            Color a = encima && Enabled ? ControlPaint.Light(Color1, 0.2f) : Color1, b = encima && Enabled ? ControlPaint.Light(Color2, 0.2f) : Color2;
            if (!Enabled) { a = Color.FromArgb(110, a); b = Color.FromArgb(110, b); }
            using (var lg = new LinearGradientBrush(r, a, b, 0f)) g.FillPath(lg, gp);
            if (!Contorno.IsEmpty) using (var p = new Pen(Contorno)) g.DrawPath(p, gp);
        }
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), Enabled ? ForeColor : Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
