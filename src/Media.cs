// Radar PC — música (controles multimedia de Windows), letras, clima y color del fondo de pantalla.
// Todo corre en hilos aparte; el panel solo lee el último resultado.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public class InfoMedia {
    public string Titulo = "", Artista = "", App = "", Id = "";
    public bool Sonando, Aleatorio, PuedeAleatorio; public int Repetir;
    public double Pos = -1, Dur = -1; public DateTime Leido;
}

public static class Media {
    public static Config Cfg;
    public static volatile InfoMedia Actual;
    public static volatile Bitmap Portada;
    static string clave = "", letraClave = "";
    static int intentosPortada, letraIntento;
    static DateTime pausaDesde = DateTime.MinValue;
    static double[] letraT; static string[] letraX;
    static W mgr, sesion;
    static string tlClave = ""; static double tlDur = -1, tlPos = -1; static DateTime tlAncla = DateTime.MinValue;
    static MethodInfo asTaskGen;
    static Type tRepetir;
    public static bool Ok;
    public static volatile bool NotchActivo;   // el notch de escritorio también quiere saber qué suena
    public static bool EsDeNavegador(InfoMedia m) { return m != null && EsNavegador(m.Id); }

    public static void Iniciar() {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
        try {
            var asm = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            asTaskGen = asm.GetType("System.WindowsRuntimeSystemExtensions").GetMethods()
                .First(m => m.Name == "AsTask" && m.IsGenericMethod && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            tRepetir = Type.GetType("Windows.Media.MediaPlaybackAutoRepeatMode, Windows.Media, ContentType=WindowsRuntime");
            Ok = true;
        } catch (Exception e) { Log.Error("música: " + e.Message); }
        new Thread(() => { while (true) { try { Leer(); } catch (Exception e) { Log.Error("música: " + e.Message); } Thread.Sleep(900); } }) { IsBackground = true, Name = "Musica" }.Start();
    }

    // Objetos de Windows (WinRT) por reflexión, usando siempre el tipo declarado (las instancias pueden ser COM sin tipo)
    struct W { public object O; public Type T; public W(object o, Type t) { O = o; T = t; } public bool Nulo { get { return O == null; } } }
    static IEnumerable<Type> Tipos(Type t) { yield return t; foreach (var i in t.GetInterfaces()) yield return i; }
    static W Call(W w, string m, params object[] a) {
        if (w.O == null) return new W(null, typeof(object));
        var tipos = a.Select(x => x.GetType()).ToArray();
        foreach (var t in Tipos(w.T)) { var mi = t.GetMethod(m, tipos); if (mi != null) return new W(mi.Invoke(w.O, a), mi.ReturnType); }
        throw new MissingMethodException(w.T.Name, m);
    }
    static W Prop(W w, string p) {
        if (w.O == null) return new W(null, typeof(object));
        foreach (var t in Tipos(w.T)) { var pi = t.GetProperty(p); if (pi != null) return new W(pi.GetValue(w.O, null), pi.PropertyType); }
        throw new MissingMemberException(w.T.Name, p);
    }
    static string S(W w, string p) { try { var v = Prop(w, p).O; return v == null ? "" : v.ToString(); } catch { return ""; } }
    static W Esperar(W op) {
        if (op.O == null) return op;
        Type ia = Tipos(op.T).First(i => i.IsGenericType && i.Name == "IAsyncOperation`1");
        Type res = ia.GetGenericArguments()[0];
        var t = (Task)asTaskGen.MakeGenericMethod(res).Invoke(null, new[] { op.O });
        if (!t.Wait(1500)) return new W(null, res);
        return new W(t.GetType().GetProperty("Result").GetValue(t, null), res);
    }

    public static string NombreApp(string id) {
        string i = (id ?? "").ToLower();
        if (i.Contains("spotify")) return "Spotify";
        if (Regex.IsMatch(i, "aeri|ytr-?ms|ytrms|ytmdesktop|ytmd")) return "Aeri";
        if (Regex.IsMatch(i, "youtube|ytrn|ytm")) return "YouTube Music";
        if (Regex.IsMatch(i, "zunemusic|mediaplayer")) return "Reproductor multimedia";
        if (Regex.IsMatch(i, "applemusic|itunes")) return "Apple Music";
        if (i.Contains("vlc")) return "VLC"; if (i.Contains("deezer")) return "Deezer"; if (i.Contains("tidal")) return "TIDAL";
        if (i.Contains("msedge")) return "Microsoft Edge"; if (i.Contains("chrome")) return "Chrome"; if (i.Contains("firefox")) return "Firefox";
        return Regex.Replace((id ?? "").Split('!')[0].Split('_')[0], @"\.exe$", "", RegexOptions.IgnoreCase);
    }
    static bool EsNavegador(string id) { return Regex.IsMatch((id ?? "").ToLower(), "chrome|msedge|firefox|opera|brave|vivaldi|thebrowsercompany|browser|iexplore|tiktok"); }

    static W ElegirSesion() {
        var todas = new List<W>();
        try {
            var l = Call(mgr, "GetSessions");
            Type te = Tipos(l.T).First(i => i.IsGenericType && i.GetGenericArguments().Length == 1).GetGenericArguments()[0];
            foreach (var x in (System.Collections.IEnumerable)l.O) todas.Add(new W(x, te));
        } catch { }
        if (todas.Count == 0) { var s0 = Call(mgr, "GetCurrentSession"); if (!s0.Nulo) todas.Add(s0); }
        // Ignorar navegadores siempre que la opción esté activa: el widget de música es solo para reproductores, no para videos del navegador
        if (Cfg.B("musica_ignorar_navegadores")) todas = todas.Where(x => !EsNavegador(S(x, "SourceAppUserModelId"))).ToList();
        Func<W, string> est = x => S(Call(x, "GetPlaybackInfo"), "PlaybackStatus");
        foreach (var x in todas) if (est(x) == "Playing") return x;
        foreach (var x in todas) if (est(x) == "Paused") return x;
        return new W(null, typeof(object));
    }

    static void Leer() {
        if (!Ok || (!Cfg.B("musica") && !NotchActivo)) { Actual = null; return; }
        if (mgr.Nulo) {
            var t = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime");
            var mi = t.GetMethod("RequestAsync");
            mgr = Esperar(new W(mi.Invoke(null, null), mi.ReturnType));
            if (mgr.Nulo) return;
        }
        var ses = ElegirSesion();
        if (ses.Nulo) { Actual = null; return; }
        sesion = ses;
        var info = Call(ses, "GetPlaybackInfo");
        string estado = S(info, "PlaybackStatus"); bool sonando = estado == "Playing";
        if (sonando) pausaDesde = DateTime.MinValue; else if (pausaDesde == DateTime.MinValue) pausaDesde = DateTime.UtcNow;
        // Mientras el reproductor esté abierto en pausa, mantener la música en el notch sin límite de tiempo (opción, por defecto activada).
        bool mantenerPausa = !Cfg.Has("musica_mantener_pausa") || Cfg.B("musica_mantener_pausa");
        double ocultar = Cfg.Has("musica_ocultar_pausa_s") ? Cfg.D("musica_ocultar_pausa_s") : 60;
        if (!sonando && (estado != "Paused" || (!mantenerPausa && (DateTime.UtcNow - pausaDesde).TotalSeconds > ocultar))) { Actual = null; return; }
        var props = Esperar(Call(ses, "TryGetMediaPropertiesAsync"));
        if (props.Nulo) return;
        string titulo = S(props, "Title"), artista = S(props, "Artist"), album = S(props, "AlbumTitle");
        string k = S(ses, "SourceAppUserModelId") + "|" + titulo + "|" + artista;
        if (k != clave) { clave = k; Portada = null; intentosPortada = 0; }   // la anterior la libera el recolector (puede estar dibujándose)
        if (Portada == null && intentosPortada < 4) {
            intentosPortada++;
            Portada = CargarPortada(props);
            if (Portada == null && intentosPortada >= 3 && Cfg.B("musica_portada_internet")) { intentosPortada = 99; Portada = PortadaInternet(titulo, artista); }
        }
        double pos = -1, dur = -1;
        try {
            var tl = Call(ses, "GetTimelineProperties");
            TimeSpan ini = (TimeSpan)Prop(tl, "StartTime").O, fin = (TimeSpan)Prop(tl, "EndTime").O, ps = (TimeSpan)Prop(tl, "Position").O;
            dur = (fin - ini).TotalSeconds; pos = (ps - ini).TotalSeconds;
            if (sonando) pos += (DateTimeOffset.Now - (DateTimeOffset)Prop(tl, "LastUpdatedTime").O).TotalSeconds;
            if (dur <= 0) { dur = -1; pos = -1; } else pos = Math.Max(0, Math.Min(dur, pos));
        } catch { }
        // Algunos reproductores (p.ej. YouTube Music) a veces dejan de reportar la línea de tiempo.
        // Para que la barra de progreso y la letra no se corten, recordamos la última buena y estimamos con el reloj local.
        {
            string kt = S(ses, "SourceAppUserModelId") + "|" + titulo + "|" + artista;
            if (dur > 0) { tlClave = kt; tlDur = dur; tlPos = pos; tlAncla = DateTime.UtcNow; }
            else if (kt == tlClave && tlDur > 0) {
                dur = tlDur;
                pos = sonando ? tlPos + (DateTime.UtcNow - tlAncla).TotalSeconds : tlPos;
                pos = Math.Max(0, Math.Min(dur, pos));
            }
        }
        bool aleat = false, puedeAleat = false; int rep = 0;
        try { aleat = Convert.ToBoolean(Prop(info, "IsShuffleActive").O ?? false); } catch { }
        try { puedeAleat = Convert.ToBoolean(Prop(Prop(info, "Controls"), "IsShuffleEnabled").O ?? false); } catch { }
        try { string rm = S(info, "AutoRepeatMode"); rep = rm == "Track" ? 1 : rm == "List" ? 2 : 0; } catch { }
        if (Cfg.B("musica_letra") && k != letraClave && (dur > 0 || letraIntento >= 2)) { letraClave = k; letraIntento = 0; BuscarLetra(titulo, artista, album, dur); }
        else if (k != letraClave) letraIntento++;
        Actual = new InfoMedia { Id = S(ses, "SourceAppUserModelId"), Titulo = titulo, Artista = artista != "" ? artista : album, App = NombreApp(S(ses, "SourceAppUserModelId")),
                                 Sonando = sonando, Pos = pos, Dur = dur, Aleatorio = aleat, PuedeAleatorio = puedeAleat, Repetir = rep, Leido = DateTime.UtcNow };
    }

    static Bitmap CargarPortada(W props) {
        W thumb; try { thumb = Prop(props, "Thumbnail"); } catch { return null; }
        if (thumb.Nulo) return null;
        IDisposable ras = null, lector = null;
        try {
            var r = Esperar(Call(thumb, "OpenReadAsync")); ras = r.O as IDisposable;
            if (r.Nulo) return null;
            ulong tam = Convert.ToUInt64(Prop(r, "Size").O);
            if (tam == 0 || tam > 8 * 1024 * 1024) return null;
            var entrada = Call(r, "GetInputStreamAt", (ulong)0);
            var tDR = Type.GetType("Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType=WindowsRuntime");
            var dr = new W(Activator.CreateInstance(tDR, entrada.O), tDR); lector = dr.O as IDisposable;
            var leidos = Esperar(Call(dr, "LoadAsync", (uint)tam));
            if (leidos.Nulo) return null;
            var bytes = new byte[Convert.ToInt32(leidos.O)];
            tDR.GetMethod("ReadBytes").Invoke(dr.O, new object[] { bytes });
            using (var ms = new MemoryStream(bytes)) using (var img = Image.FromStream(ms)) return new Bitmap(img);
        } catch (Exception e) { Log.Error("portada: " + e.Message); return null; }
        finally { try { if (lector != null) lector.Dispose(); } catch { } try { if (ras != null) ras.Dispose(); } catch { } }
    }

    static Bitmap PortadaInternet(string titulo, string artista) {
        if (string.IsNullOrEmpty(titulo)) return null;
        try {
            string t = Regex.Replace(titulo, @"\s*[\(\[][^\)\]]*(official|video|audio|lyric|letra|visualizer|hd|4k|remaster)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"\s+(ft\.|feat\.).*$", "", RegexOptions.IgnoreCase).Trim();
            string a = Regex.Replace(Regex.Replace(artista ?? "", @"\s*-\s*Topic$", ""), @"\s*(VEVO|Official)$", "").Trim();
            if (a != "" && t.StartsWith(a + " - ")) t = t.Substring(a.Length + 3);
            string q = Uri.EscapeDataString((a + " " + t).Trim());
            var js = new JavaScriptSerializer();
            string url = null;
            using (var wc = new WebClientCorto(4000)) {
                try {
                    var r = js.DeserializeObject(wc.DownloadString("https://itunes.apple.com/search?term=" + q + "&entity=song&limit=1")) as Dictionary<string, object>;
                    var res = r["results"] as object[];
                    if (res != null && res.Length > 0) url = ((Dictionary<string, object>)res[0])["artworkUrl100"].ToString().Replace("100x100bb", "300x300bb");
                } catch { }
                if (url == null) {
                    var r = js.DeserializeObject(wc.DownloadString("https://api.deezer.com/search?q=" + q + "&limit=1")) as Dictionary<string, object>;
                    var res = r["data"] as object[];
                    if (res != null && res.Length > 0) url = ((Dictionary<string, object>)((Dictionary<string, object>)res[0])["album"])["cover_medium"].ToString();
                }
                if (url == null) return null;   // (no se anota el título: es privado y llenaba el registro)
                var u = new Uri(url);
                if (u.Scheme != "https" || !(u.Host.EndsWith(".mzstatic.com") || u.Host.EndsWith(".dzcdn.net"))) return null;
                byte[] b = wc.DownloadData(u);
                if (b.Length > 3 * 1024 * 1024) return null;
                using (var ms = new MemoryStream(b)) using (var img = Image.FromStream(ms)) return new Bitmap(img);
            }
        } catch (Exception e) { Log.Error("portada internet: " + e.Message); return null; }
    }

    static void BuscarLetra(string titulo, string artista, string album, double dur) {
        letraT = null; letraX = null;
        if (string.IsNullOrEmpty(titulo) || string.IsNullOrEmpty(artista)) return;
        try {
            var js = new JavaScriptSerializer();
            string sync = null;
            using (var wc = new WebClientCorto(4000)) {
                wc.Headers["User-Agent"] = "RadarPC/" + Programa.Version;
                string u = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(titulo) + "&artist_name=" + Uri.EscapeDataString(artista);
                if (!string.IsNullOrEmpty(album)) u += "&album_name=" + Uri.EscapeDataString(album);
                if (dur > 0) u += "&duration=" + (int)Math.Round(dur);
                try { var r = js.DeserializeObject(wc.DownloadString(u)) as Dictionary<string, object>; object o; if (r != null && r.TryGetValue("syncedLyrics", out o) && o != null) sync = o.ToString(); } catch { }
                if (sync == null) {
                    wc.Headers["User-Agent"] = "RadarPC/" + Programa.Version;
                    var lista = js.DeserializeObject(wc.DownloadString("https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(titulo) + "&artist_name=" + Uri.EscapeDataString(artista))) as object[];
                    if (lista != null) foreach (Dictionary<string, object> r in lista) { object o; if (r.TryGetValue("syncedLyrics", out o) && o != null) { sync = o.ToString(); break; } }
                }
            }
            if (sync == null) return;
            var t = new List<double>(); var x = new List<string>();
            foreach (var l in sync.Split('\n')) {
                var m = Regex.Match(l, @"^\[(\d+):(\d+(?:[.,]\d+)?)\]\s*(.*)$");
                if (m.Success) { t.Add(double.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture)); x.Add(m.Groups[3].Value.Trim()); }
            }
            if (t.Count > 0) { letraX = x.ToArray(); letraT = t.ToArray(); }
        } catch { }
    }

    public static string[] LineasLetra(double pos) {
        var T = letraT; var X = letraX;
        if (T == null || X == null || pos < 0) return null;
        double p = pos + Cfg.D("musica_letra_ajuste_ms") / 1000;
        int i = -1;
        for (int k = 0; k < T.Length; k++) { if (T[k] <= p) i = k; else break; }
        string a = i >= 0 ? X[i] : ""; if (a == "" && i >= 0) a = "♪";
        string b = ""; for (int k = i + 1; k < X.Length; k++) if (X[k] != "") { b = X[k]; break; }
        return new[] { a, b };
    }

    public static void Accion(string a, Action despues) {
        ThreadPool.QueueUserWorkItem(_ => {
            try {
                var ses = sesion; if (ses.Nulo) return;
                switch (a) {
                    case "play": Esperar(Call(ses, "TryTogglePlayPauseAsync")); break;
                    case "prev": Esperar(Call(ses, "TrySkipPreviousAsync")); break;
                    case "next": Esperar(Call(ses, "TrySkipNextAsync")); break;
                    case "shuffle": { bool act = false; try { act = Convert.ToBoolean(Prop(Call(ses, "GetPlaybackInfo"), "IsShuffleActive").O ?? false); } catch { } Esperar(Call(ses, "TryChangeShuffleActiveAsync", !act)); break; }
                    case "repeat":
                        if (tRepetir != null) {
                            string rm = S(Call(ses, "GetPlaybackInfo"), "AutoRepeatMode");
                            string sig = rm == "List" ? "Track" : rm == "Track" ? "None" : "List";
                            Esperar(Call(ses, "TryChangeAutoRepeatModeAsync", Enum.Parse(tRepetir, sig)));
                        }
                        break;
                }
                Thread.Sleep(250); Leer();
            } catch (Exception e) { Log.Error("acción música: " + e.Message); }
            if (despues != null) despues();
        });
    }

    // Mover la reproducción a un punto (en segundos). No todos los reproductores lo soportan.
    public static void Buscar(double segundos) {
        var a = Actual; if (a != null && a.Dur > 0) { if (segundos < 0) segundos = 0; if (segundos > a.Dur) segundos = a.Dur; a.Pos = segundos; a.Leido = DateTime.UtcNow; }
        double seg = segundos;
        ThreadPool.QueueUserWorkItem(_ => {
            try {
                var ses = sesion; if (ses.Nulo) return;
                long ticks = (long)(Math.Max(0, seg) * 10000000L);
                Esperar(Call(ses, "TryChangePlaybackPositionAsync", ticks));
                Thread.Sleep(150); Leer();
            } catch (Exception e) { Log.Error("seek música: " + e.Message); }
        });
    }
}

public class InfoClima {
    public string Titulo, Desc, Extra; public double Temp; public int Kind;
    public string[] Dias; public int[] Tipos; public double[] Max, Min;
    public string[] Horas; public int[] TiposHora; public double[] TempHora; public int[] LluviaHora;
    // Datos extra para el notch
    public double Viento = -1, VientoDir = 0, Presion = -1, UV = -1, Humedad = -1, LluviaHoy = -1, SensTermica = double.NaN;
    public DateTime Salida = DateTime.MinValue, Puesta = DateTime.MinValue; public double[] MmHora; public string Ciudad = "";
}

public static class Clima {
    public static Config Cfg;
    public static volatile InfoClima Actual;
    static DateTime proximo = DateTime.MinValue;
    public static void Forzar() { proximo = DateTime.MinValue; }
    public static void Iniciar() {
        new Thread(() => { while (true) { try { if (DateTime.UtcNow >= proximo) Leer(); } catch { } Thread.Sleep(5000); } }) { IsBackground = true, Name = "Clima" }.Start();
    }
    static int Tipo(int wc) {
        if (wc == 0) return 0; if (wc <= 2) return 1; if (wc == 3) return 2; if (wc == 45 || wc == 48) return 6;
        if (wc >= 95) return 4; if ((wc >= 71 && wc <= 77) || wc == 85 || wc == 86) return 5; if (wc >= 51) return 3; return 2;
    }
    static string Desc(int c) {
        if (c == 0) return "Despejado"; if (c == 1) return "Mayormente despejado"; if (c == 2) return "Parcialmente nublado"; if (c == 3) return "Nublado";
        if (c == 45 || c == 48) return "Niebla"; if (c >= 51 && c <= 57) return "Llovizna";
        if ((c >= 61 && c <= 67) || (c >= 80 && c <= 82)) return "Lluvia"; if ((c >= 71 && c <= 77) || c == 85 || c == 86) return "Nieve";
        if (c >= 95) return "Tormenta"; return "";
    }
    static double N(object o) { return Convert.ToDouble(o, CultureInfo.InvariantCulture); }
    static void Leer() {
        if (!Cfg.B("clima") || (!Cfg.Has("clima_lat") && Cfg.S("ciudad").Trim() == "")) { Actual = null; proximo = DateTime.UtcNow.AddSeconds(10); return; }
        proximo = DateTime.UtcNow.AddMinutes(Math.Max(10, Cfg.Has("clima_cada_min") ? Cfg.D("clima_cada_min") : 15));
        try {
            var js = new JavaScriptSerializer(); var inv = CultureInfo.InvariantCulture;
            double lat, lon; string nombre = Cfg.S("ciudad");
            using (var wc = new WebClientCorto(12000)) {
                if (Cfg.Has("clima_lat") && Cfg.Has("clima_lon")) { lat = Cfg.D("clima_lat"); lon = Cfg.D("clima_lon"); }
                else {
                    var g = js.DeserializeObject(wc.DownloadString("https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(nombre) + "&count=1&language=es")) as Dictionary<string, object>;
                    var r = (Dictionary<string, object>)((object[])g["results"])[0];
                    lat = N(r["latitude"]); lon = N(r["longitude"]); nombre = r["name"].ToString();
                }
                string u = "https://api.open-meteo.com/v1/forecast?latitude=" + lat.ToString(inv) + "&longitude=" + lon.ToString(inv) +
                    "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,is_day,wind_speed_10m,wind_direction_10m,surface_pressure,uv_index" +
                    "&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset,precipitation_sum,uv_index_max&hourly=temperature_2m,weather_code,is_day,precipitation_probability,precipitation&forecast_hours=9&timezone=auto&forecast_days=7";
                var w = js.DeserializeObject(wc.DownloadString(u)) as Dictionary<string, object>;
                var dly = (Dictionary<string, object>)w["daily"]; var cur = (Dictionary<string, object>)w["current"];
                var fechas = (object[])dly["time"]; var es = CultureInfo.GetCultureInfo("es-AR");
                int n = fechas.Length;
                var ic = new InfoClima { Dias = new string[n], Tipos = new int[n], Max = new double[n], Min = new double[n] };
                for (int i = 0; i < n; i++) {
                    if (i == 0) ic.Dias[i] = "Hoy";
                    else { string t = DateTime.Parse(fechas[i].ToString(), inv).ToString("ddd", es).TrimEnd('.'); ic.Dias[i] = t.Substring(0, 1).ToUpper() + t.Substring(1); }
                    ic.Tipos[i] = Tipo(Convert.ToInt32(((object[])dly["weather_code"])[i]));
                    ic.Max[i] = N(((object[])dly["temperature_2m_max"])[i]); ic.Min[i] = N(((object[])dly["temperature_2m_min"])[i]);
                }
                int cc = Convert.ToInt32(cur["weather_code"]);
                double tempConsenso = double.NaN;
                // Varios modelos a la vez: promedio de temperatura y "¿llueve de verdad?". Un solo modelo a veces marca
                // llovizna o 2° de más aunque esté soleado.
                try {
                    string um = "https://api.open-meteo.com/v1/forecast?latitude=" + lat.ToString(inv) + "&longitude=" + lon.ToString(inv) +
                        "&hourly=temperature_2m,precipitation,cloud_cover&models=icon_seamless,gfs_seamless,ecmwf_ifs025,meteofrance_seamless&forecast_hours=1&timezone=auto";
                    var hm = (Dictionary<string, object>)((Dictionary<string, object>)js.DeserializeObject(wc.DownloadString(um)))["hourly"];
                    var temps = new List<double>(); var nubes = new List<double>(); var lluvias = new List<double>();
                    foreach (var kv in hm) {
                        if (kv.Key == "time") continue;   // la hora no es un número
                        var arr = kv.Value as object[]; if (arr == null || arr.Length == 0 || arr[0] == null) continue;
                        double v = N(arr[0]);
                        if (kv.Key.StartsWith("temperature_2m")) temps.Add(v); else if (kv.Key.StartsWith("cloud_cover")) nubes.Add(v); else if (kv.Key.StartsWith("precipitation")) lluvias.Add(v);
                    }
                    if (temps.Count >= 2) {
                        temps.Sort(); nubes.Sort(); lluvias.Sort();
                        // Temperatura: promedio sin el modelo más alto ni el más bajo (si hay 4)
                        tempConsenso = temps.Count >= 4 ? temps.Skip(1).Take(temps.Count - 2).Average() : temps.Average();
                        double nube = nubes.Count > 0 ? (nubes[(nubes.Count - 1) / 2] + nubes[nubes.Count / 2]) / 2 : 50;
                        double llueve = lluvias.Count > 0 ? (lluvias[(lluvias.Count - 1) / 2] + lluvias[lluvias.Count / 2]) / 2 : 0;
                        bool codigoLluvia = (cc >= 51 && cc <= 67) || (cc >= 80 && cc <= 82);
                        if (codigoLluvia && llueve < 0.1) cc = nube < 25 ? 0 : nube < 55 ? 1 : nube < 85 ? 2 : 3;      // no está lloviendo: usar el cielo
                        else if (!codigoLluvia && cc < 45 && llueve >= 0.3) cc = llueve >= 2.5 ? 63 : llueve >= 1 ? 61 : 51; // sí está lloviendo
                        else if (cc <= 3) cc = nube < 25 ? 0 : nube < 55 ? 1 : nube < 85 ? 2 : 3;
                    }
                } catch (Exception ex) { Log.Error("clima (consenso): " + ex.Message); }
                ic.Kind = Tipo(cc); ic.Desc = Desc(cc);
                if (Convert.ToInt32(cur["is_day"]) == 0) { if (ic.Kind == 0) ic.Kind = 7; else if (ic.Kind == 1) ic.Kind = 8; }
                ic.Temp = double.IsNaN(tempConsenso) ? N(cur["temperature_2m"]) : tempConsenso;
                ic.Extra = "ST " + Math.Round(N(cur["apparent_temperature"])) + "°  ·  Hum " + Math.Round(N(cur["relative_humidity_2m"])) + "%";
                ic.Titulo = nombre + "  ·  " + DateTime.Now.ToString("HH:mm"); ic.Ciudad = nombre;
                try {
                    ic.Humedad = N(cur["relative_humidity_2m"]); ic.SensTermica = N(cur["apparent_temperature"]);
                    if (cur.ContainsKey("wind_speed_10m") && cur["wind_speed_10m"] != null) ic.Viento = N(cur["wind_speed_10m"]);
                    if (cur.ContainsKey("wind_direction_10m") && cur["wind_direction_10m"] != null) ic.VientoDir = N(cur["wind_direction_10m"]);
                    if (cur.ContainsKey("surface_pressure") && cur["surface_pressure"] != null) ic.Presion = N(cur["surface_pressure"]);
                    if (cur.ContainsKey("uv_index") && cur["uv_index"] != null) ic.UV = N(cur["uv_index"]);
                    ic.Salida = DateTime.Parse(((object[])dly["sunrise"])[0].ToString(), inv);
                    ic.Puesta = DateTime.Parse(((object[])dly["sunset"])[0].ToString(), inv);
                    object ps = ((object[])dly["precipitation_sum"])[0]; ic.LluviaHoy = ps == null ? 0 : N(ps);
                } catch { }
                try {
                    var hr = (Dictionary<string, object>)w["hourly"];
                    var ht = (object[])hr["time"]; int nh = Math.Min(7, ht.Length);
                    ic.Horas = new string[nh]; ic.TiposHora = new int[nh]; ic.TempHora = new double[nh]; ic.LluviaHora = new int[nh]; ic.MmHora = new double[nh];
                    for (int i = 0; i < nh; i++) {
                        ic.Horas[i] = i == 0 ? "Ahora" : DateTime.Parse(ht[i].ToString(), inv).ToString("HH") + "h";
                        int k = Tipo(Convert.ToInt32(((object[])hr["weather_code"])[i]));
                        if (Convert.ToInt32(((object[])hr["is_day"])[i]) == 0) { if (k == 0) k = 7; else if (k == 1) k = 8; }
                        if (i == 0) k = ic.Kind;   // "Ahora" igual que el clima actual
                        ic.TiposHora[i] = k;
                        ic.TempHora[i] = i == 0 ? ic.Temp : N(((object[])hr["temperature_2m"])[i]);
                        object pp = ((object[])hr["precipitation_probability"])[i]; ic.LluviaHora[i] = pp == null ? 0 : Convert.ToInt32(pp);
                        try { object mm = ((object[])hr["precipitation"])[i]; ic.MmHora[i] = mm == null ? 0 : N(mm); } catch { }
                    }
                } catch { }
                Actual = ic;
            }
        } catch (Exception e) {
            // Si todavía no hay clima (recién abierto), reintentar enseguida; si ya había, se sigue mostrando el anterior
            Log.Error("clima: " + e.Message); proximo = DateTime.UtcNow.AddSeconds(Actual == null ? 20 : 120);
        }
    }
}

public static class Acento {
    public static Color C1 = Color.Empty, C2 = Color.Empty;
    static string firma = ""; static DateTime chequeo = DateTime.MinValue;
    public static void Actualizar() {
        if ((DateTime.UtcNow - chequeo).TotalSeconds < 30 && firma != "") return;
        chequeo = DateTime.UtcNow;
        try {
            string ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            if (!File.Exists(ruta)) { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) ruta = k == null ? null : k.GetValue("WallPaper") as string; }
            if (string.IsNullOrEmpty(ruta) || !File.Exists(ruta)) return;
            string f = ruta + "|" + File.GetLastWriteTimeUtc(ruta).Ticks;
            if (f == firma) return;
            firma = f;
            var prom = Glass.AvgFromFile(ruta);
            C1 = Glass.AccentFrom(prom, 0, 0.66f); C2 = Glass.AccentFrom(prom, 35, 0.58f);
        } catch { }
    }
}
