// Radar PC — Bandeja: guarda copias de los archivos y fotos que más usás (sin cifrado ni PIN).
// Los archivos se copian a una carpeta propia; de las imágenes se guarda además una miniatura.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

public class ItemBandeja {
    public string Id = "", Nombre = "", Archivo = "";    // Archivo = nombre del archivo copiado en la carpeta de la bandeja
    public long Tamano; public bool EsImagen; public DateTime Agregado = DateTime.Now;
}

public static class BandejaArchivos {
    static readonly object bloqueo = new object();
    static List<ItemBandeja> items;
    public static Action Cambio;
    static readonly Dictionary<string, Bitmap> miniCache = new Dictionary<string, Bitmap>();

    static string Carpeta { get { var d = Path.Combine(Path.GetDirectoryName(Config.Ruta), "bandeja"); Directory.CreateDirectory(d); return d; } }
    static string RutaIndice { get { return Path.Combine(Carpeta, "indice.json"); } }

    static void Cargar() {
        if (items != null) return;
        items = new List<ItemBandeja>();
        try { if (File.Exists(RutaIndice)) items = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<ItemBandeja>>(File.ReadAllText(RutaIndice)) ?? new List<ItemBandeja>(); } catch { }
    }
    static void GuardarIndice() { try { File.WriteAllText(RutaIndice, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(items)); } catch { } }

    public static List<ItemBandeja> Lista() { lock (bloqueo) { Cargar(); return items.OrderByDescending(i => i.Agregado).ToList(); } }

    public static ItemBandeja Guardar(string ruta) {
        lock (bloqueo) {
            Cargar();
            if (!File.Exists(ruta)) return null;
            string ext = Path.GetExtension(ruta);
            string archivo = Guid.NewGuid().ToString("N").Substring(0, 12) + ext;
            File.Copy(ruta, Path.Combine(Carpeta, archivo), true);
            bool img = EsImagen(ruta);
            var it = new ItemBandeja { Id = Guid.NewGuid().ToString("N").Substring(0, 10), Nombre = Path.GetFileName(ruta), Archivo = archivo, Tamano = new FileInfo(ruta).Length, EsImagen = img };
            if (img) GenerarMini(it);
            items.Add(it); GuardarIndice();
        }
        if (Cambio != null) Cambio();
        return items.Last();
    }
    public static void Borrar(string id) {
        lock (bloqueo) {
            Cargar();
            var it = items.FirstOrDefault(x => x.Id == id); if (it == null) return;
            try { File.Delete(Path.Combine(Carpeta, it.Archivo)); } catch { }
            try { var m = Path.Combine(Carpeta, "mini_" + it.Id + ".jpg"); if (File.Exists(m)) File.Delete(m); } catch { }
            lock (miniCache) { if (miniCache.ContainsKey(it.Id)) { try { miniCache[it.Id].Dispose(); } catch { } miniCache.Remove(it.Id); } }
            items.Remove(it); GuardarIndice();
        }
        if (Cambio != null) Cambio();
    }
    public static string RutaArchivo(ItemBandeja it) { return Path.Combine(Carpeta, it.Archivo); }
    public static void Exportar(ItemBandeja it, string destino) { File.Copy(Path.Combine(Carpeta, it.Archivo), destino, true); }

