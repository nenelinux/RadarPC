// Radar PC — notch de escritorio: reproductor de música (símbolos, aviso de canción, favoritos, abrir la app). Parte de la clase NotchEscritorio.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

public partial class NotchEscritorio {
    // Símbolos dibujados a mano (no con la fuente): quedan derechos y bien centrados
    void SimboloMedia(Graphics g, string q, float cx, float cy, float r, Color c) {
        using (var b = new SolidBrush(c)) {
            if (q == "pausa") {
                float w = r * 0.62f, h = r * 2f, sep = r * 0.42f;
                using (var p1 = Redondo(new RectangleF(cx - sep - w, cy - h / 2, w, h), w / 2.5f)) g.FillPath(b, p1);
                using (var p2 = Redondo(new RectangleF(cx + sep, cy - h / 2, w, h), w / 2.5f)) g.FillPath(b, p2);
            } else if (q == "play") {
                float ox = r * 0.18f;   // corrección óptica: el triángulo se ve centrado
                g.FillPolygon(b, new[] { new PointF(cx - r * 0.75f + ox, cy - r), new PointF(cx - r * 0.75f + ox, cy + r), new PointF(cx + r + ox, cy) });
            } else {
                bool sig = q == "next"; float s2 = sig ? 1 : -1, h = r * 0.85f;
                g.FillPolygon(b, new[] { new PointF(cx - s2 * r * 0.75f, cy - h), new PointF(cx - s2 * r * 0.75f, cy + h), new PointF(cx + s2 * r * 0.55f, cy) });
                float bw = r * 0.32f, bxx = sig ? cx + r * 0.55f : cx - r * 0.55f - bw;
                using (var pb = Redondo(new RectangleF(bxx, cy - h, bw, h * 2), bw / 2.2f)) g.FillPath(b, pb);
            }
        }
    }
    void DibujarAvisoMusica(Graphics g, float W, float H) {
        var r = new RectangleF(OREJA, 0, W - OREJA * 2, H);
        var c0 = g.Clip;
        using (var gp = new GraphicsPath()) {
            float rad = 22; gp.AddLine(r.X, r.Y, r.Right, r.Y); gp.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90); gp.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90); gp.CloseFigure();
            g.SetClip(gp);
        }
        // Carátula llenando todo el aviso (recortada al centro, como "cubrir")
        var por = Media.Portada;
        if (por != null) {
            try {
                lock (por) {
                    float k = Math.Max(r.Width / por.Width, r.Height / por.Height);
                    float pw = por.Width * k, ph = por.Height * k;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(por, r.X + (r.Width - pw) / 2, r.Y + (r.Height - ph) / 2, pw, ph);
                }
            } catch { }
        } else using (var b = new LinearGradientBrush(r, ColorTranslator.FromHtml("#2FA8E8"), ColorTranslator.FromHtml("#7C6CFF"), 20f)) g.FillRectangle(b, r);
        // Oscurecido para que se lea el texto
        using (var b = new LinearGradientBrush(r, Color.FromArgb(215, 0, 0, 0), Color.FromArgb(110, 0, 0, 0), 0f)) g.FillRectangle(b, r);
        using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y, r.Width, r.Height), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(120, 0, 0, 0), 90f)) g.FillRectangle(b, r);
        float x0 = r.X + 24, xb = r.Right - 22 - 138;
        using (var f = F(11.5f, true)) TextoC(g, Idioma.T("Reproduciendo ahora") + (avisoTexto != "" ? "  ·  " + avisoTexto : ""), f, Color.FromArgb(200, 255, 255, 255), new RectangleF(x0, 13, xb - x0 - 14, 16), false);
        using (var f = F(17.5f, true)) TextoC(g, avisoTitulo, f, Color.White, new RectangleF(x0, 29, xb - x0 - 14, 25), false);
        using (var f = F(13)) TextoC(g, avisoApp, f, Color.FromArgb(225, 255, 255, 255), new RectangleF(x0, 55, xb - x0 - 14, 19), false);
        // Botones: anterior · pausa/reproducir · siguiente, con el color de la carátula
        var md = Media.Actual; bool sonando = md != null && md.Sonando;
        Color ac = ColorDeCaratula(por);
        bool acClaro = (ac.R * 299 + ac.G * 587 + ac.B * 114) / 1000 > 150;
        float cy = H / 2, bx = xb;
        var bots = new[] { new { A = "am_prev", G = "\uE892", T = 34f }, new { A = "am_play", G = sonando ? "\uE769" : "\uE768", T = 46f }, new { A = "am_next", G = "\uE893", T = 34f } };
        foreach (var b in bots) {
            bool grande = b.T > 40;
            var rb = new RectangleF(bx, cy - b.T / 2, b.T, b.T);
            var modoAnt = g.PixelOffsetMode; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color ci;
            if (grande) {
                using (var gp = new GraphicsPath()) {
                    gp.AddEllipse(RectangleF.Inflate(rb, 10, 10));
                    using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(90, ac), SurroundColors = new[] { Color.FromArgb(0, ac) } }) g.FillPath(pb, gp);
                }
                using (var br = new SolidBrush(Mezcla(ac, Color.White, 0.12f))) g.FillEllipse(br, rb);
                ci = acClaro ? Color.FromArgb(25, 25, 28) : Color.White;
            } else {
                using (var br = new SolidBrush(Color.FromArgb(85, Mezcla(ac, Color.White, 0.35f)))) g.FillEllipse(br, rb);
                ci = Color.White;
            }
            SimboloMedia(g, b.A == "am_prev" ? "prev" : b.A == "am_next" ? "next" : (sonando ? "pausa" : "play"), rb.X + b.T / 2, rb.Y + b.T / 2, grande ? 8f : 6f, ci);
            g.PixelOffsetMode = modoAnt;
            Zona(rb, b.A); bx += b.T + 12;
        }
        g.Clip = c0;
        Zona(new RectangleF(OREJA, 0, W - OREJA * 2, H), "am_abrir");
    }
    // ---- Favoritos de música (me gusta local) y abrir la app que está sonando
    string ClaveMusica(InfoMedia md) { return md == null ? "" : (md.Titulo + " — " + md.Artista).Trim(); }
    System.Collections.Generic.HashSet<string> FavsMusica() {
        var h = new System.Collections.Generic.HashSet<string>();
        foreach (var l in cfg.S("musica_favs").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)) h.Add(l);
        return h;
    }
    bool EsFavoritaActual() { var md = Media.Actual; if (md == null) return false; return FavsMusica().Contains(ClaveMusica(md)); }
    void ToggleFavorita() {
        var md = Media.Actual; if (md == null) return; var k = ClaveMusica(md); if (k == "") return;
        var h = FavsMusica(); if (!h.Remove(k)) h.Add(k);
        cfg.Set("musica_favs", string.Join("\n", h.Take(400))); cfg.Guardar();
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acc, bool her, int pid);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr hProc, ref uint len, System.Text.StringBuilder id);
    static string AumidDe(System.Diagnostics.Process pr) {
        IntPtr h = OpenProcess(0x1000, false, pr.Id);   // PROCESS_QUERY_LIMITED_INFORMATION
        if (h == IntPtr.Zero) return null;
        try { uint len = 260; var sb = new System.Text.StringBuilder((int)len); return GetApplicationUserModelId(h, ref len, sb) == 0 ? sb.ToString() : null; }
        catch { return null; } finally { CloseHandle(h); }
    }
    void AbrirAppMusica() {
        var md = Media.Actual; if (md == null) return;
        string id = (md.Id ?? "").Trim(), idl = id.ToLowerInvariant();
        string baseId = idl; try { if (idl.EndsWith(".exe")) baseId = System.IO.Path.GetFileNameWithoutExtension(idl); } catch { }
        string amigo = (md.App ?? "").ToLowerInvariant();
        // 1) Encontrar el proceso que realmente está reproduciendo (match exacto por AUMID, y por nombre/ruta del exe)
        string exeCand = null;
        try {
            foreach (var pr in System.Diagnostics.Process.GetProcesses()) {
                try {
                    string pn = (pr.ProcessName ?? "").ToLowerInvariant();
                    bool match = false;
                    var aum = AumidDe(pr); if (aum != null && id != "" && string.Equals(aum, id, StringComparison.OrdinalIgnoreCase)) match = true;
                    if (!match && baseId != "" && (pn == baseId || pn.Contains(baseId) || baseId.Contains(pn))) match = true;
                    if (!match) { try { var fn = pr.MainModule != null ? pr.MainModule.FileName : null; if (fn != null && id != "" && string.Equals(fn, id, StringComparison.OrdinalIgnoreCase)) match = true; } catch { } }
                    if (!match && amigo != "" && amigo.Length >= 3) { string wt = (pr.MainWindowTitle ?? "").ToLowerInvariant(); if (pn.Contains(amigo) || amigo.Contains(pn) || (wt != "" && wt.Contains(amigo))) match = true; }
                    if (!match) continue;
                    if (pr.MainWindowHandle != IntPtr.Zero) { Win.Enfocar(pr.MainWindowHandle); return; }   // tiene ventana: enfocar
                    try { if (exeCand == null && pr.MainModule != null) exeCand = pr.MainModule.FileName; } catch { }  // sin ventana (bandeja): recordar su exe
                } catch { }
            }
        } catch { }
        // 1b) Estaba minimizado en la bandeja: relanzar su ejecutable para que aparezca
        if (exeCand != null) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exeCand) { UseShellExecute = true }); return; } catch { } }
        // 2) App empaquetada (Store): abrir por su AUMID
        try { if (id.Contains("!")) { System.Diagnostics.Process.Start("explorer.exe", "shell:appsFolder\\" + id); return; } } catch { }
        // 3) Último recurso: ejecutar el id tal cual (ruta de exe o protocolo)
        try { if (id != "") System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(id) { UseShellExecute = true }); } catch { }
    }
}
