// Radar PC — tema del notch: Negro clásico, Horizonte (claro), Horizonte gris y Horizonte negro.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

public partial class NotchEscritorio {
    int TemaH = 0;       // 0 = clásico, 1 = Horizonte, 2 = gris, 3 = negro
    bool sobreFoto;      // dibujando encima de una carátula: las letras quedan blancas
    // Lee la opción "notch_tema". "widget" = el mismo que tenga el widget de escritorio
    void ActualizarTema() {
        string e = cfg.S("notch_tema"); if (e == "widget") e = cfg.S("estilo_panel");
        bool tv = e == "transparente", tb = e == "barra" || tv; if (tv != temaVidrio) { temaVidrio = tv; barraVista = false; marcoSucio = true; cuerpoClave = null; } if (tb != temaBarra) { temaBarra = tb; marcoSucio = true; cuerpoClave = null; }
        int n = tb ? (barraClara ? 1 : 3) : e == "horizonte" ? 1 : e == "horizonte_gris" ? 2 : e == "horizonte_negro" ? 3 : 0;
        iconos.Claro = n == 1;
        if (n == TemaH) return;
        TemaH = n; marcoSucio = true;
    }
    // ---- Superficies: en la versión clara las letras son oscuras, salvo sobre un botón o tarjeta de color
    readonly List<KeyValuePair<RectangleF, bool>> superficies = new List<KeyValuePair<RectangleF, bool>>();
    void Superficie(RectangleF r, bool oscura) { if (TemaH == 1) superficies.Add(new KeyValuePair<RectangleF, bool>(r, oscura)); }
    bool SobreOscuro(float x, float y) {
        for (int i = superficies.Count - 1; i >= 0; i--) if (superficies[i].Key.Contains(x, y)) return superficies[i].Value;
        return false;
    }
    Color Tinta(Color c, float x, float y) { return TemaH == 0 || sobreFoto || (TemaH == 1 && SobreOscuro(x, y)) ? c : Tinta(c); }
    Color Tinta(Color c) {
        if (TemaH == 0 || sobreFoto) return c;
        int mx = Math.Max(c.R, Math.Max(c.G, c.B)), mn = Math.Min(c.R, Math.Min(c.G, c.B)); bool neutro = mx - mn < 24;
        if (TemaH == 1) {
            if (!neutro) return Mezcla(c, Color.FromArgb(c.A, 20, 24, 40), 0.34f);
            return mn > 205 ? Color.FromArgb(c.A, 26, 32, 46) : mn > 110 ? Color.FromArgb(c.A, 80, 91, 112) : mx > 60 ? Color.FromArgb(c.A, 150, 160, 180) : c;
        }
        if (!neutro) return temaBarra ? Mezcla(c, Color.FromArgb(c.A, 255, 255, 255), (float)Math.Min(0.64, 0.12 + 1.9 * Luz(colBarra))) : c;   // que el color del ícono no se pierda contra el de la barra
        if (temaBarra) return mn > 110 && mx < 200 ? Color.FromArgb(c.A, 234, 234, 238) : mx > 60 && mx < 110 ? Color.FromArgb(130, 255, 255, 255) : c;
        if (mx > 60 && mx < 110) return Color.FromArgb(110, 255, 255, 255);
        return mn > 110 && mx < 200 ? (TemaH == 2 ? Color.FromArgb(c.A, 208, 215, 227) : Color.FromArgb(c.A, 178, 186, 200)) : c;
    }
    // Fondo de tarjetas y botones: los grises fijos del tema clásico pasan a vidrio
    Color Vidrio(int nivel) { int[] a = temaBarra ? (barraClara ? new[] { 120, 190 } : temaVidrio ? new[] { 32, 54 } : new[] { 30, 50 }) : TemaH == 1 ? new[] { 172, 235 } : TemaH == 2 ? new[] { 22, 34 } : new[] { 16, 26 }; return Color.FromArgb(a[nivel], 255, 255, 255); }
    // Horizonte gris y negro: con la mezcla de alta calidad Windows aclara mucho un velo blanco transparente (un 7 % sobre negro termina en gris 76
    // en vez de 24), así que los fondos de tarjetas y botones se pintan con la mezcla simple. Las letras siguen con la de alta calidad.
    void SinAclarar(Graphics g) { if (TemaH >= 2) g.CompositingQuality = CompositingQuality.HighSpeed; }
    void Velo(Graphics g, Brush b, GraphicsPath p) { var q = g.CompositingQuality; if (!sobreFoto) SinAclarar(g); g.FillPath(b, p); g.CompositingQuality = q; }
    static bool GrisFijo(Color c) { int mx = Math.Max(c.R, Math.Max(c.G, c.B)), mn = Math.Min(c.R, Math.Min(c.G, c.B)); return c.A == 255 && mx < 85 && mx - mn < 14; }
    // Pistas, interruptores apagados y botones chicos que van DENTRO de una tarjeta
    Color Hueco(Color c) { return TemaH == 0 ? c : TemaH == 1 ? Color.FromArgb(38, 40, 60, 100) : Color.FromArgb(40, 255, 255, 255); }
    // El mismo vidrio, pero opaco: los cuadros de texto de Windows no pueden ser transparentes
    Color Solido(Color capa, float y) {
        if (TemaH == 0) return capa;
        if (Bajo) y -= SUBE; var cielo = temaVidrio ? FondoEn(y) : temaBarra ? colBarra : Mezcla(DashPanel.ColorNotch(TemaH - 1, 0), DashPanel.ColorNotch(TemaH - 1, 1), Math.Max(0, Math.Min(1, y / Math.Max(1, Alto()))));
        return Mezcla(cielo, Color.FromArgb(255, capa.R, capa.G, capa.B), capa.A / 255f);
    }
    Color LetraCampo { get { return TemaH == 1 ? Color.FromArgb(26, 32, 46) : Color.White; } }
    bool SoloCaratula { get { return modoAviso && avisoMusica; } }   // el aviso de canción lo llena la carátula: nada claro en los bordes
    Brush PincelCuerpo(float H) {
        if (TemaH == 0 || SoloCaratula) return new SolidBrush(cFondo); if (temaBarra) return new SolidBrush(temaVidrio && paraVestir && tela != null && nivelV < 2 ? Color.White : colBarra);
        return new LinearGradientBrush(new PointF(0, -2), new PointF(0, H + 2), DashPanel.ColorNotch(TemaH - 1, 0), DashPanel.ColorNotch(TemaH - 1, 1));
    }
    void Paisaje(Graphics g, float W, float H, float r) {
        if (SoloCaratula || temaBarra) return;
        if (TemaH == 0) { using (var c = FormaCuerpo(W, H, r)) CieloVivoFondo(g, c, W, H); return; }
        var ic = Clima.Actual;
        using (var c = FormaCuerpo(W, H, r)) iconos.EscenaNotch(g, c, new RectangleF(OREJA, 0, W - OREJA * 2, H), ic != null ? ic.Kind : 0, TemaH - 1, H > 60 ? 0 : 1);
    }
    // Tarjeta del clima actual con el paisaje (en lugar del degradé azul)
    void TarjetaPaisaje(Graphics g, RectangleF rc, int kind) {
        using (var p = Redondo(rc, 20)) using (var lg = new LinearGradientBrush(new PointF(0, rc.Y - 1), new PointF(0, rc.Bottom + 1), DashPanel.ColorNotch(TemaH - 1, 0), DashPanel.ColorNotch(TemaH - 1, 1))) {
            g.FillPath(lg, p); iconos.EscenaNotch(g, p, rc, kind, TemaH - 1, 2);
        }
    }
}
