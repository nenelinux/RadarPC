// Radar PC — lectura de sensores en un hilo aparte (el panel nunca se traba)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

public static class Sensores {
    [StructLayout(LayoutKind.Sequential)]
    class MEMSTAT { public uint dwLength = 64; public uint dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMSTAT m);

    static readonly object lk = new object();
    static Dictionary<string, double> ultimo = new Dictionary<string, double>();
    public static Dictionary<string, double> Ultimo { get { lock (lk) return new Dictionary<string, double>(ultimo); } }

    static PerformanceCounter cpu;
    static string nvidiaSmi;
    static double vramTotal;
    static DateTime redT; static long redRx, redTx;
    static DateTime lhmPausa = DateTime.MinValue, zonaPausa = DateTime.MinValue;
    static readonly DateTime inicio = DateTime.UtcNow;
    static List<PerformanceCounter> gpu3d = new List<PerformanceCounter>();
    static List<PerformanceCounter> gpuMem = new List<PerformanceCounter>();
    static DateTime gpuLista = DateTime.MinValue;
    static Thread hilo;
    public static int IntervaloMs = 1000;
    // Modelos de CPU y GPU de esta PC (se leen una vez, en segundo plano)
    public static volatile string CpuNombre = "", GpuNombre = "";
    static void LeerNombres() {
        try {
            using (var s = new System.Management.ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
                foreach (var o in s.Get()) { CpuNombre = Limpiar(Convert.ToString(o["Name"])); break; }
        } catch { }
        try {
            // La placa de video con más memoria (no la integrada ni los adaptadores virtuales)
            string mejor = ""; double mem = -1;
            using (var s = new System.Management.ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController"))
                foreach (var o in s.Get()) {
                    string n = Convert.ToString(o["Name"]);
                    if (string.IsNullOrEmpty(n) || Regex.IsMatch(n, "Basic Display|Remote|Virtual|Parsec|Meta", RegexOptions.IgnoreCase)) continue;
                    double m = 0; try { m = Convert.ToDouble(o["AdapterRAM"] ?? 0); } catch { }
                    if (Regex.IsMatch(n, "NVIDIA|Radeon RX|Arc A|Arc B", RegexOptions.IgnoreCase)) m += 1e13;   // preferir la dedicada
                    if (m > mem) { mem = m; mejor = n; }
                }
            GpuNombre = Limpiar(mejor);
        } catch { }
    }
    static string Limpiar(string n) {
        if (string.IsNullOrEmpty(n)) return "";
        n = Regex.Replace(n, @"\((R|TM|tm|r)\)|®|™", "");
        n = Regex.Replace(n, @"\s+(CPU|Processor)\b.*$|\s+\d+-Core Processor$|\s+with Radeon.*$", "", RegexOptions.IgnoreCase);
        n = Regex.Replace(n, @"^(NVIDIA|AMD|Intel) ", "$1 ");
        return Regex.Replace(n, @"\s+", " ").Trim();
    }

    public static void Iniciar() {
        try { cpu = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total"); cpu.NextValue(); }
        catch { try { cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); cpu.NextValue(); } catch { cpu = null; } }
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var cand = new List<string> { Path.Combine(win, @"System32\nvidia-smi.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe") };
        try { foreach (var d in Directory.GetDirectories(Path.Combine(win, @"System32\DriverStore\FileRepository"), "nv*")) cand.Add(Path.Combine(d, "nvidia-smi.exe")); } catch { }
        nvidiaSmi = cand.FirstOrDefault(File.Exists);
        try {
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) {
                if (k != null) foreach (var n in k.GetSubKeyNames()) {
                    try { using (var s = k.OpenSubKey(n)) { object m = s == null ? null : s.GetValue("HardwareInformation.qwMemorySize"); if (m != null) vramTotal = Math.Max(vramTotal, Convert.ToDouble(m)); } } catch { }
                }
            }
        } catch { }
        RedBytes(out redRx, out redTx); redT = DateTime.UtcNow;
        new Thread(LeerNombres) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        hilo = new Thread(Bucle) { IsBackground = true, Name = "Sensores", Priority = ThreadPriority.BelowNormal };
        hilo.Start();
    }

    static void Bucle() {
        while (true) {
            var t0 = DateTime.UtcNow;
            try { var d = Leer(); lock (lk) ultimo = d; } catch (Exception e) { Log.Error("sensores: " + e.Message); }
            int resto = IntervaloMs - (int)(DateTime.UtcNow - t0).TotalMilliseconds;
            Thread.Sleep(Math.Max(200, resto));
        }
    }

    static void RedBytes(out long rx, out long tx) {
        rx = 0; tx = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            try { var s = n.GetIPStatistics(); rx += s.BytesReceived; tx += s.BytesSent; } catch { }
        }
    }

