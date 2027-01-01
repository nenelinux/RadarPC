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
        var m = Monitor().Bounds; float w = Ancho() * esc; int sx = VentanaX(m, w), sy = OrigenY(Monitor(), m.Top);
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
        var rcard = new RectangleF(x, cy, w, Math.Max(2, ch)); CajaCampo(g, rcard, cCaja, 14);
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
    static string Hace(DateTime h) {
        var t = DateTime.Now - h; if (t.TotalMinutes < 1) return Idioma.T("recién"); bool en = Idioma.Ingles;
        string s = t.TotalMinutes < 60 ? (int)t.TotalMinutes + " min" : t.TotalHours < 24 ? (int)t.TotalHours + " h" : (int)t.TotalDays + (en ? " d" : (int)t.TotalDays == 1 ? " día" : " días");
        return en ? s + " ago" : "hace " + s;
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
        // Dos listas lado a lado; la ruedita del mouse pasa de página
        int filas = Math.Max(1, (int)(hc / 56)); bool conPag = l.Count > filas * 2; float util = conPag ? hc - 28 : hc; if (conPag) filas = Math.Max(1, (int)(util / 56));   // el renglón de páginas solo ocupa lugar si hace falta
        float altoCol = util; if (!conPag) filas = Math.Min(filas, Math.Max(5, (l.Count + 1) / 2));   // con pocos, se reparten en las dos columnas
        float rh = Math.Min(66, (util - 8) / filas);   // los renglones se estiran hasta abajo: no queda un hueco
        int porPag = filas * 2, pags = (l.Count + porPag - 1) / porPag; copPags = Math.Max(1, pags); copPag = Math.Max(0, Math.Min(copPag, pags - 1));
        copFilas = filas; copPorPag = porPag;   // para la navegación con teclado
        if (copSel >= l.Count) copSel = l.Count - 1;
        float cw = (w - 12) / 2; var vis = l.Skip(copPag * porPag).Take(porPag).ToList(); Color cC = ColTab["copiados"];
        for (int k = 0; k < 2; k++) Caja(g, new RectangleF(x + k * (cw + 12), yc, cw, altoCol), cCaja, 18);
        for (int i = 0; i < vis.Count; i++) {
            var it = vis[i]; var r = new RectangleF(x + (i / filas) * (cw + 12), yc + 4 + (i % filas) * rh, cw, rh); float cy = r.Y + rh / 2;
            bool sel = (copPag * porPag + i) == copSel;   // seleccionado con las flechas (Alt+S tipo Ditto)
            if (sel) { var rs = new RectangleF(r.X + 4, r.Y + 2, cw - 8, rh - 4); Caja(g, rs, Color.FromArgb(TemaH == 1 ? 80 : 70, cC), 14); using (var pen = new Pen(cC, 1.6f)) using (var fp = Redondo(rs, Math.Min(22, rs.Height / 2))) g.DrawPath(pen, fp); }
            else if (i % filas > 0 && copPag * porPag + i - 1 != copSel) Linea(g, r.X + 58, r.Right - 16, r.Y);
            // A la izquierda, miniatura o ícono según lo que sea
            var mini = it.EsImagen || it.EsArchivo ? Portapapeles.MiniaturaDe(it) : null; string tx = (it.Texto ?? "").Trim(); string tipo, gl; Color cI = cC;
            if (it.EsImagen) { tipo = "Imagen"; gl = "\uEB9F"; } else if (it.EsArchivo) { tipo = it.EsCarpeta ? "Carpeta" : "Archivo"; gl = it.EsCarpeta ? "\uE8B7" : "\uE7C3"; cI = Color.FromArgb(240, 190, 90); }
            else if (System.Text.RegularExpressions.Regex.IsMatch(tx, @"^(https?://|www\.)\S+$")) { tipo = "Enlace"; gl = "\uE71B"; cI = Color.FromArgb(80, 170, 255); }
            else if (System.Text.RegularExpressions.Regex.IsMatch(tx, @"^\S+@\S+\.\w+$")) { tipo = "Correo"; gl = "\uE715"; cI = Color.FromArgb(255, 159, 67); }
            else { tipo = "Texto"; gl = "\uE8D2"; }
            if (mini != null) {
                var rm = new RectangleF(r.X + 12, cy - 20, 40, 40); var cl = g.Clip; using (var p = Redondo(rm, 9)) g.SetClip(p, CombineMode.Intersect);
                float ka = Math.Max(40f / mini.Width, 40f / mini.Height), iw = mini.Width * ka, ih = mini.Height * ka; g.DrawImage(mini, rm.X + (40 - iw) / 2, rm.Y + (40 - ih) / 2, iw, ih); g.Clip = cl;
            } else Circulo(g, r.X + 32, cy, 34, gl, cI, 14);
            string txt = it.EsImagen ? Idioma.T("Imagen") + "  " + it.Texto : tx.Replace("\r", "").Replace("\n", " \u23ce ").Replace("\t", " "); if (txt.Length > 300) txt = txt.Substring(0, 300);
            bool esTxt = !it.EsImagen && !it.EsArchivo; float tx0 = r.X + 62, tw = cw - 62 - (esTxt ? 126 : 98); bool larga;
            using (var f = F(13)) larga = !it.EsImagen && !it.EsArchivo && g.MeasureString(txt, f).Width > tw;
            if (larga) using (var f = F(13)) TextoC(g, txt, f, Color.FromArgb(232, 234, 238), new RectangleF(tx0, cy - 18, tw, 36), false, true);
            else { using (var f = F(13)) TextoC(g, txt, f, Color.FromArgb(232, 234, 238), new RectangleF(tx0, cy - 18, tw, 19), false); using (var f = F(11.5f)) TextoC(g, Idioma.T(tipo) + ", " + Hace(it.Hora), f, cGris, new RectangleF(tx0, cy + 1, tw, 17), false); }
            bool esCarp = it.EsArchivo && it.EsCarpeta;
            if (!it.EsImagen && !it.EsArchivo) { var red = new RectangleF(r.Right - 94, cy - 14, 28, 28); Icono(g, "\uE70F", red.X + 14, red.Y + 14, 12, cGris); Zona(red, "cop_editar:" + it.Id); var rno = new RectangleF(r.Right - 122, cy - 14, 28, 28); Icono(g, "\uE70B", rno.X + 14, rno.Y + 14, 12, cGris); Zona(rno, "cop_nota:" + it.Id); }
            else if (!esCarp) { var rba = new RectangleF(r.Right - 94, cy - 14, 28, 28); Icono(g, "\uE7B8", rba.X + 14, rba.Y + 14, 12, cGris); Zona(rba, "cop_bandeja:" + it.Id); }
            var rp = new RectangleF(r.Right - 66, cy - 14, 28, 28); if (it.Fijado) Caja(g, rp, cCaja2, 14); Icono(g, "\uE840", rp.X + 14, rp.Y + 14, 12, it.Fijado ? cC : cGris); Zona(rp, "cop_fijar:" + it.Id);
            var rx = new RectangleF(r.Right - 38, cy - 14, 28, 28); Icono(g, "\uE711", rx.X + 14, rx.Y + 14, 11, cGris); Zona(rx, "copx:" + it.Id);
            Zona(new RectangleF(r.X, r.Y, r.Width - (esCarp ? 70 : esTxt ? 126 : 98), rh), "cop:" + it.Id);
        }
        if (pags > 1) {
            float py = y + h - 21;
            using (var f = F(11.5f)) TextoC(g, (copPag + 1) + " / " + pags, f, cGris, new RectangleF(x + w / 2 - 40, py, 80, 22));
            var ra = new RectangleF(x + w / 2 - 74, py, 26, 22); Icono(g, "\uE76B", ra.X + 13, ra.Y + 11, 10, cGris); Zona(ra, "cop_ant");
            var rn = new RectangleF(x + w / 2 + 48, py, 26, 22); Icono(g, "\uE76C", rn.X + 13, rn.Y + 11, 10, cGris); Zona(rn, "cop_sig");
        }
    }
}
