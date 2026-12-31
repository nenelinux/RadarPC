// Radar PC — notch de escritorio: solapa Copiados (portapapeles) y su edición en línea. Parte de la clase NotchEscritorio.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public partial class NotchEscritorio {
    // ---- Edición de un texto copiado, dentro de la solapa (tarjeta expandida + TextBox embebido)
    string copEditId; EditorInline copEditForm; RectangleF copEditRect; DateTime copEditDesde = DateTime.MinValue;
    void AbrirEdicionCopiado(string id) {
        var it = Portapapeles.Obtener(id); if (it == null || it.EsImagen) return;
        copEditId = id; copEditDesde = DateTime.UtcNow; copEditTexto = it.Texto; IniciarAnim();
        try { if (copEditForm == null || copEditForm.IsDisposed) { copEditForm = new EditorInline(); copEditForm.AlGuardar = () => GuardarEdicionCopiado(false); copEditForm.AlCancelar = () => CerrarEdicionCopiado(); } }
        catch (Exception ex) { Log.Error("editar copiado: " + ex.Message); copEditId = null; }
        Pintar();
    }
    string copEditTexto = "";
    void UbicarEditorCopiado() {
        if (copEditForm == null || copEditForm.IsDisposed || copEditId == null || copEditRect.IsEmpty) return;
        var m = Monitor().Bounds; float w = Ancho() * esc; int sx = (int)(m.Left + (m.Width - w) / 2f), sy = m.Top;
        var r = copEditRect;
        copEditForm.Bounds = new Rectangle(sx + (int)(r.X * esc), sy + (int)(r.Y * esc), (int)(r.Width * esc), (int)(r.Height * esc));
    }
    void GuardarEdicionCopiado(bool copiar) {
        if (copEditForm != null && copEditId != null) {
            Portapapeles.Editar(copEditId, copEditForm.Texto);
            if (copiar) { var it = Portapapeles.Obtener(copEditId); if (it != null) Portapapeles.Copiar(it); }
        }
        CerrarEdicionCopiado();
    }
    void CerrarEdicionCopiado() { copEditId = null; copEditRect = RectangleF.Empty; if (copEditForm != null) copEditForm.Ocultar(); Pintar(); }
    void DibujarCopiadosEdicion(Graphics g, float x, float y, float w, float h) {
        var it = Portapapeles.Obtener(copEditId);
        if (it == null) { CerrarEdicionCopiado(); return; }
        float e = (float)Math.Max(0, Math.Min(1, (DateTime.UtcNow - copEditDesde).TotalSeconds / 0.26)); e = e * e * (3 - 2 * e);
        using (var f = F(16, true)) Texto(g, Idioma.T("Editar texto"), f, Color.FromArgb((int)(255 * e), 255, 255, 255), x + 4, y + 4);
        float cyFull = y + 40, chFull = h - 40 - 52;
        // la tarjeta crece de arriba hacia abajo
        float ch = chFull * e, cy = cyFull;
        var rcard = new RectangleF(x, cy, w, Math.Max(2, ch)); Caja(g, rcard, cCaja, 14);
        if (e >= 0.999f) {
            // terminó de expandirse: colocamos y mostramos el campo de edición real
            copEditRect = new RectangleF(rcard.X + 6, rcard.Y + 6, rcard.Width - 12, rcard.Height - 12);
            UbicarEditorCopiado();
            if (copEditForm != null) copEditForm.Colores(Solido(cCaja, copEditRect.Y + copEditRect.Height / 2), LetraCampo);
            if (copEditForm != null && !copEditForm.Visible) copEditForm.Mostrar(copEditTexto);
        } else {
            // durante la animación mostramos un adelanto del texto (el campo real aparece al final)
            if (copEditForm != null && copEditForm.Visible) copEditForm.Ocultar();
            var cl = g.Clip; using (var pth = Redondo(new RectangleF(rcard.X, rcard.Y, rcard.Width, rcard.Height), 14)) g.SetClip(pth);
            using (var f = F(11.5f)) TextoC(g, copEditTexto, f, Color.FromArgb((int)(200 * e), 232, 234, 238), new RectangleF(rcard.X + 12, rcard.Y + 10, rcard.Width - 24, rcard.Height - 20), false, true);
            g.Clip = cl;
        }
        // botones: aparecen al final, deslizando desde abajo
        float by = y + h - 44 + (1 - e) * 16;
        int ab = (int)(255 * Math.Max(0, (e - 0.5f) * 2));
        using (var f = F(12.5f, true)) {
            var rc = new RectangleF(x, by, 120, 36); Caja(g, rc, Color.FromArgb((int)(cCaja.A * e), cCaja), 14); Icono(g, "\uE711", rc.X + 20, rc.Y + 18, 12, Color.FromArgb(ab, cGris)); Texto(g, Idioma.T("Cancelar"), f, Color.FromArgb(ab, 255, 255, 255), rc.X + 34, rc.Y + 9); Zona(rc, "coped_cancelar");
            var rg2 = new RectangleF(x + w - 180, by, 174, 36); using (var pth = Redondo(rg2, 14)) using (var b = new SolidBrush(Color.FromArgb((int)(255 * e), ColTab["copiados"]))) { g.FillPath(b, pth); Superficie(rg2, true); } Icono(g, "\uE8C8", rg2.X + 22, rg2.Y + 18, 12, Color.FromArgb(ab, 255, 255, 255)); Texto(g, Idioma.T("Guardar y copiar"), f, Color.FromArgb(ab, 255, 255, 255), rg2.X + 36, rg2.Y + 9); Zona(rg2, "coped_copiar");
            var rg = new RectangleF(x + w - 180 - 130, by, 124, 36); Caja(g, rg, Color.FromArgb((int)(cCaja.A * e), cCaja), 14); Icono(g, "\uE74E", rg.X + 20, rg.Y + 18, 12, Color.FromArgb(ab, 255, 255, 255)); Texto(g, Idioma.T("Guardar"), f, Color.FromArgb(ab, 255, 255, 255), rg.X + 34, rg.Y + 9); Zona(rg, "coped_guardar");
        }
    }
    void DibujarCopiados(Graphics g, float x, float y, float w, float h) {
        if (copEditId != null) { DibujarCopiadosEdicion(g, x, y, w, h); return; }
        if (copEditForm != null && copEditForm.Visible) copEditForm.Ocultar();
        Color cItem = Tinte(Color.FromArgb(255, 46, 47, 53), 0.24f);   // fondo de los ítems (se tinta con el wallpaper si está activo)
        var todas = Portapapeles.Lista();
        var l = Filtrar(todas, it => it.Texto);
        using (var f = F(13)) TextoC(g, todas.Count == 0 ? Idioma.T("Todavía no copiaste nada") : l.Count + " " + Idioma.T("copiados") + "  ·  " + Idioma.T("se guardan hasta") + " " + Portapapeles.Maximo, f, cGris, new RectangleF(x + 2, y, w - 360, 30), false);
        if (todas.Count > 0) using (var f = F(12.5f, true)) {
            float bw = g.MeasureString(Idioma.T("Borrar todo"), f).Width + 40;
            var rb = new RectangleF(x + w - bw, y, bw, 30); Caja(g, rb, cItem, 15);
            Icono(g, "\uE74D", rb.X + 17, rb.Y + 15, 12, cGris); Texto(g, Idioma.T("Borrar todo"), f, Color.White, rb.X + 30, rb.Y + 7); Zona(rb, "cop_borrar");
        }
        if (DateTime.UtcNow < destelloHasta) using (var f = F(12)) TextoC(g, "✓ " + Idioma.T(destello), f, ColorTranslator.FromHtml("#4CD07D"), new RectangleF(x + w - 500, y, 160, 30), false);
        float yc = y + 40, hc = h - 40;
        // La barra de búsqueda está siempre: si apareciera después de abrir, correría todos los ítems de lugar
        if (todas.Count > 0) { if (!buscando) Zona(new RectangleF(x, y + 40, w, 38), "buscar_abrir"); DibujarBarraBusqueda(g, x, y + 40, w); yc = y + 86; hc = h - 86; }
        if (l.Count == 0) {
            var re = new RectangleF(x, yc, w, hc); Caja(g, re, cCaja, 18);
            bool buscVacio = buscando && busqueda.Trim() != "";
            Icono(g, buscVacio ? "\uE721" : "\uE77F", re.X + re.Width / 2, re.Y + hc / 2 - 34, 28, cGris);
            using (var f = F(13)) TextoC(g, buscVacio ? Idioma.T("No hay resultados para") + " \u201C" + busqueda + "\u201D" : Idioma.T(Portapapeles.Activo ? "Copiá un texto (Ctrl+C) en cualquier programa y aparece acá. Tocá uno para volver a copiarlo." : "El historial del portapapeles está apagado en Configuración → Notch."), f, cGris, new RectangleF(re.X + 60, re.Y + hc / 2, re.Width - 120, 40), true, true);
            return;
        }
        // Dos columnas de renglones; la ruedita del mouse pasa de página
        float gap = 7; int filas = Math.Max(1, (int)((hc + gap) / (78 + gap)));
        bool conPag = l.Count > filas * 2; float util = conPag ? hc - 28 : hc; if (conPag) filas = Math.Max(1, (int)((util + gap) / (78 + gap)));   // el renglón de páginas solo ocupa lugar si hace falta
        float rh = Math.Min(104, (util - gap * (filas - 1)) / filas);   // las filas se estiran hasta abajo: no queda un hueco
        int porPag = filas * 2, pags = (l.Count + porPag - 1) / porPag; copPag = Math.Max(0, Math.Min(copPag, pags - 1));
        copFilas = filas; copPorPag = porPag;   // para la navegación con teclado
        if (copSel >= l.Count) copSel = l.Count - 1;
        float cw = (w - 10) / 2;
        var vis = l.Skip(copPag * porPag).Take(porPag).ToList();
        for (int i = 0; i < vis.Count; i++) {
            var it = vis[i]; var r = new RectangleF(x + (i / filas) * (cw + 10), yc + (i % filas) * (rh + gap), cw, rh);
            bool sel = (copPag * porPag + i) == copSel;   // seleccionado con las flechas (Alt+S tipo Ditto)
            float radItem = Math.Max(3, Math.Min(22, Math.Min(r.Width, r.Height) / 2));   // mismo radio que usa Caja para las tarjetas
            Caja(g, r, sel ? (TemaH > 0 ? Color.FromArgb(90, ColTab["copiados"]) : Mezcla(cItem, ColTab["copiados"], 0.32f)) : cItem, 3);
            if (sel) using (var pen = new Pen(ColTab["copiados"], 2f)) using (var fp = Redondo(new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), radItem)) g.DrawPath(pen, fp);
            var clItem = g.Clip; using (var formaIt = Redondo(new RectangleF(r.X, r.Y, r.Width, r.Height), radItem)) g.SetClip(formaIt);   // nada se sale de la tarjeta
            float tx0 = r.X + 14;
            if (it.EsImagen) {
                var mini = Portapapeles.MiniaturaDe(it);
                var rim = new RectangleF(r.X + 8, r.Y + 8, 100, rh - 16);
                if (mini != null) using (var p = Redondo(rim, 8)) { var cl = g.Clip; g.SetClip(p); float ka = Math.Max(rim.Width / mini.Width, rim.Height / mini.Height), iw = mini.Width * ka, ih = mini.Height * ka; g.DrawImage(mini, rim.X + (rim.Width - iw) / 2, rim.Y + (rim.Height - ih) / 2, iw, ih); g.Clip = cl; }
                else { Caja(g, rim, cCaja2, 8); Icono(g, "\uEB9F", rim.X + rim.Width / 2, rim.Y + rim.Height / 2, 15, cGris); }
                tx0 = rim.Right + 10;
            }
            else if (it.EsArchivo) {
                var miniA = Portapapeles.MiniaturaDe(it);   // si es un archivo de imagen, su miniatura real
                if (miniA != null) {
                    var rim = new RectangleF(r.X + 8, r.Y + 8, 100, rh - 16);
                    using (var p = Redondo(rim, 8)) { var cl = g.Clip; g.SetClip(p); float ka = Math.Max(rim.Width / miniA.Width, rim.Height / miniA.Height), iw = miniA.Width * ka, ih = miniA.Height * ka; g.DrawImage(miniA, rim.X + (rim.Width - iw) / 2, rim.Y + (rim.Height - ih) / 2, iw, ih); g.Clip = cl; }
                    tx0 = rim.Right + 10;
                } else {
                    var rib = new RectangleF(r.X + 8, r.Y + 8, 58, rh - 16);
                    Caja(g, rib, cCaja2, 8);
                    Icono(g, it.EsCarpeta ? "\uE8B7" : "\uE7C3", rib.X + rib.Width / 2, rib.Y + rib.Height / 2, 22, ColTab["copiados"]);
                    tx0 = rib.Right + 10;
                }
            }
            if (it.EsImagen) { using (var f = F(13.5f, true)) TextoC(g, Idioma.T("Imagen") + "  " + it.Texto, f, Color.FromArgb(230, 232, 236), new RectangleF(tx0, r.Y, r.Width - (tx0 - r.X) - 70, rh), false); }
            else if (it.EsArchivo) {
                using (var f = F(13.5f, true)) TextoC(g, it.Texto, f, Color.FromArgb(230, 232, 236), new RectangleF(tx0, r.Y + 5, r.Width - (tx0 - r.X) - 70, rh - 28), false);
                using (var f = F(10.5f)) TextoC(g, Idioma.T(it.EsCarpeta ? "Carpeta" : "Archivo"), f, cGris, new RectangleF(tx0, r.Y + rh - 25, r.Width - (tx0 - r.X) - 70, 18), false);
            }
            else {
                string txt = it.Texto.Replace("\r", "").Replace("\n", " \u23ce ").Replace("\t", " ");
                if (txt.Length > 300) txt = txt.Substring(0, 300);
                using (var f = F(13.5f)) TextoC(g, txt, f, Color.FromArgb(232, 234, 238), new RectangleF(tx0, r.Y + 6, r.Width - (tx0 - r.X) - 96, rh - 12), false, true);
            }
            g.Clip = clItem;
            float bx0 = r.Right - 60;
            bool esCarp = it.EsArchivo && it.EsCarpeta;
            if (!it.EsImagen && !it.EsArchivo) { var red = new RectangleF(r.Right - 90, r.Y + rh / 2 - 13, 26, 26); Icono(g, "\uE70F", red.X + 13, red.Y + 13, 12, cGris); Zona(red, "cop_editar:" + it.Id); }
            else if (!esCarp) { var rba = new RectangleF(r.Right - 90, r.Y + rh / 2 - 13, 26, 26); Icono(g, "\uE7B8", rba.X + 13, rba.Y + 13, 12, cGris); Zona(rba, "cop_bandeja:" + it.Id); }
            var rp = new RectangleF(r.Right - 60, r.Y + rh / 2 - 13, 26, 26); if (it.Fijado) Caja(g, rp, cCaja2, 9); Icono(g, "\uE840", rp.X + 13, rp.Y + 13, 12, it.Fijado ? ColTab["copiados"] : cGris); Zona(rp, "cop_fijar:" + it.Id);
            var rx = new RectangleF(r.Right - 30, r.Y + rh / 2 - 13, 24, 26); Icono(g, "\uE711", rx.X + 12, rx.Y + 13, 11, cGris); Zona(rx, "copx:" + it.Id);
            Zona(new RectangleF(r.X, r.Y, r.Width - (esCarp ? 66 : 96), rh), "cop:" + it.Id);
        }
        if (pags > 1) {
            float py = y + h - 21;
            using (var f = F(11.5f)) TextoC(g, (copPag + 1) + " / " + pags, f, cGris, new RectangleF(x + w / 2 - 40, py, 80, 22));
            var ra = new RectangleF(x + w / 2 - 74, py, 26, 22); Icono(g, "\uE76B", ra.X + 13, ra.Y + 11, 10, cGris); Zona(ra, "cop_ant");
            var rn = new RectangleF(x + w / 2 + 48, py, 26, 22); Icono(g, "\uE76C", rn.X + 13, rn.Y + 11, 10, cGris); Zona(rn, "cop_sig");
        }
    }
}
