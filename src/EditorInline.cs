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

    public void Colores(Color fondo, Color letra) { if (BackColor == fondo && tb.ForeColor == letra) return; BackColor = fondo; tb.BackColor = fondo; tb.ForeColor = letra; }
    public void Mostrar(string texto) { tb.Text = texto ?? ""; if (!Visible) Show(); BringToFront(); try { Activate(); tb.Focus(); tb.SelectionStart = tb.TextLength; tb.ScrollToCaret(); } catch { } }
    public void Ocultar() { if (Visible) Hide(); }
}
