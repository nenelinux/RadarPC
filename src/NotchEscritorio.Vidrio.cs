// Radar PC — tema "Transparente (desenfocado)": el cuerpo del notch muestra el fondo de pantalla desenfocado, como la barra de tareas de Windows 11.
// El fondo se desenfoca una sola vez, en otro hilo, cuando cambia; dibujar el notch es solo copiar esa imagen, así que las animaciones no lo sienten.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public partial class NotchEscritorio {
    bool temaVidrio, paraVestir; FondoVidrio.Tela tela; int[] filaV;
    string ClaveTela(Screen s) { return s.DeviceName + s.Bounds + "|" + (Bajo ? 1 : 0) + "|" + esc.ToString("0.000"); }
    Rectangle ZonaTela(Screen s) {   // la parte de la pantalla por donde puede pasar el notch
        var b = s.Bounds; int w = Math.Min(b.Width, (int)((EW + OREJA * 2 + 60) * esc)), h = Math.Min(b.Height, (int)((EH + SOM + 190) * esc)), piso = Piso(s) - b.Top;
        return new Rectangle(Lado == 1 ? 0 : Lado == 2 ? b.Width - w : (b.Width - w) / 2, Bajo ? Math.Max(0, piso - h) : 0, w, Bajo ? Math.Min(h, piso) : h);
    }
    // Hay dos fondos: el de pantalla (tela) y, si hay ventanas debajo, lo que se ve en ellas (telaWin). Al abrirse pasa de uno al otro de a poco.
    FondoVidrio.Tela telaWin, telaAnt, telaColor; volatile FondoVidrio.Tela telaLista; DateTime winDesde = DateTime.MinValue, winPedida = DateTime.MinValue, winMirado = DateTime.MinValue; bool barTapada; volatile bool winOcupado; string winClave = ""; System.Windows.Forms.Timer tFondo;
    bool AbiertoV { get { return t > 0 || tObjetivo == 1 || barTapada; } }
    FondoVidrio.Tela TelaAhora { get { return AbiertoV && telaWin != null ? telaWin : tela; } }
    float RampaV { get { return (float)Math.Max(0, Math.Min(1, (DateTime.UtcNow - winDesde).TotalMilliseconds / 200)); } }
    void UsarTela() {
        if (!temaVidrio) { tela = telaWin = telaAnt = telaLista = telaColor = null; return; } string c = ClaveTela(Monitor()) + Lugar; var q = FondoVidrio.De(c);
        if (q != tela && (q != null || tela == null || tela.Monitor != Monitor().DeviceName)) { tela = q; cuerpoClave = null; marcoSucio = true; }
        if (winClave != c) { winClave = c; telaWin = telaAnt = telaLista = null; winPedida = DateTime.MinValue; }
        var n = telaLista; if (n != null) { telaLista = null; if (n.Monitor == c && !Parecida(n, telaWin)) { telaAnt = telaWin; telaWin = n; winDesde = DateTime.UtcNow; marcoSucio = true; } }
        if (telaAnt != null && RampaV >= 1) telaAnt = null;
        var k = TelaAhora; if (k != null && k != telaColor) { telaColor = k; PonerBarra(k.Media); }
    }
    static bool Parecida(FondoVidrio.Tela a, FondoVidrio.Tela b) {   // si casi no cambió, no se repinta
        if (b == null || a.Pix.Length != b.Pix.Length) return false; long d = 0; int n = 0; for (int i = 0; i < a.Pix.Length; i += 1709) { int p = a.Pix[i], q = b.Pix[i]; d += Math.Abs((p >> 16 & 255) - (q >> 16 & 255)) + Math.Abs((p >> 8 & 255) - (q >> 8 & 255)) + Math.Abs((p & 255) - (q & 255)); n += 3; } return d < n * 3L;
    }
    // Al salir de un juego se vuelve a mirar todo: durante el juego Windows puede cambiar la resolución y dar un fondo vacío
    void VolverDelJuego() { telaWin = telaAnt = telaLista = null; barTapada = false; winPedida = winMirado = DateTime.MinValue; marcoSucio = true; if (temaVidrio) FondoVidrio.Revisar(); }
    void QuitarWin() { if (telaWin == null) return; if (t > 0 || barTapada) { telaAnt = telaWin; winDesde = DateTime.UtcNow; } telaWin = null; marcoSucio = true; }
    Rectangle BarraEnPantalla(float alto) { var s = Monitor(); var m = s.Bounds; int w = (int)(Ancho() * esc), h = (int)(alto * esc); return Bajo ? new Rectangle(VentanaX(m, w), Piso(s) - h, w, h) : new Rectangle(Lugar > 0 ? VentanaX(m, w) : m.Left + (m.Width - w) / 2, m.Top, w, h); }
    // Mira qué ventanas hay debajo. La foto se saca en otro hilo, con el notch invisible para la captura solo ese instante
    void MirarDebajo(bool ya) {
        if (!temaVidrio || SinVentanas || !IsHandleCreated || enJuego || pcUlt || winOcupado || Grabadora.Grabando) return; double hace = (DateTime.UtcNow - winPedida).TotalSeconds; if (hace < (ya ? 1.5 : 3)) return; if (!ya && telaWin != null && t > 0 && (Escribiendo || buscando || buscArch || copEditId != null || pestana == "sistema")) return;   // los cuadros de texto son otra ventana y saldrían en la foto
        var s = Monitor(); var z = ZonaTela(s); var abs = new Rectangle(z.X + s.Bounds.Left, z.Y + s.Bounds.Top, z.Width, z.Height); if (!Debajo.Hay(abs, Handle)) { if (ya) QuitarWin(); return; }
        winPedida = DateTime.UtcNow; winOcupado = true; IntPtr h = Handle; string c = ClaveTela(s) + Lugar; var m = s.Bounds;
        var hilo = new System.Threading.Thread(() => { try { var q = FondoVidrio.DePantalla(h, abs, m); if (q != null /* una foto toda negra es un juego abriendo o cerrando */ && !q.Negra) { q.Zona = z; q.Monitor = c; telaLista = q; } } catch (Exception ex) { Log.Error("fondo de ventanas: " + ex.Message); } finally { winOcupado = false; } }); hilo.IsBackground = true; hilo.Start();
    }
    void MoverFondo() {   // el pase de un fondo al otro con el notch quieto
        if (tFondo == null) { tFondo = new System.Windows.Forms.Timer { Interval = 30 }; tFondo.Tick += (o, a) => { if (IsDisposed || !Visible || !temaVidrio) { tFondo.Stop(); return; } bool fin = RampaV >= 1; if (!tAnim.Enabled && !tTab.Enabled) { marcoSucio = true; Dibujar(); } if (fin) tFondo.Stop(); }; }
        if (!tFondo.Enabled) tFondo.Start();
    }
    void TicVidrio() {
        if (!Visible) return; Screen s; try { s = Monitor(); } catch { return; } string c = ClaveTela(s) + Lugar; FondoVidrio.Pedir(c, s, ZonaTela(s));
        if (tAnim.Enabled || tTab.Enabled) return; var q = FondoVidrio.De(c); if (q != null && q != tela) Pintar();
        if (encimaDesde != DateTime.MinValue && tObjetivo == 0) MirarDebajo(true);   // el mouse ya está encima: se prepara antes de abrir
        if (telaLista != null) { if (t > 0 || barTapada) { UsarTela(); MoverFondo(); } else { UsarTela(); } }
        if ((DateTime.UtcNow - winMirado).TotalMilliseconds < 700) return; winMirado = DateTime.UtcNow; if (enJuego || pcUlt) return;
        bool tap = Debajo.Hay(BarraEnPantalla(CH), Handle), hay = tap || t >= 1 && Debajo.Hay(BarraEnPantalla(Alto()), Handle);
        if (tap != barTapada) { barTapada = tap; if (t == 0 && telaWin != null) Pintar(); }
        if (hay) MirarDebajo(false); else if (telaWin != null && encimaDesde == DateTime.MinValue) { bool ver = t > 0; QuitarWin(); if (ver) MoverFondo(); }
    }
    // Cuida a las PC justas: mide lo que agrega el desenfoque en cada apertura y, si tres seguidas son lentas, lo simplifica hasta que se reinicie el programa.
    // 0: completo; 1: solo el fondo de pantalla, sin mirar las ventanas; 2: un color parejo sacado del fondo
    static int nivelV; static int lentas; double msV; int cuadrosV; readonly System.Diagnostics.Stopwatch relojV = new System.Diagnostics.Stopwatch();
    static readonly bool justa = Environment.ProcessorCount <= 2;
    bool SinVentanas { get { return nivelV >= 1 || justa; } }
    void MedirV() {
        relojV.Stop(); if (t > 0 && t < 1) { msV += relojV.Elapsed.TotalMilliseconds; cuadrosV++; return; }
        if (cuadrosV >= 6) { lentas = msV / cuadrosV > 5 ? lentas + 1 : 0; if (lentas >= 3 && nivelV < 2) { lentas = 0; nivelV++; if (SinVentanas) QuitarWin(); cuerpoClave = null; Log.Error("desenfoque del notch: PC lenta, nivel " + nivelV); } }
        msV = 0; cuadrosV = 0;
    }
    void Vestir(Bitmap bmp, int pw, int ph) { if (!temaVidrio || tela == null || nivelV >= 2) return; relojV.Restart(); Vestir2(bmp, pw, ph); MedirV(); }
    // El cuerpo se dibuja blanco y la sombra negra: acá lo blanco se cambia por el fondo desenfocado, a la misma altura de la pantalla
    void Vestir2(Bitmap bmp, int pw, int ph) {
        if (!temaVidrio || tela == null) return; var s = Monitor(); var m = s.Bounds; var T = tela; int[] PB = null; uint k = 0;
        if (telaWin != null || telaAnt != null) {
            var A = telaAnt ?? tela; var B = telaWin ?? tela; float a0 = barTapada ? 1 : Math.Min(1, t / 0.5f); a0 = a0 * a0 * (3 - 2 * a0); float kk = a0 * RampaV; if (telaAnt != null && t < 1 && !barTapada) A = tela;
            if (A.Pix.Length == B.Pix.Length && A.Zona == B.Zona) { k = (uint)(kk * 256); T = k >= 256 ? B : A; if (k > 0 && k < 256) PB = B.Pix; }
        }
        int x0 = (Lugar > 0 ? VentanaX(m, pw) - m.Left : (m.Width - pw) / 2) - T.Zona.X, y0 = (Bajo ? Piso(s) - m.Top - ph : (int)(MargenIsla * esc)) - T.Zona.Y; if (filaV == null || filaV.Length < pw) filaV = new int[pw];
        var bd = bmp.LockBits(new Rectangle(0, 0, pw, ph), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb); var f = filaV; var P = T.Pix; int TW = T.Zona.Width, TH = T.Zona.Height;
        try {
            for (int y = 0; y < ph; y++) {
                var fila = (IntPtr)((long)bd.Scan0 + (long)y * bd.Stride); Marshal.Copy(fila, f, 0, pw); int o = Math.Max(0, Math.Min(TH - 1, y0 + y)) * TW;
                for (int x = 0; x < pw; x++) {
                    int p = f[x], c = p & 255; if (c == 0) continue; int tx = x0 + x; int i = o + (tx < 0 ? 0 : tx >= TW ? TW - 1 : tx), q = P[i];
                    if (PB != null) { uint u = (uint)q, v = (uint)PB[i]; q = (int)(0xFF000000u | (((u & 0xFF00FFu) * (256 - k) + (v & 0xFF00FFu) * k) >> 8 & 0xFF00FFu) | (((u >> 8 & 0xFFu) * (256 - k) + (v >> 8 & 0xFFu) * k) & 0xFF00u)); }
                    if (p == -1) { f[x] = q; continue; }
                    f[x] = (p & unchecked((int)0xFF000000)) | (((q >> 16 & 255) * c / 255) << 16) | (((q >> 8 & 255) * c / 255) << 8) | ((q & 255) * c / 255);
                }
                Marshal.Copy(f, 0, fila, pw);
            }
        } finally { bmp.UnlockBits(bd); }
    }
    // El color del fondo a una altura del notch: para los cuadros de texto, que no pueden ser transparentes
    Color FondoEn(float y) {
        var T = TelaAhora; if (!temaVidrio || T == null) return colBarra; float py;
        if (Bajo) { var s = Monitor(); py = Piso(s) - s.Bounds.Top - (Alto() - y) * esc; } else py = (y + MargenIsla) * esc; return T.Filas[Math.Max(0, Math.Min(T.Filas.Length - 1, (int)py - T.Zona.Y))];
    }
    // Una barra que lleva un cuadro de texto adentro: del mismo color parejo que el cuadro, para que no se note el borde
    void CajaCampo(Graphics g, RectangleF r, Color c, float rad) {
        if (!temaVidrio) { Caja(g, r, c, rad); return; } rad = Math.Max(rad, Math.Min(22, Math.Min(r.Width, r.Height) / 2));
        using (var p = Redondo(r, rad)) { g.FillPath(Pincel(Solido(c, r.Y + r.Height / 2)), p); using (var l = new Pen(Color.FromArgb(34, 255, 255, 255), 1f)) g.DrawPath(l, p); }
    }
}

