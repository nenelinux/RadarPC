// Radar PC — selectores del notch (área, ventana, color) y buscador. Movidos desde NotchEscritorio.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public class SeleccionArea : Form {
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    Bitmap foto; Point ini; bool arrastrando, soloTexto; public Rectangle Elegido = Rectangle.Empty; Rectangle actual = Rectangle.Empty;
    protected override void OnShown(EventArgs e) { base.OnShown(e); try { Activate(); SetForegroundWindow(Handle); Focus(); } catch { } }
    public SeleccionArea(Bitmap foto, Rectangle v, bool soloTexto = false) {
        this.foto = foto; this.soloTexto = soloTexto;
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = v; TopMost = true; ShowInTaskbar = false;
        Cursor = Cursors.Cross; DoubleBuffered = true; KeyPreview = true;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        MouseDown += (s, e) => { if (e.Button == MouseButtons.Right) { Close(); return; } ini = e.Location; arrastrando = true; };
        MouseMove += (s, e) => { if (!arrastrando) return; actual = Rect(ini, e.Location); Invalidate(); };
        MouseUp += (s, e) => { if (!arrastrando) return; arrastrando = false; Elegido = Rect(ini, e.Location); Close(); };
    }
    static Rectangle Rect(Point a, Point b) { return new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.DrawImageUnscaled(foto, 0, 0);
        using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) {
            using (var reg = new Region(ClientRectangle)) { if (actual.Width > 0) reg.Exclude(actual); g.FillRegion(b, reg); }
        }
        if (actual.Width > 0) {
            using (var p = new Pen(Color.White, 2)) g.DrawRectangle(p, actual);
            string tam = actual.Width + " × " + actual.Height;
            using (var f = new Font("Segoe UI Semibold", 10f)) using (var bg = new SolidBrush(Color.FromArgb(200, 20, 20, 22))) using (var bt = new SolidBrush(Color.White)) {
                var sz = g.MeasureString(tam, f); var r = new RectangleF(actual.X, Math.Max(0, actual.Y - sz.Height - 8), sz.Width + 12, sz.Height + 4);
                g.FillRectangle(bg, r); g.DrawString(tam, f, bt, r.X + 6, r.Y + 2);
            }
        } else {
            string msg = Idioma.T(soloTexto ? "Arrastrá sobre el texto que querés copiar  ·  Esc para cancelar" : "Arrastrá para elegir la zona a capturar  ·  Esc para cancelar");
            using (var f = new Font("Segoe UI Semibold", 13f)) using (var bg = new SolidBrush(Color.FromArgb(210, 20, 20, 22))) using (var bt = new SolidBrush(Color.White)) {
                var sz = g.MeasureString(msg, f); var pr = Screen.PrimaryScreen.Bounds;
                var r = new RectangleF(pr.X - Bounds.X + (pr.Width - sz.Width) / 2 - 16, pr.Y - Bounds.Y + 60, sz.Width + 32, sz.Height + 16);
                g.FillRectangle(bg, r); g.DrawString(msg, f, bt, r.X + 16, r.Y + 8);
            }
        }
    }
}


// Elegir una ventana: la pantalla queda congelada, se resalta la ventana bajo el mouse y un clic la captura
public class SeleccionVentana : Form {
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    class Ven { public IntPtr H; public Rectangle R; public string Titulo; }

