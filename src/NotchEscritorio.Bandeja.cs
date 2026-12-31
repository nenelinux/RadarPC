// Radar PC — notch de escritorio: solapa Bandeja (archivos guardados). Parte de la clase NotchEscritorio.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public partial class NotchEscritorio {
    void DibujarBandeja(Graphics g, float x, float y, float w, float h) {
        var todos = BandejaArchivos.Lista();
        var l = Filtrar(todos, it => it.Nombre);
        using (var f = F(16, true)) Texto(g, Idioma.T("Bandeja"), f, Color.White, x + 4, y + 6);
        using (var f = F(12.5f)) using (var ft = F(16, true)) Texto(g, l.Count + " " + Idioma.T(l.Count == 1 ? "archivo" : "archivos"), f, cGris, x + 10 + g.MeasureString(Idioma.T("Bandeja"), ft).Width, y + 10);
        float xa = BotonSolapa(g, x + w, y, "\uE710", Idioma.T("Agregar…"), "band_add");
        var rz = new RectangleF(xa - 42, y, 34, 34); Caja(g, rz, buscando ? TabCol : cCaja, 17); Icono(g, "\uE721", rz.X + 17, rz.Y + 17, 13, Color.White); Zona(rz, "buscar_toggle");
        if (DateTime.UtcNow < destelloHasta) using (var f = F(12)) TextoC(g, "\u2713 " + Idioma.T(destello), f, ColorTranslator.FromHtml("#4CD07D"), new RectangleF(x + w - 420, y, 150, 30), false);
        DibujarCelular(g, new RectangleF(x, y + h - 46, w, 46)); h -= 56;
        float yc = y + 46, hc = h - 46;
        if (DibujarQr(g, x, yc, w, hc)) return;
        if (buscando) { DibujarBarraBusqueda(g, x, y + 42, w); yc = y + 88; hc = h - 88; }
        if (l.Count == 0) { VacioCaja(g, x, yc, w, hc, "\uE7B8", "Arrastrá un archivo o una foto al notch y elegí Bandeja."); return; }
        // Grilla: la vista previa ocupa todo el ancho de la tarjeta y abajo van el nombre y las acciones
        float gap = 12; int cols = Math.Max(1, (int)((w + gap) / (170 + gap))); float cw = (w - (cols - 1) * gap) / cols;
        int fil = Math.Max(1, (int)((hc + gap) / (112 + gap))); if (l.Count > cols * fil) hc -= 26;
        fil = Math.Max(1, (int)((hc + gap) / (108 + gap))); float ch = Math.Min(150, (hc - gap * (fil - 1)) / fil);
        int porPag = cols * fil; int pags = Math.Max(1, (l.Count + porPag - 1) / porPag); bandejaPag = Math.Max(0, Math.Min(bandejaPag, pags - 1));
        var vis = l.Skip(bandejaPag * porPag).Take(porPag).ToList();
        for (int i = 0; i < vis.Count; i++) {
            var it = vis[i]; var r = new RectangleF(x + (i % cols) * (cw + gap), yc + (i / cols) * (ch + gap), cw, ch); Caja(g, r, cCaja, 18);
            var ri = new RectangleF(r.X, r.Y, cw, ch - 46); var mini = BandejaArchivos.Miniatura(it);
            if (mini != null) {
                var cl = g.Clip; using (var p = Redondo(r, 18)) g.SetClip(p); g.SetClip(ri, CombineMode.Intersect);
                float ka = Math.Max(ri.Width / mini.Width, ri.Height / mini.Height), iw = mini.Width * ka, ih = mini.Height * ka;
                g.DrawImage(mini, ri.X + (ri.Width - iw) / 2, ri.Y + (ri.Height - ih) / 2, iw, ih); g.Clip = cl;
            } else {
                var logo = BandejaArchivos.IconoApp(it); float cx = ri.X + cw / 2, cy = ri.Y + ri.Height / 2 + 4;
                if (logo != null) {
                    float lado = Math.Min(44, ri.Height - 14), lw = logo.Width >= logo.Height ? lado : lado * logo.Width / logo.Height, lh = logo.Height >= logo.Width ? lado : lado * logo.Height / logo.Width;
                    var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(logo, cx - lw / 2, cy - lh / 2, lw, lh); g.InterpolationMode = im;
                } else Circulo(g, cx, cy, Math.Min(46, ri.Height - 10), IconoArchivo(it.Nombre), TabCol, 19);
            }
            using (var f = F(12.5f, true)) TextoC(g, it.Nombre, f, Color.White, new RectangleF(r.X + 14, r.Bottom - 43, cw - 28, 18), false);
            using (var f = F(11.5f)) TextoC(g, Tam(it.Tamano), f, cGris, new RectangleF(r.X + 14, r.Bottom - 25, cw - 126, 17), false);
            string[] gl = { "\uE8EA", "\uE838", "\uE74E", "\uE74D" }, zo = { "cel_arch:", "band_carpeta:", "band_exp:", "band_del:" };
            for (int k = 0; k < 4; k++) { var rk = new RectangleF(r.Right - 112 + k * 26, r.Bottom - 29, 26, 24); Icono(g, gl[k], rk.X + 13, rk.Y + 12, 12, k == 0 ? TabCol : cGris); Zona(rk, zo[k] + it.Id); }
            Zona(new RectangleF(r.X, r.Y, cw, ch - 44), "band_open:" + it.Id);
        }
        hc = y + h - yc;
        Paginador(g, x, yc, w, hc, pags, "band_ant", "band_sig");
    }
    void AbrirBandeja(string id) {
        var it = BandejaArchivos.Lista().FirstOrDefault(z => z.Id == id); if (it == null) return;
        try { System.Diagnostics.Process.Start(BandejaArchivos.RutaArchivo(it)); } catch (Exception e) { Log.Error("abrir bandeja: " + e.Message); }
    }
    void AbrirCarpetaBandeja(string id) {
        var it = BandejaArchivos.Lista().FirstOrDefault(z => z.Id == id); if (it == null) return;
        try {
            string ruta = BandejaArchivos.RutaArchivo(it);
            if (System.IO.File.Exists(ruta)) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + ruta + "\"");
            else System.Diagnostics.Process.Start("explorer.exe", "\"" + System.IO.Path.GetDirectoryName(ruta) + "\"");
        } catch (Exception e) { Log.Error("abrir carpeta bandeja: " + e.Message); }
    }
    void ExportarBandeja(string id) {
        var it = BandejaArchivos.Lista().FirstOrDefault(z => z.Id == id); if (it == null) return;
        fijado = true;
        try { using (var d = new SaveFileDialog { FileName = it.Nombre, Filter = Idioma.T("Todos los archivos") + "|*.*" }) if (d.ShowDialog() == DialogResult.OK) { BandejaArchivos.Exportar(it, d.FileName); Destello("Guardado"); } }
        catch (Exception e) { Log.Error("exportar bandeja: " + e.Message); }
        finally { fijado = false; Pintar(); }
    }
    void AgregarABandeja() {
        fijado = true;
        try { using (var d = new OpenFileDialog { Title = Idioma.T("Elegí archivos para la bandeja"), Filter = Idioma.T("Todos los archivos") + "|*.*", Multiselect = true }) if (d.ShowDialog() == DialogResult.OK) { foreach (var f in d.FileNames) try { BandejaArchivos.Guardar(f); } catch { } Destello("Agregado"); } }
        finally { fijado = false; Pintar(); }
    }
}
