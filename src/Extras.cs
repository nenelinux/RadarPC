// Radar PC — extras: historial, temporizador, feriados, audio, asistente de inicio e idioma
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// ============================================================ Historial (últimas 24 h, un punto cada 10 s)
public static class Historial {
    public static readonly string[] Claves = { "cpu_uso", "cpu_temp", "gpu_uso", "gpu_temp", "ram_uso", "vram_uso", "red_bajada", "red_subida", "fps", "ping" };
    public static readonly Dictionary<string, string> Nombres = new Dictionary<string, string> {
        { "cpu_uso", "Uso de CPU (%)" }, { "cpu_temp", "Temperatura de CPU (°C)" }, { "gpu_uso", "Uso de GPU (%)" }, { "gpu_temp", "Temperatura de GPU (°C)" },
        { "ram_uso", "Uso de RAM (%)" }, { "vram_uso", "Uso de VRAM (%)" }, { "red_bajada", "Velocidad de bajada (Mbps)" }, { "red_subida", "Velocidad de subida (Mbps)" },
        { "fps", "FPS" }, { "ping", "Ping (ms)" } };
    const int Max = 8640;
    static readonly Dictionary<string, List<KeyValuePair<DateTime, double>>> datos = new Dictionary<string, List<KeyValuePair<DateTime, double>>>();
    static DateTime proximo = DateTime.MinValue;
    public static void Agregar(Dictionary<string, double> d) {
        var ahora = DateTime.Now;
        if (ahora < proximo) return;
        proximo = ahora.AddSeconds(10);
        foreach (var k in Claves) {
            double v;
            if (k == "ping") { if (Notch.PingMs < 0) continue; v = Notch.PingMs; }
            else if (!d.TryGetValue(k, out v)) continue;
            List<KeyValuePair<DateTime, double>> l;
            if (!datos.TryGetValue(k, out l)) { l = new List<KeyValuePair<DateTime, double>>(); datos[k] = l; }
            l.Add(new KeyValuePair<DateTime, double>(ahora, v));
            if (l.Count > Max) l.RemoveRange(0, l.Count - Max);
        }
    }
    public static List<KeyValuePair<DateTime, double>> Desde(string k, DateTime desde) {
        List<KeyValuePair<DateTime, double>> l;
        if (!datos.TryGetValue(k, out l)) return new List<KeyValuePair<DateTime, double>>();
        return l.Where(x => x.Key >= desde).ToList();
    }
    public static bool Tiene(string k) { return datos.ContainsKey(k) && datos[k].Count > 0; }
}

public class HistorialVentana : Form {
    static HistorialVentana abierta;
    public static void Abrir(string clave) {
        if (abierta != null && !abierta.IsDisposed) { if (clave != null) abierta.Elegir(clave); abierta.Activate(); return; }
        abierta = new HistorialVentana(clave); abierta.Show();
    }
    ComboBonito cb; BotonBonito b1, b24; Panel graf; bool dia = false; Timer t;
    Color cF = Color.FromArgb(28, 29, 33), cP = Color.FromArgb(37, 38, 43), cAc = Color.FromArgb(79, 195, 247), cG = Color.FromArgb(163, 174, 187);
    List<string> claves = new List<string>();
    HistorialVentana(string clave) {
        Text = Idioma.T("Radar PC — Historial"); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(720, 420); MinimumSize = new Size(520, 320);
        BackColor = cF; ForeColor = Color.White; Font = new Font("Segoe UI", 10f); AutoScaleMode = AutoScaleMode.Dpi;
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        cb = new ComboBonito { Fondo = Color.FromArgb(44, 46, 52), Borde = Color.FromArgb(70, 73, 82), Texto = Color.White, BackColor = cP, ForeColor = Color.White, Location = new Point(16, 16), Width = 280 };
        foreach (var k in Historial.Claves) { claves.Add(k); cb.Items.Add(Idioma.T(Historial.Nombres[k])); }
        cb.SelectedIndex = 0;
        b1 = new BotonBonito { Text = Idioma.T("Última hora"), Size = new Size(130, 34), Location = new Point(312, 12) };
        b24 = new BotonBonito { Text = Idioma.T("Últimas 24 h"), Size = new Size(130, 34), Location = new Point(450, 12) };
        b1.Click += (s, e) => { dia = false; Estilo(); graf.Invalidate(); };
        b24.Click += (s, e) => { dia = true; Estilo(); graf.Invalidate(); };
        graf = new DoblePanel { Location = new Point(16, 60), BackColor = cF, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        graf.Size = new Size(ClientSize.Width - 32, ClientSize.Height - 76);
        graf.Paint += Dibujar;
        cb.SelectedIndexChanged += (s, e) => graf.Invalidate();
        Controls.Add(cb); Controls.Add(b1); Controls.Add(b24); Controls.Add(graf);
        Estilo();
        if (clave != null) Elegir(clave);
        t = new Timer { Interval = 10000 }; t.Tick += (s, e) => graf.Invalidate(); t.Start();
        FormClosed += (s, e) => { t.Stop(); abierta = null; };
    }
    public void Elegir(string clave) { int i = claves.IndexOf(clave); if (i >= 0) cb.SelectedIndex = i; }
    void Estilo() {
        foreach (var b in new[] { b1, b24 }) {
            bool on = (b == b24) == dia;
            if (on) { b.Color1 = ColorTranslator.FromHtml("#2FA8E8"); b.Color2 = ColorTranslator.FromHtml("#7C6CFF"); b.SinBrillo = false; b.Contorno = Color.Empty; b.ForeColor = Color.White; }
            else { b.Color1 = b.Color2 = cP; b.Contorno = Color.FromArgb(52, 54, 61); b.SinBrillo = true; b.ForeColor = Color.White; }
            b.Invalidate();
        }
    }
    void Dibujar(object s, PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        string k = claves[Math.Max(0, cb.SelectedIndex)];
        var hasta = DateTime.Now; var desde = hasta.AddHours(dia ? -24 : -1);
        var pts = Historial.Desde(k, desde);
        var r = new RectangleF(44, 10, graf.Width - 56, graf.Height - 64);
        using (var bg = new SolidBrush(cP)) using (var gp = Redondo(new RectangleF(0, 0, graf.Width - 1, graf.Height - 1), 12)) g.FillPath(bg, gp);
        using (var fs = new Font("Segoe UI", 8.5f)) using (var bl = new SolidBrush(cG)) {
            if (pts.Count < 2) {
                using (var f = new Font("Segoe UI", 11f))
                    g.DrawString(Idioma.T("Todavía no hay datos. Radar PC guarda un punto cada 10 segundos mientras está abierto."), f, bl, new RectangleF(30, graf.Height / 2 - 30, graf.Width - 60, 60),
                                 new StringFormat { Alignment = StringAlignment.Center });
                return;
            }
            bool pct = k.EndsWith("_uso");
            double max = pct ? 100 : Math.Max(1, pts.Max(x => x.Value) * 1.15), min = 0;
            using (var pl = new Pen(Color.FromArgb(40, 255, 255, 255))) {
                for (int i = 0; i <= 4; i++) {
                    float yy = r.Bottom - r.Height * i / 4f;
                    g.DrawLine(pl, r.Left, yy, r.Right, yy);
                    g.DrawString((min + (max - min) * i / 4).ToString("N0"), fs, bl, 4, yy - 8);
                }
                int marcas = dia ? 6 : 6;
                for (int i = 0; i <= marcas; i++) {
                    var tt = desde.AddMinutes((hasta - desde).TotalMinutes * i / marcas);
                    float xx = r.Left + r.Width * i / marcas;
                    g.DrawString(tt.ToString("HH:mm"), fs, bl, xx - 16, r.Bottom + 6);
                }
            }
            double span = (hasta - desde).TotalSeconds;
            var p = new List<PointF>();
            foreach (var x in pts) p.Add(new PointF(r.Left + (float)((x.Key - desde).TotalSeconds / span) * r.Width, r.Bottom - (float)((x.Value - min) / (max - min)) * r.Height));
            using (var area = new GraphicsPath()) {
                area.AddLine(p[0].X, r.Bottom, p[0].X, p[0].Y); area.AddLines(p.ToArray()); area.AddLine(p[p.Count - 1].X, p[p.Count - 1].Y, p[p.Count - 1].X, r.Bottom); area.CloseFigure();
                using (var lg = new LinearGradientBrush(new PointF(0, r.Top), new PointF(0, r.Bottom + 1), Color.FromArgb(110, cAc), Color.FromArgb(0, cAc))) g.FillPath(lg, area);
            }
            using (var pn = new Pen(cAc, 2f)) { pn.LineJoin = LineJoin.Round; g.DrawLines(pn, p.ToArray()); }
            double prom = pts.Average(x => x.Value), mx = pts.Max(x => x.Value), mn = pts.Min(x => x.Value);
            using (var f = new Font("Segoe UI Semibold", 9.5f)) using (var bw = new SolidBrush(Color.White))
                g.DrawString(Idioma.T("Mínimo") + " " + mn.ToString("N0") + "   ·   " + Idioma.T("Promedio") + " " + prom.ToString("N0") + "   ·   " + Idioma.T("Máximo") + " " + mx.ToString("N0"),
                             f, bw, r.Left, r.Bottom + 26);
        }
    }
    static GraphicsPath Redondo(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }
}
public class DoblePanel : Panel { public DoblePanel() { DoubleBuffered = true; ResizeRedraw = true; } }

// ============================================================ Temporizador / recordatorio / pomodoro
public static class Temporizador {
    public static DateTime? Fin, Inicio; public static string Texto = ""; public static bool Pomodoro, Descanso;
    public static double FraccionRestante { get { if (!Fin.HasValue || !Inicio.HasValue) return 0; double tot = (Fin.Value - Inicio.Value).TotalSeconds; if (tot <= 0) return 0; double rem = (Fin.Value - DateTime.Now).TotalSeconds; return Math.Max(0, Math.Min(1, rem / tot)); } }
    public static bool Activo { get { return Fin.HasValue; } }
    public static void Iniciar(int minutos, string texto, bool pomodoro) {
        Inicio = DateTime.Now; Fin = DateTime.Now.AddMinutes(minutos); Texto = string.IsNullOrEmpty(texto) ? Idioma.T("Temporizador") : texto; Pomodoro = pomodoro; Descanso = false;
    }
    public static void Cancelar() { Fin = null; Inicio = null; Pomodoro = false; Descanso = false; }
    public static string Restante() {
        if (!Fin.HasValue) return "";
        var t = Fin.Value - DateTime.Now; if (t.TotalSeconds < 0) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00") : t.Minutes + ":" + t.Seconds.ToString("00");
    }
    // Devuelve el aviso si terminó (y si es pomodoro, encadena el siguiente tramo)
    public static string Chequear() {
        if (!Fin.HasValue || DateTime.Now < Fin.Value) return null;
        if (Pomodoro) {
            if (!Descanso) { Descanso = true; Inicio = DateTime.Now; Fin = DateTime.Now.AddMinutes(5); return Idioma.T("¡Pomodoro terminado! Tomate 5 minutos de descanso."); }
            Descanso = false; Inicio = DateTime.Now; Fin = DateTime.Now.AddMinutes(25); return Idioma.T("Terminó el descanso. ¡A seguir! (25 minutos)");
        }
        string t = Texto; Fin = null; Inicio = null; return t;
    }
}

public class TemporizadorVentana : Form {
    public TemporizadorVentana() {
        Color cF = Color.FromArgb(28, 29, 33), cP = Color.FromArgb(37, 38, 43), cG = Color.FromArgb(163, 174, 187);
        Text = Idioma.T("Radar PC — Temporizador"); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        ClientSize = new Size(440, 330); BackColor = cF; ForeColor = Color.White; Font = new Font("Segoe UI", 10f); AutoScaleMode = AutoScaleMode.Dpi;
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        Controls.Add(new Label { Text = Idioma.T("Temporizador y recordatorios"), Font = new Font("Segoe UI Semibold", 15f), AutoSize = true, Location = new Point(20, 14) });
        Controls.Add(new Label { Text = Idioma.T("¿De qué te aviso?"), ForeColor = cG, AutoSize = true, Location = new Point(22, 58) });
        var tb = new TextBox { Location = new Point(22, 80), Width = 396, BackColor = cP, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Text = Idioma.T("Sacar la comida del horno") };
        Controls.Add(tb);
        Controls.Add(new Label { Text = Idioma.T("Minutos"), ForeColor = cG, AutoSize = true, Location = new Point(22, 118) });
        var nm = new NumericUpDown { Location = new Point(22, 140), Width = 90, Minimum = 1, Maximum = 600, Value = 10, BackColor = cP, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(nm);
        int x = 126;
        foreach (int m in new[] { 5, 10, 15, 30, 60 }) {
            int mm = m;
            var b = new BotonBonito { Text = m + "", Size = new Size(54, 30), Location = new Point(x, 138), Color1 = cP, Color2 = cP, Contorno = Color.FromArgb(52, 54, 61), SinBrillo = true, ForeColor = Color.White };
            b.Click += (s, e) => nm.Value = mm; Controls.Add(b); x += 59;
        }
        var ir = new BotonBonito { Text = Idioma.T("Iniciar"), Size = new Size(130, 40), Location = new Point(288, 192), Color1 = ColorTranslator.FromHtml("#2FA8E8"), Color2 = ColorTranslator.FromHtml("#7C6CFF") };
        ir.Click += (s, e) => { Temporizador.Iniciar((int)nm.Value, tb.Text.Trim(), false); Close(); };
        var pomo = new BotonBonito { Text = Idioma.T("Pomodoro 25/5"), Size = new Size(150, 40), Location = new Point(130, 192), Color1 = cP, Color2 = cP, Contorno = Color.FromArgb(52, 54, 61), SinBrillo = true, ForeColor = Color.White };
        pomo.Click += (s, e) => { Temporizador.Iniciar(25, Idioma.T("Pomodoro"), true); Close(); };
        Controls.Add(ir); Controls.Add(pomo);
        Controls.Add(new Label { Text = Idioma.T("Pomodoro: 25 minutos de trabajo y 5 de descanso, una y otra vez hasta que lo canceles."), ForeColor = cG, AutoSize = true, MaximumSize = new Size(400, 0), Location = new Point(22, 244) });
        if (Temporizador.Activo) {
            var cancel = new LinkLabel { Text = Idioma.T("Cancelar el temporizador actual") + " (" + Temporizador.Texto + " · " + Temporizador.Restante() + ")", AutoSize = true, LinkColor = Color.FromArgb(255, 120, 120), Location = new Point(22, 290) };
            cancel.LinkClicked += (s, e) => { Temporizador.Cancelar(); Close(); };
            Controls.Add(cancel);
        }
    }
}

// ============================================================ Tema automático
public static class TemaAuto {
    static string archivoAnt = ""; static DateTime fechaAnt; static bool fondoClaro;
    public static string Resolver(string modo) {
        try {
            if (modo == "auto_windows") {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 1 ? "claro" : "oscuro";
                }
            }
            return FondoClaro() ? "claro" : "oscuro";
        } catch { return "oscuro"; }
    }
    // ¿El fondo de pantalla es claro? (se calcula de nuevo solo cuando cambia el archivo)
    static bool FondoClaro() {
        string f = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
        if (!System.IO.File.Exists(f)) return false;
        var t = System.IO.File.GetLastWriteTimeUtc(f);
        if (f == archivoAnt && t == fechaAnt) return fondoClaro;
        archivoAnt = f; fechaAnt = t;
        using (var img = Image.FromFile(f)) using (var chico = new Bitmap(24, 24)) {
            using (var g = Graphics.FromImage(chico)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(img, 0, 0, 24, 24); }
            double suma = 0;
            for (int y = 0; y < 24; y++) for (int x = 0; x < 24; x++) { var c = chico.GetPixel(x, y); suma += (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0; }
            fondoClaro = suma / 576 > 0.58;
        }
        return fondoClaro;
    }
}

// ============================================================ Feriados de Argentina
public static class Feriados {
    static DateTime Pascua(int y) {
        int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
        int mes = (h + l - 7 * m + 114) / 31, dia = ((h + l - 7 * m + 114) % 31) + 1;
        return new DateTime(y, mes, dia);
    }
    public static List<KeyValuePair<DateTime, string>> DelAnioPublico(int y) { return DelAnio(y); }
    static List<KeyValuePair<DateTime, string>> DelAnio(int y) {
        var p = Pascua(y);
        var l = new List<KeyValuePair<DateTime, string>> {
            F(y, 1, 1, "Año Nuevo"), new KeyValuePair<DateTime, string>(p.AddDays(-48), "Carnaval"), new KeyValuePair<DateTime, string>(p.AddDays(-47), "Carnaval"),
            F(y, 3, 24, "Día de la Memoria"), F(y, 4, 2, "Día de Malvinas"), new KeyValuePair<DateTime, string>(p.AddDays(-2), "Viernes Santo"),
            F(y, 5, 1, "Día del Trabajador"), F(y, 5, 25, "Revolución de Mayo"), F(y, 6, 17, "Paso a la Inmortalidad de Güemes"), F(y, 6, 20, "Día de la Bandera"),
            F(y, 7, 9, "Día de la Independencia"), F(y, 8, 17, "Paso a la Inmortalidad de San Martín"), F(y, 10, 12, "Día de la Diversidad Cultural"),
            F(y, 11, 20, "Día de la Soberanía Nacional"), F(y, 12, 8, "Inmaculada Concepción"), F(y, 12, 25, "Navidad") };
        return l.OrderBy(x => x.Key).ToList();
    }
    static KeyValuePair<DateTime, string> F(int y, int m, int d, string n) { return new KeyValuePair<DateTime, string>(new DateTime(y, m, d), n); }
    public static KeyValuePair<DateTime, string> Proximo() {
        var hoy = DateTime.Today;
        foreach (var x in DelAnio(hoy.Year).Concat(DelAnio(hoy.Year + 1))) if (x.Key >= hoy) return x;
        return new KeyValuePair<DateTime, string>(hoy, "");
    }
}

// ============================================================ Audio: volumen y salida (Core Audio de Windows)
public static class Audio {
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devs);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore ps);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public int pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public short vt; short r1, r2, r3; public IntPtr p; public IntPtr p2; }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetAt(int i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
        [PreserveSig] int GetChannelCount(out int c);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        [PreserveSig] int SetChannelVolumeLevel(int ch, float db, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(int ch, float v, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(int ch, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(int ch, out float v);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }
    // Interfaz de Windows (sin documentar, la usan todos los cambiadores de audio) para elegir la salida predeterminada
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigCom { }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig {
        [PreserveSig] int GetMixFormat(); [PreserveSig] int GetDeviceFormat(); [PreserveSig] int ResetDeviceFormat(); [PreserveSig] int SetDeviceFormat();
        [PreserveSig] int GetProcessingPeriod(); [PreserveSig] int SetProcessingPeriod(); [PreserveSig] int GetShareMode(); [PreserveSig] int SetShareMode();
        [PreserveSig] int GetPropertyValue(); [PreserveSig] int SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT p);
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float peak); }
    // Nivel de sonido que está saliendo ahora (0 a 1), para las barritas del notch
    public static float Nivel() {
        try {
            IMMDevice d; if (En().GetDefaultAudioEndpoint(0, 1, out d) != 0 || d == null) return 0;
            Guid iid = typeof(IAudioMeterInformation).GUID; object o;
            if (d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return 0;
            float p; ((IAudioMeterInformation)o).GetPeakValue(out p); return p;
        } catch { return 0; }
    }
    public static void Fijar(int pct) {
        try { var v = Vol(); if (v == null) return; Guid g = Guid.Empty; v.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, pct)) / 100f, ref g); if (pct > 0) v.SetMute(false, ref g); } catch { }
    }

    static IMMDeviceEnumerator en;
    static IMMDeviceEnumerator En() { if (en == null) en = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); return en; }
    static IAudioEndpointVolume Vol() {
        IMMDevice d; if (En().GetDefaultAudioEndpoint(0, 1, out d) != 0 || d == null) return null;
        Guid iid = typeof(IAudioEndpointVolume).GUID; object o;
        return d.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 ? (IAudioEndpointVolume)o : null;
    }
    // -1 si no hay salida de audio
    public static int Volumen() {
        try { var v = Vol(); if (v == null) return -1; float f; v.GetMasterVolumeLevelScalar(out f); bool m; v.GetMute(out m); return m ? 0 : (int)Math.Round(f * 100); } catch { return -1; }
    }
    public static bool Silenciado() { try { var v = Vol(); bool m = false; if (v != null) v.GetMute(out m); return m; } catch { return false; } }
    public static void Cambiar(int delta) {
        try {
            var v = Vol(); if (v == null) return; float f; v.GetMasterVolumeLevelScalar(out f);
            Guid g = Guid.Empty; v.SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, f + delta / 100f)), ref g);
            if (delta > 0) v.SetMute(false, ref g);
        } catch { }
    }
    public static void AlternarSilencio() { try { var v = Vol(); if (v == null) return; bool m; v.GetMute(out m); Guid g = Guid.Empty; v.SetMute(!m, ref g); } catch { } }
    static string Nombre(IMMDevice d) {
        IPropertyStore ps; if (d.OpenPropertyStore(0, out ps) != 0) return "";
        var k = new PROPERTYKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
        PROPVARIANT v; if (ps.GetValue(ref k, out v) != 0) return "";
        string s = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : ""; PropVariantClear(ref v); return s ?? "";
    }
    public static string Actual() {
        try { IMMDevice d; if (En().GetDefaultAudioEndpoint(0, 1, out d) != 0 || d == null) return ""; return Nombre(d); } catch { return ""; }
    }
    // Salidas activas: id y nombre
    public static List<KeyValuePair<string, string>> Salidas() {
        var r = new List<KeyValuePair<string, string>>();
        try {
            IMMDeviceCollection c; if (En().EnumAudioEndpoints(0, 1, out c) != 0) return r;
            int n; c.GetCount(out n);
            for (int i = 0; i < n; i++) { IMMDevice d; if (c.Item(i, out d) != 0) continue; string id; d.GetId(out id); r.Add(new KeyValuePair<string, string>(id, Nombre(d))); }
        } catch { }
        return r;
    }
    public static string IdActual() { try { IMMDevice d; if (En().GetDefaultAudioEndpoint(0, 1, out d) != 0) return ""; string id; d.GetId(out id); return id; } catch { return ""; } }
    public static void Elegir(string id) {
        try { var pc = (IPolicyConfig)new PolicyConfigCom(); for (int role = 0; role < 3; role++) pc.SetDefaultEndpoint(id, role); }
        catch (Exception e) { Log.Error("audio: " + e.Message); }
    }
}

