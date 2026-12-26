// Radar PC — historial del portapapeles (solo texto). Se guarda cifrado en esta PC.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

public class ItemCopiado { public string Id, Texto = "", Archivo = ""; public DateTime Hora; public bool EsImagen, Fijado; }

public static class Portapapeles {
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
    const int WM_CLIPBOARDUPDATE = 0x031D;
    public static Action Cambio;
    static Config cfg; static Escucha ventana; static readonly object bloqueo = new object();
    static List<ItemCopiado> items = new List<ItemCopiado>();
    static System.Windows.Forms.Timer tGuardar;
    static string Ruta { get { return Path.Combine(Path.GetDirectoryName(Config.Ruta), "portapapeles.dat"); } }
    public static int Maximo { get { int m = cfg != null && cfg.Has("portapapeles_max") ? cfg.I("portapapeles_max") : 1000; return Math.Max(10, Math.Min(10000, m)); } }
    public static bool Activo { get { return cfg != null && (!cfg.Has("portapapeles") || cfg.B("portapapeles")); } }
    public static int DiasCaduca { get { return cfg != null && cfg.Has("portapapeles_dias") ? Math.Max(0, cfg.I("portapapeles_dias")) : 0; } }   // 0 = nunca

    class Escucha : NativeWindow {
        public Escucha() { CreateHandle(new CreateParams { Parent = (IntPtr)(-3) }); AddClipboardFormatListener(Handle); }   // ventana invisible solo para mensajes
        protected override void WndProc(ref Message m) { if (m.Msg == WM_CLIPBOARDUPDATE) Leer(); base.WndProc(ref m); }
    }
    public static void Iniciar(Config c) {
        cfg = c;
        if (ventana != null) return;
        Cargar();
        try { ventana = new Escucha(); } catch (Exception e) { Log.Error("portapapeles: " + e.Message); }
        tGuardar = new System.Windows.Forms.Timer { Interval = 2000 };
        tGuardar.Tick += (s, e) => { tGuardar.Stop(); Guardar(); };
    }
    public static List<ItemCopiado> Lista() { lock (bloqueo) return items.OrderByDescending(z => z.Fijado).ThenByDescending(z => z.Hora).ToList(); }
    public static Action<string[], bool> ArchivosCopiados;   
    static DateTime ignorarHasta = DateTime.MinValue;   // ventana corta tras copiar desde el historial: no avisar
    static bool Ignorar { get { return DateTime.UtcNow < ignorarHasta; } }
    public static Action<string> TextoCopiado;
    public static Action<Bitmap, string> ImagenCopiada;   // miniatura y tamaño
    public static Bitmap Miniatura(Image img) {
        float k = Math.Min(1f, 160f / Math.Max(img.Width, img.Height));
        var b = new Bitmap(Math.Max(1, (int)(img.Width * k)), Math.Max(1, (int)(img.Height * k)));
        using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, b.Width, b.Height); }
        return b;
    }   // aviso en el notch (no se muestra lo que copian los administradores de contraseñas)   // archivos, true si se cortaron
    // Los gestores de contraseñas marcan lo que copian como sensible (no guardar en historiales). Lo respetamos para texto, imágenes y archivos.
    static bool EsSensible(System.Windows.Forms.IDataObject d) {
        try {
            var fs = d.GetFormats();
            if (Array.IndexOf(fs, "ExcludeClipboardContentFromMonitorProcessing") >= 0) return true;
            if (Array.IndexOf(fs, "Clipboard Viewer Ignore") >= 0) return true;
            if (Array.IndexOf(fs, "CanIncludeInClipboardHistory") >= 0) {
                try { var ms = d.GetData("CanIncludeInClipboardHistory") as System.IO.MemoryStream; if (ms != null && ms.Length >= 4) { var bb = new byte[4]; ms.Read(bb, 0, 4); if (BitConverter.ToInt32(bb, 0) == 0) return true; } } catch { }
            }
        } catch { }
        return false;
    }
    static void Leer() {
        try {
            var d = Clipboard.GetDataObject();
            if (d == null) return;
            if (EsSensible(d)) return;   // contraseñas y datos sensibles: no se guardan ni se avisan
            if (d.GetDataPresent(DataFormats.Bitmap) && !d.GetDataPresent(DataFormats.FileDrop)) {
                bool ignImg = Ignorar;
                var img = Clipboard.GetImage();
                if (img != null) {
                    if (ImagenCopiada != null && !ignImg) { var mini = Miniatura(img); ImagenCopiada(mini, img.Width + " × " + img.Height); }
                    if (Activo && !ignImg) AgregarImagen(img);
                    img.Dispose();
                }
                return;
            }
            if (d.GetDataPresent(DataFormats.FileDrop)) {
                var f = d.GetData(DataFormats.FileDrop) as string[];
                bool cortar = false;
                try { var ms = d.GetData("Preferred DropEffect") as System.IO.MemoryStream; if (ms != null && ms.Length >= 4) { var bb = new byte[4]; ms.Read(bb, 0, 4); cortar = (BitConverter.ToInt32(bb, 0) & 2) != 0; } } catch { }
                if (f != null && f.Length > 0 && ArchivosCopiados != null && !Ignorar) ArchivosCopiados(f, cortar);
                return;
            }
            if (!d.GetDataPresent(DataFormats.UnicodeText)) return;
            string t = d.GetData(DataFormats.UnicodeText) as string;
            if (string.IsNullOrWhiteSpace(t)) return;
            if (t.Length > 20000) t = t.Substring(0, 20000);
            bool ign = Ignorar;
            if (TextoCopiado != null && !ign) TextoCopiado(t);
            if (Activo && !ign) Agregar(t);
        } catch { }   // otro programa puede tener el portapapeles abierto: se ignora esa copia
    }
    static void Agregar(string t) {
        lock (bloqueo) {
            items.RemoveAll(z => !z.EsImagen && z.Texto == t);   // si ya estaba, sube arriba
            items.Insert(0, new ItemCopiado { Id = Guid.NewGuid().ToString("N").Substring(0, 10), Texto = t, Hora = DateTime.Now });
            Recortar();
        }
        Avisar(); GuardarLuego();
    }
    static string CarpetaImg { get { var d = Path.Combine(Path.GetDirectoryName(Ruta), "copiados_img"); Directory.CreateDirectory(d); return d; } }
    static void AgregarImagen(System.Drawing.Image img) {
        lock (bloqueo) {
            string id = Guid.NewGuid().ToString("N").Substring(0, 10);
            try {
                using (var full = new Bitmap(img)) full.Save(Path.Combine(CarpetaImg, id + ".png"), ImageFormat.Png);
                using (var mini = Reducir(img, 200)) mini.Save(Path.Combine(CarpetaImg, "m_" + id + ".jpg"), ImageFormat.Jpeg);
            } catch { return; }
            items.Insert(0, new ItemCopiado { Id = id, EsImagen = true, Texto = img.Width + " × " + img.Height, Hora = DateTime.Now });
            Recortar();
        }
        Avisar(); GuardarLuego();
    }
    // al recortar por el máximo, no se borran los fijados
    static void Recortar() {
        int max = Maximo; var noFij = items.Where(z => !z.Fijado).ToList();
        if (noFij.Count > max) foreach (var z in noFij.Skip(max).ToList()) { BorrarArchivosDe(z); items.Remove(z); }
        // Caducidad: borra los no anclados más viejos que X días (los anclados se mantienen siempre)
        int dias = DiasCaduca;
        if (dias > 0) { var lim = DateTime.Now.AddDays(-dias); foreach (var z in items.Where(z => !z.Fijado && z.Hora < lim).ToList()) { BorrarArchivosDe(z); items.Remove(z); } }
    }
    static void BorrarArchivosDe(ItemCopiado z) {
        if (!z.EsImagen) return;
        try { var f = Path.Combine(CarpetaImg, z.Id + ".png"); if (File.Exists(f)) File.Delete(f); } catch { }
        try { var f = Path.Combine(CarpetaImg, "m_" + z.Id + ".jpg"); if (File.Exists(f)) File.Delete(f); } catch { }
    }
    static Bitmap Reducir(System.Drawing.Image o, int lado) {
        float k = Math.Min(1f, (float)lado / Math.Max(o.Width, o.Height));
        var b = new Bitmap(Math.Max(1, (int)(o.Width * k)), Math.Max(1, (int)(o.Height * k)));
        using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(o, 0, 0, b.Width, b.Height); }
        return b;
    }
    static readonly Dictionary<string, Bitmap> miniCache = new Dictionary<string, Bitmap>();
    public static Bitmap MiniaturaDe(ItemCopiado it) {
        if (!it.EsImagen) return null;
        lock (miniCache) { Bitmap b; if (miniCache.TryGetValue(it.Id, out b)) return b; }
        Bitmap mb = null;
        try { var m = Path.Combine(CarpetaImg, "m_" + it.Id + ".jpg"); if (File.Exists(m)) using (var s = System.Drawing.Image.FromFile(m)) mb = new Bitmap(s); } catch { }
        lock (miniCache) { if (mb != null) miniCache[it.Id] = mb; }
        return mb;
    }
    public static ItemCopiado Obtener(string id) { lock (bloqueo) return items.FirstOrDefault(z => z.Id == id); }
    public static void Editar(string id, string nuevo) {
        lock (bloqueo) { var it = items.FirstOrDefault(z => z.Id == id); if (it != null && !it.EsImagen) it.Texto = nuevo ?? ""; }
        Avisar(); GuardarLuego();
    }
    public static void Fijar(string id) {
        lock (bloqueo) { var it = items.FirstOrDefault(z => z.Id == id); if (it != null) it.Fijado = !it.Fijado; }
        Avisar(); GuardarLuego();
    }
    public static void Copiar(ItemCopiado it) {
        ignorarHasta = DateTime.UtcNow.AddSeconds(1.5);   // es una recopia desde el historial: no avisar por 1,5 s
        try { if (it.EsImagen) { var f = Path.Combine(CarpetaImg, it.Id + ".png"); if (File.Exists(f)) using (var im = System.Drawing.Image.FromFile(f)) Clipboard.SetImage(im); } else Clipboard.SetText(it.Texto); } catch { }
    }
    public static void Quitar(string id) { lock (bloqueo) { var it = items.FirstOrDefault(z => z.Id == id); if (it != null) { BorrarArchivosDe(it); items.Remove(it); } } Avisar(); GuardarLuego(); }
    public static void Borrar() { lock (bloqueo) foreach (var z in items.Where(z => !z.Fijado).ToList()) { BorrarArchivosDe(z); items.Remove(z); } Avisar(); Guardar(); }
    static void Avisar() { var c = Cambio; if (c != null) try { c(); } catch { } }
    static void GuardarLuego() { if (tGuardar != null) { tGuardar.Stop(); tGuardar.Start(); } }
    static void Guardar() {
        try {
            var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var l = Lista().Select(z => new Dictionary<string, object> { { "i", z.Id }, { "t", z.Texto }, { "h", z.Hora.ToString("o") }, { "g", z.EsImagen }, { "f", z.Fijado } }).ToList();
            var datos = Encoding.UTF8.GetBytes(js.Serialize(l));
            File.WriteAllBytes(Ruta, System.Security.Cryptography.ProtectedData.Protect(datos, null, System.Security.Cryptography.DataProtectionScope.CurrentUser));
        } catch (Exception e) { Log.Error("portapapeles guardar: " + e.Message); }
    }
    static void Cargar() {
        try {
            if (!File.Exists(Ruta)) return;
            var datos = System.Security.Cryptography.ProtectedData.Unprotect(File.ReadAllBytes(Ruta), null, System.Security.Cryptography.DataProtectionScope.CurrentUser);
            var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var l = js.Deserialize<List<Dictionary<string, object>>>(Encoding.UTF8.GetString(datos));
            lock (bloqueo) { items = l.Select(z => new ItemCopiado { Id = (string)z["i"], Texto = (string)z["t"], Hora = DateTime.Parse((string)z["h"], null, System.Globalization.DateTimeStyles.RoundtripKind), EsImagen = z.ContainsKey("g") && Convert.ToBoolean(z["g"]), Fijado = z.ContainsKey("f") && Convert.ToBoolean(z["f"]) }).ToList(); Recortar(); }
        } catch (Exception e) { Log.Error("portapapeles cargar: " + e.Message); }
    }
}
