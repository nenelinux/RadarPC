// Radar PC — notch de escritorio: letra de la canción en la barra chica (parte de la clase NotchEscritorio).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public partial class NotchEscritorio {
    // Notch dedicado a la letra: solo aparece (con la barra chica + letra) en el monitor que no estás usando mientras hay música con letra.
    void RevisarSoloLetra() {
        if (IsDisposed || Disposing) { if (tMouse != null) tMouse.Stop(); return; }
        if (!Habilitado || enJuego) { if (Visible && visObj == 1) OcultarSuave(); RevisarLetra(); return; }
        bool quiere = LetraActiva;
        if (quiere) { try { if (Debajo.HayMaximizada(Monitor().Bounds, IsHandleCreated ? Handle : IntPtr.Zero)) quiere = false; } catch { } }
        if (quiere) { if (!Visible || visObj == 0) { escondido = false; MostrarSuave(); } }
        else { if (Visible && visObj == 1) OcultarSuave(); }
        RevisarLetra();
    }
    void RevisarLetra() {
        bool la = LetraActiva;
        letraObj = la ? 1f : 0f;
        if (la) {
            var ma = Media.Actual;   // capturar: el hilo de la música puede ponerlo en null en cualquier momento
            var l = ma != null ? Media.LineasLetra(ma.Pos) : null;
            string linea = l != null && l.Length > 0 ? (l[0] ?? "") : "";
            if (linea != letraActual) { letraSaliente = letraActual; letraActual = linea; letraCambio = DateTime.UtcNow; }
        } else { if (letraActual != "") letraSaliente = letraActual; letraActual = la ? letraActual : letraActual; }
        bool animando = Math.Abs(letraK - letraObj) > 0.001f || (DateTime.UtcNow - letraCambio).TotalMilliseconds < 420;
        if (animando && !tLetra.Enabled) { letraTick = DateTime.UtcNow; tLetra.Start(); }
    }
    void AnimarLetra() {
        var ahora = DateTime.UtcNow; float dt = (float)(ahora - letraTick).TotalSeconds; letraTick = ahora;
        float v = dt / 0.26f;
        letraK = letraObj > letraK ? Math.Min(letraObj, letraK + v) : Math.Max(letraObj, letraK - v);
        if (t < 0.03f && !modoAviso) PintarRapido();
        if (Math.Abs(letraK - letraObj) < 0.001f && (ahora - letraCambio).TotalMilliseconds > 420) { letraK = letraObj; tLetra.Stop(); }
    }
    void DibujarLetraColapsada(Graphics g, float W) {
        if (letraK <= 0.01f) return;
        float ext = AltoLetra * Suave(letraK);
        var cl = g.Clip; g.SetClip(new RectangleF(OREJA, CH - 2, W - OREJA * 2, ext + 2));
        float f = (float)Math.Max(0, Math.Min(1, (DateTime.UtcNow - letraCambio).TotalSeconds / 0.28));
        string prox = "";
        try { var l = Media.LineasLetra(Media.Actual.Pos); if (l != null && l.Length > 1) prox = l[1] ?? ""; } catch { }
        float topY = CH + ext * 0.30f - 13;   // línea actual (grande)
        float proxY = CH + ext * 0.74f - 9;    // próxima línea (chica, gris)
        float anchoTxt = W - OREJA * 2 - 28;
        if (f < 1f && !string.IsNullOrEmpty(letraSaliente)) using (var fs = FuenteLetra(g, letraSaliente, anchoTxt, 16.5f, 10.5f, true)) {
            int a0 = (int)(140 * (1 - f) * letraK);
            TextoC(g, letraSaliente, fs, Color.FromArgb(a0, 225, 227, 232), new RectangleF(OREJA + 14, topY - f * 12, anchoTxt, 26));
        }
        string actual = string.IsNullOrEmpty(letraActual) ? "\u266A" : letraActual;
        using (var fa = FuenteLetra(g, actual, anchoTxt, 16.5f, 10.5f, true)) {
            int a1 = (int)(240 * letraK * Math.Min(1f, f + 0.15f));
            TextoC(g, actual, fa, Color.FromArgb(a1, 234, 236, 242), new RectangleF(OREJA + 14, topY + (1 - f) * 12, anchoTxt, 26));
        }
        if (!string.IsNullOrEmpty(prox)) using (var fp = FuenteLetra(g, prox, anchoTxt, 12.5f, 9f, false)) {
            int ap = (int)(130 * letraK * Math.Min(1f, f + 0.15f));
            TextoC(g, prox, fp, Color.FromArgb(ap, 170, 173, 182), new RectangleF(OREJA + 14, proxY, anchoTxt, 20));
        }
        g.Clip = cl;
    }
    // Devuelve una fuente (cacheada) achicada lo justo para que el texto entre en el ancho dado (hasta un mínimo).
    // IMPORTANTE: devuelve Fuente (no Font) para que el "using" del que la llama no descarte la fuente compartida del cache.
    Fuente FuenteLetra(Graphics g, string txt, float ancho, float baseSz, float minSz, bool bold) {
        var fo = F(baseSz, bold);
        try {
            float w = g.MeasureString(txt, fo).Width;
            if (w > ancho && w > 1) {
                float sz = Math.Max(minSz, baseSz * ancho / w);
                sz = (float)Math.Round(sz * 2) / 2f;   // pasos de 0,5 px para no llenar el cache de fuentes
                fo = F(sz, bold);
            }
        } catch { }
        return fo;
    }
}
