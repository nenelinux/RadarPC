// Radar PC — generador de códigos QR (texto en bytes, corrección M, versiones 1 a 10). Sin librerías.
using System;
using System.Collections.Generic;
using System.Text;

public static class QR {
    // Por versión: bytes de corrección por bloque, bloques del grupo 1, datos por bloque, bloques del grupo 2 (llevan un byte más)
    static readonly int[][] V = { null, new[] { 10, 1, 16, 0 }, new[] { 16, 1, 28, 0 }, new[] { 26, 1, 44, 0 }, new[] { 18, 2, 32, 0 }, new[] { 24, 2, 43, 0 }, new[] { 16, 4, 27, 0 }, new[] { 18, 4, 31, 0 }, new[] { 22, 2, 38, 2 }, new[] { 22, 3, 36, 2 }, new[] { 26, 4, 43, 1 } };
    static readonly int[][] AL = { null, new int[0], new[] { 6, 18 }, new[] { 6, 22 }, new[] { 6, 26 }, new[] { 6, 30 }, new[] { 6, 34 }, new[] { 6, 22, 38 }, new[] { 6, 24, 42 }, new[] { 6, 26, 46 }, new[] { 6, 28, 50 } };
    static int Mul(int a, int b) { int r = 0; for (int i = 7; i >= 0; i--) { r = (r << 1) ^ ((r >> 7) * 0x11D); r ^= ((b >> i) & 1) * a; } return r & 255; }
    static byte[] Correccion(byte[] d, int n) {
        var g = new byte[n]; g[n - 1] = 1; int raiz = 1;
        for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) { g[j] = (byte)Mul(g[j], raiz); if (j + 1 < n) g[j] ^= g[j + 1]; } raiz = Mul(raiz, 2); }
        var r = new byte[n]; foreach (var b in d) { int f = b ^ r[0]; Array.Copy(r, 1, r, 0, n - 1); r[n - 1] = 0; for (int i = 0; i < n; i++) r[i] ^= (byte)Mul(g[i], f); } return r;
    }
    // Devuelve la grilla (true = negro), sin margen
    public static bool[,] Crear(string texto) {
        var dat = Encoding.UTF8.GetBytes(texto); int v = 1, cap = 0;
        for (; v <= 10; v++) { cap = V[v][1] * V[v][2] + V[v][3] * (V[v][2] + 1); if (dat.Length + (v < 10 ? 2 : 3) <= cap) break; }
        if (v > 10) throw new ArgumentException("muy largo");
        var bits = new List<bool>(); Action<int, int> pon = (x, n) => { for (int i = n - 1; i >= 0; i--) bits.Add(((x >> i) & 1) == 1); };
        pon(4, 4); pon(dat.Length, v < 10 ? 8 : 16); foreach (var b in dat) pon(b, 8); pon(0, Math.Min(4, cap * 8 - bits.Count)); while (bits.Count % 8 != 0) bits.Add(false); for (int p = 0; bits.Count < cap * 8; p++) pon(p % 2 == 0 ? 0xEC : 0x11, 8);
        var todo = new byte[cap]; for (int i = 0; i < bits.Count; i++) if (bits[i]) todo[i / 8] |= (byte)(128 >> (i % 8));
        int nb = V[v][1] + V[v][3], ec = V[v][0], pos = 0; var D = new byte[nb][]; var E = new byte[nb][];
        for (int i = 0; i < nb; i++) { int l = V[v][2] + (i >= V[v][1] ? 1 : 0); D[i] = new byte[l]; Array.Copy(todo, pos, D[i], 0, l); pos += l; E[i] = Correccion(D[i], ec); }
        var sal = new List<byte>(); for (int i = 0; i <= V[v][2]; i++) foreach (var b in D) if (i < b.Length) sal.Add(b[i]); for (int i = 0; i < ec; i++) foreach (var b in E) sal.Add(b[i]);
        int T = 17 + 4 * v; var m = new bool[T, T]; var fijo = new bool[T, T]; Action<int, int, bool> F = (x, y, b) => { if (x < 0 || y < 0 || x >= T || y >= T) return; m[x, y] = b; fijo[x, y] = true; };
        for (int i = 0; i < T; i++) { F(6, i, i % 2 == 0); F(i, 6, i % 2 == 0); }
        foreach (var c in new[] { new[] { 3, 3 }, new[] { T - 4, 3 }, new[] { 3, T - 4 } }) for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++) { int k = Math.Max(Math.Abs(dx), Math.Abs(dy)); F(c[0] + dx, c[1] + dy, k != 2 && k != 4); }
        var al = AL[v]; for (int i = 0; i < al.Length; i++) for (int j = 0; j < al.Length; j++) { if ((i == 0 && j == 0) || (i == 0 && j == al.Length - 1) || (i == al.Length - 1 && j == 0)) continue; for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) F(al[i] + dx, al[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1); }
        Action<int> formato = ma => {   // nivel M = 00
            int d = ma, r = d; for (int i = 0; i < 10; i++) r = (r << 1) ^ ((r >> 9) * 0x537); int b = ((d << 10) | r) ^ 0x5412; Func<int, bool> B = i => ((b >> i) & 1) == 1;
            for (int i = 0; i <= 5; i++) F(8, i, B(i)); F(8, 7, B(6)); F(8, 8, B(7)); F(7, 8, B(8)); for (int i = 9; i < 15; i++) F(14 - i, 8, B(i));
            for (int i = 0; i < 8; i++) F(T - 1 - i, 8, B(i)); for (int i = 8; i < 15; i++) F(8, T - 15 + i, B(i)); F(8, T - 8, true);
        };
        formato(0);
        if (v >= 7) { int r = v; for (int i = 0; i < 12; i++) r = (r << 1) ^ ((r >> 11) * 0x1F25); int b = (v << 12) | r; for (int i = 0; i < 18; i++) { bool q = ((b >> i) & 1) == 1; int a1 = T - 11 + i % 3, b1 = i / 3; F(a1, b1, q); F(b1, a1, q); } }
        int n8 = 0; for (int der = T - 1; der >= 1; der -= 2) { if (der == 6) der = 5; for (int ve = 0; ve < T; ve++) for (int j = 0; j < 2; j++) { int x = der - j; bool sube = ((der + 1) & 2) == 0; int y = sube ? T - 1 - ve : ve; if (!fijo[x, y] && n8 < sal.Count * 8) { m[x, y] = ((sal[n8 >> 3] >> (7 - (n8 & 7))) & 1) == 1; n8++; } } }
        int mejor = 0; long menos = long.MaxValue;
        for (int ma = 0; ma < 8; ma++) { Mascara(m, fijo, ma); formato(ma); long p = Puntaje(m); if (p < menos) { menos = p; mejor = ma; } Mascara(m, fijo, ma); }
        Mascara(m, fijo, mejor); formato(mejor); return m;
    }
    static void Mascara(bool[,] m, bool[,] fijo, int k) {
        int T = m.GetLength(0); for (int y = 0; y < T; y++) for (int x = 0; x < T; x++) {
            if (fijo[x, y]) continue; bool i = k == 0 ? (x + y) % 2 == 0 : k == 1 ? y % 2 == 0 : k == 2 ? x % 3 == 0 : k == 3 ? (x + y) % 3 == 0 : k == 4 ? (x / 3 + y / 2) % 2 == 0 : k == 5 ? x * y % 2 + x * y % 3 == 0 : k == 6 ? (x * y % 2 + x * y % 3) % 2 == 0 : ((x + y) % 2 + x * y % 3) % 2 == 0; m[x, y] ^= i;
        }
    }
    static long Puntaje(bool[,] m) {
        int T = m.GetLength(0), neg = 0; long p = 0;
        for (int d = 0; d < 2; d++) for (int a = 0; a < T; a++) { int l = 0; bool c = false; for (int b = 0; b < T; b++) { bool q = d == 0 ? m[b, a] : m[a, b]; if (b > 0 && q == c) { l++; if (l == 5) p += 3; else if (l > 5) p++; } else { l = 1; c = q; } } }
        for (int y = 0; y < T; y++) for (int x = 0; x < T; x++) { if (m[x, y]) neg++; if (x < T - 1 && y < T - 1 && m[x, y] == m[x + 1, y] && m[x, y] == m[x, y + 1] && m[x, y] == m[x + 1, y + 1]) p += 3; }
        return p + Math.Abs(neg * 20 - T * T * 10) / (T * T) * 10;
    }
}