    Bitmap foto; Rectangle virt; List<Ven> ventanas = new List<Ven>(); Ven encima;
    public IntPtr Elegida = IntPtr.Zero; public Rectangle Rect;
    protected override void OnShown(EventArgs e) { base.OnShown(e); try { Activate(); SetForegroundWindow(Handle); Focus(); } catch { } }
    public SeleccionVentana(Bitmap foto, Rectangle v) {
        this.foto = foto; virt = v;
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = v; TopMost = true; ShowInTaskbar = false;
        Cursor = Cursors.Hand; DoubleBuffered = true; KeyPreview = true;
        Listar();
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        MouseMove += (s, e) => { var p = new Point(e.X + virt.X, e.Y + virt.Y); var n = ventanas.FirstOrDefault(w => w.R.Contains(p)); if (n != encima) { encima = n; Invalidate(); } };
        MouseDown += (s, e) => {
            if (e.Button == MouseButtons.Right) { Close(); return; }
            if (encima != null) { Elegida = encima.H; Rect = encima.R; Close(); }
        };
    }
    void Listar() {
        uint yo = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        EnumWindows((h, l) => {
            try {
                if (!IsWindowVisible(h) || IsIconic(h)) return true;
                uint pid; GetWindowThreadProcessId(h, out pid); if (pid == yo) return true;
                int ex = GetWindowLong(h, -20); if ((ex & 0x80) != 0) return true;           // ventanas de herramientas
                int oculta; if (DwmGetWindowAttribute(h, 14, out oculta, 4) == 0 && oculta != 0) return true;   // ocultas por Windows
                var sb = new System.Text.StringBuilder(256); GetWindowText(h, sb, 256); string tit = sb.ToString();
                if (tit == "" || tit == "Program Manager") return true;
                RECT r; if (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0) GetWindowRect(h, out r);
                var rc = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
                if (rc.Width < 40 || rc.Height < 30) return true;
                ventanas.Add(new Ven { H = h, R = rc, Titulo = tit });
            } catch { }
            return true;   // en orden: la de arriba primero
        }, IntPtr.Zero);
    }
    // Intenta capturar la ventana completa aunque esté tapada; si no se puede, recorta de la pantalla
    public static Bitmap CapturarVentana(IntPtr h, Rectangle r, Bitmap foto, Rectangle virt) {
        try {
            RECT wr; GetWindowRect(h, out wr);
            var completa = Rectangle.FromLTRB(wr.L, wr.T, wr.R, wr.B);
            using (var b = new Bitmap(completa.Width, completa.Height, PixelFormat.Format32bppArgb)) {
                using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); bool ok = PrintWindow(h, dc, 2); g.ReleaseHdc(dc); if (!ok) throw new Exception(); }
                // Sacar el borde invisible: queda solo la ventana que se ve
                var rec = new Rectangle(r.X - completa.X, r.Y - completa.Y, r.Width, r.Height); rec.Intersect(new Rectangle(0, 0, b.Width, b.Height));
                var res = b.Clone(rec, PixelFormat.Format32bppArgb);
                // Si salió toda negra (algunas apps con aceleración), usar la pantalla
                var c1 = res.GetPixel(res.Width / 2, res.Height / 2); var c2 = res.GetPixel(res.Width / 3, res.Height / 3);
                if (c1.ToArgb() == Color.Black.ToArgb() && c2.ToArgb() == Color.Black.ToArgb()) { res.Dispose(); throw new Exception(); }
                return res;
            }
        } catch {
            var rc = new Rectangle(r.X - virt.X, r.Y - virt.Y, r.Width, r.Height); rc.Intersect(new Rectangle(0, 0, foto.Width, foto.Height));
            return rc.Width > 0 && rc.Height > 0 ? foto.Clone(rc, foto.PixelFormat) : null;
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.DrawImageUnscaled(foto, 0, 0);
        var resaltada = encima == null ? Rectangle.Empty : new Rectangle(encima.R.X - virt.X, encima.R.Y - virt.Y, encima.R.Width, encima.R.Height);
        using (var b = new SolidBrush(Color.FromArgb(130, 0, 0, 0)))
        using (var reg = new Region(ClientRectangle)) { if (!resaltada.IsEmpty) reg.Exclude(resaltada); g.FillRegion(b, reg); }
        if (encima != null) {
            using (var p = new Pen(Color.FromArgb(80, 170, 255), 3)) g.DrawRectangle(p, resaltada);
            using (var f = new Font("Segoe UI Semibold", 10.5f)) using (var bg = new SolidBrush(Color.FromArgb(220, 15, 15, 18))) using (var bt = new SolidBrush(Color.White)) {
                string t = encima.Titulo.Length > 70 ? encima.Titulo.Substring(0, 70) + "…" : encima.Titulo;
                var sz = g.MeasureString(t, f); var r = new RectangleF(resaltada.X + 8, resaltada.Y + 8, sz.Width + 16, sz.Height + 8);
                g.FillRectangle(bg, r); g.DrawString(t, f, bt, r.X + 8, r.Y + 4);
            }
        }
        string msg = Idioma.T("Hacé clic en la ventana que querés capturar  ·  Esc para cancelar");
        using (var f = new Font("Segoe UI Semibold", 13f)) using (var bg = new SolidBrush(Color.FromArgb(220, 15, 15, 18))) using (var bt = new SolidBrush(Color.White)) {
            var sz = g.MeasureString(msg, f); var pr = Screen.FromPoint(Cursor.Position).Bounds;
            var r = new RectangleF(pr.X - virt.X + (pr.Width - sz.Width) / 2 - 16, pr.Bottom - virt.Y - 90, sz.Width + 32, sz.Height + 16);
            g.FillRectangle(bg, r); g.DrawString(msg, f, bt, r.X + 16, r.Y + 8);
        }
    }
}


