// Radar PC — notch en las esquinas y tema "Como la barra de Windows".
// Todo se sigue dibujando con las medidas de siempre (solapas arriba, contenido abajo). Acá se acomoda: el cuerpo crece hacia arriba desde la barra
// de tareas y las solapas van en el borde de abajo, así no se mueven al cambiar de una a otra. Con el notch arriba nada de esto se usa.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public partial class NotchEscritorio {
    const float CAB = 58, SUBE = 42;   // alto de la franja de las solapas y cuánto sube el contenido
    bool sinLugar; float cuerpoY;      // cuerpoY: dónde empieza el cuerpo dentro de la ventana (arriba queda lugar para la sombra)
    int Lugar { get { if (sinLugar || cfg == null) return 0; string s = cfg.S("notch_lugar"); return s == "esquina_izq" ? 1 : s == "esquina_der" ? 2 : s == "arriba_izq" ? 3 : s == "arriba_der" ? 4 : 0; } }
    bool Bajo { get { int l = Lugar; return l == 1 || l == 2; } }
    int Lado { get { int l = Lugar; return l == 0 ? 0 : (l & 1) == 1 ? 1 : 2; } }   // 1: izquierda, 2: derecha
    bool EnPunta { get { return Lugar > 0 && !Island; } }   // pegado a un costado, arriba o abajo
    float Ancla { get { int l = Lado; return l == 1 ? 0f : l == 2 ? 1f : 0.5f; } }   // de qué lado queda quieto lo de adentro al abrirse
    static int Piso(Screen s) { return s.WorkingArea.Bottom; }   // el borde de arriba de la barra de tareas
    // La curvita de afuera queda fuera de la pantalla: ahí la ventana es transparente
    int VentanaX(Rectangle m, float w) { int o = Island ? 0 : (int)Math.Round(OREJA * esc), l = Lado; return l == 1 ? m.Left - o : l == 2 ? m.Right - (int)w + o : (int)(m.Left + (m.Width - w) / 2f); }
    int OrigenY(Screen s, int arriba) { return Bajo ? (int)(Piso(s) - (Alto() + SUBE) * esc) : arriba; }   // para los cuadros de texto que van sobre el contenido
    // Con el notch escondido: empujar el mouse contra el costado, a la altura de la barrita
    bool EnEsquina(PT p, Rectangle m, int piso) { return p.y <= piso && p.y >= piso - CH * esc - 12 && (Lugar == 1 ? p.x <= m.Left + 1 : p.x >= m.Right - 2); }

    // Con el mouse contra el borde de arriba, a la altura de la barrita. A la derecha quedan libres los botones de las ventanas maximizadas
    bool EnBorde(PT p, Rectangle m, int piso, double margen) {
        if (Bajo) return EnEsquina(p, m, piso); if (p.y > m.Top + 1) return false; int l = Lado; double an = (CW + 30) * esc;
        return l == 1 ? p.x <= m.Left + an : l == 2 ? p.x >= m.Right - an && p.x <= m.Right - 150 * esc : p.x >= m.Left + m.Width * margen && p.x <= m.Left + m.Width * (1 - margen);
    }

    // De la ventana a las medidas de siempre
    PointF PL(float x, float y) {
        var p = new PointF(x / esc, y / esc); if (!Bajo) return p; p.Y -= cuerpoY; if (t < 1 || modoAviso) return p;
        float cab = Alto() - CAB; if (p.Y >= cab && notaArr < 0) { p.Y -= cab; return p; } p.Y += SUBE; if (p.Y < 52 && notaArr < 0) p.Y = -1000; return p;
    }
    // Y al revés: dónde se ve algo que está en esas medidas (contando desde el cuerpo)
    float VerY(float y) { return !Bajo || modoAviso || t < 1 ? 0 : y < 52 ? Alto() - CAB : -SUBE; }
    void EnCabecera(Graphics g, float H, Action dibujar) { if (!Bajo) { dibujar(); return; } var st = g.Save(); g.TranslateTransform(0, H - CAB); dibujar(); g.Restore(st); }
    void EnContenido(Graphics g, Action dibujar) { if (!Bajo) { dibujar(); return; } var st = g.Save(); g.TranslateTransform(0, -SUBE); dibujar(); g.Restore(st); }

    static void Espejar(GraphicsPath p, float W) { using (var m = new Matrix(-1, 0, 0, 1, W, 0)) p.Transform(m); }
    static void Voltear(GraphicsPath p, float H) { using (var m = new Matrix(1, 0, 0, -1, 0, H)) p.Transform(m); }
    void Acomodar(GraphicsPath p, float W, float H) { if (Lado == 2) Espejar(p, W); if (!Bajo) Voltear(p, H); }   // dibujado para abajo a la izquierda
    GraphicsPath FormaBajo(float W, float H, float r) {
        var p = new GraphicsPath(); float x0 = OREJA, x1 = W - OREJA; p.AddLine(x0, 0, x1 - r, 0); p.AddArc(x1 - r * 2, 0, r * 2, r * 2, 270, 90); p.AddLine(x1, H, x0, H); p.CloseFigure(); Acomodar(p, W, H); return p;
    }
    // Pegado a la esquina: redondeado solo adentro, con una curvita contra el costado y otra contra la barra de tareas (o contra el borde de arriba)
    void CuerpoBajo(Graphics g, float W, float H, float y0, int capas) {
        float r = RadioCuerpo(), x0 = OREJA, x1 = W - OREJA, ab = Math.Max(0, Math.Min(1, KAlto())); var st = g.Save(); g.TranslateTransform(0, y0);
        float ca = Bajo ? -SOM * 2 : 0; g.SetClip(Lado == 1 ? new RectangleF(x0, ca, W, H + SOM * 2) : new RectangleF(0, ca, x1, H + SOM * 2), CombineMode.Intersect);
        for (int i = capas; i >= 1; i--) {
            float k = i / (float)capas, d = k * (15 + 8 * ab), rs = r + d * 0.7f, der = x1 - 1 + d * 0.5f; int a = (int)((9 + 4 * ab) * (1 - k) * 14f / capas + 1);
            using (var ps = new GraphicsPath()) { ps.AddLine(x0 - 60, -d, der - rs, -d); ps.AddArc(der - rs * 2, -d, rs * 2, rs * 2, 270, 90); ps.AddLine(der, H + 1, x0 - 60, H + 1); ps.CloseFigure(); Acomodar(ps, W, H); using (var b = new SolidBrush(Color.FromArgb(a, 0, 0, 0))) g.FillPath(b, ps); }
        }
        float o = OREJA;
        using (var p = new GraphicsPath()) {
            p.AddArc(x0, -o * 2, o * 2, o * 2, 180, -90); p.AddLine(x0 + o, 0, x1 - r, 0); p.AddArc(x1 - r * 2, 0, r * 2, r * 2, 270, 90); p.AddLine(x1, r, x1, H - o); p.AddArc(x1, H - o * 2, o * 2, o * 2, 180, -90); p.AddLine(W, H, x0, H); p.CloseFigure();
            Acomodar(p, W, H); using (var b = PincelCuerpo(H)) { g.FillPath(b, p); var s2 = g.Save(); g.TranslateTransform(0, Bajo ? 1 : -1); g.FillPath(b, p); g.Restore(s2); }   // dos veces: sin costura contra el borde
        }
        Paisaje(g, W, H, r); g.Restore(st);
    }

    // ---------------- Tema "Como la barra de Windows": el color que se ve en la barra, sea cual sea el fondo de pantalla o el programa que la cambie
    bool temaBarra, barraClara, barraVista; Color colBarra = Color.FromArgb(32, 32, 34);
    static double Luz(Color c) { Func<int, double> f = v => { double q = v / 255.0; return q <= 0.03928 ? q / 12.92 : Math.Pow((q + 0.055) / 1.055, 2.4); }; return 0.2126 * f(c.R) + 0.7152 * f(c.G) + 0.0722 * f(c.B); }
    void PonerBarra(Color c) { colBarra = Color.FromArgb(255, c.R, c.G, c.B); double l = Luz(c); if (barraClara ? l < 0.34 : l > 0.40) barraClara = !barraClara; marcoSucio = true; }
    void TicBarra() {
        if (temaVidrio) { TicVidrio(); return; } if (!temaBarra || !Visible) return; Screen s; try { s = Monitor(); } catch { return; } if (!pcUlt && !enJuego) BarraWin.Pedir(s, Lado);
        var c = BarraWin.De(s); if (c.IsEmpty) return; int dif = Math.Max(Math.Abs(c.R - colBarra.R), Math.Max(Math.Abs(c.G - colBarra.G), Math.Abs(c.B - colBarra.B))); if (barraVista && dif < 3) return;
        if (tAnim.Enabled || tTab.Enabled) return;   // nunca en medio de una animación
        PonerBarra(!barraVista || dif < 6 ? c : Mezcla(colBarra, c, 0.35f)); barraVista = true; Pintar();
    }
}

