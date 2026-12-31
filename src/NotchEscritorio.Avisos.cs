// Radar PC — notch de escritorio: notificaciones/avisos (canción, imágenes, capturas, saludo, arrastre). Parte de la clase NotchEscritorio.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Drawing.Drawing2D;
using System.Linq;

public partial class NotchEscritorio {
    void RevisarAvisos() {
        if (Secundario) return;   // los avisos de Windows se muestran en un solo notch
        if (cfg.Has("notch_avisos") && !cfg.B("notch_avisos")) return;
        if (!Habilitado || enJuego) { toastVisible = false; return; }
        IntPtr h = AvisosWindows.Buscar();
        if (h == IntPtr.Zero) { toastVisible = false; return; }
        if (toastVisible) return;
        toastVisible = true;
        System.Threading.ThreadPool.QueueUserWorkItem(_ => {
            System.Threading.Thread.Sleep(150);
            var l = AvisosWindows.Leer(h);
            if (l == null || l.Count == 0) return;
            try { BeginInvoke((Action)(() => MostrarAviso(l))); } catch { }
        });
    }
    // ---- Avisos de Radar PC (grabación guardada, archivo copiado…), con un botón opcional
    string avisoGlifo, avisoBoton; Action avisoAccion; Color avisoC1 = Color.Empty, avisoC2; Bitmap avisoMini;
    public void AvisoImagen(string titulo, string texto, Bitmap mini) {
        var viejo = avisoMini;
        if (AvisoRadar(titulo, texto, 2, "\uEB9F", null, null)) { avisoMini = mini; if (viejo != null && viejo != mini) viejo.Dispose(); Pintar(); } else mini.Dispose();
    }
    // Aviso de captura de pantalla de Windows: miniatura + botón (p.ej. abrir carpeta)
    public void AvisoCaptura(string titulo, string texto, Bitmap mini, string boton, Action accion) {
        var viejo = avisoMini;
        if (AvisoRadar(titulo, texto, 4, "\uE722", boton, accion)) { avisoMini = mini; if (viejo != null && viejo != mini) viejo.Dispose(); Pintar(); } else mini.Dispose();
    }
    bool avisoSinGuardar, avisoRec;
    // Un recordatorio en pantalla: no lo tapa una canción nueva ni otra notificación, y no se va por pasarle el mouse por encima
    public bool MostrandoRecordatorio { get { return avisoRec && modoAviso && !avisoMusica && !avisoCaptura && !avisoContador && !avisoDelay && !avisoGrab && !avisoSaludo && !arrastrando && DateTime.UtcNow < avisoHasta; } }
    public bool Ocupado { get { return Habilitado && !enJuego && t > 0; } }
    public bool AvisoRecordatorio(string titulo, string texto, double seg, Action posponer) {
        if (Ocupado || !AvisoRadar(titulo, texto, seg, "\uEA8F", "Posponer 10 min", posponer, Color.FromArgb(235, 130, 40), Color.FromArgb(255, 176, 80))) return false;
        avisoRec = true; return true;
    }
    public bool AvisoRadar(string titulo, string texto, double seg, string glifo, string boton, Action accion, Color c1 = default(Color), Color c2 = default(Color)) {
        if (!Habilitado || enJuego) return false;
        if (t > 0 && !modoAviso) return false;   // ya está abierto el notch completo
        if (MostrandoRecordatorio) return false; avisoRec = false;
        avisoMusica = false; arrastrando = false;
        avisoApp = "Radar PC"; avisoTitulo = titulo; avisoTexto = texto ?? "";
        avisoGlifo = glifo; avisoBoton = boton; avisoAccion = accion; avisoC1 = c1; avisoC2 = c2; avisoMini = null;
        if (!avisoSinGuardar) Notificaciones.Agregar(titulo, texto, glifo, false);
        avisoInicio = DateTime.UtcNow; avisoHasta = avisoInicio.AddSeconds(seg);
        if (modoAviso && t > 0) { IniciarAnim(); return true; }
        modoAviso = true; hoverZ = null;
        if (!Visible) Show();
        tObjetivo = 1; IniciarAnim(); return true;
    }
    bool arrastrando; string arrHover; string[] arrArchivos;
    void AccionArrastre(string z, string[] f) {
        int n = f == null ? 0 : f.Length;
        if (f == null || n == 0 || z == null || !z.StartsWith("arr_")) { AvisoRadar(Idioma.T("Soltá el archivo sobre una opción"), "", 2, "", null, null); return; }
        string nombre = n == 1 ? Path.GetFileName(f[0]) : n + " " + Idioma.T("archivos");
        if (z == "arr_wifi") {
            try { string url = CompartirWifi.Compartir(f); if (url == null) { AvisoRadar(Idioma.T("No se pudo compartir"), nombre, 2.5, "", null, null); return; }
                  fijado = true; try { using (var v = new CompartirVentana(url, n)) v.ShowDialog(); } finally { fijado = false; Pintar(); } }
            catch (Exception ex) { Log.Error("compartir wifi: " + ex.Message); AvisoRadar(Idioma.T("No se pudo compartir"), ex.Message, 3, "", null, null); }
        }
        else if (z == "arr_imagen") {
            var img = f.FirstOrDefault(r => EsImagen(r));
            if (img == null) { AvisoRadar(Idioma.T("Eso no es una imagen"), nombre, 2.5, "", null, null); return; }
            try { EditorCaptura.Abrir(img); } catch (Exception ex) { Log.Error("editor desde arrastre: " + ex.Message); }
        }
        else if (z == "arr_caja") {
            int ok = 0; foreach (var r in f) { try { if (System.IO.File.Exists(r) && BandejaArchivos.Guardar(r) != null) ok++; } catch (Exception ex) { Log.Error("bandeja desde arrastre: " + ex.Message); } }
            if (ok > 0) AvisoRadar(Idioma.T("Guardado en la Bandeja"), ok == 1 ? nombre : ok + " " + Idioma.T("archivos"), 2.5, "", null, null);
            else AvisoRadar(Idioma.T("No se pudo guardar"), nombre, 2.5, "", null, null);
        }
    }
    static bool EsImagen(string r) { string e = (Path.GetExtension(r) ?? "").ToLowerInvariant(); return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".bmp" || e == ".gif" || e == ".webp"; }
    void EmpezarArrastre(string[] f) {
        if (!Habilitado || enJuego) return;
        if (t > 0 && !modoAviso) return;
        arrArchivos = f; arrastrando = true; avisoMusica = false; avisoBoton = null; avisoAccion = null;
        avisoInicio = DateTime.UtcNow; avisoHasta = avisoInicio.AddSeconds(30);
        if (modoAviso && t > 0) { IniciarAnim(); return; }
        modoAviso = true; hoverZ = null;
        if (!Visible) Show();
        tObjetivo = 1; IniciarAnim();
    }
    string ZonaEn(PointF p) { foreach (var z in zonas) if (z.Key.Contains(p)) return z.Value; return null; }
    void DibujarArrastre(Graphics g, float W, float H) {
        float x0 = OREJA + 16, x1 = W - OREJA - 16;
        int n = arrArchivos == null ? 0 : arrArchivos.Length;
        using (var f = F(12.5f, true)) TextoC(g, n == 1 ? Path.GetFileName(arrArchivos[0]) : n + " " + Idioma.T("archivos"), f, Color.White, new RectangleF(x0 + 4, 12, x1 - x0 - 90, 18), false);
        using (var f = F(11f)) TextoC(g, Idioma.T("Soltá sobre una opción"), f, cGris, new RectangleF(x1 - 150, 13, 146, 16), false);
        var ops = new[] { new[] { "arr_caja", "", "Bandeja", "#FF9F0A" }, new[] { "arr_wifi", "", "Compartir por Wi-Fi", "#30D158" }, new[] { "arr_imagen", "", "Herramientas de imagen", "#BF5AF2" } };
        float gap = 10, tw = (x1 - x0 - gap * 2) / 3, ty = 38, th = H - ty - 14;
        for (int i = 0; i < 3; i++) {
            var r = new RectangleF(x0 + i * (tw + gap), ty, tw, th); var c = ColorTranslator.FromHtml(ops[i][3]); bool on = arrHover == ops[i][0];
            using (var p = Redondo(r, 18)) using (var b = new SolidBrush(TemaH > 0 ? Color.FromArgb(on ? 150 : 46, c) : on ? Mezcla(caja2Base, c, 0.45f) : Mezcla(cajaBase, c, 0.12f))) Velo(g, b, p);
            Icono(g, ops[i][1], r.X + r.Width / 2, r.Y + r.Height / 2 - 12, 22, on ? Color.White : c);
            using (var f = F(12f, true)) TextoC(g, Idioma.T(ops[i][2]), f, Color.White, new RectangleF(r.X + 4, r.Y + r.Height / 2 + 8, r.Width - 8, 32), true, true);
            Zona(r, ops[i][0]);
        }
    }
    // ---- Saludo de bienvenida dentro del notch ("Hola" manuscrito que se escribe y se cierra)
    bool avisoSaludo; GraphicsPath saludoTrazo; RectangleF saludoCaja; string saludoFam;
    public void MostrarSaludo() {
        if (!Habilitado || enJuego) return;
        if (t > 0 && !modoAviso) return;
        string txt = Idioma.Ingles ? "Hello" : "Hola";
        saludoFam = FamiliaManuscrita();
        if (saludoTrazo != null) saludoTrazo.Dispose();
        saludoTrazo = new GraphicsPath();
        using (var f = new Font(saludoFam, 36f, FontStyle.Italic, GraphicsUnit.Pixel))
            saludoTrazo.AddString(txt, f.FontFamily, (int)FontStyle.Italic, 36f, new PointF(0, 0), StringFormat.GenericDefault);
        using (var sh = new Matrix(1f, 0f, -0.20f, 1f, 0f, 0f)) saludoTrazo.Transform(sh);  // inclinación extra = más cursiva
        saludoCaja = saludoTrazo.GetBounds();
        // puntos aplanados del contorno (en orden), para que el puntito siga la altura real de cada letra
        avisoMusica = false; arrastrando = false; avisoSaludo = true; avisoBoton = null; avisoAccion = null;
        avisoInicio = DateTime.UtcNow; avisoHasta = avisoInicio.AddSeconds(2.9);
        modoAviso = true; hoverZ = null;
        if (!Visible) Show();
        tMouse.Start(); tObjetivo = 1; IniciarAnim();
    }
    static string FamiliaManuscrita() {
        try { using (var fc = new System.Drawing.Text.InstalledFontCollection())
            foreach (var n in new[] { "Segoe Script", "Ink Free", "Lucida Handwriting", "Bradley Hand ITC", "Gabriola" })
                if (fc.Families.Any(f => string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase))) return n;
        } catch { }
        return FuenteTexto();
    }
    void DibujarSaludo(Graphics g, float W, float H) {
        double tt = (DateTime.UtcNow - avisoInicio).TotalSeconds;
        float k = (float)Math.Max(0, Math.Min(1, tt / 1.6));
        k = k * k * (3 - 2 * k);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float cx = W / 2f - saludoCaja.Width / 2f - saludoCaja.Left, cy = H / 2f - saludoCaja.Height / 2f - saludoCaja.Top;
        var st = g.Save(); g.TranslateTransform(cx, cy);
        float px = saludoCaja.Left + saludoCaja.Width * k + 2;
        var cl = g.Clip; g.SetClip(new RectangleF(saludoCaja.Left - 4, saludoCaja.Top - 8, px - saludoCaja.Left + 4, saludoCaja.Height + 16));
        using (var b = new SolidBrush(Tinta(Color.White))) g.FillPath(b, saludoTrazo);
        g.Clip = cl;
        if (k < 1f) using (var b = new SolidBrush(Color.FromArgb(150, 170, 210, 255))) g.FillEllipse(b, px - 3, saludoCaja.Bottom - 10, 6, 6);
        g.Restore(st);
    }
    public void MostrarAviso(List<string> l) {
        if (!Habilitado || enJuego) return;
        if (t > 0 && !modoAviso) return;   // ya está abierto el notch completo
        if (arrastrando || MostrandoRecordatorio) return;
        avisoRec = false; avisoMusica = false; avisoGlifo = null; avisoBoton = null; avisoAccion = null; avisoC1 = Color.Empty; avisoMini = null;
        avisoApp = l.Count >= 3 ? l[0] : ""; avisoTitulo = l.Count >= 3 ? l[1] : l[0];
        avisoTexto = string.Join("  ", l.Skip(l.Count >= 3 ? 2 : 1).Take(3));
        avisoInicio = DateTime.UtcNow; avisoHasta = avisoInicio.AddSeconds(5.5);
        if (modoAviso && t > 0) { Pintar(); return; }
        modoAviso = true; hoverZ = null;
        if (!Visible) Show();
        tObjetivo = 1; IniciarAnim();
    }
    void DibujarAviso(Graphics g, float W, float H) {
        float x0 = OREJA + 16, x1 = W - OREJA - 18;
        string todo = (avisoApp + " " + avisoTitulo + " " + avisoTexto).ToLowerInvariant();
        string glifo = "\uEA8F"; Color c1 = ColorTranslator.FromHtml("#2FA8E8"), c2 = ColorTranslator.FromHtml("#7C6CFF");
        if (todo.Contains("descarg") || todo.Contains("download")) { glifo = "\uE896"; c1 = ColorTranslator.FromHtml("#2CC58A"); c2 = ColorTranslator.FromHtml("#1F9DD9"); }
        else if (todo.Contains("mensaje") || todo.Contains("message") || todo.Contains("whatsapp") || todo.Contains("correo") || todo.Contains("mail")) { glifo = "\uE715"; c1 = ColorTranslator.FromHtml("#FF9F43"); c2 = ColorTranslator.FromHtml("#FF5E7E"); }
        if (avisoGlifo != null) glifo = avisoGlifo;
        if (!avisoC1.IsEmpty) { c1 = avisoC1; c2 = avisoC2.IsEmpty ? avisoC1 : avisoC2; }
        if (avisoBoton != null) {
            using (var f = F(12.5f, true)) {
                float bw = g.MeasureString(Idioma.T(avisoBoton), f).Width + 30;
                var rbt = new RectangleF(x1 - bw, 21, bw, 32); x1 = rbt.X - 10;
                using (var p = Redondo(rbt, 17)) using (var b = new SolidBrush(c1)) g.FillPath(b, p);
                using (var b = new SolidBrush(Color.White)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(Idioma.T(avisoBoton), f, b, rbt, sf);
                Zona(rbt, "aviso_boton");
            }
        }
        var mini = avisoMini;
        var ri = mini != null ? new RectangleF(x0 + 4, 11, 54, H - 22) : new RectangleF(x0 + 6, 14, 46, 46);
        if (mini != null) {
            // Miniatura de la imagen copiada (recortada al centro)
            using (var p = Redondo(ri, 12)) {
                var cl = g.Clip; g.SetClip(p);
                float ka = Math.Max(ri.Width / mini.Width, ri.Height / mini.Height), iw = mini.Width * ka, ih = mini.Height * ka;
                g.DrawImage(mini, ri.X + (ri.Width - iw) / 2, ri.Y + (ri.Height - ih) / 2, iw, ih);
                g.Clip = cl;
            }
        } else {
            using (var p = Redondo(ri, 14)) using (var b = new LinearGradientBrush(ri, c1, c2, 45f)) g.FillPath(b, p);
            Superficie(ri, true);
            Icono(g, glifo, ri.X + ri.Width / 2, ri.Y + ri.Height / 2, 20, Color.White);
        }
        float tx = ri.Right + 12, tw = x1 - tx;
        using (var f = F(11.5f)) TextoC(g, (avisoApp != "" ? avisoApp + "  ·  " : "") + Idioma.T("ahora"), f, cGris, new RectangleF(tx, 9, tw, 15), false);
        using (var f = F(15, true)) TextoC(g, avisoTitulo, f, Color.White, new RectangleF(tx, 25, tw, 22), false);
        using (var f = F(12.5f)) TextoC(g, avisoTexto, f, Color.FromArgb(215, 218, 224), new RectangleF(tx, 46, tw, 18), false);
        // Barrita de tiempo restante (solo en las notificaciones de Windows, no en los avisos de Radar PC)
        if (avisoGlifo == null) {
        double tot = (avisoHasta - avisoInicio).TotalSeconds, k = tot > 0 ? Math.Max(0, Math.Min(1, (avisoHasta - DateTime.UtcNow).TotalSeconds / tot)) : 0;
        var rb = new RectangleF(x0 + 6, H - 10, x1 - x0 - 6, 3);
        using (var p = Redondo(rb, 1.5f)) using (var b = new SolidBrush(Tinta(Color.FromArgb(40, 255, 255, 255)))) g.FillPath(b, p);
        if (k > 0.01) using (var p = Redondo(new RectangleF(rb.X, rb.Y, (float)(rb.Width * k), rb.Height), 1.5f)) using (var b = new LinearGradientBrush(rb, c1, c2, 0f)) g.FillPath(b, p);
        }
        Zona(new RectangleF(OREJA, 0, W - OREJA * 2, H), "aviso");
    }

    // ---------------------------------------------------------------- Casa: luces WiZ y Smart Life
    int casaPag = 0;
    List<KeyValuePair<RectangleF, Dispositivo>> barrasCasa = new List<KeyValuePair<RectangleF, Dispositivo>>();
}