// ============================================================ Cerrar un programa desde el panel
public static class Programas {
    static readonly string[] Protegidos = { "system", "idle", "csrss", "wininit", "winlogon", "services", "lsass", "smss", "svchost", "dwm", "explorer", "fontdrvhost",
                                            "registry", "memory compression", "sihost", "ctfmon", "audiodg", "spoolsv", "searchhost", "startmenuexperiencehost", "radarpc" };
    public static void Cerrar(IWin32Window duenio, string nombre) {
        if (Protegidos.Contains(nombre.ToLowerInvariant())) {
            MessageBox.Show(duenio, string.Format(Idioma.T("{0} es parte de Windows y no conviene cerrarlo."), nombre), "Radar PC", MessageBoxButtons.OK, MessageBoxIcon.Information); return;
        }
        if (MessageBox.Show(duenio, string.Format(Idioma.T("¿Cerrar {0}?\n\nSi tiene algo sin guardar, se va a perder."), nombre), "Radar PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        foreach (var p in Process.GetProcessesByName(nombre)) {
            try { if (!p.CloseMainWindow() || !p.WaitForExit(2500)) p.Kill(); } catch { } finally { p.Dispose(); }
        }
    }
}

// ============================================================ Asistente de primer uso
public class Bienvenida : Form {
    Config cfg; int paso = 0; Panel cont; BotonBonito sig, atras; Label titulo, sub;
    BindiCaricatura bindi; Burbuja burbuja;
    string preset = "completo", paleta = "bindi"; bool notchOn = true, esquinaOn = false; Dictionary<string, object> ciudad;
    Color cF = Color.FromArgb(28, 29, 33), cP = Color.FromArgb(37, 38, 43), cG = Color.FromArgb(163, 174, 187), cAc = Color.FromArgb(79, 195, 247);
    public Bienvenida(Config c) {
        cfg = c;
        Text = Idioma.T("Bienvenido a Radar PC"); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        ClientSize = new Size(560, 440); BackColor = cF; ForeColor = Color.White; Font = new Font("Segoe UI", 10f); AutoScaleMode = AutoScaleMode.Dpi;
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        titulo = new Label { Font = new Font("Segoe UI Semibold", 17f), AutoSize = true, Location = new Point(26, 20) };
        sub = new Label { ForeColor = cG, AutoSize = false, Size = new Size(506, 40), Location = new Point(28, 60) };
        cont = new Panel { Location = new Point(26, 104), Size = new Size(508, 260) };
        sig = new BotonBonito { Size = new Size(140, 40), Location = new Point(394, 380), Color1 = ColorTranslator.FromHtml("#2FA8E8"), Color2 = ColorTranslator.FromHtml("#7C6CFF") };
        atras = new BotonBonito { Text = Idioma.T("Atrás"), Size = new Size(110, 40), Location = new Point(276, 380), Color1 = cP, Color2 = cP, Contorno = Color.FromArgb(52, 54, 61), SinBrillo = true, ForeColor = Color.White };
        sig.Click += (s, e) => { if (paso == 3) { Terminar(); return; } paso++; Mostrar(); };
        atras.Click += (s, e) => { if (paso > 0) { paso--; Mostrar(); } };
        Controls.Add(titulo); Controls.Add(sub); Controls.Add(cont); Controls.Add(sig); Controls.Add(atras);
        // Bindi en caricatura saludando en el primer paso
        bindi = new BindiCaricatura { BackColor = cF, Size = new Size(112, 112), Location = new Point(30, 314) };
        Controls.Add(bindi); bindi.BringToFront();
        burbuja = new Burbuja { BackColor = cF, Text = Idioma.T("¡Hola! Soy Bindi y desde ahora voy a cuidar tu PC."), Size = new Size(232, 66), Location = new Point(146, 326) };
        Controls.Add(burbuja); burbuja.BringToFront();
        Mostrar();
    }
    RadioButton Opcion(string t, string det, int y, bool on, Action al) {
        var rb = new RadioButton { Text = t, Font = new Font("Segoe UI Semibold", 10.5f), AutoSize = true, Location = new Point(4, y), Checked = on, ForeColor = Color.White };
        rb.CheckedChanged += (s, e) => { if (rb.Checked) al(); };
        cont.Controls.Add(rb);
        if (det != null) cont.Controls.Add(new Label { Text = det, ForeColor = cG, AutoSize = false, Size = new Size(478, 38), Location = new Point(24, y + 24) });
        return rb;
    }
    void Mostrar() {
        cont.Controls.Clear(); atras.Visible = paso > 0; if (bindi != null) bindi.Visible = paso == 0; if (burbuja != null) burbuja.Visible = paso == 0; sig.Text = paso == 3 ? Idioma.T("¡Listo!") : Idioma.T("Siguiente"); sig.Invalidate(); atras.Invalidate();
        if (paso == 0) {
            titulo.Text = Idioma.T("¡Hola! Soy Radar PC"); sub.Text = Idioma.T("Te muestro cómo está tu PC en un panel chiquito. Primero, ¿qué querés ver?");
            Opcion(Idioma.T("Básico"), Idioma.T("CPU, RAM y velocidad de internet. Simple y liviano."), 0, preset == "basico", () => preset = "basico");
            Opcion(Idioma.T("Para jugar"), Idioma.T("CPU, GPU, temperaturas, FPS y ping. Ideal si jugás."), 66, preset == "gamer", () => preset = "gamer");
            Opcion(Idioma.T("Completo"), Idioma.T("Todo lo anterior más discos, batería, procesos y calendario."), 132, preset == "completo", () => preset = "completo");
        } else if (paso == 1) {
            titulo.Text = Idioma.T("Elegí tus colores"); sub.Text = Idioma.T("Después los podés cambiar cuando quieras en Configuración → Apariencia.");
            var ops = new[] { new[] { "bindi", "Bindi", "#E8B23A", "#8BC34A" }, new[] { "personal", "Celeste (clásico)", "#4FC3F7", "#7C6CFF" }, new[] { "neon", "Neón", "#FF3EA5", "#00E5FF" },
                              new[] { "oceano", "Océano", "#2EC4B6", "#3A86FF" }, new[] { "atardecer", "Atardecer", "#FF7A59", "#FFC15E" }, new[] { "minimal", "Minimal", "#EDEDED", "#8A8A8A" } };
            int y = 0;
            foreach (var o in ops) {
                var oo = o;
                Opcion(Idioma.T(o[1]), null, y, paleta == o[0], () => paleta = oo[0]);
                var sw = new Panel { Location = new Point(260, y + 2), Size = new Size(120, 22) };
                sw.Paint += (s, e) => {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var lg = new LinearGradientBrush(new Rectangle(0, 0, 120, 22), ColorTranslator.FromHtml(oo[2]), ColorTranslator.FromHtml(oo[3]), 0f)) e.Graphics.FillRectangle(lg, 0, 6, 120, 10);
                };
                cont.Controls.Add(sw); y += 40;
            }
        } else if (paso == 2) {
            titulo.Text = Idioma.T("¿Querés ver el clima?"); sub.Text = Idioma.T("Elegí tu ciudad y Radar PC te muestra el clima de hoy y de la semana.");
            var b = new BotonBonito { Text = ciudad == null ? Idioma.T("Elegir mi ciudad") : Idioma.T("Cambiar ciudad"), Size = new Size(200, 40), Location = new Point(4, 8), Color1 = cP, Color2 = cP, Contorno = cAc, SinBrillo = true, ForeColor = Color.White };
            var l = new Label { Text = ciudad == null ? Idioma.T("Sin clima por ahora (lo podés activar después).") : "✓ " + ciudad["name"], ForeColor = ciudad == null ? cG : Color.FromArgb(120, 220, 140), AutoSize = true, Location = new Point(4, 62) };
            b.Click += (s, e) => { var r = Configuracion.PedirCiudad(this, false, cF, cP, Color.White, cG, cAc); if (r != null) { ciudad = r; Mostrar(); } };
            cont.Controls.Add(b); cont.Controls.Add(l);
        } else {
            titulo.Text = Idioma.T("Tu notch"); sub.Text = Idioma.T("Una barrita negra arriba de la pantalla con el clima y las temperaturas. Pasá el mouse y se despliega con música, capturas, calendario, notas y más.");
            var cn = new CheckBox { Text = Idioma.T("Activar el notch de escritorio"), Checked = notchOn, AutoSize = true, Location = new Point(4, 4), ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10.5f) };
            cn.CheckedChanged += (s, e) => notchOn = cn.Checked;
            var ce = new CheckBox { Text = Idioma.T("Esquina activa: mouse abajo a la derecha = ver todas las ventanas"), Checked = esquinaOn, AutoSize = true, Location = new Point(4, 44), ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10.5f) };
            ce.CheckedChanged += (s, e) => esquinaOn = ce.Checked;
            var tip = new Label { Text = Idioma.T("Atajos: Ctrl+Alt+A captura un área · Ctrl+Alt+T copia texto de la pantalla · Ctrl+Alt+N abre el notch. Todo se puede cambiar en Configuración."), ForeColor = cG, AutoSize = false, Size = new Size(490, 60), Location = new Point(4, 92) };
            cont.Controls.Add(cn); cont.Controls.Add(ce); cont.Controls.Add(tip);
        }
    }
    void Terminar() {
        var c = new Dictionary<string, object>();
        if (preset == "basico") c["metricas"] = new object[] { "cpu_uso", "ram_uso", "ram_gb", "red_bajada", "red_subida" };
        else if (preset == "gamer") { c["metricas"] = new object[] { "cpu_uso", "cpu_temp", "gpu_uso", "gpu_temp", "ram_uso", "vram_uso", "ping", "red_bajada" }; c["mostrar_fps"] = true; }
        else c["metricas"] = new object[] { "cpu_uso", "cpu_temp", "gpu_uso", "gpu_temp", "ram_uso", "ram_gb", "vram_uso", "red_bajada", "red_subida", "discos", "bateria", "procesos", "calendario" };
        c["paleta"] = paleta;
        if (ciudad != null) { c["clima"] = true; c["ciudad"] = ciudad["name"].ToString(); c["clima_lat"] = ciudad["latitude"]; c["clima_lon"] = ciudad["longitude"]; }
        c["notch_escritorio"] = notchOn; c["esquina_activa"] = esquinaOn ? "abajo_der" : "ninguna";
        c["asistente_hecho"] = true;
        cfg.SetVarios(c);
        DialogResult = DialogResult.OK; Close();
    }
}