public static class FondoVidrio {
    public class Tela { public int[] Pix; public Rectangle Zona; public Color Media; public Color[] Filas; public string Monitor, Firma; public bool Negra; public DateTime Hecha = DateTime.UtcNow; }
    // El fondo de un monitor ya desenfocado, en chico (1 de cada 8 puntos); de acá se agranda la parte que haga falta
    public class Borroso { public float[][] V; public int W, H; public string Firma; }
    static readonly Dictionary<string, Borroso> borrosos = new Dictionary<string, Borroso>();
    static Borroso Fondo(Rectangle mon, string firma) {
        string c = mon.ToString(); Borroso b; lock (borrosos) if (borrosos.TryGetValue(c, out b) && b.Firma == firma) return b;
        b = Leer(mon); if (b == null) return null; b.Firma = firma; lock (borrosos) { if (borrosos.Count > 8) borrosos.Clear(); borrosos[c] = b; } return b;
    }
    // Para el widget: lo que va detrás de ese rectángulo de la pantalla. "version" cambia cuando cambia el fondo
    static string firmaV = ""; static DateTime firmaCuando = DateTime.MinValue;
    public static string Version { get { if ((DateTime.UtcNow - firmaCuando).TotalSeconds > 2) { firmaCuando = DateTime.UtcNow; firmaV = Firma(); } return firmaV; } }
    public static Bitmap Recorte(Rectangle r) {
        if (r.Width < 2 || r.Height < 2) return null; var m = Screen.FromRectangle(r).Bounds; var b = Fondo(m, Version); if (b == null) return null; return EnBitmap(Ampliar(b, new Rectangle(r.X - m.X, r.Y - m.Y, r.Width, r.Height)));
    }
    // Lo mismo, pero con lo que haya ahora en la pantalla (widget delante de las ventanas). Las ventanas propias ya tienen que estar ocultas de la captura
    public static Bitmap RecortePantalla(Rectangle r) { if (r.Width < 2 || r.Height < 2) return null; var q = Foto(r, Screen.FromRectangle(r).Bounds); return q == null ? null : EnBitmap(q); }
    static Bitmap EnBitmap(Tela t) {
        int w = t.Zona.Width, h = t.Zona.Height; var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); var bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try { for (int y = 0; y < h; y++) Marshal.Copy(t.Pix, y * w, (IntPtr)((long)bd.Scan0 + (long)y * bd.Stride), w); } finally { b.UnlockBits(bd); } return b;
    }
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    public static Tela DePantalla(IntPtr notch, Rectangle zona, Rectangle mon) {
        if (!SetWindowDisplayAffinity(notch, 0x11)) return null;
        try { DwmFlush(); DwmFlush(); return Foto(zona, mon); } finally { SetWindowDisplayAffinity(notch, 0); }
    }
    static Tela Foto(Rectangle zona, Rectangle mon) {
        var r = Rectangle.Intersect(Rectangle.Inflate(zona, 72, 72), mon); if (r.Width < 16 || r.Height < 16) return null;   // un poco más grande: el desenfoque también toma lo de alrededor
        using (var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); return Ampliar(Desenfocado(b, 2, Color.Black, new Rectangle(0, 0, r.Width, r.Height), r, Radio(mon)), new Rectangle(zona.X - r.X, zona.Y - r.Y, zona.Width, zona.Height)); }
    }
    static int Radio(Rectangle mon) { return Math.Max(2, (int)Math.Round(Math.Min(mon.Width, mon.Height) / 1440.0 * 4)); }
    static readonly Dictionary<string, Tela> telas = new Dictionary<string, Tela>(); static readonly Dictionary<string, DateTime> mirado = new Dictionary<string, DateTime>(); static int ocupado, negras;
    public static Tela De(string clave) { lock (telas) { Tela q; return telas.TryGetValue(clave, out q) ? q : null; } }
    public static void Pedir(string clave, Screen s, Rectangle zona) {
        Tela antes; lock (telas) {
            DateTime q; telas.TryGetValue(clave, out antes); if (mirado.TryGetValue(clave, out q) && (DateTime.UtcNow - q).TotalMilliseconds < 1500) return;
            if (Interlocked.Exchange(ref ocupado, 1) == 1) return; mirado[clave] = DateTime.UtcNow;
        }
        string n = s.DeviceName; var b = s.Bounds;
        var h = new Thread(() => {
            try {
                string fi = Firma(); if (antes != null && antes.Firma == fi && !(antes.Negra && (DateTime.UtcNow - antes.Hecha).TotalSeconds > 8 * Math.Pow(2, Math.Min(7, negras)))) return; if (antes != null && antes.Negra) { Olvidar(b); negras++; } var bo = Fondo(b, fi); if (bo == null) return; var q = Ampliar(bo, zona); q.Monitor = n; q.Firma = fi;
                lock (telas) { var viejas = new List<string>(); foreach (var k in telas.Keys) { DateTime u; if (k != clave && (!mirado.TryGetValue(k, out u) || (DateTime.UtcNow - u).TotalSeconds > 20)) viejas.Add(k); } foreach (var k in viejas) { telas.Remove(k); mirado.Remove(k); } telas[clave] = q; }
            } catch (Exception ex) { Log.Error("fondo desenfocado: " + ex.Message); } finally { ocupado = 0; }
        }); h.IsBackground = true; h.Priority = ThreadPriority.BelowNormal; h.SetApartmentState(ApartmentState.STA); h.Start();
    }
    static void Olvidar(Rectangle mon) { lock (borrosos) borrosos.Remove(mon.ToString()); }
    // Obliga a leer otra vez el fondo de pantalla. Mientras tanto se sigue viendo el que había
    public static void Revisar() { lock (borrosos) borrosos.Clear(); lock (telas) { mirado.Clear(); foreach (var t in telas.Values) t.Firma = "?"; } negras = 0; firmaCuando = DateTime.MinValue; }
    // ¿Windows tiene puesta una imagen? A veces, al cambiar de resolución, contesta por un rato que no hay ninguna
    static bool HayImagen { get { try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) return k != null && !string.IsNullOrEmpty(k.GetValue("WallPaper") as string); } catch { return true; } } }
    static string Temas { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes"); } }
    // Cambia cuando cambia el fondo de cualquier monitor, su ajuste o el color liso
    static string Firma() {
        if (Prestado != "") return "juego " + Prestado;
        string r = ""; try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) if (k != null) r = k.GetValue("WallPaper") + "|" + k.GetValue("WallpaperStyle") + "|" + k.GetValue("TileWallpaper"); using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Colors")) if (k != null) r += "|" + k.GetValue("Background"); } catch { }
        try { foreach (var f in new DirectoryInfo(Temas).GetFiles("Transcoded*")) r += "|" + f.Name + f.LastWriteTimeUtc.Ticks; } catch { } return r;
    }
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFondo {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string mon, [MarshalAs(UnmanagedType.LPWStr)] string f);
        void GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string mon, [MarshalAs(UnmanagedType.LPWStr)] out string f);
        void GetMonitorDevicePathAt(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string mon);
        void GetMonitorDevicePathCount(out uint n);
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string mon, out RC r);
        void SetBackgroundColor(uint c); void GetBackgroundColor(out uint c); void SetPosition(int p); void GetPosition(out int p);
    }
    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class CFondo { }
    [StructLayout(LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
    static Bitmap Abrir(string f) {
        if (string.IsNullOrEmpty(f) || !File.Exists(f)) return null;
        try { using (var ms = new MemoryStream(File.ReadAllBytes(f))) using (var i = Image.FromStream(ms)) { double k = Math.Min(1, 1600.0 / Math.Max(i.Width, i.Height)); var b = new Bitmap(Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)), PixelFormat.Format32bppRgb); using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(i, 0, 0, b.Width, b.Height); } return b; } } catch { return null; }
    }
    public static volatile string Prestado = "";   // jugando: el fondo propio del modo juego, así el vidrio del notch muestra lo que de verdad hay detrás
    static Borroso Leer(Rectangle mon) {
        string pr = Prestado; if (pr != "") using (var fj = BentoJuego.Fondo(new Size(Math.Max(1, mon.Width / 2), Math.Max(1, mon.Height / 2)), pr)) return Desenfocado(fj, 4, Color.Black, mon, mon, Radio(mon));
        Bitmap img = null; int modo = 4; Color liso = Color.Black; var todo = SystemInformation.VirtualScreen; bool esLiso = false;
        try {
            var d = (IFondo)new CFondo(); try { uint n, c; d.GetPosition(out modo); d.GetBackgroundColor(out c); liso = Color.FromArgb((int)(c & 255), (int)(c >> 8 & 255), (int)(c >> 16 & 255)); d.GetMonitorDevicePathCount(out n);
                for (uint i = 0; i < n && img == null && !esLiso; i++) { string id, f; RC r; d.GetMonitorDevicePathAt(i, out id); try { d.GetMonitorRECT(id, out r); } catch { continue; } if (r.L != mon.Left || r.T != mon.Top) continue; d.GetWallpaper(id, out f); if (string.IsNullOrEmpty(f)) esLiso = !HayImagen; else img = Abrir(f); } } finally { Marshal.ReleaseComObject(d); }
        } catch { }
        if (img == null && !esLiso) img = Abrir(Path.Combine(Temas, "TranscodedWallpaper")); if (img == null && !esLiso) return null;
        var t = Desenfocado(img, modo, liso, mon, todo, Radio(mon)); if (img != null) img.Dispose(); return t;
    }
    const int E = 8;
    public static Borroso Desenfocado(Bitmap img, int modo, Color liso, Rectangle mon, Rectangle todo, int ra) {
        int w = Math.Max(2, (mon.Width + E - 1) / E), h = Math.Max(2, (mon.Height + E - 1) / E); var px = new int[w * h];
        using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb)) {
            using (var g = Graphics.FromImage(b)) {
                g.Clear(liso); g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (img != null) {
                    float W = mon.Width, H = mon.Height, ox = 0, oy = 0; if (modo == 5) { W = todo.Width; H = todo.Height; ox = todo.Left - mon.Left; oy = todo.Top - mon.Top; }   // 5: una sola imagen a lo largo de todos los monitores
                    float kx = W / img.Width, ky = H / img.Height, k = modo == 3 ? Math.Min(kx, ky) : Math.Max(kx, ky); if (modo == 2) k = 0; float iw = k == 0 ? W : img.Width * k, ih = k == 0 ? H : img.Height * k;
                    using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(img, Rectangle.Round(new RectangleF((ox + (W - iw) / 2) / E, (oy + (H - ih) / 2) / E, iw / E, ih / E)), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia); }
                }
            }
            var bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); try { for (int y = 0; y < h; y++) Marshal.Copy((IntPtr)((long)bd.Scan0 + (long)y * bd.Stride), px, y * w, w); } finally { b.UnlockBits(bd); }
        }
        var v = new float[3][]; for (int c = 0; c < 3; c++) { var a = new float[w * h]; for (int i = 0; i < a.Length; i++) a[i] = px[i] >> (16 - c * 8) & 255; for (int q = 0; q < 3; q++) { a = Pasada(a, w, h, ra, true); a = Pasada(a, w, h, ra, false); } v[c] = a; }
        // Velo oscuro, como el de la barra de tareas; las partes muy claras se bajan un poco más para que las letras blancas se lean
        for (int i = 0; i < w * h; i++) {
            float R = v[0][i] * 0.62f + 10, G = v[1][i] * 0.62f + 10, B = v[2][i] * 0.62f + 11, l = 0.3f * R + 0.59f * G + 0.11f * B; if (l > 76) { float k = (76 + (l - 76) * 0.22f) / l; R *= k; G *= k; B *= k; } v[0][i] = R; v[1][i] = G; v[2][i] = B;
        }
        return new Borroso { V = v, W = w, H = h };
    }
    public static Tela Ampliar(Borroso bo, Rectangle zona) {
        var v = bo.V; int w = bo.W, h = bo.H; var t = new Tela { Zona = zona, Pix = new int[zona.Width * zona.Height], Filas = new Color[zona.Height] }; var az = new Random(3); double sr = 0, sg = 0, sb = 0; float mx = 0; var ruido = new float[4096]; for (int i = 0; i < 4096; i++) ruido[i] = (float)az.NextDouble() * 2.2f - 0.6f;   // un grano casi invisible: sin él se verían escalones de color
        for (int y = 0; y < zona.Height; y++) {
            float fy = Math.Max(0, Math.Min(h - 1.001f, (zona.Y + y + 0.5f) / E - 0.5f)); int y1 = (int)fy; fy -= y1; double fr = 0, fg = 0, fb = 0; int ru = az.Next(4096);
            for (int x = 0; x < zona.Width; x++) {
                float fx = Math.Max(0, Math.Min(w - 1.001f, (zona.X + x + 0.5f) / E - 0.5f)); int x1 = (int)fx; fx -= x1; int o = y1 * w + x1; float a = (1 - fx) * (1 - fy), b = fx * (1 - fy), c = (1 - fx) * fy, d = fx * fy, z = ruido[(ru + x) & 4095];
                float R = v[0][o] * a + v[0][o + 1] * b + v[0][o + w] * c + v[0][o + w + 1] * d, G = v[1][o] * a + v[1][o + 1] * b + v[1][o + w] * c + v[1][o + w + 1] * d, B = v[2][o] * a + v[2][o + 1] * b + v[2][o + w] * c + v[2][o + w + 1] * d;
                fr += R; fg += G; fb += B; if (R > mx) mx = R; if (G > mx) mx = G; if (B > mx) mx = B; t.Pix[y * zona.Width + x] = unchecked((int)0xFF000000) | Math.Max(0, Math.Min(255, (int)(R + z))) << 16 | Math.Max(0, Math.Min(255, (int)(G + z))) << 8 | Math.Max(0, Math.Min(255, (int)(B + z)));
            }
            int n = zona.Width; t.Filas[y] = Color.FromArgb((int)(fr / n), (int)(fg / n), (int)(fb / n)); sr += fr / n; sg += fg / n; sb += fb / n;
        }
        t.Negra = mx < 14; int m = zona.Height; t.Media = Color.FromArgb((int)(sr / m), (int)(sg / m), (int)(sb / m)); return t;
    }
    static float[] Pasada(float[] a, int w, int h, int r, bool horiz) {
        var s = new float[a.Length]; int n = horiz ? w : h, m = horiz ? h : w, p = horiz ? 1 : w, q = horiz ? w : 1; float k = 1f / (r * 2 + 1);
        for (int j = 0; j < m; j++) { int o = j * q; float u = 0; for (int i = -r; i <= r; i++) u += a[o + Math.Max(0, Math.Min(n - 1, i)) * p]; for (int i = 0; i < n; i++) { s[o + i * p] = u * k; u += a[o + Math.Min(n - 1, i + r + 1) * p] - a[o + Math.Max(0, i - r) * p]; } }
        return s;
    }
}
