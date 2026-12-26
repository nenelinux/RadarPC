// Radar PC — conexión con la cuenta de Google de cada usuario (Calendar y Tasks)
// Inicio de sesión OAuth para apps de escritorio: se abre el navegador, la persona acepta y Google devuelve un código a 127.0.0.1.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

public static class GoogleApi {
    // La identificación de la app en Google Cloud vive en privado\ClaveGoogle.cs (no se sube a GitHub).
    // Si ese archivo no está, se compila con sin_clave\ClaveGoogle.cs y el botón "Conectar con Google" avisa que falta.
    static string ClienteId { get { return ClaveGoogle.Id; } }
    static string ClienteSecreto { get { return ClaveGoogle.Secreto; } }
    public static bool Disponible { get { return !string.IsNullOrEmpty(ClaveGoogle.Id); } }
    const string Permisos = "openid email https://www.googleapis.com/auth/calendar.events https://www.googleapis.com/auth/calendar.readonly https://www.googleapis.com/auth/tasks";

    public static Config Cfg;
    public static volatile List<GoogleCal.Evento> Eventos = new List<GoogleCal.Evento>();
    public class Tarea { public string Id, Titulo, Lista; public DateTime? Vence; }
    public static volatile List<Tarea> Tareas = new List<Tarea>();
    public static volatile string Error = "";
    public static Action Cambio;   // para redibujar cuando llegan datos nuevos
    static string accessToken; static DateTime vence = DateTime.MinValue; static DateTime proximaSync = DateTime.MinValue; static bool sincronizando;
    static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    public static bool Conectado { get { return Disponible && Cfg != null && Cfg.S("google_token") != ""; } }
    public static string Correo { get { return Cfg == null ? "" : Cfg.S("google_correo"); } }