// ============================================================ Idioma (español / inglés)
public static class Idioma {
    public static bool Ingles = false;
    public static string T(string s) {
        if (!Ingles || string.IsNullOrEmpty(s)) return s;
        string r; if (En.TryGetValue(s, out r)) return r;
        string t = s.TrimEnd(' ', ':', '…');
        if (t != s && En.TryGetValue(t, out r)) return r + s.Substring(t.Length);
        return s;
    }
    // Traducir una ventana entera (etiquetas, botones, listas)
    public static void Traducir(Control c) {
        if (!Ingles) return;
        foreach (Control h in c.Controls) {
            if (!(h is TextBox) && !(h is NumericUpDown)) h.Text = T(h.Text);
            var cb = h as ComboBox;
            if (cb != null) { int sel = cb.SelectedIndex; for (int i = 0; i < cb.Items.Count; i++) if (cb.Items[i] is string) cb.Items[i] = T((string)cb.Items[i]); if (sel >= 0 && sel < cb.Items.Count) cb.SelectedIndex = sel; }
            Traducir(h);
        }
    }
    public static void Traducir(ToolStripItemCollection items) {
        if (!Ingles) return;
        foreach (ToolStripItem i in items) i.Text = T(i.Text);
    }
    // Diccionario que ignora claves repetidas (si alguien agrega una clave dos veces, no crashea: se queda con la última)
    class DicTrad : Dictionary<string, string> { public new void Add(string k, string v) { this[k] = v; } }
    static readonly DicTrad En = new DicTrad {
        { "Editar texto", "Edit text" },

        { "Editar texto copiado", "Edit copied text" },
        { "Guardar y copiar", "Save and copy" },

        { "Notificaciones", "Notifications" },
        { "Acá se guardan los avisos de música, capturas, grabaciones y alertas.", "Music, capture, recording and alert notifications are kept here." },

        { "Horas", "Hours" },
        { "Semana", "Week" },
        { "Punto de rocío", "Dew point" },
        { "alta", "high" },
        { "baja", "low" },
        { "Sol", "Sun" },
        { "Precipitación", "Precipitation" },

        { "Programas", "Programs" },
        { "Elegí un programa o acceso directo", "Choose a program or shortcut" },
        { "Agregá tus apps", "Add your apps" },

        { "¿Borrar los copiados no anclados? Los anclados se mantienen.", "Delete unpinned clipboard items? Pinned ones are kept." },

        { "15 min", "15 min" },

        { "Por hora", "By hour" },
        { "Por día", "By day" },

        { "Buscar archivos en tu PC…", "Search files on your PC…" }, { "Escribí el nombre de un archivo para buscarlo en tu PC.", "Type a file name to search your PC." }, { "Buscando…", "Searching…" }, { "No se encontraron archivos", "No files found" },
        { "Imagen", "Image" }, { "Bandeja vacía", "Empty tray" }, { "Arrastrá un archivo o una foto al notch y elegí Bandeja.", "Drag a file or photo to the notch and choose Tray." }, { "Agregar…", "Add…" }, { "Guardado en la Bandeja", "Saved to the Tray" }, { "En el estante", "On the shelf" }, { "Estante", "Shelf" }, { "Elegí archivos para la bandeja", "Pick files for the tray" }, { "Agregado", "Added" }, { "archivo", "file" },
        { "Creá la Caja fuerte primero", "Create the Vault first" }, { "Entrá a la solapa y poné un PIN", "Open the tab and set a PIN" }, { "Abrí la Caja fuerte una vez", "Open the Vault once" }, { "Después vas a poder guardar sin abrirla", "Then you'll be able to save without opening it" },
        { "En la bandeja", "In the tray" }, { "No se pudo compartir", "Couldn't share" }, { "Eso no es una imagen", "That's not an image" }, { "Abrí la Caja fuerte primero", "Open the Vault first" }, { "Entrá con tu PIN y volvé a soltar", "Enter your PIN and drop it again" }, { "Guardado en la Caja fuerte", "Saved to the Vault" }, { "Arrastrar todo", "Drag all" }, { "Vaciar", "Empty" }, { "Arrastrá archivos acá para juntarlos.", "Drag files here to collect them." }, { "Abrí este link en otro dispositivo conectado a tu misma red Wi-Fi:", "Open this link on another device connected to the same Wi-Fi:" }, { "Copiar link", "Copy link" }, { "¡Copiado!", "Copied!" }, { "Abrir en este equipo", "Open on this computer" }, { "se comparte mientras Radar PC esté abierto", "shared while Radar PC is open" }, { "Dejar de compartir", "Stop sharing" },
        { "Claves", "Passwords" }, { "Archivos", "Files" }, { "Ver", "View" }, { "Abrir", "Open" }, { "Guardar…", "Save…" }, { "Nota", "Note" }, { "+ Clave", "+ Password" }, { "+ Nota", "+ Note" }, { "+ Archivo", "+ File" }, { "Importar del navegador", "Import from browser" }, { "Todo se guarda cifrado en tu PC.", "Everything is stored encrypted on your PC." }, { "Todavía no guardaste nada.", "You haven't saved anything yet." }, { "Elegí el archivo a guardar", "Pick the file to store" }, { "Todos los archivos", "All files" }, { "No se pudo guardar", "Couldn't save" }, { "No se pudo abrir", "Couldn't open" }, { "¿Borrar esto?", "Delete this?" }, { "Nota segura", "Secure note" }, { "Abriendo…", "Opening…" }, { "Guardado", "Saved" }, { "Tocá Administrar para agregar una nota segura.", "Tap Manage to add a secure note." }, { "Tocá Administrar para guardar una foto, un documento o cualquier archivo.", "Tap Manage to store a photo, a document or any file." },
        { "Caja fuerte", "Vault" }, { "Ingresá tu PIN", "Enter your PIN" }, { "Creá un PIN de 4 dígitos", "Create a 4-digit PIN" }, { "Repetí el PIN", "Repeat the PIN" }, { "PIN incorrecto", "Wrong PIN" }, { "Los PIN no coinciden, probá de nuevo", "PINs don't match, try again" }, { "Si lo olvidás, no se pueden recuperar las contraseñas", "If you forget it, passwords can't be recovered" }, { "Caja fuerte creada", "Vault created" }, { "Caja abierta", "Vault opened" }, { "Tu caja fuerte está vacía", "Your vault is empty" }, { "contraseñas guardadas", "saved passwords" }, { "Administrar", "Manage" }, { "Bloquear", "Lock" }, { "Tocá Administrar para agregar una contraseña o importar desde tu navegador.", "Tap Manage to add a password or import from your browser." }, { "Usuario copiado", "Username copied" }, { "Contraseña copiada", "Password copied" }, { "Buscar…", "Search…" }, { "+ Agregar", "+ Add" }, { "Importar", "Import" }, { "Cambiar PIN", "Change PIN" }, { "Las contraseñas se guardan cifradas en tu PC.", "Passwords are stored encrypted on your PC." }, { "No hay resultados", "No results" }, { "Todavía no guardaste ninguna contraseña.", "You haven't saved any passwords yet." }, { "¿Borrar esta contraseña?", "Delete this password?" }, { "Nueva contraseña", "New password" }, { "Editar contraseña", "Edit password" }, { "Sitio o app", "Site or app" }, { "Usuario o correo", "Username or email" }, { "Contraseña", "Password" }, { "Mostrar", "Show" }, { "Nota (opcional)", "Note (optional)" }, { "En tu navegador abrí Configuración → Contraseñas y elegí \"Exportar contraseñas\". Guardá el archivo CSV y después elegilo acá.\n\nCuando termines, borrá ese CSV: queda sin cifrar.", "In your browser open Settings → Passwords and choose \"Export passwords\". Save the CSV file and then pick it here.\n\nWhen you're done, delete that CSV: it's unencrypted." }, { "Importar contraseñas", "Import passwords" }, { "Elegí el CSV exportado del navegador", "Pick the CSV exported from your browser" }, { "agregadas", "added" }, { "actualizadas", "updated" }, { "No se pudo leer el CSV", "Couldn't read the CSV" }, { "PIN actual", "Current PIN" }, { "PIN nuevo (4 dígitos)", "New PIN (4 digits)" }, { "El PIN nuevo tiene que ser de 4 dígitos.", "The new PIN must be 4 digits." }, { "El PIN actual no es correcto.", "The current PIN is wrong." }, { "PIN cambiado.", "PIN changed." }, { "Tocá Administrar para agregar o importar.", "Tap Manage to add or import." },
        { "Imagen copiada", "Image copied" },
        { "Seleccionar y mover", "Select and move" }, { "Elipse", "Ellipse" }, { "Texto (doble clic para editarlo)", "Text (double-click to edit)" }, { "Texto con fondo", "Text with background" }, { "Paso numerado (1, 2, 3…)", "Numbered step (1, 2, 3…)" }, { "Borrar lo seleccionado (Supr)", "Delete selection (Del)" }, { "Relleno", "Fill" }, { "Grosor", "Thickness" }, { "Letra", "Font size" }, { "Negrita", "Bold" }, { "Próximo número", "Next number" }, { "Sin relleno", "No fill" }, { "Más colores…", "More colors…" }, { "Doble clic en un texto para editarlo · Supr borra · flechas mueven", "Double-click a text to edit it · Del deletes · arrows move" }, { "Soltá el archivo sobre una opción", "Drop the file on an option" }, { "muy pronto", "coming soon" }, { "archivos", "files" }, { "Soltá sobre una opción", "Drop on an option" }, { "Bandeja", "Tray" }, { "Compartir por Wi-Fi", "Share over Wi-Fi" }, { "Herramientas de imagen", "Image tools" }, { "No se pudo empezar a grabar", "Could not start recording" }, { "Grabando la pantalla. Volvé a tocar Grabar (o Ctrl+Alt+R) para terminar.", "Recording the screen. Tap Record again (or Ctrl+Alt+R) to finish." }, { "Grabando", "Recording" }, { "Terminar", "Finish" }, { "Esc para cancelar", "Esc to cancel" }, { "Toda la pantalla", "Whole screen" }, { "Grabación guardada", "Recording saved" }, { "Abrir carpeta", "Open folder" }, { "Abrir archivo", "Open file" }, { "No se pudo guardar la grabación", "Could not save the recording" }, { "Archivo copiado", "File copied" }, { "Archivo cortado", "File cut" }, { "archivos copiados", "files copied" }, { "archivos cortados", "files cut" },
        // Páginas y secciones
        { "General", "General" }, { "Widget de escritorio", "Desktop widget" }, { "Apariencia", "Appearance" }, { "Métricas", "Metrics" }, { "Música", "Music" }, { "Clima", "Weather" }, { "Alarmas", "Alarms" },
        { "Acerca de", "About" }, { "Información", "Information" }, { "Posición", "Position" }, { "Tamaño", "Size" }, { "Ubicación", "Location" }, { "Ciudad", "City" },
        { "Reproductor", "Player" }, { "Letras", "Lyrics" }, { "Juegos", "Games" }, { "Detalles", "Details" }, { "Colores", "Colors" }, { "Barra notch", "Notch bar" },
        { "Qué mostrar en el panel", "What to show on the panel" }, { "Modo notch (un solo monitor)", "Notch mode (single monitor)" }, { "Apoyar el proyecto", "Support the project" },
        { "Límites (advertencia / crítico)", "Limits (warning / critical)" }, { "Idioma", "Language" },
        // Botones y menú
        { "Aceptar", "OK" }, { "Aplicar", "Apply" }, { "Cancelar", "Cancel" }, { "Configuración…", "Settings…" }, { "Mostrar / ocultar", "Show / hide" },
        { "Mostrar siempre (no solo en juegos)", "Always show (not only in games)" }, { "Modo notch al jugar", "Notch mode while gaming" }, { "Siempre encima", "Always on top" },
        { "Anclar widget (evitar moverlo)", "Pin widget (prevent moving)" }, { "Restablecer posición", "Reset position" }, { "Abrir carpeta de configuración", "Open settings folder" }, { "Recargar configuración", "Reload settings" }, { "Salir", "Exit" },
        { "Historial…", "History…" }, { "Temporizador…", "Timer…" }, { "Asistente de inicio…", "Setup assistant…" },
        { "Restablecer valores de fábrica", "Restore factory settings" }, { "Usar esta ciudad", "Use this city" }, { "Ahora no", "Not now" }, { "Buscar ciudad", "Search city" },
        { "♥   Hacer una donación", "♥   Make a donation" }, { "✉   Enviar una sugerencia", "✉   Send a suggestion" }, { "Invitame un Cafecito  ↗", "Buy me a coffee  ↗" },
        { "Donar a Radar PC", "Donate to Radar PC" }, { "Alias de Mercado Pago", "Mercado Pago alias" }, { "Creador de Radar PC", "Creator of Radar PC" },
        // Opciones
        { "Iniciar con Windows", "Start with Windows" }, { "Mostrar siempre", "Always show" }, { "Siempre encima de otras ventanas", "Always on top of other windows" },
        { "Fuera de juegos mostrar solo el clima", "Outside games show only the weather" }, { "…y también la red", "…and the network too" },
        { "Barra arriba mientras juego", "Bar at the top while gaming" }, { "Mostrar el panel al alertar", "Show the panel on alerts" },
        { "Barra de juego solo si tapan el widget en otro monitor", "Game bar only if the widget is covered on another monitor" },
        { "Si estás jugando y una ventana tapa el widget de escritorio en el otro monitor (el que no tiene el juego), aparece sola la barra fina arriba del juego para no perder de vista las métricas. Al destaparse el widget, vuelve a la normalidad. Independiente de la opción de arriba.", "While gaming, if a window covers the desktop widget on the other monitor (the one without the game), the thin bar shows up on its own at the top of the game so you don't lose sight of the metrics. When the widget is uncovered, it goes back to normal. Independent from the option above." },
        { "Segundos en crítico antes de avisar", "Seconds in critical before alerting" }, { "Notificación de Windows", "Windows notification" },
        { "Brillo del widget", "Widget brightness" }, { "Mucho más oscuro", "Much darker" }, { "Un poco más oscuro", "A bit darker" }, { "Normal", "Normal" }, { "Un poco más claro", "A bit lighter" }, { "Mucho más claro", "Much lighter" },
        { "A la izquierda, más oscuro; a la derecha, más claro; en 0, normal. Vale para todos los estilos y para los widgets separados.", "Left is darker, right is lighter, 0 is normal. Applies to every style and to the separate widgets." },
        { "Tema del notch", "Notch theme" },
        { "Negro clásico", "Classic black" },
        { "Horizonte", "Horizon" },
        { "Igual que el widget", "Same as the widget" },
        { "Los temas Horizonte ponen un paisaje de lomas y tarjetas de vidrio en todas las solapas y avisos. \"Igual que el widget\" cambia solo cuando cambiás el estilo del widget (si no es Horizonte, queda el negro clásico).", "The Horizon themes add a landscape of hills and glass cards to every tab and notice. \"Same as the widget\" follows the widget style (if it is not Horizon, it stays classic black)." },
        { "Más CPU", "Top CPU" }, { "Más memoria", "Top memory" }, { "en total", "in total" },
        { "¿Qué suena?", "What's playing?" },
        { "Artista y tema", "Artist and title" },
        { "Escuchando…", "Listening…" },
        { "Dejá sonar la canción unos segundos", "Let the song play for a few seconds" },
        { "Buscando la canción…", "Looking up the song…" },
        { "No pude reconocer la canción", "Couldn't recognize the song" },
        { "Probá de nuevo en otra parte del tema", "Try again at another part of the song" },
        { "No se escucha nada", "No sound detected" },
        { "Poné la canción y volvé a tocar el botón", "Play the song and press the button again" },
        { "Se terminaron las pruebas gratis de hoy", "No free lookups left for today" },
        { "Cargá tu clave gratis de AudioTag en Configuración", "Add your free AudioTag key in Settings" },
        { "La clave de AudioTag no funciona", "The AudioTag key doesn't work" },
        { "Revisala en Configuración → Notch", "Check it in Settings → Notch" },
        { "No se pudo consultar el servicio", "Couldn't reach the service" },
        { "Revisá la conexión a internet", "Check your internet connection" },
        { "No pude escuchar el sonido de la PC", "Couldn't listen to the PC's sound" },
        { "Revisá la salida de audio elegida", "Check the selected audio output" },
        { "El reproductor dice:", "The player says:" },
        { "Clave de AudioTag (¿Qué suena?)", "AudioTag key (What's playing?)" },
        { "Opcional y gratis. Sin clave, el botón \"¿Qué suena?\" reconoce hasta 10 canciones por día. Con una cuenta gratis de audiotag.info son unas 1000 por mes: creala, generá una clave (API key) y pegala acá. Al tocar el botón, hasta 13 segundos del sonido de la PC se envían a AudioTag o AudD; no se guarda ninguna grabación.", "Optional and free. Without a key, the \"What's playing?\" button recognizes up to 10 songs a day. With a free audiotag.info account it is about 1000 a month: create it, generate an API key and paste it here. When you press the button, up to 13 seconds of the PC's sound are sent to AudioTag or AudD; no recording is kept." },
        { "Se terminaron las búsquedas gratis del mes", "No free lookups left this month" },
        { "Se renuevan el mes que viene", "They renew next month" },
        { "archivos revisados", "files checked" },
        { "Sin salida de audio", "No audio output" },
        { "Sonidos del sistema", "System sounds" },
        { "Buscando aplicaciones con sonido…", "Looking for apps with sound…" },
        { "Cuando una aplicación use el sonido, vas a poder cambiarle el volumen acá", "When an app uses sound, you can change its volume here" },
        { "Nada copiado todavía", "Nothing copied yet" },
        { "Nada en la agenda", "Nothing scheduled" },
        { "Activá solapas en Configuración para ver un resumen acá", "Turn on tabs in Settings to see a summary here" },
        { "Próximas horas", "Next hours" },
        { "Próximos días", "Next days" },
        { "Ejecutar un comando (CMD)", "Run a command (CMD)" },
        { "recién", "just now" },
        { "Enlace", "Link" },
        { "Correo", "Email" },
        { "Texto", "Text" },
        { "Tocá acá para escribir una nota. Se guarda sola.", "Tap here to write a note. It saves itself." },
        { "Nota nueva", "New note" },
        { "¿Borrar esta nota?", "Delete this note?" },
        { "Recordarme…", "Remind me to…" },
        { "Falta cuándo: agregá “en 20 min” o tocá un tiempo", "When? Add “in 20 min” or tap a time" },
        { "Probá “en 20 min” o “el lunes a las 10:30”", "Try “in 20 min” or “monday at 10:30”" },
        { "No tenés recordatorios pendientes.", "No pending reminders." },
        { "Todos los días", "Every day" },
        { "Lunes a viernes", "Weekdays" },
        { "Cada semana", "Weekly" },
        { "Cada mes", "Monthly" },
        { "Recortar video", "Trim video" },
        { "Guardar copia recortada", "Save trimmed copy" },
        { "Reemplazar original", "Replace original" },
        { "Exportar GIF", "Export GIF" },
        { "Guardar imagen", "Save image" },
        { "Abriendo el video…", "Opening the video…" },
        { "No se pudo abrir el video", "Couldn't open the video" },
        { "Empieza", "Starts at" },
        { "Queda", "Keeps" },
        { "Termina", "Ends at" },
        { "Cancelado", "Canceled" },
        { "recortado", "trimmed" },
        { "Mové las manijas para elegir qué parte queda", "Move the handles to choose what to keep" },
        { "¿Reemplazar el video original por la parte elegida? Lo que quede afuera se pierde.", "Replace the original video with the selected part? The rest is lost." },
        { "No se pudo reemplazar. La parte recortada quedó en", "Couldn't replace it. The trimmed part is in" },
        { "Un GIF de más de 30 segundos puede pesar mucho. ¿Lo hago igual?", "A GIF longer than 30 seconds can be very large. Continue anyway?" },
        { "Abrir el recortador al terminar de grabar", "Open the trimmer when a recording ends" },
        { "Fecha y hora", "Date and time" },
        { "Una vez", "Once" },
        { "Agregar", "Add" },
        { "Esa hora ya pasó", "That time has passed" },
        { "Si la PC está apagada, te aviso al prenderla.", "If the PC is off, you'll be told when it starts." },
        { "Posponer 10 min", "Snooze 10 min" },
        { "Atrasado, era para", "Overdue, it was for" },
        { "Recordatorio de las", "Reminder for" },
        { "ayer", "yesterday" },
        { "Paisaje que sigue el día", "Landscape that follows the day" },
        { "El cielo del notch cambia con la hora y el clima: amanecer, día, atardecer, noche con estrellas y lluvia cuando llueve. Se luce en los temas Horizonte; en el clásico es apenas un tono.", "The notch sky changes with the time and weather: dawn, day, sunset, starry night, and rain when it rains. It stands out in the Horizonte themes; in the classic one it is just a hint." },
        { "Bindi en el notch", "Bindi in the notch" },
        { "A veces", "Sometimes" },
        { "Siempre", "Always" },
        { "Nunca", "Never" },
        { "Bindi aparece arriba a la derecha cuando abrís el notch: mira el cursor, de noche duerme, y si la tocás te lo agradece. También trae los recordatorios.", "Bindi shows up at the top right when you open the notch: she watches the cursor, sleeps at night, and thanks you if you pet her. She also brings your reminders." },
        { "No llegó a tu celular", "It didn't reach your phone" },
        { "La clave ya no sirve: volvé a conectar el celular", "The key no longer works: connect your phone again" },
        { "¡Listo! Desde ahora Radar PC te manda acá los archivos y textos.", "Done! Radar PC will send your files and texts here from now on." },
        { "No encontré el archivo", "File not found" },
        { "No hay nada copiado", "Nothing copied" },
        { "Enviar", "Send" },
        { "Enviar lo copiado", "Send what I copied" },
        { "Escribí algo para tu celular…", "Type something for your phone…" },
        { "Al celular", "To my phone" },
        { "Las carpetas no se pueden mandar", "Folders can't be sent" },
        { "Comprimila en un .zip y probá de nuevo", "Zip it and try again" },
        { "Cambiar de solapa con la rueda", "Change tabs with the mouse wheel" },
        { "Con el mouse sobre el notch abierto, la rueda pasa a la solapa de al lado. En Copiados primero mueve la lista.", "With the mouse over the open notch, the wheel moves to the next tab. In Clipboard it scrolls the list first." },
        { "Ya está en tu celular", "It's on your phone" },
        { "llegó a tu celular", "reached your phone" },
        { "Escaneá de nuevo el código en Radar PC.", "Scan the code in Radar PC again." },
        { "Ese archivo ya no está.", "That file is gone." },
        { "Conectado. Lo que mandes desde la PC aparece acá.", "Connected. Whatever you send from the PC shows up here." },
        { "La PC no responde. Fijate que Radar PC esté abierto y que estés en el mismo Wi-Fi.", "The PC isn't responding. Check that Radar PC is open and you're on the same Wi-Fi." },
        { "Descargar", "Download" },
        { "Abrir enlace", "Open link" },
        { "También podés mantener apretada la foto para guardarla.", "You can also press and hold the photo to save it." },
        { "¡Conectado!", "Connected!" },
        { "Escaneá con la cámara del celular", "Scan with your phone's camera" },
        { "Tiene que estar en el mismo Wi-Fi que la PC. Se abre una página: no hay que instalar nada.", "It must be on the same Wi-Fi as the PC. A page opens: nothing to install." },
        { "Dejala abierta y lo próximo que mandes aparece solo.", "Leave it open and whatever you send next shows up by itself." },
        { "Color de la música", "Music color" },
        { "Mientras suena una canción, el paisaje del notch toma el color de la carátula. Al pausar vuelve al color de la hora. Necesita tener prendido el paisaje.", "While a song plays, the notch landscape takes the cover's color. When paused it goes back to the time of day. Needs the landscape turned on." },
        { "Listo. Te aviso", "Done. I'll remind you" },
        { "Te aviso", "I'll remind you" },
        { "Repetir", "Repeat" },
        { "No, una sola vez", "No, just once" },
        { "Tus notas van a aparecer acá.", "Your notes will show up here." },
        { "Nota vacía", "Empty note" },
        { "Tocá acá y empezá a escribir", "Click here and start typing" },
        { "Sirve para anotar lo que no querés olvidarte. Se guarda sola.", "For anything you don't want to forget. It saves itself." },
        { "Color", "Color" },
        { "Abrir aparte", "Open separately" },
        { "¿Qué te recuerdo?", "What should I remind you of?" },
        { "Escribí acá qué querés recordar", "Type here what to remember" },
        { "Por ejemplo: llamar al dentista", "For example: call the dentist" },
        { "Elegí cuándo", "Choose when" },
        { "¿Cuándo?", "When?" },
        { "En 5 min", "In 5 min" },
        { "En 30 min", "In 30 min" },
        { "Mañana a las 9", "Tomorrow at 9" },
        { "Elegir fecha", "Pick a date" },
        { "Crear recordatorio", "Create reminder" },
        { "Acá vas a ver tus recordatorios.", "Your reminders will show up here." },
        { "Descanso", "Break" },
        { "A trabajar", "Focus time" },
        { "Te aviso cuando termine", "I'll tell you when it's over" },
        { "¿En cuánto te aviso?", "How long?" },
        { "Tocá un tiempo y arranca. Cuando termina, suena y te avisa.", "Click a time and it starts. When it ends, it rings and tells you." },
        { "minutos", "minutes" },
        { "Otro tiempo", "Another time" },
        { "Empezar", "Start" },
        { "25 minutos para concentrarte y 5 de descanso, hasta que lo pares.", "25 minutes to focus and 5 to rest, until you stop it." },
        { "Inicio está vacío. Tocá el lápiz de arriba para elegir qué mostrar.", "Home is empty. Click the pencil above to choose what to show." },
        { "Tocá el lápiz de arriba para elegir qué mostrar acá", "Click the pencil above to choose what shows here" },
        { "Armá tu Inicio", "Set up your Home" },
        { "Volver al original", "Reset" },
        { "Buscador de archivos", "File search" },
        { "Resumen del día", "Today's summary" },
        { "Herramientas", "Tools" },
        { "Botones", "Buttons" },
        { "Resumen", "Summary" },
        { "Agenda", "Agenda" },
        { "Temperaturas", "Temperatures" },
        { "Lo último copiado", "Last copied" },
        { "Fondo según la hora", "Background by time of day" },
        { "Solo en el tema Negro clásico: un tono suave arriba y abajo que cambia con la hora y el clima. Los temas Horizonte quedan siempre igual.", "Only in the Classic black theme: a soft tone at the top and bottom that changes with the time and weather. Horizonte themes always stay the same." },
        { "Solo en el tema Negro clásico: mientras suena una canción, el borde del notch toma el color de la carátula. Al pausar vuelve a negro.", "Only in the Classic black theme: while a song plays, the notch edge takes the cover's color. When paused it goes back to black." },
        { "Copiar video", "Copy video" },
        { "Guardar copia", "Save a copy" },
        { "Borrar grabación", "Delete recording" },
        { "Ver en la carpeta", "Show in folder" },
        { "copia", "copy" },
        { "No se pudo copiar", "Couldn't copy" },
        { "Copiado. Pegalo donde quieras con Ctrl + V", "Copied. Paste it anywhere with Ctrl + V" },
        { "¿Mandar esta grabación a la papelera? Lo que ya copiaste se puede seguir pegando.", "Move this recording to the Recycle Bin? What you already copied can still be pasted." },
        { "No se pudo borrar la grabación", "Couldn't delete the recording" },
        { "Tamaño del notch", "Notch size" },
        { "100 % es el tamaño que mejor queda en tu pantalla. Subilo si te cuesta leer, o bajalo si te parece grande.", "100 % is the size that suits your screen best. Raise it if it's hard to read, or lower it if it feels big." },
        { "Midiendo…", "Measuring…" },
        { "Al lado del clima, en la barra del notch", "Next to the weather, in the notch bar" }, { "La fecha", "The date" }, { "La velocidad de internet", "Internet speed" }, { "Las dos", "Both" }, { "Nada", "Nothing" }, { "Lo que muestra la barrita cerrada del notch, al lado del clima.", "What the closed notch bar shows next to the weather." },
        { "Próximo recordatorio en la barra del notch", "Next reminder in the notch bar" }, { "Cuando faltan dos horas o menos para un recordatorio o un evento de tu calendario, la barrita muestra la hora y de qué se trata. Después desaparece solo.", "When a reminder or calendar event is two hours away or less, the bar shows its time and what it is. Then it goes away by itself." },
        { "No se pudo leer la lista de procesos", "Could not read the process list" },
        { "¿Cerrar?", "Close?" },
        { "cerrado", "closed" },
        { "ya estaba cerrado", "was already closed" },
        { "está abierto como administrador, no se puede cerrar desde acá", "is running as administrator, it can't be closed from here" },
        { "Tema", "Theme" }, { "Oscuro", "Dark" }, { "Claro", "Light" }, { "Colores del panel", "Panel colors" }, { "Mis colores", "My colors" }, { "Bindi (ámbar y verde)", "Bindi (amber and green)" },
        { "Neón", "Neon" }, { "Minimal", "Minimal" }, { "Océano", "Ocean" }, { "Atardecer", "Sunset" }, { "Celeste (clásico)", "Sky blue (classic)" }, { "Bindi", "Bindi" },
        { "Aparecer suavemente", "Fade in" }, { "Efecto de esta ventana", "Effect of this window" }, { "Efecto del panel", "Panel effect" }, { "Mica", "Mica" }, { "Acrílico", "Acrylic" },
        { "Sin efecto", "No effect" }, { "Solo transparencia", "Transparency only" }, { "Acrílico (desenfoca lo que hay detrás)", "Acrylic (blurs what's behind)" },
        { "Mica (fondo de pantalla desenfocado)", "Mica (blurred wallpaper)" }, { "Intensidad del desenfoque", "Blur intensity" }, { "Opacidad del panel", "Panel opacity" },
        { "Efecto en relieve", "Raised effect" }, { "Borde del panel", "Panel border" }, { "Sombra alrededor del panel", "Shadow around the panel" },
        { "Colores según el fondo de pantalla", "Colors from the wallpaper" }, { "Texto oscuro sobre fondos claros", "Dark text on light backgrounds" },
        { "Ajustar texto y gráficos según el fondo", "Adjust text and graphs to the background" },
        { "Adaptar el tamaño al monitor", "Adapt size to the monitor" },
        { "Botones del notch según el fondo de pantalla", "Notch buttons from the wallpaper" },
        { "Color fijo de los botones", "Fixed button color" }, { "Elegir", "Choose" }, { "Auto", "Auto" },
        { "Pantalla", "Display" }, { "Tema", "Theme" }, { "Luz nocturna", "Night light" }, { "Brillo del monitor", "Monitor brightness" }, { "No disponible", "Not available" }, { "Todos", "All" }, { "Interno", "Internal" },
        { "Elegí un color fijo para los fondos de los botones del notch. Con \"Auto\" vuelven a tomar el color del fondo de pantalla.", "Pick a fixed color for the notch button backgrounds. \"Auto\" goes back to the wallpaper color." },
        { "Los fondos de los botones del notch (en todas las solapas) se tiñen con el color que resalta de tu fondo de escritorio. Activado por defecto.", "The notch button backgrounds (on every tab) are tinted with the standout color of your desktop wallpaper. On by default." },
        { "Opacidad de la barra", "Bar opacity" }, { "Borde de la barra", "Bar border" }, { "Ojos de Bindi en la barra", "Bindi's eyes on the bar" },
        { "Ancho del panel (px)", "Panel width (px)" }, { "Tamaño (escala)", "Size (scale)" }, { "Mostrar encabezado con hora", "Show header with time" },
        { "Arriba a la derecha", "Top right" }, { "Arriba a la izquierda", "Top left" }, { "Arriba al centro", "Top center" }, { "Abajo a la derecha", "Bottom right" },
        { "Abajo a la izquierda", "Bottom left" }, { "Centro a la derecha", "Center right" }, { "Centro a la izquierda", "Center left" },
        { "Uso de CPU", "CPU usage" }, { "Temperatura de CPU", "CPU temperature" }, { "Uso de GPU", "GPU usage" }, { "Temperatura de GPU", "GPU temperature" },
        { "Uso de RAM (%)", "RAM usage (%)" }, { "RAM usada (GB)", "RAM used (GB)" }, { "Uso de VRAM", "VRAM usage" }, { "Velocidad de bajada", "Download speed" },
        { "Velocidad de subida", "Upload speed" }, { "Total bajado en la sesión", "Total downloaded this session" }, { "Total subido en la sesión", "Total uploaded this session" },
        { "Ping (latencia de internet)", "Ping (internet latency)" }, { "Batería (solo notebooks)", "Battery (laptops only)" }, { "Espacio en los discos", "Disk space" },
        { "Programas que más consumen", "Top programs" }, { "Volumen y salida de audio", "Volume and audio output" }, { "Fecha y próximo feriado", "Date and next holiday" },
        { "Mostrar el modelo de CPU y GPU", "Show CPU and GPU model" }, { "Mostrar FPS en juegos", "Show FPS in games" }, { "Modo juego", "Game mode" },
        { "Unidad de red", "Network unit" }, { "Megabits (Mbps)", "Megabits (Mbps)" }, { "Megabytes (MB/s)", "Megabytes (MB/s)" },
        { "Mostrar lo que está sonando", "Show what's playing" }, { "Ignorar navegadores (YouTube, TikTok…)", "Ignore browsers (YouTube, TikTok…)" },
        { "Buscar la carátula en internet si falta", "Look up the cover online if missing" }, { "Mostrar letras sincronizadas", "Show synced lyrics" },
        { "Mantener la música en pausa mientras el reproductor esté abierto", "Keep paused music while the player is open" },
        { "Si pausás una canción, se sigue mostrando en el notch sin importar cuánto tiempo pase; solo desaparece cuando cerrás el reproductor. Si lo desactivás, se oculta al minuto de estar en pausa.", "If you pause a song, it stays in the notch no matter how long; it only disappears when you close the player. If off, it hides after a minute paused." },
        { "Ajuste de la letra (ms)", "Lyrics offset (ms)" }, { "Mostrar el clima", "Show the weather" }, { "Actualizar cada (minutos)", "Update every (minutes)" },
        { "Animación de los íconos", "Icon animation" }, { "Cada tanto (recomendado)", "Now and then (recommended)" }, { "Siempre animados", "Always animated" },
        { "Sin animación", "No animation" }, { "Fondo del clima animado", "Animated weather background" }, { "Temperatura de CPU (°C)", "CPU temperature (°C)" },
        { "Temperatura de GPU (°C)", "GPU temperature (°C)" }, { "Español", "Spanish" }, { "English", "English" },
        // Ayudas
        { "Al activarlo te preguntamos en qué ciudad vivís.", "When you turn it on we'll ask which city you live in." },
        { "Las letras se buscan en LRCLIB.", "Lyrics come from LRCLIB." },
        { "Si la letra va atrasada poné un número positivo; si va adelantada, negativo.", "If lyrics lag, use a positive number; if they're ahead, a negative one." },
        { "Más alto = más borroso. Afecta a Acrílico y Mica.", "Higher = blurrier. Affects Acrylic and Mica." }, { "Más bajo = más transparente.", "Lower = more transparent." },
        { "Necesita Windows 11.", "Requires Windows 11." },
        { "Las líneas de los gráficos toman el color de tu fondo de escritorio.", "Chart lines take the color of your desktop wallpaper." },
        { "La línea fina clara alrededor del panel (sin relieve).", "The thin light line around the panel (without the raised effect)." },
        { "Brillo arriba, sombra abajo y borde biselado: el panel parece sobresalir de la pantalla.", "Highlight on top, shadow below and a beveled edge: the panel seems to pop out of the screen." },
        { "El nombre del procesador y de la placa de video de esta PC, al lado de CPU y GPU.", "This PC's processor and graphics card names, next to CPU and GPU." },
        { "El panel aparece con un fundido en vez de mostrarse de golpe.", "The panel fades in instead of popping up." },
        { "Si detrás del panel hay un fondo blanco o muy claro, las letras pasan a oscuras para que se lean bien.", "If there's a white or very light background behind the panel, the text turns dark so it stays readable." },
        { "Dentro de un juego el panel se achica: solo FPS, CPU, GPU, temperaturas y ping. Al salir vuelve solo.", "In a game the panel shrinks to FPS, CPU, GPU, temperatures and ping. It goes back when you quit." },
        { "Los ojitos de Bindi parpadean en la barra y se ponen preocupados si algo está muy caliente o hay una alarma.", "Bindi's eyes blink on the bar and look worried if something is too hot or there's an alarm." },
        { "Temas listos para el tema oscuro. \"Mis colores\" usa los colores que elegiste abajo.", "Ready-made themes for the dark theme. \"My colors\" uses the colors you picked below." },
        { "Si moviste el panel con el mouse, se usa esa posición (menú → Restablecer posición).", "If you moved the panel with the mouse, that position is used (menu → Reset position)." },
        { "Acrílico se actualiza cada 3 segundos y al mover el panel.", "Acrylic refreshes every few seconds and when you move the panel." },
        { "Al jugar en pantalla completa, el panel se convierte en una barra fina arriba y al centro (FPS, CPU, GPU, RAM, ping y red). Los clics la atraviesan y al cerrar el juego vuelve a la normalidad.",
          "When playing full screen, the panel becomes a thin bar at the top center (FPS, CPU, GPU, RAM, ping and network). Clicks go through it and it goes back to normal when you close the game." },
        { "Mica toma el color de tu fondo de pantalla; Acrílico es un vidrio esmerilado que deja ver lo que hay detrás. Con el tema claro se aplica solo a la barra de título.",
          "Mica takes the color of your wallpaper; Acrylic is frosted glass that shows what's behind. With the light theme it only applies to the title bar." },
        { "Radar PC es gratis. Si te resulta útil, invitame un cafecito o contame tus ideas.", "Radar PC is free. If you find it useful, buy me a coffee or tell me your ideas." },
        { "¡Gracias por apoyar el proyecto!", "Thanks for supporting the project!" }, { "Memoria RAM que usa Radar PC:  ", "RAM used by Radar PC:  " },
        { "Escribí el nombre y elegí tu ciudad de la lista para ver el clima.", "Type the name and pick your city from the list to see the weather." },
        { "Escribí el nombre y elegí de la lista.", "Type the name and pick from the list." }, { "¿Dónde vivís?", "Where do you live?" }, { "¿En qué ciudad vivís?", "Which city do you live in?" },
        { "No encontré esa ciudad. Probá con otro nombre.", "I couldn't find that city. Try another name." }, { "Sin conexión a internet.", "No internet connection." },
        { "Los cambios se muestran en el panel con cada clic en el menú.", "Changes show on the panel right away." },
        { "Cambia el idioma de Radar PC. Se aplica al volver a abrir esta ventana.", "Changes Radar PC's language. Applies when you reopen this window." },
        { "Detrás del clima: sol que brilla, nubes que pasan, lluvia, nieve o estrellas de noche, muy suaves.", "Behind the weather: shining sun, passing clouds, rain, snow or stars at night, very soft." },
        // Panel
        { "Bajada", "Download" }, { "Subida", "Upload" }, { "Total bajado", "Total down" }, { "Total subido", "Total up" }, { "RAM usada", "RAM used" }, { "RAM disponible", "RAM available" }, { "Placa madre", "Motherboard" }, { "Temperatura", "Temperature" }, { "Restablecer", "Reset" }, { "Horizonte (claro, con paisaje)", "Horizon (light, with scenery)" }, { "Horizonte gris", "Horizon gray" }, { "Horizonte negro", "Horizon black" }, { "Tamaño original", "Original size" }, { "Listo", "Done" }, { "Lugar y tamaño de los widgets", "Widget position and size" }, { "Ping", "Ping" },
        { "Batería", "Battery" }, { "cargando", "charging" }, { "quedan", "left" }, { "GB libres", "GB free" }, { "Volumen", "Volume" }, { "silenciado", "muted" },
        { "Hoy", "Today" }, { "Próximo feriado", "Next holiday" }, { "hoy", "today" }, { "mañana", "tomorrow" }, { "en {0} días", "in {0} days" }, { "Disco", "Disk" },
        { "Lun", "Mon" }, { "Mar", "Tue" }, { "Mié", "Wed" }, { "Jue", "Thu" }, { "Vie", "Fri" }, { "Sáb", "Sat" }, { "Dom", "Sun" },
        { "Despejado", "Clear" }, { "Mayormente despejado", "Mostly clear" }, { "Parcialmente nublado", "Partly cloudy" }, { "Nublado", "Cloudy" }, { "Niebla", "Fog" },
        { "Llovizna", "Drizzle" }, { "Lluvia", "Rain" }, { "Lluvia fuerte", "Heavy rain" }, { "Chaparrones", "Showers" }, { "Nieve", "Snow" }, { "Tormenta", "Thunderstorm" },
        { "Separador", "Separator" }, { "Agregar separador", "Add separator" }, { "Separadores automáticos", "Automatic separators" },
        { "Línea", "Line" }, { "Línea punteada", "Dotted line" }, { "Degradé", "Gradient" }, { "Línea de color", "Color line" }, { "Doble línea", "Double line" },
        { "Tres puntos", "Three dots" }, { "Solo espacio", "Space only" },
        { "Las líneas que Radar PC pone solo entre CPU, GPU, RAM y red. Apagalo si preferís poner los tuyos.", "The lines Radar PC adds between CPU, GPU, RAM and network. Turn it off to use your own." },
        { "Arrastrá cada fila (desde ⠿ o su nombre) para cambiar el orden en el panel. Los separadores se agregan con el botón de abajo y se borran con ✕.", "Drag each row (by ⠿ or its name) to change the order. Add separators with the button below and remove them with ✕." },
        { "Al elegir una posición, el panel se mueve ahí aunque lo hayas arrastrado antes.", "Choosing a position moves the panel there even if you dragged it before." },
        { "…y también la fecha y el próximo feriado", "…and the date and next holiday too" },
        { "Se muestran si \"Fecha y próximo feriado\" está activado en Métricas.", "Shown if \"Date and next holiday\" is on in Metrics." },
        { "No son juegos", "Not games" },
        { "Si Radar PC confunde un programa con un juego, escribí su nombre acá (por ejemplo: wacos, rainmeter). Separá varios con comas.", "If Radar PC mistakes a program for a game, type its name here (for example: wacos, rainmeter). Separate several with commas." },
        { "Auto (como Windows)", "Auto (like Windows)" }, { "Auto (según el fondo)", "Auto (from wallpaper)" },
        { "En automático, Radar PC pasa solo a claro u oscuro cuando cambia el modo de Windows o tu fondo de pantalla.", "In automatic, Radar PC switches to light or dark when Windows mode or your wallpaper changes." },
        { "Modo juego compacto", "Compact game mode" },
        { "Apagado: al jugar se ven el clima y todas tus métricas. Encendido: dentro de un juego el panel se achica a FPS, CPU, GPU, temperaturas y ping.", "Off: while gaming you see the weather and all your metrics. On: in a game the panel shrinks to FPS, CPU, GPU, temperatures and ping." },
        { "Buscar una opción…", "Search for a setting…" }, { "Resultados", "Results" }, { "No encontré ninguna opción con esa palabra.", "No setting matches that word." },
        { "Programas que más consumen: solo al jugar", "Top programs: only while gaming" }, { "Volumen y salida de audio: solo al jugar", "Volume and audio output: only while gaming" },
        { "Aparecen al abrir un juego y se ocultan al cerrarlo (si están activados en Qué mostrar).", "They show up when you open a game and hide when you close it (if turned on in What to show)." },
        { "Contar juegos del navegador", "Count browser games" },
        { "Apagado: un video en pantalla completa (Edge, Chrome, YouTube, VLC…) no activa el modo juego. Encendelo si jugás en el navegador.", "Off: a full-screen video (Edge, Chrome, YouTube, VLC…) doesn't trigger game mode. Turn it on if you play in the browser." },
        { "Tema del widget", "Widget theme" }, { "Clásico", "Classic" }, { "Paneles (como OCCT)", "Tiles (like OCCT)" },
        { "Paneles: cada métrica en un recuadro con encabezado de color y gráfico con escala.", "Tiles: each metric in a box with a colored header and a scaled chart." },
        { "Calendario", "Calendar" }, { "Red", "Network" },
        { "…y también la temperatura de CPU y GPU", "…and CPU and GPU temperature too" },
        { "Se muestran si \"Temperatura de CPU\" y \"Temperatura de GPU\" están activadas en Métricas.", "Shown if \"CPU temperature\" and \"GPU temperature\" are on in Metrics." },
        { "Notch de escritorio", "Desktop notch" }, { "Capturar un área", "Capture an area" }, { "Monitor del notch de escritorio", "Desktop notch monitor" }, { "Principal", "Primary" },
        { "Fuera de los juegos, una barrita arriba con el clima, las temperaturas y la música. Al pasar el mouse se despliega con el reproductor, el volumen, capturas y el clima completo. Se esconde sola en juegos y videos en pantalla completa.",
          "Outside games, a small bar at the top with weather, temperatures and music. Hover to expand it with the player, volume, screenshots and full weather. It hides itself in games and full-screen videos." },
        { "Inicio", "Home" }, { "No hay nada sonando", "Nothing playing" }, { "Área", "Area" }, { "Pantalla completa", "Full screen" }, { "Texto (pronto)", "Text (soon)" },
        { "Color (pronto)", "Color (soon)" }, { "Mis capturas", "My screenshots" }, { "Grabar (pronto)", "Record (soon)" },
        { "Activá el clima en Configuración → Clima para verlo acá.", "Turn on the weather in Settings → Weather to see it here." }, { "Sensación", "Feels like" },
        { "Datos de Open-Meteo", "Data from Open-Meteo" }, { "VIENTO", "WIND" }, { "HUMEDAD", "HUMIDITY" }, { "SOL", "SUN" }, { "ÍNDICE UV", "UV INDEX" },
        { "bajo", "low" }, { "moderado", "moderate" }, { "alto", "high" }, { "muy alto", "very high" }, { "extremo", "extreme" }, { "Lluvia hoy", "Rain today" },
        { "Desde el", "From the" }, { "Norte", "North" }, { "Noreste", "Northeast" }, { "Este", "East" }, { "Sureste", "Southeast" }, { "Sur", "South" }, { "Suroeste", "Southwest" },
        { "Oeste", "West" }, { "Noroeste", "Northwest" },
        { "Captura guardada en Imágenes\\Radar PC y copiada al portapapeles.", "Screenshot saved to Pictures\\Radar PC and copied to the clipboard." },
        { "Arrastrá para elegir la zona a capturar  ·  Esc para cancelar", "Drag to choose the area to capture  ·  Esc to cancel" },
        { "Pantalla", "Screen" }, { "Ventana", "Window" }, { "Copiar texto", "Copy text" }, { "Editar última", "Edit last" }, { "Elegí una zona", "Pick an area" },
        { "Todo el monitor", "Whole monitor" }, { "La que estás usando", "The one you're using" }, { "OCR de una zona", "OCR of an area" }, { "Abrir el editor", "Open the editor" },
        { "Imágenes\\Radar PC", "Pictures\\Radar PC" }, { "Todavía no hay capturas.", "No screenshots yet." },
        { "Arrastrá sobre el texto que querés copiar  ·  Esc para cancelar", "Drag over the text you want to copy  ·  Esc to cancel" },
        { "Windows no tiene instalado el reconocimiento de texto para tu idioma.", "Windows doesn't have text recognition installed for your language." },
        { "No pude leer el texto:", "I couldn't read the text:" }, { "No encontré texto en esa zona.", "I didn't find any text in that area." }, { "Texto reconocido", "Recognized text" },
        { "Copiado al portapapeles. Podés editarlo antes de copiarlo de nuevo.", "Copied to the clipboard. You can edit it before copying again." }, { "Copiar", "Copy" }, { "Cerrar", "Close" },
        { "Captura guardada y copiada", "Screenshot saved and copied" }, { "¡Captura lista!", "Screenshot ready!" }, { "Editar", "Edit" }, { "Carpeta", "Folder" }, { "Archivo", "File" }, { "Borrar", "Delete" }, { "¿Qué querés grabar?", "What do you want to record?" }, { "Pantalla completa", "Full screen" }, { "Una parte", "A region" }, { "Pantalla o un área", "Screen or a region" }, { "Captura borrada.", "Screenshot deleted." }, { "Suspender", "Sleep" }, { "Programar suspensión", "Schedule sleep" }, { "Se suspende en", "Sleeps in" }, { "Ver última captura", "View last screenshot" }, { "¿Con cuánta demora?", "How much delay?" }, { "Captura en…", "Capture in…" }, { "Sin demora", "No delay" }, { "3 s", "3 s" }, { "5 s", "5 s" }, { "Sistema", "System" }, { "Ejecutar comando (CMD)", "Run command (CMD)" }, { "Escribí un comando…", "Type a command…" }, { "Admin", "Admin" }, { "Ejecutar", "Run" }, { "Apagado programado", "Scheduled shutdown" }, { "min", "min" }, { "Apagar", "Shut down" }, { "Reiniciar", "Restart" }, { "Tomar una captura de pantalla antes", "Take a screenshot first" }, { "Programar apagado", "Schedule shutdown" }, { "Programar reinicio", "Schedule restart" }, { "Se apaga en", "Shuts down in" }, { "Se reinicia en", "Restarts in" }, { "Grabando en…", "Recording in…" }, { "Cancelar con Esc", "Cancel with Esc" }, { "Eliminar la imagen y cerrar", "Delete the image and close" }, { "¿Eliminar esta imagen? No se puede deshacer.", "Delete this image? This can\u0027t be undone." },
        { "Editar captura", "Edit screenshot" }, { "Flecha", "Arrow" }, { "Rectángulo", "Rectangle" }, { "Lápiz", "Pen" }, { "Resaltador", "Highlighter" },
        { "Pixelar (tapar datos)", "Pixelate (hide data)" }, { "Recortar", "Crop" }, { "Deshacer (Ctrl+Z)", "Undo (Ctrl+Z)" }, { "Copiar el texto de la imagen (OCR)", "Copy the text in the image (OCR)" },
        { "Guardar", "Save" }, { "Guardar como…", "Save as…" }, { "¿Guardar los cambios en la captura?", "Save changes to the screenshot?" }, { "Imagen copiada al portapapeles.", "Image copied to the clipboard." },
        { "Ocultar el notch con ventanas maximizadas", "Hide the notch with maximized windows" },
        { "Si la ventana que estás usando está maximizada en ese monitor, el notch se esconde para no tapar nada.", "If the window you're using is maximized on that monitor, the notch hides so it doesn't cover anything." },
        { "Donde esté el mouse", "Where the mouse is" }, { "Cambiar…", "Change…" }, { "Elegí dónde guardar las capturas", "Choose where to save screenshots" },
        { "Carpeta de capturas", "Screenshots folder" },
        { "Captura de pantalla", "Screenshot" },
        { "Temperaturas solo si una ventana tapa el panel", "Temperatures only when a window covers the panel" }, { "La barra chica agrega CPU y GPU solo cuando una ventana tapa el panel grande (y no estás jugando). Al verse de nuevo el panel, las temperaturas se ocultan.", "The small bar adds CPU and GPU only when a window covers the big panel (and you are not gaming). When the panel is visible again, the temperatures hide." }, { "Mostrar capturas de pantalla en el notch", "Show screenshots in the notch" }, { "Cuando Windows guarda una captura (Win+ImprPant, Recortes con autoguardado…), el notch muestra una miniatura con un botón para abrir la carpeta.", "When Windows saves a screenshot (Win+PrtScn, Snipping Tool autosave…), the notch shows a thumbnail with a button to open the folder." }, { "Por defecto Imágenes\\Radar PC de esta PC (no la de OneDrive).", "By default this PC's Pictures\\Radar PC (not OneDrive's)." },
        { "Hacé clic en la ventana que querés capturar  ·  Esc para cancelar", "Click the window you want to capture  ·  Esc to cancel" }, { "Elegí cuál", "Pick one" },
        { "Abrir la carpeta", "Open the folder" },
        { "Recordatorios", "Reminders" }, { "Feriado", "Holiday" }, { "Todo el día", "All day" }, { "Nada para este día.", "Nothing for this day." },
        { "Para ver tus eventos de Google, pegá la dirección secreta de tu calendario en Configuración (buscá \"Google\").", "To see your Google events, paste your calendar's secret address in Settings (search \"Google\")." },
        { "No pude leer Google Calendar:", "I couldn't read Google Calendar:" }, { "Recordatorio", "Reminder" }, { "Evento Google", "Google event" }, { "Abrir Google", "Open Google" },
        { "Próximos recordatorios", "Upcoming reminders" }, { "Nuevo", "New" }, { "No tenés recordatorios. Tocá + Nuevo para crear uno.", "No reminders. Tap + New to create one." },
        { "Mañana", "Tomorrow" }, { "5 min", "5 min" }, { "10 min", "10 min" }, { "Al terminar suena y te avisa.", "It rings and notifies you when done." },
        { "Nuevo recordatorio", "New reminder" }, { "Día y hora", "Day and time" }, { "En 10 min", "In 10 min" }, { "En 1 hora", "In 1 hour" }, { "Mañana 9:00", "Tomorrow 9:00" },
        { "Dirección secreta de Google Calendar", "Google Calendar secret address" },
        { "En Google Calendar (en la web): Configuración → tu calendario → Integrar el calendario → \"Dirección secreta en formato iCal\". Copiala y pegala acá. Radar PC solo lee tus eventos.", "In Google Calendar (web): Settings → your calendar → Integrate calendar → \"Secret address in iCal format\". Copy and paste it here. Radar PC only reads your events." },
        { "Recordatorio:", "Reminder:" },
        { "Notas", "Notes" }, { "Mis notas", "My notes" }, { "Nueva nota", "New note" }, { "Editar nota", "Edit note" }, { "Recordarme", "Remind me" }, { "más", "more" },
        { "Te aviso con sonido y notificación a esa hora.", "I'll notify you with a sound at that time." },
        { "Todavía no hay notas. Tocá + Nueva nota para escribir una.", "No notes yet. Tap + New note to write one." },
        { "30 min", "30 min" },
        { "(sin título)", "(untitled)" },
        { "cargando…", "loading…" },
        { "Sin fecha", "No date" },
        { "Atajos de teclado", "Keyboard shortcuts" },
        { "Ctrl+Alt+A captura un área · Ctrl+Alt+W una ventana · Ctrl+Alt+T copia el texto de una zona (OCR) · Ctrl+Alt+C copia un color de la pantalla · Ctrl+Alt+R graba la pantalla · Alt+S abre el portapapeles · Ctrl+Alt+F busca archivos · Ctrl+Alt+N abre el notch. Funcionan desde cualquier programa.", "Ctrl+Alt+A captures an area · Ctrl+Alt+W a window · Ctrl+Alt+T copies the text in an area (OCR) · Ctrl+Alt+C copies a screen color · Ctrl+Alt+R records the screen · Alt+S opens the clipboard · Ctrl+Alt+F searches files · Ctrl+Alt+N opens the notch. They work from any program." },
        { "Copia de seguridad", "Backup" }, { "Exportar…", "Export…" }, { "Importar…", "Import…" }, { "Configuración, notas y recordatorios", "Settings, notes and reminders" },
        { "Guarda todo en un archivo para pasarlo a otra PC o recuperarlo si reinstalás Windows. La dirección secreta de Google Calendar no se incluye.", "Saves everything to a file to move it to another PC or restore it after reinstalling Windows. The Google Calendar secret address isn't included." },
        { "Listo. Se guardó la copia de seguridad.", "Done. The backup was saved." }, { "Ese archivo no es una copia de seguridad de Radar PC.", "That file isn't a Radar PC backup." },
        { "¿Reemplazar la configuración, notas y recordatorios actuales por los de la copia?", "Replace current settings, notes and reminders with the backup's?" },
        { "Copiar un color", "Copy a color" }, { "Grabar", "Record" }, { "La ventana activa", "The active window" }, { "Detener", "Stop" }, { "Terminar la grabación", "Finish recording" },
        { "Color copiado", "Color copied" },
        { "Grabando la ventana activa. Volvé a tocar Grabar (o Win+Alt+R) para terminar.", "Recording the active window. Tap Record again (or Win+Alt+R) to finish." },
        { "Grabación guardada en Videos\\Capturas.", "Recording saved to Videos\\Captures." },
        { "Ocultar el notch cuando hay una ventana debajo", "Hide the notch when a window is under it" },
        { "Si alguna ventana (maximizada o no) ocupa el lugar del notch, se esconde para no taparla. Igual se abre si llevás el mouse al borde de arriba.", "If any window (maximized or not) is where the notch is, it hides so it doesn't cover it. It still opens when you move the mouse to the top edge." },
        { "Mostrar las notificaciones de Windows en el notch", "Show Windows notifications in the notch" },
        { "Descargas del navegador, mensajes y otros avisos de Windows aparecen en el notch unos segundos y se esconden solos.", "Browser downloads, messages and other Windows notifications appear in the notch for a few seconds and hide on their own." },
        { "ahora", "now" },
        { "Texto copiado", "Text copied" },
        { "Traducción al inglés", "English translation" },
        { "Traducción al español", "Spanish translation" },
        { "Inglés", "English" },
        { "Traducir al inglés", "Translate to English" },
        { "Traducir al español", "Translate to Spanish" },
        { "Traduciendo…", "Translating…" },
        { "Ver todo", "Show all" },
        { "Copiar traducción", "Copy translation" },
        { "Copiar original", "Copy original" },
        { "Original copiado", "Original copied" },
        { "Traducción copiada", "Translation copied" },
        { "No se pudo traducir. Revisá la conexión a internet.", "Couldn't translate. Check your internet connection." },
        { "No se pudo traducir", "Couldn't translate" },
        { "Traducido", "Translated" },
        { "Casa", "Home" },
        { "de", "of" },
        { "encendidos", "on" },
        { "actualizando…", "updating…" },
        { "Apagar todo", "Turn all off" },
        { "Buscando dispositivos…", "Looking for devices…" },
        { "No encontré dispositivos", "No devices found" },
        { "Las luces WiZ tienen que estar en el mismo wifi que la PC. Para Smart Life completá los datos en Configuración → Casa.", "WiZ lights must be on the same Wi-Fi as the PC. For Smart Life, fill in the details in Settings → Home." },
        { "Sin conexión", "Offline" },
        { "Apagada", "Off" },
        { "Encendido", "On" },
        { "Nombre del dispositivo", "Device name" },
        { "Luz WiZ", "WiZ light" },
        { "Smart Life: Access ID", "Smart Life: Access ID" },
        { "Smart Life: Access Secret", "Smart Life: Access Secret" },
        { "Smart Life: región", "Smart Life: region" },
        { "América (Oeste)", "America (West)" }, { "América (Este)", "America (East)" }, { "Europa (Oeste)", "Europe (West)" },
        { "Europa", "Europe" },
        { "Las luces WiZ se encuentran solas en tu wifi. Para Smart Life hace falta un proyecto gratis en platform.tuya.com vinculado con tu app Smart Life: copiá acá el Access ID / Client ID del proyecto.", "WiZ lights are found automatically on your Wi-Fi. Smart Life needs a free project on platform.tuya.com linked to your Smart Life app: paste the project's Access ID / Client ID here." },
        { "El Access Secret / Client Secret del mismo proyecto. Se guarda cifrado en esta PC.", "The Access Secret / Client Secret of the same project. It's stored encrypted on this PC." },
        { "La región del centro de datos que elegiste al crear el proyecto (cuentas de Argentina creadas antes de noviembre de 2025: América Oeste; las nuevas: América Este).", "The data center region you picked when creating the project." },
        { "Grupo", "Group" },
        { "Nuevo grupo", "New group" },
        { "Editar grupo", "Edit group" },
        { "Nombre del grupo", "Group name" },
        { "Sala", "Living room" },
        { "Dispositivos del grupo", "Devices in the group" },
        { "Poné un nombre y elegí al menos un dispositivo.", "Enter a name and pick at least one device." },
        { "Borrar grupo", "Delete group" },
        { "Al prender el grupo", "When the group turns on" },
        { "100% blanco frío", "100% cool white" },
        { "100% blanco neutro", "100% neutral white" },
        { "100% blanco cálido", "100% warm white" },
        { "Como estaba la última vez", "As it was last time" },
        { "Solapa Casa en el notch", "Home tab in the notch" },
        { "Muestra la solapa Casa para controlar tus luces WiZ. Las luces se encuentran solas en tu wifi, no hace falta configurar nada.", "Shows the Home tab to control your WiZ lights. Lights are found automatically on your Wi-Fi, nothing to configure." },
        { "Esquina activa", "Hot corner" },
        { "Desactivada", "Off" },
        { "Dejá el mouse un instante en esa esquina de cualquier monitor y se abre la vista de tareas de Windows (como Win+Tab), con las ventanas de todos los monitores. No funciona mientras jugás.", "Rest the mouse in that corner of any monitor to open Windows Task View (like Win+Tab), showing the windows on every monitor. Disabled while gaming." },
        { "GRUPO", "GROUP" },
        { "Hora en la barra del notch", "Time in the notch bar" },
        { "La barrita cerrada del notch muestra la hora.", "The closed notch bar shows the time." },
        { "Clima en la barra del notch", "Weather in the notch bar" },
        { "La barrita cerrada del notch muestra el ícono y la temperatura del clima.", "The closed notch bar shows the weather icon and temperature." },
        { "Temperatura de CPU y GPU en la barra del notch", "CPU and GPU temperature in the notch bar" },
        { "La barrita cerrada del notch muestra la temperatura del procesador y de la placa de video (en naranja desde 70° y en rojo desde 85°). Si hay muchas cosas activadas, la barrita se ensancha un poco.", "The closed notch bar shows the CPU and graphics card temperature (orange from 70°, red from 85°). With many items on, the bar gets a bit wider." },
        { "Calendario y capturas", "Calendar and screenshots" },
        { "Tus datos y ajustes", "Your data and settings" },
        { "Ahora", "Now" },
        { "Avisos", "Notifications" },
        { "Fondo", "Background" },
        { "Sonido", "Sound" },
        { "Visibilidad", "Visibility" },
        { "Monitor", "Monitor" },
        { "Tu notch", "Your notch" },
        { "Una barrita negra arriba de la pantalla con el clima y las temperaturas. Pasá el mouse y se despliega con música, capturas, calendario, notas y más.", "A small black bar at the top of the screen with the weather and temperatures. Hover over it to open music, screenshots, calendar, notes and more." },
        { "Activar el notch de escritorio", "Turn on the desktop notch" },
        { "Esquina activa: mouse abajo a la derecha = ver todas las ventanas", "Hot corner: mouse to the bottom right = see all windows" },
        { "Atajos: Ctrl+Alt+A captura un área · Ctrl+Alt+T copia texto de la pantalla · Ctrl+Alt+N abre el notch. Todo se puede cambiar en Configuración.", "Shortcuts: Ctrl+Alt+A captures an area · Ctrl+Alt+T copies text from the screen · Ctrl+Alt+N opens the notch. You can change everything in Settings." },
        { "Todo lo anterior más discos, batería, procesos y calendario.", "Everything above plus disks, battery, processes and calendar." },
        { "¡Hola! Soy Bindi y desde ahora voy a cuidar tu PC.", "Hi! I'm Bindi, and from now on I'll look after your PC." },
        { "Inicio e idioma", "Startup and language" },
        { "Panel", "Panel" },
        { "Notch", "Notch" },
        { "Cuándo se muestra", "When it shows" },
        { "En juegos", "In games" },
        { "Fondo del panel", "Panel background" },
        { "Barra chica", "Small bar" },
        { "Todos los monitores", "All monitors" },
        { "\"Todos los monitores\" pone un notch en cada pantalla a la vez. \"Donde esté el mouse\" usa uno solo que se muda al monitor donde tengas el mouse.", "\"All monitors\" puts a notch on every screen at once. \"Where the mouse is\" uses a single one that moves to the monitor with the mouse." },
        { "Abrir el notch después de", "Open the notch after" },
        { "Cuánto tiempo hay que dejar el mouse sobre la barrita para que se despliegue. Así podés mirar las temperaturas sin que se abra. 0 = se abre al instante.", "How long the mouse has to rest on the bar before it opens, so you can check temperatures without opening it. 0 = opens instantly." },
        { "Estilo de la barra de juego", "Game bar style" },
        { "Tira (FPS, CPU, GPU, RAM, red y hora)", "Strip (FPS, CPU, GPU, RAM, network and time)" },
        { "Clásico (con ping y ojos de Bindi)", "Classic (with ping and Bindi eyes)" },
        { "Tira: una franja negra con barritas de uso; la GPU se pone roja cuando está al máximo.", "Strip: a black band with usage bars; the GPU turns red when maxed out." },
        { "Copiados", "Copied" },
        { "Reproduciendo ahora", "Now playing" },
        { "Todavía no copiaste nada", "Nothing copied yet" },
        { "copiados", "copied" },
        { "se guardan hasta", "keeps up to" },
        { "Copiado", "Copied" },
        { "Copiá un texto (Ctrl+C) en cualquier programa y aparece acá. Tocá uno para volver a copiarlo.", "Copy some text (Ctrl+C) in any program and it shows up here. Tap one to copy it again." },
        { "El historial del portapapeles está apagado en Configuración → Notch.", "Clipboard history is turned off in Settings → Notch." },
        { "¿Borrar todo el historial del portapapeles?", "Delete the whole clipboard history?" },
        { "Aviso de canción nueva", "New song notification" },
        { "Cuando empieza otra canción, el notch muestra 5 segundos la carátula, el nombre y el artista, con botones para retroceder, pausar y pasar.", "When a new song starts, the notch shows the cover, title and artist for 5 seconds, with previous, pause and next buttons." },
        { "Portapapeles", "Clipboard" },
        { "Historial del portapapeles", "Clipboard history" },
        { "Guarda los textos que copiás y los muestra en la solapa Copiados del notch. Se guardan cifrados en esta PC. Lo que copian los administradores de contraseñas no se guarda.", "Saves the text you copy and shows it in the notch's Copied tab. Stored encrypted on this PC. Anything copied by password managers is not saved." },
        { "Cantidad máxima de elementos", "Maximum number of items" },
        { "Quitar silencio", "Unmute" }, { "Silenciar", "Mute" },
        { "Con las flechas ▲▼ cambiás el orden en que aparecen en el panel.", "Use the ▲▼ arrows to change the order on the panel." },
        { "Temporizador", "Timer" }, { "Pomodoro", "Pomodoro" }, { "descanso", "break" },
        // Ventanas nuevas
        { "Radar PC — Configuración", "Radar PC — Settings" }, { "Radar PC — Historial", "Radar PC — History" }, { "Última hora", "Last hour" }, { "Últimas 24 h", "Last 24 h" },
        { "Mínimo", "Min" }, { "Promedio", "Average" }, { "Máximo", "Max" },
        { "Todavía no hay datos. Radar PC guarda un punto cada 10 segundos mientras está abierto.", "No data yet. Radar PC saves a point every 10 seconds while it's open." },
        { "Uso de CPU (%)", "CPU usage (%)" }, { "Uso de GPU (%)", "GPU usage (%)" }, { "Uso de VRAM (%)", "VRAM usage (%)" }, { "Velocidad de bajada (Mbps)", "Download speed (Mbps)" },
        { "Velocidad de subida (Mbps)", "Upload speed (Mbps)" }, { "Ping (ms)", "Ping (ms)" }, { "FPS", "FPS" },
        { "Radar PC — Temporizador", "Radar PC — Timer" }, { "Temporizador y recordatorios", "Timer and reminders" }, { "¿De qué te aviso?", "What should I remind you about?" },
        { "Sacar la comida del horno", "Take the food out of the oven" }, { "Minutos", "Minutes" }, { "Iniciar", "Start" }, { "Pomodoro 25/5", "Pomodoro 25/5" },
        { "Pomodoro: 25 minutos de trabajo y 5 de descanso, una y otra vez hasta que lo canceles.", "Pomodoro: 25 minutes of work and 5 of rest, over and over until you cancel it." },
        { "Cancelar el temporizador actual", "Cancel the current timer" },
        { "¡Pomodoro terminado! Tomate 5 minutos de descanso.", "Pomodoro done! Take a 5 minute break." }, { "Terminó el descanso. ¡A seguir! (25 minutos)", "Break's over. Back to it! (25 minutes)" },
        { "{0} es parte de Windows y no conviene cerrarlo.", "{0} is part of Windows and shouldn't be closed." },
        { "¿Cerrar {0}?\n\nSi tiene algo sin guardar, se va a perder.", "Close {0}?\n\nAnything unsaved will be lost." },
        { "Bienvenido a Radar PC", "Welcome to Radar PC" }, { "Atrás", "Back" }, { "Siguiente", "Next" }, { "¡Listo!", "Done!" }, { "¡Hola! Soy Radar PC", "Hi! I'm Radar PC" },
        { "Te muestro cómo está tu PC en un panel chiquito. Primero, ¿qué querés ver?", "I show how your PC is doing in a small panel. First, what do you want to see?" },
        { "Básico", "Basic" }, { "CPU, RAM y velocidad de internet. Simple y liviano.", "CPU, RAM and internet speed. Simple and light." },
        { "Para jugar", "For gaming" }, { "CPU, GPU, temperaturas, FPS y ping. Ideal si jugás.", "CPU, GPU, temperatures, FPS and ping. Great for gaming." },
        { "Completo", "Complete" }, { "Todo lo anterior más discos, batería, programas que más consumen y calendario.", "All of the above plus disks, battery, top programs and calendar." },
        { "Elegí tus colores", "Pick your colors" }, { "Después los podés cambiar cuando quieras en Configuración → Apariencia.", "You can change them anytime in Settings → Appearance." },
        { "¿Querés ver el clima?", "Want to see the weather?" }, { "Elegí tu ciudad y Radar PC te muestra el clima de hoy y de la semana.", "Pick your city and Radar PC shows today's and this week's weather." },
        { "Elegir mi ciudad", "Choose my city" }, { "Cambiar ciudad", "Change city" }, { "Sin clima por ahora (lo podés activar después).", "No weather for now (you can turn it on later)." },
    };
}

