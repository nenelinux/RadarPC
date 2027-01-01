// Radar PC — notas y recordatorios iguales en todas tus PC, a través de tu propio Google Drive (sin instalar nada).
// Pide un solo permiso: una carpeta privada de Radar PC dentro de tu Drive. No puede ver ninguno de tus archivos.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public static class Sincro {
    const string ID = "876409981479-4tqvmmqvk7dg81876h7eba9tccsmsaoo.apps.googleusercontent.com", PERMISO = "https://www.googleapis.com/auth/drive.appdata", ARCHIVO = "radarpc-sync.json";
    public static Func<Config> Cfg; public static Control Ventana; public static Func<bool> Ocupado; public static Action Cambio;   // Cambio: hay algo nuevo para mostrar
    public static string Estado = ""; public static bool Error, Conectando; public static DateTime Ultima = DateTime.MinValue;
    static DateTime proximo = DateTime.UtcNow.AddSeconds(20), pasaporteVence = DateTime.MinValue; static string pasaporte, vistoMd5, vistoTexto; static int fallas; static volatile bool trabajando; static TcpListener puerta; static int pedido;

    // La clave de la app no está en el código publicado: Compilar.bat la agrega desde privado\. Sirve el archivo .json que se baja de Google o el texto solo
    static string clave; static string Clave {
        get {
            if (clave != null) return clave; clave = "";
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("clave-google")) if (s != null) using (var r = new StreamReader(s, Encoding.UTF8)) { string t = r.ReadToEnd().Trim(); var m = System.Text.RegularExpressions.Regex.Match(t, "\"client_secret\"\\s*:\\s*\"([^\"]+)\""); clave = m.Success ? m.Groups[1].Value : t.StartsWith("{") ? "" : t.Trim('"', ' '); } } catch { }
            return clave;
        }
    }
    public static bool Disponible { get { return Clave != ""; } }
    public static bool Conectado { get { return Cfg != null && Cfg().S("sync_token") != ""; } }
    public static void Toco() { if (Conectado) { var p = DateTime.UtcNow.AddSeconds(6); if (fallas == 0) proximo = p; } }
    public static void Ya() { fallas = 0; proximo = DateTime.MinValue; }
    static void Decir(string s, bool error) { Estado = s; Error = error; if (Cambio != null) EnPantalla(Cambio); }
    static void EnPantalla(Action a) { try { if (Ventana != null && Ventana.IsHandleCreated) Ventana.Invoke(a); } catch (ObjectDisposedException) { } catch (InvalidOperationException) { } }

    // ---------------- Conectar: se abre tu navegador, aceptás ahí y Google le avisa a esta PC
    public static void Conectar() {
        if (!Disponible) return; int n = ++pedido; try { if (puerta != null) puerta.Stop(); } catch { }
        var p = new TcpListener(IPAddress.Loopback, 0); p.Start(); puerta = p; Conectando = true; Decir(Idioma.T("Terminá de conectar en tu navegador…"), false);
        string vuelta = "http://127.0.0.1:" + ((IPEndPoint)p.LocalEndpoint).Port, prueba = Azar(48), marca = Azar(24); string reto; using (var h = SHA256.Create()) reto = Url64(h.ComputeHash(Encoding.ASCII.GetBytes(prueba)));
        string dir = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline&prompt=consent&code_challenge_method=S256&client_id=" + E(ID) + "&redirect_uri=" + E(vuelta) + "&scope=" + E(PERMISO) + "&state=" + marca + "&code_challenge=" + reto;
        new Thread(() => {
            try {
                string cod = Esperar(p, marca, n); if (n != pedido) return; if (cod == null) { Fin(n, Idioma.T("No se conectó. Probá de nuevo."), true); return; }
                var r = Pedir("https://oauth2.googleapis.com/token", "POST", null, Form("code", cod, "client_id", ID, "client_secret", Clave, "redirect_uri", vuelta, "grant_type", "authorization_code", "code_verifier", prueba), "application/x-www-form-urlencoded");
                var d = Json(r); string re = S(d, "refresh_token"); if (re == "" || !S(d, "scope").Contains(PERMISO)) { Fin(n, Idioma.T("Faltó darle permiso a Radar PC. Probá de nuevo y dejá tildado el permiso de Google Drive."), true); return; }
                pasaporte = S(d, "access_token"); pasaporteVence = DateTime.UtcNow.AddSeconds(3000); string correo = "";
                try { object u; if (Json(Pedir("https://www.googleapis.com/drive/v3/about?fields=user(emailAddress)", "GET", pasaporte, null, null)).TryGetValue("user", out u)) correo = S(u as Dictionary<string, object>, "emailAddress"); } catch { }
                EnPantalla(() => Cfg().SetVarios(new Dictionary<string, object> { { "sync_token", Secretos.Proteger(re) }, { "sync_correo", correo }, { "sync_base", new object[0] }, { "sync_subido", new object[0] } }));
                vistoMd5 = vistoTexto = null; Fin(n, Idioma.T("Sincronizando…"), false); Ya();
            } catch (Exception ex) { Log.Error("conectar google: " + ex.Message); Fin(n, Idioma.T("No se conectó. Probá de nuevo."), true); }
        }) { IsBackground = true }.Start();
        try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }); } catch (Exception ex) { Log.Error("navegador: " + ex.Message); Cancelar(); }
    }
    public static void Cancelar() { pedido++; Conectando = false; try { if (puerta != null) puerta.Stop(); } catch { } Decir("", false); }
    static void Fin(int n, string s, bool error) { if (n != pedido) return; Conectando = false; Decir(s, error); }
    // Cada conexión se atiende aparte: el navegador abre algunas de más y no mandan nada. Después del permiso se sigue contestando unos segundos, por si recarga la página.
    static string Esperar(TcpListener p, string marca, int n) {
        var limite = DateTime.UtcNow.AddMinutes(5); string cod = null; bool no = false; var listo = new ManualResetEvent(false);
        new Thread(() => {
            try {
                while (DateTime.UtcNow < limite && n == pedido) {
                    if (!p.Pending()) { Thread.Sleep(60); continue; } var c = p.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(x => { try { string r; int q = Atender(c, marca, out r); if (q == 1 && cod == null) { cod = r; limite = DateTime.UtcNow.AddSeconds(12); listo.Set(); } else if (q == 2 && cod == null) { no = true; limite = DateTime.UtcNow.AddSeconds(5); listo.Set(); } } catch { } });
                }
            } catch { } finally { try { p.Stop(); } catch { } listo.Set(); }
        }) { IsBackground = true }.Start();
        listo.WaitOne(); return no ? null : cod;
    }
    // 1: vino el permiso. 2: la persona dijo que no. 0: otra cosa
    static int Atender(TcpClient c, string marca, out string cod) {
        cod = null;
        using (c) {
            c.ReceiveTimeout = 5000; c.SendTimeout = 5000; c.NoDelay = true; var s = c.GetStream(); var b = new byte[4096]; var t = new StringBuilder();
            // Hay que leer el pedido entero antes de contestar: si queda algo sin leer, Windows corta la conexión y el navegador muestra un error aunque haya salido bien
            try { int k; while (t.Length < 65536 && t.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0 && (k = s.Read(b, 0, b.Length)) > 0) t.Append(Encoding.ASCII.GetString(b, 0, k)); } catch (IOException) { return 0; } if (t.Length == 0) return 0;
            var q = new Dictionary<string, string>(); var pa = t.ToString().Split('\r')[0].Split(' '); int i = pa.Length > 1 ? pa[1].IndexOf('?') : -1; if (i >= 0) foreach (var x in pa[1].Substring(i + 1).Split('&')) { int j = x.IndexOf('='); if (j > 0) q[x.Substring(0, j)] = Uri.UnescapeDataString(x.Substring(j + 1).Replace('+', ' ')); }
            bool mia = q.ContainsKey("state") && q["state"] == marca, bien = mia && q.ContainsKey("code"); if (bien) cod = q["code"];
            string m = !mia ? "Radar PC" : Idioma.T(bien ? "Listo. Ya podés cerrar esta pestaña y volver a Radar PC." : "No se conectó. Probá de nuevo.");
            // La dirección trae un código de un solo uso: se borra de la barra del navegador
            var cu = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>Radar PC</title><body style=\"margin:0;height:100vh;display:grid;place-items:center;background:#000;color:#fff;font:600 22px 'Segoe UI',sans-serif\"><p>" + m + "</p><script>history.replaceState(null,'','/')</script>");
            var ca = Encoding.ASCII.GetBytes("HTTP/1.1 " + (mia ? "200 OK" : "404 Not Found") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + cu.Length + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            try { s.Write(ca, 0, ca.Length); s.Write(cu, 0, cu.Length); s.Flush(); c.Client.Shutdown(SocketShutdown.Send); c.ReceiveTimeout = 1000; while (s.Read(b, 0, b.Length) > 0) { } } catch (IOException) { } catch (SocketException) { }
            return bien ? 1 : mia ? 2 : 0;
        }
    }
    // Deja las notas donde están, en esta PC y en Drive: solo corta la conexión
    public static void Desconectar() {
        string t = Secretos.Desproteger(Cfg().S("sync_token")); Olvidar(); Decir("", false);
        if (t != "") ThreadPool.QueueUserWorkItem(x => { try { Pedir("https://oauth2.googleapis.com/revoke", "POST", null, Form("token", t), "application/x-www-form-urlencoded"); } catch { } });
    }
    static void Olvidar() { pasaporte = null; vistoMd5 = vistoTexto = null; fallas = 0; Ultima = DateTime.MinValue; Cfg().SetVarios(new Dictionary<string, object> { { "sync_token", "" }, { "sync_correo", "" }, { "sync_base", new object[0] }, { "sync_subido", new object[0] } }); }

    // ---------------- Cada vuelta: leer lo de Drive, juntarlo con lo de esta PC y guardar el resultado en los dos lados
    public static void Tick() {
        if (trabajando || Conectando || DateTime.UtcNow < proximo || !Conectado || !Disponible) return; trabajando = true; proximo = DateTime.UtcNow.AddSeconds(60); string tk = Secretos.Desproteger(Cfg().S("sync_token"));
        ThreadPool.QueueUserWorkItem(x => {
            try { Vuelta(tk); } catch (Fusion.Nueva) { proximo = DateTime.UtcNow.AddMinutes(15); Decir(Idioma.T("Tu otra PC tiene una versión más nueva. Actualizá Radar PC en esta para seguir sincronizando."), true); }
            catch (Permiso) { EnPantalla(Olvidar); Decir(Idioma.T("Google pide que te conectes de nuevo."), true); }
            catch (Exception ex) { fallas++; proximo = DateTime.UtcNow.AddSeconds(Math.Min(900, 30 * Math.Pow(2, Math.Min(5, fallas - 1)))); if (fallas == 1) Log.Error("sincronizar: " + ex.Message); Decir(Idioma.T("No pude llegar a Google Drive. Vuelvo a probar solo."), true); }
            finally { trabajando = false; }
        });
    }
    class Permiso : Exception { }
    static void Vuelta(string tk) {
        if (pasaporte == null || DateTime.UtcNow > pasaporteVence) {
            try { var d = Json(Pedir("https://oauth2.googleapis.com/token", "POST", null, Form("refresh_token", tk, "client_id", ID, "client_secret", Clave, "grant_type", "refresh_token"), "application/x-www-form-urlencoded")); pasaporte = S(d, "access_token"); pasaporteVence = DateTime.UtcNow.AddSeconds(3000); }
            catch (Http h) { if (h.Cuerpo.Contains("invalid_grant")) throw new Permiso(); throw; }
        }
        try { Vuelta2(); } catch (Http h) { if (h.Codigo == 401) pasaporte = null; throw; }
    }
    static void Vuelta2() {
        const string API = "https://www.googleapis.com/drive/v3/files"; object o; var fs = new List<Dictionary<string, object>>();
        if (Json(Pedir(API + "?spaces=appDataFolder&orderBy=createdTime&fields=files(id,md5Checksum)&q=" + E("name='" + ARCHIVO + "' and trashed=false"), "GET", pasaporte, null, null)).TryGetValue("files", out o) && o is IList) foreach (var x in (IList)o) fs.Add((Dictionary<string, object>)x);
        string id = fs.Count > 0 ? S(fs[0], "id") : null, md = fs.Count > 0 ? S(fs[0], "md5Checksum") : "", remoto = "";
        if (id != null) { if (md != "" && md == vistoMd5) remoto = vistoTexto; else { remoto = Pedir(API + "/" + id + "?alt=media", "GET", pasaporte, null, null); vistoMd5 = md; vistoTexto = remoto; } }
        // Si las dos PC crearon el archivo a la vez, se juntan en el primero
        var otros = fs.Skip(1).Select(x => S(x, "id")).ToList(); var nada = new Dictionary<string, long>(); var suyo = Fusion.DeTexto(remoto); foreach (var k in otros) suyo = Fusion.Juntar(suyo, Fusion.DeTexto(Pedir(API + "/" + k + "?alt=media", "GET", pasaporte, null, null)), nada, nada, DateTime.UtcNow.Ticks);
        string nuevo = null; bool cambio = false, sigue = true; Exception mal = null;
        EnPantalla(() => {
            try {
                if (!Conectado) { sigue = false; return; } if (Ocupado != null && Ocupado()) return; var cfg = Cfg(); bool recs = cfg.B("sync_recordatorios"); var mio = Fusion.DeEstaPC(cfg); if (!recs) mio.Recs.Clear(); string antes = mio.Texto();
                var f = Fusion.Juntar(mio, suyo, Fusion.Base(cfg, "sync_base"), Fusion.Base(cfg, "sync_subido"), DateTime.UtcNow.Ticks); nuevo = f.Texto(); if (!recs) { var f2 = Fusion.DeTexto(nuevo); f2.Recs.Clear(); cambio = f2.Texto() != antes; } else cambio = nuevo != antes; if (cambio) f.Aplicar(cfg, recs);
                // Lo que ya se leyó de Drive es el punto de partida; lo que se está por subir se anota aparte hasta confirmarlo
                if (nuevo == remoto && otros.Count == 0) { if (!cfg.Lista("sync_base").SequenceEqual(f.ComoBase().Select(x => (string)x)) || cfg.Lista("sync_subido").Count > 0) cfg.SetVarios(new Dictionary<string, object> { { "sync_base", f.ComoBase() }, { "sync_subido", new object[0] } }); }
                else cfg.SetVarios(new Dictionary<string, object> { { "sync_subido", f.ComoBase() } });
            } catch (Exception ex) { mal = ex; }
        });
        if (mal != null) throw mal; if (!sigue) return; if (nuevo == null) { proximo = DateTime.UtcNow.AddSeconds(8); return; }   // se está escribiendo una nota: se espera
        if (nuevo != remoto || otros.Count > 0) {
            var datos = Encoding.UTF8.GetBytes(nuevo);
            if (id != null) Pedir("https://www.googleapis.com/upload/drive/v3/files/" + id + "?uploadType=media", "PATCH", pasaporte, datos, "application/json; charset=UTF-8");
            else { string c = "radar" + Azar(12); var a = Encoding.UTF8.GetBytes("--" + c + "\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n{\"name\":\"" + ARCHIVO + "\",\"parents\":[\"appDataFolder\"]}\r\n--" + c + "\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n"); Pedir("https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart", "POST", pasaporte, a.Concat(datos).Concat(Encoding.ASCII.GetBytes("\r\n--" + c + "--")).ToArray(), "multipart/related; boundary=" + c); }
            foreach (var k in otros) Pedir(API + "/" + k, "DELETE", pasaporte, null, null);
            proximo = DateTime.UtcNow.AddSeconds(5);   // se vuelve a leer enseguida: así se nota si la otra PC escribió justo al mismo tiempo
        }
        fallas = 0; Ultima = DateTime.Now; Decir("", false);
    }

    // ---------------- Internet
    class Http : Exception { public int Codigo; public string Cuerpo; public Http(int c, string s) : base("HTTP " + c + " " + (s.Length > 200 ? s.Substring(0, 200) : s).Replace("\n", " ")) { Codigo = c; Cuerpo = s; } }
    static string Pedir(string url, string metodo, string tok, byte[] datos, string tipo) {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(url); r.Method = metodo; r.Timeout = r.ReadWriteTimeout = 25000; r.UserAgent = "RadarPC"; if (tok != null) r.Headers["Authorization"] = "Bearer " + tok;
        try {
            if (datos != null) { r.ContentType = tipo; r.ContentLength = datos.Length; using (var s = r.GetRequestStream()) s.Write(datos, 0, datos.Length); }
            using (var w = r.GetResponse()) using (var l = new StreamReader(w.GetResponseStream(), Encoding.UTF8)) return l.ReadToEnd();
        } catch (WebException ex) { var w = ex.Response as HttpWebResponse; if (w == null) throw; using (w) using (var l = new StreamReader(w.GetResponseStream(), Encoding.UTF8)) throw new Http((int)w.StatusCode, l.ReadToEnd()); }
    }
    static byte[] Form(params string[] p) { var l = new List<string>(); for (int i = 0; i < p.Length; i += 2) l.Add(p[i] + "=" + E(p[i + 1])); return Encoding.ASCII.GetBytes(string.Join("&", l)); }
    static string E(string s) { return Uri.EscapeDataString(s); }
    static Dictionary<string, object> Json(string s) { return new JavaScriptSerializer { MaxJsonLength = 50000000 }.DeserializeObject(s) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
    static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? Convert.ToString(o) : ""; }
    static string Url64(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
    static string Azar(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return Url64(b); }
}
