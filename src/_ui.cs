using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Interruptor estilo Windows 11 (sigue siendo un CheckBox: .Checked funciona igual)
public class Interruptor : CheckBox {
    public Color Acento = Color.FromArgb(79, 195, 247);
    public Color Apagado = Color.FromArgb(70, 72, 80);
    public Interruptor() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = false; Size = new Size(44, 24); Cursor = Cursors.Hand; Text = "";
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        { Color fb = Parent != null ? Parent.BackColor : BackColor; g.Clear(fb.ToArgb() == Color.Black.ToArgb() || fb.A == 0 ? Color.Transparent : fb); }
        RectangleF r = new RectangleF(1, 2, Width - 3, Height - 5);
        using (GraphicsPath p = new GraphicsPath()) {
            float d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 90, 180); p.AddArc(r.Right - d, r.Y, d, d, 270, 180); p.CloseFigure();
            if (Checked) using (SolidBrush b = new SolidBrush(Acento)) g.FillPath(b, p);
            else using (Pen pn = new Pen(Color.FromArgb(150, 155, 165), 1.2f)) g.DrawPath(pn, p);
        }
        float k = r.Height - (Checked ? 8 : 10);
        float kx = Checked ? r.Right - k - 4 : r.X + 5;
        using (SolidBrush kb = new SolidBrush(Checked ? Color.FromArgb(20, 22, 26) : Color.FromArgb(200, 205, 212)))
            g.FillEllipse(kb, kx, r.Y + (r.Height - k) / 2, k, k);
    }
}

// Barra deslizable propia (la TrackBar de Windows no combina con el tema oscuro)
public class Deslizador : Control {
    int min = 0, max = 100, val = 50; bool arrastrando = false;
    public Color Acento = Color.FromArgb(79, 195, 247);
    public Color Pista = Color.FromArgb(60, 63, 70);
    public event EventHandler ValueChanged;
    public Deslizador() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        Size = new Size(170, 26); Cursor = Cursors.Hand; TabStop = true;
    }
    public int Minimum { get { return min; } set { min = value; Invalidate(); } }
    public int Maximum { get { return max; } set { max = value; Invalidate(); } }
    public int Value {
        get { return val; }
        set { int v = Math.Max(min, Math.Min(max, value)); if (v != val) { val = v; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); } }
    }
    float Frac { get { return max > min ? (float)(val - min) / (max - min) : 0; } }
    void Mover(int x) { float f = Math.Max(0, Math.Min(1, (x - 9f) / (Width - 18f))); Value = min + (int)Math.Round(f * (max - min)); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); arrastrando = true; Mover(e.X); base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (arrastrando) Mover(e.X); base.OnMouseMove(e); }
    protected override void OnMouseUp(MouseEventArgs e) { arrastrando = false; base.OnMouseUp(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { Value += e.Delta > 0 ? 1 : -1; }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Left) Value -= 1; else if (e.KeyCode == Keys.Right) Value += 1; base.OnKeyDown(e);
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        { Color fb = Parent != null ? Parent.BackColor : BackColor; g.Clear(fb.ToArgb() == Color.Black.ToArgb() || fb.A == 0 ? Color.Transparent : fb); }
        float y = Height / 2f, x0 = 9, x1 = Width - 9, xv = x0 + (x1 - x0) * Frac;
        using (Pen p = new Pen(Pista, 4)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, x0, y, x1, y); }
        using (Pen p = new Pen(Acento, 4)) { p.StartCap = p.EndCap = LineCap.Round; if (xv > x0 + 1) g.DrawLine(p, x0, y, xv, y); }
        using (SolidBrush b = new SolidBrush(Color.FromArgb(45, 47, 54))) g.FillEllipse(b, xv - 9, y - 9, 18, 18);
        using (SolidBrush b = new SolidBrush(Acento)) g.FillEllipse(b, xv - 5, y - 5, 10, 10);
    }
}



// Lista desplegable dibujada a mano: el texto se ve completo, bordes redondeados y colores del tema
public class ComboBonito : ComboBox {
    public Color Fondo = Color.FromArgb(37, 38, 43), Borde = Color.FromArgb(62, 64, 72), Acento = Color.FromArgb(79, 195, 247), Texto = Color.White, FondoCaja = Color.Transparent;
    bool encima;
    public ComboBonito() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DropDownStyle = ComboBoxStyle.DropDownList; DrawMode = DrawMode.OwnerDrawFixed; ItemHeight = 26; FlatStyle = FlatStyle.Flat;
        Font = new Font("Segoe UI", 10f); Height = 32;
    }
    protected override void OnMouseEnter(EventArgs e) { encima = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { encima = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(FondoCaja == Color.Transparent ? (Parent != null ? Parent.BackColor : BackColor) : FondoCaja);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var gp = Redondo(r, 7)) {
            using (var b = new SolidBrush(encima ? Color.FromArgb(Math.Min(255, Fondo.R + 10), Math.Min(255, Fondo.G + 10), Math.Min(255, Fondo.B + 12)) : Fondo)) g.FillPath(b, gp);
            using (var pe = new Pen(Focused || DroppedDown ? Acento : Borde, 1f)) g.DrawPath(pe, gp);
        }
        string t = SelectedIndex >= 0 ? GetItemText(Items[SelectedIndex]) : "";
        TextRenderer.DrawText(g, t, Font, new Rectangle(10, 0, Width - 34, Height), Texto, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        // Flechita
        float cx = Width - 16, cy = Height / 2f;
        using (var pe = new Pen(Color.FromArgb(200, Texto), 1.6f)) { pe.StartCap = pe.EndCap = LineCap.Round; g.DrawLines(pe, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2) }); }
    }
    protected override void OnDrawItem(DrawItemEventArgs e) {
        if (e.Index < 0) return;
        bool sel = (e.State & DrawItemState.Selected) != 0;
        using (var b = new SolidBrush(sel ? Color.FromArgb(70, Acento) : Fondo)) e.Graphics.FillRectangle(b, e.Bounds);
        if (sel) using (var b = new SolidBrush(Acento)) e.Graphics.FillRectangle(b, e.Bounds.X, e.Bounds.Y + 5, 3, e.Bounds.Height - 10);
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height), Texto,
                              TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
    static GraphicsPath Redondo(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }
}
