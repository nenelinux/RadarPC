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
    // ---- Pantalla (tema de Windows claro/oscuro) ----
    bool sisTemaClaro; DateTime sisLeido = DateTime.MinValue; bool sisLeyendo = false;
    // Lee el tema actual de Windows en segundo plano para no trabar el dibujo
    void RefrescarSistema() {
        if (sisLeyendo || (DateTime.UtcNow - sisLeido).TotalSeconds < 1.5) return;
        sisLeyendo = true; sisLeido = DateTime.UtcNow;
        System.Threading.Tasks.Task.Run(() => {
            try { bool tc = SistemaWin.TemaClaro(); sisTemaClaro = tc; } catch { } finally { sisLeyendo = false; try { BeginInvoke((Action)Pintar); } catch { } }
        });
    }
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
        GestionProc(); GestionNotas();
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
        int sx = VentanaX(m, w), sy = OrigenY(Monitor(), m.Top);
        var r = cmdBarRect;
        cmdForm.Bounds = new Rectangle(sx + (int)((r.X + 40) * esc), sy + (int)((r.Y + (r.Height - 24) / 2) * esc), (int)((r.Width - 52) * esc), (int)(24 * esc));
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
        RefrescarSistema();
        Color cBtn = Tinte(Color.FromArgb(255, 46, 47, 53), 0.24f);   // fondo de los botones de esta solapa (se tinta con el wallpaper si está activo)
        Action<RectangleF, bool> chk = (bx, on) => { Caja(g, bx, on ? TabCol : cBtn, 7); if (on) Icono(g, "\uE73E", bx.X + bx.Width / 2, bx.Y + bx.Height / 2, 11, Color.White); };
        Action<RectangleF, string, string, Color, string> boton = (r, glifo, txt, fondo, zona) => {
            Caja(g, r, fondo, 12); Icono(g, glifo, r.X + 20, r.Y + r.Height / 2, 12, Color.White);
            using (var f = F(12.5f, true)) TextoC(g, txt, f, Color.White, new RectangleF(r.X + 34, r.Y, r.Width - 40, r.Height), false);
            Zona(r, zona);
        };

        // ===== Sonido: general, salida y cada aplicación =====
        DibujarSonido(g, x, y, w);

        // ===== Comando CMD =====
        float cy = y + ALTO_SONIDO + 13, barH = 38, runW = 116, chkW = 118;
        var runBtn = new RectangleF(x + w - runW, cy, runW, barH);
        var adminBox = new RectangleF(runBtn.X - chkW, cy + (barH - 24) / 2, 24, 24);
        var cmdBar = new RectangleF(x, cy, adminBox.X - 18 - x, barH);
        cmdBarRect = cmdBar;
        if (temaVidrio) CajaCampo(g, cmdBar, Vidrio(1), 12); else Caja(g, cmdBar, cBtn, 12);
        if (cmdForm != null && !cmdForm.IsDisposed) cmdForm.FijarColor(TemaH > 0 ? Solido(Vidrio(1), cmdBar.Y + barH / 2) : cBtn, LetraCampo);   // el cuadro del CMD se tiñe igual que los botones
        Icono(g, "\uE756", cmdBar.X + 22, cmdBar.Y + barH / 2, 13, cGris);
        if (string.IsNullOrEmpty(cmdTexto) && (cmdForm == null || !cmdForm.Visible))
            using (var f = F(13)) Texto(g, Idioma.T("Ejecutar un comando (CMD)"), f, cGris, cmdBar.X + 44, cmdBar.Y + barH / 2 - 10);
        Zona(cmdBar, "sis_cmd");
        chk(adminBox, cmdAdmin);
        using (var f = F(12.5f)) Texto(g, Idioma.T("Admin"), f, Color.White, adminBox.Right + 8, adminBox.Y + 3);
        Zona(new RectangleF(adminBox.X, cy, chkW - 12, barH), "sis_admin");
        boton(runBtn, "\uE768", Idioma.T("Ejecutar"), TabCol, "sis_run");

        // ===== Apagado programado: minutos, modo y botón en un solo renglón =====
        float sy = cy + barH + 13, bh = 36;
        string titulo = Idioma.T("Apagado programado");
        if (apagarCuando != null) {
            var rem = apagarCuando.Value - DateTime.Now; if (rem.TotalSeconds < 0) rem = TimeSpan.Zero;
            titulo = Idioma.T(apagarModo == 2 ? "Se suspende en" : apagarModo == 1 ? "Se reinicia en" : "Se apaga en") + "  " + ((int)rem.TotalMinutes).ToString("00") + ":" + rem.Seconds.ToString("00");
        }
        using (var f = F(12.5f, true)) Texto(g, titulo, f, Color.White, x, sy);
        sy += 23;
        var bMenos = new RectangleF(x, sy, bh, bh); Caja(g, bMenos, cBtn, 18); Icono(g, "\uE738", bMenos.X + bh / 2, bMenos.Y + bh / 2, 12, Color.White); Zona(bMenos, "sis_min_menos");
        var rt = new RectangleF(bMenos.Right + 6, sy, 84, bh); Caja(g, rt, cBtn, 12); using (var f = F(13.5f, true)) TextoC(g, apagarMin + " " + Idioma.T("min"), f, Color.White, rt);
        var bMas = new RectangleF(rt.Right + 6, sy, bh, bh); Caja(g, bMas, cBtn, 18); Icono(g, "\uE710", bMas.X + bh / 2, bMas.Y + bh / 2, 12, Color.White); Zona(bMas, "sis_min_mas");
        float mx = bMas.Right + 12, mg = 6, anProg = 200, mw = (x + w - anProg - 12 - mx - mg * 2) / 3;
        boton(new RectangleF(mx, sy, mw, bh), "\uE7E8", Idioma.T("Apagar"), apagarModo == 0 ? TabCol : cBtn, "sis_modo_apagar");
        boton(new RectangleF(mx + mw + mg, sy, mw, bh), "\uE72C", Idioma.T("Reiniciar"), apagarModo == 1 ? TabCol : cBtn, "sis_modo_reiniciar");
        boton(new RectangleF(mx + (mw + mg) * 2, sy, mw, bh), "\uE708", Idioma.T("Suspender"), apagarModo == 2 ? TabCol : cBtn, "sis_modo_suspender");
        var rp = new RectangleF(x + w - anProg, sy, anProg, bh);
        if (apagarCuando == null) boton(rp, "\uE823", Idioma.T(apagarModo == 2 ? "Programar suspensión" : apagarModo == 1 ? "Programar reinicio" : "Programar apagado"), TabCol, "sis_programar");
        else boton(rp, "\uE711", Idioma.T("Cancelar"), Color.FromArgb(200, 64, 64), "sis_cancelar_apagado");

        // ===== Captura antes de apagar, última captura y tema de Windows =====
        float sy2 = sy + bh + 9, ch = 34, xd = x + w - 178;
        var capBox = new RectangleF(x + 4, sy2 + (ch - 24) / 2, 24, 24); chk(capBox, apagarCaptura);
        using (var f = F(12.5f)) Texto(g, Idioma.T("Tomar una captura de pantalla antes"), f, Color.White, capBox.Right + 10, capBox.Y + 3);
        Zona(new RectangleF(x, sy2, 300, ch), "sis_captura");
        boton(new RectangleF(xd, sy2, 178, ch), sisTemaClaro ? "\uE706" : "\uE708", Idioma.T("Tema") + ": " + Idioma.T(sisTemaClaro ? "Claro" : "Oscuro"), cBtn, "sis_tema");
        if (UltimaCapturaApagado() != null) boton(new RectangleF(xd - 8 - 196, sy2, 196, ch), "\uE7C5", Idioma.T("Ver última captura"), cBtn, "sis_ver_captura");

        // ===== Programas que más consumen =====
        float yp = sy2 + ch + 14;
        DibujarProcesos(g, x, yp, w, y + h - yp);
    }
}
