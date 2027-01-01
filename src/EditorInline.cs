// Radar PC — editor de texto embebido: un TextBox sin bordes que se coloca justo sobre la tarjeta
// expandida de un ítem de Copiados, para editar dentro de la solapa (sin ventana de diálogo).
using System;
using System.Drawing;
using System.Windows.Forms;

public class EditorInline : Form {
    public TextBox tb;
    public Action AlGuardar, AlCancelar;
    public string Texto { get { return tb.Text; } }

    protected override bool ShowWithoutActivation { get { return false; } }

    public EditorInline() {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(30, 30, 34);
        tb = new TextBox {
            Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(30, 30, 34), ForeColor = Color.White,
            Font = new Font("Segoe UI", 11.5f)
        };
        tb.KeyDown += (s, e) => {
            if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; var a = AlCancelar; if (a != null) try { a(); } catch { } }
            else if (e.KeyCode == Keys.Enter && e.Control) { e.SuppressKeyPress = true; var a = AlGuardar; if (a != null) try { a(); } catch { } }
        };
        Controls.Add(tb);
        Padding = new Padding(10, 8, 10, 8);
    }

    // Barra de desplazamiento propia (fina y del color de la hoja) en lugar de la gris de Windows
    public BarraTexto Barra;
    public void PonerBarra(int ancho) { if (Barra == null) { tb.ScrollBars = ScrollBars.None; Barra = new BarraTexto(tb) { Dock = DockStyle.Right }; Controls.Add(Barra); tb.BringToFront(); } if (Barra.Width != ancho) Barra.Width = ancho; }
    public void Colores(Color fondo, Color letra) { if (BackColor == fondo && tb.ForeColor == letra) return; BackColor = fondo; tb.BackColor = fondo; tb.ForeColor = letra; }
    public void Mostrar(string texto) { tb.Text = texto ?? ""; if (!Visible) Show(); BringToFront(); try { Activate(); tb.Focus(); tb.SelectionStart = tb.TextLength; tb.ScrollToCaret(); } catch { } }
    public void Ocultar() { if (Visible) Hide(); }
}

// Muestra por dónde va un texto largo y deja moverse con la rueda o arrastrando. Si el texto entra completo, no se ve.
public class BarraTexto : Control {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    readonly TextBox tb; readonly Timer t; int arr = -1, vPrim = -1, vTot = -1; bool encima;
    public BarraTexto(TextBox b) {
        tb = b; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); Cursor = Cursors.Default;
        t = new Timer { Interval = 50 }; t.Tick += (s, e) => { if (Visible && (Primera != vPrim || Total != vTot)) Invalidate(); }; t.Start();
        MouseWheel += Rueda; tb.MouseWheel += Rueda;
        MouseDown += (s, e) => { if (e.Button != MouseButtons.Left || Tope <= 0) return; var p = Pulgar(); arr = e.Y >= p.Top && e.Y <= p.Bottom ? e.Y - (int)p.Top : (int)p.Height / 2; Seguir(e.Y); };
        MouseMove += (s, e) => { if (arr >= 0) Seguir(e.Y); }; MouseUp += (s, e) => { arr = -1; Invalidate(); };
        MouseEnter += (s, e) => { encima = true; Invalidate(); }; MouseLeave += (s, e) => { encima = false; Invalidate(); };
    }
    protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
    public int Primera { get { return tb.IsHandleCreated ? (int)SendMessage(tb.Handle, 0xCE, IntPtr.Zero, IntPtr.Zero) : 0; } }   // EM_GETFIRSTVISIBLELINE
    int Total { get { return tb.IsHandleCreated ? (int)SendMessage(tb.Handle, 0xBA, IntPtr.Zero, IntPtr.Zero) : 1; } }   // EM_GETLINECOUNT: cuenta también los renglones partidos
    int Caben { get { return Math.Max(1, tb.ClientSize.Height / Math.Max(1, tb.Font.Height)); } }
    int Tope { get { return Math.Max(0, Total - Caben); } }
    public void Ir(int linea) { int d = Math.Max(0, Math.Min(Tope, linea)) - Primera; if (d != 0) SendMessage(tb.Handle, 0xB6, IntPtr.Zero, (IntPtr)d); Invalidate(); }   // EM_LINESCROLL
    void Rueda(object s, MouseEventArgs e) { var h = e as HandledMouseEventArgs; if (h != null) h.Handled = true; Ir(Primera - Math.Sign(e.Delta) * Math.Max(1, SystemInformation.MouseWheelScrollLines < 0 ? Caben : SystemInformation.MouseWheelScrollLines)); }
    RectangleF Pulgar() { float al = Math.Max(Width * 2.4f, Height * (float)Caben / Math.Max(1, Total)), y = Tope == 0 ? 0 : (Height - al) * Math.Min(1f, Primera / (float)Tope); return new RectangleF(0, y, Width, al); }
    void Seguir(int y) { var p = Pulgar(); float r = Height - p.Height; if (r > 0) Ir((int)Math.Round((y - arr) / r * Tope)); }
    protected override void OnPaint(PaintEventArgs e) {
        vPrim = Primera; vTot = Total; var g = e.Graphics; g.Clear(tb.BackColor); if (Tope <= 0) return; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var p = Pulgar(); float an = Width * (encima || arr >= 0 ? 0.62f : 0.46f); var r = new RectangleF(Width - an - 1, p.Y, an, p.Height - 1);
        using (var gp = new System.Drawing.Drawing2D.GraphicsPath()) { gp.AddArc(r.X, r.Y, an, an, 180, 180); gp.AddArc(r.X, r.Bottom - an, an, an, 0, 180); gp.CloseFigure(); using (var b = new SolidBrush(Color.FromArgb(encima || arr >= 0 ? 150 : 84, tb.ForeColor))) g.FillPath(b, gp); }
    }
}
