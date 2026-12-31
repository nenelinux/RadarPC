// Radar PC — motor de búsqueda de archivos por nombre (lo usan la solapa Inicio del notch y la ventana Ctrl+Alt+F).
// Muestra resultados a medida que aparecen. Junta dos fuentes: el índice de Windows (inmediato, si está activo) y un recorrido propio
// de las carpetas, con un hilo por ubicación para que una unidad de red lenta o desconectada no frene al resto.
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

public static class MotorBusqueda {
    public const int MAX = 80; const int TOPE = 400;
    public class Estado { public List<string> Archivos = new List<string>(); public int Revisados; public bool Fin; }
    class Raiz { public string Ruta; public int Prof; public bool Sistema; }

    class Tarea {
        public string[] Palabras; public Func<bool> Seguir; public int Revisados, Carpetas, SinAcceso; public string Indice = "";
        public readonly Dictionary<string, int> Hallados = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool Lleno { get { lock (Hallados) return Hallados.Count >= TOPE; } }
        public void Probar(string ruta, string nombre) {
            int p = Puntaje(nombre, Palabras); if (p < 0) return;
            lock (Hallados) if (Hallados.Count < TOPE) Hallados[ruta] = p;
        }
        public List<string> Mejores() { lock (Hallados) return Hallados.OrderBy(z => z.Value).ThenBy(z => Path.GetFileName(z.Key).Length).ThenBy(z => z.Key, StringComparer.CurrentCultureIgnoreCase).Take(MAX).Select(z => z.Key).ToList(); }
    }

    // seguir() = false cancela. "parcial" se llama varias veces desde un hilo de fondo; la última con Fin = true
    public static void Buscar(string q, Func<bool> seguir, Action<Estado> parcial) { Buscar(q, seguir, parcial, null); }
    public static void Buscar(string q, Func<bool> seguir, Action<Estado> parcial, string[] soloEn) {
        var h = new Thread(() => {
            try {
                var t = new Tarea { Palabras = Llano(q ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), Seguir = seguir };
                if (t.Palabras.Length == 0 || t.Palabras.Sum(z => z.Length) < 2) { parcial(new Estado { Fin = true }); return; }
                Thread.Sleep(160); if (!seguir()) return;   // mientras se sigue escribiendo no se arranca una búsqueda por letra
                var hilos = new List<Thread>();
                Action<Action> lanzar = a => { var x = new Thread(() => { try { a(); } catch (Exception e) { Log.Error("buscador: " + e.Message); } }); x.IsBackground = true; x.Priority = ThreadPriority.BelowNormal; hilos.Add(x); x.Start(); };
                if (soloEn == null) lanzar(() => PorIndice(t));
                foreach (var r in soloEn != null ? soloEn.Select(z => new Raiz { Ruta = z, Prof = 12 }).ToList() : Raices()) { var r1 = r; lanzar(() => Recorrer(t, r1)); }
                var reloj = System.Diagnostics.Stopwatch.StartNew(); int antes = -1; double ultimo = -1; var fijos = new List<string>();
                while (seguir()) {
                    bool fin = t.Lleno || hilos.All(z => !z.IsAlive) || reloj.Elapsed.TotalSeconds > 60;
                    int n; lock (t.Hallados) n = t.Hallados.Count; double s = reloj.Elapsed.TotalSeconds;
                    if (fin || (n != antes && s - ultimo > 0.25) || s - ultimo > 1) {
                        // Pasado el primer momento, los que ya están a la vista no cambian de lugar (para no clickear otro); los nuevos van debajo
                        var ms = fijos.Concat(t.Mejores().Where(z => !fijos.Contains(z))).Take(MAX).ToList();
                        if (s > 1.2 && fijos.Count < 8) fijos = ms.Take(8).ToList();
                        parcial(new Estado { Archivos = ms, Revisados = t.Revisados, Fin = fin }); antes = n; ultimo = s;
                    }
                    if (fin) {
                        // Queda anotado por qué no hubo resultados (sin guardar qué se buscó)
                        if (n == 0) Log.Error("buscador: 0 resultados; " + t.Revisados + " archivos en " + t.Carpetas + " carpetas, " + t.SinAcceso + " sin acceso, " + s.ToString("0.0") + " s; índice de Windows: " + t.Indice);
                        t.Seguir = () => false; return;   // lo que siga colgado (por ejemplo, una unidad de red caída) termina solo
                    }
                    Thread.Sleep(60);
                }
            } catch (Exception e) { Log.Error("buscador: " + e.Message); try { parcial(new Estado { Fin = true }); } catch { } }
        });
        h.IsBackground = true; h.Start();
    }

    // Sin mayúsculas ni acentos: "informe" encuentra "Informé"
    public static string Llano(string s) {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s.Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }
    // Menor = mejor; -1 = no coincide. Tienen que estar todas las palabras, en cualquier orden
    public static int Puntaje(string nombre, string[] palabras) {
        string n = Llano(nombre); int p = 0;
        for (int i = 0; i < palabras.Length; i++) {
            int k = n.IndexOf(palabras[i], StringComparison.Ordinal); if (k < 0) return -1;
            p += k == 0 ? 0 : !char.IsLetterOrDigit(n[k - 1]) ? 1 : 2;
        }
        return p;
    }

