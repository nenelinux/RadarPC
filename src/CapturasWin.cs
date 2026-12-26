// Radar PC — Detecta las capturas de pantalla que Windows guarda como archivo
// (Win+ImprPant, Herramienta de Recortes con autoguardado…) y las muestra en el notch.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

public static class CapturasWin {
    public static Action<string, Bitmap> AlNotch;   // (ruta, miniatura) — lo conecta la app
    public static Func<bool> Activo;                 // si está habilitado por configuración
    static readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
    static readonly HashSet<string> vistos = new HashSet<string>();
    static bool iniciado;

    public static void Iniciar() {
        if (iniciado) return; iniciado = true;
        foreach (var d in Carpetas()) {
            try {
                var w = new FileSystemWatcher(d) { IncludeSubdirectories = false, EnableRaisingEvents = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
                w.Created += (s, e) => Nuevo(e.FullPath);
                w.Renamed += (s, e) => Nuevo(e.FullPath);
                watchers.Add(w);
            } catch (Exception ex) { Log.Error("watcher capturas: " + ex.Message); }
        }
    }

    static IEnumerable<string> Carpetas() {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Action<string> add = p => { try { if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) set.Add(p); } catch { } };
        string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        add(Path.Combine(pics, "Screenshots"));
        add(Path.Combine(pics, "Capturas de pantalla"));
        foreach (var ev in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }) {
            string od = Environment.GetEnvironmentVariable(ev);
            if (!string.IsNullOrEmpty(od)) {
                add(Path.Combine(od, "Pictures", "Screenshots"));
                add(Path.Combine(od, "Pictures", "Capturas de pantalla"));
                add(Path.Combine(od, "Imágenes", "Capturas de pantalla"));
                add(Path.Combine(od, "Imágenes", "Screenshots"));
            }
        }
        return set;
    }

    static void Nuevo(string ruta) {
        try {
            string e = (Path.GetExtension(ruta) ?? "").ToLowerInvariant();
            if (e != ".png" && e != ".jpg" && e != ".jpeg" && e != ".bmp") return;
            if (Activo != null && !Activo()) return;
            lock (vistos) { if (!vistos.Add(ruta.ToLowerInvariant())) return; }
            System.Threading.ThreadPool.QueueUserWorkItem(_ => {
                Bitmap mini = null;
                for (int i = 0; i < 25 && mini == null; i++) {
                    try { using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var im = Image.FromStream(fs)) mini = Portapapeles.Miniatura(im); }
                    catch { System.Threading.Thread.Sleep(150); }
                }
                if (mini != null && AlNotch != null && (Activo == null || Activo())) AlNotch(ruta, mini);
            });
        } catch (Exception ex) { Log.Error("captura nueva: " + ex.Message); }
    }
}