    // ---- Batería (notebooks)
    [StructLayout(LayoutKind.Sequential)] struct POWERSTAT { public byte AC, Flag, Pct, Sys; public int Life, Full; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWERSTAT p);
    static void Bateria(Dictionary<string, double> d) {
        POWERSTAT p;
        if (!GetSystemPowerStatus(out p) || p.Flag == 128 || p.Flag == 255 || p.Pct > 100) return;   // sin batería
        d["bateria"] = p.Pct; d["bateria_carga"] = p.AC == 1 ? 1 : 0;
        if (p.Life > 0 && p.AC != 1) d["bateria_min"] = p.Life / 60.0;
    }

    // ---- Discos: espacio usado y libre (cada 30 s)
    public class Disco { public string Nombre; public double Usado, LibreGB; }
    public static volatile string PlacaNombre = "";
    public static volatile Disco[] Discos = new Disco[0];
    static DateTime discosLeidos = DateTime.MinValue;
    static void LeerDiscos() {
        if ((DateTime.UtcNow - discosLeidos).TotalSeconds < 30) return;
        discosLeidos = DateTime.UtcNow;
        var l = new List<Disco>();
        foreach (var dr in DriveInfo.GetDrives()) {
            try {
                if (dr.DriveType != DriveType.Fixed || !dr.IsReady || dr.TotalSize <= 0) continue;
                l.Add(new Disco { Nombre = dr.Name.TrimEnd('\\'), Usado = 100.0 * (dr.TotalSize - dr.TotalFreeSpace) / dr.TotalSize, LibreGB = dr.TotalFreeSpace / 1073741824.0 });
            } catch { }
        }
        Discos = l.ToArray();
    }

    // ---- Los programas que más procesador usan (cada 3 s)
    public class Proc { public string Nombre; public double Cpu; public double RamMB; }
    public static volatile Proc[] Top = new Proc[0];
    static Dictionary<int, TimeSpan> cpuAnt = new Dictionary<int, TimeSpan>();
    static DateTime topT = DateTime.MinValue;
    public static bool QuiereTop = false;
    static void LeerTop() {
        if (!QuiereTop || (DateTime.UtcNow - topT).TotalSeconds < 3) return;
        var ahora = DateTime.UtcNow; double dt = (ahora - topT).TotalSeconds; bool primera = topT == DateTime.MinValue; topT = ahora;
        var nuevo = new Dictionary<int, TimeSpan>(); var porNombre = new Dictionary<string, Proc>(StringComparer.OrdinalIgnoreCase);
        int yo = Process.GetCurrentProcess().Id;
        foreach (var pr in Process.GetProcesses()) {
            try {
                if (pr.Id == 0 || pr.Id == 4 || pr.Id == yo) continue;
                string n = pr.ProcessName; if (n == "Idle" || n == "System" || n == "Memory Compression" || n == "Registry") continue;
                var t = pr.TotalProcessorTime; nuevo[pr.Id] = t;
                TimeSpan a; double c = (!primera && cpuAnt.TryGetValue(pr.Id, out a)) ? (t - a).TotalSeconds / dt / Environment.ProcessorCount * 100 : 0;
                Proc x; if (!porNombre.TryGetValue(n, out x)) { x = new Proc { Nombre = n }; porNombre[n] = x; }
                x.Cpu += c; x.RamMB += pr.WorkingSet64 / 1048576.0;
            } catch { } finally { pr.Dispose(); }
        }
        cpuAnt = nuevo;
        if (!primera) Top = porNombre.Values.OrderByDescending(x => x.Cpu).Take(3).ToArray();
    }

