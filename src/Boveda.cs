// Radar PC — cifrado de las notas ocultas. La contraseña no se guarda en ningún lado: sin ella no se pueden leer, ni en esta PC ni en Google Drive.
// Cada contraseña protege una llave al azar (AES-256 + HMAC). Puede haber más de una llave: por ejemplo, si se crearon en dos PC antes de sincronizar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

public static class Boveda {
    const int VUELTAS = 200000;
    static readonly Dictionary<string, byte[]> abiertas = new Dictionary<string, byte[]>(); static readonly Dictionary<string, string> leidas = new Dictionary<string, string>(); static string principal;
    public static bool Existe(Config cfg) { return cfg.Lista("notas_claves").Count > 0; }
    public static bool Abierta { get { return abiertas.Count > 0; } }

    // Preparar y Probar tardan a propósito: se hacen en segundo plano. Usar y Agregar, en la pantalla
    public class Llave { public string Id, Linea; public byte[] K; }
    public static Llave Preparar(string clave) { var k = Azar(32); string id = Hex(Sha(k)).Substring(0, 16); var sal = Azar(16); return new Llave { Id = id, K = k, Linea = id + ";" + VUELTAS + ";" + Convert.ToBase64String(sal) + ";" + Convert.ToBase64String(Cerrar(Derivar(clave, sal, VUELTAS), k)) }; }
    public static List<Llave> Probar(List<string> lineas, string clave) {
        var r = new List<Llave>();
        foreach (var s in lineas) try { var p = s.Split(';'); int v; if (p.Length != 4 || !int.TryParse(p[1], out v) || v < 1000 || v > 5000000) continue; var k = Abrir(Derivar(clave, Convert.FromBase64String(p[2]), v), Convert.FromBase64String(p[3])); if (k != null) r.Add(new Llave { Id = p[0], Linea = s, K = k }); } catch { }
        return r;
    }
    static readonly Dictionary<string, string> lineasDe = new Dictionary<string, string>();
    public static void Usar(List<Llave> l) { foreach (var x in l) { abiertas[x.Id] = x.K; lineasDe[x.Id] = x.Linea; if (principal == null) principal = x.Id; } }
    public static void Agregar(Config cfg, Llave x) { Usar(new List<Llave> { x }); var l = cfg.Lista("notas_claves"); l.Add(x.Linea); cfg.SetVarios(new Dictionary<string, object> { { "notas_claves", l.Select(q => (object)q).ToArray() } }); }
    public static void Crear(Config cfg, string clave) { Agregar(cfg, Preparar(clave)); }
    public static bool Abrir(Config cfg, string clave) { Usar(Probar(cfg.Lista("notas_claves"), clave)); return Abierta; }
    // Nunca queda guardada una nota sin lo que hace falta para volver a abrirla
    public static List<string> ClavesPara(Config cfg, IEnumerable<string> cifras) { var l = cfg.Lista("notas_claves"); foreach (var c in cifras) { string id = c.Split(':')[0], li; if (!l.Any(q => q.StartsWith(id + ";")) && lineasDe.TryGetValue(id, out li)) l.Add(li); } return l; }
    public static void Cerrar() { foreach (var k in abiertas.Values) Array.Clear(k, 0, k.Length); abiertas.Clear(); leidas.Clear(); principal = null; }

    public static string Cifrar(string texto) {
        if (!Abierta) throw new InvalidOperationException("Las notas ocultas están cerradas."); string c = principal + ":" + Convert.ToBase64String(Cerrar(abiertas[principal], Encoding.UTF8.GetBytes(texto ?? ""))); leidas[c] = texto ?? ""; return c;
    }
    // null si su llave no está abierta
    public static string Descifrar(string c) {
        string t; if (!Abierta || string.IsNullOrEmpty(c)) return null; if (leidas.TryGetValue(c, out t)) return t;
        try { int i = c.IndexOf(':'); byte[] k; if (i < 0 || !abiertas.TryGetValue(c.Substring(0, i), out k)) return null; var d = Abrir(k, Convert.FromBase64String(c.Substring(i + 1))); if (d == null) return null; if (leidas.Count > 500) leidas.Clear(); return leidas[c] = Encoding.UTF8.GetString(d); } catch { return null; }
    }

    static byte[] Azar(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }
    static byte[] Sha(byte[] b) { using (var h = SHA256.Create()) return h.ComputeHash(b); }
    static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
    // PBKDF2 con SHA-256, un bloque (32 bytes). Hace lento probar contraseñas de a muchas
    public static byte[] Derivar(string clave, byte[] sal, int vueltas) {
        using (var h = new HMACSHA256(Encoding.UTF8.GetBytes((clave ?? "").Normalize(NormalizationForm.FormC)))) {
            var u = h.ComputeHash(sal.Concat(new byte[] { 0, 0, 0, 1 }).ToArray()); var r = (byte[])u.Clone();
            for (int i = 1; i < vueltas; i++) { u = h.ComputeHash(u); for (int j = 0; j < 32; j++) r[j] ^= u[j]; } return r;
        }
    }
    static byte[] Sub(byte[] k, string uso) { using (var h = new HMACSHA256(k)) return h.ComputeHash(Encoding.ASCII.GetBytes(uso)); }
    // Queda: vector (16) + datos cifrados + control (32). El control se revisa antes de descifrar
    static byte[] Cerrar(byte[] k, byte[] datos) {
        var iv = Azar(16); byte[] c; using (var a = Aes.Create()) { a.KeySize = 256; a.Mode = CipherMode.CBC; a.Padding = PaddingMode.PKCS7; a.Key = Sub(k, "cifrar"); a.IV = iv; using (var t = a.CreateEncryptor()) c = t.TransformFinalBlock(datos, 0, datos.Length); }
        var j = iv.Concat(c).ToArray(); using (var h = new HMACSHA256(Sub(k, "control"))) return j.Concat(h.ComputeHash(j)).ToArray();
    }
    static byte[] Abrir(byte[] k, byte[] b) {
        if (b.Length < 64) return null; var j = b.Take(b.Length - 32).ToArray(); byte[] m; using (var h = new HMACSHA256(Sub(k, "control"))) m = h.ComputeHash(j);
        int dif = 0; for (int i = 0; i < 32; i++) dif |= m[i] ^ b[b.Length - 32 + i]; if (dif != 0) return null;
        using (var a = Aes.Create()) { a.KeySize = 256; a.Mode = CipherMode.CBC; a.Padding = PaddingMode.PKCS7; a.Key = Sub(k, "cifrar"); a.IV = j.Take(16).ToArray(); using (var t = a.CreateDecryptor()) return t.TransformFinalBlock(j, 16, j.Length - 16); }
    }
}
