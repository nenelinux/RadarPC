// Radar PC — recordatorios y eventos de Google Calendar (por su dirección secreta en formato iCal)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// ============================================================ Recordatorios (se guardan en la configuración)
public static class Recordatorios {
    public class Item { public DateTime Cuando; public string Texto; }
    static readonly CultureInfo inv = CultureInfo.InvariantCulture;
    public static List<Item> Lista(Config cfg) {
        var l = new List<Item>();
        foreach (var s in cfg.Lista("recordatorios")) {
            int i = s.IndexOf('|'); if (i < 0) continue;
            DateTime d; if (DateTime.TryParseExact(s.Substring(0, i), "yyyy-MM-ddTHH:mm", inv, DateTimeStyles.None, out d)) l.Add(new Item { Cuando = d, Texto = s.Substring(i + 1) });
        }
        return l.OrderBy(x => x.Cuando).ToList();
    }
    static void Guardar(Config cfg, List<Item> l) {
        cfg.SetVarios(new Dictionary<string, object> { { "recordatorios", l.OrderBy(x => x.Cuando).Select(x => (object)(x.Cuando.ToString("yyyy-MM-ddTHH:mm", inv) + "|" + x.Texto.Replace("\n", " "))).ToArray() } });
    }
    public static void Agregar(Config cfg, DateTime cuando, string texto) { var l = Lista(cfg); l.Add(new Item { Cuando = cuando, Texto = texto }); Guardar(cfg, l); }
    public static void Borrar(Config cfg, Item it) { var l = Lista(cfg); l.RemoveAll(x => x.Cuando == it.Cuando && x.Texto == it.Texto); Guardar(cfg, l); }
    // Devuelve los que ya llegaron (y los saca de la lista)
    public static List<Item> Vencidos(Config cfg) {
        var l = Lista(cfg); var ya = l.Where(x => x.Cuando <= DateTime.Now).ToList();
        if (ya.Count > 0) { l.RemoveAll(x => x.Cuando <= DateTime.Now); Guardar(cfg, l); }
        return ya;
    }
}