// Selector de color con lupa
public class SeleccionColor : Form {
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    Bitmap foto; Point raton; public Color? Elegido;
    protected override void OnShown(EventArgs e) { base.OnShown(e); try { Activate(); SetForegroundWindow(Handle); Focus(); } catch { } }
    public SeleccionColor(Bitmap foto, Rectangle v) {
        this.foto = foto;
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = v; TopMost = true; ShowInTaskbar = false;
        Cursor = Cursors.Cross; DoubleBuffered = true; KeyPreview = true;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        MouseMove += (s, e) => { var ant = raton; raton = e.Location; Invalidate(new Rectangle(ant.X - 10, ant.Y - 10, 220, 240)); Invalidate(new Rectangle(raton.X - 10, raton.Y - 10, 220, 240)); };
        MouseDown += (s, e) => {
            if (e.Button == MouseButtons.Right) { Close(); return; }
            if (raton.X >= 0 && raton.Y >= 0 && raton.X < foto.Width && raton.Y < foto.Height) Elegido = foto.GetPixel(raton.X, raton.Y);
            Close();
        };
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.DrawImage(foto, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
        // Lupa: 15×15 píxeles alrededor del mouse, agrandados 10 veces
        int z = 10, n = 15; var lupa = new Rectangle(raton.X + 22, raton.Y + 22, n * z, n * z);
        if (lupa.Right > Width) lupa.X = raton.X - 22 - lupa.Width; if (lupa.Bottom + 40 > Height) lupa.Y = raton.Y - 22 - lupa.Height - 40;
        g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(foto, lupa, new Rectangle(raton.X - n / 2, raton.Y - n / 2, n, n), GraphicsUnit.Pixel);
        g.PixelOffsetMode = PixelOffsetMode.Default;
        using (var p = new Pen(Color.White, 2)) g.DrawRectangle(p, lupa);
        using (var p = new Pen(Color.FromArgb(220, 0, 0, 0), 1)) g.DrawRectangle(p, lupa.X + (n / 2) * z, lupa.Y + (n / 2) * z, z, z);
        Color c = raton.X >= 0 && raton.Y >= 0 && raton.X < foto.Width && raton.Y < foto.Height ? foto.GetPixel(raton.X, raton.Y) : Color.Black;
        string hex = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        var rt = new Rectangle(lupa.X, lupa.Bottom + 4, lupa.Width, 34);
        using (var b = new SolidBrush(Color.FromArgb(235, 14, 14, 16))) g.FillRectangle(b, rt);
        using (var b = new SolidBrush(c)) g.FillRectangle(b, rt.X + 6, rt.Y + 7, 20, 20);
        using (var p = new Pen(Color.FromArgb(120, 255, 255, 255))) g.DrawRectangle(p, rt.X + 6, rt.Y + 7, 20, 20);
        using (var f = new Font("Segoe UI Semibold", 11f)) using (var b = new SolidBrush(Color.White)) g.DrawString(hex, f, b, rt.X + 32, rt.Y + 6);
    }
}


// ============================================================ ¿hay una ventana debajo del notch?
public static class Debajo {
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int n);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RC r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RC v, int n);
    [StructLayout(LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
    static uint pidPropio = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    static readonly string[] Ignorar = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow" };
    public static bool Hay(Rectangle zona, IntPtr propio) {
        bool hay = false;
        EnumProc f = (h, l) => {
            if (h == propio || !IsWindowVisible(h) || IsIconic(h)) return true;
            uint pid; GetWindowThreadProcessId(h, out pid); if (pid == pidPropio) return true;
            int ex = GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 || (ex & 0x20) != 0) return true;   // herramientas y ventanas "fantasma" (overlays)
            int cl; if (DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) return true;   // ocultas por Windows (otras apps de la tienda, otros escritorios)
            if (GetWindowTextLength(h) == 0) return true;
            var sb = new System.Text.StringBuilder(64); GetClassName(h, sb, 64);
            if (Ignorar.Contains(sb.ToString())) return true;
            RC r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0 && !GetWindowRect(h, out r)) return true;
            if (r.R - r.L < 60 || r.B - r.T < 40) return true;
            if (new Rectangle(r.L, r.T, r.R - r.L, r.B - r.T).IntersectsWith(zona)) { hay = true; return false; }
            return true;
        };
        try { EnumWindows(f, IntPtr.Zero); } catch { }
        GC.KeepAlive(f);
        return hay;
    }
    // ¿Hay una ventana MAXIMIZADA (o a pantalla completa) que llene este monitor?
    public static bool HayMaximizada(Rectangle mon, IntPtr propio) {
        bool hay = false;
        EnumProc f = (h, l) => {
            if (h == propio || !IsWindowVisible(h) || IsIconic(h)) return true;
            uint pid; GetWindowThreadProcessId(h, out pid); if (pid == pidPropio) return true;
            int ex = GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 || (ex & 0x20) != 0) return true;
            int cl; if (DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) return true;
            if (GetWindowTextLength(h) == 0) return true;
            var sb = new System.Text.StringBuilder(64); GetClassName(h, sb, 64);
            if (Ignorar.Contains(sb.ToString())) return true;
            if (!IsZoomed(h)) return true;   // debe estar realmente maximizada (mods como Endless Desktop solo agrandan la ventana, no la maximizan)
            RC r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0 && !GetWindowRect(h, out r)) return true;
            int ww = r.R - r.L, hh = r.B - r.T;
            if (ww < mon.Width * 0.95 || hh < mon.Height * 0.90) return true;   // no llena el monitor
            var inter = Rectangle.Intersect(new Rectangle(r.L, r.T, ww, hh), mon);
            if ((long)inter.Width * inter.Height >= (long)(mon.Width * (long)mon.Height * 0.90)) { hay = true; return false; }
            return true;
        };
        try { EnumWindows(f, IntPtr.Zero); } catch { }
        GC.KeepAlive(f);
        return hay;
    }
}

