// Radar PC — notch de escritorio: solapa Notas (notas que se escriben ahí mismo, recordatorios y temporizador).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public partial class NotchEscritorio {
    const float ALTO_NOTAS = 620;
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
            recForm = new RenglonNotch(); recForm.AlCambiar = s => { recTexto = s; Pintar(); }; recForm.AlAceptar = () => AgregarRec(0); recForm.AlSalir = () => { CerrarRec(); Pintar(); };
            recForm.Deactivate += (s, e) => { try { BeginInvoke((Action)(() => { CerrarRec(); Pintar(); })); } catch { } };
        }
        Pintar(); UbicarEscritura(); recForm.Mostrar(recTexto);
    }
    void CerrarRec() { CerrarCel(); if (EscribiendoRec) recForm.Hide(); }
    void AgregarRec(int minutos) {
        if (minutos == 0 && recElige) { GuardarFecha(); return; }
        string t9 = LeerCuando.Limpiar(recTexto); var c = minutos > 0 ? null : LeerCuando.De(recTexto, DateTime.Now);
        if (minutos == 0 && (t9 == "" || c == null)) { recFalta = DateTime.UtcNow; Pintar(); return; }
        if (minutos > 0) Recordatorios.Agregar(cfg, Redondo5(DateTime.Now.AddMinutes(minutos)), t9 == "" ? Idioma.T("Recordatorio") : t9);
        else Recordatorios.Agregar(cfg, Redondo5(c.Fecha), c.Texto == "" ? Idioma.T("Recordatorio") : c.Texto, c.Rep);
        recTexto = ""; if (recForm != null && !recForm.IsDisposed) recForm.Limpiar(); recPag = 0; Pintar();
    }
    static DateTime Redondo5(DateTime d) { return new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0).AddMinutes(d.Second >= 30 ? 1 : 0); }   // los avisos se guardan por minuto
    // ---- Día y hora exactos, elegidos ahí mismo
    bool recElige; DateTime recMes, recFecha; string recRep = ""; DateTime recPaso = DateTime.MinValue;
    void ElegirFecha(DateTime dia) {
        var a = DateTime.Now.AddHours(1); a = new DateTime(a.Year, a.Month, a.Day, a.Hour, a.Minute / 5 * 5, 0); recFecha = dia.Date > DateTime.Today ? dia.Date.AddHours(9) : a;
        recMes = new DateTime(recFecha.Year, recFecha.Month, 1); recRep = ""; recElige = true;
    }
    void GuardarFecha() {
        if (recFecha <= DateTime.Now) { recPaso = DateTime.UtcNow; Pintar(); return; }
        var c = LeerCuando.De(recTexto, DateTime.Now); string t9 = c != null ? c.Texto : LeerCuando.Limpiar(recTexto);   // si el texto también decía cuándo, vale lo elegido
        Recordatorios.Agregar(cfg, recFecha, t9 == "" ? Idioma.T("Recordatorio") : t9, recRep); recTexto = ""; if (recForm != null && !recForm.IsDisposed) recForm.Limpiar(); recElige = false; recPag = 0; Pintar();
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
        var rp = new RectangleF(xr, by + bh + 12, bw, 34); Caja(g, rp, cBoton, 17); using (var f = F(12.5f, true)) TextoC(g, recRep == "" ? Idioma.T("Una vez") : LeerCuando.NombreRep(recRep), f, recRep == "" ? Color.White : Mezcla(cR, Color.White, 0.3f), rp); Zona(rp, "rec_rep");
        var rg = new RectangleF(xr + bw + 22, rp.Y, bw, 34); using (var p = Redondo(rg, 17)) using (var b = new SolidBrush(cR)) g.FillPath(b, p); Superficie(rg, true); using (var f = F(12.5f, true)) TextoC(g, Idioma.T("Agregar"), f, Color.White, rg); Zona(rg, "rec_ok");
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
        else if (a.StartsWith("rec_en:")) AgregarRec(int.Parse(a.Substring(7)));
        else if (a == "rec_fecha") { if (recElige) recElige = false; else ElegirFecha(DateTime.Today); Pintar(); }
        else if (a == "rec_prev") { if (recMes > DateTime.Today) recMes = recMes.AddMonths(-1); Pintar(); } else if (a == "rec_prox") { recMes = recMes.AddMonths(1); Pintar(); }
        else if (a.StartsWith("rec_dia:")) { recFecha = recMes.AddDays(int.Parse(a.Substring(8)) - 1) + recFecha.TimeOfDay; Pintar(); }
        else if (a == "rec_h-" || a == "rec_h+") MoverFecha(a == "rec_h+" ? 1 : -1, 0); else if (a == "rec_m-" || a == "rec_m+") MoverFecha(0, a == "rec_m+" ? 5 : -5); else if (a == "rec_h" || a == "rec_m") { }
        else if (a == "rec_rep") { recRep = REPS[(Array.IndexOf(REPS, recRep) + 1) % REPS.Length]; Pintar(); }
        else if (a == "rec_ok") GuardarFecha();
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

    void DibujarNotas(Graphics g, float x, float y, float w, float h) {
        const float hTemp = 52; float gap = 12, hNota = Math.Max(150, (h - hTemp - gap * 2) * 0.41f), hRec = h - hTemp - gap * 2 - hNota;
        DibujarNota(g, new RectangleF(x, y, w, hNota)); DibujarAvisos(g, new RectangleF(x, y + hNota + gap, w, hRec)); DibujarTemporizador(g, new RectangleF(x, y + h - hTemp, w, hTemp));
    }
    // ---- Una pastilla por nota y, abajo, su texto
    void DibujarNota(Graphics g, RectangleF r) {
        Caja(g, r, cCaja, 18); var l = Notas.Lista(cfg); var act = NotaActual(l); Color cN = act == null ? TabCol : Notas.Colores[Math.Max(0, Math.Min(Notas.Colores.Length - 1, act.Color))];
        float bx = r.Right - 12, y = r.Y + 12;
        if (act != null) {
            bool cop = (DateTime.UtcNow - notaCopiada).TotalSeconds < 1.6; string[] gl = { "\uE74D", "\uE8A7", cop ? "\uE73E" : "\uE8C8" }, zo = { "nota_borrar:" + act.Id, "nota_ventana", "nota_copiar" };
            for (int i = 0; i < 3; i++) { bx -= 32; var rb = new RectangleF(bx, y + 1, 30, 30); Icono(g, gl[i], rb.X + 15, rb.Y + 15, 13, i == 2 && cop ? Color.FromArgb(76, 208, 125) : cGris); Zona(rb, zo[i]); }
            bx -= 32; using (var b = new SolidBrush(cN)) g.FillEllipse(b, bx + 9, y + 10, 13, 13); Zona(new RectangleF(bx, y + 1, 30, 30), "nota_color"); bx -= 6;
        }
        // Pastillas: entran las que entran; con más, flechas
        float px = r.X + 12, tope = bx - 40;
        using (var f = F(12.5f, true)) {
            Func<Notas.Nota, string> tit = n => { string s = (n.Texto ?? "").Trim().Split('\n')[0].Trim(); if (s == "") return Idioma.T("Nota nueva"); return s.Length > 16 ? s.Substring(0, 15).TrimEnd() + "…" : s; };
            var pags = new List<List<Notas.Nota>>(); var pg = new List<Notas.Nota>(); float ac = 0, util = tope - px - (l.Count > 4 ? 60 : 0);
            foreach (var n in l) { float pw = g.MeasureString(tit(n), f).Width + 38; if (ac + pw > util && pg.Count > 0) { pags.Add(pg); pg = new List<Notas.Nota>(); ac = 0; } pg.Add(n); ac += pw + 6; }
            if (pg.Count > 0) pags.Add(pg); notaPag = Math.Max(0, Math.Min(notaPag, pags.Count - 1));
            if (pags.Count > 1) { var ra = new RectangleF(px, y + 2, 24, 28); Icono(g, "\uE76B", ra.X + 12, ra.Y + 14, 10, notaPag > 0 ? Color.White : cGris); Zona(ra, "nota_ant"); px += 28; }
            if (pags.Count > 0) foreach (var n in pags[notaPag]) {
                string s = tit(n); float pw = g.MeasureString(s, f).Width + 38; var rp = new RectangleF(px, y, pw, 32); bool on = n == act; var c = Notas.Colores[Math.Max(0, Math.Min(Notas.Colores.Length - 1, n.Color))];
                if (on) using (var p = Redondo(rp, 16)) { using (var b = new SolidBrush(Color.FromArgb(TemaH == 1 ? 110 : 60, c))) Velo(g, b, p); using (var pn = new Pen(Color.FromArgb(TemaH == 1 ? 220 : 170, c), 1.3f)) g.DrawPath(pn, p); } else Caja(g, rp, cBoton, 16);
                using (var b = new SolidBrush(c)) g.FillEllipse(b, rp.X + 13, rp.Y + 12, 8, 8); TextoC(g, s, f, on ? Color.White : cGris, new RectangleF(rp.X + 26, rp.Y, pw - 30, 32), false); Zona(rp, "nota:" + n.Id); px += pw + 6;
            }
            if (pags.Count > 1) { var rs = new RectangleF(px, y + 2, 24, 28); Icono(g, "\uE76C", rs.X + 12, rs.Y + 14, 10, notaPag < pags.Count - 1 ? Color.White : cGris); Zona(rs, "nota_sig"); px += 28; }
        }
        var rm = new RectangleF(px, y, 34, 32); Caja(g, rm, l.Count == 0 ? TabCol : cBoton, 16); Icono(g, "\uE710", rm.X + 17, rm.Y + 16, 12, Color.White); Zona(rm, "nota_nueva");
        // Texto: color liso para que el cuadro de Windows quede igual al editar
        var rt = new RectangleF(r.X + 12, r.Y + 54, r.Width - 24, r.Height - 66); Color fondo = Mezcla(Solido(cCaja, rt.Y + rt.Height / 2), cN, act == null ? 0f : TemaH == 1 ? 0.20f : 0.09f);
        using (var p = Redondo(rt, 14)) { using (var b = new SolidBrush(fondo)) g.FillPath(b, p); using (var pn = new Pen(EditandoNota ? Color.FromArgb(200, cN) : ColorLinea, EditandoNota ? 1.5f : 1f)) g.DrawPath(pn, p); }
        notaRect = new RectangleF(rt.X + 14, rt.Y + 11, rt.Width - 28, rt.Height - 22); if (notaForm != null && !notaForm.IsDisposed) notaForm.Colores(fondo, LetraCampo);
        if (!EditandoNota) {
            bool vacia = act == null || act.Texto.Trim() == "";
            string st = vacia ? Idioma.T("Tocá acá para escribir una nota. Se guarda sola.") : act.Texto;
            using (var f = F(14.5f)) g.DrawString(st, f, Pincel(Tinta(vacia ? cGris : Color.White)), new RectangleF(notaRect.X - 2, notaRect.Y - 1, notaRect.Width + 4, notaRect.Height + 4), sfArriba);
            Zona(rt, "nota_txt");
        }
    }
    // ---- Recordatorios
    void DibujarAvisos(Graphics g, RectangleF r) {
        Caja(g, r, cCaja, 18); Color cR = Color.FromArgb(255, 159, 67); var ri = new RectangleF(r.X + 12, r.Y + 12, r.Width - 24, 42); Color fondo = Solido(cCaja2, ri.Y + 21); bool falta = (DateTime.UtcNow - recFalta).TotalSeconds < 3;
        using (var p = Redondo(ri, 14)) { using (var b = new SolidBrush(fondo)) g.FillPath(b, p); using (var pn = new Pen(falta ? Color.FromArgb(255, 120, 120) : EscribiendoRec ? Color.FromArgb(190, cR) : ColorLinea, falta || EscribiendoRec ? 1.5f : 1f)) g.DrawPath(pn, p); }
        Icono(g, "\uEA8F", ri.X + 22, ri.Y + 21, 14, cR); var c = recTexto.Trim() == "" ? null : LeerCuando.De(recTexto, DateTime.Now); float der = ri.Right - 14;
        if (c != null) using (var f = F(12.5f, true)) { string s = Cuando(c.Fecha) + (c.Rep != "" ? ", " + LeerCuando.NombreRep(c.Rep).ToLower() : ""); float sw = g.MeasureString(s, f).Width; Texto(g, s, f, cR, der - sw, ri.Y + 13); der -= sw + 12; }
        recRect = new RectangleF(ri.X + 42, ri.Y + 11, Math.Max(120, ri.Right - 270 - ri.X - 42), 22); if (recForm != null && !recForm.IsDisposed) recForm.Colores(fondo, LetraCampo);
        if (!EscribiendoRec) using (var f = F(14.5f)) TextoC(g, recTexto != "" ? recTexto : Idioma.T("Recordarme…"), f, recTexto != "" ? Color.White : cGris, new RectangleF(recRect.X, ri.Y, recRect.Width, ri.Height), false);
        Zona(ri, "rec_txt");
        // Atajos de tiempo
        float cx = r.X + 12, cy = ri.Bottom + 9; int[] ms = { 5, 15, 30, 60 };
        using (var f = F(12.5f, true)) for (int i = 0; i < 4; i++) { string s = ms[i] == 60 ? "1 h" : ms[i] + " min"; float bw = g.MeasureString(s, f).Width + 24; var rb = new RectangleF(cx, cy, bw, 30); Caja(g, rb, cBoton, 15); TextoC(g, s, f, Color.White, rb); Zona(rb, "rec_en:" + ms[i]); cx += bw + 6; }
        using (var f = F(12.5f, true)) { string s = Idioma.T("Fecha y hora"); float bw = g.MeasureString(s, f).Width + 44; var rb = new RectangleF(cx, cy, bw, 30); if (recElige) { using (var p = Redondo(rb, 15)) using (var b = new SolidBrush(Color.FromArgb(235, 130, 40))) g.FillPath(b, p); Superficie(rb, true); } else Caja(g, rb, cBoton, 15); Icono(g, "\uE787", rb.X + 18, rb.Y + 15, 12, recElige ? Color.White : cR); TextoC(g, s, f, Color.White, new RectangleF(rb.X + 30, rb.Y, bw - 32, 30), false); Zona(rb, "rec_fecha"); cx += bw + 6; }
        if (!recElige || falta) using (var f = F(12)) TextoC(g, falta ? Idioma.T("Falta cuándo: agregá “en 20 min” o tocá un tiempo") : Idioma.T("Probá “en 20 min” o “el lunes a las 10:30”"), f, falta ? Color.FromArgb(255, 130, 130) : cGris, new RectangleF(cx + 8, cy, r.Right - 16 - cx - 8, 30), false);
        // Lista
        var l = Recordatorios.Lista(cfg); float y0 = cy + 38, alto = r.Bottom - 6 - y0;
        if (recElige) { DibujarFecha(g, r.X + 16, y0 + 2, r.Width - 32, alto - 8); return; }
        if (l.Count == 0) { using (var f = F(13)) TextoC(g, Idioma.T("No tenés recordatorios pendientes."), f, cGris, new RectangleF(r.X, y0, r.Width, alto)); return; }
        int caben = Math.Max(1, (int)(alto / 36)); bool pagina = l.Count > caben; if (pagina) caben = Math.Max(1, (int)((alto - 24) / 34)); float rh = Math.Min(42, (pagina ? alto - 24 : alto) / caben); int pagsR = (l.Count + caben - 1) / caben; recPag = Math.Max(0, Math.Min(recPag, pagsR - 1));
        for (int k = 0; k < caben; k++) {
            int i = recPag * caben + k; if (i >= l.Count) break; var q = l[i]; float yy = y0 + k * rh, my = yy + rh / 2; Linea(g, r.X + 16, r.Right - 16, yy);
            Icono(g, "\uEA8F", r.X + 32, my, 12, cGris); var rx = new RectangleF(r.Right - 44, my - 14, 28, 28); Icono(g, "\uE711", rx.X + 14, my, 11, cGris); Zona(rx, "rec_borrar:" + i); float d = rx.X - 8;
            using (var f = F(12.5f)) { string s = Faltan(q.Cuando); float sw = g.MeasureString(s, f).Width; Texto(g, s, f, Color.White, d - sw, my - 8); d -= Math.Max(sw, 92) + 10; s = Cuando(q.Cuando); sw = g.MeasureString(s, f).Width; Texto(g, s, f, cGris, d - sw, my - 8); d -= sw + 10; }
            if (q.Rep != "") using (var f = F(11.5f, true)) { string s = LeerCuando.NombreRep(q.Rep); float sw = g.MeasureString(s, f).Width + 18; var rp = new RectangleF(d - sw, my - 11, sw, 22); using (var p = Redondo(rp, 11)) using (var b = new SolidBrush(Color.FromArgb(TemaH == 1 ? 70 : 48, cR))) Velo(g, b, p); TextoC(g, s, f, Mezcla(cR, Color.White, 0.2f), rp); d -= sw + 10; }
            using (var f = F(13.5f)) TextoC(g, q.Texto, f, Color.White, new RectangleF(r.X + 50, yy, d - r.X - 50, rh), false);
        }
        if (pagina) {
            float py = r.Bottom - 26; using (var f = F(11.5f)) TextoC(g, (recPag + 1) + " / " + pagsR, f, cGris, new RectangleF(r.X + r.Width / 2 - 30, py, 60, 20));
            var ra = new RectangleF(r.X + r.Width / 2 - 60, py, 26, 20); Icono(g, "\uE76B", ra.X + 13, ra.Y + 10, 10, cGris); Zona(ra, "rec_ant"); var rs = new RectangleF(r.X + r.Width / 2 + 34, py, 26, 20); Icono(g, "\uE76C", rs.X + 13, rs.Y + 10, 10, cGris); Zona(rs, "rec_sig");
        }
    }
    // ---- Temporizador, en un renglón
    void DibujarTemporizador(Graphics g, RectangleF r) {
        Caja(g, r, cCaja, 18); float cy = r.Y + r.Height / 2; Color cT = Color.FromArgb(76, 208, 170); Icono(g, "\uE916", r.X + 34, cy, 15, cT);
        if (Temporizador.Activo) {
            float x = r.X + 54; using (var f = F(19, true)) { string s = Temporizador.Restante(); Texto(g, s, f, Color.White, x, cy - 13); x += Math.Max(74, g.MeasureString(s, f).Width) + 8; }
            string q = Temporizador.Pomodoro ? Idioma.T("Pomodoro") + (Temporizador.Descanso ? ", " + Idioma.T("descanso") : "") : Temporizador.Texto; using (var f = F(12.5f)) TextoC(g, q, f, cGris, new RectangleF(x, r.Y, 130, r.Height), false); x += 134;
            var rc = new RectangleF(r.Right - 104, cy - 16, 92, 32); Caja(g, rc, cBoton, 16); using (var f = F(12.5f, true)) TextoC(g, Idioma.T("Cancelar"), f, Color.FromArgb(255, 120, 120), rc); Zona(rc, "tmp_cancelar");
            var rb = new RectangleF(x, cy - 3, rc.X - 18 - x, 6); Caja(g, rb, Color.FromArgb(70, 72, 80), 3); float k = (float)Math.Max(0, Math.Min(1, Temporizador.FraccionRestante)); if (k > 0.01f) using (var p = Redondo(new RectangleF(rb.X, rb.Y, Math.Max(6, rb.Width * k), 6), 3)) using (var b = new SolidBrush(cT)) g.FillPath(b, p);
            return;
        }
        using (var f = F(13.5f, true)) Texto(g, Idioma.T("Temporizador"), f, Color.White, r.X + 52, cy - 9);
        string[] zs = { "tmp25", "tmp30", "tmp15", "tmp10", "tmp5" }, ts = { Idioma.T("Pomodoro 25/5"), "30 min", "15 min", "10 min", "5 min" }; float dx = r.Right - 12;
        using (var f = F(12.5f, true)) for (int i = 0; i < 5; i++) { float bw = g.MeasureString(ts[i], f).Width + 24; dx -= bw; var rb = new RectangleF(dx, cy - 16, bw, 32); Caja(g, rb, cBoton, 16); TextoC(g, ts[i], f, Color.White, rb); Zona(rb, zs[i]); dx -= 6; }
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
