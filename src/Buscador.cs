// Radar PC — Buscador de archivos (tipo Spotlight): se abre con Ctrl+Alt+F, escribís y muestra archivos para abrir.
// La búsqueda en sí está en MotorBusqueda.cs.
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
    System.Windows.Forms.Timer debounce; volatile int gen;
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
        int mostrados = -1;
        MotorBusqueda.Buscar(q, () => g == gen && !IsDisposed, r => {
            try { BeginInvoke((Action)(() => {
                if (g != gen) return;
                if (r.Archivos.Count != mostrados || r.Fin) { mostrados = r.Archivos.Count; Mostrar(r.Archivos, g); }
                if (!r.Fin) estado.Text = "Buscando…  " + r.Archivos.Count + " encontrados, " + r.Revisados.ToString("N0") + " archivos revisados";
            })); } catch { }
        });
    }
    void Mostrar(List<string> res, int g) {
        if (g != gen) return;
        lista.Controls.Clear();
        estado.Text = res.Count == 0 ? "No se encontraron archivos" : res.Count + (res.Count >= 80 ? "+ resultados" : " resultados");
        foreach (var f in res) lista.Controls.Add(Fila(f));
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