// ============================================================ notificaciones de Windows (se leen con la accesibilidad de Windows)
public static class AvisosWindows {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr despues, string clase, string titulo);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder sb, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    static readonly string[] Titulos = { "Nueva notificación", "New notification", "Nouvelle notification", "Nova notificação", "Neue Benachrichtigung", "Nuova notifica" };
    public static IntPtr Buscar() {
        IntPtr h = IntPtr.Zero;
        for (int i = 0; i < 40; i++) {
            h = FindWindowEx(IntPtr.Zero, h, "Windows.UI.Core.CoreWindow", null);
            if (h == IntPtr.Zero) break;
            var sb = new System.Text.StringBuilder(64); GetWindowText(h, sb, 64);
            if (!Titulos.Contains(sb.ToString()) || !IsWindowVisible(h)) continue;
            int cl; if (DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) continue;
            return h;
        }
        return IntPtr.Zero;
    }
    static System.Reflection.Assembly uiaC, uiaT;
    // Devuelve los textos del aviso en orden: app, título, cuerpo…
    public static List<string> Leer(IntPtr h) {
        var res = new List<string>();
        try {
            if (uiaC == null) {
                uiaC = System.Reflection.Assembly.Load("UIAutomationClient, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
                uiaT = System.Reflection.Assembly.Load("UIAutomationTypes, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
            }
            var tAE = uiaC.GetType("System.Windows.Automation.AutomationElement");
            object el = tAE.GetMethod("FromHandle").Invoke(null, new object[] { h });
            object verdad = uiaC.GetType("System.Windows.Automation.Condition").GetField("TrueCondition").GetValue(null);
            object desc = Enum.ToObject(uiaT.GetType("System.Windows.Automation.TreeScope"), 4);
            var lista = (System.Collections.IEnumerable)tAE.GetMethod("FindAll").Invoke(el, new[] { desc, verdad });
            var otros = new List<string>();
            foreach (var e in lista) {
                object cur = tAE.GetProperty("Current").GetValue(e, null);
                string nom = cur.GetType().GetProperty("Name").GetValue(cur, null) as string;
                object ct = cur.GetType().GetProperty("ControlType").GetValue(cur, null);
                string tipo = ct == null ? "" : (ct.GetType().GetProperty("ProgrammaticName").GetValue(ct, null) as string ?? "");
                if (string.IsNullOrWhiteSpace(nom)) continue;
                nom = nom.Trim();
                if (tipo == "ControlType.Text") { if (!res.Contains(nom)) res.Add(nom); }
                else if (tipo != "ControlType.Button" && tipo != "ControlType.Window" && !otros.Contains(nom)) otros.Add(nom);
            }
            if (res.Count == 0) res = otros;
        } catch (Exception ex) { Log.Error("avisos de Windows: " + (ex.InnerException ?? ex).Message); }
        return res.Where(z => z.Length < 400).Take(5).ToList();
    }
}

// ============================================================ traductor (MyMemory, gratis y sin cuenta)
public static class Traductor {
    static readonly string[] Es = { " el ", " la ", " los ", " las ", " de ", " que ", " y ", " en ", " por ", " para ", " con ", " una ", " es ", " del ", " se ", " no ", " lo ", " como ", " más ", " pero " };
    static readonly string[] En = { " the ", " and ", " of ", " to ", " is ", " you ", " that ", " it ", " for ", " with ", " this ", " on ", " are ", " be ", " your ", " in ", " not ", " have ", " from ", " or " };
    public static string Detectar(string s) {
        string t = " " + System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}]+", " ") + " ";
        int es = 0, en = 0;
        foreach (var w in Es) es += Contar(t, w);
        foreach (var w in En) en += Contar(t, w);
        foreach (char c in s) if ("áéíóúñ¿¡".IndexOf(char.ToLowerInvariant(c)) >= 0) es += 2;
        return es > en ? "es" : "en";
    }
    static int Contar(string t, string w) { int n = 0, i = 0; while ((i = t.IndexOf(w, i, StringComparison.Ordinal)) >= 0) { n++; i += w.Length - 1; } return n; }
    // Parte el texto en pedazos de menos de 480 letras (el límite del servicio), cortando en frases
    static List<string> Partes(string s) {
        var l = new List<string>(); var sb = new System.Text.StringBuilder();
        foreach (var frase in System.Text.RegularExpressions.Regex.Split(s, @"(?<=[\.\!\?\n])")) {
            string f = frase;
            while (f.Length > 470) { if (sb.Length > 0) { l.Add(sb.ToString()); sb.Clear(); } l.Add(f.Substring(0, 470)); f = f.Substring(470); }
            if (sb.Length + f.Length > 470) { l.Add(sb.ToString()); sb.Clear(); }
            sb.Append(f);
        }
        if (sb.Length > 0) l.Add(sb.ToString());
        return l.Where(z => z.Trim().Length > 0).ToList();
    }
    public static void Traducir(string texto, string de, string a, Action<string, string> fin) {
        System.Threading.ThreadPool.QueueUserWorkItem(_ => {
            try {
                var sb = new System.Text.StringBuilder();
                var js = new System.Web.Script.Serialization.JavaScriptSerializer();
                foreach (var parte in Partes(texto)) {
                    string url = "https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(parte) + "&langpair=" + de + "|" + a;
                    using (var wc = new System.Net.WebClient { Encoding = System.Text.Encoding.UTF8 }) {
                        var d = js.Deserialize<Dictionary<string, object>>(wc.DownloadString(url));
                        var rd = d["responseData"] as Dictionary<string, object>;
                        string tr = rd != null ? rd["translatedText"] as string : null;
                        if (string.IsNullOrEmpty(tr) || tr.Contains("MYMEMORY WARNING")) throw new Exception(tr ?? "sin respuesta");
                        sb.Append(System.Net.WebUtility.HtmlDecode(tr));
                        if (!parte.EndsWith("\n") && !tr.EndsWith(" ")) sb.Append(parte.EndsWith("\n") ? "\n" : " ");
                    }
                }
                fin(sb.ToString().Trim(), null);
            } catch (Exception e) { fin(null, e.Message); }
        });
    }
}


// Pregunta sencilla con un cuadro de texto (para renombrar)
public static class Pregunta {
    public static string Texto(string titulo, string valor) {
        using (var f = new Form { Text = titulo, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen, ClientSize = new Size(360, 110), MaximizeBox = false, MinimizeBox = false, TopMost = true, BackColor = Color.FromArgb(24, 24, 27), ForeColor = Color.White }) {
            var tb = new TextBox { Text = valor, Location = new Point(14, 16), Width = 332, BackColor = Color.FromArgb(37, 38, 43), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 11f) };
            var ok = new Button { Text = Idioma.T("Guardar"), DialogResult = DialogResult.OK, Location = new Point(176, 64), Size = new Size(82, 32), FlatStyle = FlatStyle.Flat };
            var no = new Button { Text = Idioma.T("Cancelar"), DialogResult = DialogResult.Cancel, Location = new Point(264, 64), Size = new Size(82, 32), FlatStyle = FlatStyle.Flat };
            f.Controls.Add(tb); f.Controls.Add(ok); f.Controls.Add(no); f.AcceptButton = ok; f.CancelButton = no;
            return f.ShowDialog() == DialogResult.OK ? tb.Text : null;
        }
    }
}


