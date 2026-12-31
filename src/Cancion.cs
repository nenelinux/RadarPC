// Radar PC — "¿Qué suena?": escucha unos segundos el sonido que sale de la PC y averigua qué canción es (como Shazam).
// El sonido se toma de la salida de audio de Windows (no del micrófono) y se compara en internet:
//  - AudioTag (audiotag.info), si el usuario cargó su clave gratis: 3 horas de audio por mes, unas 1000 canciones.
//  - AudD (audd.io) sin cuenta, hasta 10 por día: cuando no hay clave o AudioTag no la encontró.
// Solo se escucha y se envía cuando el usuario toca el botón. No se guarda ninguna grabación.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public class CancionHallada {
    public string Titulo = "", Artista = "", Album = "", Error = "";   // Error: "" = se encontró; "silencio", "nada", "limite", "clave", "red", "audio"
    public Bitmap Tapa;
}

public static class Cancion {
    // Windows devuelve el mismo objeto que ya usa la clase Audio (volumen). Por eso se crea sin una clase propia: con otra, .NET no lo puede convertir
    static IEnumerador Enumerador() { return (IEnumerador)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerador { [PreserveSig] int EnumAudioEndpoints(int f, int m, out IntPtr d); [PreserveSig] int GetDefaultAudioEndpoint(int flujo, int rol, out IDispositivo d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDispositivo { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient {
        [PreserveSig] int Initialize(int modo, int flags, long buffer, long periodo, IntPtr formato, IntPtr sesion);
        [PreserveSig] int GetBufferSize(out int n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out int n);
        [PreserveSig] int IsFormatSupported(int modo, IntPtr f, out IntPtr cerca); [PreserveSig] int GetMixFormat(out IntPtr f); [PreserveSig] int GetDevicePeriod(out long a, out long b);
        [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient {
        [PreserveSig] int GetBuffer(out IntPtr datos, out int cuadros, out int flags, out long pos, out long qpc);
        [PreserveSig] int ReleaseBuffer(int cuadros); [PreserveSig] int GetNextPacketSize(out int n);
    }

    // Primero se prueba con pocos segundos, sin dejar de escuchar; si no alcanza, se prueba otra vez con todo lo escuchado
    public const double CORTO = 5.5, SIN_CLAVE = 7, LARGO = 13;
    static int ocupado; static volatile bool cancelar, basta;
    public static bool Ocupado { get { return ocupado != 0; } }
    public static void Cancelar() { cancelar = true; }

    // Escucha y averigua en segundo plano. "procesando" avisa cuando empieza a buscar; "listo" recibe el resultado (null = cancelado)
    public static bool Averiguar(string clave, Action procesando, Action<CancionHallada> listo) {
        if (Interlocked.CompareExchange(ref ocupado, 1, 0) != 0) return false;
        cancelar = false; basta = false;
        var reloj = System.Diagnostics.Stopwatch.StartNew(); string pasos = "";
        var h = new Thread(() => {
            CancionHallada r = null; Thread oido = null;
            try {
                bool conClave = !string.IsNullOrEmpty(clave); var m = new List<float>(); int tasa = 0; string err = null; bool fin = false;
                oido = new Thread(() => {
                    try { Escuchar(conClave ? LARGO : SIN_CLAVE, m, x => tasa = x); } catch (Exception e) { err = "audio"; Log.Error("escuchar canción: " + e.Message); }
                    Thread.MemoryBarrier(); fin = true;
                });
                oido.IsBackground = true; oido.Start();
                Func<double, float[]> esperar = seg => {
                    while (!cancelar) { lock (m) if (Volatile.Read(ref fin) || (tasa > 0 && m.Count >= tasa * seg)) return m.ToArray(); Thread.Sleep(20); }
                    return new float[0];
                };
                var a = esperar(conClave ? CORTO : SIN_CLAVE);
                if (cancelar) { }
                else if (err != null) r = new CancionHallada { Error = err };
                else if (a.Length < tasa * 3 || Pico(a) < 0.002f) r = new CancionHallada { Error = "silencio" };
                else {
                    pasos = "escucha " + reloj.Elapsed.TotalSeconds.ToString("0.0"); if (procesando != null) procesando();
                    r = conClave ? ConAudioTag(a, tasa, clave) : ConAudD(a, tasa);
                    pasos += ", 1ra búsqueda " + reloj.Elapsed.TotalSeconds.ToString("0.0");
                    if (conClave && r.Error != "" && !cancelar) {
                        var primero = r;
                        if (r.Error == "nada") { a = esperar(LARGO); if (!cancelar) r = ConAudioTag(a, tasa, clave); }   // segundo intento, con más canción
                        if (r.Error != "" && !cancelar) { var b = ConAudD(a, tasa); r = b.Error == "" ? b : primero; }   // si ninguno la encontró, vale lo que dijo AudioTag (por ejemplo, que la clave está mal)
                    }
                }
            } catch (Exception e) { Log.Error("canción: " + e.Message); r = new CancionHallada { Error = "red" }; }
            finally { basta = true; if (oido != null) oido.Join(1000); Interlocked.Exchange(ref ocupado, 0); }
            if (r != null) Log.Error("¿Qué suena?: " + (r.Error == "" ? "encontrada" : r.Error) + " en " + reloj.Elapsed.TotalSeconds.ToString("0.0") + " s, " + pasos);   // para saber dónde se va el tiempo
            listo(cancelar ? null : r);
        });
        h.IsBackground = true; h.Start(); return true;
    }
    static CancionHallada ConAudioTag(float[] m, int tasa, string clave) {
        try { return AudioTag(Wav(A8k(m, tasa), 8000), clave); } catch (Exception e) { Log.Error("AudioTag: " + e.Message); return new CancionHallada { Error = "red" }; }
    }
    static CancionHallada ConAudD(float[] m, int tasa) {
        try { return Preguntar(Wav(m, tasa), "test"); } catch (Exception e) { Log.Error("AudD: " + e.Message); return new CancionHallada { Error = "red" }; }
    }

    // Lo que sale por los parlantes, en mono
    static void Escuchar(double segundos, List<float> m, Action<int> avisarTasa) {
        IDispositivo d; Ver(Enumerador().GetDefaultAudioEndpoint(0, 1, out d));
        Guid iid = typeof(IAudioClient).GUID; object o; Ver(d.Activate(ref iid, 23, IntPtr.Zero, out o));
        var c = (IAudioClient)o; IntPtr f; Ver(c.GetMixFormat(out f)); bool andando = false;
        try {
            int canales = Marshal.ReadInt16(f, 2), bloque = Marshal.ReadInt16(f, 12), bits = Marshal.ReadInt16(f, 14), tasa = Marshal.ReadInt32(f, 4); avisarTasa(tasa);
            int tipo = (ushort)Marshal.ReadInt16(f, 0); if (tipo == 0xFFFE) tipo = Marshal.ReadInt32(f, 24);   // extensible: el tipo real está en el subformato
            Ver(c.Initialize(0, 0x00020000, 10000000, 0, f, IntPtr.Zero));   // compartido + LOOPBACK, 1 segundo de margen
            iid = typeof(IAudioCaptureClient).GUID; Ver(c.GetService(ref iid, out o)); var cap = (IAudioCaptureClient)o;
            int quiero = (int)(tasa * segundos); var t = System.Diagnostics.Stopwatch.StartNew();
            Ver(c.Start()); andando = true;
            // Si no suena nada, Windows no entrega datos: por eso también hay un límite de tiempo
            while (m.Count < quiero && t.Elapsed.TotalSeconds < segundos + 2 && !cancelar && !basta) {
                if (m.Count == 0 && t.Elapsed.TotalSeconds > 4) break;   // no está sonando nada: no hacer esperar
                int n; Ver(cap.GetNextPacketSize(out n));
                if (n == 0) { Thread.Sleep(15); continue; }
                IntPtr p; int cuadros, fl; long a, b; Ver(cap.GetBuffer(out p, out cuadros, out fl, out a, out b));
                if (cuadros > 0) lock (m) { if ((fl & 2) != 0) for (int i = 0; i < cuadros; i++) m.Add(0); else AMono(p, cuadros, canales, bloque, bits, tipo == 3, m); }
                Ver(cap.ReleaseBuffer(cuadros));
            }
        } finally { if (andando) c.Stop(); Marshal.FreeCoTaskMem(f); Marshal.ReleaseComObject(c); }
    }
    static void Ver(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
    public static void AMono(IntPtr p, int cuadros, int canales, int bloque, int bits, bool flotante, List<float> m) {
        var b = new byte[cuadros * bloque]; Marshal.Copy(p, b, 0, b.Length); int by = bits / 8;
        for (int i = 0; i < cuadros; i++) {
            float s = 0;
            for (int c = 0; c < canales; c++) {
                int k = i * bloque + c * by;
                s += flotante ? BitConverter.ToSingle(b, k) : by == 2 ? BitConverter.ToInt16(b, k) / 32768f : by == 3 ? ((b[k] << 8 | b[k + 1] << 16 | b[k + 2] << 24) >> 8) / 8388608f : BitConverter.ToInt32(b, k) / 2147483648f;
            }
            m.Add(s / canales);
        }
    }
    static float Pico(float[] m) { float p = 0; foreach (var v in m) p = Math.Max(p, Math.Abs(v)); return p; }
    // WAV mono de 16 bits; si la canción estaba bajita, se le sube el volumen para reconocerla mejor
    public static byte[] Wav(float[] m, int tasa) {
        float p = Pico(m), g = p > 0 ? Math.Min(60f, 0.89f / p) : 1;
        using (var ms = new MemoryStream(44 + m.Length * 2)) using (var w = new BinaryWriter(ms)) {
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + m.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(tasa); w.Write(tasa * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(m.Length * 2);
            foreach (var v in m) w.Write((short)Math.Max(-32767, Math.Min(32767, v * g * 32767)));
            w.Flush(); return ms.ToArray();
        }
    }

    static string servidor = "https://api.audd.io/", servidorTag = "https://audiotag.info/api";
    // AudioTag trabaja con WAV mono de 8000 muestras por segundo. Filtro pasabajos y reducción
    public static float[] A8k(float[] m, int tasa) {
        double k = tasa / 8000.0; int r = (int)Math.Ceiling(10 * k), n = (int)(m.Length / k); var o = new float[n]; double fc = 3600.0 / tasa;
        for (int i = 0; i < n; i++) {
            double c = i * k, s = 0, w = 0; int j0 = (int)Math.Ceiling(c - r), j1 = (int)Math.Floor(c + r);
            for (int j = Math.Max(0, j0); j <= Math.Min(m.Length - 1, j1); j++) {
                double d = j - c, h = (Math.Abs(d) < 1e-9 ? 2 * fc : Math.Sin(2 * Math.PI * fc * d) / (Math.PI * d)) * (0.54 + 0.46 * Math.Cos(Math.PI * d / r)); s += m[j] * h; w += h;
            }
            o[i] = w != 0 ? (float)(s / w) : 0;
        }
        return o;
    }
    static CancionHallada AudioTag(byte[] wav, string clave) {
        string txt = Mandar(servidorTag, new[] { new[] { "action", "identify" }, new[] { "apikey", clave } }, wav);
        string token = "";
        for (int i = 0; i < 60 && !cancelar; i++) {
            string tk; var h = InterpretarTag(txt, out tk); if (h != null) return h;
            if (tk != "") token = tk; if (token == "") break;
            Thread.Sleep(i < 20 ? 350 : 700);
            txt = Mandar(servidorTag, new[] { new[] { "action", "get_result" }, new[] { "apikey", clave }, new[] { "token", token } }, null);
        }
        return new CancionHallada { Error = "red" };
    }
    // null = todavía está buscando
    public static CancionHallada InterpretarTag(string json, out string token) {
        token = "";
        var d = new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.DeserializeObject(json) as Dictionary<string, object>;
        object ok; if (d == null || !d.TryGetValue("success", out ok) || !(ok is bool) || !(bool)ok) {
            string e = Str(d, "error"), l = e.ToLowerInvariant(); Log.Error("AudioTag: " + e);
            return new CancionHallada { Error = l.Contains("key") ? "clave" : l.Contains("balance") || l.Contains("credit") || l.Contains("budget") || l.Contains("limit") ? "limite" : "red" };
        }
        token = Str(d, "token"); string r = Str(d, "result");
        if (r == "" || r == "wait") return null;
        object o; object[] datos = d.TryGetValue("data", out o) ? o as object[] : null; double mejor = -1; CancionHallada h = null;
        if (r == "found" && datos != null) foreach (var x in datos) {
            var c = x as Dictionary<string, object>; object[] ts = c != null && c.TryGetValue("tracks", out o) ? o as object[] : null; if (ts == null || ts.Length == 0) continue;
            var t = ts[0] as object[]; double conf; double.TryParse(Str(c, "confidence"), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out conf);
            if (t == null || t.Length < 2 || conf <= mejor) continue;
            mejor = conf; h = new CancionHallada { Titulo = (t[0] ?? "").ToString().Trim(), Artista = (t[1] ?? "").ToString().Trim(), Album = t.Length > 2 ? (t[2] ?? "").ToString().Trim() : "" };
        }
        return h != null && h.Titulo != "" ? h : new CancionHallada { Error = "nada" };
    }
    static CancionHallada Preguntar(byte[] wav, string clave) {
        var h = Interpretar(Mandar(servidor, new[] { new[] { "api_token", clave }, new[] { "return", "apple_music" } }, wav));
        if (h.Error == "" && tapaUrl != "") try { using (var wc = new WebClientCorto(5000)) using (var ms = new MemoryStream(wc.DownloadData(tapaUrl))) using (var im = Image.FromStream(ms)) h.Tapa = new Bitmap(im); } catch { }
        return h;
    }
    static string Mandar(string url, string[][] campos, byte[] wav) {
        string linea = "----RadarPC" + Guid.NewGuid().ToString("N");
        var req = (HttpWebRequest)WebRequest.Create(url); req.Method = "POST"; req.Timeout = 25000; req.ReadWriteTimeout = 25000; req.UserAgent = "RadarPC"; req.ServicePoint.Expect100Continue = false;   // sin la espera de confirmación antes de mandar
        req.ContentType = "multipart/form-data; boundary=" + linea;
        using (var ms = new MemoryStream()) {
            Action<string> t = s => { var b = Encoding.UTF8.GetBytes(s); ms.Write(b, 0, b.Length); };
            foreach (var c in campos) t("--" + linea + "\r\nContent-Disposition: form-data; name=\"" + c[0] + "\"\r\n\r\n" + c[1] + "\r\n");
            if (wav != null) { t("--" + linea + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"audio.wav\"\r\nContent-Type: audio/wav\r\n\r\n"); ms.Write(wav, 0, wav.Length); t("\r\n"); }
            t("--" + linea + "--\r\n");
            req.ContentLength = ms.Length; using (var s = req.GetRequestStream()) ms.WriteTo(s);
        }
        try { using (var r = req.GetResponse()) return Leer(r); }
        catch (WebException e) { if (e.Response == null) throw; using (var r = e.Response) return Leer(r); }
    }
    static string Leer(WebResponse r) { using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd(); }
    [ThreadStatic] static string tapaUrl;
    static string Str(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString().Trim() : ""; }
    static Dictionary<string, object> Dic(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null; }
    public static CancionHallada Interpretar(string json) {
        tapaUrl = "";
        var d = new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.DeserializeObject(json) as Dictionary<string, object>;
        if (Str(d, "status") != "success") {
            string cod = Str(Dic(d, "error"), "error_code"); Log.Error("AudD: " + cod + " " + Str(Dic(d, "error"), "error_message"));
            return new CancionHallada { Error = cod == "901" ? "limite" : cod == "900" ? "clave" : cod == "300" || cod == "500" ? "nada" : "red" };
        }
        var r = Dic(d, "result"); if (r == null || Str(r, "title") == "") return new CancionHallada { Error = "nada" };   // sin coincidencias: null o una lista vacía
        string u = Str(Dic(Dic(r, "apple_music"), "artwork"), "url"); if (u.StartsWith("https://")) tapaUrl = u.Replace("{w}", "160").Replace("{h}", "160");
        return new CancionHallada { Titulo = Str(r, "title"), Artista = Str(r, "artist"), Album = Str(r, "album") };
    }
}

public partial class NotchEscritorio {
    // Botón "¿Qué suena?" de Inicio: se cierra el notch, muestra "Escuchando…" y después el resultado
    void QueSuena() {
        Cerrar();
        bool propia = cfg.S("audiotag_clave") != "";
        bool ok = Cancion.Averiguar(Secretos.Desproteger(cfg.S("audiotag_clave")),
            () => EnNotch(() => AvisoCancion(Idioma.T("Buscando la canción…"), "", 60, Idioma.T("Cancelar"), Cancion.Cancelar)),
            r => EnNotch(() => MostrarCancion(r, propia)));
        if (ok) AvisoCancion(Idioma.T("Escuchando…"), Idioma.T("Dejá sonar la canción unos segundos"), 20, Idioma.T("Cancelar"), Cancion.Cancelar);
    }
    void EnNotch(Action a) { try { BeginInvoke(a); } catch { } }
    bool AvisoCancion(string titulo, string texto, double seg, string boton, Action accion) {
        avisoSinGuardar = true;   // estos pasos no van al historial de notificaciones
        try { return AvisoRadar(titulo, texto, seg, "\uE8D6", boton, accion, Color.FromArgb(255, 111, 177), Color.FromArgb(150, 90, 255)); } finally { avisoSinGuardar = false; }
    }
    void MostrarCancion(CancionHallada r, bool propia) {
        if (r == null) return;
        if (r.Error == "") {
            string todo = r.Artista != "" ? r.Artista + " - " + r.Titulo : r.Titulo, sub = r.Artista + (r.Album != "" && r.Album != r.Titulo ? "  ·  " + r.Album : "");
            if (AvisoRadar(r.Titulo, sub, 15, "\uE8D6", "Copiar", () => { try { Clipboard.SetText(todo); } catch { } }, Color.FromArgb(255, 111, 177), Color.FromArgb(150, 90, 255))) { avisoMini = r.Tapa; Pintar(); }
            else { if (r.Tapa != null) r.Tapa.Dispose(); if (Capturas.Avisar != null) Capturas.Avisar(todo); }
            return;
        }
        string t = "No pude reconocer la canción", s = "Probá de nuevo en otra parte del tema";
        if (r.Error == "silencio") { t = "No se escucha nada"; s = "Poné la canción y volvé a tocar el botón"; }
        else if (r.Error == "limite" && propia) { t = "Se terminaron las búsquedas gratis del mes"; s = "Se renuevan el mes que viene"; }
        else if (r.Error == "limite" || (r.Error == "clave" && !propia)) { t = "Se terminaron las pruebas gratis de hoy"; s = "Cargá tu clave gratis de AudioTag en Configuración"; }
        else if (r.Error == "clave") { t = "La clave de AudioTag no funciona"; s = "Revisala en Configuración → Notch"; }
        else if (r.Error == "red") { t = "No se pudo consultar el servicio"; s = "Revisá la conexión a internet"; }
        else if (r.Error == "audio") { t = "No pude escuchar el sonido de la PC"; s = "Revisá la salida de audio elegida"; }
        else { var md = Media.Actual; if (md != null && md.Titulo != "") s = "→" + md.Titulo + (md.Artista != "" ? "  ·  " + md.Artista : ""); }   // sin coincidencia: al menos lo que dice el reproductor
        s = s.StartsWith("→") ? Idioma.T("El reproductor dice:") + " " + s.Substring(1) : Idioma.T(s);
        if (!AvisoCancion(Idioma.T(t), s, 7, null, null) && Capturas.Avisar != null) Capturas.Avisar(Idioma.T(t) + ". " + s);
    }
}