// Lee el color de la barra de tareas mirando la pantalla, en la franja de arriba de la barra, donde no hay íconos
public static class BarraWin {
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RC r);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [StructLayout(LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
    static readonly Dictionary<string, Color> visto = new Dictionary<string, Color>(); static readonly Dictionary<string, DateTime> cuando = new Dictionary<string, DateTime>(); static int ocupado;
    public static Color De(Screen s) { lock (visto) { Color c; return visto.TryGetValue(s.DeviceName, out c) ? c : Color.Empty; } }
    public static void Pedir(Screen s, int lado) {
        string n = s.DeviceName; var b = s.Bounds; lock (visto) { DateTime q; if (cuando.TryGetValue(n, out q) && (DateTime.UtcNow - q).TotalMilliseconds < 1200) return; if (Interlocked.Exchange(ref ocupado, 1) == 1) return; cuando[n] = DateTime.UtcNow; }
        ThreadPool.QueueUserWorkItem(x => { try { var c = Leer(b, lado, De(s).IsEmpty); if (!c.IsEmpty) lock (visto) visto[n] = c; } catch { } finally { ocupado = 0; } });
    }
    static string Clase(IntPtr h) { var sb = new StringBuilder(64); GetClassName(h, sb, 64); return sb.ToString(); }
    static bool EsBarra(string c) { return c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd"; }
    static Color Leer(Rectangle mon, int lado, bool primera) {
        Rectangle r = Rectangle.Empty;
        EnumWindows((h, l) => { if (!IsWindowVisible(h) || !EsBarra(Clase(h))) return true; RC q; if (!GetWindowRect(h, out q)) return true; var z = Rectangle.Intersect(Rectangle.FromLTRB(q.L, q.T, q.R, q.B), mon); if (z.Width > mon.Width / 2 && z.Height >= 16) { r = z; return false; } return true; }, IntPtr.Zero);
        if (r.IsEmpty) return Color.Empty;   // barra escondida o al costado: queda el último color
        int an = r.Width * 28 / 100, x0 = lado == 2 ? r.Right - an - 8 : lado == 1 ? r.Left + 8 : r.Left + (r.Width - an) / 2, y = r.Top + Math.Min(4, r.Height / 4);
        // Si hay otra ventana encima (un juego, un video), no es el color de la barra
        if (!primera) for (int i = 0; i < 3; i++) if (!EsBarra(Clase(GetAncestor(WindowFromPoint(new Point(x0 + an * i / 2, y)), 2)))) return Color.Empty;
        using (var b = new Bitmap(an, 1, PixelFormat.Format32bppArgb)) {
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(x0, y, 0, 0, b.Size);
            var R = new List<int>(); var G = new List<int>(); var B = new List<int>(); for (int i = 0; i < an; i += Math.Max(1, an / 80)) { var c = b.GetPixel(i, 0); R.Add(c.R); G.Add(c.G); B.Add(c.B); } R.Sort(); G.Sort(); B.Sort(); int m = R.Count / 2; return Color.FromArgb(255, R[m], G[m], B[m]);
        }
    }
}
