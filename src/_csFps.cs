using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

public static class FpsMon {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    static Process proc = null;
    static int pidActual = -1;
    static readonly object lk = new object();
    static Stopwatch reloj = Stopwatch.StartNew();
    static Queue<KeyValuePair<long, double>> frames = new Queue<KeyValuePair<long, double>>();
    static int col = -1;
    public static string Error = "";
    public static string Encabezado = "";
    public static long Lineas = 0;
    public static int PidActual { get { return pidActual; } }
    public static bool Corriendo { get { return proc != null && !proc.HasExited; } }
    public static string Args = "";

    public static int ForegroundPid() {
        uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        return (int)pid;
    }

    // Formas de medir, de la mejor a la de último recurso. Si una no entrega cuadros, se prueba la siguiente
    //  0: solo el juego. --v1_metrics entrega cada cuadro enseguida: sin eso PresentMon los retiene hasta confirmar que
    //     llegaron al monitor, y si pierde ese rastro (procesador muy cargado, anticheat) no entrega ninguno más
    //  1: igual, pero sin seguir el cuadro hasta el monitor (mucho más liviano)
    //  2: todos los programas, por si el que dibuja es otro proceso del mismo juego
    const int MODOS = 3;
    static int modo, vuelta, colPid = -1; static long desde, ultimo; static bool anotado;
    static string nombre = ""; static Dictionary<string, int> vistos = new Dictionary<string, int>();

    // alFrente: el juego está a la vista, así que tendría que estar dibujando
    public static void Ensure(string exe, int pid, bool alFrente) {
        bool vivo = proc != null && !proc.HasExited; long ahora = reloj.ElapsedMilliseconds;
        if (pid != pidActual) {
            Stop(); modo = 0; vuelta = 0; anotado = false; nombre = "";
            try { using (var j = Process.GetProcessById(pid)) nombre = j.ProcessName; } catch { }
        } else if (!alFrente && vivo) { desde = ahora; return; }
        else if (ahora - Math.Max(desde, ultimo) < (vuelta == 0 ? 6000 : 20000)) return;   // midiendo bien, o todavía hay que darle tiempo
        else {
            string det = "modo " + modo + ", lineas " + Lineas + (vivo ? "" : ", PresentMon se cerro") + (Error != "" ? ", " + Error.Trim() : "");
            lock (lk) { if (modo == 2 && vistos.Count > 0) { det += ", dibujan:"; foreach (var v in vistos) det += " " + v.Key + "=" + v.Value; } }
            if (!anotado) Log.Error("FPS: " + nombre + " sin cuadros (" + det + ")");
            modo++; if (modo >= MODOS) { modo = 0; vuelta++; anotado = true; }
            Cortar();
        }
        pidActual = pid; desde = ahora; Lineas = 0; Error = ""; col = -1; colPid = -1; lock (lk) vistos.Clear();
        try {
            Args = (modo == 2 ? "" : "--process_id " + pid + " --terminate_on_proc_exit ") + "--output_stdout --no_console_stats --stop_existing_session --session_name MonitorOverlayFPS --v1_metrics --no_track_gpu --no_track_input" + (modo == 1 ? " --no_track_display" : "");
            ProcessStartInfo si = new ProcessStartInfo(exe, Args);
            si.UseShellExecute = false; si.CreateNoWindow = true;
            si.RedirectStandardOutput = true; si.RedirectStandardError = true;
            Process p = new Process(); p.StartInfo = si;
            p.OutputDataReceived += (s, e) => { if (p == proc) Linea(e.Data); };   // lo que llegue tarde del anterior no cuenta
            p.ErrorDataReceived += (s, e) => { if (p == proc && !string.IsNullOrEmpty(e.Data) && Error.Length < 300) Error += e.Data.Trim() + " "; };
            proc = p; p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
        } catch (Exception ex) { Error = ex.Message; proc = null; }
    }

    static void Linea(string l) {
        if (string.IsNullOrEmpty(l)) return;
        Lineas++;
        string[] c = l.Split(',');
        if (col < 0) {
            int k = -1;
            for (int i = 0; i < c.Length; i++) {
                string n = c[i].Trim();
                if (n == "ProcessID") colPid = i;
                if (k < 0 && (n == "MsBetweenPresents" || n == "msBetweenPresents" || n == "FrameTime")) k = i;
            }
            Encabezado = l.Length > 300 ? l.Substring(0, 300) : l;
            col = k < 0 ? 999 : k;  // sin columna conocida: contar líneas
            return;
        }
        if (modo == 2 && !DelJuego(c)) return;
        double ms = 0;
        if (col < c.Length) double.TryParse(c[col], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ms);
        lock (lk) { ultimo = reloj.ElapsedMilliseconds; frames.Enqueue(new KeyValuePair<long, double>(ultimo, ms)); }
    }

    // Midiendo todos los programas: solo cuentan los cuadros del juego (mismo proceso o mismo ejecutable)
    static bool DelJuego(string[] c) {
        string n = c[0].Trim(); int id;
        lock (lk) { int v; if (vistos.TryGetValue(n, out v) || vistos.Count < 12) vistos[n] = v + 1; }
        if (colPid >= 0 && colPid < c.Length && int.TryParse(c[colPid], out id) && id == pidActual) return true;
        if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
        return nombre != "" && n.Equals(nombre, StringComparison.OrdinalIgnoreCase);
    }

    // FPS del último segundo (0 si no hay datos)
    public static double Value() {
        lock (lk) {
            long ahora = reloj.ElapsedMilliseconds;
            while (frames.Count > 0 && ahora - frames.Peek().Key > 1500) frames.Dequeue();
            if (frames.Count == 0) return 0;
            double suma = 0; int n = 0;
            foreach (KeyValuePair<long, double> f in frames) if (f.Value > 0.05) { suma += f.Value; n++; }
            if (n > 0) return 1000.0 / (suma / n);
            return frames.Count / 1.5;
        }
    }

    public static void Stop() {
        Cortar(); pidActual = -1; ultimo = 0;
    }
    static void Cortar() {
        var p = proc; proc = null;
        try { if (p != null && !p.HasExited) p.Kill(); } catch { }
        lock (lk) { frames.Clear(); }
    }
}