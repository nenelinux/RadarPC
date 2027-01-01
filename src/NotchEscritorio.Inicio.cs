// Radar PC — notch de escritorio: solapa Inicio (buscador, música con su volumen, resumen del día y herramientas).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

public partial class NotchEscritorio {
    // ---- Inicio a gusto: qué bloques van, en qué orden, y qué herramientas y datos muestran
    static readonly string[] BLOQUES = { "buscador", "musica", "resumen", "herramientas" }; bool editaInicio;
    List<string> Csv(string k) { return cfg.S(k).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(); }
    List<string> OrdenInicio() { var l = Csv("inicio_orden").Where(z => BLOQUES.Contains(z)).Distinct().ToList(); foreach (var b in BLOQUES) if (!l.Contains(b)) l.Add(b); return l; }
    void Alternar(string k, string v) { var l = Csv(k); if (!l.Remove(v)) l.Add(v); cfg.SetVarios(new Dictionary<string, object> { { k, string.Join(",", l.ToArray()) } }); Pintar(); }
    bool AccionInicio(string a) {
        if (a == "ini_editar") { editaInicio = !editaInicio; Pintar(); }
        else if (a == "ini_original") cfg.SetVarios(new Dictionary<string, object> { { "inicio_orden", "" }, { "inicio_ocultos", "" }, { "inicio_tools_no", "" }, { "inicio_datos_no", "" } });
        else if (a.StartsWith("ini_ver:")) Alternar("inicio_ocultos", a.Substring(8)); else if (a.StartsWith("ini_tool:")) Alternar("inicio_tools_no", a.Substring(9)); else if (a.StartsWith("ini_dato:")) Alternar("inicio_datos_no", a.Substring(9));
        else if (a.StartsWith("ini_sube:") || a.StartsWith("ini_baja:")) { var l = OrdenInicio(); int i = l.IndexOf(a.Substring(9)), k = i + (a[4] == 's' ? -1 : 1); if (i >= 0 && k >= 0 && k < l.Count) { var q = l[i]; l[i] = l[k]; l[k] = q; cfg.SetVarios(new Dictionary<string, object> { { "inicio_orden", string.Join(",", l.ToArray()) } }); } }
        else return false; Pintar(); return true;
    }
    void BotonEditarInicio(Graphics g, float W) {
        var r = new RectangleF(W - OREJA - 18 - 76 - 38, 12, 34, 34); if (editaInicio) Boton(g, r, TabCol, 17); Icono(g, editaInicio ? "\uE73E" : "\uE70F", r.X + 17, r.Y + 17, 14, editaInicio ? Color.White : cGris); Zona(r, "ini_editar");
    }
    void DibujarInicio(Graphics g, float x, float y, float w, float h) {
        if (buscArch) { BarraBuscar(g, x, y, w); DibujarResultadosArch(g, x, y + 48, w, h - 48); return; }
        if (editaInicio) { DibujarEditarInicio(g, x, y, w, h); return; }
        var no = Csv("inicio_ocultos"); var l = OrdenInicio().Where(z => !no.Contains(z) || (z == "musica" && ocrTxt != null)).ToList(); bool mu = l.Contains("musica"), re = l.Contains("resumen");
        if (l.Count == 0) { using (var f = F(14)) TextoC(g, Idioma.T("Inicio está vacío. Tocá el lápiz de arriba para elegir qué mostrar."), f, cGris, new RectangleF(x, y, w, h)); return; }
        // Música y resumen comparten renglón y se quedan con el alto que sobra
        string prim = l.FirstOrDefault(z => z == "musica" || z == "resumen"); float fijo = (l.Contains("buscador") ? 40 : 0) + (l.Contains("herramientas") ? 66 : 0); int filas = l.Count - (mu && re ? 1 : 0); float libre = h - fijo - (filas - 1) * 9, yy = y;
        foreach (var b in l) {
            if (b == "buscador") { BarraBuscar(g, x, yy, w); yy += 49; }
            else if (b == "herramientas") { float ht = prim == null ? Math.Min(110, libre + 66) : 66; DibujarHerramientas(g, new RectangleF(x, yy, w, ht)); yy += ht + 9; }
            else if (b == prim) {
                if (mu && re) { float wm = w * 0.6f, wr = w - wm - 12; bool izq = prim == "musica"; DibujarMusicaInicio(g, new RectangleF(izq ? x : x + wr + 12, yy, wm, libre)); DibujarResumen(g, new RectangleF(izq ? x + wm + 12 : x, yy, wr, libre)); }
                else if (mu) DibujarMusicaInicio(g, new RectangleF(x, yy, w, libre)); else DibujarResumen(g, new RectangleF(x, yy, w, libre)); yy += libre + 9;
            }
        }
    }
    void DibujarEditarInicio(Graphics g, float x, float y, float w, float h) {
        using (var f = F(17, true)) Texto(g, Idioma.T("Armá tu Inicio"), f, Color.White, x + 4, y + 3); float bx; using (var f = F(12.5f, true)) { string s = Idioma.T("Listo"); float bw = g.MeasureString(s, f).Width + 34; var rb = new RectangleF(x + w - bw, y, bw, 32); Boton(g, rb, TabCol, 16); TextoC(g, s, f, Color.White, rb); Zona(rb, "ini_editar"); bx = rb.X - 6; s = Idioma.T("Volver al original"); bw = g.MeasureString(s, f).Width + 28; rb = new RectangleF(bx - bw, y, bw, 32); Caja(g, rb, cBoton, 16); TextoC(g, s, f, Color.White, rb); Zona(rb, "ini_original"); }
        y += 42; h -= 42; var no = Csv("inicio_ocultos"); var l = OrdenInicio(); const float rh = 37; var rl = new RectangleF(x, y, w, rh * 4 + 6); Caja(g, rl, cCaja, 18);
        for (int i = 0; i < 4; i++) {
            string b = l[i]; int n = Array.IndexOf(BLOQUES, b); bool on = !no.Contains(b); float yy = rl.Y + 3 + i * rh, my = yy + rh / 2; if (i > 0) Linea(g, rl.X + 16, rl.Right - 16, yy);
            Icono(g, new[] { "\uE721", "\uE8D6", "\uE80A", "\uE7A8" }[n], rl.X + 26, my, 14, on ? TabCol : cGris); using (var f = F(13.5f, true)) TextoC(g, Idioma.T(new[] { "Buscador de archivos", "Música", "Resumen del día", "Herramientas" }[n]), f, on ? Color.White : cGris, new RectangleF(rl.X + 48, yy, 260, rh), false);
            var ra = new RectangleF(rl.Right - 142, my - 15, 30, 30); Icono(g, "\uE70E", ra.X + 15, my, 11, i > 0 ? Color.White : Color.FromArgb(60, 150, 150, 160)); if (i > 0) Zona(ra, "ini_sube:" + b); var rb = new RectangleF(rl.Right - 110, my - 15, 30, 30); Icono(g, "\uE70D", rb.X + 15, my, 11, i < 3 ? Color.White : Color.FromArgb(60, 150, 150, 160)); if (i < 3) Zona(rb, "ini_baja:" + b);
            var ri = new RectangleF(rl.Right - 62, my - 12, 44, 24); using (var p = Redondo(ri, 12)) using (var br = new SolidBrush(on ? TabCol : Hueco(Color.FromArgb(70, 72, 80)))) g.FillPath(br, p); g.FillEllipse(Pincel(Color.White), on ? ri.Right - 21 : ri.X + 3, ri.Y + 3, 18, 18); Zona(new RectangleF(ri.X - 6, my - 17, 56, 34), "ini_ver:" + b);
        }
        // Qué herramientas y qué datos
        float yc = rl.Bottom + 12; Action<string, string, string[][], string> fila = (tit, clave, ops, zona) => {
            var nn = Csv(clave); float cx = x + 4; using (var f = F(12.5f)) { Texto(g, Idioma.T(tit), f, cGris, cx, yc + 6); cx = x + 84; }
            using (var f = F(12, true)) foreach (var o in ops) { bool on = !nn.Contains(o[0]); string s = Idioma.T(o[1]); float bw = g.MeasureString(s, f).Width + 20; if (cx + bw > x + w) { cx = x + 84; yc += 33; } var rb = new RectangleF(cx, yc, bw, 28); if (on) Boton(g, rb, Mezcla(TabCol, Color.Black, 0.12f), 14); else Caja(g, rb, cBoton, 14); TextoC(g, s, f, on ? Color.White : cGris, rb); Zona(rb, zona + o[0]); cx += bw + 5; } yc += 36;
        };
        if (!no.Contains("herramientas")) fila("Botones", "inicio_tools_no", Herr().Select(z => new[] { z[0], z[2] }).ToArray(), "ini_tool:");
        if (!no.Contains("resumen")) fila("Resumen", "inicio_datos_no", new[] { new[] { "clima", "Clima" }, new[] { "agenda", "Agenda" }, new[] { "temp", "Temperaturas" }, new[] { "copiado", "Lo último copiado" } }, "ini_dato:");
    }
    void BarraBuscar(Graphics g, float x, float y, float w) {
        var rbar = new RectangleF(x, y, w, 40); if (buscArch) CajaCampo(g, rbar, cCaja, 12); else Caja(g, rbar, cCaja, 12);
        if (buscArch) using (var pp = Redondo(rbar, 12)) using (var pn = new Pen(Color.FromArgb(150, ColTab["inicio"]), 1.6f)) g.DrawPath(pn, pp);
        Icono(g, "\uE721", rbar.X + 22, rbar.Y + 20, 14, buscArch ? Color.White : cGris);
        if (busqArch == "") using (var f = F(14)) TextoC(g, Idioma.T("Buscar archivos en tu PC…"), f, cGris, new RectangleF(rbar.X + 44, rbar.Y, rbar.Width - 90, 40), false);
        if (buscArch) { var rc = new RectangleF(rbar.Right - 38, rbar.Y + 8, 24, 24); Icono(g, "\uE711", rc.X + 12, rc.Y + 12, 11, cGris); Zona(rc, "arch_cerrar"); }
        Zona(rbar, "arch_abrir");
    }
    void DibujarMusicaInicio(Graphics g, RectangleF rm) {
        LeerAudioNotch();
        Caja(g, rm, cCaja, 18);
        var md = Media.Actual; var por = Media.Portada;
        if (ocrTxt != null && (DateTime.UtcNow - ocrHora).TotalMinutes > 5) { ocrTxt = null; ocrTrad = null; }
        if (ocrTxt != null) DibujarOcr(g, rm);
        else if (md != null && md.Titulo != "") {
            // La carátula rellena todo el cuadro (recortada al centro, sin deformarse)
            var cl = g.Clip; using (var p = Redondo(rm, 22)) g.SetClip(p);
            if (por != null) {
                lock (por) {
                    float ka = Math.Max(rm.Width / por.Width, rm.Height / por.Height);
                    float iw = por.Width * ka, ih = por.Height * ka;
                    var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(por, rm.X + (rm.Width - iw) / 2, rm.Y + (rm.Height - ih) / 2, iw, ih);
                    g.InterpolationMode = im;
                }
            } else Icono(g, "\uE8D6", rm.X + rm.Width / 2, rm.Y + rm.Height / 2 - 30, 34, cGris);
            // Sombra de abajo para que el texto y los botones se lean sobre cualquier carátula
            var rsom = new RectangleF(rm.X, rm.Y + rm.Height * 0.12f, rm.Width, rm.Height * 0.88f + 1);
            using (var lg = new LinearGradientBrush(new PointF(0, rsom.Y - 1), new PointF(0, rsom.Bottom), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(215, 0, 0, 0))) g.FillRectangle(lg, rsom);
            g.Clip = cl;
            sobreFoto = por != null;   // encima de la carátula las letras quedan blancas
            if (por == null) Superficie(rm, true);
            float px0 = rm.X + 20, pw0 = rm.Width - 40;
            // Progreso (abajo de todo)
            float yb = rm.Bottom - 22;
            double pos = md.Pos, dur = md.Dur;
            if (md.Sonando && pos >= 0) pos += (DateTime.UtcNow - md.Leido).TotalSeconds;   // md.Leido está en UTC: usar UtcNow (antes DateTime.Now metía el offset horario y la barra saltaba al dar play)
            bool hayProg = dur > 0 && pos >= 0;
            if (hayProg) {
                if (seekArr) { pos = seekSeg; if (seekDur > 0) dur = seekDur; }
                float k = (float)Math.Max(0, Math.Min(1, pos / dur));
                var rb = new RectangleF(px0 + 40, yb, pw0 - 80, 5); zonaProgreso = rb;
                Caja(g, rb, Color.FromArgb(90, 255, 255, 255), 2.5f);
                Caja(g, new RectangleF(rb.X, rb.Y, Math.Max(5, rb.Width * k), 5), Color.White, 2.5f);
                float kr = seekArr ? 7f : 5f, kcx = rb.X + rb.Width * k, kcy = rb.Y + 2.5f;
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kcx - kr, kcy - kr, kr * 2, kr * 2);
                using (var f3 = F(11)) { var tw0 = g.MeasureString(Tiempo(pos), f3).Width; Texto(g, Tiempo(pos), f3, Color.FromArgb(220, 255, 255, 255), rb.X - tw0 - 8, yb - 7); Texto(g, Tiempo(dur), f3, Color.FromArgb(220, 255, 255, 255), rb.Right + 8, yb - 7); }
            } else zonaProgreso = RectangleF.Empty;
            // Controles a la izquierda, volumen a la derecha; el título y el artista, arriba de los controles
            float yc = (hayProg ? yb - 12 : rm.Bottom - 14) - 44, gpc = 6;
            var rprev = new RectangleF(px0 - 9, yc + 4, 36, 36); SimboloMedia(g, "prev", rprev.X + 18, rprev.Y + 18, 7.5f, Color.White); Zona(rprev, "prev");
            var rplay = new RectangleF(rprev.Right + gpc, yc, 44, 44);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, rplay);
            SimboloMedia(g, md.Sonando ? "pausa" : "play", rplay.X + 22, rplay.Y + 22, 8f, Color.FromArgb(20, 20, 22)); Zona(rplay, "play");
            var rnext = new RectangleF(rplay.Right + gpc, yc + 4, 36, 36); SimboloMedia(g, "next", rnext.X + 18, rnext.Y + 18, 7.5f, Color.White); Zona(rnext, "next");
            // Shuffle solo si el reproductor es compatible (reporta el control de aleatorio a Windows). Aeri/YouTube Music no lo exponen, así que queda oculto.
            if (md.PuedeAleatorio) {
                var rshuf = new RectangleF(rnext.Right + gpc, yc + 5, 30, 34);
                if (aleatorioCancion != md.Titulo) { aleatorioCancion = md.Titulo; aleatorioLocal = null; }   // al cambiar de canción, volvemos al estado reportado
                bool aleat = aleatorioLocal ?? md.Aleatorio;
                Icono(g, "\uE8B1", rshuf.X + 15, rshuf.Y + 17, 13, aleat ? Color.White : Color.FromArgb(135, 255, 255, 255));
                if (aleat) using (var b = new SolidBrush(ColTab["inicio"])) g.FillEllipse(b, rshuf.X + 15 - 2.5f, rshuf.Bottom - 2, 5, 5);
                Zona(rshuf, "shuffle");
            }
            { bool sf = sobreFoto; sobreFoto = true; VolumenInicio(g, rm.Right - 20, yc + 22); sobreFoto = sf; }
            using (var f1 = F(18, true)) TextoC(g, md.Titulo, f1, Color.White, new RectangleF(px0, yc - 50, pw0, 25), false);
            using (var f2 = F(13)) TextoC(g, md.Artista + (md.App != "" ? "  ·  " + md.App : ""), f2, Color.FromArgb(215, 255, 255, 255), new RectangleF(px0, yc - 26, pw0, 18), false);
            sobreFoto = false;
        } else {
            Icono(g, "\uE8D6", rm.X + rm.Width / 2, rm.Y + rm.Height / 2 - 14, 30, cGris);
            using (var f = F(13)) TextoC(g, Idioma.T("No hay nada sonando"), f, cGris, new RectangleF(rm.X, rm.Y + rm.Height / 2 + 12, rm.Width, 20));
            VolumenInicio(g, rm.Right - 20, rm.Bottom - 26);
        }
    }
    // Volumen general, alineado a la derecha y centrado en cy
    void VolumenInicio(Graphics g, float xd, float cy) {
        using (var f = F(12.5f, true)) { string s = Math.Max(0, volC).ToString(); Texto(g, s, f, Color.White, xd - 26, cy - 8); }
        var rs = new RectangleF(xd - 136, cy - 2.5f, 100, 5); zonaVolumen = rs; BarraVol(g, rs, volC, mudoC, TemaH == 1 && !sobreFoto ? TabCol : Color.White);
        var rmu = new RectangleF(rs.X - 40, cy - 16, 32, 32); Icono(g, mudoC ? "\uE74F" : "\uE767", rmu.X + 16, cy, 15, Color.White); Zona(rmu, "mute");
    }
    // ---- Resumen del día: cada renglón abre su solapa. Si una solapa está desactivada, su renglón no aparece
    class Renglon { public string Zona; public float Peso = 1; public Action<RectangleF> Dibujar; }
    void DibujarResumen(Graphics g, RectangleF r) {
        Caja(g, r, cCaja, 18);
        var vis = TabsVis(); Func<string, bool> hay = s => vis.Any(z => z[0] == s); var l = new List<Renglon>();
        Action<RectangleF, string, Color, string, string> dos = (q, glifo, c, a, b) => {
            float tx = q.X + 58, tw = q.Right - 16 - tx, cy = q.Y + q.Height / 2; if (glifo != null) Circulo(g, q.X + 33, cy, 32, glifo, c, 14);
            if (string.IsNullOrEmpty(b)) { using (var f = F(13.5f)) TextoC(g, a, f, Color.White, new RectangleF(tx, q.Y, tw, q.Height), false); return; }
            using (var f = F(13.5f, true)) TextoC(g, Recorta(g, a, f, tw - 2), f, Color.White, new RectangleF(tx, cy - 19, tw, 20), false);
            using (var f = F(12)) TextoC(g, b, f, cGris, new RectangleF(tx, cy + 1, tw, 18), false);
        };
        var ic = Clima.Actual; var sin = Csv("inicio_datos_no");
        if (ic != null && hay("clima") && !sin.Contains("clima")) l.Add(new Renglon { Zona = "ir:clima", Peso = 1.2f, Dibujar = q => {
            float cy = q.Y + q.Height / 2; iconos.DrawWeatherIcon(g, ic.Kind, q.X + 33, cy, 36); string s = Math.Round(ic.Temp) + "°"; float tw;
            using (var f = F(30, true)) { tw = g.MeasureString(s, f).Width; TextoC(g, s, f, Color.White, new RectangleF(q.X + 54, q.Y, tw + 6, q.Height), false); }
            float tx = q.X + 62 + tw; bool mm = ic.Max != null && ic.Min != null && ic.Max.Length > 0 && ic.Min.Length > 0; using (var f = F(13.5f, true)) TextoC(g, Idioma.T(ic.Desc), f, Color.White, mm ? new RectangleF(tx, cy - 19, q.Right - 14 - tx, 20) : new RectangleF(tx, q.Y, q.Right - 14 - tx, q.Height), false);
            if (mm) using (var f = F(12)) TextoC(g, Idioma.T("Hoy") + " " + Math.Round(ic.Min[0]) + "° / " + Math.Round(ic.Max[0]) + "°", f, cGris, new RectangleF(tx, cy + 1, q.Right - 14 - tx, 18), false);
        } });
        string pt, pc, pz; Color pcol; Proximo(out pt, out pc, out pz, out pcol);
        if (hay(pz) && !sin.Contains("agenda")) l.Add(new Renglon { Zona = "ir:" + (pz == "notas" ? "recordatorios" : pz), Dibujar = q => dos(q, "\uE787", pcol, pt, pc) });
        // Procesador, placa de video y memoria: el número y una barrita con el uso
        var d = Sensores.Ultimo; Func<string, double> val = k => { double v9; return d != null && d.TryGetValue(k, out v9) ? v9 : -1; }; var eq = new List<object[]>();
        foreach (var e in new[] { new[] { "CPU", "cpu_temp", "cpu_uso" }, new[] { "GPU", "gpu_temp", "gpu_uso" }, new[] { "RAM", "", "ram_uso" } }) { double te = val(e[1]), us = val(e[2]); if (te > 0 || us >= 0) eq.Add(new object[] { e[0], te, us }); }
        if (hay("sistema") && eq.Count > 0 && !sin.Contains("temp")) l.Add(new Renglon { Zona = "ir:sistema", Dibujar = q => {
            float x = q.X + 18, sep = 14, mw = (q.Width - 36 - sep * (eq.Count - 1)) / eq.Count, cy = q.Y + q.Height / 2;
            foreach (var e in eq) {
                double te = (double)e[1], us = (double)e[2]; bool cal = te >= 85; string v = te > 0 ? Math.Round(te) + "°" : Math.Round(us) + "%"; Color cv = cal ? Color.FromArgb(255, 90, 90) : Color.FromArgb(76, 208, 170);
                using (var f = F(12)) Texto(g, (string)e[0], f, cGris, x, cy - 15); using (var f = F(15, true)) { float w = g.MeasureString(v, f).Width; Texto(g, v, f, cal ? cv : Color.White, x + mw - w + 2, cy - 18); }
                var rb = new RectangleF(x, cy + 9, mw, 5); using (var p = Redondo(rb, 2.5f)) using (var b = new SolidBrush(Hueco(cCaja2))) g.FillPath(b, p); if (us > 0) using (var p = Redondo(new RectangleF(x, rb.Y, Math.Max(5, mw * (float)Math.Min(100, us) / 100), 5), 2.5f)) using (var b = new SolidBrush(cv)) g.FillPath(b, p); x += mw + sep;
            }
        } });
        if (hay("copiados") && !sin.Contains("copiado")) {
            ItemCopiado u = null; try { u = Portapapeles.Lista().OrderByDescending(z => z.Hora).FirstOrDefault(); } catch { }
            string s = u == null ? Idioma.T("Nada copiado todavía") : !string.IsNullOrWhiteSpace(u.Texto) ? System.Text.RegularExpressions.Regex.Replace(u.Texto.Length > 120 ? u.Texto.Substring(0, 120) : u.Texto, "\\s+", " ").Trim() : ""; if (u != null && u.EsImagen) s = (Idioma.T("Imagen") + "  " + s).Trim();
            l.Add(new Renglon { Zona = "ir:copiados", Dibujar = q => {
                var mini = u != null && (u.EsImagen || u.EsArchivo) ? Portapapeles.MiniaturaDe(u) : null; dos(q, mini == null ? "\uE77F" : null, ColTab["copiados"], s, u == null ? null : Idioma.T("Copiado") + " " + Hace(u.Hora)); if (mini == null) return;
                var rm = new RectangleF(q.X + 16, q.Y + q.Height / 2 - 17, 34, 34); var st = g.Save(); using (var p = Redondo(rm, 8)) g.SetClip(p, CombineMode.Intersect); float ka = Math.Max(34f / mini.Width, 34f / mini.Height), iw = mini.Width * ka, ih = mini.Height * ka; g.DrawImage(mini, rm.X + (34 - iw) / 2, rm.Y + (34 - ih) / 2, iw, ih); g.Restore(st);
            } });
        }
        if (l.Count == 0) { using (var f = F(12.5f)) TextoC(g, Idioma.T("Tocá el lápiz de arriba para elegir qué mostrar acá"), f, cGris, new RectangleF(r.X + 20, r.Y, r.Width - 40, r.Height), true, true); return; }
        // Los renglones se reparten todo el alto del cuadro
        float tot = l.Sum(z => z.Peso), uni = Math.Min(96, (r.Height - 8) / tot), y = r.Y + (r.Height - uni * tot) / 2;
        for (int i = 0; i < l.Count; i++) {
            var q = new RectangleF(r.X, y, r.Width, uni * l[i].Peso); y = q.Bottom;
            if (i > 0) using (var pn = new Pen(TemaH == 1 ? Color.FromArgb(28, 30, 45, 80) : Color.FromArgb(TemaH == 0 ? 26 : 18, 255, 255, 255), 1f)) g.DrawLine(pn, q.X + 16, q.Y, q.Right - 16, q.Y);
            l[i].Dibujar(q); Zona(new RectangleF(q.X + 6, q.Y + 2, q.Width - 12, q.Height - 4), l[i].Zona);
        }
    }
    // Lo próximo de la agenda: recordatorio o evento de Google; si no hay nada, el próximo feriado
    void Proximo(out string titulo, out string cuando, out string solapa, out Color color) {
        var ahora = DateTime.Now; DateTime mejor = DateTime.MaxValue; bool todo = false; titulo = null; solapa = "notas"; color = Color.FromArgb(110, 180, 255);
        try {
            foreach (var x in Recordatorios.Lista(cfg)) if (x.Cuando >= ahora && x.Cuando < mejor) { mejor = x.Cuando; titulo = x.Texto; }
            foreach (var e in GoogleCal.Eventos) { var c = e.TodoElDia ? e.Inicio.Date.AddDays(1).AddSeconds(-1) : e.Inicio; if (c >= ahora && c < mejor) { mejor = e.TodoElDia ? e.Inicio.Date : e.Inicio; titulo = e.Titulo; todo = e.TodoElDia; solapa = "calendario"; } }
        } catch { }
        if (titulo == null) {
            solapa = "calendario"; color = Color.FromArgb(255, 110, 110); todo = true;
            foreach (var kv in FeriadosDe(ahora.Year)) if (kv.Key.Date >= ahora.Date && kv.Key < mejor) { mejor = kv.Key; titulo = kv.Value; }
            if (titulo == null) { titulo = Idioma.T("Nada en la agenda"); cuando = ""; return; }
        }
        var ci = System.Globalization.CultureInfo.GetCultureInfo(Idioma.Ingles ? "en-US" : "es-AR"); int dias = (mejor.Date - ahora.Date).Days;
        string dia = dias == 0 ? Idioma.T("Hoy") : dias == 1 ? Idioma.T("Mañana") : dias < 7 ? mejor.ToString("dddd", ci) : mejor.ToString("ddd d MMM", ci).Replace(".", "");
        cuando = char.ToUpper(dia[0]) + dia.Substring(1) + (todo ? (color.R == 255 ? ", " + Idioma.T("Feriado").ToLower() : "") : ", " + mejor.ToString("H:mm"));
    }
    // ---- Herramientas en una sola fila
    static string[][] Herr() {
        return new[] {
            new[] { "area", "\uE7A8", "Área", "#3D9BFF" }, new[] { "ventana", "\uE737", "Ventana", "#2CC5B0" }, new[] { "pantalla", "\uE7F4", "Pantalla", "#8C6CFF" }, new[] { "texto", "\uE8D2", "Copiar texto", "#4CD07D" },
            new[] { "editar", "\uE70F", "Editar última", "#FF9F43" }, new[] { "carpeta", "\uE838", "Mis capturas", "#F5C542" }, new[] { "que_suena", "\uE8D6", "¿Qué suena?", "#FF6FB1" },
            Capturas.Grabando ? new[] { "grabar", "\uE71A", "Detener", "#FF4D4D" } : new[] { "grabar", "\uE7C8", "Grabar", "#FF4D4D" } };
    }
    void DibujarHerramientas(Graphics g, RectangleF r) {
        Caja(g, r, cCaja, 18); var nt = Csv("inicio_tools_no"); var bs = Herr().Where(z => !nt.Contains(z[0]) || (z[0] == "grabar" && Capturas.Grabando)).ToArray();
        if (bs.Length == 0) { using (var f = F(12.5f)) TextoC(g, Idioma.T("Tocá el lápiz de arriba para elegir qué mostrar acá"), f, cGris, r); return; }
        float cw = (r.Width - 12) / bs.Length;
        for (int i = 0; i < bs.Length; i++) {
            var c = new RectangleF(r.X + 6 + i * cw, r.Y + (r.Height - 58) / 2, cw, 58); var ac = ColorTranslator.FromHtml(bs[i][3]); float cx = c.X + cw / 2;
            using (var b = new SolidBrush(Color.FromArgb(38, ac))) g.FillEllipse(b, cx - 16, c.Y + 5, 32, 32);
            Icono(g, bs[i][1], cx, c.Y + 21, 15, Mezcla(ac, Color.White, 0.25f));
            using (var f = F(11.5f)) TextoC(g, Idioma.T(bs[i][2]), f, Color.White, new RectangleF(c.X, c.Y + 39, cw, 17));
            Zona(c, bs[i][0]);
        }
    }
}
