// Radar PC — notch de escritorio: volumen general, salida de audio y volumen por aplicación (solapa Sistema).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

public partial class NotchEscritorio {
    List<Mezclador.App> mezApps; bool mezLeyendo; DateTime mezUlt = DateTime.MinValue; int mezPag;
    readonly List<KeyValuePair<RectangleF, string>> barrasMez = new List<KeyValuePair<RectangleF, string>>();   // "*" = volumen general
    string mezArr; RectangleF mezRect; DateTime mezTocado = DateTime.MinValue;
    const float ALTO_SONIDO = 147;   // fijo, para que lo de abajo no se corra cuando una aplicación empieza o deja de sonar

    // Lo llama el reloj de la solapa Sistema: solo se lee mientras está abierta
    void TickMezcla() {
        if (mezLeyendo || mezArr != null || (DateTime.UtcNow - mezUlt).TotalMilliseconds < 1000) return;
        mezLeyendo = true; mezUlt = DateTime.UtcNow; var desde = DateTime.UtcNow;
        System.Threading.ThreadPool.QueueUserWorkItem(_ => {
            var l = Mezclador.Leer();
            try { BeginInvoke((Action)(() => {
                mezLeyendo = false;
                if (l == null) { if (mezApps == null) mezApps = new List<Mezclador.App>(); return; }
                if (mezArr != null || mezTocado > desde.AddMilliseconds(-400)) return;   // se tocó mientras leía: lo leído ya es viejo
                // El orden no cambia mientras está abierta: primero lo que ya estaba, después lo nuevo (lo que suena antes, los sonidos de Windows al final)
                var antes = mezApps ?? new List<Mezclador.App>();
                mezApps = l.OrderBy(z => z.Sistema).ThenBy(z => { int i = antes.FindIndex(q => q.Clave == z.Clave); return i < 0 ? 999 : i; }).ThenByDescending(z => z.Sonando).ThenBy(z => z.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
                Pintar();
            })); } catch { mezLeyendo = false; }
        });
    }
    bool EmpezarMezcla(PointF p) {
        foreach (var b in barrasMez) { var r = b.Key; if (p.X < r.Left - 8 || p.X > r.Right + 8 || p.Y < r.Top - 12 || p.Y > r.Bottom + 12) continue; mezArr = b.Value; mezRect = r; MoverMezcla(p); return true; }
        return false;
    }
    void MoverMezcla(PointF p) {
        int v = (int)Math.Round(Math.Max(0, Math.Min(1, (p.X - mezRect.Left) / mezRect.Width)) * 100); mezTocado = DateTime.UtcNow;
        if (mezArr == "*") { if (v != volC || mudoC) { Audio.Fijar(v); volC = v; mudoC = false; audioLeido = DateTime.UtcNow; } }
        else { var a = mezApps == null ? null : mezApps.FirstOrDefault(z => z.Clave == mezArr); if (a != null && (a.Volumen != v || a.Mudo)) { a.Volumen = v; a.Mudo = false; Mezclador.Poner(a.Clave, v, false); } }
        Pintar();
    }
    void AccionSonido(string z) {
        if (z == "mez_ant") { mezPag = Math.Max(0, mezPag - 1); Pintar(); return; }
        if (z == "mez_sig") { mezPag++; Pintar(); return; }
        if (!z.StartsWith("mez_mudo:") || mezApps == null) return;
        var a = mezApps.FirstOrDefault(q => q.Clave == z.Substring(9)); if (a == null) return;
        a.Mudo = !a.Mudo; mezTocado = DateTime.UtcNow; Mezclador.Poner(a.Clave, a.Volumen, a.Mudo); Pintar();
    }
    void LeerAudioNotch() { if (audioLeido == DateTime.MinValue) { audioLeido = DateTime.UtcNow; volC = Audio.Volumen(); mudoC = Audio.Silenciado(); salidaC = Audio.Actual(); } }

    // Barra de volumen con su perilla. Devuelve el rectángulo que se puede arrastrar
    void BarraVol(Graphics g, RectangleF r, int v, bool mudo, Color lleno) {
        float k = Math.Max(0, Math.Min(100, v)) / 100f;
        Caja(g, r, sobreFoto ? Color.FromArgb(90, 255, 255, 255) : Color.FromArgb(70, 72, 80), 2.5f);
        if (k > 0) using (var p = Redondo(new RectangleF(r.X, r.Y, Math.Max(5, r.Width * k), r.Height), 2.5f)) using (var b = new SolidBrush(mudo ? Color.FromArgb(120, 125, 130, 140) : lleno)) g.FillPath(b, p);
        using (var b = new SolidBrush(TemaH == 1 && !sobreFoto ? Color.FromArgb(40, 52, 78) : Color.White)) g.FillEllipse(b, r.X + r.Width * k - 6.5f, r.Y + r.Height / 2 - 6.5f, 13, 13);
    }
    void DibujarSonido(Graphics g, float x, float y, float w) {
        LeerAudioNotch();
        var l = mezApps ?? new List<Mezclador.App>(); int porPag = 4, pags = Math.Max(1, (l.Count + porPag - 1) / porPag); mezPag = Math.Max(0, Math.Min(mezPag, pags - 1));
        using (var f = F(12.5f, true)) Texto(g, Idioma.T("Sonido"), f, Color.White, x, y);
        if (pags > 1) {
            using (var f = F(12)) TextoC(g, (mezPag + 1) + " / " + pags, f, cGris, new RectangleF(x + w - 74, y - 1, 44, 20));
            var ra = new RectangleF(x + w - 98, y - 4, 26, 24); Icono(g, "\uE76B", ra.X + 13, ra.Y + 12, 10, cGris); Zona(ra, "mez_ant");
            var rn = new RectangleF(x + w - 28, y - 4, 26, 24); Icono(g, "\uE76C", rn.X + 13, rn.Y + 12, 10, cGris); Zona(rn, "mez_sig");
        }
        y += 23;
        // General + salida de audio
        Caja(g, new RectangleF(x, y, w, 124), cCaja, 18);   // todo el sonido en una sola tarjeta
        var r = new RectangleF(x + 4, y + 2, w - 8, 42); float cy = r.Y + 21;
        var rsal = new RectangleF(r.Right - 246, r.Y + 5, 242, 32);
        FilaVol(g, new RectangleF(r.X, r.Y, rsal.X - 8 - r.X, 42), Idioma.T("General"), null, "\uE7F4", volC, mudoC, "*", "mute");
        Caja(g, rsal, cCaja2, 12); Icono(g, "\uE7F5", rsal.X + 18, cy, 14, cGris);
        using (var f = F(12.5f)) TextoC(g, salidaC == "" ? Idioma.T("Sin salida de audio") : salidaC, f, Color.White, new RectangleF(rsal.X + 34, rsal.Y, rsal.Width - 60, rsal.Height), false);
        Icono(g, "\uE70D", rsal.Right - 17, cy, 10, cGris); Zona(rsal, "salida");
        y += 46; Linea(g, x + 16, x + w - 16, y);
        if (l.Count == 0) {
            var rv = new RectangleF(x, y, w, 78);
            using (var f = F(12.5f)) TextoC(g, Idioma.T(mezApps == null ? "Buscando aplicaciones con sonido…" : "Cuando una aplicación use el sonido, vas a poder cambiarle el volumen acá"), f, cGris, rv);
            return;
        }
        if (l.Count > 2) LineaV(g, x + w / 2, y + 10, y + 68);
        // Con una o dos aplicaciones van a todo el ancho; con más, en dos columnas
        bool ancha = l.Count <= 2; float cw = ancha ? w - 8 : (w - 8) / 2; var vis = l.Skip(mezPag * porPag).Take(porPag).ToList();
        for (int i = 0; i < vis.Count; i++) {
            var a = vis[i]; var ra = new RectangleF(x + 4 + (ancha ? 0 : (i % 2) * cw), y + 1 + (ancha ? i : i / 2) * 38, cw, 38);
            if (ancha ? i == 1 : i == 2) Linea(g, x + 16, x + w - 16, ra.Y);
            FilaVol(g, ra, a.Nombre, a.Icono, a.Sistema ? "\uE7F4" : "\uE767", a.Volumen, a.Mudo, a.Clave, "mez_mudo:" + a.Clave);
        }
    }
    // Ícono, nombre, barra, porcentaje y silencio
    void FilaVol(Graphics g, RectangleF r, string nombre, Bitmap ico, string glifo, int vol, bool mudo, string clave, string zonaMudo) {
        float cy = r.Y + r.Height / 2, nx = r.X + 40, nw = r.Width > 500 ? 150 : 98;
        if (ico != null) lock (ico) { var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(ico, r.X + 12, cy - 10, 20, 20); g.InterpolationMode = im; }
        else Icono(g, glifo, r.X + 22, cy, 14, cGris);
        using (var f = F(12.5f)) TextoC(g, nombre, f, Color.White, new RectangleF(nx, r.Y, nw, r.Height), false);
        var rm = new RectangleF(r.Right - 36, cy - 14, 28, 28); Icono(g, mudo ? "\uE74F" : "\uE767", rm.X + 14, cy, 14, mudo ? cGris : Color.White); Zona(rm, zonaMudo);
        using (var f = F(12.5f, true)) { string s = Math.Max(0, vol) + "%"; float sw = g.MeasureString(s, f).Width; Texto(g, s, f, mudo ? cGris : Color.White, rm.X - 4 - sw, cy - 8); }
        var rb = new RectangleF(nx + nw + 12, cy - 2.5f, rm.X - 54 - (nx + nw + 12), 5); if (rb.Width < 20) return;
        BarraVol(g, rb, vol, mudo, TabCol); barrasMez.Add(new KeyValuePair<RectangleF, string>(rb, clave));
    }
}
