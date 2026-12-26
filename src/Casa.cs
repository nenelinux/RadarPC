// Radar PC — Casa: luces WiZ (por la red local) y dispositivos Smart Life / Tuya (por la nube de Tuya)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

public class Dispositivo {
    public string Id, Nombre, Origen, Tipo = "luz", Ip;   // Origen: "wiz" o "tuya"; Tipo: "luz" o "enchufe"
    public bool Encendido, EnLinea = true, Rgb = true;
    public List<string> Miembros;                        // solo grupos
    public string AlPrender = "";                        // grupos: "" = como estaba; "frio" / "neutro" / "calido" = al 100% en ese blanco
    public int Brillo = -1;                              // 0-100, -1 = no tiene brillo
    public Color? Color;
    public string CodSwitch, CodBrillo, CodColor; public int BrilloMin = 10, BrilloMax = 1000;   // solo Tuya
}

public static class Casa {
    public static Action Cambio;
    public static Config Cfg;
    static readonly object bloqueo = new object();
    static List<Dispositivo> lista = new List<Dispositivo>();
    // Grupos primero (ej. "Sala" = Sala 1 + Sala 2), después cada dispositivo
    public static List<Dispositivo> Lista { get { List<Dispositivo> l; lock (bloqueo) l = lista.ToList(); var gr = Grupos(l); gr.AddRange(l); return gr; } }
    public static List<Dispositivo> Solos { get { lock (bloqueo) return lista.ToList(); } }
    // ---- grupos: config "casa_grupos" = líneas "id|nombre|id1,id2,…"
    public static List<string[]> GruposCfg() {
        var r = new List<string[]>();
        if (Cfg == null) return r;
        foreach (var l in (Cfg.S("casa_grupos") ?? "").Split('\n')) { var p = l.Split('|'); if (p.Length == 3) p = new[] { p[0], p[1], p[2], "" }; if (p.Length == 4) r.Add(p); }
        return r;
    }
    static List<Dispositivo> Grupos(List<Dispositivo> todos) {
        var res = new List<Dispositivo>();
        foreach (var g in GruposCfg()) {
            var ids = g[2].Split(',').Where(z => z != "").ToList();
            var m = todos.Where(d => ids.Contains(d.Id)).ToList();
            var d0 = new Dispositivo { Id = g[0], Nombre = g[1], Origen = "grupo", Tipo = "luz", Miembros = ids, AlPrender = g[3] };
            d0.EnLinea = m.Any(d => d.EnLinea);
            d0.Encendido = m.Any(d => d.Encendido && d.EnLinea);
            var conBrillo = m.Where(d => d.Brillo >= 0).ToList();
            d0.Brillo = conBrillo.Count > 0 ? (int)conBrillo.Average(d => d.Brillo) : -1;
            var prendida = m.FirstOrDefault(d => d.Encendido && d.Color.HasValue); d0.Color = prendida != null ? prendida.Color : null;
            d0.Rgb = m.Any(d => d.Rgb);
            if (m.All(d => d.Tipo == "enchufe") && m.Count > 0) d0.Tipo = "enchufe";
            res.Add(d0);
        }
        return res;
    }
    public static void GuardarGrupo(string id, string nombre, List<string> ids, string alPrender = null) {
        var viejo = GruposCfg().FirstOrDefault(g => g[0] == id);
        if (alPrender == null) alPrender = viejo != null ? viejo[3] : "frio";
        var l = GruposCfg().Where(g => g[0] != id).ToList();
        if (nombre != null) l.Add(new[] { id ?? ("grupo:" + Guid.NewGuid().ToString("N").Substring(0, 8)), nombre.Replace("|", " ").Replace("\n", " "), string.Join(",", ids), alPrender });
        Cfg.Set("casa_grupos", string.Join("\n", l.Select(g => string.Join("|", g)))); Cfg.Guardar();
        Avisar();
    }
    static List<Dispositivo> MiembrosDe(Dispositivo g) { lock (bloqueo) return lista.Where(d => g.Miembros.Contains(d.Id) && d.EnLinea).ToList(); }
    public static bool Buscando; public static string Error = "";
    static DateTime ultima = DateTime.MinValue;
    static readonly JavaScriptSerializer js = new JavaScriptSerializer();

    static void Avisar() { var c = Cambio; if (c != null) try { c(); } catch { } }