// Cuadro de texto con foco que se pone sobre la barra de búsqueda del notch (el notch no recibe teclado por sí mismo)
public class BuscadorNotch : Form {
    NotchEscritorio notch; TextBox tb;
    public void Colores(Color fondo, Color letra) { if (BackColor == fondo && tb.ForeColor == letra) return; BackColor = fondo; tb.BackColor = fondo; tb.ForeColor = letra; }
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x8; return cp; } }   // sin borde en la barra
    protected override bool ShowWithoutActivation { get { return false; } }
    public BuscadorNotch(NotchEscritorio n) {
        notch = n; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(24, 24, 27);
        tb = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(24, 24, 27), ForeColor = Color.White, Font = new Font("Segoe UI", 12f) };
        tb.TextChanged += (s, e) => { try { notch.TextoBusqueda(tb.Text); } catch { } };
        tb.KeyDown += (s, e) => {
            if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; try { notch.EscBusqueda(); } catch { } }
            else if (e.KeyCode == Keys.Down) { try { if (notch.NavegarCopiados(1, 0)) e.SuppressKeyPress = true; } catch { } }
            else if (e.KeyCode == Keys.Up) { try { if (notch.NavegarCopiados(-1, 0)) e.SuppressKeyPress = true; } catch { } }
            else if (e.KeyCode == Keys.Right) { try { if (notch.NavegarCopiados(0, 1)) e.SuppressKeyPress = true; } catch { } }
            else if (e.KeyCode == Keys.Left) { try { if (notch.NavegarCopiados(0, -1)) e.SuppressKeyPress = true; } catch { } }
            else if (e.KeyCode == Keys.Enter) { try { if (notch.ElegirCopiadoSeleccionado()) e.SuppressKeyPress = true; } catch { } }
        };
        Deactivate += (s, e) => { try { notch.BusquedaPerdioFoco(); } catch { } };   // clic afuera cierra el notch (búsqueda de archivos)
        Controls.Add(tb);
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
    void ForzarFoco() {
        try {
            uint pidTmp; IntPtr fg = GetForegroundWindow(); uint tidFg = GetWindowThreadProcessId(fg, out pidTmp); uint mio = GetCurrentThreadId();
            if (tidFg != mio) AttachThreadInput(mio, tidFg, true);
            try { BringWindowToTop(Handle); SetForegroundWindow(Handle); Activate(); SetFocus(Handle); tb.Focus(); tb.SelectionStart = tb.TextLength; }
            finally { if (tidFg != mio) AttachThreadInput(mio, tidFg, false); }
        } catch { }
    }
    public void Mostrar() {
        tb.Text = ""; if (!Visible) Show(); BringToFront();
        ForzarFoco();
        try { BeginInvoke((Action)ForzarFoco); } catch { }   // de nuevo tras procesar los mensajes pendientes (clave al venir de un atajo global)
    }
    public void Ocultar() { tb.Text = ""; if (Visible) Hide(); }
}

// Barra para escribir un comando de CMD en la solapa Sistema (Enter ejecuta, Esc limpia/cierra).
public class CmdNotch : Form {
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    NotchEscritorio notch; TextBox tb;
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x8; return cp; } }
    // Trae la ventana al frente aunque la llamada venga de un hook global (salta el bloqueo de foreground de Windows)
    void ForzarFoco() {
        try {
            uint pidTmp; IntPtr fg = GetForegroundWindow(); uint tidFg = GetWindowThreadProcessId(fg, out pidTmp); uint mio = GetCurrentThreadId();
            if (tidFg != mio) AttachThreadInput(mio, tidFg, true);
            try { BringWindowToTop(Handle); SetForegroundWindow(Handle); Activate(); SetFocus(Handle); tb.Focus(); tb.SelectionStart = tb.TextLength; }
            finally { if (tidFg != mio) AttachThreadInput(mio, tidFg, false); }
        } catch { }
    }
    public CmdNotch(NotchEscritorio n) {
        notch = n; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(46, 47, 53);   // mismo gris claro que la barra de CMD de la solapa Sistema
        tb = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(46, 47, 53), ForeColor = Color.White, Font = new Font("Cascadia Mono, Consolas", 12f) };
        tb.TextChanged += (s, e) => { try { notch.CmdTextoCambio(tb.Text); } catch { } };
        tb.KeyDown += (s, e) => {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; try { notch.EjecutarCmd(); tb.Text = ""; } catch { } }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; try { tb.Text = ""; notch.OcultarCmd(); } catch { } }
        };
        Controls.Add(tb);
    }
    public void Mostrar() {
        if (!Visible) Show(); BringToFront();
        ForzarFoco();
        try { BeginInvoke((Action)ForzarFoco); } catch { }   // de nuevo tras procesar los mensajes pendientes
    }
    public void Ocultar() { if (Visible) Hide(); }
    public void Limpiar() { tb.Text = ""; }
    Color colorActual = Color.Empty;
    // Tiñe el cuadro del CMD igual que los botones (wallpaper o color fijo)
    public void FijarColor(Color c, Color letra) { if (c == colorActual && (tb == null || tb.ForeColor == letra)) return; colorActual = c; try { BackColor = c; if (tb != null) { tb.BackColor = c; tb.ForeColor = letra; } } catch { } }
}

