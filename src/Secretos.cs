// Radar PC — guardar datos privados cifrados (por ejemplo la clave de Smart Life o la dirección secreta del calendario).
// Usa DPAPI: solo esta cuenta de Windows los puede leer.
using System;
using System.Security.Cryptography;
using System.Text;

public static class Secretos {
    public static string Proteger(string s) {
        return string.IsNullOrEmpty(s) ? "" : "dpapi:" + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser));
    }
    public static string Desproteger(string s) {
        if (string.IsNullOrEmpty(s)) return "";
        if (!s.StartsWith("dpapi:")) return s;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s.Substring(6)), null, DataProtectionScope.CurrentUser)); } catch { return ""; }
    }
}