    static Dictionary<string, double> Leer() {
        var d = new Dictionary<string, double>();
        try { Bateria(d); } catch { }
        try { LeerDiscos(); } catch { }
        try { LeerTop(); } catch { }
        if (cpu != null) try { d["cpu_uso"] = Math.Min(100, cpu.NextValue()); } catch { }
        var m = new MEMSTAT();
        if (GlobalMemoryStatusEx(m)) {
            double usado = m.ullTotalPhys - m.ullAvailPhys;
            d["ram_uso"] = usado / m.ullTotalPhys * 100; d["ram_gb"] = usado / (1024.0 * 1024 * 1024);
            d["ram_libre"] = 100 - d["ram_uso"]; d["ram_libre_gb"] = m.ullAvailPhys / (1024.0 * 1024 * 1024); d["ram_total_gb"] = m.ullTotalPhys / (1024.0 * 1024 * 1024);
        }
        long rx, tx; RedBytes(out rx, out tx); var ahora = DateTime.UtcNow;
        double dt = Math.Max((ahora - redT).TotalSeconds, 0.001);
        d["red_bajada"] = Math.Max(0, (rx - redRx) * 8 / dt / 1e6); d["red_subida"] = Math.Max(0, (tx - redTx) * 8 / dt / 1e6);
        redRx = rx; redTx = tx; redT = ahora;
        d["total_bajado"] = rx; d["total_subido"] = tx;

        if (nvidiaSmi != null) {
            try {
                var psi = new ProcessStartInfo(nvidiaSmi, "--query-gpu=utilization.gpu,temperature.gpu,memory.used,memory.total --format=csv,noheader,nounits")
                    { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                using (var p = Process.Start(psi)) {
                    string o = p.StandardOutput.ReadLine(); p.WaitForExit(2000);
                    var v = o.Split(',').Select(x => double.Parse(x.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    d["gpu_uso"] = v[0]; d["gpu_temp"] = v[1]; d["vram_uso"] = v[2] / v[3] * 100;
                }
            } catch { }
        }
        // Uso de GPU y VRAM de cualquier marca (contadores de Windows, como el Administrador de tareas)
        if (!d.ContainsKey("gpu_uso") || !d.ContainsKey("vram_uso")) {
            try {
                if ((ahora - gpuLista).TotalSeconds > 60) {
                    foreach (var c in gpu3d) c.Dispose(); foreach (var c in gpuMem) c.Dispose();
                    gpu3d.Clear(); gpuMem.Clear();
                    var cat = new PerformanceCounterCategory("GPU Engine");
                    foreach (var i in cat.GetInstanceNames()) if (i.EndsWith("engtype_3D")) gpu3d.Add(new PerformanceCounter("GPU Engine", "Utilization Percentage", i));
                    try { foreach (var i in new PerformanceCounterCategory("GPU Adapter Memory").GetInstanceNames()) gpuMem.Add(new PerformanceCounter("GPU Adapter Memory", "Dedicated Usage", i)); } catch { }
                    foreach (var c in gpu3d) try { c.NextValue(); } catch { }
                    gpuLista = ahora;
                }
                if (!d.ContainsKey("gpu_uso")) { double s = 0; foreach (var c in gpu3d) try { s += c.NextValue(); } catch { } d["gpu_uso"] = Math.Min(100, s); }
                if (!d.ContainsKey("vram_uso") && vramTotal > 0) { double mx = 0; foreach (var c in gpuMem) try { mx = Math.Max(mx, c.NextValue()); } catch { } d["vram_uso"] = Math.Min(100, mx / vramTotal * 100); }
            } catch { }
        }
        // Temperatura de CPU: LibreHardwareMonitor (servidor web local)
        if (ahora >= lhmPausa) {
            try {
                var wc = new WebClientCorto();
                string json = wc.DownloadString("http://127.0.0.1:8085/data.json");
                var raiz = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json) as Dictionary<string, object>;
                try { PlacaYDiscos(raiz, d); } catch (Exception ex) { if (!avisoPlaca) { avisoPlaca = true; Log.Error("placa y discos: " + ex.Message); } }
                var temps = new Dictionary<string, double>();
                var pila = new Stack<KeyValuePair<Dictionary<string, object>, bool>>();
                pila.Push(new KeyValuePair<Dictionary<string, object>, bool>(raiz, false));
                while (pila.Count > 0) {
                    var par = pila.Pop(); var n = par.Key; bool esCpu = par.Value;
                    string img = Txt(n, "ImageURL") + Txt(n, "SensorId") + Txt(n, "HardwareId");
                    if (img.ToLower().Contains("cpu")) esCpu = true;
                    var hijos = n.ContainsKey("Children") ? n["Children"] as object[] : null;
                    string val = Txt(n, "Value");
                    if (esCpu && (hijos == null || hijos.Length == 0) && val.Contains("°C")) {
                        var mt = Regex.Match(val, @"\d+([.,]\d+)?");
                        if (mt.Success) temps[Txt(n, "Text")] = double.Parse(mt.Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
                    }
                    if (hijos != null) foreach (var h in hijos) { var hd = h as Dictionary<string, object>; if (hd != null) pila.Push(new KeyValuePair<Dictionary<string, object>, bool>(hd, esCpu)); }
                }
                foreach (var nom in new[] { "CPU Package", "Core (Tctl/Tdie)", "Tctl", "Package", "Core Average", "Core Max" })
                    if (temps.ContainsKey(nom) && temps[nom] > 0) { d["cpu_temp"] = temps[nom]; break; }
                if (!d.ContainsKey("cpu_temp") && temps.Count > 0) d["cpu_temp"] = temps.Values.Max();
            } catch {
                // Al abrir Radar PC, LibreHardwareMonitor tarda unos segundos en arrancar: durante el primer minuto se reintenta cada segundo
                lhmPausa = ahora.AddSeconds((ahora - inicio).TotalSeconds < 60 ? 1 : 10);
            }
        }
        if (!d.ContainsKey("gpu_temp")) try { double t = GpuTemp.Read(); if (t > 0) d["gpu_temp"] = t; } catch { }
        if (!d.ContainsKey("cpu_temp") && ahora >= zonaPausa) {
            zonaPausa = ahora.AddSeconds(5);
            try {
                using (var s = new System.Management.ManagementObjectSearcher("SELECT HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation")) {
                    double mx = 0; foreach (var o in s.Get()) mx = Math.Max(mx, Convert.ToDouble(o["HighPrecisionTemperature"]));
                    double tc = mx / 10 - 273.15; if (tc > 5 && tc < 130) d["cpu_temp"] = tc;
                }
            } catch { }
        }
        return d;
    }
    // ---- Temperatura de la placa madre y de cada disco (también de LibreHardwareMonitor)
    static bool avisoPlaca;
    class Sensor { public string Nombre, Id; public double Valor; }
    class FisicoLhm { public string Modelo, Id; public double Temp; }
    static readonly Regex NoEsTemp = new Regex("warning|critical|limit|resolution|threshold", RegexOptions.IgnoreCase);
    static void PlacaYDiscos(Dictionary<string, object> raiz, Dictionary<string, double> d) {
        var placa = new List<Sensor>(); var discos = new List<FisicoLhm>();
        Recorrer(raiz, "", placa, discos);
        double tp = TempPlaca(placa); if (tp > 0) d["placa_temp"] = tp;
        if (discos.Count == 0) return;
        LeerMapaDiscos();
        foreach (var kv in mapaDiscos) {
            string modelo = Simple(kv.Value.Modelo); int n = kv.Value.Numero;
            // Mismo modelo; si hay dos iguales, el que además coincide en número. Si ningún modelo coincide, no se adivina.
            var iguales = discos.Where(x => { string a = Simple(x.Modelo); return a != "" && modelo != "" && (a.Contains(modelo) || modelo.Contains(a)); }).ToList();
            var f = iguales.Count == 1 ? iguales[0] : iguales.FirstOrDefault(x => x.Id.EndsWith("/" + n));
            if (f != null) d["disco_temp_" + kv.Key] = f.Temp;
        }
    }
    static string Simple(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), "[^a-z0-9]", ""); }
    static void Recorrer(Dictionary<string, object> n, string hw, List<Sensor> placa, List<FisicoLhm> discos) {
        string id = Txt(n, "HardwareId"), img = Txt(n, "ImageURL").ToLowerInvariant();
        var hijos = n.ContainsKey("Children") ? n["Children"] as object[] : null;
        if (id != "") hw = id;
        if (img.Contains("mainboard") && PlacaNombre == "") PlacaNombre = Txt(n, "Text");
        if (id != "" && img.Contains("hdd")) {
            var l = new List<Sensor>(); Temperaturas(n, l);
            var s = l.FirstOrDefault(x => !NoEsTemp.IsMatch(x.Nombre) && x.Valor > 0 && x.Valor < 120);
            if (s != null) discos.Add(new FisicoLhm { Modelo = Txt(n, "Text"), Id = id, Temp = s.Valor });
            return;
        }
        if (id != "" && (id.StartsWith("/lpc/") || id.StartsWith("/ec"))) { Temperaturas(n, placa); return; }
        if (hijos != null) foreach (var h in hijos) { var hd = h as Dictionary<string, object>; if (hd != null) Recorrer(hd, hw, placa, discos); }
    }
    static void Temperaturas(Dictionary<string, object> n, List<Sensor> l) {
        var hijos = n.ContainsKey("Children") ? n["Children"] as object[] : null;
        string val = Txt(n, "Value");
        if ((hijos == null || hijos.Length == 0) && val.Contains("°C")) {
            var m = Regex.Match(val, @"\d+([.,]\d+)?");
            if (m.Success) l.Add(new Sensor { Nombre = Txt(n, "Text"), Id = Txt(n, "SensorId"), Valor = double.Parse(m.Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) });
        }
        if (hijos != null) foreach (var h in hijos) { var hd = h as Dictionary<string, object>; if (hd != null) Temperaturas(hd, l); }
    }
    static double TempPlaca(List<Sensor> l) {
        var ok = l.Where(x => x.Valor >= 10 && x.Valor < 120 && !NoEsTemp.IsMatch(x.Nombre)).ToList();
        var s = ok.FirstOrDefault(x => Regex.IsMatch(x.Nombre, "motherboard|mainboard", RegexOptions.IgnoreCase))
             ?? ok.FirstOrDefault(x => Regex.IsMatch(x.Nombre, @"^system( ?#?\d)?$", RegexOptions.IgnoreCase))
             // Placas que LibreHardwareMonitor no conoce: en los chips Nuvoton nuevos el sensor 2 es SYSTIN (la placa)
             ?? ok.FirstOrDefault(x => Regex.IsMatch(x.Id, @"/nct67(79|9\d)\w*/\d+/temperature/2$", RegexOptions.IgnoreCase))
             ?? ok.FirstOrDefault(x => !Regex.IsMatch(x.Nombre, "cpu|core|vrm|mos|pch|chipset|dimm|m\\.?2", RegexOptions.IgnoreCase));
        return s == null ? -1 : s.Valor;
    }
    // Qué disco físico hay detrás de cada letra (se relee cada 10 minutos o si cambian las unidades)
    class Fisico { public string Modelo; public int Numero; }
    static Dictionary<string, Fisico> mapaDiscos = new Dictionary<string, Fisico>(); static DateTime mapaT = DateTime.MinValue; static string mapaFirma = "";
    static void LeerMapaDiscos() {
        string firma = string.Join(",", Discos.Select(x => x.Nombre));
        if (firma == mapaFirma && (DateTime.UtcNow - mapaT).TotalMinutes < 10) return;
        mapaFirma = firma; mapaT = DateTime.UtcNow;
        var modelos = new Dictionary<int, string>(); var mapa = new Dictionary<string, Fisico>();
        using (var s = new System.Management.ManagementObjectSearcher("SELECT Index, Model FROM Win32_DiskDrive"))
            foreach (var o in s.Get()) modelos[Convert.ToInt32(o["Index"])] = Convert.ToString(o["Model"]);
        using (var s = new System.Management.ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition"))
            foreach (var o in s.Get()) {
                var a = Regex.Match(Convert.ToString(o["Antecedent"]), @"#(\d+),"); var b = Regex.Match(Convert.ToString(o["Dependent"]), "\"([A-Z]:)\"");
                int n; string mod;
                if (a.Success && b.Success && int.TryParse(a.Groups[1].Value, out n) && modelos.TryGetValue(n, out mod)) mapa[b.Groups[1].Value] = new Fisico { Modelo = mod, Numero = n };
            }
        mapaDiscos = mapa;
    }
    static string Txt(Dictionary<string, object> n, string k) { object o; return n != null && n.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
}

class WebClientCorto : WebClient {
    int ms;
    public WebClientCorto() : this(1000) { }
    public WebClientCorto(int ms) { this.ms = ms; Encoding = System.Text.Encoding.UTF8; }
    protected override WebRequest GetWebRequest(Uri u) { var r = base.GetWebRequest(u); r.Timeout = ms; return r; }
}
