// Radar PC — programas que más consumen (solapa Sistema del notch → Procesos).
// Solo mide mientras esa vista está abierta: una llamada a Windows que trae todos los procesos juntos, sin abrirlos uno por uno.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

public static class Procesos {
    public class Uno { public int Pid, Sesion; public long Creado, Cpu, Memoria; public string Nombre; }
    public class Grupo {
        public string Clave, Nombre, Ruta; public double Cpu; public long Memoria; public bool Protegido; public Bitmap Icono;
        public List<Uno> Lista = new List<Uno>();
    }
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int clase, IntPtr buf, int largo, out int usado);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint acceso, bool hereda, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr h, uint codigo);
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h, out long creado, out long salida, out long kernel, out long usuario);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int modo, StringBuilder sb, ref int largo);
    const uint LEER = 0x1000, TERMINAR = 0x0001;   // PROCESS_QUERY_LIMITED_INFORMATION, PROCESS_TERMINATE

    static readonly object cerrojo = new object();
    static Dictionary<long, long> antes = new Dictionary<long, long>(); static long antesT;
    static Dictionary<long, string> rutas = new Dictionary<long, string>();
    static readonly Dictionary<string, string> nombres = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, Bitmap> iconos = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

    static long Id(Uno u) { return u.Creado ^ ((long)u.Pid << 40); }   // Windows reutiliza los números: el proceso se identifica con su hora de inicio

    // Lee la lista que devuelve Windows (SYSTEM_PROCESS_INFORMATION)
    public static List<Uno> Leer(IntPtr buf) {
        var l = new List<Uno>(200); long p = buf.ToInt64(); bool x64 = IntPtr.Size == 8;
        while (true) {
            var b = new IntPtr(p); int sig = Marshal.ReadInt32(b, 0);
            var u = new Uno {
                Memoria = Marshal.ReadInt64(b, 8), Creado = Marshal.ReadInt64(b, 32), Cpu = Marshal.ReadInt64(b, 40) + Marshal.ReadInt64(b, 48),
                Pid = (int)Marshal.ReadIntPtr(b, x64 ? 80 : 68).ToInt64(), Sesion = Marshal.ReadInt32(b, x64 ? 100 : 80)
            };
            int largo = (ushort)Marshal.ReadInt16(b, 56); var txt = Marshal.ReadIntPtr(b, x64 ? 64 : 60);
            u.Nombre = largo > 0 && txt != IntPtr.Zero ? Marshal.PtrToStringUni(txt, largo / 2) : "";
            if (u.Pid != 0) l.Add(u);   // el 0 es el tiempo libre del procesador
            if (sig == 0) break; p += sig;
        }
        return l;
    }
    static List<Uno> Pedir() {
        int tam = 1 << 20;
        for (int i = 0; i < 6; i++) {
            var buf = Marshal.AllocHGlobal(tam);
            try {
                int usado, r = NtQuerySystemInformation(5, buf, tam, out usado);
                if (r == 0) return Leer(buf);
                if (r != unchecked((int)0xC0000004)) throw new InvalidOperationException("NtQuerySystemInformation 0x" + r.ToString("X"));
                tam = Math.Max(tam * 2, usado + 65536);
            } finally { Marshal.FreeHGlobal(buf); }
        }
        return new List<Uno>();
    }
    public static string RutaDe(int pid) {
        if (pid <= 0) return ""; string r = ""; var h = OpenProcess(LEER, false, pid);
        if (h != IntPtr.Zero) try { var sb = new StringBuilder(1024); int n = sb.Capacity; if (QueryFullProcessImageName(h, 0, sb, ref n)) r = sb.ToString(); } finally { CloseHandle(h); }
        return r;
    }
    static string RutaDe(Uno u) {
        string r; if (rutas.TryGetValue(Id(u), out r)) return r;
        r = "";
        var h = OpenProcess(LEER, false, u.Pid);
        if (h != IntPtr.Zero) try { var sb = new StringBuilder(1024); int n = sb.Capacity; if (QueryFullProcessImageName(h, 0, sb, ref n)) r = sb.ToString(); } finally { CloseHandle(h); }
        rutas[Id(u)] = r; return r;
    }

    // Una medición. La primera vez no hay con qué comparar: la CPU sale en 0 hasta la siguiente
    public static List<Grupo> Medir() {
        lock (cerrojo) {
            var l = Pedir(); long ahora = Stopwatch.GetTimestamp();
            double seg = antesT == 0 ? 0 : (ahora - antesT) / (double)Stopwatch.Frequency;
            var g = Agrupar(l, seg, RutaDe);
            antes = new Dictionary<long, long>(l.Count); foreach (var u in l) antes[Id(u)] = u.Cpu; antesT = ahora;
            var vivos = new Dictionary<long, string>(l.Count); foreach (var u in l) { string r; if (rutas.TryGetValue(Id(u), out r)) vivos[Id(u)] = r; } rutas = vivos;
            return g;
        }
    }
    public static bool HayAnterior { get { lock (cerrojo) return antesT != 0; } }
    public static void Olvidar() { lock (cerrojo) { antes = new Dictionary<long, long>(); antesT = 0; rutas = new Dictionary<long, string>(); } }

    public static List<Grupo> Agrupar(List<Uno> l, double seg, Func<Uno, string> ruta) {
        var d = new Dictionary<string, Grupo>(StringComparer.OrdinalIgnoreCase); int nucleos = Environment.ProcessorCount;
        foreach (var u in l) {
            string r = ruta(u), k = r != "" ? r : u.Nombre; if (k == "") continue;
            Grupo g; if (!d.TryGetValue(k, out g)) d[k] = g = new Grupo { Clave = k, Ruta = r, Nombre = u.Nombre };
            long a; if (seg > 0 && antes.TryGetValue(Id(u), out a)) g.Cpu += Math.Max(0, u.Cpu - a) / 1e7 / seg / nucleos * 100;
            g.Memoria += u.Memoria; g.Lista.Add(u);
            if (EsProtegido(u, r)) g.Protegido = true;
        }
        return d.Values.ToList();
    }
    // Lo que no se puede cerrar desde acá: Windows, los servicios y el propio Radar PC con sus sensores
    static readonly HashSet<string> deSistema = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "System", "Registry", "Secure System", "Memory Compression", "smss.exe", "csrss.exe", "wininit.exe", "winlogon.exe", "services.exe", "lsass.exe", "svchost.exe", "dwm.exe", "explorer.exe", "fontdrvhost.exe",
        "RadarPC.exe", "LibreHardwareMonitor.exe" };
    // Programas que vienen en la carpeta de Windows pero que abre el usuario
    static readonly HashSet<string> deUsuario = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "cmd.exe", "powershell.exe", "notepad.exe", "mspaint.exe", "Taskmgr.exe", "calc.exe", "mmc.exe", "regedit.exe", "wscript.exe", "cscript.exe", "SnippingTool.exe", "wordpad.exe", "write.exe", "charmap.exe", "magnify.exe", "osk.exe" };
    static readonly string carpetaWin = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    static readonly int yo = Process.GetCurrentProcess().Id;
    public static bool EsProtegido(Uno u, string ruta) {
        if (u.Pid <= 4 || u.Pid == yo || u.Sesion == 0 || ruta == "" || deSistema.Contains(u.Nombre) || u.Nombre.StartsWith("PresentMon", StringComparison.OrdinalIgnoreCase)) return true;
        return carpetaWin != "" && ruta.StartsWith(carpetaWin + "\\", StringComparison.OrdinalIgnoreCase) && !deUsuario.Contains(u.Nombre);
    }
    // Nombre legible e ícono: solo para los que se van a mostrar, y una vez por programa
    public static void Completar(Grupo g) {
        lock (nombres) {
            string n; if (!nombres.TryGetValue(g.Clave, out n)) {
                n = "";
                if (g.Ruta != "") try { n = (FileVersionInfo.GetVersionInfo(g.Ruta).FileDescription ?? "").Trim(); } catch { }
                if (n == "" || n.Length > 60) n = g.Nombre.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? g.Nombre.Substring(0, g.Nombre.Length - 4) : g.Nombre;
                nombres[g.Clave] = n;
            }
            g.Nombre = n;
            Bitmap b; if (!iconos.TryGetValue(g.Clave, out b)) {
                if (g.Ruta != "") try { using (var ic = Icon.ExtractAssociatedIcon(g.Ruta)) if (ic != null) b = ic.ToBitmap(); } catch { b = null; }
                iconos[g.Clave] = b;
            }
            g.Icono = b;
        }
    }
    // Cierra todos los procesos del programa. Devuelve cuántos cerró; sinPermiso = alguno está abierto como administrador
    public static int Cerrar(Grupo g, out bool sinPermiso) {
        int n = 0; sinPermiso = false;
        if (g.Protegido) return 0;
        foreach (var u in g.Lista) {
            if (EsProtegido(u, g.Ruta)) continue;
            var h = OpenProcess(LEER | TERMINAR, false, u.Pid);
            if (h == IntPtr.Zero) { if (Marshal.GetLastWin32Error() == 5) sinPermiso = true; continue; }   // si no es "acceso denegado", ya se había cerrado
            try {
                long c, s, k, us;
                if (!GetProcessTimes(h, out c, out s, out k, out us) || c != u.Creado) continue;   // ese número ahora es de otro proceso
                if (TerminateProcess(h, 1)) n++; else if (Marshal.GetLastWin32Error() == 5 && s == 0) sinPermiso = true;
            } finally { CloseHandle(h); }
        }
        return n;
    }
}
