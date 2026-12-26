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

    public static void Ensure(string exe, int pid) {
        if (pid == pidActual && proc != null && !proc.HasExited) return;
        Stop();
        try {
            Args = "--process_id " + pid + " --output_stdout --no_console_stats --stop_existing_session --session_name MonitorOverlayFPS --terminate_on_proc_exit";
            ProcessStartInfo si = new ProcessStartInfo(exe, Args);
            si.UseShellExecute = false; si.CreateNoWindow = true;
            si.RedirectStandardOutput = true; si.RedirectStandardError = true;
            Process p = new Process(); p.StartInfo = si;
            p.OutputDataReceived += (s, e) => Linea(e.Data);
            p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) Error = e.Data; };
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            proc = p; pidActual = pid; col = -1;
        } catch (Exception ex) { Error = ex.Message; }
    }

    static void Linea(string l) {
        if (string.IsNullOrEmpty(l)) return;
        Lineas++;
        string[] c = l.Split(',');
        if (col < 0) {
            for (int i = 0; i < c.Length; i++) {
                string n = c[i].Trim();
                if (n == "MsBetweenPresents" || n == "msBetweenPresents" || n == "FrameTime") { col = i; break; }
            }
            Encabezado = l.Length > 300 ? l.Substring(0, 300) : l;
            if (col < 0) col = 999;  // sin columna conocida: contar líneas
            return;
        }
        double ms = 0;
        if (col < c.Length) double.TryParse(c[col], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ms);
        lock (lk) { frames.Enqueue(new KeyValuePair<long, double>(reloj.ElapsedMilliseconds, ms)); }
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
        try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
        proc = null; pidActual = -1;
        lock (lk) { frames.Clear(); }
    }
}