    // ---- Índice de Windows
    static void PorIndice(Tarea t) {
        try {
            var sql = new StringBuilder("SELECT TOP 200 System.ItemUrl FROM SystemIndex WHERE scope='file:'");
            foreach (var w in t.Palabras) sql.Append(" AND System.FileName LIKE '%").Append(w.Replace("'", "''").Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]")).Append("%'");
            int n = 0;
            using (var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")) {
                c.Open();
                using (var m = new OleDbCommand(sql.ToString(), c) { CommandTimeout = 8 }) using (var r = m.ExecuteReader())
                    while (t.Seguir() && r.Read()) {
                        string u = r[0] as string; if (u == null || !u.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) continue;
                        string f = u.Substring(5).Replace('/', '\\'); if (f.IndexOf("\\AppData\\", StringComparison.OrdinalIgnoreCase) >= 0 || !File.Exists(f)) continue;
                        t.Probar(f, Path.GetFileName(f)); n++;
                    }
            }
            t.Indice = n + " encontrados";
        } catch (Exception e) { t.Indice = "no disponible (" + e.Message.Trim() + ")"; }   // apagado o restringido en esta PC: queda el recorrido propio
    }

    // ---- Recorrido propio
    static List<Raiz> Raices() {
        var l = new List<Raiz>(); Action<string, int, bool> ag = (p, prof, sis) => { if (!string.IsNullOrEmpty(p) && !l.Any(z => string.Equals(z.Ruta, p, StringComparison.OrdinalIgnoreCase))) l.Add(new Raiz { Ruta = p, Prof = prof, Sistema = sis }); };
        foreach (var sf in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu })
            try { ag(Environment.GetFolderPath(sf), 12, false); } catch { }   // pueden estar en un servidor o en OneDrive
        string perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), sys = Path.GetPathRoot(perfil);
        ag(Path.Combine(perfil, "Downloads"), 12, false);
        foreach (var v in new[] { "OneDrive", "OneDriveCommercial", "OneDriveConsumer" }) ag(Environment.GetEnvironmentVariable(v), 12, false);
        ag(perfil, 12, false); ag(sys, 8, true);
        try { foreach (var d in DriveInfo.GetDrives()) if ((d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Network) && !string.Equals(d.Name, sys, StringComparison.OrdinalIgnoreCase)) ag(d.Name, d.DriveType == DriveType.Network ? 6 : 10, false); } catch { }
        return l;
    }
    static readonly HashSet<string> saltear = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "node_modules", "AppData", "System Volume Information", "Recovery", "__pycache__" };
    static readonly HashSet<string> saltearRaiz = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Windows", "Windows.old", "Program Files", "Program Files (x86)", "ProgramData", "PerfLogs", "MSOCache" };
    // Por niveles: primero lo que está más a mano
    static void Recorrer(Tarea t, Raiz raiz) {
        var cola = new Queue<KeyValuePair<string, int>>(); cola.Enqueue(new KeyValuePair<string, int>(raiz.Ruta, 0));
        while (cola.Count > 0 && t.Seguir() && !t.Lleno) {
            var x = cola.Dequeue(); lock (t.Vistas) if (!t.Vistas.Add(x.Key.TrimEnd('\\', '/'))) continue;   // ya la recorrió otro hilo
            Interlocked.Increment(ref t.Carpetas);
            try {
                foreach (var e in new DirectoryInfo(x.Key).EnumerateFileSystemInfos()) {
                    if (!t.Seguir()) return;
                    string n = e.Name; FileAttributes a; try { a = e.Attributes; } catch { continue; }
                    if ((a & FileAttributes.Directory) == 0) {
                        Interlocked.Increment(ref t.Revisados);
                        if (n.StartsWith("~$") || (a & (FileAttributes.Hidden | FileAttributes.System)) == (FileAttributes.Hidden | FileAttributes.System)) continue;
                        t.Probar(e.FullName, n);
                    } else if (x.Value < raiz.Prof && !n.StartsWith(".") && !n.StartsWith("$") && !saltear.Contains(n) && !(raiz.Sistema && x.Value == 0 && saltearRaiz.Contains(n))
                        && !((a & FileAttributes.ReparsePoint) != 0 && (a & FileAttributes.System) != 0))   // accesos viejos de Windows ("Mis documentos") que llevan a otra carpeta
                        cola.Enqueue(new KeyValuePair<string, int>(e.FullName, x.Value + 1));
                }
            } catch { Interlocked.Increment(ref t.SinAcceso); }
        }
    }

    // Archivo que está solo en la nube (OneDrive): abrirlo para sacar la miniatura lo descargaría
    public static bool SoloEnLaNube(string ruta) { try { return ((int)File.GetAttributes(ruta) & (0x1000 | 0x400000 | 0x40000)) != 0; } catch { return true; } }
}