    public static void Actualizar(bool forzar = false) {
        if (Buscando || (!forzar && (DateTime.UtcNow - ultima).TotalSeconds < 20)) return;
        Buscando = true; ultima = DateTime.UtcNow; Avisar();
        ThreadPool.QueueUserWorkItem(_ => {
            var nueva = new List<Dispositivo>(); string err = "";
            try { nueva.AddRange(BuscarWiz()); } catch (Exception e) { Log.Error("WiZ: " + e.Message); }
            try { if (TuyaConfigurado) nueva.AddRange(TuyaDispositivos()); } catch (Exception e) { err = "Smart Life: " + e.Message; Log.Error(err); }
            var nombres = Nombres();
            foreach (var d in nueva) { string n; if (nombres.TryGetValue(d.Id, out n)) d.Nombre = n; }
            lock (bloqueo) lista = nueva.OrderBy(d => d.Origen).ThenBy(d => d.Nombre).ToList();
            Error = err; Buscando = false; Avisar();
        });
    }

    // ---- nombres propios (las WiZ no dicen su nombre en la red; se pueden renombrar con clic derecho)
    static Dictionary<string, string> Nombres() {
        var d = new Dictionary<string, string>();
        if (Cfg == null) return d;
        foreach (var l in (Cfg.S("casa_nombres") ?? "").Split('\n')) { int i = l.IndexOf('|'); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); }
        return d;
    }
    public static void Renombrar(Dispositivo dev, string nombre) {
        if (dev.Origen == "grupo") { GuardarGrupo(dev.Id, nombre, dev.Miembros, dev.AlPrender); return; }
        var d = Nombres(); d[dev.Id] = nombre;
        Cfg.Set("casa_nombres", string.Join("\n", d.Select(k => k.Key + "|" + k.Value))); Cfg.Guardar();
        dev.Nombre = nombre; lock (bloqueo) foreach (var x in lista) if (x.Id == dev.Id) x.Nombre = nombre;
        Avisar();
    }

    // ---- acciones
    public static void Alternar(Dispositivo d) { Encender(d, !d.Encendido); }
    public static void Encender(Dispositivo d, bool on) {
        if (d.Origen == "grupo") {
            foreach (var m in MiembrosDe(d)) {
                if (on && d.AlPrender != "" && m.Tipo == "luz") Blanco100(m, d.AlPrender);
                else Encender(m, on);
            }
            return;
        }
        Marcar(d.Id, x => x.Encendido = on);
        Enviar(d, () => {
            if (d.Origen == "wiz") Wiz(d.Ip, "{\"method\":\"setPilot\",\"params\":{\"state\":" + (on ? "true" : "false") + "}}");
            else TuyaComando(d.Id, d.CodSwitch, on);
        });
    }
    // Prende al 100% en un blanco fijo (para que la luz no vuelva a la escena tenue de antes)
    public static void Blanco100(Dispositivo d, string tono) {
        int temp = tono == "calido" ? 2700 : tono == "neutro" ? 4000 : 6500;
        Color c = tono == "calido" ? System.Drawing.Color.FromArgb(255, 178, 96) : tono == "neutro" ? System.Drawing.Color.FromArgb(255, 228, 196) : System.Drawing.Color.FromArgb(214, 230, 255);
        Marcar(d.Id, x => { x.Encendido = true; x.Brillo = 100; x.Color = c; });
        Enviar(d, () => {
            if (d.Origen == "wiz") Wiz(d.Ip, "{\"method\":\"setPilot\",\"params\":{\"state\":true,\"temp\":" + temp + ",\"dimming\":100}}");
            else { TuyaComando(d.Id, d.CodSwitch, true); TuyaComando(d.Id, "work_mode", "white"); if (d.CodBrillo != null) TuyaComando(d.Id, d.CodBrillo, d.BrilloMax); }
        });
    }
    // Solo muestra el brillo nuevo (mientras se arrastra la barra), sin mandar nada
    public static void Previa(Dispositivo d, int pct) {
        lock (bloqueo) foreach (var x in lista) if (d.Origen == "grupo" ? d.Miembros.Contains(x.Id) : x.Id == d.Id) { x.Brillo = pct; x.Encendido = true; }
        d.Brillo = pct;
    }
    public static void PonerBrillo(Dispositivo d, int pct) {
        pct = Math.Max(1, Math.Min(100, pct));
        if (d.Origen == "grupo") { foreach (var m in MiembrosDe(d)) if (m.Brillo >= 0) PonerBrillo(m, pct); return; }
        Marcar(d.Id, x => { x.Brillo = pct; x.Encendido = true; });
        Enviar(d, () => {
            if (d.Origen == "wiz") Wiz(d.Ip, "{\"method\":\"setPilot\",\"params\":{\"state\":true,\"dimming\":" + Math.Max(10, pct) + "}}");
            else { TuyaComando(d.Id, d.CodSwitch, true); TuyaComando(d.Id, d.CodBrillo, d.BrilloMin + (d.BrilloMax - d.BrilloMin) * pct / 100); }
        });
    }
    // color: si es "blanco cálido/neutro/frío" se usa la temperatura (más lindo que RGB en las WiZ)
    public static void PonerColor(Dispositivo d, Color c, int temp) {
        if (d.Origen == "grupo") { foreach (var m in MiembrosDe(d)) if (m.Tipo == "luz" && (m.Rgb || temp > 0)) PonerColor(m, c, temp); return; }
        int brillo = d.Brillo > 0 ? Math.Max(10, d.Brillo) : 100;
        Marcar(d.Id, x => { x.Color = c; x.Encendido = true; });
        Enviar(d, () => {
            if (d.Origen == "wiz") Wiz(d.Ip, temp > 0 ? "{\"method\":\"setPilot\",\"params\":{\"state\":true,\"temp\":" + temp + ",\"dimming\":" + brillo + "}}"
                                                      : "{\"method\":\"setPilot\",\"params\":{\"state\":true,\"r\":" + c.R + ",\"g\":" + c.G + ",\"b\":" + c.B + ",\"c\":0,\"w\":0,\"dimming\":" + brillo + "}}");
            else if (d.CodColor != null && temp <= 0) {
                var hsv = new Dictionary<string, object> { { "h", (int)c.GetHue() }, { "s", 1000 }, { "v", 1000 } };
                TuyaComando(d.Id, "work_mode", "colour"); TuyaComando(d.Id, d.CodColor, js.Serialize(hsv));
            } else TuyaComando(d.Id, "work_mode", "white");
        });
    }
    static void Marcar(string id, Action<Dispositivo> a) { lock (bloqueo) foreach (var x in lista) if (x.Id == id) a(x); Avisar(); }
    static void Enviar(Dispositivo d, Action a) {
        ThreadPool.QueueUserWorkItem(_ => { try { a(); } catch (Exception e) { Error = d.Nombre + ": " + e.Message; Log.Error("casa: " + e.Message); Avisar(); } });
    }

    // ================================================================ WiZ (UDP 38899, JSON)
    static List<Dispositivo> BuscarWiz() {
        var res = new List<Dispositivo>();
        using (var u = new UdpClient()) {
            u.EnableBroadcast = true; u.Client.ReceiveTimeout = 400;
            var msg = Encoding.UTF8.GetBytes("{\"method\":\"getPilot\",\"params\":{}}");
            for (int intento = 0; intento < 2; intento++) u.Send(msg, msg.Length, new IPEndPoint(IPAddress.Broadcast, 38899));
            var fin = DateTime.UtcNow.AddMilliseconds(1600); var vistas = new HashSet<string>();
            while (DateTime.UtcNow < fin) {
                try {
                    var ep = new IPEndPoint(IPAddress.Any, 0);
                    var data = u.Receive(ref ep);
                    string ip = ep.Address.ToString(); if (!vistas.Add(ip)) continue;
                    var d = js.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(data));
                    var r = d.ContainsKey("result") ? d["result"] as Dictionary<string, object> : null; if (r == null) continue;
                    var dev = new Dispositivo { Origen = "wiz", Ip = ip, Id = "wiz:" + (r.ContainsKey("mac") ? r["mac"] : ip), Encendido = r.ContainsKey("state") && Convert.ToBoolean(r["state"]) };
                    dev.Brillo = r.ContainsKey("dimming") ? Convert.ToInt32(r["dimming"]) : 100;
                    if (r.ContainsKey("r")) dev.Color = System.Drawing.Color.FromArgb(Convert.ToInt32(r["r"]), Convert.ToInt32(r["g"]), Convert.ToInt32(r["b"]));
                    else if (r.ContainsKey("temp")) { int t = Convert.ToInt32(r["temp"]); dev.Color = t < 3200 ? System.Drawing.Color.FromArgb(255, 190, 110) : t < 5000 ? System.Drawing.Color.FromArgb(255, 236, 205) : System.Drawing.Color.FromArgb(210, 228, 255); }
                    res.Add(dev);
                } catch (SocketException) { }
            }
        }
        // Modelo de cada luz (getSystemConfig): "RGB" = colores; "TW" = solo blancos; "DW" = solo brillo
        foreach (var d in res) {
            try {
                var r = WizPreguntar(d.Ip, "{\"method\":\"getSystemConfig\",\"params\":{}}");
                if (r == null) continue;
                if (r.ContainsKey("mac")) d.Id = "wiz:" + r["mac"];
                string mod = r.ContainsKey("moduleName") ? Convert.ToString(r["moduleName"]).ToUpperInvariant() : "";
                if (mod != "" && !mod.Contains("RGB")) d.Rgb = false;
                if (mod.Contains("SOCKET") || mod.Contains("_SOCKET")) { d.Tipo = "enchufe"; d.Brillo = -1; }
            } catch { }
        }
        res = res.OrderBy(x => x.Ip, Comparer<string>.Create((a, b) => IpNum(a).CompareTo(IpNum(b)))).ToList();
        for (int i = 0; i < res.Count; i++) res[i].Nombre = Idioma.T("Luz WiZ") + " " + (i + 1);
        return res;
    }
    static long IpNum(string ip) { long n = 0; foreach (var p in ip.Split('.')) { int v; int.TryParse(p, out v); n = n * 256 + v; } return n; }
    static Dictionary<string, object> WizPreguntar(string ip, string json) {
        using (var u = new UdpClient()) {
            u.Client.ReceiveTimeout = 600; var b = Encoding.UTF8.GetBytes(json);
            u.Send(b, b.Length, ip, 38899);
            var ep = new IPEndPoint(IPAddress.Any, 0);
            try { var d = js.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(u.Receive(ref ep))); return d.ContainsKey("result") ? d["result"] as Dictionary<string, object> : null; }
            catch (SocketException) { return null; }
        }
    }
    static void Wiz(string ip, string json) {
        using (var u = new UdpClient()) { var b = Encoding.UTF8.GetBytes(json); for (int i = 0; i < 2; i++) { u.Send(b, b.Length, ip, 38899); Thread.Sleep(40); } }
    }

    // ================================================================ Tuya / Smart Life (API de la nube)
    public static bool TuyaConfigurado { get { return Cfg != null && Cfg.S("tuya_id") != "" && Cfg.S("tuya_secreto") != ""; } }
    static string Servidor() {
        switch (Cfg.S("tuya_region")) { case "ue": return "https://openapi-ueaz.tuyaus.com"; case "weu": return "https://openapi-weaz.tuyaeu.com"; case "eu": return "https://openapi.tuyaeu.com"; case "cn": return "https://openapi.tuyacn.com"; case "in": return "https://openapi.tuyain.com"; default: return "https://openapi.tuyaus.com"; }
    }
    static string token = ""; static DateTime tokenVence = DateTime.MinValue;
    static string Hex(byte[] b) { var sb = new StringBuilder(); foreach (var x in b) sb.Append(x.ToString("x2")); return sb.ToString(); }
    static Dictionary<string, object> Tuya(string metodo, string ruta, string cuerpo, bool conToken = true) {
        string id = Cfg.S("tuya_id"), sec = GoogleApi.Desproteger(Cfg.S("tuya_secreto"));
        if (conToken && (token == "" || DateTime.UtcNow > tokenVence)) {
            var r = Tuya("GET", "/v1.0/token?grant_type=1", "", false);
            var res = (Dictionary<string, object>)r["result"];
            token = (string)res["access_token"]; tokenVence = DateTime.UtcNow.AddSeconds(Convert.ToInt32(res["expire_time"]) - 60);
        }
        string t = ((long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds).ToString(), nonce = Guid.NewGuid().ToString("N");
        string hashCuerpo; using (var sh = SHA256.Create()) hashCuerpo = Hex(sh.ComputeHash(Encoding.UTF8.GetBytes(cuerpo ?? "")));
        string aFirmar = metodo + "\n" + hashCuerpo + "\n\n" + ruta;
        string str = id + (conToken ? token : "") + t + nonce + aFirmar;
        string firma; using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(sec))) firma = Hex(h.ComputeHash(Encoding.UTF8.GetBytes(str))).ToUpperInvariant();
        var req = (HttpWebRequest)WebRequest.Create(Servidor() + ruta);
        req.Method = metodo; req.Timeout = 10000;
        req.Headers["client_id"] = id; req.Headers["sign"] = firma; req.Headers["t"] = t; req.Headers["nonce"] = nonce; req.Headers["sign_method"] = "HMAC-SHA256";
        if (conToken) req.Headers["access_token"] = token;
        if (!string.IsNullOrEmpty(cuerpo)) {
            req.ContentType = "application/json"; var b = Encoding.UTF8.GetBytes(cuerpo);
            using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
        }
        using (var resp = req.GetResponse()) using (var rd = new System.IO.StreamReader(resp.GetResponseStream(), Encoding.UTF8)) {
            var d = js.Deserialize<Dictionary<string, object>>(rd.ReadToEnd());
            if (!d.ContainsKey("success") || !Convert.ToBoolean(d["success"])) {
                if (d.ContainsKey("code") && Convert.ToString(d["code"]) == "1010") token = "";   // token vencido
                throw new Exception(d.ContainsKey("msg") ? Convert.ToString(d["msg"]) : "error");
            }
            return d;
        }
    }
    static List<Dispositivo> TuyaDispositivos() {
        var res = new List<Dispositivo>();
        var r = Tuya("GET", "/v2.0/cloud/thing/device?page_size=20", "");
        var arr = r["result"] as System.Collections.ArrayList; if (arr == null) return res;
        foreach (Dictionary<string, object> x in arr) {
            string cat = x.ContainsKey("category") ? Convert.ToString(x["category"]) : "";
            var d = new Dispositivo { Origen = "tuya", Id = Convert.ToString(x["id"]), Nombre = Convert.ToString(x.ContainsKey("customName") && Convert.ToString(x["customName"]) != "" ? x["customName"] : x["name"]),
                Tipo = cat == "dj" || cat == "dd" || cat == "xdd" || cat == "dc" || cat == "fwd" ? "luz" : "enchufe",
                EnLinea = !x.ContainsKey("isOnline") || Convert.ToBoolean(x["isOnline"]) };
            res.Add(d);
        }
        if (res.Count == 0) return res;
        var st = Tuya("GET", "/v1.0/iot-03/devices/status?device_ids=" + string.Join(",", res.Select(d => d.Id)), "");
        var lst = st["result"] as System.Collections.ArrayList;
        if (lst != null) foreach (Dictionary<string, object> e in lst) {
            var d = res.FirstOrDefault(z => z.Id == Convert.ToString(e["id"])); if (d == null) continue;
            var codigos = (e["status"] as System.Collections.ArrayList ?? new System.Collections.ArrayList()).Cast<Dictionary<string, object>>().ToDictionary(z => Convert.ToString(z["code"]), z => z["value"]);
            foreach (var c in new[] { "switch_led", "switch_1", "switch", "switch_led_1" }) if (codigos.ContainsKey(c)) { d.CodSwitch = c; d.Encendido = Convert.ToBoolean(codigos[c]); break; }
            if (codigos.ContainsKey("bright_value_v2")) { d.CodBrillo = "bright_value_v2"; d.BrilloMin = 10; d.BrilloMax = 1000; }
            else if (codigos.ContainsKey("bright_value")) { d.CodBrillo = "bright_value"; d.BrilloMin = 25; d.BrilloMax = 255; }
            if (d.CodBrillo != null) d.Brillo = Math.Max(1, (Convert.ToInt32(codigos[d.CodBrillo]) - d.BrilloMin) * 100 / Math.Max(1, d.BrilloMax - d.BrilloMin));
            if (codigos.ContainsKey("colour_data_v2")) d.CodColor = "colour_data_v2"; else if (codigos.ContainsKey("colour_data")) d.CodColor = "colour_data";
            d.Rgb = d.CodColor != null;
            if (d.CodSwitch == null) d.CodSwitch = "switch_1";
        }
        return res;
    }
    static void TuyaComando(string id, string codigo, object valor) {
        if (codigo == null) return;
        var cuerpo = js.Serialize(new Dictionary<string, object> { { "commands", new[] { new Dictionary<string, object> { { "code", codigo }, { "value", valor } } } } });
        Tuya("POST", "/v1.0/iot-03/devices/" + id + "/commands", cuerpo);
    }
}