// Bindi en caricatura (gata carey: cara oscura con mancha naranja en la frente, pecho blanco, ojos ámbar)
public static class BindiDibujo {
    static PointF P(RectangleF r, float x, float y) { return new PointF(r.X + r.Width * x, r.Y + r.Height * y); }
    static RectangleF R(RectangleF r, float x, float y, float w, float h) { return new RectangleF(r.X + r.Width * x, r.Y + r.Height * y, r.Width * w, r.Height * h); }
    public static void Dibujar(Graphics g, RectangleF r, float parpadeo = 0f, float mx = 0f, float my = 0f) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color oscuro = Color.FromArgb(46, 36, 31), oscuro2 = Color.FromArgb(70, 52, 42), naranja = Color.FromArgb(226, 140, 58), crema = Color.FromArgb(250, 246, 240), rosa = Color.FromArgb(240, 150, 160);
        float s = r.Width;
        using (var lin = new Pen(Color.FromArgb(30, 22, 18), s < 60 ? s * 0.024f : Math.Max(1.5f, s * 0.018f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) {
            // Cuerpo con pecho blanco
            var cuerpo = R(r, 0.16f, 0.62f, 0.68f, 0.38f);
            using (var b = new SolidBrush(oscuro2)) g.FillEllipse(b, cuerpo);
            using (var b = new SolidBrush(crema)) g.FillEllipse(b, R(r, 0.30f, 0.64f, 0.40f, 0.34f));
            using (var b = new SolidBrush(naranja)) g.FillEllipse(b, R(r, 0.66f, 0.72f, 0.14f, 0.18f));
            g.DrawEllipse(lin, cuerpo);
            // Orejas
            foreach (var lado in new[] { -1, 1 }) {
                float cx = 0.5f + lado * 0.27f;
                var oreja = new[] { P(r, cx - lado * 0.13f, 0.30f), P(r, cx + lado * 0.07f, 0.04f), P(r, cx + lado * 0.14f, 0.36f) };
                using (var b = new SolidBrush(oscuro)) g.FillPolygon(b, oreja);
                g.DrawPolygon(lin, oreja);
                var dentro = new[] { P(r, cx - lado * 0.06f, 0.29f), P(r, cx + lado * 0.06f, 0.12f), P(r, cx + lado * 0.09f, 0.32f) };
                using (var b = new SolidBrush(rosa)) g.FillPolygon(b, dentro);
            }
            // Cabeza
            var cab = R(r, 0.14f, 0.16f, 0.72f, 0.60f);
            using (var gp = new GraphicsPath()) {
                gp.AddEllipse(cab);
                using (var b = new SolidBrush(oscuro)) g.FillPath(b, gp);
                var c = g.Clip; g.SetClip(gp);
                // Mancha naranja en la frente (a la izquierda del centro) y en la mejilla derecha
                using (var m = new GraphicsPath()) {
                    m.AddBezier(P(r, 0.44f, 0.14f), P(r, 0.52f, 0.20f), P(r, 0.52f, 0.36f), P(r, 0.50f, 0.50f));
                    m.AddBezier(P(r, 0.50f, 0.50f), P(r, 0.44f, 0.44f), P(r, 0.38f, 0.30f), P(r, 0.44f, 0.14f));
                    using (var b = new SolidBrush(naranja)) g.FillPath(b, m);
                }
                using (var b = new SolidBrush(naranja)) g.FillEllipse(b, R(r, 0.60f, 0.48f, 0.30f, 0.30f));
                using (var b = new SolidBrush(Color.FromArgb(150, 168, 96, 40))) g.FillEllipse(b, R(r, 0.08f, 0.50f, 0.22f, 0.22f));
                // Hocico blanco
                using (var b = new SolidBrush(crema)) g.FillEllipse(b, R(r, 0.36f, 0.54f, 0.28f, 0.22f));
                g.Clip = c;
                g.DrawPath(lin, gp);
            }
            // Ojos grandes ámbar
            foreach (var lado in new[] { -1, 1 }) {
                var ojo = R(r, 0.5f + lado * 0.165f - 0.09f, 0.36f, 0.18f, 0.18f * (1 - parpadeo * 0.9f) + 0.001f);
                ojo.Y += r.Height * 0.09f * parpadeo;
                using (var b = new LinearGradientBrush(ojo, Color.FromArgb(222, 205, 92), Color.FromArgb(150, 160, 60), 90f)) g.FillEllipse(b, ojo);
                if (parpadeo < 0.5f) {
                    using (var b = new SolidBrush(Color.FromArgb(20, 16, 14))) g.FillEllipse(b, R(r, 0.5f + lado * 0.165f - 0.035f + mx * 0.042f, 0.38f + my * 0.026f, 0.07f, 0.14f));
                    using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, R(r, 0.5f + lado * 0.165f - 0.005f + mx * 0.042f, 0.39f + my * 0.026f, 0.035f, 0.035f));
                }
                using (var p = new Pen(Color.FromArgb(20, 16, 14), s < 60 ? s * 0.02f : Math.Max(1.2f, s * 0.014f))) g.DrawEllipse(p, ojo);
            }
            // Nariz y boca
            var nariz = new[] { P(r, 0.465f, 0.585f), P(r, 0.535f, 0.585f), P(r, 0.5f, 0.625f) };
            using (var b = new SolidBrush(rosa)) g.FillPolygon(b, nariz);
            using (var p = new Pen(Color.FromArgb(60, 40, 35), s < 60 ? s * 0.018f : Math.Max(1.2f, s * 0.013f)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) {
                g.DrawLine(p, P(r, 0.5f, 0.625f), P(r, 0.5f, 0.66f));
                g.DrawArc(p, R(r, 0.44f, 0.63f, 0.06f, 0.05f), 0, 160);
                g.DrawArc(p, R(r, 0.50f, 0.63f, 0.06f, 0.05f), 20, 160);
            }
            // Bigotes
            using (var p = new Pen(Color.FromArgb(200, 255, 255, 255), s < 60 ? s * 0.012f : Math.Max(1f, s * 0.008f)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) {
                foreach (var lado in new[] { -1, 1 }) for (int i = 0; i < 3; i++) {
                    float y0 = 0.62f + i * 0.03f;
                    g.DrawLine(p, P(r, 0.5f + lado * 0.12f, y0), P(r, 0.5f + lado * 0.36f, y0 - 0.04f + i * 0.04f));
                }
            }
            // Cachetes rosados
            using (var b = new SolidBrush(Color.FromArgb(70, 255, 140, 160))) { g.FillEllipse(b, R(r, 0.24f, 0.56f, 0.10f, 0.06f)); g.FillEllipse(b, R(r, 0.66f, 0.56f, 0.10f, 0.06f)); }
        }
    }
}

// Control con Bindi que parpadea cada tanto
public class BindiCaricatura : Control {
    float parp = 0; int fase = -1; System.Windows.Forms.Timer t; Random rnd = new Random(); DateTime prox;
    public BindiCaricatura() {
        SetStyle(System.Windows.Forms.ControlStyles.AllPaintingInWmPaint | System.Windows.Forms.ControlStyles.OptimizedDoubleBuffer | System.Windows.Forms.ControlStyles.UserPaint | System.Windows.Forms.ControlStyles.SupportsTransparentBackColor, true);
        prox = DateTime.UtcNow.AddSeconds(1.5);
        t = new System.Windows.Forms.Timer { Interval = 30 };
        t.Tick += (s, e) => {
            if (fase < 0) { if (DateTime.UtcNow > prox) fase = 0; else return; }
            fase++; parp = fase <= 4 ? fase / 4f : Math.Max(0, (8 - fase) / 4f);
            if (fase >= 8) { fase = -1; parp = 0; prox = DateTime.UtcNow.AddSeconds(2.5 + rnd.NextDouble() * 3); }
            Invalidate();
        };
        t.Start();
    }
    protected override void OnPaint(System.Windows.Forms.PaintEventArgs e) {
        using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
        float lado = Math.Min(Width, Height);
        BindiDibujo.Dibujar(e.Graphics, new RectangleF((Width - lado) / 2f, Height - lado, lado, lado), parp);
    }
    protected override void Dispose(bool d) { if (d && t != null) { t.Stop(); t.Dispose(); } base.Dispose(d); }
}

// Globo de diálogo (como en las historietas) con la colita apuntando a la izquierda
public class Burbuja : Control {
    public Burbuja() { SetStyle(System.Windows.Forms.ControlStyles.AllPaintingInWmPaint | System.Windows.Forms.ControlStyles.OptimizedDoubleBuffer | System.Windows.Forms.ControlStyles.UserPaint | System.Windows.Forms.ControlStyles.ResizeRedraw, true); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnPaint(System.Windows.Forms.PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
        float cola = 12, rad = 14;
        var r = new RectangleF(cola, 1, Width - cola - 2, Height - 3);
        using (var p = new GraphicsPath()) {
            p.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
            p.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
            p.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
            p.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
            // colita hacia Bindi
            p.AddLine(r.X, r.Bottom - rad - 4, 0, r.Bottom - 6);
            p.AddLine(0, r.Bottom - 6, r.X, r.Bottom - rad - 16);
            p.CloseFigure();
            using (var b = new SolidBrush(Color.FromArgb(250, 248, 244))) g.FillPath(b, p);
        }
        using (var f = new Font("Segoe UI Semibold", 10f)) using (var b = new SolidBrush(Color.FromArgb(40, 34, 30))) using (var sf = new StringFormat { LineAlignment = StringAlignment.Center })
            g.DrawString(Text, f, b, new RectangleF(r.X + 12, r.Y + 4, r.Width - 22, r.Height - 8), sf);
    }
}
