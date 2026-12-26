// Radar PC — Buscador de archivos (tipo Spotlight): se abre con Ctrl+Alt+F, escribís y muestra archivos para abrir.
// Busca por nombre en tus carpetas principales (Escritorio, Documentos, Descargas, Imágenes, Videos, Música) y OneDrive.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

public class BuscadorArchivos : Form {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    static BuscadorArchivos abierta;
    DateTime abiertaEn;
    public static void Abrir() {
        try {
            if (abierta == null || abierta.IsDisposed) abierta = new BuscadorArchivos();
            var b = abierta; b.abiertaEn = DateTime.UtcNow;
            if (!b.Visible) b.Show();
            b.TopMost = true;
            // Activar de forma diferida: si se abre desde el menú de la bandeja, el menú todavía se está
            // cerrando y la ventana no se activa (se ve negra y no recibe teclado). Esto lo corrige.
            b.BeginInvoke((Action)(() => {
                try { b.abiertaEn = DateTime.UtcNow; b.Activate(); SetForegroundWindow(b.Handle); b.caja.Focus(); b.caja.SelectAll(); b.Invalidate(true); } catch { }
            }));
        } catch (Exception e) { Log.Error("buscador: " + e.Message); }
    }

    TextBox caja; FlowLayoutPanel lista; Label estado;
    System.Windows.Forms.Timer debounce; Thread hilo; volatile int gen;
    static readonly Color cFondo = Color.FromArgb(28, 28, 32), cTxt = Color.White, cGris = Color.FromArgb(150, 155, 165);

    BuscadorArchivos() {
        Text = "Buscar archivos"; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true;
        BackColor = cFondo; ForeColor = cTxt; Font = new Font("Segoe UI", 11f);
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(640, 460); Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (int)(wa.Height * 0.16));
        HandleCreated += (s, e) => { try { Dwm.Estilo(Handle, true, "mica", true); } catch { } };

