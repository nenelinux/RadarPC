// Radar PC — notch de escritorio: solapa Clima + Agenda (movida desde NotchEscritorio.cs).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

public partial class NotchEscritorio {
    // Solapa Clima: tarjeta grande a la izquierda + franja (horas/semana) y grilla de tarjetas a la derecha
    void DibujarSoloClima(Graphics g, float x, float y, float w, float h) {
        var ic = Clima.Actual;
        apRev = ClimaAp;
        float wC = Math.Min(300, w * 0.33f);
        if (ic == null) {
            var re = new RectangleF(x, y, w, h); Caja(g, re, cCaja, 18);
            using (var f = F(13)) TextoC(g, Idioma.T("Activá el clima en Configuración → Clima para verlo acá."), f, cGris, re, true, true);
            return;
        }
        DibujarClimaIzq(g, ic, x, y, wC, h);
        float xr = x + wC + 12, wr = w - wC - 12;
        // Franja superior: semana o por hora, con botón Horas/Semana a la derecha
        float hStrip = 118, wTog = 64;
        var rt = new RectangleF(xr, y, wr - wTog - 10, hStrip);
        if (ic.Horas != null && ic.Horas.Length > 0) {
            if (climaPorDia && ic.Dias != null && ic.Dias.Length > 0) DibujarClimaDias(g, ic, rt.X, rt.Y, rt.Width, hStrip, false);
            else DibujarClimaHoras(g, ic, rt.X, rt.Y, rt.Width, hStrip, false);
        }
        // Botón Horas / Semana (dos pastillas apiladas)
        var rh1 = new RectangleF(xr + wr - wTog, y + 6, wTog, 44); Caja(g, rh1, climaPorDia ? cCaja : cCaja2, 12);
        using (var f = F(12, true)) TextoC(g, Idioma.T("Horas"), f, climaPorDia ? cGris : Color.White, rh1); Zona(rh1, "clima_horas");
        var rh2 = new RectangleF(xr + wr - wTog, y + 54, wTog, 44); Caja(g, rh2, climaPorDia ? cCaja2 : cCaja, 12);
        using (var f = F(12, true)) TextoC(g, Idioma.T("Semana"), f, climaPorDia ? Color.White : cGris, rh2); Zona(rh2, "clima_semana");
        // Grilla de tarjetas (2 filas x 3)
        float gy = y + hStrip + 12, gh = h - hStrip - 12, gap = 12;
        float cw = (wr - gap * 2) / 3f, chc = (gh - gap) / 2f;
        TarjViento(g, ic, new RectangleF(xr, gy, cw, chc));
        TarjHumedad(g, ic, new RectangleF(xr + cw + gap, gy, cw, chc));
        TarjPresion(g, ic, new RectangleF(xr + (cw + gap) * 2, gy, cw, chc));
        TarjSol(g, ic, new RectangleF(xr, gy + chc + gap, cw, chc));
        TarjPrecip(g, ic, new RectangleF(xr + cw + gap, gy + chc + gap, cw, chc));
        TarjUV(g, ic, new RectangleF(xr + (cw + gap) * 2, gy + chc + gap, cw, chc));
    }
    // Precipitación animada (lluvia / nieve) cayendo en loop por el fondo de la tarjeta del clima.
    internal bool ClimaFondoAnim { get { return !cfg.Has("clima_fondo_animado") || cfg.B("clima_fondo_animado"); } }
    internal bool ClimaPrecipita { get { var ic = Clima.Actual; return ic != null && KindAnimado(ic.Kind); } }
    static bool KindAnimado(int k) { return k == 0 || k == 1 || k == 2 || k == 3 || k == 4 || k == 5 || k == 6 || k == 7 || k == 8; }   // sol, nubes, lluvia, tormenta, nieve, niebla, noche
    static DateTime precipT0 = DateTime.UtcNow;
    static float[] pX, pOff, pLen, pSpd, pFase; static int[] pPen;
    static Pen[] lluviaPens;
    static void PrepararPrecip() {
        if (pX != null) return;
        int n = 64; var r = new Random(20261226);
        pX = new float[n]; pOff = new float[n]; pLen = new float[n]; pSpd = new float[n]; pFase = new float[n]; pPen = new int[n];
        for (int i = 0; i < n; i++) { pX[i] = (float)r.NextDouble(); pOff[i] = (float)r.NextDouble(); pLen[i] = (float)r.NextDouble(); pSpd[i] = (float)r.NextDouble(); pFase[i] = (float)r.NextDouble() * 6.283f; pPen[i] = r.Next(3); }
        lluviaPens = new[] {
            new Pen(Color.FromArgb(70, 205, 222, 245), 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round },
            new Pen(Color.FromArgb(105, 215, 230, 250), 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round },
            new Pen(Color.FromArgb(140, 225, 238, 255), 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round },
        };
    }
    void DibujarPrecip(Graphics g, RectangleF rc, int kind) {
        if (!ClimaFondoAnim || !KindAnimado(kind)) return;   // solo animar lo que corresponde al clima actual
        PrepararPrecip();
        var st = g.Save();
        using (var clip = Redondo(rc, 20)) g.SetClip(clip);
        float ph = (float)(DateTime.UtcNow - precipT0).TotalSeconds;
        if (kind == 0 || kind == 1) {
            // Despejado de día: resplandor del sol que late y rayos que giran despacio
            float scx = rc.X + 54, scy = rc.Y + 96, rr = 42 + (float)Math.Sin(ph * 1.6f) * 5f;
            using (var gp = new System.Drawing.Drawing2D.GraphicsPath()) {
                gp.AddEllipse(scx - rr * 2, scy - rr * 2, rr * 4, rr * 4);
                using (var pb = new System.Drawing.Drawing2D.PathGradientBrush(gp) { CenterColor = Color.FromArgb(55, 255, 225, 130), SurroundColors = new[] { Color.FromArgb(0, 255, 225, 130) } }) g.FillPath(pb, gp);
            }
            using (var pr = new Pen(Color.FromArgb(38, 255, 235, 160), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) {
                for (int i = 0; i < 8; i++) {
                    double an = ph * 0.5 + i * Math.PI / 4;
                    g.DrawLine(pr, scx + (float)Math.Cos(an) * rr * 0.6f, scy + (float)Math.Sin(an) * rr * 0.6f, scx + (float)Math.Cos(an) * rr * 1.5f, scy + (float)Math.Sin(an) * rr * 1.5f);
                }
            }
        } else if (kind == 7 || kind == 8) {
            // Despejado de noche: estrellas que titilan
            using (var b = new SolidBrush(Color.White))
            for (int i = 0; i < 26; i++) {
                float xx = rc.X + pX[i] * rc.Width, yy = rc.Y + pOff[i] * rc.Height * 0.7f + 10;
                int a = (int)(35 + 95 * (0.5 + 0.5 * Math.Sin(ph * 2.2f + pFase[i])));
                float d = pLen[i] > 0.66f ? 2.4f : 1.6f;
                b.Color = Color.FromArgb(a, 255, 255, 240); g.FillEllipse(b, xx, yy, d, d);
            }
            if (kind == 8) for (int i = 0; i < 2; i++) {   // noche con nubes: alguna nube tenue
                float fx = (((ph * 0.012f) + i * 0.4f) % 1f) * (rc.Width + 160f) - 80f; float ny = rc.Y + 30 + i * 40, nw = 100 - i * 20;
                using (var nb = new SolidBrush(Color.FromArgb(16, 255, 255, 255))) { g.FillEllipse(nb, rc.X + fx, ny, nw, nw * 0.4f); g.FillEllipse(nb, rc.X + fx + nw * 0.25f, ny - nw * 0.12f, nw * 0.5f, nw * 0.45f); }
            }
        } else if (kind == 2 || kind == 6) {
            // Nublado / niebla: nubes suaves que cruzan despacio
            for (int i = 0; i < 4; i++) {
                float vel = 0.012f + i * 0.006f;
                float fx = (((ph * vel) + i * 0.27f) % 1f) * (rc.Width + 160f) - 80f;
                float ny = rc.Y + 24 + i * 34, nw = 110 - i * 16;
                int a = kind == 6 ? 26 : 20;
                using (var nb = new SolidBrush(Color.FromArgb(a, 255, 255, 255))) {
                    g.FillEllipse(nb, rc.X + fx, ny + nw * 0.16f, nw, nw * 0.4f);
                    g.FillEllipse(nb, rc.X + fx + nw * 0.22f, ny, nw * 0.5f, nw * 0.46f);
                    g.FillEllipse(nb, rc.X + fx + nw * 0.48f, ny + nw * 0.06f, nw * 0.4f, nw * 0.38f);
                }
            }
        } else if (kind == 5) {
            // Nieve: copos que caen despacio y se mecen de lado
            int n = 42;
            using (var b = new SolidBrush(Color.FromArgb(170, 255, 255, 255)))
            for (int i = 0; i < n; i++) {
                float sp = 22 + pSpd[i] * 24;
                float span = rc.Height + 12;
                float yy = rc.Y + (((pOff[i] * span) + ph * sp) % span);
                float xx = rc.X + pX[i] * rc.Width + (float)Math.Sin(ph * 0.9f + pFase[i]) * 7f;
                float d = 2.2f + pLen[i] * 2.4f;
                g.FillEllipse(b, xx, yy, d, d);
            }
        } else {
            // Lluvia: rayitas finas en diagonal
            int n = kind == 4 ? 60 : 50;   // tormenta un poco más densa
            for (int i = 0; i < n; i++) {
                float len = 12 + pLen[i] * 15;
                float sp = 330 + pSpd[i] * 220;
                float span = rc.Height + len + 12;
                float yy = rc.Y - len + (((pOff[i] * span) + ph * sp) % span);
                float xx = rc.X + pX[i] * rc.Width;
                float tilt = len * 0.26f;
                g.DrawLine(lluviaPens[pPen[i]], xx + tilt, yy, xx, yy + len);
            }
        }
        g.Restore(st);
    }
    void DibujarClimaIzq(Graphics g, InfoClima ic, float x, float y, float w, float h) {
        var rc = new RectangleF(x, y, w, h);
        if (TemaH > 0) TarjetaPaisaje(g, rc, ic.Kind);
        else using (var p = Redondo(rc, 20)) using (var lg = new LinearGradientBrush(rc, Color.FromArgb(40, 120, 210), Color.FromArgb(18, 70, 150), 90f)) g.FillPath(lg, p);
        if (TemaH == 0 || (ic.Kind >= 3 && ic.Kind <= 5)) DibujarPrecip(g, rc, ic.Kind);   // con paisaje, solo lluvia o nieve: el sol y la luna ya están
        Icono(g, "\uE81D", rc.X + 20, rc.Y + 24, 12, Color.White);
        using (var f = F(15, true)) TextoC(g, ic.Ciudad, f, Color.White, new RectangleF(rc.X + 34, rc.Y + 13, w - 70, 22), false);
        var rr = new RectangleF(rc.Right - 38, rc.Y + 11, 26, 26); Icono(g, "\uE72C", rr.X + 13, rr.Y + 13, 12, Color.White); Zona(rr, "clima_act");
        if (TemaH == 0) iconos.DrawWeatherIcon(g, ic.Kind, rc.X + 54, rc.Y + 96, 46);
        using (var f = new Font(FuenteTexto() == "Segoe UI" ? "Segoe UI Light" : "Segoe UI Variable Display Light", 60, GraphicsUnit.Pixel)) Texto(g, Math.Round(ic.Temp * apRev) + "°", f, Color.White, TemaH > 0 ? rc.X + 12 : rc.X + 104, TemaH > 0 ? rc.Y + 44 : rc.Y + 62);
        using (var f = F(16, true)) TextoC(g, Idioma.T(ic.Desc), f, Color.White, new RectangleF(rc.X + 20, rc.Y + 150, w - 36, 24), false);
        float yy = rc.Y + 186;
        if (!double.IsNaN(ic.SensTermica)) { using (var f = F(13)) Texto(g, Idioma.T("Sensación") + " " + Math.Round(ic.SensTermica) + "°", f, Color.FromArgb(220, 255, 255, 255), rc.X + 20, yy); yy += 24; }
        if (ic.Max != null && ic.Max.Length > 0) { using (var f = F(13)) Texto(g, Idioma.T("Hoy") + " " + Math.Round(ic.Min[0]) + "°…" + Math.Round(ic.Max[0]) + "°", f, Color.FromArgb(220, 255, 255, 255), rc.X + 20, yy); yy += 24; }
        using (var f = F(10.5f)) Texto(g, Idioma.T("Datos de Open-Meteo"), f, Color.FromArgb(160, 255, 255, 255), rc.X + 20, rc.Bottom - 24);
    }
    void TarjEncab(Graphics g, RectangleF r, string titulo) {
        Caja(g, r, cCaja, 16);
        using (var f = F(10.5f, true)) Texto(g, Idioma.T(titulo).ToUpper(), f, cGris, r.X + 16, r.Y + 14);
    }
    void TarjViento(Graphics g, InfoClima ic, RectangleF r) {
        TarjEncab(g, r, "Viento");
        float cxv = r.X + 44, cyv = r.Y + r.Height - 46, rad = 26;
        using (var pn = new Pen(Tinta(Color.FromArgb(70, 255, 255, 255)), 1.4f)) g.DrawEllipse(pn, cxv - rad, cyv - rad, rad * 2, rad * 2);
        using (var f = F(9)) { TextoC(g, "N", f, cGris, new RectangleF(cxv - 8, cyv - rad - 2, 16, 12)); TextoC(g, "S", f, cGris, new RectangleF(cxv - 8, cyv + rad - 10, 16, 12)); }
        if (ic.Viento >= 0) {
            double ang = (ic.VientoDir + 180) * Math.PI / 180.0 * apRev;   // barre desde el norte al abrir
            float ax = cxv + (float)Math.Sin(ang) * (rad - 6), ay = cyv - (float)Math.Cos(ang) * (rad - 6);
            using (var pn = new Pen(Tinta(Color.White), 2f) { EndCap = System.Drawing.Drawing2D.LineCap.ArrowAnchor }) g.DrawLine(pn, cxv, cyv, ax, ay);
            using (var f = F(20, true)) Texto(g, Math.Round(ic.Viento * apRev).ToString(), f, Color.White, r.X + 82, r.Y + r.Height - 58);
            using (var f = F(11)) { Texto(g, "km/h", f, cGris, r.X + 82, r.Y + r.Height - 32); TextoC(g, Idioma.T(PuntoCardinal(ic.VientoDir)), f, cGris, new RectangleF(r.X + 82, r.Y + r.Height - 20, r.Right - (r.X + 82) - 10, 16), false); }
        }
    }
    void TarjHumedad(Graphics g, InfoClima ic, RectangleF r) {
        TarjEncab(g, r, "Humedad");
        if (ic.Humedad >= 0) {
            using (var f = F(30, true)) Texto(g, Math.Round(ic.Humedad * apRev) + "%", f, Color.White, r.X + 16, r.Y + 40);
            var rb = new RectangleF(r.X + 16, r.Y + r.Height - 40, r.Width - 32, 6); Caja(g, rb, Color.FromArgb(60, 255, 255, 255), 3);
            float k = (float)Math.Max(0, Math.Min(1, ic.Humedad / 100.0)) * apRev;
            using (var p = Redondo(new RectangleF(rb.X, rb.Y, Math.Max(6, rb.Width * k), 6), 3)) using (var lb = new LinearGradientBrush(rb, Color.FromArgb(90, 190, 255), Color.FromArgb(90, 220, 170), 0f)) g.FillPath(lb, p);
            double td = ic.Temp - (100 - ic.Humedad) / 5.0;
            using (var f = F(11)) Texto(g, Idioma.T("Punto de rocío") + " " + Math.Round(td) + "°", f, cGris, r.X + 16, r.Y + r.Height - 24);
        }
    }
    void TarjPresion(Graphics g, InfoClima ic, RectangleF r) {
        TarjEncab(g, r, "Presión");
        if (ic.Presion >= 0) {
            using (var f = F(26, true)) Texto(g, Math.Round(ic.Presion - (ic.Presion - 950) * (1 - apRev)).ToString(), f, Color.White, r.X + 16, r.Y + 44);
            using (var f = F(11)) Texto(g, "hPa", f, cGris, r.X + 16, r.Y + 78);
            string est = ic.Presion >= 1013 ? "↑ " + Idioma.T("alta") : "↓ " + Idioma.T("baja");
            using (var f = F(11)) Texto(g, est, f, cGris, r.X + 16, r.Y + r.Height - 24);
        }
    }
    void TarjSol(Graphics g, InfoClima ic, RectangleF r) {
        TarjEncab(g, r, "Sol");
        if (ic.Salida != DateTime.MinValue) {
            float ax = r.X + 16, aw = r.Width - 32, ay = r.Y + r.Height - 30;
            // El arco se traza de izquierda a derecha durante el revelado (siempre se ve el movimiento)
            using (var pn = new Pen(Color.FromArgb(120, 230, 180, 90), 1.6f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash }) {
                var pts = new List<PointF>(); float tMax = apRev; for (int i = 0; i <= 20; i++) { float t = i / 20f; if (t > tMax) { pts.Add(new PointF(ax + aw * tMax, ay - (float)Math.Sin(tMax * Math.PI) * 34)); break; } pts.Add(new PointF(ax + aw * t, ay - (float)Math.Sin(t * Math.PI) * 34)); }
                if (pts.Count >= 2) g.DrawLines(pn, pts.ToArray());
            }
            double frac = 0.5; try { var now = DateTime.Now; double tot = (ic.Puesta - ic.Salida).TotalMinutes; if (tot > 0) frac = Math.Max(0, Math.Min(1, (now - ic.Salida).TotalMinutes / tot)); } catch { }
            // El punto del sol sube hasta su posición real, pero no pasa del frente del trazo
            double fracA = Math.Min(apRev, frac); float sx = ax + aw * (float)fracA, sy = ay - (float)Math.Sin(fracA * Math.PI) * 34;
            using (var b = new SolidBrush(Color.FromArgb(240, 200, 120))) g.FillEllipse(b, sx - 5, sy - 5, 10, 10);
            using (var f = F(11)) { Texto(g, "↑ " + ic.Salida.ToString("H:mm"), f, cGris, r.X + 16, r.Y + r.Height - 20); var tp = "↓ " + ic.Puesta.ToString("H:mm"); float tw = g.MeasureString(tp, f).Width; Texto(g, tp, f, cGris, r.Right - 16 - tw, r.Y + r.Height - 20); }
        }
    }
    void TarjPrecip(Graphics g, InfoClima ic, RectangleF r) {
        TarjEncab(g, r, "Precipitación");
        double mm = ic.LluviaHoy >= 0 ? ic.LluviaHoy : 0;
        using (var f = F(30, true)) Texto(g, (mm * apRev).ToString("0.#"), f, Color.White, r.X + 16, r.Y + 44);
        using (var f = F(12)) Texto(g, "mm " + Idioma.T("hoy"), f, cGris, r.X + 16, r.Y + 86);
    }
    void TarjUV(Graphics g, InfoClima ic, RectangleF r) {
        TarjEncab(g, r, "Índice UV");
        if (ic.UV >= 0) {
            using (var f = F(30, true)) Texto(g, Math.Round(ic.UV * apRev).ToString(), f, Color.White, r.X + 16, r.Y + 40);
            string nv = ic.UV < 3 ? "bajo" : ic.UV < 6 ? "moderado" : ic.UV < 8 ? "alto" : "muy alto";
            using (var f = F(12)) Texto(g, Idioma.T(nv), f, cGris, r.X + 60, r.Y + 52);
            var rb = new RectangleF(r.X + 16, r.Y + r.Height - 30, r.Width - 32, 6);
            using (var p = Redondo(rb, 3)) using (var lb = new LinearGradientBrush(rb, Color.FromArgb(90, 210, 120), Color.FromArgb(230, 90, 90), 0f)) g.FillPath(lb, p);
            float k = (float)Math.Max(0, Math.Min(1, ic.UV / 11.0)) * apRev;
            using (var b = new SolidBrush(TemaH == 1 ? Color.FromArgb(40, 52, 78) : Color.White)) g.FillEllipse(b, rb.X + rb.Width * k - 5, rb.Y - 2, 10, 10);
        }
    }
    float apRev = 1f;   // progreso 0→1 del revelado de las tarjetas del clima
    bool climaPorDia;
    // Botoncito arriba a la derecha de la franja para alternar entre "por hora" y "por día"
    void BotonVistaClima(Graphics g, RectangleF rh) {
        // toda la franja alterna entre por hora / por día
        Zona(rh, "clima_vista");
        // etiqueta chiquita arriba al centro, como pista
        string et = climaPorDia ? Idioma.T("Por día") : Idioma.T("Por hora");
        using (var f = F(10.5f, true)) {
            float tw = g.MeasureString(et, f).Width;
            var rb = new RectangleF(rh.X + (rh.Width - tw - 20) / 2, rh.Y - 2, tw + 20, 18);
            Superficie(rb, true);
            using (var b = new SolidBrush(Color.FromArgb(150, 20, 20, 24))) using (var pth = Redondo(rb, 9)) g.FillPath(b, pth);
            Icono(g, "\uE787", rb.X + 10, rb.Y + 9, 7, Color.FromArgb(150, 255, 255, 255));
            Texto(g, et, f, Color.FromArgb(220, 255, 255, 255), rb.X + 17, rb.Y + 2);
        }
    }
    void DibujarClimaHoras(Graphics g, InfoClima ic, float x, float y, float w, float h, bool conToggle = true) {
        var rh = new RectangleF(x, y, w, h); Caja(g, rh, cCaja, 18);
        int n = Math.Min(ic.Horas.Length, 12); if (n == 0) return; float cw = w / n;
        float oy = Math.Max(0f, (h - 112f) / 2f);
        for (int i = 0; i < n; i++) {
            float cx = x + cw * i + cw / 2;
            using (var f = F(12.5f, true)) TextoC(g, i == 0 ? Idioma.T("Ahora") : ic.Horas[i], f, i == 0 ? Color.White : cGris, new RectangleF(cx - cw / 2, rh.Y + oy + 14, cw, 16));
            iconos.DrawWeatherIcon(g, ic.TiposHora[i], cx, rh.Y + oy + 52, 22);
            using (var f = F(14, true)) TextoC(g, Math.Round(ic.TempHora[i]) + "°", f, Color.White, new RectangleF(cx - cw / 2, rh.Y + oy + 72, cw, 20));
            string ll = ic.MmHora != null && ic.MmHora[i] >= 0.1 ? ic.MmHora[i].ToString("0.#") + " mm" : ic.LluviaHora != null && ic.LluviaHora[i] >= 20 ? ic.LluviaHora[i] + "%" : "";
            if (ll != "") using (var f = F(11, true)) TextoC(g, ll, f, Color.FromArgb(90, 190, 255), new RectangleF(cx - cw / 2, rh.Y + oy + 94, cw, 16));
        }
        if (conToggle) BotonVistaClima(g, rh);
    }
    void DibujarClimaDias(Graphics g, InfoClima ic, float x, float y, float w, float h, bool conToggle = true) {
        var rh = new RectangleF(x, y, w, h); Caja(g, rh, cCaja, 18);
        if (ic.Dias == null || ic.Dias.Length == 0) { DibujarClimaHoras(g, ic, x, y, w, h, conToggle); return; }
        int n = Math.Min(ic.Dias.Length, 7); float cw = w / n;
        float oy = Math.Max(0f, (h - 112f) / 2f);
        // rango global para la barrita de temperatura
        double gmin = double.MaxValue, gmax = double.MinValue;
        for (int i = 0; i < n; i++) { if (ic.Min != null) gmin = Math.Min(gmin, ic.Min[i]); if (ic.Max != null) gmax = Math.Max(gmax, ic.Max[i]); }
        double rng = gmax - gmin; if (rng < 1) rng = 1;
        for (int i = 0; i < n; i++) {
            float cx = x + cw * i + cw / 2;
            string et = i == 0 ? Idioma.T("Hoy") : (Idioma.Ingles ? Idioma.T(ic.Dias[i]) : ic.Dias[i]);
            using (var f = F(12.5f, true)) TextoC(g, et, f, i == 0 ? Color.White : cGris, new RectangleF(cx - cw / 2, rh.Y + oy + 14, cw, 16));
            iconos.DrawWeatherIcon(g, ic.Tipos != null ? ic.Tipos[i] : 0, cx, rh.Y + oy + 50, 22);
            // barrita min→max
            if (ic.Max != null && ic.Min != null) {
                float bw = Math.Min(cw - 26, 62f), bx = cx - bw / 2, by = rh.Y + oy + 78;
                using (var b = new SolidBrush(Hueco(Color.FromArgb(45, 255, 255, 255)))) g.FillRectangle(b, bx, by, bw, 4);
                float a = (float)((ic.Min[i] - gmin) / rng), b2 = (float)((ic.Max[i] - gmin) / rng);
                using (var lb = new LinearGradientBrush(new RectangleF(bx, by, bw, 4), Color.FromArgb(90, 190, 255), Color.FromArgb(255, 170, 70), 0f))
                    g.FillRectangle(lb, bx + bw * a, by, Math.Max(3f, bw * (b2 - a)), 4);
                using (var f = F(12, true)) {
                    TextoC(g, Math.Round(ic.Min[i]) + "°", f, cGris, new RectangleF(cx - cw / 2, rh.Y + oy + 90, cw / 2 - 2, 18));
                    TextoC(g, Math.Round(ic.Max[i]) + "°", f, Color.White, new RectangleF(cx + 2, rh.Y + oy + 90, cw / 2 - 2, 18));
                }
            }
        }
        if (conToggle) BotonVistaClima(g, rh);
    }
    void DibujarClimaResumen(Graphics g, float x, float y, float w, float h) {
        var rc = new RectangleF(x, y, w, h);
        var ic = Clima.Actual;
        if (ic == null) { Caja(g, rc, cCaja, 20); using (var f = F(13)) TextoC(g, Idioma.T("Activá el clima en Configuración → Clima para verlo acá."), f, cGris, rc, true, true); return; }
        Superficie(rc, true);
        using (var p = Redondo(rc, 20)) using (var lg = new LinearGradientBrush(rc, Color.FromArgb(40, 140, 230), Color.FromArgb(20, 95, 190), 90f)) g.FillPath(lg, p);
        Icono(g, "\uE81D", rc.X + 20, rc.Y + 22, 12, Color.White);
        using (var f = F(14, true)) TextoC(g, ic.Ciudad, f, Color.White, new RectangleF(rc.X + 32, rc.Y + 11, w - 66, 22), false);
        var rr = new RectangleF(rc.Right - 36, rc.Y + 9, 26, 26); Icono(g, "\uE72C", rr.X + 13, rr.Y + 13, 12, Color.White); Zona(rr, "clima_act");
        iconos.DrawWeatherIcon(g, ic.Kind, rc.X + 46, rc.Y + 74, 40);
        using (var f = new Font(FuenteTexto() == "Segoe UI" ? "Segoe UI Light" : "Segoe UI Variable Display Light", 54, GraphicsUnit.Pixel)) Texto(g, Math.Round(ic.Temp) + "°", f, Color.White, rc.X + 96, rc.Y + 46);
        using (var f = F(15, true)) TextoC(g, Idioma.T(ic.Desc), f, Color.White, new RectangleF(rc.X + 20, rc.Y + 128, w - 28, 22), false);
        // Grilla de datos: sensación, humedad, viento, UV, amanecer/atardecer
        var items = new List<string[]>();
        if (!double.IsNaN(ic.SensTermica)) items.Add(new[] { Idioma.T("Sensación"), Math.Round(ic.SensTermica) + "°" });
        if (ic.Humedad >= 0) items.Add(new[] { Idioma.T("Humedad"), Math.Round(ic.Humedad) + "%" });
        if (ic.Viento >= 0) items.Add(new[] { Idioma.T("Viento"), Math.Round(ic.Viento) + " km/h " + PuntoCardinal(ic.VientoDir) });
        if (ic.UV >= 0) items.Add(new[] { Idioma.T("Índice UV"), Math.Round(ic.UV).ToString() });
        if (ic.Max != null && ic.Max.Length > 0) items.Add(new[] { Idioma.T("Hoy"), Math.Round(ic.Min[0]) + "°…" + Math.Round(ic.Max[0]) + "°" });
        if (ic.Salida != DateTime.MinValue) items.Add(new[] { "\u2191 " + ic.Salida.ToString("H:mm"), "\u2193 " + ic.Puesta.ToString("H:mm") });
        float yy = rc.Y + 162;
        using (var fl = F(12)) using (var fv = F(13, true)) {
            foreach (var it in items) {
                if (yy > rc.Bottom - 40) break;
                Texto(g, it[0], fl, Color.FromArgb(205, 255, 255, 255), rc.X + 20, yy);
                float vw = g.MeasureString(it[1], fv).Width; Texto(g, it[1], fv, Color.White, rc.Right - 20 - vw, yy - 1);
                yy += 26;
            }
        }
        using (var f = F(10.5f)) Texto(g, Idioma.T("Datos de Open-Meteo"), f, Color.FromArgb(160, 255, 255, 255), rc.X + 20, rc.Bottom - 22);
    }
    // ---- Calendario: mes con feriados, recordatorios y eventos de Google; a la derecha, lo del día elegido
    void DibujarCalendario(Graphics g, float x, float y, float w, float h) {
        GoogleCal.Revisar(Secretos.Desproteger(cfg.S("google_ics")));
        var cult = Idioma.Ingles ? System.Globalization.CultureInfo.GetCultureInfo("en-US") : System.Globalization.CultureInfo.GetCultureInfo("es-AR");
        float wm = Math.Min(420, w * 0.62f); var rm = new RectangleF(x, y, wm, h); Caja(g, rm, cCaja, 18);
        string mes = mesVista.ToString("MMMM yyyy", cult); mes = mes.Substring(0, 1).ToUpper() + mes.Substring(1);
        using (var f = F(19, true)) Texto(g, mes, f, Color.White, rm.X + 18, rm.Y + 14);
        var ra = new RectangleF(rm.Right - 84, rm.Y + 12, 32, 32); Icono(g, "\uE76B", ra.X + 16, ra.Y + 16, 14, cGris); Zona(ra, "mes_ant");
        var rs = new RectangleF(rm.Right - 46, rm.Y + 12, 32, 32); Icono(g, "\uE76C", rs.X + 16, rs.Y + 16, 14, cGris); Zona(rs, "mes_sig");
        string[] dsem = Idioma.Ingles ? new[] { "M", "T", "W", "T", "F", "S", "S" } : new[] { "L", "M", "M", "J", "V", "S", "D" };
        float cw = (wm - 24) / 7f, ch = Math.Min((h - 86) / 6f, 46f), gx = rm.X + 12, gy = rm.Y + 54;
        using (var f = F(13, true)) for (int i = 0; i < 7; i++) TextoC(g, dsem[i], f, i >= 5 ? Color.FromArgb(120, 124, 132) : cGris, new RectangleF(gx + i * cw, gy, cw, 18));
        gy += 26;
        int desfase = ((int)mesVista.DayOfWeek + 6) % 7;   // la semana empieza el lunes
        var recs = Recordatorios.Lista(cfg);
        var feriadosMes = FeriadosDe(mesVista.Year);
        for (int i = 0; i < 42; i++) {
            var dia = mesVista.AddDays(i - desfase);
            var rc = new RectangleF(gx + (i % 7) * cw, gy + (i / 7) * ch, cw, ch);
            bool esMes = dia.Month == mesVista.Month, hoy = dia == DateTime.Today, sel = dia == diaSel;
            var circ = new RectangleF(rc.X + cw / 2 - 17, rc.Y + ch / 2 - 17, 34, 34);
            if (hoy) Superficie(circ, true);
            if (hoy) using (var b = new LinearGradientBrush(circ, Color.FromArgb(47, 168, 232), Color.FromArgb(124, 108, 255), 45f)) g.FillEllipse(b, circ);
            else if (sel) using (var pn = new Pen(Color.FromArgb(140, 160, 200, 255), 1.5f)) g.DrawEllipse(pn, circ);
            bool feriado = feriadosMes.ContainsKey(dia);
            Color ct = hoy ? Color.White : !esMes ? Color.FromArgb(70, 72, 80) : feriado ? Color.FromArgb(255, 110, 110) : Color.White;
            using (var f = F(15.5f, hoy)) TextoC(g, dia.Day.ToString(), f, ct, new RectangleF(circ.X, circ.Y, circ.Width, circ.Height));
            // Puntitos: rojo feriado, azul recordatorio, verde evento de Google
            bool esFer = esMes && feriado;
            bool tieneRec = recs.Any(r => r.Cuando.Date == dia), tieneG = GoogleCal.Del(dia).Any();
            int ndots = (esFer ? 1 : 0) + (tieneRec ? 1 : 0) + (tieneG ? 1 : 0);
            float px = rc.X + cw / 2 - (ndots - 1) * 3.5f;
            if (esFer) { using (var b = new SolidBrush(Color.FromArgb(255, 110, 110))) g.FillEllipse(b, px - 2, circ.Bottom + 1, 4, 4); px += 7; }
            if (tieneRec) { using (var b = new SolidBrush(Color.FromArgb(80, 170, 255))) g.FillEllipse(b, px - 2, circ.Bottom + 1, 4, 4); px += 7; }
            if (tieneG) using (var b = new SolidBrush(Color.FromArgb(80, 210, 140))) g.FillEllipse(b, px - 2, circ.Bottom + 1, 4, 4);
            Zona(rc, "dia:" + dia.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        }
        // Panel derecho: el día elegido
        float xr = x + wm + 12, wr = w - wm - 12;
        var rd = new RectangleF(xr, y, wr, h - 58); Caja(g, rd, cCaja, 18);
        string tdia = diaSel.ToString("dddd d 'de' MMM", cult); if (Idioma.Ingles) tdia = diaSel.ToString("ddd, MMM d", cult);
        tdia = tdia.Substring(0, 1).ToUpper() + tdia.Substring(1);
        bool esHoy = diaSel == DateTime.Today;
        // Acotado al panel (y dejando lugar al botón "Hoy" si no es hoy) para que el texto nunca se salga del notch
        float twTit = rd.Width - 36 - (esHoy ? 0 : 64);
        using (var f = F(16.5f, true)) TextoC(g, esHoy ? Idioma.T("Hoy") + " · " + tdia : tdia, f, Color.White, new RectangleF(rd.X + 18, rd.Y + 10, twTit, 44), false, true);
        if (!esHoy) { var rh = new RectangleF(rd.Right - 70, rd.Y + 12, 58, 24); Caja(g, rh, cCaja2, 12); using (var f = F(11.5f, true)) TextoC(g, Idioma.T("Hoy"), f, Color.White, rh); Zona(rh, "hoy"); }
        float yy = rd.Y + 52; int n = 0;
        Action<string, string, Color> item = (hora, txt, col) => {
            if (yy > rd.Bottom - 34) return;
            using (var b = new SolidBrush(col)) g.FillRectangle(b, rd.X + 18, yy + 3, 3, 22);
            using (var f = F(13, true)) Texto(g, hora, f, cGris, rd.X + 28, yy + 4);
            using (var f = F(15)) TextoC(g, txt, f, Color.White, new RectangleF(rd.X + 96, yy, rd.Width - 112, 26), false);
            yy += 34; n++;
        };
        if (feriadosMes.ContainsKey(diaSel)) item(Idioma.T("Feriado"), feriadosMes[diaSel], Color.FromArgb(255, 110, 110));
        foreach (var e in GoogleCal.Del(diaSel)) item(e.TodoElDia ? Idioma.T("Todo el día") : e.Inicio.ToString("H:mm"), e.Titulo, Color.FromArgb(80, 210, 140));
        foreach (var r in recs.Where(r => r.Cuando.Date == diaSel)) item(r.Cuando.ToString("H:mm"), r.Texto, Color.FromArgb(80, 170, 255));
        if (n == 0) using (var f = F(14.5f)) Texto(g, Idioma.T("Nada para este día."), f, cGris, rd.X + 18, yy + 4);
        // Botón de abajo: nuevo recordatorio
        float by = rd.Bottom + 10;
        var rbn = new RectangleF(xr, by, wr, 48); Caja(g, rbn, cCaja, 14);
        Icono(g, "\uE710", rbn.X + 22, rbn.Y + 24, 14, ColorTranslator.FromHtml("#3D9BFF"));
        using (var f = F(12.5f, true)) TextoC(g, Idioma.T("Nuevo recordatorio"), f, Color.White, new RectangleF(rbn.X + 38, rbn.Y, rbn.Width - 42, rbn.Height), false);
        Zona(rbn, "rec_nuevo");
    }
    static Dictionary<DateTime, string> FeriadosDe(int anio) {
        var d = new Dictionary<DateTime, string>();
        foreach (var y in new[] { anio - 1, anio, anio + 1 }) foreach (var kv in Feriados.DelAnioPublico(y)) d[kv.Key] = kv.Value;
        return d;
    }
}
