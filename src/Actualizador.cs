// Radar PC — busca versiones nuevas y pone en marcha la actualización. La descarga y la instalación las hace Desinstalar.exe (el instalador que queda en Archivos de programa).
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

public static class Actualizador {
    public const string Tarea = "RadarPC Actualizar";
    public static volatile Publicado Nueva, Ultima; public static volatile bool Buscando, Fallo; public static DateTime Empezo = DateTime.MinValue;   // Empezo: cuándo se puso en marcha la actualización
    public static bool EnCurso { get { return (DateTime.UtcNow - Empezo).TotalMinutes < 8; } }
    static string Instalador { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Desinstalar.exe"); } }
    public static bool Instalado { get { return File.Exists(Instalador); } }   // la versión portátil no se actualiza sola

    public static void Buscar(Action listo = null) {
        if (Buscando) return; Buscando = true;
        ThreadPool.QueueUserWorkItem(_ => {
            try { var p = Publicado.Consultar(); Fallo = p == null; if (p != null) Ultima = p; if (p != null) Nueva = Publicado.EsMasNueva(p.Version, Programa.Version) ? p : null; }
            catch (Exception ex) { Fallo = true; Log.Error("actualizaciones: " + ex.Message); }
            Buscando = false; if (listo != null) try { listo(); } catch { }
        });
    }
    // Se llama solo cuando la persona toca "Actualizar ahora"
    public static bool Instalar() {
        if (EnCurso) return true;
        if (!Instalado) { Abrir(Publicado.Pagina); return false; }
        try {
            using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/Run /TN \"" + Tarea + "\"") { CreateNoWindow = true, UseShellExecute = false }))
                if (p.WaitForExit(8000) && p.ExitCode == 0) { Empezo = DateTime.UtcNow; return true; }
        } catch (Exception ex) { Log.Error("actualizar: " + ex.Message); }
        try { Process.Start(new ProcessStartInfo(Instalador, "/actualizar") { UseShellExecute = true }); Empezo = DateTime.UtcNow; return true; }   // Windows pide permiso
        catch (Exception ex) { Log.Error("actualizar: " + ex.Message); return false; }
    }
    // El instalador anota cómo le fue; si anotó un problema (o pasó demasiado tiempo) se puede volver a probar
    public static bool NoPudo() {
        if (Empezo == DateTime.MinValue) return true; bool mal = !EnCurso;
        try {
            string r = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"actualizacion\registro.txt");
            if (!mal && File.Exists(r) && File.GetLastWriteTimeUtc(r) >= Empezo.AddSeconds(-1)) { var l = File.ReadAllLines(r); string u = l.Length > 0 ? l[l.Length - 1] : ""; if (u.Contains("No se pudo") || u.Contains("Falló") || u.Contains("No hay una")) { mal = true; Log.Error("actualizar: " + u); } }
        } catch { }
        if (mal) Empezo = DateTime.MinValue; return mal;
    }
    public static void Abrir(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

    [StructLayout(LayoutKind.Sequential)] struct LII { public uint cb, t; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LII i);
    public static double MinutosSinUso() { var i = new LII { cb = 8 }; try { return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.t) / 60000.0 : 0; } catch { return 0; } }
}
