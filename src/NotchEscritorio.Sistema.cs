// Radar PC — Solapa Sistema: barra para ejecutar comandos de CMD (con opción de administrador)
// y apagado/reinicio programado, con opción de tomar una captura de pantalla antes.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

public partial class NotchEscritorio {
    string cmdTexto = ""; bool cmdAdmin; CmdNotch cmdForm; RectangleF cmdBarRect;
    int apagarMin = 10; int apagarModo; bool apagarCaptura; DateTime? apagarCuando; DateTime apagarDesde; Timer tApagar;

    // Abre el notch directo en la solapa Sistema con la barra de CMD lista para escribir (doble Alt)
    public void AbrirSistemaCmd() {
        if (!Habilitado || enJuego) return;
        if (cfg.Has("notch_sistema") && !cfg.B("notch_sistema")) return;   // solapa desactivada
        // Interruptor: si ya está abierto en Sistema, el doble Alt lo cierra
        if (t > 0 && tObjetivo > 0 && !modoAviso && pestana == "sistema") { OcultarCmd(); porAtajo = false; fijado = false; tObjetivo = 0; IniciarAnim(); return; }
        if (modoAviso) { modoAviso = false; avisoMusica = false; arrastrando = false; avisoBoton = null; avisoAccion = null; }
        if (buscando || buscArch) CerrarBuscador();
        porAtajo = true; atajoHasta = DateTime.UtcNow.AddSeconds(14);
        if (!Visible) Show();
        tMouse.Start();
        if (t >= 1) { CambiarPestana("sistema"); MostrarCmd(true); }
        else { pestana = "sistema"; ActualizarGrande(); tObjetivo = 1; IniciarAnim(); }
    }
    public void CmdTextoCambio(string t) { cmdTexto = t ?? ""; Pintar(); }
    public void EjecutarCmd() {
        var c = (cmdTexto ?? "").Trim(); if (c == "") return;
        try {
            var psi = new ProcessStartInfo("cmd.exe", "/k " + c) { UseShellExecute = true };
            if (cmdAdmin) psi.Verb = "runas";   // pide elevación (UAC); el usuario confirma
            Process.Start(psi);
        } catch (Exception e) { Log.Error("cmd: " + e.Message); }
        cmdTexto = ""; try { if (cmdForm != null && !cmdForm.IsDisposed) { cmdForm.Limpiar(); cmdForm.Ocultar(); } } catch { }
        Cerrar();   // se abre el CMD y el notch se cierra
    }
    void MostrarCmd(bool foco) { try { if (cmdForm == null || cmdForm.IsDisposed) cmdForm = new CmdNotch(this); cmdForm.Mostrar(); UbicarCmd(); } catch { } }
    public void OcultarCmd() { try { if (cmdForm != null && !cmdForm.IsDisposed) cmdForm.Ocultar(); } catch { } }
    // Mantiene la barra de comando visible y bien ubicada solo mientras la solapa Sistema está abierta
    void GestionCmd() {
        bool quiere = pestana == "sistema" && t >= 1 && tabK >= 1 && !modoAviso && Visible;
        if (quiere) {
            if (cmdForm == null || cmdForm.IsDisposed) cmdForm = new CmdNotch(this);
            if (!cmdForm.Visible) cmdForm.Mostrar();
            UbicarCmd();
        } else if (cmdForm != null && !cmdForm.IsDisposed && cmdForm.Visible) cmdForm.Ocultar();
    }
    void UbicarCmd() {
        if (cmdForm == null || cmdForm.IsDisposed || cmdBarRect.IsEmpty) return;
        var m = Monitor().Bounds; float w = Ancho() * esc;
        int sx = (int)(m.Left + (m.Width - w) / 2f), sy = m.Top;
        var r = cmdBarRect;
        cmdForm.Bounds = new Rectangle(sx + (int)((r.X + 40) * esc), sy + (int)((r.Y + 10) * esc), (int)((r.Width - 52) * esc), (int)(24 * esc));
    }