// Ventana flotante tipo tooltip: muestra la vista previa de una imagen copiada al lado del cursor.
// Es click-through (WS_EX_TRANSPARENT) y no se activa, así no roba el hover ni el foco al notch.
public class VistaPrevia : Form {
    Bitmap img; string etiqueta = "";
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x8000000 | 0x20; return cp; } }   // tool, no-activate, transparente al mouse
    protected override bool ShowWithoutActivation { get { return true; } }
    public VistaPrevia() {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(22, 23, 27); DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
    }
    public void Mostrar(Bitmap b, string txt, Point cursorScr) {
        if (b == null) { Ocultar(); return; }
        img = b; etiqueta = txt ?? "";
        float maxW = 460, maxH = 430;
        float k = Math.Min(Math.Min(maxW / b.Width, maxH / b.Height), 1.6f);
        int iw = Math.Max(1, (int)(b.Width * k)), ih = Math.Max(1, (int)(b.Height * k));
        int pad = 10, w = iw + pad * 2, h = ih + pad * 2 + 22;
        var wa = Screen.FromPoint(cursorScr).WorkingArea;
        int x = cursorScr.X + 24, y = cursorScr.Y + 20;
        if (x + w > wa.Right) x = cursorScr.X - w - 20;
        if (x < wa.Left) x = wa.Left + 8;
        if (y + h > wa.Bottom) y = wa.Bottom - h - 8;
        if (y < wa.Top) y = wa.Top + 8;
        Size = new Size(w, h); Location = new Point(x, y);
        try { using (var gp = new GraphicsPath()) { int rad = 14; gp.AddArc(0, 0, rad, rad, 180, 90); gp.AddArc(w - rad, 0, rad, rad, 270, 90); gp.AddArc(w - rad, h - rad, rad, rad, 0, 90); gp.AddArc(0, h - rad, rad, rad, 90, 90); gp.CloseFigure(); Region = new Region(gp); } } catch { }
        if (!Visible) Show();
        BringToFront();
        Invalidate();
    }
    public void Ocultar() { try { if (Visible) Hide(); } catch { } }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using (var b = new SolidBrush(Color.FromArgb(22, 23, 27))) g.FillRectangle(b, 0, 0, Width, Height);
        if (img != null) {
            int pad = 10; var ir = new Rectangle(pad, pad, Width - pad * 2, Height - pad * 2 - 22);
            g.DrawImage(img, ir);
            using (var f = new Font("Segoe UI", 8.5f, FontStyle.Bold)) using (var br = new SolidBrush(Color.FromArgb(205, 210, 218)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(etiqueta, f, br, new RectangleF(6, Height - 20, Width - 12, 18), sf);
        }
        using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255))) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

