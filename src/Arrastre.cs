// Radar PC — acciones del notch de arrastre: Bandeja (estante), Compartir por Wi-Fi, Herramientas de imagen, Caja fuerte
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// ---- Servidor chico para compartir archivos por la red local (sin instalar nada; habla HTTP con TcpListener, no necesita admin)
public static class CompartirWifi {
    static TcpListener servidor; static Thread hilo; static volatile bool corriendo;
    static List<string> archivos = new List<string>();
    static int puerto; static string ip;
    public static string Url { get { return corriendo ? "http://" + ip + ":" + puerto + "/" : null; } }

    public static string Compartir(string[] rutas) {
        archivos = rutas.Where(File.Exists).ToList();
        if (archivos.Count == 0) return null;
        if (!corriendo) Iniciar();
        return Url;
    }
    public static void Detener() {
        corriendo = false;
        try { if (servidor != null) servidor.Stop(); } catch { }
        servidor = null;
    }
    static void Iniciar() {
        ip = IpLocal();
        servidor = new TcpListener(IPAddress.Any, 0); servidor.Start();
        puerto = ((IPEndPoint)servidor.LocalEndpoint).Port;
        corriendo = true;
        hilo = new Thread(Bucle) { IsBackground = true, Name = "CompartirWifi" }; hilo.Start();
    }
    static string IpLocal() {
        try { using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)) { s.Connect("8.8.8.8", 65530); return ((IPEndPoint)s.LocalEndPoint).Address.ToString(); } }
        catch { try { return Dns.GetHostAddresses(Dns.GetHostName()).First(a => a.AddressFamily == AddressFamily.InterNetwork).ToString(); } catch { return "127.0.0.1"; } }
    }
    static void Bucle() {
        while (corriendo) {
            TcpClient cli = null;
            try { cli = servidor.AcceptTcpClient(); } catch { break; }
            ThreadPool.QueueUserWorkItem(_ => Atender(cli));
        }
    }
    static void Atender(TcpClient cli) {
        try {
            using (cli) using (var ns = cli.GetStream()) {
                var buf = new byte[4096]; int n = ns.Read(buf, 0, buf.Length);
                string pedido = Encoding.UTF8.GetString(buf, 0, n);
                string linea = pedido.Split('\n')[0];
                var partes = linea.Split(' '); if (partes.Length < 2) return;
                string ruta = Uri.UnescapeDataString(partes[1]);
                if (ruta == "/" || ruta == "") { Pagina(ns); return; }
                if (ruta.StartsWith("/f/")) {
                    int idx; if (int.TryParse(ruta.Substring(3), out idx) && idx >= 0 && idx < archivos.Count && File.Exists(archivos[idx])) { Archivo(ns, archivos[idx]); return; }
                }
                Texto(ns, "404 Not Found", "No encontrado");
            }
        } catch { }
    }
    static void Pagina(NetworkStream ns) {
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'>");
        sb.Append("<title>Radar PC</title><style>body{font-family:Segoe UI,system-ui,sans-serif;background:#18181b;color:#fff;margin:0;padding:24px}");
        sb.Append("h1{font-size:20px}a{display:flex;align-items:center;gap:12px;background:#26262b;color:#fff;text-decoration:none;padding:14px 18px;border-radius:14px;margin:10px 0;font-size:16px}a:hover{background:#2f2f36}small{color:#9aa0aa}</style></head><body>");
        sb.Append("<h1>Archivos compartidos desde Radar PC</h1>");
        for (int i = 0; i < archivos.Count; i++) {
            var fi = new FileInfo(archivos[i]);
            sb.Append("<a href='/f/" + i + "' download>⬇ " + Esc(fi.Name) + " <small>" + Tam(fi.Length) + "</small></a>");
        }
        sb.Append("</body></html>");
        var cuerpo = Encoding.UTF8.GetBytes(sb.ToString());
        var cab = Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + cuerpo.Length + "\r\nConnection: close\r\n\r\n");
        ns.Write(cab, 0, cab.Length); ns.Write(cuerpo, 0, cuerpo.Length);
    }
    static void Archivo(NetworkStream ns, string ruta) {
        var datos = File.ReadAllBytes(ruta);
        var cab = Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Disposition: attachment; filename=\"" + Path.GetFileName(ruta) + "\"\r\nContent-Length: " + datos.Length + "\r\nConnection: close\r\n\r\n");
        ns.Write(cab, 0, cab.Length); ns.Write(datos, 0, datos.Length);
    }
    static void Texto(NetworkStream ns, string estado, string cuerpoTxt) {
        var cuerpo = Encoding.UTF8.GetBytes(cuerpoTxt);
        var cab = Encoding.UTF8.GetBytes("HTTP/1.1 " + estado + "\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: " + cuerpo.Length + "\r\nConnection: close\r\n\r\n");
        ns.Write(cab, 0, cab.Length); ns.Write(cuerpo, 0, cuerpo.Length);
    }
    static string Esc(string t) { return (t ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;"); }
    static string Tam(long b) { if (b < 1024) return b + " B"; if (b < 1024 * 1024) return (b / 1024) + " KB"; return (b / (1024.0 * 1024)).ToString("0.0") + " MB"; }
}

// Ventana que muestra el link y el QR para compartir
public class CompartirVentana : Form {
    public CompartirVentana(string url, int cantidad) {
        Text = Idioma.T("Compartir por Wi-Fi"); try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(380, 396); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        BackColor = Color.FromArgb(24, 24, 27); ForeColor = Color.White; Font = new Font("Segoe UI", 10f); TopMost = true;
        Controls.Add(new Label { Text = Idioma.T("Abrí este link en otro dispositivo conectado a tu misma red Wi-Fi:"), ForeColor = Color.FromArgb(150, 155, 165), AutoSize = false, Size = new Size(340, 44), Location = new Point(20, 40), TextAlign = ContentAlignment.MiddleCenter });
        var caja = new Panel { Location = new Point(20, 110), Size = new Size(340, 70), BackColor = Color.FromArgb(40, 41, 46) };
        var lUrl = new Label { Text = url, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 16f) };
        caja.Controls.Add(lUrl); Controls.Add(caja);
        var bCop = new Button { Text = Idioma.T("Copiar link"), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(10, 132, 255), ForeColor = Color.White, Location = new Point(110, 200), Size = new Size(160, 36) }; bCop.FlatAppearance.BorderSize = 0;
        bCop.Click += (s, e) => { try { Clipboard.SetText(url); } catch { } bCop.Text = Idioma.T("¡Copiado!"); };
        Controls.Add(bCop);
        var bAbrir = new Button { Text = Idioma.T("Abrir en este equipo"), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(40, 41, 46), ForeColor = Color.White, Location = new Point(110, 244), Size = new Size(160, 32) }; bAbrir.FlatAppearance.BorderSize = 0;
        bAbrir.Click += (s, e) => { try { System.Diagnostics.Process.Start(url); } catch { } };
        Controls.Add(bAbrir);
        Controls.Add(new Label { Text = cantidad + " " + Idioma.T(cantidad == 1 ? "archivo" : "archivos") + " · " + Idioma.T("se comparte mientras Radar PC esté abierto"), ForeColor = Color.FromArgb(150, 155, 165), AutoSize = false, Size = new Size(340, 36), Location = new Point(20, 300), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f) });
        var bCer = new Button { Text = Idioma.T("Dejar de compartir"), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(40, 41, 46), ForeColor = Color.White, Location = new Point(110, 348), Size = new Size(160, 30) }; bCer.FlatAppearance.BorderSize = 0;
        bCer.Click += (s, e) => { CompartirWifi.Detener(); Close(); };
        Controls.Add(bCer);
    }
}
