// Radar PC — Filas del panel: escala ajustada, color según el valor, dos series en un gráfico, bloques y pie de gráfico.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

public partial class DashPanel {
    partial class Row {
        public double HistMin;                    // piso de la escala
        public bool Calor; public double Frio, Caliente;   // color según el valor: de Frio (celeste) a Caliente (rojo)
        public double[] Hist2; public double Min2, Max2; public Color Color2;   // segunda línea en el mismo gráfico
        public Color Punto = Color.Empty;         // puntito de color antes de la etiqueta (leyenda)
        public string Pie;                        // "izquierda\tderecha", dentro del gráfico si está agrandado
        public bool Grande;                       // número grande, sin gráfico
        public string Bloque = "";
        public bool Tenue;                        // valor en reposo (por ejemplo, red sin tráfico): se apaga un poco
    }
    // ---- Brillo del panel elegido por el usuario: -1 = lo más oscuro, 0 = normal, 1 = lo más claro
    public float Luz = 0;
    // Color con el que se tiñe el vidrio (Clásico y Paneles)
    public static Color ConLuz(Color c, float luz) {
        bool fondoClaro = c.R + c.G + c.B > 380;
        if (luz > 0) return fondoClaro ? Mezcla(c, Color.White, luz) : Mezcla(c, Color.FromArgb(100, 106, 118), luz);
        if (luz < 0) return fondoClaro ? Mezcla(c, Color.FromArgb(150, 157, 168), -luz * 0.7f) : Mezcla(c, Color.FromArgb(4, 5, 6), -luz);
        return c;
    }
    // El tinte tiene que tapar más lo de atrás para que el cambio se note
    public static int AlfaConLuz(int alfa, Color c, float luz) {
        if (luz == 0) return alfa;
        float k = luz < 0 && c.R + c.G + c.B <= 380 ? -luz : Math.Abs(luz) * 0.6f;
        return alfa + (int)(Math.Max(0, 250 - alfa) * k);
    }
    Row Ultima { get { return rows.Count > 0 ? rows[rows.Count - 1] : null; } }

    // ---- lo que la app agrega a la última fila
    // Temperaturas: escala de 30 a 90 °C (se estira si hace falta), así se notan las subidas
    public void Termica() { var r = Ultima; if (r == null || Paneles) return; Rango(r.Hist, out r.HistMin, out r.HistMax); r.Calor = true; r.Frio = 42; r.Caliente = 85; }
    // Porcentaje de uso
    public void DeUso() { var r = Ultima; if (r == null || Paneles) return; r.Calor = true; r.Frio = 40; r.Caliente = 97; }
    static void Rango(double[] h, out double min, out double max) { min = 30; max = 90; if (h != null) foreach (double v in h) { if (v > 0 && v < min) min = v; if (v > max) max = v; } }
    public void SegundaTermica(double[] h, Color c) { var r = Ultima; if (r == null) return; r.Hist2 = h; r.Color2 = c; Rango(h, out r.Min2, out r.Max2); }
    public void Punto(Color c) { if (Ultima != null) Ultima.Punto = c; }
    public void Pie(string s) { if (Ultima != null) Ultima.Pie = s; }
    public void EnReposo() { if (Ultima != null && !Paneles) Ultima.Tenue = true; }
    public void NumeroGrande() { if (Ultima != null) Ultima.Grande = true; }
    public Color ColorUso { get { return Horizonte ? CAccent2 : CAccent1; } }
    bool AcentoCalido { get { float t = CAccent1.GetHue(); return t >= 15 && t <= 70 && Math.Max(CAccent1.R, CAccent1.G) - CAccent1.B > 45; } }
    // Textos chicos al lado de la etiqueta y valores en reposo: más claros en Clásico, para que se lean sobre fondos claros
    Color ColorSecundario { get { return Horizonte || Paneles ? Color.FromArgb(Horizonte ? 205 : 195, CLabel) : Mezcla(CLabel, CText, Claro ? 0.15f : 0.42f); } }
    Color ColorReposo { get { return Horizonte ? Color.FromArgb(170, CLabel) : Mezcla(CLabel, CText, Claro ? 0f : 0.30f); } }
    public Color ColorTemp(int nivel) { return nivel == 2 ? CCrit : nivel == 1 ? CWarn : Horizonte ? CAccent1 : AcentoCalido ? (Claro ? Color.FromArgb(47, 143, 219) : Color.FromArgb(104, 178, 246)) : Claro ? Color.FromArgb(217, 119, 6) : Color.FromArgb(255, 181, 71); }