// ============================================================ Google Calendar (solo lectura, sin iniciar sesión)
public static class GoogleCal {
    public class Evento { public DateTime Inicio; public bool TodoElDia; public string Titulo; }
    public static volatile List<Evento> Eventos = new List<Evento>();
    public static volatile string Error = "";
    static string urlAnt = ""; static DateTime proximo = DateTime.MinValue; static bool leyendo;
    public static void Revisar(string url) {
        url = (url ?? "").Trim();
        if (url == "") { Eventos = new List<Evento>(); Error = ""; urlAnt = ""; return; }
        if (url == urlAnt && DateTime.UtcNow < proximo) return;
        if (leyendo) return;
        urlAnt = url; proximo = DateTime.UtcNow.AddMinutes(15); leyendo = true;
        ThreadPool.QueueUserWorkItem(_ => {
            try {
                using (var wc = new WebClientCorto(8000)) {
                    string u = url.Replace("webcal://", "https://");
                    Eventos = Leer(wc.DownloadString(u)); Error = "";
                }
            } catch (Exception e) { Error = e.Message; proximo = DateTime.UtcNow.AddMinutes(2); Log.Error("google calendar: " + e.Message); }
            finally { leyendo = false; }
        });
    }
    static List<Evento> Leer(string ics) {
        var l = new List<Evento>();
        // Las líneas largas vienen partidas: una línea que empieza con espacio continúa la anterior
        ics = Regex.Replace(ics.Replace("\r\n", "\n"), "\n[ \t]", "");
        DateTime desde = DateTime.Today.AddDays(-40), hasta = DateTime.Today.AddDays(400);
        foreach (Match m in Regex.Matches(ics, "BEGIN:VEVENT(.*?)END:VEVENT", RegexOptions.Singleline)) {
            string b = m.Groups[1].Value;
            var mi = Regex.Match(b, @"\nDTSTART([^:\n]*):([0-9TZ]+)");
            var ms = Regex.Match(b, @"\nSUMMARY[^:\n]*:([^\n]*)");
            if (!mi.Success) continue;
            string val = mi.Groups[2].Value; bool todo = val.Length == 8;
            DateTime d;
            if (todo) { if (!DateTime.TryParseExact(val, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) continue; }
            else {
                bool utc = val.EndsWith("Z");
                if (!DateTime.TryParseExact(val.TrimEnd('Z'), "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) continue;
                if (utc) d = DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime();
            }
            string tit = ms.Success ? ms.Groups[1].Value.Replace("\\,", ",").Replace("\\;", ";").Replace("\\n", " ").Trim() : "(sin título)";
            // Eventos que se repiten cada semana, mes o año: se agregan las próximas fechas
            var rr = Regex.Match(b, @"\nRRULE:([^\n]*)");
            var fechas = new List<DateTime> { d };
            if (rr.Success) {
                string r = rr.Groups[1].Value;
                string f = Regex.Match(r, "FREQ=([A-Z]+)").Groups[1].Value;
                int intervalo = 1; var mI = Regex.Match(r, @"INTERVAL=(\d+)"); if (mI.Success) intervalo = int.Parse(mI.Groups[1].Value);
                int veces = 400; var mC = Regex.Match(r, @"COUNT=(\d+)"); if (mC.Success) veces = int.Parse(mC.Groups[1].Value);
                DateTime fin = hasta; var mU = Regex.Match(r, @"UNTIL=(\d{8})"); if (mU.Success) DateTime.TryParseExact(mU.Groups[1].Value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fin);
                var x = d;
                for (int i = 1; i < veces && i < 800; i++) {
                    x = f == "DAILY" ? x.AddDays(intervalo) : f == "WEEKLY" ? x.AddDays(7 * intervalo) : f == "MONTHLY" ? x.AddMonths(intervalo) : f == "YEARLY" ? x.AddYears(intervalo) : DateTime.MaxValue;
                    if (x == DateTime.MaxValue || x > fin || x > hasta) break;
                    fechas.Add(x);
                }
            }
            foreach (var fe in fechas) if (fe >= desde && fe <= hasta) l.Add(new Evento { Inicio = fe, TodoElDia = todo, Titulo = tit });
        }
        return l.OrderBy(x => x.Inicio).ToList();
    }
    // Con la cuenta de Google conectada se usan sus eventos; si no, los de la dirección secreta
    public static IEnumerable<Evento> Del(DateTime dia) { return (GoogleApi.Conectado ? GoogleApi.Eventos : Eventos).Where(e => e.Inicio.Date == dia.Date); }
}

// ============================================================ Ventanita para crear un recordatorio
public class NuevoRecordatorio : Form {
    public NuevoRecordatorio(Config cfg, DateTime dia, Action listo) {
        Color cF = Color.FromArgb(12, 12, 14), cP = Color.FromArgb(28, 28, 32), cG = Color.FromArgb(160, 164, 172);
        Text = Idioma.T("Nuevo recordatorio"); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; TopMost = true;
        ClientSize = new Size(440, 300); BackColor = cF; ForeColor = Color.White; Font = new Font("Segoe UI", 10f); AutoScaleMode = AutoScaleMode.Dpi;
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        Controls.Add(new Label { Text = Idioma.T("Nuevo recordatorio"), Font = new Font("Segoe UI Semibold", 15f), AutoSize = true, Location = new Point(20, 14) });
        Controls.Add(new Label { Text = Idioma.T("¿De qué te aviso?"), ForeColor = cG, AutoSize = true, Location = new Point(22, 58) });
        var tb = new TextBox { Location = new Point(22, 80), Width = 396, BackColor = cP, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(tb);
        Controls.Add(new Label { Text = Idioma.T("Día y hora"), ForeColor = cG, AutoSize = true, Location = new Point(22, 118) });
        DateTime ini = dia.Date == DateTime.Today ? DateTime.Now.AddMinutes(30) : dia.Date.AddHours(9);
        ini = new DateTime(ini.Year, ini.Month, ini.Day, ini.Hour, ini.Minute / 5 * 5, 0);
        var fd = new DateTimePicker { Format = DateTimePickerFormat.Long, Location = new Point(22, 140), Width = 250, Value = ini.Date };
        var fh = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Location = new Point(282, 140), Width = 136, Value = ini };
        Controls.Add(fd); Controls.Add(fh);
        int x = 22;
        foreach (var p in new[] { new { T = "En 10 min", M = 10 }, new { T = "En 1 hora", M = 60 }, new { T = "Mañana 9:00", M = -1 } }) {
            var pp = p;
            var b = new BotonBonito { Text = Idioma.T(p.T), Size = new Size(124, 32), Location = new Point(x, 182), Color1 = cP, Color2 = cP, SinBrillo = true, Contorno = Color.FromArgb(60, 62, 70), ForeColor = Color.White };
            b.Click += (s, e) => { var v = pp.M > 0 ? DateTime.Now.AddMinutes(pp.M) : DateTime.Today.AddDays(1).AddHours(9); fd.Value = v.Date; fh.Value = v; };
            Controls.Add(b); x += 136;
        }
        var ok = new BotonBonito { Text = Idioma.T("Guardar"), Size = new Size(130, 40), Location = new Point(288, 242), Color1 = ColorTranslator.FromHtml("#2FA8E8"), Color2 = ColorTranslator.FromHtml("#7C6CFF") };
        Action guardar = () => {
            string t = tb.Text.Trim(); if (t == "") { tb.Focus(); return; }
            var cuando = fd.Value.Date.AddHours(fh.Value.Hour).AddMinutes(fh.Value.Minute);
            Recordatorios.Agregar(cfg, cuando, t); if (listo != null) listo(); Close();
        };
        ok.Click += (s, e) => guardar();
        Controls.Add(ok);
        tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { guardar(); e.SuppressKeyPress = true; } };
        Shown += (s, e) => tb.Focus();
    }
}

// ============================================================ Notas (con recordatorio opcional)
public static class Notas {
    public class Nota { public string Id; public DateTime Creada; public DateTime? Recordar; public int Color; public string Texto; }
    static readonly CultureInfo inv = CultureInfo.InvariantCulture;
    public static readonly Color[] Colores = { Color.FromArgb(255, 214, 102), Color.FromArgb(129, 199, 255), Color.FromArgb(140, 225, 160), Color.FromArgb(255, 150, 170), Color.FromArgb(190, 160, 255) };
    public static List<Nota> Lista(Config cfg) {
        var l = new List<Nota>();
        foreach (var s in cfg.Lista("notas")) {
            var p = s.Split('|'); if (p.Length < 5) continue;
            try {
                DateTime c; DateTime.TryParseExact(p[1], "yyyy-MM-ddTHH:mm", inv, DateTimeStyles.None, out c);
                DateTime r; DateTime? rec = DateTime.TryParseExact(p[2], "yyyy-MM-ddTHH:mm", inv, DateTimeStyles.None, out r) ? (DateTime?)r : null;
                l.Add(new Nota { Id = p[0], Creada = c, Recordar = rec, Color = int.Parse(p[3]), Texto = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(p[4])) });
            } catch { }
        }
        return l.OrderByDescending(x => x.Creada).ToList();
    }
    static void Guardar(Config cfg, List<Nota> l) {
        cfg.SetVarios(new Dictionary<string, object> { { "notas", l.Select(n => (object)(n.Id + "|" + n.Creada.ToString("yyyy-MM-ddTHH:mm", inv) + "|" + (n.Recordar.HasValue ? n.Recordar.Value.ToString("yyyy-MM-ddTHH:mm", inv) : "") + "|" + n.Color + "|" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(n.Texto ?? "")))).ToArray() } });
    }
    public static void Poner(Config cfg, Nota n) {
        var l = Lista(cfg); var vieja = l.FirstOrDefault(x => x.Id == n.Id);
        // Si tenía recordatorio, se saca el anterior antes de poner el nuevo
        if (vieja != null && vieja.Recordar.HasValue) foreach (var r in Recordatorios.Lista(cfg).Where(r => r.Cuando == vieja.Recordar.Value && r.Texto == TextoRecordatorio(vieja))) Recordatorios.Borrar(cfg, r);
        l.RemoveAll(x => x.Id == n.Id); l.Add(n); Guardar(cfg, l);
        if (n.Recordar.HasValue && n.Recordar.Value > DateTime.Now) Recordatorios.Agregar(cfg, n.Recordar.Value, TextoRecordatorio(n));
    }
    public static void Borrar(Config cfg, Nota n) {
        if (n.Recordar.HasValue) foreach (var r in Recordatorios.Lista(cfg).Where(r => r.Cuando == n.Recordar.Value && r.Texto == TextoRecordatorio(n))) Recordatorios.Borrar(cfg, r);
        var l = Lista(cfg); l.RemoveAll(x => x.Id == n.Id); Guardar(cfg, l);
    }
    public static string TextoRecordatorio(Nota n) {
        string t = (n.Texto ?? "").Trim().Split('\n')[0].Trim(); if (t.Length > 80) t = t.Substring(0, 80) + "…";
        return "📝 " + t;
    }
}

