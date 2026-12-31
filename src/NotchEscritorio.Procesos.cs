// Radar PC — notch de escritorio: programas que más consumen, abajo de los botones de la solapa Sistema.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public partial class NotchEscritorio {
    bool verProc, procMidiendo; Timer tProc; DateTime procUlt = DateTime.MinValue;
    List<Procesos.Grupo> procTodos, procC = new List<Procesos.Grupo>(), procM = new List<Procesos.Grupo>();   // lo medido, los de más CPU y los de más memoria
    double procCpu; int procPrimeras;
    string procConfirma; DateTime procConfirmaHasta; string procAviso = ""; DateTime procAvisoHasta; bool procAvisoMal;   // procConfirma = "c|programa" o "m|programa", según la lista que se tocó
    const int PROC_FILAS = 10;

    bool ProcAbierto { get { return Visible && pestana == "sistema" && t > 0 && tObjetivo > 0 && !modoAviso && !IsDisposed; } }
    // Se llama en cada dibujo: empieza a medir al abrir la solapa. De frenar se encarga TickProc
    void GestionProc() {
        if (verProc || !ProcAbierto) return;
        verProc = true; procConfirma = null; procAviso = ""; procPrimeras = 0; procUlt = DateTime.MinValue;
        if (tProc == null) { tProc = new Timer(); tProc.Tick += (s, e) => TickProc(); }
        tProc.Interval = 60; tProc.Start();
    }
    void CerrarProcesos() {
        verProc = false; if (tProc != null) tProc.Stop();
        procTodos = null; procC.Clear(); procM.Clear(); procConfirma = null; Procesos.Olvidar();
    }
    void TickProc() {
        if (!ProcAbierto) { CerrarProcesos(); return; }   // se cerró el notch o cambió de solapa: no se mide más
        if (procConfirma != null && DateTime.UtcNow > procConfirmaHasta) { procConfirma = null; ElegirProc(); Pintar(); }
        if (procAviso != "" && DateTime.UtcNow > procAvisoHasta) { procAviso = ""; Pintar(); }
        tProc.Interval = 250;
        TickMezcla();
        // Las dos primeras mediciones van seguidas, para tener el porcentaje de CPU enseguida; después, cada 2 segundos
        if (procMidiendo || (DateTime.UtcNow - procUlt).TotalMilliseconds < (procPrimeras < 2 ? 450 : 1950)) return;
        procMidiendo = true; procUlt = DateTime.UtcNow;
        System.Threading.ThreadPool.QueueUserWorkItem(_ => {
            List<Procesos.Grupo> l = null;
            try {
                l = Procesos.Medir();
                foreach (var g in PorCpu(l).Concat(PorMem(l))) Procesos.Completar(g);
            } catch (Exception ex) { Log.Error("procesos: " + ex.Message); }
            try { BeginInvoke((Action)(() => {
                procMidiendo = false; if (!verProc) { Procesos.Olvidar(); return; }
                if (l == null) { procTodos = new List<Procesos.Grupo>(); procC.Clear(); procM.Clear(); Pintar(); return; }
                procPrimeras++; procTodos = l; procCpu = Math.Min(100, l.Sum(z => z.Cpu)); ElegirProc(); Pintar();
            })); } catch { procMidiendo = false; }
        });
    }
    static List<Procesos.Grupo> PorCpu(List<Procesos.Grupo> l) { return l.OrderByDescending(z => Math.Round(z.Cpu, 1)).ThenByDescending(z => z.Memoria).Take(PROC_FILAS).ToList(); }
    static List<Procesos.Grupo> PorMem(List<Procesos.Grupo> l) { return l.OrderByDescending(z => z.Memoria).Take(PROC_FILAS).ToList(); }
    // Mientras se está confirmando un cierre el orden queda fijo, para que nada se mueva debajo del mouse
    void ElegirProc() {
        if (procTodos == null) return;
        if (procConfirma != null) {
            var d = new Dictionary<string, Procesos.Grupo>(StringComparer.OrdinalIgnoreCase); foreach (var g in procTodos) d[g.Clave] = g;
            Func<List<Procesos.Grupo>, List<Procesos.Grupo>> mismas = v => v.Where(z => d.ContainsKey(z.Clave)).Select(z => { var n = d[z.Clave]; Procesos.Completar(n); return n; }).ToList();
            procC = mismas(procC); procM = mismas(procM);
            if (d.ContainsKey(procConfirma.Substring(2))) return;
            procConfirma = null;
        }
        procC = PorCpu(procTodos); procM = PorMem(procTodos);
        foreach (var g in procC.Concat(procM)) Procesos.Completar(g);
    }
    void ClicProc(string z) {
        if (!z.StartsWith("proc_x:")) return;
        string id = z.Substring(7), clave = id.Substring(2); var g = (id[0] == 'c' ? procC : procM).FirstOrDefault(p => p.Clave == clave); if (g == null || g.Protegido) return;
        if (procConfirma != id) { procConfirma = id; procConfirmaHasta = DateTime.UtcNow.AddSeconds(4); Pintar(); return; }   // el primer toque pregunta
        if ((procConfirmaHasta - DateTime.UtcNow).TotalSeconds > 3.5) return;   // un doble clic apurado no cuenta como confirmación
        procConfirma = null; bool sinPermiso; int n = 0;
        try { n = Procesos.Cerrar(g, out sinPermiso); } catch (Exception ex) { sinPermiso = false; Log.Error("cerrar proceso: " + ex.Message); }
        procAvisoMal = n == 0 || sinPermiso;
        procAviso = g.Nombre + ": " + Idioma.T(sinPermiso ? "está abierto como administrador, no se puede cerrar desde acá" : n == 0 ? "ya estaba cerrado" : "cerrado");
        procAvisoHasta = DateTime.UtcNow.AddSeconds(4);
        if (n > 0 && !sinPermiso && procTodos != null) { procTodos.RemoveAll(p => p.Clave == clave); ElegirProc(); }
        procUlt = DateTime.UtcNow.AddMilliseconds(-1300);   // volver a medir enseguida
        Pintar();
    }
    static string TextoMem(long b) { double mb = b / 1048576.0; return mb >= 1024 ? (mb / 1024).ToString("N1") + " GB" : mb.ToString("N0") + " MB"; }

    // Dos listas lado a lado: a la izquierda los que más CPU usan, a la derecha los que más memoria
    void DibujarProcesos(Graphics g, float x, float y, float w, float h) {
        float gapC = 12, cw = (w - gapC) / 2, yl = y + 23, hl = h - 23;
        double ram; var d = Sensores.Ultimo; bool hayRam = d != null && d.TryGetValue("ram_uso", out ram); ram = hayRam ? d["ram_uso"] : 0;
        using (var f = F(12.5f, true)) using (var f2 = F(12)) {
            if (procAviso != "") TextoC(g, procAviso, f, procAvisoMal ? Color.FromArgb(255, 159, 67) : Color.FromArgb(76, 208, 125), new RectangleF(x, y - 1, w, 20), false);
            else {
                string a = Idioma.T("Más CPU"), b = Idioma.T("Más memoria");
                Texto(g, a, f, Color.White, x, y); Texto(g, b, f, Color.White, x + cw + gapC, y);
                if (procPrimeras > 1) Texto(g, procCpu.ToString("N0") + "% " + Idioma.T("en total"), f2, cGris, x + g.MeasureString(a, f).Width + 6, y);
                if (hayRam) Texto(g, ram.ToString("N0") + "% " + Idioma.T("en total"), f2, cGris, x + cw + gapC + g.MeasureString(b, f).Width + 6, y);
            }
        }
        if (procTodos == null || procM.Count == 0) {
            var re = new RectangleF(x, yl, w, hl); Caja(g, re, cCaja, 18);
            using (var f = F(13)) TextoC(g, Idioma.T(procTodos == null ? "Midiendo…" : "No se pudo leer la lista de procesos"), f, cGris, re);
            return;
        }
        ListaProc(g, procC, 'c', x, yl, cw, hl); ListaProc(g, procM, 'm', x + cw + gapC, yl, cw, hl);
    }
    void ListaProc(Graphics g, List<Procesos.Grupo> l, char tipo, float x, float y, float w, float h) {
        Caja(g, new RectangleF(x, y, w, h), cCaja, 18); y += 5; h -= 10;   // una sola tarjeta por lista, con líneas finas entre renglones
        float gap = 0; int filas = Math.Max(3, Math.Min(PROC_FILAS, (int)(h / 25))); float rh = Math.Min(40, h / filas);
        for (int i = 0; i < Math.Min(filas, l.Count); i++) {
            var p = l[i]; var r = new RectangleF(x, y + i * (rh + gap), w, rh); float cy = r.Y + rh / 2, li = Math.Min(20, rh - 6); if (i > 0) Linea(g, r.X + 38, r.Right - 14, r.Y);
            if (p.Icono != null) lock (p.Icono) { var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(p.Icono, r.X + 12, cy - li / 2, li, li); g.InterpolationMode = im; }
            else Icono(g, "\uE713", r.X + 22, cy, 13, cGris);
            string id = tipo + "|" + p.Clave; bool pregunta = procConfirma == id;
            float xv = r.Right - (pregunta ? 88 : 40);   // hasta dónde llega el valor
            string v = tipo == 'm' ? TextoMem(p.Memoria) : procPrimeras > 1 ? p.Cpu.ToString("N1") + "%" : "—";
            using (var f = F(12.5f, true)) {
                float vw = g.MeasureString(v, f).Width;
                Color c = tipo == 'c' && p.Cpu >= 50 ? Color.FromArgb(255, 90, 90) : tipo == 'c' && p.Cpu >= 20 ? Color.FromArgb(255, 159, 67) : Color.White;
                Texto(g, v, f, c, xv - vw, cy - 8);
                string cant = p.Lista.Count > 1 ? " (" + p.Lista.Count + ")" : "";
                using (var fn = F(12.5f)) TextoC(g, p.Nombre + cant, fn, Color.White, new RectangleF(r.X + 38, r.Y, xv - vw - r.X - 44, rh), false);
            }
            if (p.Protegido) { Icono(g, "\uE72E", r.Right - 21, cy, 11, cGris); continue; }   // candado: es de Windows o de Radar PC
            var rx = pregunta ? new RectangleF(r.Right - 82, cy - 12, 76, 24) : new RectangleF(r.Right - 34, cy - 13, 26, 26);
            if (pregunta) { Caja(g, rx, Color.FromArgb(214, 60, 60), 12); using (var f = F(12, true)) TextoC(g, Idioma.T("¿Cerrar?"), f, Color.White, rx); }
            else Icono(g, "\uE711", rx.X + 13, rx.Y + 13, 11, cGris);
            Zona(rx, "proc_x:" + id);
        }
    }
}