    static bool EsImagen(string r) { string e = (Path.GetExtension(r) ?? "").ToLowerInvariant(); return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".bmp" || e == ".gif" || e == ".webp"; }
    static void GenerarMini(ItemBandeja it) {
        try {
            using (var o = Image.FromFile(Path.Combine(Carpeta, it.Archivo))) using (var m = Reducir(o, 240))
                m.Save(Path.Combine(Carpeta, "mini_" + it.Id + ".jpg"), ImageFormat.Jpeg);
        } catch { }
    }
    static Bitmap Reducir(Image o, int lado) {
        float k = Math.Min(1f, (float)lado / Math.Max(o.Width, o.Height));
        var b = new Bitmap(Math.Max(1, (int)(o.Width * k)), Math.Max(1, (int)(o.Height * k)));
        using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(o, 0, 0, b.Width, b.Height); }
        return b;
    }
    // Ícono de la app asociada al tipo de archivo (logo que muestra el Explorador), cacheado por extensión.
    static readonly Dictionary<string, Bitmap> iconoCache = new Dictionary<string, Bitmap>();
    public static Bitmap IconoApp(ItemBandeja it) {
        if (it == null || it.EsImagen) return null;
        string ext = (Path.GetExtension(it.Nombre) ?? "").ToLowerInvariant();
        if (ext == "") ext = "<none>";
        lock (iconoCache) { Bitmap c; if (iconoCache.TryGetValue(ext, out c)) return c; }
        Bitmap bmp = null;
        string ruta = Path.Combine(Carpeta, it.Archivo);
        try { bmp = IconoJumbo(ruta); } catch { }
        if (bmp == null) { try { using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(ruta)) if (ic != null) bmp = ic.ToBitmap(); } catch { } }
        lock (iconoCache) { if (bmp != null) iconoCache[ext] = bmp; }
        return bmp;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint dwAttributes; [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName; [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName; }
    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attrs, ref SHFILEINFO psfi, uint cb, uint flags);
    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
    interface IImageList { [System.Runtime.InteropServices.PreserveSig] int Add(IntPtr a, IntPtr b, ref int i); [System.Runtime.InteropServices.PreserveSig] int ReplaceIcon(int i, IntPtr h, ref int n); [System.Runtime.InteropServices.PreserveSig] int SetOverlayImage(int a, int b); [System.Runtime.InteropServices.PreserveSig] int Replace(int a, IntPtr b, IntPtr c); [System.Runtime.InteropServices.PreserveSig] int AddMasked(IntPtr a, int b, ref int c); [System.Runtime.InteropServices.PreserveSig] int Draw(IntPtr a, int b, IntPtr c, int d, int e, int f); [System.Runtime.InteropServices.PreserveSig] int Remove(int a); [System.Runtime.InteropServices.PreserveSig] int GetIcon(int i, int flags, ref IntPtr picon); }
    static Bitmap IconoJumbo(string ruta) {
        var shfi = new SHFILEINFO();
        // SHGFI_SYSICONINDEX (0x4000) | SHGFI_USEFILEATTRIBUTES (0x10)
        var h = SHGetFileInfo(ruta, 0, ref shfi, (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(SHFILEINFO)), 0x4000);
        if (h == IntPtr.Zero) return null;
        var iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
        IImageList lista; if (SHGetImageList(4 /*SHIL_JUMBO*/, ref iid, out lista) != 0 || lista == null) return null;
        IntPtr hicon = IntPtr.Zero;
        if (lista.GetIcon(shfi.iIcon, 1 /*ILD_TRANSPARENT*/, ref hicon) != 0 || hicon == IntPtr.Zero) return null;
        try { using (var ic = System.Drawing.Icon.FromHandle(hicon)) return RecortarIcono(ic.ToBitmap()); }
        finally { DestroyIcon(hicon); }
    }
    // El lienzo jumbo es 256x256 con el ícono dibujado dentro: recorta al contenido real.
    static Bitmap RecortarIcono(Bitmap b) {
        try {
            int minX = b.Width, minY = b.Height, maxX = 0, maxY = 0; bool algo = false;
            var datos = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int stride = datos.Stride; var buf = new byte[stride * b.Height];
            System.Runtime.InteropServices.Marshal.Copy(datos.Scan0, buf, 0, buf.Length); b.UnlockBits(datos);
            for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) if (buf[y * stride + x * 4 + 3] > 12) { algo = true; if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
            if (!algo) return b;
            var rc = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
            if (rc.Width <= 0 || rc.Height <= 0 || (rc.Width >= b.Width - 2 && rc.Height >= b.Height - 2)) return b;
            var r = new Bitmap(rc.Width, rc.Height); using (var g = Graphics.FromImage(r)) g.DrawImage(b, new Rectangle(0, 0, rc.Width, rc.Height), rc, GraphicsUnit.Pixel);
            b.Dispose(); return r;
        } catch { return b; }
    }
    // Miniatura lista para dibujar (se cachea en memoria)
    public static Bitmap Miniatura(ItemBandeja it) {
        if (!it.EsImagen) return null;
        lock (miniCache) { Bitmap b; if (miniCache.TryGetValue(it.Id, out b)) return b; }
        Bitmap mb = null;
        try { string m = Path.Combine(Carpeta, "mini_" + it.Id + ".jpg"); if (File.Exists(m)) using (var s = Image.FromFile(m)) mb = new Bitmap(s); } catch { }
        lock (miniCache) { if (mb != null) miniCache[it.Id] = mb; }
        return mb;
    }
}
