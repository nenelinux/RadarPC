// Radar PC — notch de escritorio: solapa Casa (dispositivos y luces). Parte de la clase NotchEscritorio.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

public partial class NotchEscritorio {
    // C = color del puntito en pantalla; Envio = color puro que se manda a la luz (si no, las luces mezclan blanco y queda rosado)
    class ColorCasa { public Color C, Envio; public int Temp; public ColorCasa(int r, int g, int b, int t, Color envio) { C = Color.FromArgb(r, g, b); Temp = t; Envio = envio; } }
    static readonly ColorCasa[] ColoresCasa = { new ColorCasa(255, 178, 96, 2700, Color.FromArgb(255, 178, 96)), new ColorCasa(255, 228, 196, 4000, Color.FromArgb(255, 228, 196)), new ColorCasa(214, 230, 255, 6000, Color.FromArgb(214, 230, 255)),
        new ColorCasa(255, 70, 70, 0, Color.FromArgb(255, 0, 0)), new ColorCasa(80, 220, 110, 0, Color.FromArgb(0, 255, 0)), new ColorCasa(70, 130, 255, 0, Color.FromArgb(0, 0, 255)), new ColorCasa(170, 90, 255, 0, Color.FromArgb(210, 0, 255)) };
    void DibujarCasa(Graphics g, float x, float y, float w, float h) {
        var l = Casa.Lista; var solos = l.Where(d => d.Origen != "grupo").ToList();
        // Encabezado
        int on = solos.Count(d => d.Encendido && d.EnLinea);
        using (var f = F(13)) TextoC(g, solos.Count == 0 ? "" : on + " " + Idioma.T("de") + " " + solos.Count + " " + Idioma.T("encendidos") + (Casa.Buscando ? "  ·  " + Idioma.T("actualizando…") : ""), f, cGris, new RectangleF(x + 2, y, w - 260, 30), false);
        var rb = new RectangleF(x + w - 34, y, 34, 30); Caja(g, rb, cCaja, 15); Icono(g, "\uE72C", rb.X + 17, rb.Y + 15, 13, Casa.Buscando ? Color.White : cGris); Zona(rb, "casa_buscar");
        float xh = rb.X;
        if (solos.Count > 1) using (var f = F(12.5f, true)) {
            float bw = g.MeasureString(Idioma.T("Grupo"), f).Width + 40;
            var rg = new RectangleF(xh - 8 - bw, y, bw, 30); Caja(g, rg, cCaja, 15);
            Icono(g, "\uE710", rg.X + 17, rg.Y + 15, 12, cGris); Texto(g, Idioma.T("Grupo"), f, Color.White, rg.X + 30, rg.Y + 7); Zona(rg, "casa_grupo");
            xh = rg.X;
        }
        if (on > 0) {
            using (var f = F(12.5f, true)) {
                float bw = g.MeasureString(Idioma.T("Apagar todo"), f).Width + 40;
                var ra = new RectangleF(xh - 8 - bw, y, bw, 30); Caja(g, ra, cCaja, 15);
                Icono(g, "\uE7E8", ra.X + 17, ra.Y + 15, 12, cGris); Texto(g, Idioma.T("Apagar todo"), f, Color.White, ra.X + 30, ra.Y + 7); Zona(ra, "casa_apagar");
            }
        }
        if (Casa.Error != "") using (var f = F(11.5f)) TextoC(g, Casa.Error, f, cRojo, new RectangleF(x + w - 560, y, 300, 30), false);
        float yc = y + 40, hc = h - 40;
        if (solos.Count == 0) {
            var re = new RectangleF(x, yc, w, hc); Caja(g, re, cCaja, 18);
            Icono(g, "\uE82F", re.X + re.Width / 2, re.Y + hc / 2 - 40, 30, cGris);
            using (var f = F(15, true)) TextoC(g, Idioma.T(Casa.Buscando ? "Buscando dispositivos…" : "No encontré dispositivos"), f, Color.White, new RectangleF(re.X, re.Y + hc / 2 - 12, re.Width, 24));
            using (var f = F(12.5f)) TextoC(g, Idioma.T("Las luces WiZ tienen que estar en el mismo wifi que la PC. Para Smart Life completá los datos en Configuración → Casa."), f, cGris, new RectangleF(re.X + 60, re.Y + hc / 2 + 14, re.Width - 120, 40), true, true);
            return;
        }
        // Tarjetas: 4 columnas × 2 filas. Los grupos ocupan dos columnas y tienen borde de color
        var paginas = new List<List<KeyValuePair<Dispositivo, int>>>(); var pag = new List<KeyValuePair<Dispositivo, int>>(); int slot = 0;
        foreach (var d in l) {
            int span = d.Origen == "grupo" ? 2 : 1;
            if (span == 2 && slot % 4 == 3) slot++;
            if (slot + span > 8) { paginas.Add(pag); pag = new List<KeyValuePair<Dispositivo, int>>(); slot = 0; }
            pag.Add(new KeyValuePair<Dispositivo, int>(d, slot)); slot += span;
        }
        if (pag.Count > 0) paginas.Add(pag);
        int pags = paginas.Count; casaPag = Math.Max(0, Math.Min(casaPag, pags - 1));
        float gap = 10, cw = (w - gap * 3) / 4, ch = (hc - gap) / 2;
        foreach (var kv in paginas[casaPag]) {
            var d = kv.Key; int sl = kv.Value; bool grupo = d.Origen == "grupo";
            var r = new RectangleF(x + (sl % 4) * (cw + gap), yc + (sl / 4) * (ch + gap), grupo ? cw * 2 + gap : cw, ch);
            bool prendida = d.Encendido && d.EnLinea;
            Color luz = d.Color ?? Color.FromArgb(255, 214, 120);
            Color a1 = ColorTranslator.FromHtml("#2FA8E8"), a2 = ColorTranslator.FromHtml("#7C6CFF");
            if (grupo) {
                // Grupo: fondo con un tinte azul-violeta y borde degradado
                using (var p = Redondo(r, 18)) {
                    if (TemaH > 0) Velo(g, Pincel(Vidrio(TemaH == 1 ? 1 : 0)), p);
                    else using (var b = new LinearGradientBrush(r, Color.FromArgb(255, 20, 26, 44), Color.FromArgb(255, 26, 20, 44), 0f)) g.FillPath(b, p);
                    using (var b = new LinearGradientBrush(r, a1, a2, 0f)) using (var pn = new Pen(b, 1.6f)) g.DrawPath(pn, p);
                }
            } else Caja(g, r, cCaja, 16);
            if (prendida) {
                // Resplandor del color de la luz
                var c0 = g.Clip; using (var p = Redondo(r, 16)) g.SetClip(p);
                using (var gp = new GraphicsPath()) {
                    var re = new RectangleF(r.X - r.Width * 0.35f, r.Y - r.Height * 0.6f, r.Width * 1.2f, r.Height * 1.3f); gp.AddEllipse(re);
                    using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(d.Tipo == "luz" ? 75 : 45, luz), SurroundColors = new[] { Color.FromArgb(0, luz) } }) g.FillPath(pb, gp);
                }
                g.Clip = c0;
            }
            // Ícono
            var ri = new RectangleF(r.X + 12, r.Y + 12, 34, 34);
            using (var b = new SolidBrush(prendida ? Color.FromArgb(d.Tipo == "luz" ? 235 : 70, d.Tipo == "luz" ? luz : Color.FromArgb(76, 208, 125)) : Hueco(Color.FromArgb(255, 34, 35, 40)))) using (var pe = new GraphicsPath()) { pe.AddEllipse(ri); if (prendida) g.FillPath(b, pe); else Velo(g, b, pe); }
            if (prendida && d.Tipo == "luz") Superficie(ri, true);
            Icono(g, grupo ? "\uE80A" : d.Tipo == "luz" ? "\uE82F" : "\uE7E8", ri.X + 17, ri.Y + 17, 15, prendida ? (d.Tipo == "luz" ? Color.FromArgb(40, 30, 10) : Color.White) : cGris);
            float tx = r.X + 12;
            if (grupo) {
                // Etiqueta "GRUPO" al lado del ícono
                using (var f = F(10.5f, true)) {
                    string et = Idioma.T("GRUPO") + " · " + d.Miembros.Count;
                    float ew = g.MeasureString(et, f).Width + 14;
                    var re = new RectangleF(ri.Right + 10, ri.Y + 7, ew, 20);
                    using (var p = Redondo(re, 10)) using (var b = new LinearGradientBrush(re, Color.FromArgb(90, a1), Color.FromArgb(90, a2), 0f)) g.FillPath(b, p);
                    TextoC(g, et, f, Color.White, re);
                }
            }
            // Interruptor
            var rs = new RectangleF(r.Right - 52, r.Y + 18, 40, 22);
            using (var p = Redondo(rs, 11)) {
                if (prendida) using (var b = new LinearGradientBrush(rs, a1, a2, 0f)) g.FillPath(b, p);
                else using (var b = new SolidBrush(Hueco(Color.FromArgb(255, 52, 53, 60)))) Velo(g, b, p);
            }
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, prendida ? rs.Right - 19 : rs.X + 3, rs.Y + 3, 16, 16);
            // Nombre y estado
            float anchoTxt = grupo ? r.Width * 0.5f : r.Width - 24;
            using (var f = F(grupo ? 15f : 13.5f, true)) TextoC(g, d.Nombre, f, d.EnLinea ? Color.White : cGris, new RectangleF(tx, r.Y + 52, anchoTxt, 21), false);
            string sub = (grupo ? "" : (d.Origen == "wiz" ? "WiZ" : "Smart Life") + "  ·  ") + (!d.EnLinea ? Idioma.T("Sin conexión") : !d.Encendido ? Idioma.T("Apagada") : d.Brillo >= 0 ? d.Brillo + "%" : Idioma.T("Encendido"));
            using (var f = F(11.5f)) TextoC(g, sub, f, cGris, new RectangleF(tx, r.Y + 72, anchoTxt, 16), false);
            // Colores (luces): en los grupos van a la derecha del nombre
            if (d.Tipo == "luz" && d.EnLinea && ch > 118) {
                var cols = ColoresCasa.Select((c, k) => new { c, k }).Where(z => d.Rgb || z.c.Temp > 0).ToList();
                float tam = grupo ? 18 : 14, paso = grupo ? 26 : 20;
                float dx = grupo ? r.Right - 14 - cols.Count * paso + (paso - tam) : r.X + 12, dy = grupo ? r.Y + 60 : r.Y + 90;
                for (int n = 0; n < cols.Count; n++) {
                    var rd = new RectangleF(dx + n * paso, dy, tam, tam);
                    using (var b = new SolidBrush(cols[n].c.C)) g.FillEllipse(b, rd);
                    using (var pn = new Pen(Tinta(Color.FromArgb(70, 255, 255, 255)))) g.DrawEllipse(pn, rd);
                    Zona(RectangleF.Inflate(rd, 3, 3), "casa_color:" + d.Id + ":" + cols[n].k);
                }
            }
            // Brillo: barra gruesa con perilla, se puede arrastrar
            if (d.Brillo >= 0 && d.EnLinea) {
                var rbar = new RectangleF(r.X + 14, r.Bottom - 22, r.Width - 28, 12);
                float k = Math.Max(0, Math.Min(1, d.Brillo / 100f));
                using (var p = Redondo(rbar, 6)) using (var b = new SolidBrush(Hueco(Color.FromArgb(255, 46, 47, 54)))) Velo(g, b, p);
                if (prendida) {
                    var rl = new RectangleF(rbar.X, rbar.Y, Math.Max(12, rbar.Width * k), rbar.Height);
                    using (var p = Redondo(rl, 6)) using (var b = new LinearGradientBrush(new RectangleF(rbar.X - 1, rbar.Y, rbar.Width + 2, rbar.Height), Color.FromArgb(170, d.Tipo == "luz" ? luz : Color.White), d.Tipo == "luz" ? luz : Color.White, 0f)) g.FillPath(b, p);
                }
                float kx = rbar.X + Math.Max(9, Math.Min(rbar.Width - 9, rbar.Width * k));
                using (var b = new SolidBrush(Color.FromArgb(80, 0, 0, 0))) g.FillEllipse(b, kx - 10, rbar.Y + rbar.Height / 2 - 9, 20, 20);
                using (var b = new SolidBrush(prendida ? Color.White : Color.FromArgb(255, 110, 112, 120))) g.FillEllipse(b, kx - 9, rbar.Y + rbar.Height / 2 - 10, 18, 18);
                barrasCasa.Add(new KeyValuePair<RectangleF, Dispositivo>(rbar, d));
                Zona(RectangleF.Inflate(rbar, 4, 8), "casa_barra");
            }
            Zona(r, "casa:" + d.Id);
        }
        if (pags > 1) {
            using (var f = F(11.5f)) TextoC(g, (casaPag + 1) + " / " + pags, f, cGris, new RectangleF(x + w - 330, y, 60, 30));
            var ra = new RectangleF(x + w - 380, y, 30, 30); Icono(g, "\uE76B", ra.X + 15, ra.Y + 15, 11, cGris); Zona(ra, "casa_pag-");
            var rn = new RectangleF(x + w - 270, y, 30, 30); Icono(g, "\uE76C", rn.X + 15, rn.Y + 15, 11, cGris); Zona(rn, "casa_pag+");
        }
    }
}