    void ProgramarApagado() {
        if (apagarCuando != null) { CancelarApagado(); return; }   // interruptor
        apagarDesde = DateTime.Now; apagarCuando = DateTime.Now.AddMinutes(apagarMin);
        if (tApagar == null) { tApagar = new Timer { Interval = 500 }; tApagar.Tick += (s, e) => TickApagar(); }
        tApagar.Start(); Pintar();
    }
    void CancelarApagado() {
        apagarCuando = null; if (tApagar != null) tApagar.Stop();
        try { Process.Start(new ProcessStartInfo("shutdown.exe", "/a") { UseShellExecute = false, CreateNoWindow = true }); } catch { }
        Pintar();
    }
    void TickApagar() {
        if (apagarCuando == null) { if (tApagar != null) tApagar.Stop(); return; }
        if (DateTime.Now >= apagarCuando.Value) {
            if (tApagar != null) tApagar.Stop();
            int modo = apagarModo; bool cap = apagarCaptura; apagarCuando = null; Pintar();
            if (cap) CapturaAntesDeApagar();
            try {
                if (modo == 2) Process.Start(new ProcessStartInfo("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0") { UseShellExecute = false, CreateNoWindow = true });   // suspender (dormir)
                else Process.Start(new ProcessStartInfo("shutdown.exe", (modo == 1 ? "/r" : "/s") + " /t 5 /f") { UseShellExecute = false, CreateNoWindow = true });
            } catch (Exception e) { Log.Error("apagar: " + e.Message); }
        } else Pintar();
    }
    void CapturaAntesDeApagar() {
        try {
            // VirtualScreen abarca TODOS los monitores, así que la captura incluye los 2 monitores en una sola imagen
            var vs = SystemInformation.VirtualScreen;
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
            Directory.CreateDirectory(dir);
            string ruta = Path.Combine(dir, "Radar " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".png");
            using (var bmp = new Bitmap(vs.Width, vs.Height))
            using (var g = Graphics.FromImage(bmp)) {
                g.CopyFromScreen(vs.X, vs.Y, 0, 0, vs.Size);
                bmp.Save(ruta, ImageFormat.Png);
            }
            try { cfg.Set("ultima_captura_apagado", ruta); } catch { }   // persiste para verla al volver a encender
        } catch (Exception e) { Log.Error("captura apagado: " + e.Message); }
    }
    string UltimaCapturaApagado() { try { string r = cfg.S("ultima_captura_apagado"); return (!string.IsNullOrEmpty(r) && File.Exists(r)) ? r : null; } catch { return null; } }
    void VerUltimaCapturaApagado() { var r = UltimaCapturaApagado(); if (r == null) return; try { EditorCaptura.Abrir(r); } catch { try { Process.Start(new ProcessStartInfo(r) { UseShellExecute = true }); } catch { } } Cerrar(); }

