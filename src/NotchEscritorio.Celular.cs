// Radar PC — notch, solapa Bandeja: mandar textos y archivos al celular con un QR.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

public partial class NotchEscritorio {
    RenglonNotch celForm; RectangleF celRect; string celTexto = ""; bool celOido;
    bool qrVer; DateTime qrDesde, qrListo = DateTime.MinValue; bool[,] qrM; string qrUrl;
    bool EscribiendoCel { get { return celForm != null && !celForm.IsDisposed && celForm.Visible; } }
    bool QrAbierto { get { return qrVer && !modoAviso && pestana == "bandeja" && (DateTime.UtcNow - qrDesde).TotalSeconds < 120; } }   // mientras se busca el celular, el notch no se cierra solo
    void CerrarCel() { if (EscribiendoCel) celForm.Hide(); }
    void OirCelular() {
        if (celOido) return; celOido = true;
        Action c = () => { try { if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)(() => { if (Visible && t >= 1 && !modoAviso && pestana == "bandeja") Pintar(); })); } catch { } };
        Celular.Cambio += c; Disposed += (s, e) => Celular.Cambio -= c;
    }
    void VerQr() { if (!Celular.Encender(cfg)) { Destello("No se pudo compartir"); return; } qrVer = true; qrDesde = DateTime.UtcNow; qrListo = DateTime.MinValue; }
    // Después de sumar algo: si el celular ya tiene la página abierta le aparece solo; si no, se muestra el QR
    void Mandado(bool ok, string siNo) { OirCelular(); if (!ok) Destello(siNo); else if (!Celular.Conectado) VerQr(); Pintar(); }
    // Archivos soltados sobre el notch: se abre Bandeja con el QR
    void MandarSoltados(string[] f) {
        OirCelular(); bool ok = Celular.Mandar(cfg, f.Select(r => new KeyValuePair<string, string>(r, Path.GetFileName(r))).ToArray(), false);
        if (!ok) { AvisoRadar(Idioma.T("No se pudo compartir"), "", 3, "\uE783", null, null); return; }
        if (Celular.Conectado) { AvisoRadar(Idioma.T("Ya está en tu celular"), Celular.Resumen, 3, "\uE8EA", null, null, Color.FromArgb(63, 174, 156), Color.FromArgb(90, 205, 170)); return; }
        modoAviso = false; arrastrando = false; avisoBoton = null; avisoAccion = null; pestana = "bandeja"; ActualizarGrande(); VerQr(); porAtajo = true; atajoHasta = DateTime.UtcNow.AddSeconds(8); if (!Visible) Show(); tMouse.Start(); tObjetivo = 1; IniciarAnim(); Pintar();
    }
    void EscribirCel() {
        if (celForm == null || celForm.IsDisposed) {
            celForm = new RenglonNotch(); celForm.tb.Multiline = true; celForm.tb.WordWrap = false; celForm.tb.MaxLength = 200000;   // así también se puede pegar un texto de varios renglones
            celForm.AlCambiar = s => { celTexto = s; Pintar(); }; celForm.AlAceptar = MandarTextoCel; celForm.AlSalir = () => { CerrarCel(); Pintar(); };
            celForm.Deactivate += (s, e) => { try { BeginInvoke((Action)(() => { CerrarCel(); Pintar(); })); } catch { } };
        }
        Pintar(); UbicarEscritura(); celForm.Mostrar(celTexto);
    }
    void MandarTextoCel() {
        if (celTexto.Trim() == "") return; string s = celTexto; celTexto = ""; if (celForm != null && !celForm.IsDisposed) celForm.Limpiar(); CerrarCel(); Mandado(Celular.Mandar(cfg, s), "No se pudo compartir");
    }
    bool AccionCelular(string a) {
        if (a == "cel_txt") EscribirCel();
        else if (a == "cel_enviar") { if (celTexto.Trim() == "") EscribirCel(); else MandarTextoCel(); }
        else if (a == "cel_pegar") Mandado(Celular.MandarCopiado(cfg), "No hay nada copiado");
        else if (a == "cel_qr") { OirCelular(); if (qrVer) qrVer = false; else VerQr(); Pintar(); }
        else if (a == "cel_apagar") { qrVer = false; Celular.Apagar(); Pintar(); }
        else if (a.StartsWith("cel_arch:")) { var it = BandejaArchivos.Lista().FirstOrDefault(z => z.Id == a.Substring(9)); if (it != null) Mandado(Celular.Mandar(cfg, new[] { new KeyValuePair<string, string>(BandejaArchivos.RutaArchivo(it), it.Nombre) }, false), "No encontré el archivo"); }
        else return false;
        return true;
    }
    void DibujarCelular(Graphics g, RectangleF r) {
        OirCelular(); Color fondo = Solido(cCaja, r.Y), verde = ColorTranslator.FromHtml("#4CD07D"); CajaCampo(g, r, cCaja, 18); bool est = Celular.MostrarEstado, con = Celular.Conectado; float cy = r.Y + r.Height / 2;
        Icono(g, est && !Celular.Bajando ? "\uE73E" : "\uE8EA", r.X + 24, cy, 16, est && !Celular.Bajando ? verde : TabCol); if (con && (!est || Celular.Bajando)) g.FillEllipse(Pincel(verde), r.X + 28, cy + 3, 7, 7);
        var ra = new RectangleF(r.Right - 40, cy - 17, 34, 34); if (qrVer) Caja(g, ra, cBoton, 17); Icono(g, "\uED14", ra.X + 17, cy, 15, qrVer ? Color.White : cGris); Zona(ra, "cel_qr"); float x1 = ra.X - 6;
        if (!Celular.Bajando) {
            x1 = BotonSolapa(g, x1, cy - 17, "\uE724", Idioma.T("Enviar"), "cel_enviar") - 6;
            using (var f = F(12.5f, true)) { string s = Idioma.T("Enviar lo copiado"); float bw = g.MeasureString(s, f).Width + 44; var rp = new RectangleF(x1 - bw, cy - 17, bw, 34); Caja(g, rp, cBoton, 17); Icono(g, "\uE77F", rp.X + 19, cy, 12, cGris); TextoC(g, s, f, Color.White, new RectangleF(rp.X + 31, rp.Y, bw - 34, 34), false); Zona(rp, "cel_pegar"); x1 = rp.X - 8; }
        }
        var rt = new RectangleF(r.X + 44, r.Y, x1 - r.X - 48, r.Height); celRect = new RectangleF(rt.X, cy - 11, rt.Width, 22);
        if (est && !EscribiendoCel) {
            using (var f = F(14f, !Celular.Bajando)) TextoC(g, Celular.Estado, f, Color.White, new RectangleF(rt.X, r.Y - (Celular.Bajando ? 5 : 0), rt.Width - (Celular.Bajando ? 50 : 0), r.Height), false);
            if (Celular.Bajando) {
                float p = Math.Max(0, Math.Min(1, Celular.Progreso)); using (var f = F(12.5f, true)) TextoC(g, (int)(p * 100) + " %", f, cGris, new RectangleF(rt.Right - 48, r.Y - 5, 48, r.Height));
                var b0 = new RectangleF(rt.X, r.Bottom - 12, rt.Width, 4); using (var q = Redondo(b0, 2)) using (var b = new SolidBrush(Hueco(Color.FromArgb(58, 60, 68)))) g.FillPath(b, q);
                if (p > 0.01f) using (var q = Redondo(new RectangleF(b0.X, b0.Y, Math.Max(4, b0.Width * p), 4), 2)) using (var b = new SolidBrush(TabCol)) g.FillPath(b, q);
            } else Zona(rt, "cel_txt");
            return;
        }
        if (celForm != null && !celForm.IsDisposed) celForm.Colores(fondo, LetraCampo);
        if (!EscribiendoCel) using (var f = F(14.5f)) TextoC(g, celTexto != "" ? celTexto.Replace("\r", "").Replace("\n", " ") : Idioma.T("Escribí algo para tu celular…"), f, celTexto != "" ? Color.White : cGris, rt, false);
        Zona(rt, "cel_txt");
    }
    // El QR ocupa el lugar de los archivos hasta que el celular se conecta
    bool DibujarQr(Graphics g, float x, float y, float w, float h) {
        if (!qrVer) return false; string url = Celular.Url; if (url == null) { qrVer = false; return false; }
        if (Celular.Conectado) { if (qrListo == DateTime.MinValue) qrListo = DateTime.UtcNow; else if ((DateTime.UtcNow - qrListo).TotalSeconds > 1.6) { qrVer = false; return false; } }
        var r = new RectangleF(x, y, w, h); Caja(g, r, cCaja, 20); float lado = h - 28; var rq = new RectangleF(x + 14, y + 14, lado, lado);
        if (qrM == null || qrUrl != url) { qrM = QR.Crear(url); qrUrl = url; }
        using (var p = Redondo(rq, 14)) g.FillPath(Pincel(Color.White), p); Superficie(rq, true);
        // Cada cuadradito mide un número entero de píxeles: así la cámara lo lee al instante
        int nm = qrM.GetLength(0), k = Math.Max(1, (int)(lado * esc / (nm + 6))), px = nm * k; var ce = new[] { new PointF(rq.X + lado / 2, rq.Y + lado / 2) }; using (var mt = g.Transform) mt.TransformPoints(ce);
        int qx = (int)ce[0].X - px / 2, qy = (int)ce[0].Y - px / 2; var st = g.Save(); g.ResetTransform(); g.PixelOffsetMode = PixelOffsetMode.None; g.SmoothingMode = SmoothingMode.None;
        for (int f = 0; f < nm; f++) for (int c = 0; c < nm; c++) if (qrM[c, f]) { int c0 = c; while (c + 1 < nm && qrM[c + 1, f]) c++; g.FillRectangle(Brushes.Black, qx + c0 * k, qy + f * k, (c - c0 + 1) * k, k); }
        g.Restore(st);
        float tx = rq.Right + 26, tw = r.Right - 24 - tx, ty = y + 26; bool con = Celular.Conectado; Color verde = ColorTranslator.FromHtml("#4CD07D");
        using (var f = F(19, true)) TextoC(g, Idioma.T(con ? "¡Conectado!" : "Escaneá con la cámara del celular"), f, con ? verde : Color.White, new RectangleF(tx, ty, tw, 28), false);
        using (var f = F(13.5f)) TextoC(g, Idioma.T("Tiene que estar en el mismo Wi-Fi que la PC. Se abre una página: no hay que instalar nada."), f, cGris, new RectangleF(tx, ty + 34, tw, 38), false, true);
        using (var f = F(13.5f)) TextoC(g, Idioma.T("Dejala abierta y lo próximo que mandes aparece solo."), f, cGris, new RectangleF(tx, ty + 78, tw, 20), false);
        if (Celular.HayAlgo) { Icono(g, "\uE724", tx + 8, ty + 122, 13, TabCol); using (var f = F(13.5f, true)) TextoC(g, Celular.Resumen, f, Color.White, new RectangleF(tx + 24, ty + 112, tw - 24, 20), false); }
        float by = r.Bottom - 50; using (var f = F(12.5f, true)) { float bx = tx; foreach (var o in new[] { new[] { "Listo", "cel_qr" }, new[] { "Dejar de compartir", "cel_apagar" } }) { string s = Idioma.T(o[0]); float bw = g.MeasureString(s, f).Width + 34; var rb = new RectangleF(bx, by, bw, 34); Caja(g, rb, cBoton, 17); TextoC(g, s, f, Color.White, rb); Zona(rb, o[1]); bx += bw + 8; } }
        return true;
    }
}