// Ventana flotante con acciones al pasar el mouse sobre una CARPETA copiada: "Abrir carpeta" y "Copiar ruta".
// A diferencia de la vista previa de fotos, esta SÍ recibe clics; usa un pequeño retardo para poder llevar el mouse hacia ella.
public class AccionCarpeta : Form {
    string ruta = "", nombre = ""; bool esCarpeta = true;
    Rectangle rAbrir, rCarpeta, rCopiar; int hover = -1;
    Bitmap thumb; int thumbH, thumbW; int nameY = 8; bool grande;
    Timer tOcultar; DateTime ocultarEn = DateTime.MaxValue;
    static readonly FontFamily FIco = ObtenerIcoFamily();
    static FontFamily ObtenerIcoFamily() { try { return new FontFamily("Segoe MDL2 Assets"); } catch { return FontFamily.GenericSansSerif; } }
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x8000000; return cp; } }   // tool, no-activate (pero clickeable)
    protected override bool ShowWithoutActivation { get { return true; } }
    public AccionCarpeta() {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(22, 23, 27); DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Size = new Size(234, 130);
        rAbrir = new Rectangle(10, 44, 214, 36); rCopiar = new Rectangle(10, 86, 214, 36);
        tOcultar = new Timer { Interval = 60 }; tOcultar.Tick += (s, e) => { if (DateTime.UtcNow >= ocultarEn) { tOcultar.Stop(); Ocultar(); } };
        MouseEnter += (s, e) => CancelarOcultar();
        MouseLeave += (s, e) => PedirOcultar();
        MouseMove += (s, e) => { int h = rAbrir.Contains(e.Location) ? 0 : (!esCarpeta && rCarpeta.Contains(e.Location)) ? 1 : rCopiar.Contains(e.Location) ? 2 : -1; if (h != hover) { hover = h; Invalidate(); } };
        MouseDown += (s, e) => {
            if (rAbrir.Contains(e.Location)) {
                try {
                    if (esCarpeta) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + ruta + "\"") { UseShellExecute = true });
                    else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ruta) { UseShellExecute = true });   // abre el archivo con su app por defecto
                } catch { }
                Ocultar();
            } else if (!esCarpeta && rCarpeta.Contains(e.Location)) {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + ruta + "\"") { UseShellExecute = true }); } catch { }   // abre la carpeta contenedora y selecciona el archivo
                Ocultar();
            } else if (rCopiar.Contains(e.Location)) { Portapapeles.CopiarRuta(ruta); Ocultar(); }
        };
    }
    public void Mostrar(string rut, string nom, bool carpeta, Point cursorScr) { Mostrar(rut, nom, carpeta, null, false, cursorScr); }
    public void Mostrar(string rut, string nom, bool carpeta, Bitmap mini, Point cursorScr) { Mostrar(rut, nom, carpeta, mini, false, cursorScr); }
    public void Mostrar(string rut, string nom, bool carpeta, Bitmap mini, bool previaGrande, Point cursorScr) {
        if (string.IsNullOrEmpty(rut)) { Ocultar(); return; }
        CancelarOcultar(); ruta = rut; nombre = nom ?? ""; esCarpeta = carpeta; hover = -1; grande = previaGrande && mini != null;
        try { if (thumb != null && thumb != mini) thumb.Dispose(); } catch { }
        thumb = mini;
        // Con miniatura (foto): imagen arriba + botones. Carpeta: 2 botones. Archivo: 3. "grande" = previsualización amplia (imagen del portapapeles).
        if (thumb != null) {
            float capW = grande ? 440f : 214f, capH = grande ? 300f : 150f, capK = grande ? 2f : 1.4f;
            float k = Math.Min(Math.Min(capW / thumb.Width, capH / thumb.Height), capK);
            thumbW = Math.Max(1, (int)(thumb.Width * k)); thumbH = Math.Max(1, (int)(thumb.Height * k));
            int inner = Math.Max(214, thumbW);
            nameY = 10 + thumbH + 6; int btnY = nameY + 30;
            rAbrir = new Rectangle(10, btnY, inner, 36); rCarpeta = new Rectangle(10, btnY + 42, inner, 36); rCopiar = new Rectangle(10, btnY + 84, inner, 36);
            Size = new Size(inner + 20, btnY + 84 + 36 + 10);
        } else if (esCarpeta) { thumbH = 0; nameY = 8; Size = new Size(234, 130); rAbrir = new Rectangle(10, 44, 214, 36); rCopiar = new Rectangle(10, 86, 214, 36); }
        else { thumbH = 0; nameY = 8; Size = new Size(234, 172); rAbrir = new Rectangle(10, 44, 214, 36); rCarpeta = new Rectangle(10, 86, 214, 36); rCopiar = new Rectangle(10, 128, 214, 36); }
        int w = Width, h = Height;
        var wa = Screen.FromPoint(cursorScr).WorkingArea;
        int x = cursorScr.X + 24, y = cursorScr.Y + 20;
        if (x + w > wa.Right) x = cursorScr.X - w - 20;
        if (x < wa.Left) x = wa.Left + 8;
        if (y + h > wa.Bottom) y = wa.Bottom - h - 8;
        if (y < wa.Top) y = wa.Top + 8;
        Location = new Point(x, y);
        try { using (var gp = new GraphicsPath()) { int rad = 14; gp.AddArc(0, 0, rad, rad, 180, 90); gp.AddArc(w - rad, 0, rad, rad, 270, 90); gp.AddArc(w - rad, h - rad, rad, rad, 0, 90); gp.AddArc(0, h - rad, rad, rad, 90, 90); gp.CloseFigure(); Region = new Region(gp); } } catch { }
        if (!Visible) Show();
        BringToFront(); Invalidate();
    }
    public void PedirOcultar() { if (!Visible) return; ocultarEn = DateTime.UtcNow.AddMilliseconds(280); tOcultar.Start(); }
    public void CancelarOcultar() { ocultarEn = DateTime.MaxValue; tOcultar.Stop(); }
    public void Ocultar() { CancelarOcultar(); try { if (Visible) Hide(); } catch { } }
    void Boton(Graphics g, Rectangle r, string glifo, string txt, bool on) {
        using (var gp = Redonda(r, 10)) using (var b = new SolidBrush(on ? Color.FromArgb(52, 54, 60) : Color.FromArgb(37, 38, 43))) g.FillPath(b, gp);
        try { using (var fi = new Font(FIco, 12f)) using (var br = new SolidBrush(Color.FromArgb(230, 232, 236))) using (var sf = new StringFormat { LineAlignment = StringAlignment.Center }) g.DrawString(glifo, fi, br, new RectangleF(r.X + 14, r.Y, 24, r.Height), sf); } catch { }
        using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold)) using (var br = new SolidBrush(Color.White)) using (var sf = new StringFormat { LineAlignment = StringAlignment.Center }) g.DrawString(txt, f, br, new RectangleF(r.X + 44, r.Y, r.Width - 50, r.Height), sf);
    }
    static GraphicsPath Redonda(Rectangle r, int rad) { var p = new GraphicsPath(); p.AddArc(r.X, r.Y, rad, rad, 180, 90); p.AddArc(r.Right - rad, r.Y, rad, rad, 270, 90); p.AddArc(r.Right - rad, r.Bottom - rad, rad, rad, 0, 90); p.AddArc(r.X, r.Bottom - rad, rad, rad, 90, 90); p.CloseFigure(); return p; }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var b = new SolidBrush(Color.FromArgb(22, 23, 27))) g.FillRectangle(b, 0, 0, Width, Height);
        if (thumb != null) {
            int iw = thumbW > 0 ? thumbW : (int)(thumb.Width * Math.Min(Math.Min(214f / thumb.Width, 150f / thumb.Height), 1.4f));
            int ix = (Width - iw) / 2;
            try { using (var gp = Redonda(new Rectangle(ix, 10, iw, thumbH), 10)) { var cl = g.Clip; g.SetClip(gp); g.DrawImage(thumb, ix, 10, iw, thumbH); g.Clip = cl; } } catch { }
        }
        using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold)) using (var br = new SolidBrush(Color.FromArgb(235, 237, 240)))
        using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            g.DrawString(nombre, f, br, new RectangleF(16, nameY, Width - 28, 26), sf);
        Boton(g, rAbrir, esCarpeta ? "\uE838" : "\uE8E5", Idioma.T(esCarpeta ? "Abrir carpeta" : "Abrir archivo"), hover == 0);
        if (!esCarpeta) Boton(g, rCarpeta, "\uE838", Idioma.T("Abrir carpeta"), hover == 1);
        Boton(g, rCopiar, "\uE8C8", Idioma.T("Copiar ruta"), hover == 2);
        using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255))) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

