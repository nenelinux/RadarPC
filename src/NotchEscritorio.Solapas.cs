// Radar PC — notch de escritorio: piezas comunes del diseño y la solapa Calendario.
// Idea general: pocas tarjetas grandes, renglones separados por una línea fina, un círculo de color por ícono y un solo botón de color por solapa.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

public partial class NotchEscritorio {
    void Linea(Graphics g, float x0, float x1, float y) { using (var pn = new Pen(ColorLinea, 1f)) g.DrawLine(pn, x0, y, x1, y); }
    void LineaV(Graphics g, float x, float y0, float y1) { using (var pn = new Pen(ColorLinea, 1f)) g.DrawLine(pn, x, y0, x, y1); }
    Color ColorLinea { get { return TemaH == 1 ? Color.FromArgb(28, 30, 45, 80) : Color.FromArgb(TemaH == 0 ? 26 : 18, 255, 255, 255); } }
    // Ícono dentro de un círculo de su color
    void Circulo(Graphics g, float cx, float cy, float d, string glifo, Color c, float tam) {
        using (var b = new SolidBrush(Color.FromArgb(38, c))) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
        Icono(g, glifo, cx, cy, tam, Mezcla(c, Color.White, 0.25f));
    }
    // Botón principal de la solapa: del color de la solapa, alineado a la derecha. Devuelve su borde izquierdo
    float BotonSolapa(Graphics g, float xd, float y, string glifo, string txt, string zona) {
        using (var f = F(12.5f, true)) {
            float bw = g.MeasureString(txt, f).Width + 46; var r = new RectangleF(xd - bw, y, bw, 34); Caja(g, r, TabCol, 17); Superficie(r, true);
            Icono(g, glifo, r.X + 20, r.Y + 17, 12, Color.White); Texto(g, txt, f, Color.White, r.X + 32, r.Y + 9); Zona(r, zona); return r.X;
        }
    }
    System.Globalization.CultureInfo Cult { get { return System.Globalization.CultureInfo.GetCultureInfo(Idioma.Ingles ? "en-US" : "es-AR"); } }
    static string Mayus(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1); }
    string Mes3(DateTime d) { return d.ToString("MMM", Cult).Replace(".", ""); }

    // ---------------------------------------------------------------- Calendario: a la izquierda el día elegido, a la derecha el mes
    void DibujarCalendario(Graphics g, float x, float y, float w, float h) {
        GoogleCal.Revisar(Secretos.Desproteger(cfg.S("google_ics")));
        var recs = Recordatorios.Lista(cfg); var feriados = FeriadosDe(mesVista.Year); bool esHoy = diaSel == DateTime.Today;
        Color cFer = Color.FromArgb(255, 110, 110), cRec = Color.FromArgb(80, 170, 255), cGoo = Color.FromArgb(80, 210, 140);
        // ---- Día elegido
        float wd = Math.Max(250, w * 0.38f); var rd = new RectangleF(x, y, wd, h); Caja(g, rd, cCaja, 18);
        using (var f = F(54, true)) Texto(g, diaSel.Day.ToString(), f, feriados.ContainsKey(diaSel) ? cFer : Color.White, rd.X + 12, rd.Y + 6);
        float xt = rd.X + (diaSel.Day > 9 ? 88 : 56);
        using (var f = F(15, true)) TextoC(g, esHoy ? Idioma.T("Hoy") : Mayus(diaSel.ToString("dddd", Cult)), f, Color.White, new RectangleF(xt, rd.Y + 20, rd.Right - 74 - xt, 21), false);
        using (var f = F(12.5f)) TextoC(g, (esHoy ? Mayus(diaSel.ToString("dddd", Cult)) + ", " : "") + diaSel.ToString("MMMM", Cult), f, cGris, new RectangleF(xt, rd.Y + 41, rd.Right - 14 - xt, 18), false);
        if (!esHoy) { var rh = new RectangleF(rd.Right - 70, rd.Y + 18, 56, 26); Caja(g, rh, cCaja2, 13); using (var f = F(12, true)) TextoC(g, Idioma.T("Hoy"), f, Color.White, rh); Zona(rh, "hoy"); }
        Linea(g, rd.X + 16, rd.Right - 16, rd.Y + 80);
        float yy = rd.Y + 86, tope = rd.Bottom - 56; int n = 0;
        Action<string, string, Color> item = (hora, txt, col) => {
            if (yy + 40 > tope) return;
            using (var b = new SolidBrush(col)) g.FillEllipse(b, rd.X + 18, yy + 16, 8, 8);
            using (var f = F(13.5f, true)) TextoC(g, txt, f, Color.White, new RectangleF(rd.X + 38, yy + 3, rd.Width - 54, 19), false);
            using (var f = F(11.5f)) TextoC(g, hora, f, cGris, new RectangleF(rd.X + 38, yy + 21, rd.Width - 54, 16), false);
            yy += 42; n++;
        };
        if (feriados.ContainsKey(diaSel)) item(Idioma.T("Feriado"), feriados[diaSel], cFer);
        foreach (var e in GoogleCal.Del(diaSel)) item(e.TodoElDia ? Idioma.T("Todo el día") : e.Inicio.ToString("H:mm"), e.Titulo, cGoo);
        foreach (var r in recs.Where(r => r.Cuando.Date == diaSel)) item(r.Cuando.ToString("H:mm"), r.Texto, cRec);
        if (n == 0) using (var f = F(13)) TextoC(g, Idioma.T("Nada para este día."), f, cGris, new RectangleF(rd.X + 18, yy + 6, rd.Width - 36, 20), false);
        Linea(g, rd.X + 16, rd.Right - 16, rd.Bottom - 50);
        var rn = new RectangleF(rd.X + 6, rd.Bottom - 47, rd.Width - 12, 41); Icono(g, "\uE710", rd.X + 26, rn.Y + 20, 13, cRec);
        using (var f = F(13, true)) TextoC(g, Idioma.T("Nuevo recordatorio"), f, Color.White, new RectangleF(rd.X + 44, rn.Y, rn.Width - 50, 41), false); Zona(rn, "rec_nuevo");
        // ---- Mes
        float xm = x + wd + 12, wm = w - wd - 12; Caja(g, new RectangleF(xm, y, wm, h), cCaja, 18);
        using (var f = F(17, true)) Texto(g, Mayus(mesVista.ToString("MMMM yyyy", Cult)), f, Color.White, xm + 20, y + 13);
        var ra = new RectangleF(xm + wm - 86, y + 9, 34, 32); Icono(g, "\uE76B", ra.X + 17, ra.Y + 16, 13, cGris); Zona(ra, "mes_ant");
        var rs = new RectangleF(xm + wm - 48, y + 9, 34, 32); Icono(g, "\uE76C", rs.X + 17, rs.Y + 16, 13, cGris); Zona(rs, "mes_sig");
        string[] ds = Idioma.Ingles ? new[] { "M", "T", "W", "T", "F", "S", "S" } : new[] { "L", "M", "M", "J", "V", "S", "D" };
        float cw = (wm - 28) / 7f, gx = xm + 14, gy = y + 66; int desfase = ((int)mesVista.DayOfWeek + 6) % 7;   // la semana empieza el lunes
        int semanas = (desfase + DateTime.DaysInMonth(mesVista.Year, mesVista.Month) + 6) / 7; float ch = (y + h - 10 - gy) / semanas;
        using (var f = F(12)) for (int i = 0; i < 7; i++) TextoC(g, ds[i], f, cGris, new RectangleF(gx + i * cw, y + 46, cw, 18));
        for (int i = 0; i < semanas * 7; i++) {
            var dia = mesVista.AddDays(i - desfase); if (dia.Month != mesVista.Month) continue;   // solo los días del mes: se lee más limpio
            var rc = new RectangleF(gx + (i % 7) * cw, gy + (i / 7) * ch, cw, ch); bool hoy = dia == DateTime.Today, sel = dia == diaSel, fer = feriados.ContainsKey(dia), finde = i % 7 >= 5;
            float an = Math.Min(cw - 6, 46), al = Math.Min(ch - 4, 36); var rq = new RectangleF(rc.X + (cw - an) / 2, rc.Y + (ch - al) / 2, an, al);
            if (hoy) Caja(g, rq, TabCol, 12); else if (sel) Caja(g, rq, cCaja2, 12);
            if (hoy) Superficie(rq, true);
            bool tr = recs.Any(r => r.Cuando.Date == dia), tg = GoogleCal.Del(dia).Any(); var pts = new List<Color>(); if (fer) pts.Add(cFer); if (tr) pts.Add(cRec); if (tg) pts.Add(cGoo);
            float sube = pts.Count > 0 ? 3 : 0;
            using (var f = F(14.5f, hoy || sel)) TextoC(g, dia.Day.ToString(), f, hoy ? Color.White : fer ? cFer : finde ? cGris : Color.White, new RectangleF(rq.X, rq.Y - sube, rq.Width, rq.Height));
            for (int k = 0; k < pts.Count; k++) using (var b = new SolidBrush(hoy ? Color.White : pts[k])) g.FillEllipse(b, rc.X + cw / 2 - (pts.Count - 1) * 3.5f + k * 7 - 2, rq.Bottom - 8, 4, 4);
            Zona(rc, "dia:" + dia.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
