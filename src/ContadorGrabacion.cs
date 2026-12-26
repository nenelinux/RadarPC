// Radar PC — Cuenta regresiva (4, 3, 2, 1, 0) antes de empezar a grabar la pantalla.
// Overlay circular, centrado, encima de todo y "click-through" (no estorba). Al llegar a 0, arranca la grabación.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public class ContadorGrabacion : Form {
    int n = 4;
    float k;                 // animación 0..1 dentro de cada número (pulso)
    DateTime paso;
    Action alCero;
    Timer tTick, tAnim;

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);

    public static void Mostrar(Action alCero) {
        try { new ContadorGrabacion(alCero).Show(); }
        catch { try { alCero(); } catch { } }   // si algo falla, grabar igual sin cuenta
    }

    ContadorGrabacion(Action alCero) {
        this.alCero = alCero;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; DoubleBuffered = true;
        BackColor = Color.FromArgb(10, 10, 12); TransparencyKey = Color.FromArgb(10, 10, 12);
        int d = 200; Size = new Size(d, d);
        var sc = Screen.PrimaryScreen.Bounds;
        Location = new Point(sc.X + (sc.Width - d) / 2, sc.Y + (sc.Height - d) / 2);
        paso = DateTime.UtcNow;
        tTick = new Timer { Interval = 1000 }; tTick.Tick += (s, e) => {
            if (n <= 1) { Terminar(); return; }   // muestra 4, 3, 2, 1 y al terminar el "1" arranca
            n--; paso = DateTime.UtcNow;
            Invalidate();
        };
        tAnim = new Timer { Interval = 16 }; tAnim.Tick += (s, e) => { Invalidate(); };
        Shown += (s, e) => { tTick.Start(); tAnim.Start(); };
    }

    protected override CreateParams CreateParams {
        get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x08000000; return p; }   // LAYERED | TRANSPARENT (click-through) | NOACTIVATE
    }

    void Terminar() {
        try { tTick.Stop(); tAnim.Stop(); } catch { }
        var a = alCero; alCero = null;
        try { Close(); } catch { }
        if (a != null) try { a(); } catch { }
    }

    static float Suave(float x) { return x * x * (3 - 2 * x); }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        float t = (float)Math.Max(0, Math.Min(1, (DateTime.UtcNow - paso).TotalSeconds / 1.0));
        float pulso = 1f - 0.12f * Suave(Math.Min(1f, t * 3f));   // arranca un poco grande y se asienta
        int d = Math.Min(Width, Height);
        float cx = Width / 2f, cy = Height / 2f, r = d / 2f - 10;
        // círculo de fondo
        using (var b = new SolidBrush(Color.FromArgb(235, 22, 22, 26))) g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);
        // anillo de progreso del segundo actual
        using (var pa = new Pen(Color.FromArgb(60, 255, 255, 255), 5f)) g.DrawEllipse(pa, cx - r + 6, cy - r + 6, (r - 6) * 2, (r - 6) * 2);
        using (var pp = new Pen(n <= 1 ? ColorTranslator.FromHtml("#FF4D4D") : ColorTranslator.FromHtml("#0A84FF"), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(pp, cx - r + 6, cy - r + 6, (r - 6) * 2, (r - 6) * 2, -90, -(float)(360.0 * (1 - t)));
        // número
        string txt = n.ToString();
        using (var f = new Font("Segoe UI", 86f * pulso, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var b = new SolidBrush(Color.White))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(txt, f, b, new RectangleF(0, 0, Width, Height), sf);
    }
}