    void DibujarSistema(Graphics g, float x, float y, float w, float h) {
        Color cBtn = Color.FromArgb(255, 46, 47, 53);   // fondo de los botones de esta solapa, un poco más claro que el resto
        Action<RectangleF, bool> chk = (bx, on) => { Caja(g, bx, on ? TabCol : cBtn, 7); if (on) Icono(g, "\uE73E", bx.X + bx.Width / 2, bx.Y + bx.Height / 2, 11, Color.White); };

        // ===== Comando CMD =====
        float cy = y;
        using (var f = F(12.5f, true)) Texto(g, Idioma.T("Ejecutar comando (CMD)"), f, Color.White, x, cy);
        cy += 26;
        float barH = 42, runW = 116, chkW = 130;
        var runBtn = new RectangleF(x + w - runW, cy, runW, barH);
        var adminBox = new RectangleF(runBtn.X - chkW, cy + (barH - 24) / 2, 24, 24);
        var cmdBar = new RectangleF(x, cy, adminBox.X - 18 - x, barH);
        cmdBarRect = cmdBar;
        Caja(g, cmdBar, cBtn, 12);
        Icono(g, "\uE756", cmdBar.X + 22, cmdBar.Y + barH / 2, 13, cGris);
        if (string.IsNullOrEmpty(cmdTexto) && (cmdForm == null || !cmdForm.Visible))
            using (var f = F(13)) Texto(g, Idioma.T("Escribí un comando…"), f, cGris, cmdBar.X + 44, cmdBar.Y + barH / 2 - 10);
        Zona(cmdBar, "sis_cmd");
        // Admin
        chk(adminBox, cmdAdmin);
        using (var f = F(12.5f)) Texto(g, Idioma.T("Admin"), f, Color.White, adminBox.Right + 8, adminBox.Y + 3);
        Zona(new RectangleF(adminBox.X, cy, chkW - 12, barH), "sis_admin");
        // Ejecutar
        using (var pth = Redondo(runBtn, 12)) using (var b = new SolidBrush(TabCol)) g.FillPath(b, pth);
        Icono(g, "\uE768", runBtn.X + 26, runBtn.Y + barH / 2, 12, Color.White);
        using (var f = F(12.5f, true)) Texto(g, Idioma.T("Ejecutar"), f, Color.White, runBtn.X + 42, runBtn.Y + barH / 2 - 10);
        Zona(runBtn, "sis_run");

        // ===== Apagado programado =====
        float sy = cy + barH + 28;
        using (var f = F(12.5f, true)) Texto(g, Idioma.T("Apagado programado"), f, Color.White, x, sy);
        sy += 28;
        // Stepper de minutos
        var bMenos = new RectangleF(x, sy, 40, 40); Caja(g, bMenos, cBtn, 20); Icono(g, "\uE738", bMenos.X + 20, bMenos.Y + 20, 13, Color.White); Zona(bMenos, "sis_min_menos");
        var rt = new RectangleF(bMenos.Right + 8, sy, 104, 40); Caja(g, rt, cBtn, 12); using (var f = F(14, true)) TextoC(g, apagarMin + " " + Idioma.T("min"), f, Color.White, rt);
        var bMas = new RectangleF(rt.Right + 8, sy, 40, 40); Caja(g, bMas, cBtn, 20); Icono(g, "\uE710", bMas.X + 20, bMas.Y + 20, 13, Color.White); Zona(bMas, "sis_min_mas");
        // Modo apagar / reiniciar / suspender — mismo ancho y separación, para que queden parejos
        float mw = 116, mg = 8, mx = bMas.Right + 18;
        var mA = new RectangleF(mx, sy, mw, 40); Caja(g, mA, apagarModo == 0 ? TabCol : cBtn, 12); Icono(g, "\uE7E8", mA.X + 20, mA.Y + 20, 12, Color.White); using (var f = F(12f, true)) Texto(g, Idioma.T("Apagar"), f, Color.White, mA.X + 36, mA.Y + 11); Zona(mA, "sis_modo_apagar");
        var mR = new RectangleF(mA.Right + mg, sy, mw, 40); Caja(g, mR, apagarModo == 1 ? TabCol : cBtn, 12); Icono(g, "\uE72C", mR.X + 20, mR.Y + 20, 12, Color.White); using (var f = F(12f, true)) Texto(g, Idioma.T("Reiniciar"), f, Color.White, mR.X + 36, mR.Y + 11); Zona(mR, "sis_modo_reiniciar");
        var mS = new RectangleF(mR.Right + mg, sy, mw, 40); Caja(g, mS, apagarModo == 2 ? TabCol : cBtn, 12); Icono(g, "\uE708", mS.X + 20, mS.Y + 20, 12, Color.White); using (var f = F(12f, true)) Texto(g, Idioma.T("Suspender"), f, Color.White, mS.X + 36, mS.Y + 11); Zona(mS, "sis_modo_suspender");
        // Captura antes
        float sy2 = sy + 54;
        var capBox = new RectangleF(x, sy2, 24, 24); chk(capBox, apagarCaptura);
        using (var f = F(12.5f)) Texto(g, Idioma.T("Tomar una captura de pantalla antes"), f, Color.White, capBox.Right + 10, sy2 + 3);
        Zona(new RectangleF(capBox.X, sy2 - 4, 340, 32), "sis_captura");
        // Botón programar / estado
        float sy3 = sy2 + 42;
        if (apagarCuando == null) {
            var rp = new RectangleF(x, sy3, 250, 44); using (var pth = Redondo(rp, 12)) using (var b = new SolidBrush(TabCol)) g.FillPath(b, pth);
            Icono(g, "\uE823", rp.X + 26, rp.Y + 22, 13, Color.White);
            using (var f = F(13, true)) Texto(g, Idioma.T(apagarModo == 2 ? "Programar suspensión" : apagarModo == 1 ? "Programar reinicio" : "Programar apagado"), f, Color.White, rp.X + 44, rp.Y + 13);
            Zona(rp, "sis_programar");
            // Si hubo una captura antes de un apagado/reinicio anterior, botón para verla
            if (UltimaCapturaApagado() != null) {
                var rv = new RectangleF(rp.Right + 12, sy3, 230, 44); Caja(g, rv, cBtn, 12);
                Icono(g, "\uE7C5", rv.X + 24, rv.Y + 22, 13, Color.White);
                using (var f = F(12.5f, true)) Texto(g, Idioma.T("Ver última captura"), f, Color.White, rv.X + 42, rv.Y + 14);
                Zona(rv, "sis_ver_captura");
            }
        } else {
            var rem = apagarCuando.Value - DateTime.Now; if (rem.TotalSeconds < 0) rem = TimeSpan.Zero;
            string mmss = ((int)rem.TotalMinutes).ToString("00") + ":" + rem.Seconds.ToString("00");
            using (var f = F(14, true)) Texto(g, Idioma.T(apagarModo == 2 ? "Se suspende en" : apagarModo == 1 ? "Se reinicia en" : "Se apaga en") + "  " + mmss, f, Color.White, x, sy3 + 10);
            var rc = new RectangleF(x + w - 160, sy3, 160, 44); Caja(g, rc, Color.FromArgb(70, 230, 90, 90), 12);
            Icono(g, "\uE711", rc.X + 26, rc.Y + 22, 12, Color.FromArgb(240, 150, 150));
            using (var f = F(13, true)) Texto(g, Idioma.T("Cancelar"), f, Color.White, rc.X + 42, rc.Y + 13);
            Zona(rc, "sis_cancelar_apagado");
        }
    }
}