// Ventana para escribir o editar una nota
public class NotaVentana : Form {
    static readonly Random azar = new Random();
    public NotaVentana(Config cfg, Notas.Nota nota, Action listo) {
        bool nueva = nota == null;
        if (nueva) {
            // Color al azar, distinto al de la última nota (no hace falta elegirlo)
            var ultima = Notas.Lista(cfg).FirstOrDefault();
            var opciones = Enumerable.Range(0, Notas.Colores.Length).Where(i => ultima == null || i != ultima.Color).ToArray();
            nota = new Notas.Nota { Id = Guid.NewGuid().ToString("N").Substring(0, 10), Creada = DateTime.Now, Color = opciones[azar.Next(opciones.Length)], Texto = "" };
        }
        Color cF = Color.FromArgb(12, 12, 14), cP = Color.FromArgb(28, 28, 32), cG = Color.FromArgb(160, 164, 172);
        Text = Idioma.T(nueva ? "Nueva nota" : "Editar nota"); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; TopMost = true;
        ClientSize = new Size(480, 430); BackColor = cF; ForeColor = Color.White; Font = new Font("Segoe UI", 10f); AutoScaleMode = AutoScaleMode.Dpi;
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        int color = nota.Color;
        var tb = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Location = new Point(20, 54), Size = new Size(440, 190), Text = (nota.Texto ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"),
                               BackColor = cP, ForeColor = Color.White, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 11.5f), AcceptsReturn = true };
        var tira = new Panel { Location = new Point(20, 44), Size = new Size(440, 6), BackColor = Notas.Colores[color] };
        Controls.Add(new Label { Text = Idioma.T(nueva ? "Nueva nota" : "Editar nota"), Font = new Font("Segoe UI Semibold", 14f), AutoSize = true, Location = new Point(18, 8) });
        Controls.Add(tira); Controls.Add(tb);
        // Colores
        int x = 20;
        for (int i = 0; i < Notas.Colores.Length; i++) {
            int ii = i;
            var p = new Panel { Size = new Size(26, 26), Location = new Point(x, 254), Cursor = Cursors.Hand, BackColor = cF };
            p.Paint += (s, e) => { e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; using (var b = new SolidBrush(Notas.Colores[ii])) e.Graphics.FillEllipse(b, 3, 3, 20, 20); if (ii == color) using (var pn = new Pen(Color.White, 2)) e.Graphics.DrawEllipse(pn, 1, 1, 24, 24); };
            p.Click += (s, e) => { color = ii; tira.BackColor = Notas.Colores[ii]; foreach (Control c in Controls) if (c is Panel && c.Size.Width == 26) c.Invalidate(); };
            Controls.Add(p); x += 32;
        }
        // Recordatorio opcional
        var chk = new CheckBox { Text = Idioma.T("Recordarme"), AutoSize = true, Location = new Point(20, 296), Checked = nota.Recordar.HasValue, ForeColor = Color.White };
        DateTime ini = nota.Recordar ?? DateTime.Now.AddHours(1); ini = new DateTime(ini.Year, ini.Month, ini.Day, ini.Hour, ini.Minute / 5 * 5, 0);
        var fd = new DateTimePicker { Format = DateTimePickerFormat.Short, Location = new Point(140, 292), Width = 150, Value = ini.Date, Enabled = chk.Checked };
        var fh = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Location = new Point(300, 292), Width = 100, Value = ini, Enabled = chk.Checked };
        chk.CheckedChanged += (s, e) => { fd.Enabled = fh.Enabled = chk.Checked; };
        Controls.Add(chk); Controls.Add(fd); Controls.Add(fh);
        Controls.Add(new Label { Text = Idioma.T("Te aviso con sonido y notificación a esa hora."), ForeColor = cG, AutoSize = true, Location = new Point(20, 326) });
        var ok = new BotonBonito { Text = Idioma.T("Guardar"), Size = new Size(130, 40), Location = new Point(330, 372), Color1 = ColorTranslator.FromHtml("#2FA8E8"), Color2 = ColorTranslator.FromHtml("#7C6CFF") };
        ok.Click += (s, e) => {
            if (tb.Text.Trim() == "") { tb.Focus(); return; }
            nota.Texto = tb.Text.Replace("\r\n", "\n").Trim(); nota.Color = color;
            nota.Recordar = chk.Checked ? (DateTime?)fd.Value.Date.AddHours(fh.Value.Hour).AddMinutes(fh.Value.Minute) : null;
            Notas.Poner(cfg, nota); if (listo != null) listo(); Close();
        };
        Controls.Add(ok);
        if (!nueva) {
            var borrar = new BotonBonito { Text = Idioma.T("Borrar"), Size = new Size(110, 40), Location = new Point(20, 372), Color1 = cP, Color2 = cP, SinBrillo = true, Contorno = Color.FromArgb(90, 50, 50), ForeColor = Color.FromArgb(255, 120, 120) };
            borrar.Click += (s, e) => { Notas.Borrar(cfg, nota); if (listo != null) listo(); Close(); };
            Controls.Add(borrar);
        }
        Shown += (s, e) => { tb.Focus(); tb.SelectionStart = tb.Text.Length; };
    }
}


