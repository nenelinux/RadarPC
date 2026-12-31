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
        using (var f = F(16, true)) using (var f2 = F(12.5f)) { string a = Idioma.T("Casa"); Texto(g, a, f, Color.White, x + 4, y + 4); if (solos.Count > 0) Texto(g, on + " " + Idioma.T("de") + " " + solos.Count + " " + Idioma.T("encendidos") + (Casa.Buscando ? ", " + Idioma.T("actualizando…") : ""), f2, cGris, x + 10 + g.MeasureString(a, f).Width, y + 8); }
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
        // Tarjetas: con pocos dispositivos, 2 columnas anchas; con más, 4. Los grupos ocupan dos columnas y tienen borde de color
        int C = l.Count <= 4 && !l.Any(z => z.Origen == "grupo") ? 2 : 4;
        var paginas = new List<List<KeyValuePair<Dispositivo, int>>>(); var pag = new List<KeyValuePair<Dispositivo, int>>(); int slot = 0;
        foreach (var d in l) {
            int span = d.Origen == "grupo" ? 2 : 1;
            if (span == 2 && slot % C == C - 1) slot++;
            if (slot + span > C * 2) { paginas.Add(pag); pag = new List<KeyValuePair<Dispositivo, int>>(); slot = 0; }
            pag.Add(new KeyValuePair<Dispositivo, int>(d, slot)); slot += span;
        }
        if (pag.Count > 0) paginas.Add(pag);
        int pags = paginas.Count; casaPag = Math.Max(0, Math.Min(casaPag, pags - 1));
        float gap = 12, cw = (w - gap * (C - 1)) / C, ch = (hc - gap) / 2;
        foreach (var kv in paginas[casaPag]) {
            var d = kv.Key; int sl = kv.Value; bool grupo = d.Origen == "grupo";
            var r = new RectangleF(x + (sl % C) * (cw + gap), yc + (sl / C) * (ch + gap), grupo ? cw * 2 + gap : cw, ch);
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
            } else Caja(g, r, cCaja, 18);
            if (prendida) {
                // Encendido: toda la tarjeta se tiñe del color de la luz
                Color ct = d.Tipo == "luz" ? luz : Color.FromArgb(76, 208, 125);
                using (var p = Redondo(r, 18)) { using (var b = new SolidBrush(Color.FromArgb(TemaH == 1 ? 80 : 34 + (int)(26 * Math.Max(0, d.Brillo) / 100f), ct))) Velo(g, b, p); if (!grupo) using (var pn = new Pen(Color.FromArgb(90, ct), 1.2f)) g.DrawPath(pn, p); }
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
                if (prendida) using (var b = new SolidBrush(Color.FromArgb(58, 170, 240))) g.FillPath(b, p);
                else using (var b = new SolidBrush(Hueco(Color.FromArgb(255, 52, 53, 60)))) Velo(g, b, p);
            }
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, prendida ? rs.Right - 19 : rs.X + 3, rs.Y + 3, 16, 16);
            // Nombre y estado
            float anchoTxt = grupo ? r.Width * 0.5f : r.Width - 24; bool larga = !grupo && C == 2; float yn = r.Y + 52; if (larga) { tx = ri.Right + 12; anchoTxt = rs.X - 12 - tx; yn = r.Y + 11; }
            using (var f = F(grupo ? 15f : 13.5f, true)) TextoC(g, d.Nombre, f, d.EnLinea ? Color.White : cGris, new RectangleF(tx, yn, anchoTxt, 21), false);
            string sub = (grupo ? "" : (d.Origen == "wiz" ? "WiZ" : "Smart Life") + ", ") + ((!d.EnLinea ? Idioma.T("Sin conexión") : !d.Encendido ? Idioma.T("Apagada") : d.Brillo >= 0 ? d.Brillo + "%" : Idioma.T("Encendido")).ToLower());
            using (var f = F(11.5f)) TextoC(g, sub, f, cGris, new RectangleF(tx, yn + 20, anchoTxt, 16), false);
            // Colores (luces): en los grupos van a la derecha del nombre
            if (d.Tipo == "luz" && d.EnLinea && ch > 118) {
                var cols = ColoresCasa.Select((c, k) => new { c, k }).Where(z => d.Rgb || z.c.Temp > 0).ToList();
                float tam = grupo || larga ? 18 : 14, paso = grupo || larga ? 28 : 20;
                float dx = grupo ? r.Right - 14 - cols.Count * paso + (paso - tam) : r.X + 12, dy = grupo ? r.Y + 60 : larga ? r.Bottom - 62 : r.Y + 90;
                for (int n = 0; n < cols.Count; n++) {
                    var rd = new RectangleF(dx + n * paso, dy, tam, tam);
                    using (var b = new SolidBrush(cols[n].c.C)) g.FillEllipse(b, rd);
                    using (var pn = new Pen(Tinta(Color.FromArgb(70, 255, 255, 255)))) g.DrawEllipse(pn, rd);
                    Zona(RectangleF.Inflate(rd, 3, 3), "casa_color:" + d.Id + ":" + cols[n].k);
                }
            }
            // Brillo: barra gruesa con perilla, se puede arrastrar
            if (d.Brillo >= 0 && d.EnLinea) {
                var rbar = new RectangleF(r.X + 16, r.Bottom - 22, r.Width - 32, 6);
                BarraVol(g, rbar, d.Brillo, !prendida, d.Tipo == "luz" ? luz : Color.White);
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