    // ---------------------------------------------------------------- guardar el token cifrado (solo esta cuenta de Windows lo puede leer)
    static string Cifrar(string s) { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser)); }
    static string Descifrar(string s) { try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser)); } catch { return ""; } }

    // Para guardar otros datos privados (por ejemplo la dirección secreta del calendario)
    public static string Proteger(string s) { return string.IsNullOrEmpty(s) ? "" : "dpapi:" + Cifrar(s); }
    public static string Desproteger(string s) { if (string.IsNullOrEmpty(s)) return ""; return s.StartsWith("dpapi:") ? Descifrar(s.Substring(6)) : s; }
    static string B64Url(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

    // ---------------------------------------------------------------- iniciar sesión
    public static void Conectar(Action<bool, string> listo) {
        if (!Disponible) { listo(false, Idioma.T("Esta copia de Radar PC se compiló sin la clave de Google (falta privado\\ClaveGoogle.cs).")); return; }
        new Thread(() => {
            try {
                var verif = B64Url(Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).ToArray());
                string desafio; using (var sha = SHA256.Create()) desafio = B64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verif)));
                var oyente = new TcpListener(IPAddress.Loopback, 0); oyente.Start();
                int puerto = ((IPEndPoint)oyente.LocalEndpoint).Port;
                string redir = "http://127.0.0.1:" + puerto;
                string estado = Guid.NewGuid().ToString("N");
                string url = "https://accounts.google.com/o/oauth2/v2/auth?client_id=" + Uri.EscapeDataString(ClienteId) + "&redirect_uri=" + Uri.EscapeDataString(redir) +
                             "&response_type=code&scope=" + Uri.EscapeDataString(Permisos) + "&code_challenge=" + desafio + "&code_challenge_method=S256&access_type=offline&prompt=consent&state=" + estado;
                System.Diagnostics.Process.Start(url);
                // Esperar a que Google vuelva con el código (hasta 5 minutos)
                oyente.Server.ReceiveTimeout = 300000;
                var res = oyente.BeginAcceptTcpClient(null, null);
                if (!res.AsyncWaitHandle.WaitOne(300000)) { oyente.Stop(); listo(false, Idioma.T("Se venció el tiempo para iniciar sesión.")); return; }
                string codigo = null, err = null;
                using (var cli = oyente.EndAcceptTcpClient(res)) using (var st = cli.GetStream()) {
                    var buf = new byte[8192]; int n = st.Read(buf, 0, buf.Length);
                    string pedido = Encoding.ASCII.GetString(buf, 0, n).Split('\n')[0];   // GET /?code=...&state=... HTTP/1.1
                    string q = pedido.Contains("?") ? pedido.Substring(pedido.IndexOf('?') + 1).Split(' ')[0] : "";
                    var p = q.Split('&').Select(x => x.Split('=')).Where(x => x.Length == 2).ToDictionary(x => x[0], x => Uri.UnescapeDataString(x[1]));
                    if (p.ContainsKey("code") && p.ContainsKey("state") && p["state"] == estado) codigo = p["code"];
                    else err = p.ContainsKey("error") ? p["error"] : "sin código";
                    string html = "<html><head><meta charset='utf-8'><title>Radar PC</title></head><body style='background:#0e0e10;color:#fff;font-family:Segoe UI,sans-serif;display:flex;align-items:center;justify-content:center;height:100vh;margin:0'>" +
                                  "<div style='text-align:center'><div style='font-size:48px'>" + (codigo != null ? "✅" : "⚠️") + "</div><h2>" + (codigo != null ? Idioma.T("¡Listo! Radar PC quedó conectado con Google.") : Idioma.T("No se pudo conectar.")) +
                                  "</h2><p style='color:#a0a4ac'>" + Idioma.T("Ya podés cerrar esta pestaña.") + "</p></div></body></html>";
                    var cuerpo = Encoding.UTF8.GetBytes(html);
                    var cab = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + cuerpo.Length + "\r\nConnection: close\r\n\r\n");
                    st.Write(cab, 0, cab.Length); st.Write(cuerpo, 0, cuerpo.Length);
                }
                oyente.Stop();
                if (codigo == null) { listo(false, err == "access_denied" ? Idioma.T("Cancelaste el inicio de sesión.") : err); return; }
                // Cambiar el código por los tokens
                var r = Post("https://oauth2.googleapis.com/token", "code=" + Uri.EscapeDataString(codigo) + "&client_id=" + Uri.EscapeDataString(ClienteId) + "&client_secret=" + Uri.EscapeDataString(ClienteSecreto) +
                             "&redirect_uri=" + Uri.EscapeDataString(redir) + "&grant_type=authorization_code&code_verifier=" + verif, null);
                if (!r.ContainsKey("refresh_token")) { listo(false, "Google no devolvió el permiso."); return; }
                accessToken = r["access_token"].ToString(); vence = DateTime.UtcNow.AddSeconds(Convert.ToDouble(r["expires_in"]) - 60);
                string correo = "";
                try { var u = Get("https://openidconnect.googleapis.com/v1/userinfo"); if (u.ContainsKey("email")) correo = u["email"].ToString(); } catch { }
                Cfg.SetVarios(new Dictionary<string, object> { { "google_token", Cifrar(r["refresh_token"].ToString()) }, { "google_correo", correo } });
                proximaSync = DateTime.MinValue; Sincronizar(true);
                listo(true, correo);
            } catch (Exception e) { Log.Error("google conectar: " + e.Message); listo(false, e.Message); }
        }) { IsBackground = true }.Start();
    }
    public static void Desconectar() {
        string t = Descifrar(Cfg.S("google_token"));
        ThreadPool.QueueUserWorkItem(_ => { try { Post("https://oauth2.googleapis.com/revoke", "token=" + Uri.EscapeDataString(t), null); } catch { } });
        Cfg.SetVarios(new Dictionary<string, object> { { "google_token", "" }, { "google_correo", "" } });
        accessToken = null; Eventos = new List<GoogleCal.Evento>(); Tareas = new List<Tarea>(); Error = "";
        if (Cambio != null) Cambio();
    }

    // ---------------------------------------------------------------- HTTP
    static string Token() {
        if (accessToken != null && DateTime.UtcNow < vence) return accessToken;
        string refresh = Descifrar(Cfg.S("google_token"));
        if (refresh == "") throw new Exception(Idioma.T("No hay cuenta de Google conectada."));
        var r = Post("https://oauth2.googleapis.com/token", "client_id=" + Uri.EscapeDataString(ClienteId) + "&client_secret=" + Uri.EscapeDataString(ClienteSecreto) +
                     "&refresh_token=" + Uri.EscapeDataString(refresh) + "&grant_type=refresh_token", null);
        accessToken = r["access_token"].ToString(); vence = DateTime.UtcNow.AddSeconds(Convert.ToDouble(r["expires_in"]) - 60);
        return accessToken;
    }
    static Dictionary<string, object> Pedir(string metodo, string url, string cuerpo, string tipo, bool conToken) {
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = metodo; req.Timeout = 10000; req.UserAgent = "RadarPC";
        if (conToken) req.Headers["Authorization"] = "Bearer " + Token();
        if (cuerpo != null) {
            var b = Encoding.UTF8.GetBytes(cuerpo); req.ContentType = tipo; req.ContentLength = b.Length;
            using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
        }
        try {
            using (var resp = (HttpWebResponse)req.GetResponse()) using (var rd = new StreamReader(resp.GetResponseStream())) {
                string txt = rd.ReadToEnd(); return txt.Trim() == "" ? new Dictionary<string, object>() : js.Deserialize<Dictionary<string, object>>(txt);
            }
        } catch (WebException e) {
            string det = ""; try { using (var rd = new StreamReader(e.Response.GetResponseStream())) det = rd.ReadToEnd(); } catch { }
            // El permiso se venció o lo quitaron desde la cuenta de Google
            if (det.Contains("invalid_grant")) { Cfg.SetVarios(new Dictionary<string, object> { { "google_token", "" } }); throw new Exception(Idioma.T("El permiso de Google venció. Volvé a conectar la cuenta.")); }
            throw new Exception(e.Message + (det != "" ? " " + det.Substring(0, Math.Min(200, det.Length)) : ""));
        }
    }
    static Dictionary<string, object> Post(string url, string form, string _) { return Pedir("POST", url, form, "application/x-www-form-urlencoded", false); }
    static Dictionary<string, object> Get(string url) { return Pedir("GET", url, null, null, true); }
    static Dictionary<string, object> Json(string metodo, string url, object datos) { return Pedir(metodo, url, js.Serialize(datos), "application/json; charset=utf-8", true); }

    // Con la solapa Tareas a la vista: cada 20 segundos (así lo que completás en el celular desaparece enseguida)
    static DateTime ultimaRapida = DateTime.MinValue;
    public static void SincronizarRapido() {
        if ((DateTime.UtcNow - ultimaRapida).TotalSeconds < 20) return;
        ultimaRapida = DateTime.UtcNow; Sincronizar(true);
    }
    // ---------------------------------------------------------------- sincronizar (cada 2 minutos o cuando se pide)
    public static void Sincronizar(bool ya = false) {
        if (!Disponible || !Conectado || sincronizando || (!ya && DateTime.UtcNow < proximaSync)) return;   // sin Client ID no se puede sincronizar: evita errores en el log
        sincronizando = true; proximaSync = DateTime.UtcNow.AddMinutes(2);
        ThreadPool.QueueUserWorkItem(_ => {
            try {
                var inv = CultureInfo.InvariantCulture;
                // Eventos de todos los calendarios visibles, desde 40 días atrás hasta un año adelante
                var evs = new List<GoogleCal.Evento>();
                string tMin = Uri.EscapeDataString(DateTime.UtcNow.AddDays(-40).ToString("yyyy-MM-ddTHH:mm:ssZ", inv)), tMax = Uri.EscapeDataString(DateTime.UtcNow.AddDays(365).ToString("yyyy-MM-ddTHH:mm:ssZ", inv));
                var cals = new List<string> { "primary" };
                try {
                    var lc = Get("https://www.googleapis.com/calendar/v3/users/me/calendarList?minAccessRole=reader");
                    if (lc.ContainsKey("items")) foreach (Dictionary<string, object> c in (System.Collections.ArrayList)lc["items"])
                        if (!(c.ContainsKey("selected") && !(bool)c["selected"]) && !(c.ContainsKey("primary") && (bool)c["primary"])) cals.Add(c["id"].ToString());
                } catch { }
                foreach (var cal in cals.Take(12)) {
                    try {
                        var r = Get("https://www.googleapis.com/calendar/v3/calendars/" + Uri.EscapeDataString(cal) + "/events?singleEvents=true&orderBy=startTime&maxResults=500&timeMin=" + tMin + "&timeMax=" + tMax);
                        if (!r.ContainsKey("items")) continue;
                        foreach (Dictionary<string, object> e in (System.Collections.ArrayList)r["items"]) {
                            if (!e.ContainsKey("start")) continue;
                            var s = (Dictionary<string, object>)e["start"]; DateTime d; bool todo = s.ContainsKey("date");
                            if (todo) d = DateTime.ParseExact(s["date"].ToString(), "yyyy-MM-dd", inv);
                            else if (s.ContainsKey("dateTime")) d = DateTime.Parse(s["dateTime"].ToString(), inv, DateTimeStyles.AdjustToUniversal).ToLocalTime();
                            else continue;
                            evs.Add(new GoogleCal.Evento { Inicio = d, TodoElDia = todo, Titulo = e.ContainsKey("summary") ? e["summary"].ToString() : Idioma.T("(sin título)") });
                        }
                    } catch (Exception ex) { if (cal == "primary") throw ex; }
                }
                Eventos = evs.OrderBy(x => x.Inicio).ToList();
                // Tareas pendientes de todas las listas
                var tareas = new List<Tarea>();
                var ll = Get("https://tasks.googleapis.com/tasks/v1/users/@me/lists?maxResults=20");
                if (ll.ContainsKey("items")) foreach (Dictionary<string, object> l in (System.Collections.ArrayList)ll["items"]) {
                    string lid = l["id"].ToString();
                    var tt = Get("https://tasks.googleapis.com/tasks/v1/lists/" + Uri.EscapeDataString(lid) + "/tasks?showCompleted=false&showHidden=false&maxResults=100");
                    if (!tt.ContainsKey("items")) continue;
                    foreach (Dictionary<string, object> t in (System.Collections.ArrayList)tt["items"]) {
                        string tit = t.ContainsKey("title") ? t["title"].ToString().Trim() : ""; if (tit == "") continue;
                        DateTime? due = null; if (t.ContainsKey("due")) { DateTime dd; if (DateTime.TryParse(t["due"].ToString(), inv, DateTimeStyles.AdjustToUniversal, out dd)) due = dd.Date; }
                        tareas.Add(new Tarea { Id = t["id"].ToString(), Titulo = tit, Lista = lid, Vence = due });
                    }
                }
                Tareas = tareas.OrderBy(x => x.Vence ?? DateTime.MaxValue).ToList();
                Error = "";
            } catch (Exception e) { Error = e.Message; proximaSync = DateTime.UtcNow.AddMinutes(1); Log.Error("google sync: " + e.Message); }
            finally { sincronizando = false; if (Cambio != null) try { Cambio(); } catch { } }
        });
    }

    // ---------------------------------------------------------------- crear y completar
    public static void CrearEvento(string titulo, DateTime inicio, int minutos, bool todoElDia, Action<string> listo) {
        ThreadPool.QueueUserWorkItem(_ => {
            try {
                var inv = CultureInfo.InvariantCulture; object ini, fin;
                if (todoElDia) { ini = new Dictionary<string, object> { { "date", inicio.ToString("yyyy-MM-dd", inv) } }; fin = new Dictionary<string, object> { { "date", inicio.AddDays(1).ToString("yyyy-MM-dd", inv) } }; }
                else {
                    ini = new Dictionary<string, object> { { "dateTime", inicio.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", inv) } };
                    fin = new Dictionary<string, object> { { "dateTime", inicio.AddMinutes(minutos).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", inv) } };
                }
                Json("POST", "https://www.googleapis.com/calendar/v3/calendars/primary/events", new Dictionary<string, object> { { "summary", titulo }, { "start", ini }, { "end", fin } });
                Sincronizar(true); listo(null);
            } catch (Exception e) { listo(e.Message); }
        });
    }
    public static void CrearTarea(string titulo, DateTime? vence, Action<string> listo) {
        ThreadPool.QueueUserWorkItem(_ => {
            try {
                var d = new Dictionary<string, object> { { "title", titulo } };
                if (vence.HasValue) d["due"] = vence.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00.000Z";
                Json("POST", "https://tasks.googleapis.com/tasks/v1/lists/@default/tasks", d);
                Sincronizar(true); listo(null);
            } catch (Exception e) { listo(e.Message); }
        });
    }
    public static void CompletarTarea(Tarea t) {
        // Se saca de la lista enseguida y se avisa a Google en segundo plano
        Tareas = Tareas.Where(x => x.Id != t.Id).ToList(); if (Cambio != null) Cambio();
        ThreadPool.QueueUserWorkItem(_ => {
            try { Json("PATCH", "https://tasks.googleapis.com/tasks/v1/lists/" + Uri.EscapeDataString(t.Lista) + "/tasks/" + Uri.EscapeDataString(t.Id), new Dictionary<string, object> { { "status", "completed" } }); }
            catch (Exception e) { Error = e.Message; Sincronizar(true); }
        });
    }
}