// Ventanita que aparece mientras se graba la pantalla: botón Terminar y ESC para cancelar.
// Se excluye de la captura con SetWindowDisplayAffinity, así no sale en el video.
public class ControlGrabacion : Form {
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
    const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
    static ControlGrabacion actual;
    Timer tTick; GanchoTecla ganchoEsc; Rectangle rTerminar; bool hover; bool blink; bool arrastrando; Point arrOff;

    public static void Mostrar() {
        try {
            if (actual != null && !actual.IsDisposed) { actual.Reposicionar(); return; }
            actual = new ControlGrabacion();
            actual.Show();
        } catch { }
    }
    public static void Ocultar() { try { if (actual != null && !actual.IsDisposed) actual.Close(); } catch { } actual = null; }

    ControlGrabacion() {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        TopMost = true; DoubleBuffered = true; BackColor = Color.FromArgb(18, 18, 22);
        Size = new Size(300, 62); rTerminar = new Rectangle(200, 14, 86, 34);
        Reposicionar();
        tTick = new Timer { Interval = 500 }; tTick.Tick += (s, e) => { blink = !blink; if (!Grabadora.Grabando) { Ocultar(); return; } Invalidate(); };
        tTick.Start();
        try { ganchoEsc = new GanchoTecla(0x1B, () => { try { Grabadora.Cancelar(); } catch { } }); } catch { }
    }
    void Reposicionar() { try { var s = Capturas.MonitorGrab ?? Screen.FromPoint(Cursor.Position); var wa = s.WorkingArea; Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - 28); } catch { } }
    static GraphicsPath Redonda(Rectangle r, int rad) { var p = new GraphicsPath(); p.AddArc(r.X, r.Y, rad, rad, 180, 90); p.AddArc(r.Right - rad, r.Y, rad, rad, 270, 90); p.AddArc(r.Right - rad, r.Bottom - rad, rad, rad, 0, 90); p.AddArc(r.X, r.Bottom - rad, rad, rad, 90, 90); p.CloseFigure(); return p; }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; return p; } }   // NOACTIVATE | TOOLWINDOW | TOPMOST
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); try { SetWindowDisplayAffinity(Handle, WDA_EXCLUDEFROMCAPTURE); } catch { } }
    protected override void OnFormClosed(FormClosedEventArgs e) { try { if (tTick != null) tTick.Dispose(); } catch { } try { if (ganchoEsc != null) ganchoEsc.Dispose(); } catch { } base.OnFormClosed(e); }

    protected override void OnMouseMove(MouseEventArgs e) {
        if (arrastrando) { Location = new Point(Cursor.Position.X - arrOff.X, Cursor.Position.Y - arrOff.Y); base.OnMouseMove(e); return; }
        bool h = rTerminar.Contains(e.Location); if (h != hover) { hover = h; Invalidate(); }
        Cursor = h ? Cursors.Hand : Cursors.SizeAll; base.OnMouseMove(e);
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (rTerminar.Contains(e.Location)) { try { Grabadora.Detener(); } catch { } Ocultar(); }
        else if (e.Button == MouseButtons.Left) { arrastrando = true; arrOff = e.Location; }   // arrastrar para mover
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { arrastrando = false; base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        int w = Width, h = Height, rad = 18;
        using (var gp = Redonda(new Rectangle(0, 0, w, h), rad)) {
            using (var b = new SolidBrush(Color.FromArgb(18, 18, 22))) g.FillPath(b, gp);
            using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255))) g.DrawPath(pen, gp);
        }
        // punto rojo que titila
        using (var b = new SolidBrush(blink ? Color.FromArgb(255, 70, 70) : Color.FromArgb(120, 40, 40))) g.FillEllipse(b, 14, 19, 13, 13);
        string t = "0:00";
        try { var ts = DateTime.Now - Grabadora.Inicio; t = ts.TotalHours >= 1 ? ((int)ts.TotalHours) + ":" + ts.Minutes.ToString("00") + ":" + ts.Seconds.ToString("00") : ts.Minutes + ":" + ts.Seconds.ToString("00"); } catch { }
        using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold)) using (var b = new SolidBrush(Color.White)) g.DrawString(Idioma.T("Grabando") + "  " + t, f, b, 34, 9);
        using (var f = new Font("Segoe UI", 8.5f)) using (var b = new SolidBrush(Color.FromArgb(150, 155, 165))) g.DrawString(Idioma.T("Esc para cancelar"), f, b, 35, 33);
        // botón Terminar
        using (var gp = Redonda(rTerminar, 10)) {
            using (var b = new SolidBrush(hover ? Color.FromArgb(226, 74, 74) : Color.FromArgb(200, 60, 60))) g.FillPath(b, gp);
        }
        using (var f = new Font("Segoe UI", 10f, FontStyle.Bold)) using (var b = new SolidBrush(Color.White))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(Idioma.T("Terminar"), f, b, rTerminar, sf);
    }
}
