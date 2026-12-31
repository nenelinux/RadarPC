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
        using (var f = F(13)) TextoC(g, todos.Count == 0 ? Idioma.T("Bandeja vacía") : l.Count + " " + Idioma.T(l.Count == 1 ? "archivo" : "archivos"), f, cGris, new RectangleF(x + 2, y, w - 260, 30), false);
        using (var f = F(12.5f, true)) {
            float ba = g.MeasureString(Idioma.T("Agregar…"), f).Width + 44;
            var raAdd = new RectangleF(x + w - ba, y, ba, 32); Caja(g, raAdd, ColTab["bandeja"], 15);
            Icono(g, "\uE710", raAdd.X + 18, raAdd.Y + 16, 12, Color.White); Texto(g, Idioma.T("Agregar…"), f, Color.White, raAdd.X + 32, raAdd.Y + 8); Zona(raAdd, "band_add");
            var rz = new RectangleF(raAdd.X - 8 - 34, y, 34, 32); Caja(g, rz, buscando ? ColTab["bandeja"] : cCaja, 15); Icono(g, "\uE721", rz.X + 17, rz.Y + 16, 13, Color.White); Zona(rz, "buscar_toggle");
        }
        if (DateTime.UtcNow < destelloHasta) using (var f = F(12)) TextoC(g, "\u2713 " + Idioma.T(destello), f, ColorTranslator.FromHtml("#4CD07D"), new RectangleF(x + w - 420, y, 150, 30), false);
        float yc = y + 42, hc = h - 42;
        if (buscando) { DibujarBarraBusqueda(g, x, y + 42, w); yc = y + 88; hc = h - 88; }
        if (l.Count == 0) { VacioCaja(g, x, yc, w, hc, "\uE7B8", "Arrastrá un archivo o una foto al notch y elegí Bandeja."); return; }
        // grilla de tarjetas con miniatura
        float gap = 10, cw = 150, ch = 130;
        int cols = Math.Max(1, (int)((w + gap) / (cw + gap))); cw = (w - (cols - 1) * gap) / cols;
        int fil = Math.Max(1, (int)((hc - 10) / (ch + gap)));
        int porPag = cols * fil; int pags = Math.Max(1, (l.Count + porPag - 1) / porPag); bandejaPag = Math.Max(0, Math.Min(bandejaPag, pags - 1));
        var vis = l.Skip(bandejaPag * porPag).Take(porPag).ToList();
        for (int i = 0; i < vis.Count; i++) {
            var it = vis[i]; var r = new RectangleF(x + (i % cols) * (cw + gap), yc + (i / cols) * (ch + gap), cw, ch);
            Caja(g, r, cCaja, 14);
            var rimg = new RectangleF(r.X + 8, r.Y + 8, r.Width - 16, r.Height - 54);
            var mini = BandejaArchivos.Miniatura(it);
            if (mini != null) {
                using (var p = Redondo(rimg, 10)) { var cl = g.Clip; g.SetClip(p);
                    float ka = Math.Max(rimg.Width / mini.Width, rimg.Height / mini.Height), iw = mini.Width * ka, ih = mini.Height * ka;
                    g.DrawImage(mini, rimg.X + (rimg.Width - iw) / 2, rimg.Y + (rimg.Height - ih) / 2, iw, ih); g.Clip = cl; }
            } else {
                Caja(g, rimg, cCaja2, 10);
                var logo = BandejaArchivos.IconoApp(it);
                if (logo != null) {
                    float lado = Math.Min(54, Math.Min(rimg.Width, rimg.Height) - 20);
                    float lw = logo.Width >= logo.Height ? lado : lado * logo.Width / logo.Height;
                    float lh = logo.Height >= logo.Width ? lado : lado * logo.Height / logo.Width;
                    var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(logo, rimg.X + (rimg.Width - lw) / 2, rimg.Y + (rimg.Height - lh) / 2 - 6, lw, lh);
                    g.InterpolationMode = im;
                } else Icono(g, IconoArchivo(it.Nombre), rimg.X + rimg.Width / 2, rimg.Y + rimg.Height / 2, 26, cGris);
                string ext = (System.IO.Path.GetExtension(it.Nombre) ?? "").TrimStart('.').ToUpperInvariant();
                if (ext != "") using (var fe = F(9.5f, true)) {
                    float ew = g.MeasureString(ext, fe).Width + 14;
                    var re = new RectangleF(rimg.X + (rimg.Width - ew) / 2, rimg.Bottom - 20, ew, 16);
                    Superficie(re, true);
                    using (var b = new SolidBrush(Color.FromArgb(150, 20, 20, 24))) using (var pa = Redondo(re, 8)) g.FillPath(b, pa);
                    TextoC(g, ext, fe, Color.FromArgb(220, 230, 230, 236), re, false);
                }
            }
            using (var f = F(12.5f, true)) TextoC(g, it.Nombre, f, Color.White, new RectangleF(r.X + 10, r.Bottom - 42, r.Width - 20, 18), false);
            using (var f = F(10.5f)) TextoC(g, Tam(it.Tamano), f, cGris, new RectangleF(r.X + 10, r.Bottom - 24, r.Width - 96, 16), false);
            var rc = new RectangleF(r.Right - 84, r.Bottom - 28, 24, 22); Icono(g, "\uE838", rc.X + 12, rc.Y + 11, 12, cGris); Zona(rc, "band_carpeta:" + it.Id);
            var rg = new RectangleF(r.Right - 58, r.Bottom - 28, 24, 22); Icono(g, "\uE74E", rg.X + 12, rg.Y + 11, 11, cGris); Zona(rg, "band_exp:" + it.Id);
            var rb = new RectangleF(r.Right - 32, r.Bottom - 28, 24, 22); Icono(g, "\uE74D", rb.X + 12, rb.Y + 11, 11, cGris); Zona(rb, "band_del:" + it.Id);
            Zona(new RectangleF(r.X, r.Y, r.Width, r.Height - 48), "band_open:" + it.Id);
        }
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
