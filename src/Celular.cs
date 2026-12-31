// Radar PC — enviar archivos y textos al celular por el Wi-Fi de casa, escaneando un QR. No pasa por internet ni hay que instalar nada.
//  - La PC sirve una página chica que solo se abre con la dirección del QR (lleva un código al azar).
//  - Mientras esa página está abierta en el celular, lo que se manda aparece solo, sin escanear de nuevo.
//  - Se apaga sola a los 30 minutos sin uso.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public static class Celular {
    sealed class Cosa { public string Id, Texto, Ruta, Nombre; public long Tam; public bool Temporal, Bajado; }
    public static Action Cambio;
    static readonly object bloqueo = new object(); static readonly List<Cosa> cosas = new List<Cosa>(); static int version;
    static TcpListener servidor; static volatile bool corriendo; static int puerto; static string codigo; static System.Threading.Timer reloj;
    static DateTime visto = DateTime.MinValue, uso = DateTime.MinValue;
    // Lo que se muestra en el renglón de Bandeja
    public static string Estado = ""; public static bool Bajando, Bien; public static float Progreso; public static DateTime Hasta = DateTime.MinValue;
    public static bool MostrarEstado { get { return Bajando || DateTime.UtcNow < Hasta; } }
    public static bool Conectado { get { return corriendo && (DateTime.UtcNow - visto).TotalSeconds < 6; } }
    public static bool HayAlgo { get { lock (bloqueo) return cosas.Count > 0; } }
    public static string Resumen { get { lock (bloqueo) { if (cosas.Count == 0) return ""; var u = cosas[cosas.Count - 1]; string s = u.Texto != null ? Idioma.T("Texto") + ": " + u.Texto.Replace("\r", "").Replace("\n", " ") : u.Nombre; return s.Length > 60 ? s.Substring(0, 60).TrimEnd() + "…" : s; } } }
    static void Avisar() { var c = Cambio; if (c != null) try { c(); } catch { } }
    static void Di(string s, bool bien, int seg) { Estado = s; Bien = bien; Hasta = DateTime.UtcNow.AddSeconds(seg); }

    public static bool Mandar(Config cfg, string texto) { texto = (texto ?? "").Trim(); return texto != "" && Sumar(cfg, new[] { new Cosa { Texto = texto } }); }
    public static bool Mandar(Config cfg, IEnumerable<KeyValuePair<string, string>> archivos, bool temporal) { return Sumar(cfg, archivos.Where(a => File.Exists(a.Key)).Select(a => new Cosa { Ruta = a.Key, Nombre = a.Value, Tam = new FileInfo(a.Key).Length, Temporal = temporal }).ToArray()); }
    // Lo que haya en el portapapeles: archivos, una imagen o texto
    public static bool MandarCopiado(Config cfg) {
        try {
            if (Clipboard.ContainsFileDropList()) return Mandar(cfg, Clipboard.GetFileDropList().Cast<string>().Select(r => new KeyValuePair<string, string>(r, Path.GetFileName(r))).ToArray(), false);
            if (Clipboard.ContainsImage()) {
                string n = "Imagen " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".png", r = Path.Combine(Path.GetTempPath(), "RadarPC-" + Guid.NewGuid().ToString("N") + ".png");
                using (var im = Clipboard.GetImage()) { if (im == null) return false; im.Save(r, System.Drawing.Imaging.ImageFormat.Png); } return Mandar(cfg, new[] { new KeyValuePair<string, string>(r, n) }, true);
            }
            if (Clipboard.ContainsText()) return Mandar(cfg, Clipboard.GetText());
        } catch (Exception e) { Log.Error("celular copiado: " + e.Message); }
        return false;
    }
    static bool Sumar(Config cfg, Cosa[] l) {
        if (l.Length == 0 || !Encender(cfg)) return false;
        lock (bloqueo) { foreach (var c in l) { c.Id = Azar(8); cosas.Add(c); } while (cosas.Count > 40) { Tirar(cosas[0]); cosas.RemoveAt(0); } version++; uso = DateTime.UtcNow; }
        if (Conectado) Di(Idioma.T("Ya está en tu celular"), true, 4); Avisar(); return true;
    }
    static void Tirar(Cosa c) { if (c.Temporal) try { File.Delete(c.Ruta); } catch { } }
    static string Azar(int n) { const string L = "abcdefghjkmnpqrstuvwxyz23456789AB"; var b = new byte[n]; using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(b); return new string(b.Select(x => L[x & 31]).ToArray()); }

    // ---- Servidor
    public static bool Encender(Config cfg) {
        lock (bloqueo) {
            uso = DateTime.UtcNow; if (corriendo) return true;
            // Siempre la misma dirección: si la página quedó abierta en el celular, se vuelve a conectar sola
            codigo = cfg.S("celular_codigo"); puerto = cfg.Has("celular_puerto") ? cfg.I("celular_puerto") : 0;
            if (codigo.Length < 12) { codigo = Azar(12); puerto = 0; }
            foreach (int p in new[] { puerto, 0 }) try { var s = new TcpListener(IPAddress.Any, p); s.Start(); servidor = s; break; } catch (Exception e) { Log.Error("celular puerto " + p + ": " + e.Message); }
            if (servidor == null) return false; int real = ((IPEndPoint)servidor.LocalEndpoint).Port;
            if (real != puerto || cfg.S("celular_codigo") != codigo) { puerto = real; cfg.SetVarios(new Dictionary<string, object> { { "celular_codigo", codigo }, { "celular_puerto", puerto } }); }
            corriendo = true; var sv = servidor; new Thread(() => Bucle(sv)) { IsBackground = true, Name = "Celular" }.Start();
            if (reloj == null) reloj = new System.Threading.Timer(_ => { if (corriendo && !Conectado && !Bajando && (DateTime.UtcNow - uso).TotalMinutes > 30) Apagar(); }, null, 60000, 60000);
            return true;
        }
    }
    public static void Apagar() {
        lock (bloqueo) { corriendo = false; try { if (servidor != null) servidor.Stop(); } catch { } servidor = null; foreach (var c in cosas) Tirar(c); cosas.Clear(); version++; } Avisar();
    }
    public static string Url { get { return corriendo ? "http://" + Ip() + ":" + puerto + "/" + codigo + "/" : null; } }
    static string ipVieja; static DateTime ipLeida = DateTime.MinValue;
    static string Ip() { if (ipVieja == null || (DateTime.UtcNow - ipLeida).TotalSeconds > 10) { ipVieja = Buscar(); ipLeida = DateTime.UtcNow; } return ipVieja; }
    // La dirección de la PC en la red de casa: se prefiere la placa con salida a internet y se evitan las redes virtuales y las VPN
    static string Buscar() {
        try {
            var l = new List<KeyValuePair<int, string>>();
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                var ip = n.GetIPProperties(); bool sale = ip.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)); string d = (n.Description + " " + n.Name).ToLowerInvariant();
                int pt = (sale ? 10 : 0) + (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet ? 3 : 0) - (new[] { "virtual", "vmware", "hyper-v", "vethernet", "vpn", "tap-", "wireguard", "tailscale", "zerotier", "bluetooth" }.Any(d.Contains) ? 9 : 0);
                foreach (var a in ip.UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork) { string s = a.Address.ToString(); if (s.StartsWith("169.254.")) continue; l.Add(new KeyValuePair<int, string>(pt + (s.StartsWith("192.168.") ? 2 : 0), s)); }
            }
            if (l.Count > 0) return l.OrderByDescending(x => x.Key).First().Value;
        } catch (Exception e) { Log.Error("celular ip: " + e.Message); }
        return "127.0.0.1";
    }
    static void Bucle(TcpListener sv) { while (corriendo) { TcpClient c; try { c = sv.AcceptTcpClient(); } catch { break; } ThreadPool.QueueUserWorkItem(_ => { try { using (c) Atender(c); } catch { } }); } }
    static void Atender(TcpClient c) {
        c.ReceiveTimeout = 8000; c.SendTimeout = 60000; c.NoDelay = true;
        using (var ns = c.GetStream()) {
            var buf = new byte[16384]; int n = 0; string ped = ""; while (n < buf.Length) { int k = ns.Read(buf, n, buf.Length - n); if (k <= 0) return; n += k; ped = Encoding.ASCII.GetString(buf, 0, n); if (ped.Contains("\r\n\r\n")) break; }
            var ren = ped.Split(new[] { "\r\n" }, StringSplitOptions.None); var pa = ren[0].Split(' '); if (pa.Length < 2) return; bool cab = pa[0] == "HEAD"; if (!cab && pa[0] != "GET") { Responder(ns, "405 Method Not Allowed", "text/plain", "", false); return; }
            string ru = pa[1], q = ""; int i = ru.IndexOf('?'); if (i >= 0) { q = ru.Substring(i + 1); ru = ru.Substring(0, i); } string pre = "/" + codigo; if (ru == pre) { var r = Encoding.ASCII.GetBytes("HTTP/1.1 302 Found\r\nLocation: " + pre + "/\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"); ns.Write(r, 0, r.Length); return; }
            if (!ru.StartsWith(pre + "/")) { Responder(ns, "404 Not Found", "text/plain; charset=utf-8", Idioma.T("Escaneá de nuevo el código en Radar PC."), cab); return; }   // sin el código del QR no se ve nada
            ru = ru.Substring(pre.Length + 1); uso = DateTime.UtcNow;
            if (ru == "") { Responder(ns, "200 OK", "text/html; charset=utf-8", Pagina(), cab); return; }
            if (ru == "lista") { bool antes = Conectado; visto = DateTime.UtcNow; if (!antes) Avisar(); Responder(ns, "200 OK", "application/json; charset=utf-8", Lista(), cab); return; }
            if (ru.StartsWith("f/") || ru.StartsWith("v/")) { Cosa a; lock (bloqueo) a = cosas.FirstOrDefault(x => x.Id == ru.Substring(2) && x.Ruta != null); if (a != null && File.Exists(a.Ruta)) { visto = DateTime.UtcNow; string rg = ren.FirstOrDefault(x => x.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)); Archivo(ns, a, ru[0] == 'v', rg, cab); return; } }
            Responder(ns, "404 Not Found", "text/plain; charset=utf-8", Idioma.T("Ese archivo ya no está."), cab);
        }
    }
    const string FIJAS = "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n";
    static void Responder(NetworkStream ns, string est, string tipo, string s, bool cab) { var c = Encoding.UTF8.GetBytes(s); var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + est + "\r\nContent-Type: " + tipo + "\r\nContent-Length: " + c.Length + "\r\n" + FIJAS + "\r\n"); ns.Write(h, 0, h.Length); if (!cab) ns.Write(c, 0, c.Length); }
    static string Tipo(string n) { switch (Path.GetExtension(n).ToLowerInvariant()) { case ".jpg": case ".jpeg": return "image/jpeg"; case ".png": return "image/png"; case ".gif": return "image/gif"; case ".webp": return "image/webp"; case ".mp4": return "video/mp4"; case ".mp3": return "audio/mpeg"; case ".pdf": return "application/pdf"; default: return "application/octet-stream"; } }
    static void Archivo(NetworkStream ns, Cosa a, bool ver, string rango, bool cab) {
        using (var f = new FileStream(a.Ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
            long tot = f.Length, de = 0, ha = tot - 1; bool parte = false;
            if (rango != null) { var m = System.Text.RegularExpressions.Regex.Match(rango, @"bytes=(\d*)-(\d*)"); if (m.Success && (m.Groups[1].Value != "" || m.Groups[2].Value != "")) { if (m.Groups[1].Value == "") de = Math.Max(0, tot - long.Parse(m.Groups[2].Value)); else { de = long.Parse(m.Groups[1].Value); if (m.Groups[2].Value != "") ha = Math.Min(ha, long.Parse(m.Groups[2].Value)); } parte = true; if (de > ha) { Responder(ns, "416 Range Not Satisfiable", "text/plain", "", cab); return; } } }
            string plano = new string(a.Nombre.Select(x => x < 32 || x > 126 || x == '"' || x == '\\' ? '_' : x).ToArray());
            var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + (parte ? "206 Partial Content" : "200 OK") + "\r\nContent-Type: " + Tipo(a.Nombre) + "\r\nContent-Length: " + (ha - de + 1) + "\r\nAccept-Ranges: bytes\r\n" + (parte ? "Content-Range: bytes " + de + "-" + ha + "/" + tot + "\r\n" : "") + "Content-Disposition: " + (ver ? "inline" : "attachment") + "; filename=\"" + plano + "\"; filename*=UTF-8''" + Uri.EscapeDataString(a.Nombre) + "\r\n" + FIJAS + "\r\n");
            ns.Write(h, 0, h.Length); if (cab) return; f.Position = de; long falta = ha - de + 1; var b = new byte[131072]; int n; var ult = DateTime.MinValue; bool ok = false;
            try {
                while (falta > 0 && (n = f.Read(b, 0, (int)Math.Min(b.Length, falta))) > 0) {
                    ns.Write(b, 0, n); falta -= n; uso = visto = DateTime.UtcNow;
                    if (!ver && (DateTime.UtcNow - ult).TotalMilliseconds > 150) { ult = DateTime.UtcNow; Bajando = true; Estado = a.Nombre; Progreso = tot > 0 ? (tot - falta - (tot - 1 - ha)) / (float)tot : 1; Avisar(); }
                }
                ok = falta <= 0;
            } finally { if (!ver) { Bajando = false; if (ok && ha == tot - 1) { a.Bajado = true; Di(a.Nombre + " " + Idioma.T("llegó a tu celular"), true, 4); } Avisar(); } }
        }
    }
    static string Lista() {
        lock (bloqueo) return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Dictionary<string, object> { { "v", version }, { "l", cosas.Select(c => (object)new Dictionary<string, object> { { "id", c.Id }, { "t", c.Texto }, { "n", c.Nombre }, { "s", c.Ruta == null ? "" : Tamano(c.Tam) }, { "i", c.Ruta != null && Tipo(c.Nombre).StartsWith("image/") && c.Tam < 25000000 } }).Reverse().ToArray() } });
    }
    static string Tamano(long b) { return b < 1024 ? b + " B" : b < 1048576 ? b / 1024 + " KB" : b < 1073741824 ? (b / 1048576.0).ToString("0.0") + " MB" : (b / 1073741824.0).ToString("0.00") + " GB"; }
    static string Js(string es) { return new JavaScriptSerializer().Serialize(Idioma.T(es)); }
    static string Pagina() {
        return "<!doctype html><html lang=" + (Idioma.Ingles ? "en" : "es") + "><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><meta name=robots content=noindex><meta name=theme-color content='#4b6f9f'><title>Radar PC</title><style>" +
        "*{box-sizing:border-box}body{margin:0;min-height:100vh;font:17px/1.4 system-ui,sans-serif;color:#fff;background:linear-gradient(#4b6f9f,#7f7f9c 45%,#2d333e 45.1%,#20242c) no-repeat #20242c;background-size:100% 340px;padding:28px 18px 40px}main{max-width:560px;margin:auto}h1{font-size:26px;margin:0}#e{margin:4px 0 22px;opacity:.9}" +
        ".c{background:#2b303a;border-radius:20px;padding:16px;margin:0 0 14px;box-shadow:0 8px 24px #0004}.c p{margin:0 0 14px;white-space:pre-wrap;overflow-wrap:anywhere;user-select:text;-webkit-user-select:text}.c b{display:block;overflow-wrap:anywhere}.c small{color:#b8c0ce}.c img{width:100%;max-height:60vh;object-fit:contain;border-radius:12px;margin-bottom:12px;background:#1c2027}" +
        ".b{display:block;width:100%;margin-top:12px;border:0;border-radius:14px;padding:14px;font:600 17px system-ui,sans-serif;text-align:center;text-decoration:none;background:#ffc24a;color:#1d1208}.b.o{background:#434a58;color:#fff}.b:focus-visible{outline:3px solid #fff}</style></head><body><main><h1>Radar PC</h1><div id=e role=status></div><div id=l></div></main><script>" +
        "const T={ok:" + Js("Conectado. Lo que mandes desde la PC aparece acá.") + ",no:" + Js("La PC no responde. Fijate que Radar PC esté abierto y que estés en el mismo Wi-Fi.") + ",co:" + Js("Copiar") + ",ya:" + Js("Copiado") + ",ba:" + Js("Descargar") + ",ab:" + Js("Abrir enlace") + ",im:" + Js("También podés mantener apretada la foto para guardarla.") + "};let v=-1,f=0;const $=i=>document.getElementById(i),E=(t,c,x)=>{const e=document.createElement(t);if(c)e.className=c;if(x!=null)e.textContent=x;return e};" +
        "function copiar(t,b){const a=E('textarea');a.value=t;a.style.cssText='position:fixed;top:0;opacity:0';document.body.append(a);a.focus();a.select();a.setSelectionRange(0,t.length);let k=0;try{k=document.execCommand('copy')}catch(x){}a.remove();if(!k&&navigator.clipboard)navigator.clipboard.writeText(t);b.textContent=T.ya;setTimeout(()=>b.textContent=T.co,1500)}" +
        "function pinta(l){const n=l.map(x=>{const c=E('section','c');if(x.t!=null){c.append(E('p','',x.t));const b=E('button','b',T.co);b.onclick=()=>copiar(x.t,b);c.append(b);const u=x.t.match(/https?:\\/\\/\\S+/);if(u){const a=E('a','b o',T.ab);a.href=u[0];a.target='_blank';a.rel='noreferrer noopener';c.append(a)}}else{if(x.i){const g=E('img');g.src='v/'+x.id;g.alt=x.n;c.append(g)}c.append(E('b','',x.n),E('small','',x.s+(x.i?'. '+T.im:'')));const a=E('a','b',T.ba);a.href='f/'+x.id;a.setAttribute('download',x.n);c.append(a)}return c});$('l').replaceChildren(...n)}" +
        "async function mira(){try{const r=await fetch('lista',{cache:'no-store'}),d=await r.json();f=0;$('e').textContent=T.ok;if(d.v!==v){v=d.v;pinta(d.l)}}catch(x){if(++f>2)$('e').textContent=T.no}}setInterval(()=>{if(!document.hidden)mira()},1500);document.addEventListener('visibilitychange',()=>{if(!document.hidden)mira()});mira()</script></body></html>";
    }
}