// ============================================================ Crear un evento en Google Calendar o una tarea en Google Tasks
public class NuevoGoogle : Form {
    public NuevoGoogle(bool esTarea, DateTime dia) {
        Color cF = Color.FromArgb(12, 12, 14), cP = Color.FromArgb(28, 28, 32), cG = Color.FromArgb(160, 164, 172);
        string tit = Idioma.T(esTarea ? "Nueva tarea de Google" : "Nuevo evento en Google Calendar");
        Text = tit; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; TopMost = true;
        ClientSize = new Size(460, esTarea ? 250 : 300); BackColor = cF; ForeColor = Color.White; Font = new Font("Segoe UI", 10f); AutoScaleMode = AutoScaleMode.Dpi;
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        Controls.Add(new Label { Text = tit, Font = new Font("Segoe UI Semibold", 14f), AutoSize = true, Location = new Point(18, 12) });
        Controls.Add(new Label { Text = Idioma.T(esTarea ? "Tarea" : "Título"), ForeColor = cG, AutoSize = true, Location = new Point(20, 54) });
        var tb = new TextBox { Location = new Point(20, 76), Width = 420, BackColor = cP, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(tb);
        var chk = new CheckBox { Text = Idioma.T(esTarea ? "Con fecha" : "Todo el día"), AutoSize = true, Location = new Point(20, 118), ForeColor = Color.White, Checked = esTarea && dia.Date != DateTime.Today ? true : false };
        var fd = new DateTimePicker { Format = DateTimePickerFormat.Short, Location = new Point(130, 114), Width = 140, Value = dia.Date };
        DateTime h0 = DateTime.Now.AddHours(1); h0 = new DateTime(h0.Year, h0.Month, h0.Day, h0.Hour, 0, 0);
        var fh = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Location = new Point(280, 114), Width = 80, Value = h0 };
        var dur = new ComboBonito { Location = new Point(20, 156), Width = 200, Fondo = cP, Borde = Color.FromArgb(60, 62, 70), Texto = Color.White };
        foreach (var x in new[] { "30 min", "1 hora", "1 h 30 min", "2 horas", "3 horas" }) dur.Items.Add(Idioma.T(x)); dur.SelectedIndex = 1;
        int[] mins = { 30, 60, 90, 120, 180 };
        Controls.Add(chk); Controls.Add(fd);
        if (!esTarea) { Controls.Add(fh); Controls.Add(dur); chk.CheckedChanged += (s, e) => { fh.Enabled = dur.Enabled = !chk.Checked; }; }
        else { fd.Enabled = chk.Checked; chk.CheckedChanged += (s, e) => fd.Enabled = chk.Checked; }
        var estado = new Label { ForeColor = cG, AutoSize = true, Location = new Point(20, esTarea ? 162 : 204) }; Controls.Add(estado);
        var ok = new BotonBonito { Text = Idioma.T("Crear"), Size = new Size(130, 40), Location = new Point(310, esTarea ? 196 : 246), Color1 = ColorTranslator.FromHtml("#2FA8E8"), Color2 = ColorTranslator.FromHtml("#7C6CFF") };
        Action crear = () => {
            string t = tb.Text.Trim(); if (t == "") { tb.Focus(); return; }
            ok.Enabled = false; estado.Text = Idioma.T("Guardando en Google…");
            Action<string> fin = err => BeginInvoke((Action)(() => { if (err == null) Close(); else { ok.Enabled = true; estado.ForeColor = Color.FromArgb(255, 120, 120); estado.Text = err.Length > 70 ? err.Substring(0, 70) + "…" : err; } }));
            if (esTarea) GoogleApi.CrearTarea(t, chk.Checked ? (DateTime?)fd.Value.Date : null, fin);
            else GoogleApi.CrearEvento(t, chk.Checked ? fd.Value.Date : fd.Value.Date.AddHours(fh.Value.Hour).AddMinutes(fh.Value.Minute), mins[Math.Max(0, dur.SelectedIndex)], chk.Checked, fin);
        };
        ok.Click += (s, e) => crear(); Controls.Add(ok);
        tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { crear(); e.SuppressKeyPress = true; } };
        Shown += (s, e) => tb.Focus();
    }
}
