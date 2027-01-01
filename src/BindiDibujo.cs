// Radar PC — el dibujo de Bindi. Lo usan el programa y el instalador.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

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