        var barra = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = cFondo };
        var lupa = new Label { Text = "\uD83D\uDD0D", Font = new Font("Segoe UI Symbol", 16f), ForeColor = cGris, AutoSize = false, Size = new Size(40, 44), Location = new Point(12, 10), TextAlign = ContentAlignment.MiddleCenter };
        caja = new TextBox { BorderStyle = BorderStyle.None, BackColor = cFondo, ForeColor = cTxt, Font = new Font("Segoe UI", 16f), Location = new Point(54, 18), Width = 560 };
        barra.Controls.Add(lupa); barra.Controls.Add(caja);
        var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(55, 55, 60) };
        lista = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = cFondo, Padding = new Padding(8) };
        estado = new Label { Dock = DockStyle.Bottom, Height = 24, ForeColor = cGris, TextAlign = ContentAlignment.MiddleCenter, Text = "Escribí para buscar en tus carpetas" };
        Controls.Add(lista); Controls.Add(estado); Controls.Add(sep); Controls.Add(barra);

        debounce = new System.Windows.Forms.Timer { Interval = 250 };
        debounce.Tick += (s, e) => { debounce.Stop(); Buscar(caja.Text.Trim()); };
        caja.TextChanged += (s, e) => { debounce.Stop(); debounce.Start(); };
        caja.KeyDown += (s, e) => {
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.KeyCode == Keys.Enter) { var p = lista.Controls.Count > 0 ? lista.Controls[0] : null; if (p != null && p.Tag is string) AbrirArchivo((string)p.Tag); }
        };
        KeyPreview = true;
        Deactivate += (s, e) => { if ((DateTime.UtcNow - abiertaEn).TotalMilliseconds > 400) Hide(); };   // al perder el foco se oculta (como Spotlight), pero no apenas se abre
    }

    void Buscar(string q) {
        int g = ++gen; lista.Controls.Clear();
        if (q.Length < 2) { estado.Text = "Escribí al menos 2 letras"; return; }
        estado.Text = "Buscando…";
        hilo = new Thread(() => {
            var res = new List<string>();
            foreach (var raiz in Carpetas()) {
                if (g != gen) return;
                BuscarEn(raiz, q.ToLowerInvariant(), res, g, 0);
                if (res.Count >= 80) break;
            }
            if (g != gen) return;
            try { BeginInvoke((Action)(() => Mostrar(res, g))); } catch { }
        }) { IsBackground = true };
        hilo.Start();
    }
    void BuscarEn(string dir, string q, List<string> res, int g, int prof) {
        if (g != gen || res.Count >= 80 || prof > 6) return;
        try {
            foreach (var f in Directory.EnumerateFiles(dir)) {
                if (g != gen || res.Count >= 80) return;
                if (Path.GetFileName(f).ToLowerInvariant().Contains(q)) res.Add(f);
            }
        } catch { }
        try {
            foreach (var sub in Directory.EnumerateDirectories(dir)) {
                if (g != gen || res.Count >= 80) return;
                var n = Path.GetFileName(sub);
                if (n.StartsWith(".") || n.Equals("node_modules", StringComparison.OrdinalIgnoreCase) || n.Equals("AppData", StringComparison.OrdinalIgnoreCase)) continue;
                BuscarEn(sub, q, res, g, prof + 1);
            }
        } catch { }
    }
    static IEnumerable<string> Carpetas() {
        var l = new List<string>();
        foreach (var sf in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic })
            try { var p = Environment.GetFolderPath(sf); if (Directory.Exists(p) && !l.Contains(p)) l.Add(p); } catch { }
        try { var dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); if (Directory.Exists(dl)) l.Add(dl); } catch { }
        try { foreach (var od in Directory.EnumerateDirectories(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive*")) if (Directory.Exists(od)) l.Add(od); } catch { }
        // Otras unidades fijas (D:, E:, …): se busca en su raíz; C: se deja a las carpetas del usuario para que sea rápido
        try { string sys = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)); foreach (var d in DriveInfo.GetDrives()) { try { if (d.DriveType == DriveType.Fixed && d.IsReady && !string.Equals(d.RootDirectory.FullName, sys, StringComparison.OrdinalIgnoreCase)) l.Add(d.RootDirectory.FullName); } catch { } } } catch { }
        return l;
    }
    // Búsqueda reutilizable (la usa también la solapa Inicio del notch). Corre en segundo plano; cancela comparando gen.
    public static void BuscarAsync(string q, int g, Func<int> genActual, Action<List<string>> listo) {
        var hilo = new Thread(() => {
            var res = new List<string>();
            if (q != null && q.Trim().Length >= 2) {
                string ql = q.Trim().ToLowerInvariant();
                foreach (var raiz in Carpetas()) { if (g != genActual()) return; BuscarEnEst(raiz, ql, res, g, genActual, 0); if (res.Count >= 80) break; }
            }
            if (g != genActual()) return;
            listo(res);
        }) { IsBackground = true };
        hilo.Start();
    }
    static void BuscarEnEst(string dir, string q, List<string> res, int g, Func<int> genActual, int prof) {
        if (g != genActual() || res.Count >= 80 || prof > 6) return;
        try { foreach (var f in Directory.EnumerateFiles(dir)) { if (g != genActual() || res.Count >= 80) return; if (Path.GetFileName(f).ToLowerInvariant().Contains(q)) res.Add(f); } } catch { }
        try { foreach (var sub in Directory.EnumerateDirectories(dir)) { if (g != genActual() || res.Count >= 80) return; var n = Path.GetFileName(sub); if (n.StartsWith(".") || n.Equals("node_modules", StringComparison.OrdinalIgnoreCase) || n.Equals("AppData", StringComparison.OrdinalIgnoreCase) || n.Equals("Windows", StringComparison.OrdinalIgnoreCase) || n.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase)) continue; BuscarEnEst(sub, q, res, g, genActual, prof + 1); } } catch { }
    }
    void Mostrar(List<string> res, int g) {
        if (g != gen) return;
        lista.Controls.Clear();
        estado.Text = res.Count == 0 ? "No se encontraron archivos" : res.Count + (res.Count >= 80 ? "+ resultados" : " resultados");
        foreach (var f in res.OrderBy(x => Path.GetFileName(x), StringComparer.CurrentCultureIgnoreCase).Take(80)) lista.Controls.Add(Fila(f));
    }
    Control Fila(string ruta) {
        var p = new Panel { Width = lista.ClientSize.Width - 20, Height = 50, BackColor = cFondo, Margin = new Padding(0, 0, 0, 2), Cursor = Cursors.Hand, Tag = ruta };
        var nom = new Label { Text = Path.GetFileName(ruta), Font = new Font("Segoe UI Semibold", 11f), ForeColor = cTxt, AutoSize = false, Size = new Size(p.Width - 90, 22), Location = new Point(12, 5), AutoEllipsis = true };
        var car = new Label { Text = Path.GetDirectoryName(ruta), ForeColor = cGris, AutoSize = false, Size = new Size(p.Width - 90, 18), Location = new Point(12, 27), Font = new Font("Segoe UI", 8.5f), AutoEllipsis = true };
        var bCar = new Label { Text = "\uD83D\uDCC1", Font = new Font("Segoe UI Symbol", 12f), ForeColor = cGris, Size = new Size(36, 50), Location = new Point(p.Width - 44, 0), TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand };
        new ToolTip().SetToolTip(bCar, "Abrir carpeta");
        EventHandler hover = (s, e) => p.BackColor = Color.FromArgb(44, 45, 51);
        EventHandler salir = (s, e) => p.BackColor = cFondo;
        foreach (Control c in new Control[] { p, nom, car }) { c.MouseEnter += hover; c.MouseLeave += salir; c.Click += (s, e) => AbrirArchivo(ruta); }
        bCar.Click += (s, e) => { try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + ruta + "\""); } catch { } };
        p.Controls.Add(nom); p.Controls.Add(car); p.Controls.Add(bCar);
        return p;
    }
    void AbrirArchivo(string ruta) {
        try { System.Diagnostics.Process.Start(ruta); Close(); } catch (Exception e) { Log.Error("abrir desde buscador: " + e.Message); }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys k) { if (k == Keys.Escape) { Close(); return true; } return base.ProcessCmdKey(ref msg, k); }
}
