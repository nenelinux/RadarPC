// Radar PC — notch de escritorio: solapa Notas (notas que se escriben ahí mismo, recordatorios y temporizador).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public partial class NotchEscritorio {
    static readonly StringFormat sfArriba = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.LineLimit };
    string notaId, notaNuevaId; EditorInline notaForm; RectangleF notaRect; Timer tNota; int notaPag; DateTime notaCopiada = DateTime.MinValue;
    RenglonNotch recForm; RectangleF recRect; string recTexto = ""; DateTime recFalta = DateTime.MinValue; int recPag;
    bool EditandoNota { get { return notaForm != null && !notaForm.IsDisposed && notaForm.Visible; } }
    bool EscribiendoRec { get { return recForm != null && !recForm.IsDisposed && recForm.Visible; } }
    bool Escribiendo { get { return EditandoNota || EscribiendoRec || EscribiendoCel; } }
    Notas.Nota NotaActual(List<Notas.Nota> l) { return l.FirstOrDefault(z => z.Id == notaId) ?? l.FirstOrDefault(); }

    // ---- Edición de la nota: se guarda sola mientras se escribe
    void EditarNota(string id) {
        CerrarRec(); CerrarNota(); var n = Notas.Lista(cfg).FirstOrDefault(z => z.Id == id); if (n == null) return; notaId = id;
        if (notaForm == null || notaForm.IsDisposed) {
            notaForm = new EditorInline(); notaForm.Padding = new Padding(0); notaForm.tb.ScrollBars = ScrollBars.None;
            notaForm.AlCancelar = () => { CerrarNota(); Pintar(); }; notaForm.AlGuardar = notaForm.AlCancelar;
            notaForm.Deactivate += (s, e) => { try { BeginInvoke((Action)(() => { CerrarNota(); Pintar(); })); } catch { } };
            tNota = new Timer { Interval = 600 }; tNota.Tick += (s, e) => { tNota.Stop(); GuardarNota(); };
            notaForm.tb.TextChanged += (s, e) => { tNota.Stop(); tNota.Start(); };
        }
        Pintar(); UbicarEscritura(); notaForm.Mostrar(n.Texto.Replace("\r", "").Replace("\n", "\r\n")); tNota.Stop();
    }
    void GuardarNota() {
        if (notaForm == null || notaForm.IsDisposed) return; var n = Notas.Lista(cfg).FirstOrDefault(z => z.Id == notaId); string t9 = notaForm.Texto.Replace("\r", "");
        if (n != null && n.Texto != t9) { n.Texto = t9; Notas.Poner(cfg, n); }
    }
    void CerrarNota() {
        if (!EditandoNota) return; tNota.Stop(); GuardarNota(); notaForm.Ocultar();
        if (notaNuevaId != null) { var n = Notas.Lista(cfg).FirstOrDefault(z => z.Id == notaNuevaId); if (n != null && n.Texto.Trim() == "") { Notas.Borrar(cfg, n); notaId = null; } notaNuevaId = null; }   // la nota nueva que quedó vacía no se guarda
    }
    void NuevaNota() {
        CerrarNota(); var l = Notas.Lista(cfg); int col = l.Count == 0 ? 0 : (l[0].Color + 1) % Notas.Colores.Length;
        var n = new Notas.Nota { Id = Guid.NewGuid().ToString("N"), Creada = DateTime.Now, Color = col, Texto = "" }; Notas.Poner(cfg, n); notaPag = 0; EditarNota(n.Id); notaNuevaId = n.Id;
    }
    // ---- Renglón para escribir un recordatorio
    void EscribirRec() {
        CerrarNota();
        if (recForm == null || recForm.IsDisposed) {
            recForm = new RenglonNotch(); recForm.AlCambiar = s => { recTexto = s; Pintar(); }; recForm.AlAceptar = CrearRec; recForm.AlSalir = () => { CerrarRec(); Pintar(); };
            recForm.Deactivate += (s, e) => { try { BeginInvoke((Action)(() => { CerrarRec(); Pintar(); })); } catch { } };
        }
        Pintar(); UbicarEscritura(); recForm.Mostrar(recTexto);
    }
    void CerrarRec() { CerrarCel(); if (EscribiendoRec) recForm.Hide(); }
    // ---- Recordatorio en tres pasos: qué, cuándo y crear. Nada se guarda hasta tocar "Crear recordatorio"
    string notasVista = "notas", recSel = "", recListo; DateTime recListoT = DateTime.MinValue; int recError;   // recError: 1 falta el texto, 2 falta cuándo, 3 ya pasó
    bool RecCuando(out DateTime cuando, out string rep) {
        rep = ""; cuando = DateTime.MinValue; int m;
        if (recElige) { cuando = recFecha; rep = recRep; return true; }
        if (recSel == "man") { cuando = DateTime.Today.AddDays(1).AddHours(9); return true; }
        if (int.TryParse(recSel, out m)) { cuando = Redondo5(DateTime.Now.AddMinutes(m)); return true; }
        var c = recTexto.Trim() == "" ? null : LeerCuando.De(recTexto, DateTime.Now); if (c == null) return false; cuando = Redondo5(c.Fecha); rep = c.Rep; return true;
    }
    void CrearRec() {
        DateTime d; string rep; bool hay = RecCuando(out d, out rep); var c = LeerCuando.De(recTexto, DateTime.Now); string que = (c != null ? c.Texto : LeerCuando.Limpiar(recTexto)).Trim();
        recError = que == "" ? 1 : !hay ? 2 : d <= DateTime.Now ? 3 : 0; if (recError > 0) { recFalta = DateTime.UtcNow; if (recError == 1) EscribirRec(); else Pintar(); return; }
        Recordatorios.Agregar(cfg, d, que, rep); recListo = Idioma.T("Listo. Te aviso") + " " + Cuando(d).ToLower(); recListoT = DateTime.UtcNow; recTexto = ""; recSel = ""; recElige = false; recPag = 0; if (recForm != null && !recForm.IsDisposed) recForm.Limpiar(); CerrarRec(); Pintar();
    }
    static DateTime Redondo5(DateTime d) { return new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0).AddMinutes(d.Second >= 30 ? 1 : 0); }   // los avisos se guardan por minuto
    // ---- Día y hora exactos, elegidos ahí mismo
    bool recElige; DateTime recMes, recFecha; string recRep = ""; DateTime recPaso = DateTime.MinValue;
    void ElegirFecha(DateTime dia) {
        var a = DateTime.Now.AddHours(1); a = new DateTime(a.Year, a.Month, a.Day, a.Hour, a.Minute / 5 * 5, 0); recFecha = dia.Date > DateTime.Today ? dia.Date.AddHours(9) : a;
        recMes = new DateTime(recFecha.Year, recFecha.Month, 1); recRep = ""; recElige = true; recSel = ""; notasVista = "rec";
    }
    void MoverFecha(int horas, int minutos) {   // sin cambiar de día
        int m = (recFecha.Hour * 60 + recFecha.Minute + horas * 60 + minutos + 1440) % 1440; if (minutos != 0) m = (recFecha.Hour * 60) + ((recFecha.Minute + minutos + 60) % 60); recFecha = recFecha.Date.AddMinutes(m); Pintar();
    }
    void RuedaFecha(PointF p, int s) { foreach (var z in zonas) if (z.Key.Contains(p)) { if (z.Value.StartsWith("rec_h")) { MoverFecha(s, 0); return; } if (z.Value.StartsWith("rec_m")) { MoverFecha(0, s * 5); return; } } }
    static readonly string[] REPS = { "", "D", "L", "S", "M" };
    void DibujarFecha(Graphics g, float x, float y, float w, float h) {
        Color cR = Color.FromArgb(235, 130, 40); float wc = Math.Min(330, w * 0.46f), cw = wc / 7;
        var ra = new RectangleF(x, y, 30, 22); Icono(g, "\uE76B", ra.X + 15, ra.Y + 11, 10, cGris); Zona(ra, "rec_prev"); var rs = new RectangleF(x + wc - 30, y, 30, 22); Icono(g, "\uE76C", rs.X + 15, rs.Y + 11, 10, cGris); Zona(rs, "rec_prox");
        using (var f = F(12.5f, true)) TextoC(g, Mayus(recMes.ToString("MMMM yyyy", Cult)), f, Color.White, new RectangleF(x + 30, y, wc - 60, 22));
        string[] ds = Idioma.Ingles ? new[] { "M", "T", "W", "T", "F", "S", "S" } : new[] { "L", "M", "M", "J", "V", "S", "D" }; using (var f = F(11)) for (int i = 0; i < 7; i++) TextoC(g, ds[i], f, cGris, new RectangleF(x + i * cw, y + 23, cw, 14));
        int des = ((int)recMes.DayOfWeek + 6) % 7, n = DateTime.DaysInMonth(recMes.Year, recMes.Month), sem = (des + n + 6) / 7; float y0 = y + 39, ch = (y + h - y0) / sem;
        for (int d = 1; d <= n; d++) {
            var dia = recMes.AddDays(d - 1); int i = des + d - 1; var rc = new RectangleF(x + (i % 7) * cw, y0 + (i / 7) * ch, cw, ch); bool sel = dia == recFecha.Date, hoy = dia == DateTime.Today, pas = dia < DateTime.Today;
            float al = Math.Min(ch - 1, 24), an = Math.Min(cw - 4, 36); var rq = new RectangleF(rc.X + (cw - an) / 2, rc.Y + (ch - al) / 2, an, al); if (sel) { using (var p = Redondo(rq, al / 2)) using (var b = new SolidBrush(cR)) g.FillPath(b, p); Superficie(rq, true); } else if (hoy) Caja(g, rq, cBoton, al / 2);
            using (var f = F(12.5f, sel || hoy)) TextoC(g, d.ToString(), f, pas ? Color.FromArgb(110, 150, 152, 160) : Color.White, rq); if (!pas) Zona(rc, "rec_dia:" + d);
        }
        LineaV(g, x + wc + 20, y + 4, y + h - 4); float xr = x + wc + 40, wr = x + w - xr; bool paso = (DateTime.UtcNow - recPaso).TotalSeconds < 3;
        string dl = recFecha.Date == DateTime.Today ? Idioma.T("Hoy") : recFecha.Date == DateTime.Today.AddDays(1) ? Idioma.T("Mañana") : Mayus(recFecha.ToString(Idioma.Ingles ? "dddd, MMMM d" : "dddd d 'de' MMMM", Cult));
        using (var f = F(14.5f, true)) TextoC(g, paso ? Idioma.T("Esa hora ya pasó") : dl, f, paso ? Color.FromArgb(255, 130, 130) : Color.White, new RectangleF(xr, y, wr, 24), false);
        // Hora y minutos: flechas o rueda del mouse
        float bw = 118, by = y + 32, bh = 44;
        for (int k = 0; k < 2; k++) {
            var rb = new RectangleF(xr + k * (bw + 22), by, bw, bh); string z = k == 0 ? "rec_h" : "rec_m"; Caja(g, rb, cBoton, 14); var r1 = new RectangleF(rb.X, rb.Y, 34, bh); var r2 = new RectangleF(rb.Right - 34, rb.Y, 34, bh);
            Icono(g, "\uE738", r1.X + 19, r1.Y + bh / 2, 11, cGris); Zona(r1, z + "-"); Icono(g, "\uE710", r2.X + 15, r2.Y + bh / 2, 11, cGris); Zona(r2, z + "+"); Zona(rb, z);
            using (var f = F(20, true)) TextoC(g, (k == 0 ? recFecha.Hour : recFecha.Minute).ToString("00"), f, Color.White, rb);
        }
        using (var f = F(20, true)) TextoC(g, ":", f, cGris, new RectangleF(xr + bw, by - 1, 22, bh));
        using (var f = F(13)) Texto(g, Idioma.T("Repetir"), f, cGris, xr, by + bh + 21); float lr; using (var f = F(13)) lr = g.MeasureString(Idioma.T("Repetir"), f).Width + 10;
        var rp = new RectangleF(xr + lr, by + bh + 12, bw * 2 + 22 - lr, 34); Caja(g, rp, cBoton, 17); using (var f = F(12.5f, true)) TextoC(g, recRep == "" ? Idioma.T("No, una sola vez") : LeerCuando.NombreRep(recRep), f, recRep == "" ? Color.White : Mezcla(cR, Color.White, 0.3f), new RectangleF(rp.X, rp.Y, rp.Width - 16, 34)); Icono(g, "\uE76C", rp.Right - 18, rp.Y + 17, 9, cGris); Zona(rp, "rec_rep");
        if (rp.Bottom + 24 < y + h) using (var f = F(11.5f)) TextoC(g, Idioma.T("Si la PC está apagada, te aviso al prenderla."), f, cGris, new RectangleF(xr, rp.Bottom + 6, wr, 18), false);
    }
    // En el tema clásico los botones casi no se distinguían de la tarjeta
    Color cBoton { get { return TemaH > 0 ? cCaja2 : Mezcla(cCaja, Color.White, 0.10f); } }
    void GestionNotas() {
        if (!Escribiendo) return;
        if (pestana != (EscribiendoCel ? "bandeja" : "notas") || t < 1 || tObjetivo != 1 || modoAviso || !Visible) { CerrarNota(); CerrarRec(); return; }
        UbicarEscritura();
    }
    void UbicarEscritura() {
        var m = Monitor().Bounds; float w = Ancho() * esc; int sx = (int)(m.Left + (m.Width - w) / 2f), sy = m.Top + (int)(MargenIsla * esc);
        Func<RectangleF, Rectangle> a = q => new Rectangle(sx + (int)(q.X * esc), sy + (int)(q.Y * esc), (int)(q.Width * esc), (int)(q.Height * esc));
        if (notaForm != null && !notaForm.IsDisposed && !notaRect.IsEmpty) { var q = a(notaRect); if (notaForm.Bounds != q) notaForm.Bounds = q; PonerFuente(notaForm.tb, 14.5f); }
        if (recForm != null && !recForm.IsDisposed && !recRect.IsEmpty) { var q = a(recRect); if (recForm.Bounds != q) recForm.Bounds = q; PonerFuente(recForm.tb, 14.5f); }
        if (celForm != null && !celForm.IsDisposed && !celRect.IsEmpty) { var q = a(celRect); if (celForm.Bounds != q) celForm.Bounds = q; PonerFuente(celForm.tb, 14.5f); }
    }
    void PonerFuente(TextBox tb, float px) { float z = px * esc; if (Math.Abs(tb.Font.Size - z) < 0.1f && tb.Font.Unit == GraphicsUnit.Pixel) return; tb.Font = new Font(FuenteTexto(), z, GraphicsUnit.Pixel); }
    bool AccionNotas(string a) {
        if (a == "nota_nueva") NuevaNota();
        else if (a == "nota_txt") { var n = NotaActual(Notas.Lista(cfg)); if (n == null) NuevaNota(); else EditarNota(n.Id); }
        else if (a.StartsWith("nota:")) { CerrarNota(); notaId = a.Substring(5); Pintar(); }
        else if (a == "nota_ant") { notaPag = Math.Max(0, notaPag - 1); Pintar(); } else if (a == "nota_sig") { notaPag++; Pintar(); }
        else if (a == "nota_copiar") { GuardarSiEdita(); var n = NotaActual(Notas.Lista(cfg)); if (n != null && n.Texto.Trim() != "") { try { Clipboard.SetText(n.Texto.Replace("\r", "").Replace("\n", "\r\n")); notaCopiada = DateTime.UtcNow; } catch { } } Pintar(); }
        else if (a == "nota_color") { GuardarSiEdita(); var n = NotaActual(Notas.Lista(cfg)); if (n != null) { n.Color = (n.Color + 1) % Notas.Colores.Length; Notas.Poner(cfg, n); } Pintar(); }
        else if (a == "nota_ventana") { CerrarNota(); var n = NotaActual(Notas.Lista(cfg)); if (n != null) { Cerrar(); new NotaVentana(cfg, n, null).Show(); } }
        else if (a.StartsWith("nota_borrar:")) {
            CerrarNota(); var n = Notas.Lista(cfg).FirstOrDefault(z => z.Id == a.Substring(12)); if (n == null) { Pintar(); return true; }
            if (n.Texto.Trim() != "") { fijado = true; bool si; try { si = MessageBox.Show(Idioma.T("¿Borrar esta nota?"), "Radar PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; } finally { fijado = false; } if (!si) { Pintar(); return true; } }
            Notas.Borrar(cfg, n); notaId = null; Pintar();
        }
        else if (a == "rec_txt") EscribirRec();
        else if (a == "rec_ant") { recPag = Math.Max(0, recPag - 1); Pintar(); } else if (a == "rec_sig") { recPag++; Pintar(); }
        else if (a.StartsWith("rec_en:")) { string v = a.Substring(7); recSel = recSel == v ? "" : v; recElige = false; recError = 0; Pintar(); }
        else if (a == "rec_fecha") { if (recElige) recElige = false; else ElegirFecha(DateTime.Today); recError = 0; Pintar(); }
        else if (a == "rec_crear") CrearRec();
        else if (a.StartsWith("vista:")) { CerrarNota(); CerrarRec(); notasVista = a.Substring(6); recElige = false; Pintar(); }
        else if (a == "tmp-" || a == "tmp+") { tmpMin = Math.Max(1, Math.Min(180, tmpMin + (a == "tmp+" ? 1 : -1) * (tmpMin > 30 || (tmpMin == 30 && a == "tmp+") ? 5 : 1))); Pintar(); }
        else if (a == "tmp_ok") { Temporizador.Iniciar(tmpMin, Idioma.T("Temporizador"), false); Pintar(); }
        else if (a == "rec_prev") { if (recMes > DateTime.Today) recMes = recMes.AddMonths(-1); Pintar(); } else if (a == "rec_prox") { recMes = recMes.AddMonths(1); Pintar(); }
        else if (a.StartsWith("rec_dia:")) { recFecha = recMes.AddDays(int.Parse(a.Substring(8)) - 1) + recFecha.TimeOfDay; Pintar(); }
        else if (a == "rec_h-" || a == "rec_h+") MoverFecha(a == "rec_h+" ? 1 : -1, 0); else if (a == "rec_m-" || a == "rec_m+") MoverFecha(0, a == "rec_m+" ? 5 : -5); else if (a == "rec_h" || a == "rec_m") { }
        else if (a == "rec_rep") { recRep = REPS[(Array.IndexOf(REPS, recRep) + 1) % REPS.Length]; Pintar(); }
        else return false;
        return true;
    }
    void GuardarSiEdita() { if (EditandoNota) { tNota.Stop(); GuardarNota(); } }

    static string Faltan(DateTime d) {
        var q = d - DateTime.Now; if (q.TotalMinutes < 1) return Idioma.T("ahora"); int dd = (int)q.TotalDays, hh = q.Hours, mm = q.Minutes; string p = Idioma.Ingles ? "in " : "en ";
        return p + (dd > 0 ? dd + " d" + (hh > 0 && dd < 7 ? " " + hh + " h" : "") : hh > 0 ? hh + " h" + (mm > 0 ? " " + mm + " min" : "") : mm + " min");
    }
    string Cuando(DateTime d) {
        string dia = d.Date == DateTime.Today ? Idioma.T("Hoy") : d.Date == DateTime.Today.AddDays(1) ? Idioma.T("Mañana") : (d.Date - DateTime.Today).Days < 7 ? Mayus(d.ToString("dddd", Cult)) : Mayus(d.ToString("ddd", Cult).Replace(".", "")) + " " + d.Day + " " + Mes3(d);
        return dia + ", " + d.ToString("H:mm");
    }

    // Tres herramientas, una por vez. Cada una dice para qué sirve y tiene un solo botón de color: el que hay que tocar
    int tmpMin = 20; static readonly Color cRec = Color.FromArgb(235, 130, 40), cTmp = Color.FromArgb(46, 160, 132);
    void DibujarNotas(Graphics g, float x, float y, float w, float h) {
        int nr = Recordatorios.Lista(cfg).Count; var op = new[] { new[] { "notas", "\uE70B", Idioma.T("Notas"), "" }, new[] { "rec", "\uEA8F", Idioma.T("Recordatorios"), nr > 0 ? nr.ToString() : "" }, new[] { "tmp", "\uE916", Idioma.T("Temporizador"), Temporizador.Activo ? Temporizador.Restante() : "" } };
        var rs = new RectangleF(x, y, w, 44); Caja(g, rs, cCaja, 22); float bw = (w - 8) / 3;
        for (int i = 0; i < 3; i++) {
            var rb = new RectangleF(x + 4 + i * bw, y + 4, bw, 36); bool on = notasVista == op[i][0]; Color c = i == 0 ? TabCol : i == 1 ? cRec : cTmp; if (on) Boton(g, rb, i == 0 ? Color.FromArgb(186, 146, 30) : c, 18); else if (hoverZ == "vista:" + op[i][0]) Caja(g, rb, cBoton, 18);
            using (var f = F(13.5f, true)) { string s = op[i][2] + (op[i][3] != "" ? "  " + op[i][3] : ""); float sw = g.MeasureString(s, f).Width + 24, tx = rb.X + (rb.Width - sw) / 2; Icono(g, op[i][1], tx + 9, rb.Y + 18, 14, on ? Color.White : i == 1 ? Color.FromArgb(255, 159, 67) : i == 2 ? Color.FromArgb(76, 208, 170) : c); Texto(g, s, f, Color.White, tx + 24, rb.Y + 9); } Zona(rb, "vista:" + op[i][0]);
        }
        var r = new RectangleF(x, y + 56, w, h - 56); if (notasVista == "rec") VistaRec(g, r); else if (notasVista == "tmp") VistaTmp(g, r); else VistaNotas(g, r);
    }
    void Boton(Graphics g, RectangleF r, Color c, float rad) { using (var p = Redondo(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p); Superficie(r, true); }
    // Botón gris con ícono y palabra. Devuelve dónde termina
    float BotonTexto(Graphics g, float x, float y, string glifo, string txt, string zona, Color ci) {
        using (var f = F(12.5f, true)) { float bw = g.MeasureString(txt, f).Width + 42; var r = new RectangleF(x, y, bw, 32); Caja(g, r, cBoton, 16); if (glifo == "") { using (var b = new SolidBrush(ci)) g.FillEllipse(b, r.X + 14, r.Y + 10, 12, 12); } else Icono(g, glifo, r.X + 19, r.Y + 16, 12, ci); TextoC(g, txt, f, Color.White, new RectangleF(r.X + 31, r.Y, bw - 32, 32), false); Zona(r, zona); return r.Right + 6; }
    }
    // ---- Notas: la lista a la izquierda, la hoja a la derecha
    void VistaNotas(Graphics g, RectangleF r) {
        var l = Notas.Lista(cfg); var act = NotaActual(l); const float wl = 224; Func<Notas.Nota, Color> col = n => Notas.Colores[Math.Max(0, Math.Min(Notas.Colores.Length - 1, n.Color))]; Color cN = act == null ? TabCol : col(act);
        var rn = new RectangleF(r.X, r.Y, wl, 42); Boton(g, rn, Color.FromArgb(186, 146, 30), 14); using (var f = F(14, true)) { string s = Idioma.T("Nueva nota"); float sw = g.MeasureString(s, f).Width + 22, tx = rn.X + (wl - sw) / 2; Icono(g, "\uE710", tx + 7, rn.Y + 21, 13, Color.White); Texto(g, s, f, Color.White, tx + 22, rn.Y + 12); } Zona(rn, "nota_nueva");
        var rl = new RectangleF(r.X, r.Y + 52, wl, r.Height - 52); Caja(g, rl, cCaja, 18);
        if (l.Count == 0) using (var f = F(13)) TextoC(g, Idioma.T("Tus notas van a aparecer acá."), f, cGris, new RectangleF(rl.X + 20, rl.Y, wl - 40, rl.Height), true, true);
        else {
            int caben = Math.Max(1, (int)((rl.Height - 12) / 50)); if (l.Count > caben) caben = Math.Max(1, (int)((rl.Height - 36) / 48)); float rh = Math.Min(54, (rl.Height - 12 - (l.Count > caben ? 24 : 0)) / caben); int pags = (l.Count + caben - 1) / caben; notaPag = Math.Max(0, Math.Min(notaPag, pags - 1));
            for (int k = 0; k < caben && notaPag * caben + k < l.Count; k++) {
                var n = l[notaPag * caben + k]; var q = new RectangleF(rl.X + 6, rl.Y + 6 + k * rh, wl - 12, rh - 2); bool on = n == act; if (on) Caja(g, q, cBoton, 13);
                var pr = (n.Texto ?? "").Trim().Split('\n'); string ti = pr[0].Trim() == "" ? Idioma.T("Nota vacía") : pr[0].Trim(); using (var b = new SolidBrush(col(n))) g.FillEllipse(b, q.X + 12, q.Y + q.Height / 2 - 5, 10, 10);
                using (var f = F(13, true)) TextoC(g, ti, f, Color.White, new RectangleF(q.X + 32, q.Y + q.Height / 2 - 18, q.Width - 40, 18), false); using (var f = F(11.5f)) TextoC(g, n.Creada.Date == DateTime.Today ? Idioma.T("Hoy") : n.Creada.Day + " " + Mes3(n.Creada), f, cGris, new RectangleF(q.X + 32, q.Y + q.Height / 2 + 1, q.Width - 40, 16), false); Zona(q, "nota:" + n.Id);
            }
            if (pags > 1) { float py = rl.Bottom - 26, cx = rl.X + wl / 2; using (var f = F(11.5f)) TextoC(g, (notaPag + 1) + " / " + pags, f, cGris, new RectangleF(cx - 30, py, 60, 20)); var ra = new RectangleF(cx - 62, py, 28, 20); Icono(g, "\uE76B", ra.X + 14, ra.Y + 10, 10, cGris); Zona(ra, "nota_ant"); var rs = new RectangleF(cx + 34, py, 28, 20); Icono(g, "\uE76C", rs.X + 14, rs.Y + 10, 10, cGris); Zona(rs, "nota_sig"); }
        }
        // La hoja: color liso para que el cuadro de Windows quede igual al escribir
        var rt = new RectangleF(r.X + wl + 12, r.Y, r.Width - wl - 12, r.Height - (act == null ? 0 : 44)); Color fondo = Mezcla(Solido(cCaja, rt.Y + rt.Height / 2), cN, act == null ? 0f : TemaH == 1 ? 0.20f : 0.09f);
        using (var p = Redondo(rt, 18)) { using (var b = new SolidBrush(fondo)) g.FillPath(b, p); using (var pn = new Pen(EditandoNota ? Color.FromArgb(200, cN) : ColorLinea, EditandoNota ? 1.5f : 1f)) g.DrawPath(pn, p); }
        notaRect = new RectangleF(rt.X + 18, rt.Y + 15, rt.Width - 36, rt.Height - 30); if (notaForm != null && !notaForm.IsDisposed) notaForm.Colores(fondo, LetraCampo);
        if (act == null) {
            Icono(g, "\uE70B", rt.X + rt.Width / 2, rt.Y + rt.Height / 2 - 44, 28, cN); using (var f = F(17, true)) TextoC(g, Idioma.T("Tocá acá y empezá a escribir"), f, Color.White, new RectangleF(rt.X, rt.Y + rt.Height / 2 - 16, rt.Width, 26)); using (var f = F(13.5f)) TextoC(g, Idioma.T("Sirve para anotar lo que no querés olvidarte. Se guarda sola."), f, cGris, new RectangleF(rt.X + 30, rt.Y + rt.Height / 2 + 12, rt.Width - 60, 22)); Zona(rt, "nota_txt"); return;
        }
        if (!EditandoNota) { bool vacia = act.Texto.Trim() == ""; using (var f = F(14.5f)) g.DrawString(vacia ? Idioma.T("Tocá acá y empezá a escribir") : act.Texto, f, Pincel(Tinta(vacia ? cGris : Color.White)), new RectangleF(notaRect.X - 2, notaRect.Y - 1, notaRect.Width + 4, notaRect.Height + 4), sfArriba); Zona(rt, "nota_txt"); }
        bool cop = (DateTime.UtcNow - notaCopiada).TotalSeconds < 1.6; float bx = rt.X, by = rt.Bottom + 12; bx = BotonTexto(g, bx, by, "", Idioma.T("Color"), "nota_color", cN); bx = BotonTexto(g, bx, by, cop ? "\uE73E" : "\uE8C8", Idioma.T(cop ? "Copiado" : "Copiar"), "nota_copiar", cop ? Color.FromArgb(76, 208, 125) : cGris); bx = BotonTexto(g, bx, by, "\uE8A7", Idioma.T("Abrir aparte"), "nota_ventana", cGris);
        float an; using (var f = F(12.5f, true)) an = g.MeasureString(Idioma.T("Borrar"), f).Width + 42; BotonTexto(g, rt.Right - an, by, "\uE74D", Idioma.T("Borrar"), "nota_borrar:" + act.Id, Color.FromArgb(255, 120, 120));
    }
    // ---- Recordatorios
    void Paso(Graphics g, float x, float y, string num, string txt) { using (var b = new SolidBrush(cRec)) g.FillEllipse(b, x, y, 22, 22); Superficie(new RectangleF(x, y, 22, 22), true); using (var f = F(12.5f, true)) TextoC(g, num, f, Color.White, new RectangleF(x, y, 22, 22)); using (var f = F(14.5f, true)) Texto(g, txt, f, Color.White, x + 30, y + 1); }
    void VistaRec(Graphics g, RectangleF r) {
        Color cR = Color.FromArgb(255, 159, 67), rojo = Color.FromArgb(255, 130, 130); bool falta = (DateTime.UtcNow - recFalta).TotalSeconds < 3.5; int er = falta ? recError : 0; DateTime cu; string rep; bool hay = RecCuando(out cu, out rep), listo = (DateTime.UtcNow - recListoT).TotalSeconds < 4;
        float hf = recElige ? r.Height : 166; var rf = new RectangleF(r.X, r.Y, r.Width, hf); Caja(g, rf, cCaja, 18); float x = rf.X + 16, w = rf.Width - 32, y = rf.Y + 14;
        // 1. Qué
        Paso(g, x, y + 10, "1", Idioma.T("¿Qué te recuerdo?")); float lq; using (var f = F(14.5f, true)) lq = 30 + g.MeasureString(Idioma.T("¿Qué te recuerdo?"), f).Width + 12; var ri = new RectangleF(x + lq, y, w - lq, 42); Color fondo = Solido(cCaja2, ri.Y + 21);
        using (var p = Redondo(ri, 14)) { using (var b = new SolidBrush(fondo)) g.FillPath(b, p); using (var pn = new Pen(er == 1 ? rojo : EscribiendoRec ? Color.FromArgb(190, cR) : ColorLinea, er == 1 || EscribiendoRec ? 1.5f : 1f)) g.DrawPath(pn, p); }
        recRect = new RectangleF(ri.X + 16, ri.Y + 11, ri.Width - 32, 22); if (recForm != null && !recForm.IsDisposed) recForm.Colores(fondo, LetraCampo);
        if (!EscribiendoRec) using (var f = F(14.5f)) TextoC(g, recTexto != "" ? recTexto : Idioma.T(er == 1 ? "Escribí acá qué querés recordar" : "Por ejemplo: llamar al dentista"), f, recTexto != "" ? Color.White : er == 1 ? rojo : cGris, new RectangleF(recRect.X, ri.Y, recRect.Width, ri.Height), false); Zona(ri, "rec_txt");
        // 2. Cuándo
        y = ri.Bottom + 12; string tq = Idioma.T("¿Cuándo?"); Paso(g, x, y + 6, "2", tq); float cx = x, cy = y; using (var f = F(14.5f, true)) cx += 30 + g.MeasureString(Idioma.T("¿Cuándo?"), f).Width + 10;
        using (var f = F(12.5f, true)) foreach (var o in new[] { new[] { "5", "En 5 min" }, new[] { "30", "En 30 min" }, new[] { "60", "En 1 hora" }, new[] { "man", "Mañana a las 9" }, new[] { "fecha", "Elegir fecha" } }) {
            bool fe = o[0] == "fecha", on = fe ? recElige : recSel == o[0]; string s = Idioma.T(o[1]); float bw = g.MeasureString(s, f).Width + (fe ? 42 : 24); var rb = new RectangleF(cx, cy, bw, 34); if (on) Boton(g, rb, cRec, 17); else Caja(g, rb, cBoton, 17); if (er == 2) using (var p = Redondo(rb, 17)) using (var pn = new Pen(rojo, 1.2f)) g.DrawPath(pn, p);
            if (fe) { Icono(g, "\uE787", rb.X + 19, rb.Y + 17, 12, on ? Color.White : cR); TextoC(g, s, f, Color.White, new RectangleF(rb.X + 31, rb.Y, bw - 32, 34), false); } else TextoC(g, s, f, Color.White, rb); Zona(rb, fe ? "rec_fecha" : "rec_en:" + o[0]); cx += bw + 5;
        }
        // 3. Crear
        float yb = rf.Bottom - 50; if (recElige) DibujarFecha(g, x, cy + 44, w, yb - cy - 52);
        string tb = Idioma.T("Crear recordatorio"); float an; using (var f = F(13.5f, true)) { an = g.MeasureString(tb, f).Width + 40; var rb = new RectangleF(rf.Right - 14 - an, yb, an, 38); bool lista = hay && recTexto.Trim() != ""; if (lista) Boton(g, rb, cRec, 19); else Caja(g, rb, cBoton, 19); TextoC(g, tb, f, lista ? Color.White : cGris, rb); Zona(rb, "rec_crear"); }
        string res = listo ? recListo : hay && cu > DateTime.Now ? Idioma.T("Te aviso") + " " + Cuando(cu).ToLower() + (rep != "" ? ", " + LeerCuando.NombreRep(rep).ToLower() : "") : ""; float wt = w - an - 14;
        if (res != "") { Icono(g, listo ? "\uE73E" : "\uEA8F", x + 9, yb + 19, 14, listo ? Color.FromArgb(76, 208, 125) : cR); using (var f = F(13.5f, true)) TextoC(g, res, f, listo ? Color.FromArgb(76, 208, 125) : Color.White, new RectangleF(x + 28, yb, wt - 28, 38), false); }
        else using (var f = F(12.5f, er > 1)) TextoC(g, Idioma.T(er == 2 ? "Elegí cuándo" : er == 3 ? "Esa hora ya pasó" : "Si la PC está apagada, te aviso al prenderla."), f, er > 1 ? rojo : cGris, new RectangleF(x, yb, wt, 38), false);
        if (recElige) return;
        // Los que ya están
        var l = Recordatorios.Lista(cfg); var rl = new RectangleF(r.X, rf.Bottom + 12, r.Width, r.Bottom - rf.Bottom - 12); Caja(g, rl, cCaja, 18);
        if (l.Count == 0) { using (var f = F(13.5f)) TextoC(g, Idioma.T("Acá vas a ver tus recordatorios."), f, cGris, rl); return; }
        float y0 = rl.Y + 6, alto = rl.Height - 12; int caben = Math.Max(1, (int)(alto / 38)); bool pagina = l.Count > caben; if (pagina) caben = Math.Max(1, (int)((alto - 24) / 36)); float rh = Math.Min(44, (pagina ? alto - 24 : alto) / caben); int pagsR = (l.Count + caben - 1) / caben; recPag = Math.Max(0, Math.Min(recPag, pagsR - 1));
        for (int k = 0; k < caben; k++) {
            int i = recPag * caben + k; if (i >= l.Count) break; var q = l[i]; float yy = y0 + k * rh, my = yy + rh / 2; if (k > 0) Linea(g, rl.X + 16, rl.Right - 16, yy);
            Icono(g, "\uEA8F", rl.X + 26, my, 13, cR); var rx = new RectangleF(rl.Right - 42, my - 15, 30, 30); Icono(g, "\uE74D", rx.X + 15, my, 13, cGris); Zona(rx, "rec_borrar:" + i); float d = rx.X - 8;
            using (var f = F(12.5f)) { string s = Faltan(q.Cuando); float sw = g.MeasureString(s, f).Width; Texto(g, s, f, cGris, d - sw, my - 8); d -= Math.Max(sw, 96) + 10; } using (var f = F(12.5f, true)) { string s = Cuando(q.Cuando); float sw = g.MeasureString(s, f).Width; Texto(g, s, f, Color.White, d - sw, my - 8); d -= sw + 10; }
            if (q.Rep != "") using (var f = F(11.5f, true)) { string s = LeerCuando.NombreRep(q.Rep); float sw = g.MeasureString(s, f).Width + 18; var rp = new RectangleF(d - sw, my - 11, sw, 22); using (var p = Redondo(rp, 11)) using (var b = new SolidBrush(Color.FromArgb(TemaH == 1 ? 70 : 48, cR))) Velo(g, b, p); TextoC(g, s, f, Mezcla(cR, Color.White, 0.2f), rp); d -= sw + 10; }
            using (var f = F(13.5f)) TextoC(g, q.Texto, f, Color.White, new RectangleF(rl.X + 46, yy, d - rl.X - 46, rh), false);
        }
        if (pagina) {
            float py = rl.Bottom - 26; using (var f = F(11.5f)) TextoC(g, (recPag + 1) + " / " + pagsR, f, cGris, new RectangleF(rl.X + rl.Width / 2 - 30, py, 60, 20));
            var ra = new RectangleF(rl.X + rl.Width / 2 - 60, py, 26, 20); Icono(g, "\uE76B", ra.X + 13, ra.Y + 10, 10, cGris); Zona(ra, "rec_ant"); var rs = new RectangleF(rl.X + rl.Width / 2 + 34, py, 26, 20); Icono(g, "\uE76C", rs.X + 13, rs.Y + 10, 10, cGris); Zona(rs, "rec_sig");
        }
    }
    // ---- Temporizador
    void VistaTmp(Graphics g, RectangleF r) {
        Caja(g, r, cCaja, 18); float cx = r.X + r.Width / 2; Color cT = Color.FromArgb(76, 208, 170); r.Y += Math.Max(0, (r.Height - 312) / 2);
        if (Temporizador.Activo) {
            string q = Temporizador.Pomodoro ? Idioma.T(Temporizador.Descanso ? "Descanso" : "A trabajar") : Idioma.T("Te aviso cuando termine"); using (var f = F(15)) TextoC(g, q, f, cGris, new RectangleF(r.X, r.Y + 62, r.Width, 24)); using (var f = F(76, true)) TextoC(g, Temporizador.Restante(), f, Color.White, new RectangleF(r.X, r.Y + 92, r.Width, 100));
            var rb = new RectangleF(cx - 200, r.Y + 214, 400, 10); Caja(g, rb, Hueco(Color.FromArgb(70, 72, 80)), 5); float k = (float)Math.Max(0, Math.Min(1, Temporizador.FraccionRestante)); if (k > 0.01f) using (var p = Redondo(new RectangleF(rb.X, rb.Y, Math.Max(10, rb.Width * k), 10), 5)) using (var b = new SolidBrush(cT)) g.FillPath(b, p);
            var rc = new RectangleF(cx - 70, r.Y + 252, 140, 42); Caja(g, rc, cBoton, 21); using (var f = F(14, true)) TextoC(g, Idioma.T("Cancelar"), f, Color.FromArgb(255, 120, 120), rc); Zona(rc, "tmp_cancelar"); return;
        }
        using (var f = F(19, true)) TextoC(g, Idioma.T("¿En cuánto te aviso?"), f, Color.White, new RectangleF(r.X, r.Y + 24, r.Width, 28)); using (var f = F(13.5f)) TextoC(g, Idioma.T("Tocá un tiempo y arranca. Cuando termina, suena y te avisa."), f, cGris, new RectangleF(r.X, r.Y + 54, r.Width, 22));
        float tw = 138, gap = 12, bx = cx - (tw * 4 + gap * 3) / 2, by = r.Y + 94; string[] zs = { "tmp5", "tmp10", "tmp15", "tmp30" }, ts = { "5", "10", "15", "30" };
        for (int i = 0; i < 4; i++) { var rb = new RectangleF(bx + i * (tw + gap), by, tw, 86); Caja(g, rb, cBoton, 20); using (var f = F(32, true)) TextoC(g, ts[i], f, Color.White, new RectangleF(rb.X, rb.Y + 10, tw, 42)); using (var f = F(13)) TextoC(g, Idioma.T("minutos"), f, cGris, new RectangleF(rb.X, rb.Y + 54, tw, 20)); Zona(rb, zs[i]); }
        // Otro tiempo y Pomodoro, uno al lado del otro
        float ww = tw * 2 + gap; by += 100; var r1 = new RectangleF(bx, by, ww, 104); using (var f = F(14, true)) Texto(g, Idioma.T("Otro tiempo"), f, Color.White, r1.X + 4, r1.Y + 6);
        var rm = new RectangleF(r1.X, r1.Y + 36, 160, 44); Caja(g, rm, cBoton, 22); var a1 = new RectangleF(rm.X, rm.Y, 44, 44); var a2 = new RectangleF(rm.Right - 44, rm.Y, 44, 44); Icono(g, "\uE738", a1.X + 23, a1.Y + 22, 12, cGris); Zona(a1, "tmp-"); Icono(g, "\uE710", a2.X + 21, a2.Y + 22, 12, cGris); Zona(a2, "tmp+"); using (var f = F(15, true)) TextoC(g, tmpMin + " min", f, Color.White, rm);
        var rk = new RectangleF(rm.Right + 10, rm.Y, 104, 44); Boton(g, rk, cTmp, 22); using (var f = F(14, true)) TextoC(g, Idioma.T("Empezar"), f, Color.White, rk); Zona(rk, "tmp_ok");
        var r2 = new RectangleF(bx + ww + gap, by, ww, 104); Caja(g, new RectangleF(r2.X, r2.Y + 2, ww, 88), cBoton, 20); Zona(new RectangleF(r2.X, r2.Y + 2, ww, 88), "tmp25"); Icono(g, "\uE916", r2.X + 32, r2.Y + 46, 20, cT); using (var f = F(14, true)) Texto(g, "Pomodoro", f, Color.White, r2.X + 60, r2.Y + 16); using (var f = F(12.5f)) TextoC(g, Idioma.T("25 minutos para concentrarte y 5 de descanso, hasta que lo pares."), f, cGris, new RectangleF(r2.X + 60, r2.Y + 38, ww - 76, 40), false, true);
    }
}

// Cuadro de texto de un renglón, sin bordes, que se apoya sobre el dibujo del notch
public class RenglonNotch : Form {
    public TextBox tb; public Action<string> AlCambiar; public Action AlAceptar, AlSalir;
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x8; return cp; } }
    public RenglonNotch() {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(40, 40, 46);
        tb = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = BackColor, ForeColor = Color.White };
        tb.TextChanged += (s, e) => { if (AlCambiar != null) AlCambiar(tb.Text); };
        tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (AlAceptar != null) AlAceptar(); } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; if (AlSalir != null) AlSalir(); } };
        Controls.Add(tb);
    }
    public void Colores(Color fondo, Color letra) { if (BackColor == fondo && tb.ForeColor == letra) return; BackColor = fondo; tb.BackColor = fondo; tb.ForeColor = letra; }
    public void Mostrar(string s) { if (tb.Text != s) tb.Text = s; if (!Visible) Show(); BringToFront(); try { Activate(); tb.Focus(); tb.SelectionStart = tb.TextLength; } catch { } }
    public void Limpiar() { tb.Text = ""; }
}
