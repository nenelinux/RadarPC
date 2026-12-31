// Radar PC — GIF animado: elige los 255 colores que más se usan y guarda de cada cuadro solo lo que cambió.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

public class GifAnimado : IDisposable {
    readonly int an, al; readonly Stream s; readonly int[] cuenta = new int[32768]; byte[] mapa; byte[] antes; readonly int[] px; bool primero = true; int demora;
    public GifAnimado(Stream destino, int ancho, int alto, double fps) { s = destino; an = ancho; al = alto; px = new int[an * al]; demora = Math.Max(2, (int)Math.Round(100 / fps)); }
    void Bajar(Bitmap b) { var bd = b.LockBits(new Rectangle(0, 0, an, al), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); try { Marshal.Copy(bd.Scan0, px, 0, px.Length); } finally { b.UnlockBits(bd); } }
    static int Quince(int c) { return ((c >> 9) & 0x7C00) | ((c >> 6) & 0x3E0) | ((c >> 3) & 0x1F); }
    // 1) mirar algunos cuadros repartidos para elegir los colores
    public void Muestra(Bitmap b) { Bajar(b); for (int i = 0; i < px.Length; i += 3) cuenta[Quince(px[i])]++; }
    // 2) empezar
    public void Empezar() {
        var cajas = new List<List<int>> { Enumerable.Range(0, 32768).Where(c => cuenta[c] > 0).ToList() }; if (cajas[0].Count == 0) cajas[0].Add(0);
        while (cajas.Count < 255) {   // corte por la mediana: se parte la caja que más error deja
            int cual = -1, eje = 0; double peor = 0;
            for (int i = 0; i < cajas.Count; i++) { if (cajas[i].Count < 2) continue; double n = cajas[i].Sum(c => (double)cuenta[c]); for (int e = 0; e < 3; e++) { int sh = 10 - e * 5, mi = 31, ma = 0; foreach (var c in cajas[i]) { int v = (c >> sh) & 31; if (v < mi) mi = v; if (v > ma) ma = v; } double q = (ma - mi) * (ma - mi) * Math.Sqrt(n); if (q > peor) { peor = q; cual = i; eje = sh; } } }
            if (cual < 0) break;
            var l = cajas[cual].OrderBy(c => (c >> eje) & 31).ToList(); double mitad = l.Sum(c => (double)cuenta[c]) / 2, ac = 0; int k = 0; while (k < l.Count - 1) { ac += cuenta[l[k]]; k++; if (ac >= mitad) break; }
            cajas[cual] = l.GetRange(0, k); cajas.Add(l.GetRange(k, l.Count - k));
        }
        var pal = new byte[768]; int nc = cajas.Count;
        for (int i = 0; i < nc; i++) { double n = 0, r = 0, g = 0, b = 0; foreach (var c in cajas[i]) { double q = Math.Max(1, cuenta[c]); n += q; r += q * ((c >> 10) & 31); g += q * ((c >> 5) & 31); b += q * (c & 31); } pal[i * 3] = (byte)Math.Round(r / n * 255 / 31); pal[i * 3 + 1] = (byte)Math.Round(g / n * 255 / 31); pal[i * 3 + 2] = (byte)Math.Round(b / n * 255 / 31); }
        mapa = new byte[32768];
        for (int c = 0; c < 32768; c++) { int r = ((c >> 10) & 31) * 255 / 31, g = ((c >> 5) & 31) * 255 / 31, b = (c & 31) * 255 / 31, mejor = int.MaxValue; for (int i = 0; i < nc; i++) { int dr = r - pal[i * 3], dg = g - pal[i * 3 + 1], db = b - pal[i * 3 + 2], d = 2 * dr * dr + 4 * dg * dg + 3 * db * db; if (d < mejor) { mejor = d; mapa[c] = (byte)i; } } }
        Txt("GIF89a"); W(an); W(al); s.WriteByte(0xF7); s.WriteByte(0); s.WriteByte(0); s.Write(pal, 0, 768); s.WriteByte(0x21); s.WriteByte(0xFF); s.WriteByte(11); Txt("NETSCAPE2.0"); s.WriteByte(3); s.WriteByte(1); W(0); s.WriteByte(0);
    }
    void Txt(string t) { foreach (char c in t) s.WriteByte((byte)c); }
    void W(int v) { s.WriteByte((byte)v); s.WriteByte((byte)(v >> 8)); }
    // 3) los cuadros, en orden
    public void Cuadro(Bitmap b) {
        Bajar(b); var ix = new byte[px.Length]; for (int i = 0; i < px.Length; i++) ix[i] = mapa[Quince(px[i])];
        int x0 = 0, y0 = 0, x1 = an - 1, y1 = al - 1;
        if (!primero) {
            x0 = an; y0 = al; x1 = -1; y1 = -1;
            for (int y = 0, i = 0; y < al; y++) for (int x = 0; x < an; x++, i++) if (ix[i] != antes[i]) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            if (x1 < 0) { x0 = y0 = x1 = y1 = 0; }   // no cambió nada: un cuadro de un punto, para respetar el tiempo
        }
        s.WriteByte(0x21); s.WriteByte(0xF9); s.WriteByte(4); s.WriteByte(primero ? (byte)4 : (byte)5); W(demora); s.WriteByte(255); s.WriteByte(0);
        s.WriteByte(0x2C); W(x0); W(y0); W(x1 - x0 + 1); W(y1 - y0 + 1); s.WriteByte(0);
        var d = new byte[(x1 - x0 + 1) * (y1 - y0 + 1)]; int k = 0; for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int i = y * an + x; d[k++] = !primero && ix[i] == antes[i] ? (byte)255 : ix[i]; }
        Lzw(d); antes = ix; primero = false;
    }
    readonly int[] tabla = new int[4096 * 256]; readonly byte[] bloque = new byte[255]; int nBloque; int acum, bits;
    void Codigo(int c, int largo) { acum |= c << bits; bits += largo; while (bits >= 8) { bloque[nBloque++] = (byte)acum; acum >>= 8; bits -= 8; if (nBloque == 255) Soltar(); } }
    void Soltar() { if (nBloque == 0) return; s.WriteByte((byte)nBloque); s.Write(bloque, 0, nBloque); nBloque = 0; }
    void Lzw(byte[] d) {
        s.WriteByte(8); acum = 0; bits = 0; nBloque = 0; Array.Clear(tabla, 0, tabla.Length); int largo = 9, sig = 258; Codigo(256, largo); int pre = d[0];
        for (int i = 1; i < d.Length; i++) {
            int cl = (pre << 8) | d[i], v = tabla[cl]; if (v != 0) { pre = v; continue; }
            Codigo(pre, largo);
            if (sig < 4096) { tabla[cl] = sig; if (sig == (1 << largo) && largo < 12) largo++; sig++; }
            else { Codigo(256, largo); Array.Clear(tabla, 0, tabla.Length); largo = 9; sig = 258; }
            pre = d[i];
        }
        Codigo(pre, largo); Codigo(257, largo); if (bits > 0) { bloque[nBloque++] = (byte)acum; acum = 0; bits = 0; } Soltar(); s.WriteByte(0);
    }
    public void Dispose() { if (mapa != null) s.WriteByte(0x3B); s.Flush(); }
}