    // ---- color según el valor: celeste, verde, ámbar, rojo
    Color ColorCalor(double v, Row r) {
        double k = (v - r.Frio) / Math.Max(1, r.Caliente - r.Frio);
        Color[] c = Claro ? new[] { Color.FromArgb(47, 143, 219), Color.FromArgb(38, 160, 112), Color.FromArgb(240, 150, 11), Color.FromArgb(220, 38, 38) }
                          : new[] { Color.FromArgb(104, 178, 246), Color.FromArgb(94, 206, 158), Color.FromArgb(255, 190, 66), Color.FromArgb(255, 104, 100) };
        double[] p = { 0, 0.32, 0.66, 1 };
        // Clásico: el color elegido por el usuario mientras está normal; ámbar y rojo solo como aviso
        if (!Horizonte) { c[0] = c[1] = CAccent1; p[1] = 0.5; p[2] = 0.75;
            // Si el color elegido ya es cálido, el ámbar no se distinguiría: el aviso pasa a naranja fuerte (o rojo) y después a rojo intenso
            if (AcentoCalido) {
                bool naranja = CAccent1.GetHue() < 32;
                c[2] = Claro ? (naranja ? Color.FromArgb(222, 60, 30) : Color.FromArgb(226, 88, 12)) : (naranja ? Color.FromArgb(255, 88, 60) : Color.FromArgb(255, 122, 40));
                c[3] = Claro ? Color.FromArgb(200, 16, 40) : Color.FromArgb(255, 58, 72);
            }
        }
        if (k <= 0) return c[0];
        for (int i = 1; i < 4; i++) if (k <= p[i]) return Mezcla(c[i - 1], c[i], (float)((k - p[i - 1]) / (p[i] - p[i - 1])));
        return c[3];
    }
    // Pincel vertical: a cada altura del gráfico le toca el color del valor que representa
    LinearGradientBrush PincelCalor(RectangleF area, Row r) {
        const int N = 9; var cs = new Color[N]; var ps = new float[N];
        for (int i = 0; i < N; i++) { ps[i] = i / (float)(N - 1); cs[i] = ColorCalor(r.HistMax - (r.HistMax - r.HistMin) * ps[i], r); }
        return new LinearGradientBrush(new PointF(0, area.Y - S(3)), new PointF(0, area.Bottom + S(3)), cs[0], cs[N - 1]) { InterpolationColors = new ColorBlend { Colors = cs, Positions = ps } };
    }
    static PointF[] Linea(RectangleF area, double[] h, double min, double max, float s1, float s3) {
        int n = h.Length; var l = new PointF[n]; double d = Math.Max(0.0001, max - min);
        for (int i = 0; i < n; i++) l[i] = new PointF(area.X + area.Width * i / (n - 1), area.Bottom - s1 - (float)Math.Min(1.0, Math.Max(0.0, (h[i] - min) / d)) * (area.Height - s3));
        return l;
    }
    void SegundaLinea(Graphics g, RectangleF area, Row r) {
        if (r.Hist2 == null || r.Hist2.Length < 2) return;
        var l = Linea(area, r.Hist2, r.Min2, r.Max2, S(1), S(3));
        if (GraficoEntero) for (int i = 0; i < l.Length; i++) l[i].X = area.Right * i / (l.Length - 1);
        Region viejo = g.Clip;
        using (var t = Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Esquina)) {
            g.SetClip(t, CombineMode.Intersect);
            using (var c = new GraphicsPath()) { c.AddCurve(l, 0.35f); using (var p = new Pen(r.Color2, S(1.6f)) { LineJoin = LineJoin.Round }) g.DrawPath(p, c); }
            g.Clip = viejo;
        }
        PointF u = l[l.Length - 1]; float q = S(2.8f);
        using (var h = new SolidBrush(Color.FromArgb(60, r.Color2))) g.FillEllipse(h, u.X - q * 2, u.Y - q * 2, q * 4, q * 4);
        using (var b = new SolidBrush(r.Color2)) g.FillEllipse(b, u.X - q, u.Y - q, q * 2, q * 2);
    }
    // Un solo gráfico y es lo último del widget: en Horizonte, la loma ocupa la tarjeta de borde a borde
    bool GraficoEntero {
        get {
            if (!Horizonte || HasWeather || MShow || Header || rows.Count == 0) return false;
            int n = 0; foreach (Row r in rows) if (r.Hist != null) n++;
            return n == 1 && Ultima.Hist != null;
        }
    }

    // Pronóstico de la semana: barrita de mínima a máxima, ubicada dentro del rango de toda la semana
    float BARRA_DIA { get { return Paneles ? 0 : 9; } }   // Paneles conserva su aspecto
    void BarraDia(Graphics g, float cx, float ancho, float y, double min, double max) {
        if (Paneles) return;
        double lo = double.MaxValue, hi = double.MinValue;
        for (int i = 0; i < wMin.Length; i++) { lo = Math.Min(lo, wMin[i]); hi = Math.Max(hi, wMax[i]); }
        double d = Math.Max(1, hi - lo); float x = cx - ancho / 2, h = S(3);
        using (var p = Round(new RectangleF(x, y, ancho, h), h / 2)) using (var b = new SolidBrush(Velo(Claro ? 26 : 34))) g.FillPath(b, p);
        float a = x + ancho * (float)((min - lo) / d), z = Math.Max(a + h, x + ancho * (float)((max - lo) / d));
        using (var p = Round(new RectangleF(a, y, z - a, h), h / 2))
        using (var b = new LinearGradientBrush(new PointF(x - 1, 0), new PointF(x + ancho + 1, 0), Color.FromArgb(92, 170, 245), Color.FromArgb(255, 170, 60))) g.FillPath(b, p);
    }
    void MarcarColumna(Graphics g, float x, float ancho, float y, float alto) {
        if (Paneles) return;
        var calidad = g.CompositingQuality; if (!Claro) g.CompositingQuality = CompositingQuality.HighSpeed;   // sin esto, Windows la dejaba muy clara
        using (var p = Round(new RectangleF(x + S(1), y - S(2), ancho - S(2), alto), S(8))) using (var b = new SolidBrush(Velo(Claro ? 15 : 13))) using (var l = new Pen(Velo(Claro ? 22 : 30), 1f)) { g.FillPath(b, p); g.DrawPath(l, p); }
        g.CompositingQuality = calidad;
    }

    // ---- Bloques (widget grande, temas Clásico y Horizonte): fecha, temperaturas y uso, red, discos…
    public bool Bloques = false; string bloqueSig = "";
    public void Bloque(string b) { bloqueSig = b; }
    const float BLQ = 7;
    float AltoFila(Row r) { return r.Grande ? S(38) : r.Compact ? S(24) : r.Hist != null ? S(48) + extraGraf : r.Frac >= 0 ? S(36) : S(26); }
    // Espacio antes de una fila. Entre bloques distintos se deja aire en lugar de separadores
    float Antes(Row r, Row previa) {
        if (Bloques) { if (previa == null) return S(BLQ); if (previa.Bloque != r.Bloque) return S(BLQ * 3); }
        return r.Gap ? S(12) : 0;
    }
    float FinBloques { get { return Bloques && rows.Count > 0 ? S(BLQ - 2) : 0; } }
    // Un recuadro. Clásico oscuro: gris oscuro. Sobre un panel aclarado por el fondo queda más oscuro; sobre uno casi negro, apenas se despega.
    // Se mezcla sin corrección de gamma: con ella, Windows lo dejaba bastante más claro de lo pedido.
    void PintarBloque(Graphics g, RectangleF r) {
        bool oscuro = !Horizonte && !Claro && !Vidrio; var calidad = g.CompositingQuality;
        if (oscuro || Vidrio) g.CompositingQuality = CompositingQuality.HighSpeed;
        using (var p = Round(r, S(11)))
        using (var b = new SolidBrush(Vidrio ? Color.FromArgb(32, 255, 255, 255) : oscuro ? Color.FromArgb(115, 40, 42, 47) : !Horizonte ? Velo(13) : Tono == 0 ? Color.FromArgb(165, 231, 236, 244) : Color.FromArgb(Tono == 1 ? 17 : 19, 255, 255, 255))) {
            g.FillPath(b, p);
            if (oscuro || Vidrio) using (var l = new Pen(Color.FromArgb(24, 255, 255, 255), 1f)) g.DrawPath(l, p);
        }
        g.CompositingQuality = calidad;
    }
    // El clima del widget grande va en su propio recuadro, igual que los demás grupos
    float AltoClimaClasico { get { return S(60) + S(12) + S(66) + S(BARRA_DIA); } }
    RectangleF CajaClima(float pad, float w, float y) { return new RectangleF(pad - S(9), y - S(7), w + S(18), AltoClimaClasico + S(11)); }
    // La lluvia, el sol o las estrellas no se salen del recuadro (o del panel, si no hay recuadros)
    void RecortarClima(Graphics g, float pad, float w, float y, float alto) {
        if (Bloques) { using (var p = Round(CajaClima(pad, w, y), S(11))) g.SetClip(p); return; }
        using (var p = Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Esquina)) { g.SetClip(p); g.IntersectClip(new RectangleF(0, y, Width, alto)); }
    }
    void DibujarBloques(Graphics g, float pad, float w, float y) {
        Row previa = null; float ini = 0;
        Action<float> cerrar = fin => PintarBloque(g, new RectangleF(pad - S(9), ini, w + S(18), fin - ini + S(BLQ - 1)));
        foreach (Row r in rows) {
            float a = Antes(r, previa);
            if (previa == null) ini = y; else if (previa.Bloque != r.Bloque) { cerrar(y); ini = y + a - S(BLQ); }
            y += a + AltoFila(r); previa = r;
        }
        if (previa != null) cerrar(y);
    }
}