// Ventanita para crear o editar un grupo de luces
public class GrupoVentana : System.Windows.Forms.Form {
    public GrupoVentana(Dispositivo grupo) {
        Text = Idioma.T(grupo == null ? "Nuevo grupo" : "Editar grupo"); FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen; ClientSize = new Size(380, 400); TopMost = true;
        BackColor = Color.FromArgb(24, 24, 27); ForeColor = Color.White; Font = new Font("Segoe UI", 10f);
        try { Icon = Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath); } catch { }
        var lbl = new System.Windows.Forms.Label { Text = Idioma.T("Nombre del grupo"), Location = new Point(16, 14), AutoSize = true, ForeColor = Color.FromArgb(160, 164, 172) };
        var tb = new System.Windows.Forms.TextBox { Text = grupo != null ? grupo.Nombre : Idioma.T("Sala"), Location = new Point(16, 38), Width = 348, BackColor = Color.FromArgb(37, 38, 43), ForeColor = Color.White, BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle, Font = new Font("Segoe UI", 11f) };
        var lbl2 = new System.Windows.Forms.Label { Text = Idioma.T("Dispositivos del grupo"), Location = new Point(16, 78), AutoSize = true, ForeColor = Color.FromArgb(160, 164, 172) };
        var lista = new System.Windows.Forms.CheckedListBox { Location = new Point(16, 102), Size = new Size(348, 236), BackColor = Color.FromArgb(37, 38, 43), ForeColor = Color.White, BorderStyle = System.Windows.Forms.BorderStyle.None, CheckOnClick = true, Font = new Font("Segoe UI", 10.5f) };
        var devs = Casa.Solos;
        foreach (var d in devs) lista.Items.Add(d.Nombre + "   (" + (d.Origen == "wiz" ? "WiZ" : "Smart Life") + ")", grupo != null && grupo.Miembros.Contains(d.Id));
        lista.Height = 196;
        var lbl3 = new System.Windows.Forms.Label { Text = Idioma.T("Al prender el grupo"), Location = new Point(16, 308), AutoSize = true, ForeColor = Color.FromArgb(160, 164, 172) };
        var modos = new[] { new[] { "frio", "100% blanco frío" }, new[] { "neutro", "100% blanco neutro" }, new[] { "calido", "100% blanco cálido" }, new[] { "", "Como estaba la última vez" } };
        var cb = new System.Windows.Forms.ComboBox { DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList, Location = new Point(160, 304), Width = 204, BackColor = Color.FromArgb(37, 38, 43), ForeColor = Color.White, FlatStyle = System.Windows.Forms.FlatStyle.Flat };
        foreach (var m in modos) cb.Items.Add(Idioma.T(m[1]));
        string actual = grupo != null ? grupo.AlPrender : "frio";
        cb.SelectedIndex = Math.Max(0, Array.FindIndex(modos, m => m[0] == actual));
        Controls.Add(lbl3); Controls.Add(cb);
        var ok = new System.Windows.Forms.Button { Text = Idioma.T("Guardar"), Location = new Point(196, 352), Size = new Size(80, 32), FlatStyle = System.Windows.Forms.FlatStyle.Flat };
        var no = new System.Windows.Forms.Button { Text = Idioma.T("Cancelar"), Location = new Point(284, 352), Size = new Size(80, 32), FlatStyle = System.Windows.Forms.FlatStyle.Flat };
        ok.Click += (s, e) => {
            var ids = new List<string>(); for (int i = 0; i < devs.Count; i++) if (lista.GetItemChecked(i)) ids.Add(devs[i].Id);
            if (tb.Text.Trim() == "" || ids.Count == 0) { System.Windows.Forms.MessageBox.Show(this, Idioma.T("Poné un nombre y elegí al menos un dispositivo."), "Radar PC"); return; }
            Casa.GuardarGrupo(grupo != null ? grupo.Id : null, tb.Text.Trim(), ids, modos[Math.Max(0, cb.SelectedIndex)][0]); Close();
        };
        no.Click += (s, e) => Close();
        Controls.AddRange(new System.Windows.Forms.Control[] { lbl, tb, lbl2, lista, ok, no });
        if (grupo != null) {
            var borrar = new System.Windows.Forms.Button { Text = Idioma.T("Borrar grupo"), Location = new Point(16, 352), Size = new Size(110, 32), FlatStyle = System.Windows.Forms.FlatStyle.Flat, ForeColor = Color.FromArgb(235, 90, 90) };
            borrar.Click += (s, e) => { Casa.GuardarGrupo(grupo.Id, null, null); Close(); };
            Controls.Add(borrar);
        }
        AcceptButton = ok; CancelButton = no;
    }
}
