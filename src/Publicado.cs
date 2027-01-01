// Radar PC — qué versión hay publicada en GitHub. Lo usan el programa (para avisar) y el instalador (para actualizar).
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

public class Publicado {
    public const string Repo = "nenelinux/RadarPC", Archivo = "RadarPCSetup.exe";
    public const string Pagina = "https://nenelinux.github.io/RadarPC/";
    public string Version = "", Sha256 = ""; public List<string> Cambios = new List<string>();
    public string Url { get { return "https://github.com/" + Repo + "/releases/download/v" + Version + "/" + Archivo; } }   // siempre de este repositorio, diga lo que diga la respuesta
    public static string Novedades(string version) { return "https://github.com/" + Repo + "/releases/tag/v" + version; }

    static HttpWebRequest Pedir(string url, int ms) {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
        var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "RadarPC"; q.Timeout = ms; q.ReadWriteTimeout = ms; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; return q;
    }
    public static Publicado Consultar() {
        var q = Pedir("https://api.github.com/repos/" + Repo + "/releases/latest", 20000); q.Accept = "application/vnd.github+json";
        using (var r = q.GetResponse()) using (var s = new StreamReader(r.GetResponseStream())) return Leer(s.ReadToEnd());
    }
    // null si la respuesta no trae una versión completa (con su instalador y su huella)
    public static Publicado Leer(string json) {
        var d = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 8000000 }.DeserializeObject(json) as Dictionary<string, object>; object o;
        if (d == null || !d.TryGetValue("tag_name", out o)) return null; var m = Regex.Match(o as string ?? "", @"^v(\d+\.\d+\.\d+(-beta\.\d+)?)$"); if (!m.Success) return null;
        object[] l = d.TryGetValue("assets", out o) ? o as object[] : null; if (l == null) return null;
        foreach (var x in l) {
            var a = x as Dictionary<string, object>; object n, h; if (a == null || !a.TryGetValue("name", out n) || (n as string) != Archivo || !a.TryGetValue("digest", out h)) continue;
            var hm = Regex.Match(h as string ?? "", "^sha256:([0-9a-fA-F]{64})$"); if (hm.Success) return new Publicado { Version = m.Groups[1].Value, Sha256 = hm.Groups[1].Value.ToLowerInvariant(), Cambios = Lista(d.TryGetValue("body", out o) ? o as string : "") };
        }
        return null;
    }
    // Los puntos de "Novedades", sin las marcas de formato
    static List<string> Lista(string texto) {
        var r = new List<string>(); bool dentro = false;
        foreach (var q in (texto ?? "").Replace("\r", "").Split('\n')) {
            string l = q.Trim(); if (l.StartsWith("#")) { if (dentro) break; dentro = l.Contains("Novedades"); continue; }
            if (dentro && l.StartsWith("- ") && r.Count < 15) { l = l.Substring(2).Replace("**", "").Replace("`", "").Trim(); r.Add(l.Length > 300 ? l.Substring(0, 297) + "…" : l); }
        }
        return r;
    }
    // Baja el instalador y comprueba que sea exactamente el publicado; si no coincide, lo borra y avisa
    public void Descargar(string destino) {
        string tmp = destino + ".parcial";
        try {
            using (var r = Pedir(Url, 60000).GetResponse()) using (var de = r.GetResponseStream()) using (var a = File.Create(tmp)) de.CopyTo(a);
            if (Huella(tmp) != Sha256) throw new InvalidDataException("El archivo descargado no coincide con el publicado.");
            if (File.Exists(destino)) File.Delete(destino); File.Move(tmp, destino);
        } catch { try { File.Delete(tmp); } catch { } throw; }
    }
    public static string Huella(string ruta) {
        using (var h = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(ruta)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
    }
    static long[] Partes(string v) {
        var m = Regex.Match(v ?? "", @"^v?(\d{1,9})\.(\d{1,9})\.(\d{1,9})(?:-beta\.(\d{1,9}))?$"); if (!m.Success) return null;
        return new[] { long.Parse(m.Groups[1].Value), long.Parse(m.Groups[2].Value), long.Parse(m.Groups[3].Value), m.Groups[4].Success ? long.Parse(m.Groups[4].Value) : long.MaxValue };   // la final es más nueva que sus betas
    }
    public static bool EsMasNueva(string a, string que) {
        var x = Partes(a); var y = Partes(que); if (x == null || y == null) return false;
        for (int i = 0; i < 4; i++) if (x[i] != y[i]) return x[i] > y[i]; return false;
    }
    public static string Corta(string v) { int i = (v ?? "").IndexOf("beta."); return i >= 0 ? "beta " + v.Substring(i + 5) : v; }
}
