// Radar PC — herramientas de captura: aviso después de capturar, editor de imágenes y reconocimiento de texto (OCR)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// ============================================================ OCR con el reconocimiento de texto de Windows 10/11 (sin instalar nada)
public static class Ocr {
    public static Func<string, bool> AlNotch;   // si el notch muestra el texto, no se abre la ventanita
    struct W { public object O; public Type T; public W(object o, Type t) { O = o; T = t; } }
    static MethodInfo asTask;
    static IEnumerable<Type> Tipos(Type t) { yield return t; foreach (var i in t.GetInterfaces()) yield return i; }
    static W Esperar(W op) {
        if (asTask == null) {
            var asm = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            asTask = asm.GetType("System.WindowsRuntimeSystemExtensions").GetMethods()
                .First(m => m.Name == "AsTask" && m.IsGenericMethod && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
        }
        Type ia = Tipos(op.T).First(i => i.IsGenericType && i.Name == "IAsyncOperation`1");
        Type res = ia.GetGenericArguments()[0];
        var t = (Task)asTask.MakeGenericMethod(res).Invoke(null, new[] { op.O });
        if (!t.Wait(15000)) throw new TimeoutException("OCR");
        return new W(t.GetType().GetProperty("Result").GetValue(t, null), res);
    }
    static W Llamar(W w, string m, params object[] a) {
        foreach (var t in Tipos(w.T)) {
            var mi = t.GetMethods().FirstOrDefault(x => x.Name == m && x.GetParameters().Length == a.Length);
            if (mi != null) return new W(mi.Invoke(w.O, a), mi.ReturnType);
        }
        throw new MissingMethodException(w.T.Name, m);
    }
    static W Estatico(Type t, string m, params object[] a) {
        var mi = t.GetMethods().First(x => x.Name == m && x.GetParameters().Length == a.Length);
        return new W(mi.Invoke(null, a), mi.ReturnType);
    }
    static object PropO(W w, string p) { foreach (var t in Tipos(w.T)) { var pi = t.GetProperty(p); if (pi != null) return pi.GetValue(w.O, null); } return null; }

    // Devuelve el texto reconocido (líneas separadas) o lanza una excepción con el motivo
    public static string Leer(Bitmap b) {
        string tmp = Path.Combine(Path.GetTempPath(), "radarpc_ocr_" + Guid.NewGuid().ToString("N") + ".png");
        // El OCR lee mejor con texto más grande: si la imagen es chica, se agranda al doble
        using (var big = b.Width < 1200 && b.Height < 1200 ? new Bitmap(b, b.Width * 2, b.Height * 2) : new Bitmap(b)) big.Save(tmp, ImageFormat.Png);
        try {
            var tFile = Type.GetType("Windows.Storage.StorageFile, Windows.Storage, ContentType=WindowsRuntime", true);
            var tMode = Type.GetType("Windows.Storage.FileAccessMode, Windows.Storage, ContentType=WindowsRuntime", true);
            var tDec = Type.GetType("Windows.Graphics.Imaging.BitmapDecoder, Windows.Graphics, ContentType=WindowsRuntime", true);
            var tOcr = Type.GetType("Windows.Media.Ocr.OcrEngine, Windows.Foundation.UniversalApiContract, ContentType=WindowsRuntime", false)
                    ?? Type.GetType("Windows.Media.Ocr.OcrEngine, Windows.Media, ContentType=WindowsRuntime", true);
            var archivo = Esperar(Estatico(tFile, "GetFileFromPathAsync", tmp));
            var flujo = Esperar(Llamar(archivo, "OpenAsync", Enum.ToObject(tMode, 0)));
            var dec = Esperar(Estatico(tDec, "CreateAsync", flujo.O));
            var tPix = Type.GetType("Windows.Graphics.Imaging.BitmapPixelFormat, Windows.Graphics, ContentType=WindowsRuntime", true);
            var tAlfa = Type.GetType("Windows.Graphics.Imaging.BitmapAlphaMode, Windows.Graphics, ContentType=WindowsRuntime", true);
            W sb;
            try { sb = Esperar(Llamar(dec, "GetSoftwareBitmapAsync", Enum.ToObject(tPix, 87), Enum.ToObject(tAlfa, 0))); }   // Bgra8, premultiplicado
            catch { sb = Esperar(Llamar(dec, "GetSoftwareBitmapAsync")); }
            var motor = Estatico(tOcr, "TryCreateFromUserProfileLanguages");
            if (motor.O == null) throw new Exception(Idioma.T("Windows no tiene instalado el reconocimiento de texto para tu idioma."));
            var res = Esperar(Llamar(motor, "RecognizeAsync", sb.O));
            var lineas = PropO(res, "Lines") as System.Collections.IEnumerable;
            var sbTxt = new System.Text.StringBuilder();
            if (lineas != null) foreach (var l in lineas) { var pi = l.GetType().GetProperty("Text"); string tx = pi != null ? (string)pi.GetValue(l, null) : null;
                if (tx == null) foreach (var it in l.GetType().GetInterfaces()) { var p2 = it.GetProperty("Text"); if (p2 != null) { tx = (string)p2.GetValue(l, null); break; } }
                if (tx != null) sbTxt.AppendLine(tx); }
            string txt = sbTxt.ToString().Trim();
            if (txt == "") { var t2 = PropO(res, "Text"); txt = t2 == null ? "" : t2.ToString(); }
            try { var d = flujo.O as IDisposable; if (d != null) d.Dispose(); } catch { }
            return txt;
        } finally { try { File.Delete(tmp); } catch { } }
    }
    // Reconoce en segundo plano y muestra el resultado (el texto queda copiado)
    public static void LeerYMostrar(Bitmap b, Control dueno) {
        var copia = new Bitmap(b);
        ThreadPool.QueueUserWorkItem(_ => {
            string txt = null, error = null;
            try { txt = Leer(copia); } catch (Exception e) { error = (e.InnerException ?? e).Message; Log.Error("OCR: " + error); } finally { copia.Dispose(); }
            Action mostrar = () => {
                if (error != null) { MessageBox.Show(Idioma.T("No pude leer el texto:") + "\n" + error, "Radar PC", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (string.IsNullOrWhiteSpace(txt)) { if (Capturas.Avisar != null) Capturas.Avisar(Idioma.T("No encontré texto en esa zona.")); return; }
                try { Clipboard.SetText(txt); } catch { }
                if (AlNotch != null && AlNotch(txt)) return;
                new TextoReconocido(txt).Show();
            };
            try { if (dueno != null && dueno.IsHandleCreated) dueno.BeginInvoke(mostrar); else Capturas.EnUI(mostrar); } catch { }
        });
    }
}

// Ventanita con el texto reconocido (ya copiado), para revisarlo o copiar solo una parte
public class TextoReconocido : Form {
    public TextoReconocido(string txt) {
        Text = Idioma.T("Texto reconocido"); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; Size = new Size(560, 420); BackColor = Color.FromArgb(12, 12, 14); ForeColor = Color.White; Font = new Font("Segoe UI", 10f);
        TopMost = true;
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        var lbl = new Label { Text = "✓  " + Idioma.T("Copiado al portapapeles. Podés editarlo antes de copiarlo de nuevo."), Dock = DockStyle.Top, Height = 34, ForeColor = Color.FromArgb(120, 220, 140), Padding = new Padding(12, 8, 0, 0) };
        var tb = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Text = txt.Replace("\r\n", "\n").Replace("\n", "\r\n"), BackColor = Color.FromArgb(24, 24, 27), ForeColor = Color.White, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 11f) };
        var abajo = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = BackColor };
        var copiar = new BotonBonito { Text = Idioma.T("Copiar"), Size = new Size(120, 36), Location = new Point(Width - 300, 9), Anchor = AnchorStyles.Right | AnchorStyles.Top, Color1 = ColorTranslator.FromHtml("#2FA8E8"), Color2 = ColorTranslator.FromHtml("#7C6CFF") };
        copiar.Click += (s, e) => { try { Clipboard.SetText(tb.SelectionLength > 0 ? tb.SelectedText : tb.Text); } catch { } };
        var cerrar = new BotonBonito { Text = Idioma.T("Cerrar"), Size = new Size(120, 36), Location = new Point(Width - 166, 9), Anchor = AnchorStyles.Right | AnchorStyles.Top, Color1 = Color.FromArgb(37, 38, 43), Color2 = Color.FromArgb(37, 38, 43), SinBrillo = true, Contorno = Color.FromArgb(60, 62, 70), ForeColor = Color.White };
        cerrar.Click += (s, e) => Close();
        string origen = Traductor.Detectar(txt);
        var traducir = new BotonBonito { Text = Idioma.T(origen == "es" ? "Traducir al inglés" : "Traducir al español"), Size = new Size(170, 36), Location = new Point(14, 9), Anchor = AnchorStyles.Left | AnchorStyles.Top, Color1 = Color.FromArgb(37, 38, 43), Color2 = Color.FromArgb(37, 38, 43), SinBrillo = true, Contorno = Color.FromArgb(60, 62, 70), ForeColor = Color.White };
        traducir.Click += (s, e) => {
            traducir.Enabled = false; traducir.Text = Idioma.T("Traduciendo…");
            Traductor.Traducir(tb.Text, origen, origen == "es" ? "en" : "es", (res, err) => {
                try { BeginInvoke((Action)(() => {
                    if (err != null) { traducir.Enabled = true; traducir.Text = Idioma.T("No se pudo traducir"); return; }
                    tb.Text = res.Replace("\r\n", "\n").Replace("\n", "\r\n"); traducir.Text = "✓ " + Idioma.T("Traducido");
                    try { Clipboard.SetText(res); } catch { }
                })); } catch { }
            });
        };
        abajo.Controls.Add(copiar); abajo.Controls.Add(cerrar); abajo.Controls.Add(traducir);
        var marco = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4), BackColor = Color.FromArgb(24, 24, 27) }; marco.Controls.Add(tb);
        Controls.Add(marco); Controls.Add(abajo); Controls.Add(lbl);
    }
}

// ============================================================ Aviso después de capturar: miniatura + Editar / Texto / Carpeta / Borrar
public class VistaCaptura : Form {
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
    static VistaCaptura actual;
    string ruta; Bitmap mini; System.Windows.Forms.Timer cierre; DateTime hasta;
    List<KeyValuePair<Rectangle, string>> botones = new List<KeyValuePair<Rectangle, string>>(); string encima = null;
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x8; return cp; } }
    public static void Mostrar(string ruta, Screen s) {
        if (actual != null && !actual.IsDisposed) actual.Close();
        actual = new VistaCaptura(ruta, s); actual.Show();
    }
    VistaCaptura(string ruta, Screen s) {
        this.ruta = ruta;
        using (var b = Image.FromFile(ruta)) {
            float k = Math.Min(200f / b.Width, 112f / b.Height);
            mini = new Bitmap(b, Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k)));
        }
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; DoubleBuffered = true;
        BackColor = Color.Black; Size = new Size(540, 140);
        Location = new Point(s.Bounds.Left + (s.Bounds.Width - Width) / 2, s.Bounds.Top + 56);
        Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, Width + 1, Height + 1, 28, 28));
        int x = 236, y = 66;
        foreach (var b in new[] { new[] { "editar", "\uE70F", "Editar" }, new[] { "texto", "\uE8D2", "Texto" }, new[] { "carpeta", "\uE838", "Carpeta" }, new[] { "borrar", "\uE74D", "Borrar" } }) {
            botones.Add(new KeyValuePair<Rectangle, string>(new Rectangle(x, y, 68, 58), string.Join("|", b))); x += 74;
        }
        botones.Add(new KeyValuePair<Rectangle, string>(new Rectangle(Width - 38, 10, 28, 28), "cerrar|\uE711|"));
        MouseMove += (s2, e) => { string n = null; foreach (var b in botones) if (b.Key.Contains(e.Location)) n = b.Value; if (n != encima) { encima = n; Cursor = n != null ? Cursors.Hand : Cursors.Default; Invalidate(); } hasta = DateTime.UtcNow.AddSeconds(6); };
        MouseLeave += (s2, e) => { encima = null; Invalidate(); };
        MouseClick += (s2, e) => { foreach (var b in botones) if (b.Key.Contains(e.Location)) { Accion(b.Value.Split('|')[0]); return; } if (new Rectangle(14, 14, 200, 112).Contains(e.Location)) Accion("editar"); };
        hasta = DateTime.UtcNow.AddSeconds(8);
        cierre = new System.Windows.Forms.Timer { Interval = 250 };
        cierre.Tick += (s2, e) => { if (DateTime.UtcNow > hasta && !Bounds.Contains(Cursor.Position)) Close(); };
        cierre.Start();
        FormClosed += (s2, e) => { cierre.Stop(); mini.Dispose(); if (actual == this) actual = null; };
    }
    void Accion(string a) {
        switch (a) {
            case "editar": Close(); EditorCaptura.Abrir(ruta); break;
            case "texto": using (var b = new Bitmap(ruta)) Ocr.LeerYMostrar(b, this); hasta = DateTime.UtcNow.AddSeconds(3); break;
            case "carpeta": try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + ruta + "\""); } catch { } Close(); break;
            case "borrar": try { File.Delete(ruta); Clipboard.Clear(); } catch { } if (Capturas.Avisar != null) Capturas.Avisar(Idioma.T("Captura borrada.")); Close(); break;
            case "cerrar": Close(); break;
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var p = new Pen(Color.FromArgb(45, 45, 50))) g.DrawPath(p, Redondo(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 14));
        // Miniatura
        var rm = new RectangleF(14 + (200 - mini.Width) / 2f, 14 + (112 - mini.Height) / 2f, mini.Width, mini.Height);
        using (var p = Redondo(rm, 8)) { var c = g.Clip; g.SetClip(p); g.DrawImage(mini, rm); g.Clip = c; using (var pn = new Pen(Color.FromArgb(60, 255, 255, 255))) g.DrawPath(pn, p); }
        using (var f = new Font("Segoe UI Semibold", 11.5f)) using (var b = new SolidBrush(Color.White)) g.DrawString(Idioma.T("Captura guardada y copiada"), f, b, 232, 16);
        using (var f = new Font("Segoe UI", 9f)) using (var b = new SolidBrush(Color.FromArgb(150, 154, 162))) g.DrawString(Path.GetFileName(ruta), f, b, 234, 40);
        string fi = Fuente();
        foreach (var bt in botones) {
            var pp = bt.Value.Split('|'); bool on = encima == bt.Value; var r = bt.Key;
            if (pp[0] == "cerrar") { using (var f = new Font(fi, 11f)) using (var b = new SolidBrush(on ? Color.White : Color.FromArgb(140, 140, 148))) Centro(g, pp[1], f, b, r); continue; }
            Color col = pp[0] == "borrar" ? Color.FromArgb(235, 80, 80) : pp[0] == "editar" ? Color.FromArgb(80, 170, 255) : pp[0] == "texto" ? Color.FromArgb(80, 210, 140) : Color.FromArgb(240, 190, 70);
            using (var p = Redondo(r, 12)) using (var b = new SolidBrush(on ? Color.FromArgb(38, 38, 42) : Color.FromArgb(22, 22, 25))) g.FillPath(b, p);
            using (var f = new Font(fi, 15f)) using (var b = new SolidBrush(col)) Centro(g, pp[1], f, b, new Rectangle(r.X, r.Y + 4, r.Width, 28));
            using (var f = new Font("Segoe UI", 8.5f)) using (var b = new SolidBrush(Color.White)) Centro(g, Idioma.T(pp[2]), f, b, new Rectangle(r.X, r.Y + 32, r.Width, 20));
        }
    }
    internal static string Fuente() {
        using (var fc = new System.Drawing.Text.InstalledFontCollection()) return fc.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    }
    static void Centro(Graphics g, string s, Font f, Brush b, Rectangle r) { using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(s, f, b, r, sf); }
    internal static GraphicsPath Redondo(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }
}

// ============================================================ Editor de capturas (estilo ShareX: cada cosa que agregás se puede volver a mover, cambiar o editar)
public class EditorCaptura : Form {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    public static void Abrir(string ruta) {
        try {
            var f = new EditorCaptura(ruta);
            f.StartPosition = FormStartPosition.CenterScreen; f.WindowState = FormWindowState.Normal;
            f.Show(); f.Activate(); f.BringToFront();
            f.TopMost = true; f.TopMost = false;   // lo trae al frente aunque se haya abierto desde el notch
            try { SetForegroundWindow(f.Handle); } catch { }
        } catch (Exception e) { Log.Error("editor: " + e.Message); }
    }

    class Obj {
        public string T; public RectangleF R; public PointF A, B; public List<PointF> P = new List<PointF>();
        public Color C, F = Color.Empty; public float G = 4, Tam = 28; public string Texto = ""; public int N; public bool Negrita = true;
        public PointF Cola; public bool ColaSet;   // punta de la flecha del globo (se puede arrastrar)
        public Obj Clon() { var o = (Obj)MemberwiseClone(); o.P = new List<PointF>(P); return o; }
        public bool EsLinea { get { return T == "linea" || T == "flecha"; } }
        public bool EsTrazo { get { return T == "lapiz" || T == "resaltar"; } }
        public bool EsTexto { get { return T == "texto" || T == "globo"; } }
        public RectangleF Caja() {
            if (EsLinea) return Norm(A, B);
            if (EsTrazo && P.Count > 0) { float l = P.Min(p => p.X), t = P.Min(p => p.Y); return new RectangleF(l, t, P.Max(p => p.X) - l, P.Max(p => p.Y) - t); }
            return R;
        }
        public void Mover(float dx, float dy) {
            R.Offset(dx, dy); A = new PointF(A.X + dx, A.Y + dy); B = new PointF(B.X + dx, B.Y + dy);
            if (ColaSet) Cola = new PointF(Cola.X + dx, Cola.Y + dy);
            for (int i = 0; i < P.Count; i++) P[i] = new PointF(P[i].X + dx, P[i].Y + dy);
        }
    }
    class Estado { public Bitmap B; public List<Obj> L; }
    static RectangleF Norm(PointF a, PointF b) { return new RectangleF(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)); }

    string ruta; Bitmap baseImg; List<Obj> objs = new List<Obj>(); Obj sel;
    Stack<Estado> deshacer = new Stack<Estado>(); List<Bitmap> todas = new List<Bitmap>();
    string herramienta = "flecha"; Color color = Color.FromArgb(235, 60, 60), relleno = Color.Empty; float grosor = 4, tamLetra = 28; int proximoN = 1; bool negrita = true;
    Panel lienzo, barra, props; bool cambios = false; float k1;
    string arrastre; PointF pIni; Obj nuevo;
    float zoom = 1f; PointF pan; bool paneando, espacio; Point panDesde; PointF panBase; Label lblZoom;
    TextBox tb; Obj editando; bool editandoNuevo; bool cerrado;
    List<KeyValuePair<Control, string>> botonesHerr = new List<KeyValuePair<Control, string>>();
    static readonly Color[] Colores = { Color.FromArgb(235, 60, 60), Color.FromArgb(255, 140, 30), Color.FromArgb(255, 200, 40), Color.FromArgb(60, 200, 110), Color.FromArgb(50, 150, 255), Color.FromArgb(180, 90, 255), Color.FromArgb(255, 80, 160), Color.White, Color.FromArgb(128, 128, 128), Color.Black };
    static readonly Color cBarra = Color.FromArgb(28, 28, 32), cSel = ColorTranslator.FromHtml("#0A84FF");
    Panel swColor, swRelleno; NumericUpDown nuNum; Control btNegrita;

    EditorCaptura(string ruta) {
        this.ruta = ruta;
        using (var b = Image.FromFile(ruta)) baseImg = new Bitmap(b);
        todas.Add(baseImg);
        k1 = Math.Max(1f, baseImg.Width / 1400f); grosor = 4; tamLetra = 28;
        Text = Idioma.T("Editar captura") + " — " + Path.GetFileName(ruta); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen; BackColor = Color.Black; ForeColor = Color.White; Font = new Font("Segoe UI", 9.5f); KeyPreview = true;
        var area = Screen.PrimaryScreen.WorkingArea;
        Size = new Size(Math.Min(area.Width - 60, Math.Max(1320, baseImg.Width + 80)), Math.Min(area.Height - 60, Math.Max(680, baseImg.Height + 200)));
        HandleCreated += (s, e) => Dwm.Estilo(Handle, true, "mica", false);
        barra = new DoblePanel { Dock = DockStyle.Top, Height = 54, BackColor = Color.FromArgb(14, 14, 16) };
        props = new DoblePanel { Dock = DockStyle.Top, Height = 46, BackColor = Color.FromArgb(14, 14, 16) };
        lienzo = new DoblePanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 18, 21), Cursor = Cursors.Cross };
        Controls.Add(lienzo); Controls.Add(props); Controls.Add(barra);
        ArmarBarra(); ArmarProps();
        lienzo.Paint += Dibujar;
        lienzo.MouseDown += Abajo; lienzo.MouseMove += Mover; lienzo.MouseUp += Arriba; lienzo.MouseDoubleClick += DobleClic;
        lienzo.Resize += (s, e) => { LimitarPan(); lienzo.Invalidate(); };
        lienzo.MouseEnter += (s, e) => { if (tb == null && !lienzo.Focused) lienzo.Focus(); };
        MouseWheel += (s, e) => { if (tb != null) return; var pt = lienzo.PointToClient(Cursor.Position); if (lienzo.ClientRectangle.Contains(pt)) FijarZoom(zoom * (e.Delta > 0 ? 1.2f : 1f / 1.2f), pt); };
        lienzo.MouseWheel += (s, e) => { if (tb != null) return; FijarZoom(zoom * (e.Delta > 0 ? 1.2f : 1f / 1.2f), e.Location); };
        KeyDown += (s, e) => {
            if (tb != null) return;
            if (e.KeyCode == Keys.Space && !espacio && arrastre == null) { espacio = true; lienzo.Cursor = Cursors.Hand; e.Handled = true; return; }
            if (e.Control && (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add)) { FijarZoom(zoom * 1.25f, lienzo.ClientRectangle.Location + new Size(lienzo.Width / 2, lienzo.Height / 2)); e.Handled = true; return; }
            if (e.Control && (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract)) { FijarZoom(zoom / 1.25f, lienzo.ClientRectangle.Location + new Size(lienzo.Width / 2, lienzo.Height / 2)); e.Handled = true; return; }
            if (e.Control && (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0)) { zoom = 1f; pan = PointF.Empty; if (lblZoom != null) lblZoom.Text = "100%"; lienzo.Invalidate(); e.Handled = true; return; }
            if (e.Control && e.KeyCode == Keys.Z) { Deshacer(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.C) { Copiar(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.S) { Guardar(); e.Handled = true; }
            else if ((e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back) && sel != null) { Snapshot(); objs.Remove(sel); sel = null; cambios = true; lienzo.Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Escape) { sel = null; lienzo.Invalidate(); }
            else if ((e.KeyCode == Keys.F2 || e.KeyCode == Keys.Enter) && sel != null && sel.EsTexto) { EditarTexto(sel, false); e.Handled = true; }
            else if (sel != null && (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)) {
                float d = e.Shift ? 10 : 1; Snapshot();
                sel.Mover(e.KeyCode == Keys.Left ? -d : e.KeyCode == Keys.Right ? d : 0, e.KeyCode == Keys.Up ? -d : e.KeyCode == Keys.Down ? d : 0);
                cambios = true; lienzo.Invalidate(); e.Handled = true;
            }
        };
        KeyUp += (s, e) => { if (e.KeyCode == Keys.Space && espacio) { espacio = false; if (!paneando) lienzo.Cursor = herramienta == "seleccionar" ? Cursors.Default : Cursors.Cross; } };
        FormClosing += (s, e) => {
            if (tb != null) FijarTexto();
            if (!cambios) return;
            var r = MessageBox.Show(this, Idioma.T("¿Guardar los cambios en la captura?"), "Radar PC", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) e.Cancel = true; else if (r == DialogResult.Yes) Guardar();
        };
        FormClosed += (s, e) => { cerrado = true; foreach (var b in todas) try { b.Dispose(); } catch { } };
    }

    // ---------------------------------------------------------------- barras (como ShareX)
    Control BotonIcono(Panel donde, ref int x, string clave, string tip, Action<Graphics, Rectangle, Color> pinta, Action click) {
        var p = new DoblePanel { Size = new Size(40, 40), Location = new Point(x, (donde.Height - 40) / 2), Cursor = Cursors.Hand, BackColor = donde.BackColor };
        bool sobre = false;
        p.MouseEnter += (s, e) => { sobre = true; p.Invalidate(); }; p.MouseLeave += (s, e) => { sobre = false; p.Invalidate(); };
        p.Paint += (s, e) => {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            bool on = clave != null && clave == herramienta;
            if (on || sobre) using (var gp = VistaCaptura.Redondo(new RectangleF(2, 2, 36, 36), 8)) using (var b = new SolidBrush(on ? cSel : Color.FromArgb(40, 255, 255, 255))) g.FillPath(b, gp);
            pinta(g, new Rectangle(0, 0, 40, 40), Color.White);
        };
        p.Click += (s, e) => click();
        new ToolTip().SetToolTip(p, Idioma.T(tip));
        donde.Controls.Add(p); x += 42;
        if (clave != null) botonesHerr.Add(new KeyValuePair<Control, string>(p, clave));
        return p;
    }
    static void Glifo(Graphics g, Rectangle r, string s, float tam, Color c) {
        var tgSuave = g.TextRenderingHint; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        try {
            // Dibujo el icono como vector (relleno de un GraphicsPath) y lo centro por su caja real: queda nítido y sin dientes.
            using (var fam = new FontFamily(VistaCaptura.Fuente())) using (var gp = new GraphicsPath()) {
                gp.AddString(s, fam, 0, tam * 1.35f, PointF.Empty, StringFormat.GenericTypographic);
                var cb = gp.GetBounds();
                if (cb.Width < 0.5f || cb.Height < 0.5f) { using (var f = new Font(VistaCaptura.Fuente(), tam)) using (var b2 = new SolidBrush(c)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(s, f, b2, r, sf); return; }
                var st = g.Save();
                g.TranslateTransform(r.X + r.Width / 2f - (cb.X + cb.Width / 2f), r.Y + r.Height / 2f - (cb.Y + cb.Height / 2f));
                using (var b = new SolidBrush(c)) g.FillPath(b, gp);
                g.Restore(st);
            }
        } finally { g.TextRenderingHint = tgSuave; }
    }
    void Separador(Panel donde, ref int x) {
        int xx = x + 4; var p = new Panel { Size = new Size(1, 24), Location = new Point(xx, (donde.Height - 24) / 2), BackColor = Color.FromArgb(55, 55, 60) };
        donde.Controls.Add(p); x += 10;
    }
    void ArmarBarra() {
        int x = 10;
        Action<string> elegir = h => { herramienta = h; sel = null; foreach (var b in botonesHerr) b.Key.Invalidate(); lienzo.Cursor = h == "mano" ? Cursors.Hand : h == "seleccionar" ? Cursors.Default : (h == "texto" || h == "globo") ? Cursors.IBeam : Cursors.Cross; lienzo.Invalidate(); };
        BotonIcono(barra, ref x, "seleccionar", "Seleccionar y mover", (g, r, c) => {
            using (var b = new SolidBrush(c)) g.FillPolygon(b, new[] { new PointF(14, 10), new PointF(14, 29), new PointF(19, 24), new PointF(23, 31), new PointF(26, 29.5f), new PointF(22.5f, 23), new PointF(29, 22.5f) });
        }, () => elegir("seleccionar"));
        Separador(barra, ref x);
        BotonIcono(barra, ref x, "rect", "Rectángulo", (g, r, c) => { using (var p = new Pen(c, 2f)) g.DrawRectangle(p, 11, 13, 18, 14); }, () => elegir("rect"));
        BotonIcono(barra, ref x, "elipse", "Elipse", (g, r, c) => { using (var p = new Pen(c, 2f)) g.DrawEllipse(p, 11, 12, 18, 16); }, () => elegir("elipse"));
        BotonIcono(barra, ref x, "linea", "Línea", (g, r, c) => { using (var p = new Pen(c, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, 11, 20, 29, 20); }, () => elegir("linea"));
        BotonIcono(barra, ref x, "flecha", "Flecha", (g, r, c) => { FlechaEn(g, new PointF(11, 29), new PointF(29, 11), 2.2f, c); }, () => elegir("flecha"));
        BotonIcono(barra, ref x, "lapiz", "Lápiz", (g, r, c) => Glifo(g, r, "\uED63", 13f, c), () => elegir("lapiz"));
        BotonIcono(barra, ref x, "texto", "Texto (doble clic para editarlo)", (g, r, c) => { using (var f = new Font("Segoe UI", 15f, FontStyle.Bold)) using (var b = new SolidBrush(c)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("T", f, b, r, sf); }, () => elegir("texto"));
        BotonIcono(barra, ref x, "globo", "Texto con fondo", (g, r, c) => {
            using (var gp = VistaCaptura.Redondo(new RectangleF(10, 11, 20, 14), 4)) using (var p = new Pen(c, 2f)) { g.DrawPath(p, gp); g.DrawLines(p, new[] { new PointF(14, 25), new PointF(13, 30), new PointF(19, 25) }); }
        }, () => elegir("globo"));
        BotonIcono(barra, ref x, "numero", "Paso numerado (1, 2, 3…)", (g, r, c) => {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, 10, 10, 20, 20);
            using (var f = new Font("Segoe UI", 10f, FontStyle.Bold)) using (var b = new SolidBrush(Color.FromArgb(28, 28, 32))) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(proximoN.ToString(), f, b, new RectangleF(10, 10.5f, 20, 20), sf);
        }, () => elegir("numero"));
        BotonIcono(barra, ref x, "resaltar", "Resaltador", (g, r, c) => Glifo(g, r, "\uE7E6", 13f, c), () => elegir("resaltar"));
        BotonIcono(barra, ref x, "pixelar", "Pixelar (tapar datos)", (g, r, c) => {
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) using (var b = new SolidBrush(Color.FromArgb((i + j) % 2 == 0 ? 230 : 110, c))) g.FillRectangle(b, 11 + i * 6, 11 + j * 6, 6, 6);
        }, () => elegir("pixelar"));
        BotonIcono(barra, ref x, "recortar", "Recortar", (g, r, c) => Glifo(g, r, "\uE7A8", 13f, c), () => elegir("recortar"));
        BotonIcono(barra, ref x, "mano", "Mover la vista (o mantené espacio / botón central)", (g, r, c) => Glifo(g, r, "\uE7C2", 13f, c), () => elegir("mano"));
        Separador(barra, ref x);
        BotonIcono(barra, ref x, null, "Deshacer (Ctrl+Z)", (g, r, c) => Glifo(g, r, "\uE7A7", 13f, c), () => Deshacer());
        BotonIcono(barra, ref x, null, "Borrar lo seleccionado (Supr)", (g, r, c) => Glifo(g, r, "\uE75C", 13f, c), () => { if (sel != null) { Snapshot(); objs.Remove(sel); sel = null; cambios = true; lienzo.Invalidate(); } });
        BotonIcono(barra, ref x, null, "Copiar el texto de la imagen (OCR)", (g, r, c) => Glifo(g, r, "\uE8C8", 13f, c), () => { using (var f = Final()) Ocr.LeerYMostrar(f, this); });
        BotonIcono(barra, ref x, null, "Eliminar la imagen y cerrar", (g, r, c) => Glifo(g, r, "\uE74D", 13f, Color.FromArgb(235, 90, 90)), () => {
            if (MessageBox.Show(this, Idioma.T("¿Eliminar esta imagen? No se puede deshacer."), "Radar PC", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            try { System.IO.File.Delete(ruta); Clipboard.Clear(); } catch { }
            cambios = false; Close();   // se cierra sin preguntar por cambios (Windows ya muestra su propio aviso)
        });
        Separador(barra, ref x);
        BotonIcono(barra, ref x, null, "Alejar (Ctrl -)", (g, r, c) => Glifo(g, r, "\uE71F", 13f, c), () => FijarZoom(zoom / 1.25f, new Point(lienzo.Width / 2, lienzo.Height / 2)));
        lblZoom = new Label { Text = "100%", AutoSize = false, Size = new Size(46, 20), Location = new Point(x, (barra.Height - 20) / 2), ForeColor = Color.FromArgb(200, 205, 215), BackColor = barra.BackColor, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9.5f) };
        lblZoom.Click += (s2, e2) => { zoom = 1f; pan = PointF.Empty; lblZoom.Text = "100%"; lienzo.Invalidate(); };
        barra.Controls.Add(lblZoom); x += 48;
        BotonIcono(barra, ref x, null, "Acercar (Ctrl +)", (g, r, c) => Glifo(g, r, "\uE8A3", 13f, c), () => FijarZoom(zoom * 1.25f, new Point(lienzo.Width / 2, lienzo.Height / 2)));
        BotonIcono(barra, ref x, null, "Ajustar a la ventana (Ctrl 0)", (g, r, c) => Glifo(g, r, "\uE9A6", 13f, c), () => { zoom = 1f; pan = PointF.Empty; if (lblZoom != null) lblZoom.Text = "100%"; lienzo.Invalidate(); });
        // A la derecha: guardar como, copiar y guardar (iconos planos, mismo diseño que el resto de la barra)
        int xr = 0;
        var como = BotonIcono(barra, ref xr, null, "Guardar como…", (g, r, c) => Glifo(g, r, "\uE792", 13f, c), () => GuardarComo());
        var copiar = BotonIcono(barra, ref xr, null, "Copiar", (g, r, c) => Glifo(g, r, "\uE8C8", 13f, c), () => Copiar());
        var guardar = BotonIcono(barra, ref xr, null, "Guardar", (g, r, c) => Glifo(g, r, "\uE74E", 13f, cSel), () => { Guardar(); Close(); });
        int yb = (barra.Height - 40) / 2;
        foreach (var b in new[] { como, copiar, guardar }) b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        Action ubicar = () => { guardar.Location = new Point(barra.Width - 48, yb); copiar.Location = new Point(barra.Width - 90, yb); como.Location = new Point(barra.Width - 132, yb); };
        barra.Resize += (s, e) => ubicar(); ubicar();
    }
    Label Etiqueta(Panel donde, ref int x, string t) {
        var l = new Label { Text = Idioma.T(t), ForeColor = Color.FromArgb(150, 155, 165), AutoSize = true, BackColor = donde.BackColor };
        l.Location = new Point(x, (donde.Height - 18) / 2); donde.Controls.Add(l); x += TextRenderer.MeasureText(l.Text, l.Font).Width + 2; return l;
    }
    Panel Muestra(Panel donde, ref int x, Func<Color> col, Action<Color> poner, bool permiteNada) {
        var p = new DoblePanel { Size = new Size(46, 30), Location = new Point(x, (donde.Height - 30) / 2), Cursor = Cursors.Hand, BackColor = donde.BackColor };
        p.Paint += (s, e) => {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var gp = VistaCaptura.Redondo(new RectangleF(0, 0, 45, 29), 7)) using (var b = new SolidBrush(cBarra)) g.FillPath(b, gp);
            var c = col(); var rr = new RectangleF(7, 7, 16, 16);
            if (c.IsEmpty) { using (var pn = new Pen(Color.FromArgb(200, 255, 80, 80), 2f)) { g.DrawEllipse(pn, rr); g.DrawLine(pn, rr.X + 3, rr.Bottom - 3, rr.Right - 3, rr.Y + 3); } }
            else using (var b = new SolidBrush(c)) g.FillEllipse(b, rr);
            using (var b = new SolidBrush(Color.FromArgb(150, 155, 165))) g.FillPolygon(b, new[] { new PointF(30, 13), new PointF(38, 13), new PointF(34, 18) });
        };
        p.Click += (s, e) => {
            var m = new ContextMenuStrip { ShowImageMargin = true, BackColor = cBarra, ForeColor = Color.White, RenderMode = ToolStripRenderMode.System };
            if (permiteNada) m.Items.Add(Idioma.T("Sin relleno"), null, (a, b) => poner(Color.Empty));
            foreach (var c in Colores) {
                var cc = c; var bmp = new Bitmap(16, 16);
                using (var g = Graphics.FromImage(bmp)) { g.SmoothingMode = SmoothingMode.AntiAlias; using (var b = new SolidBrush(cc)) g.FillEllipse(b, 1, 1, 14, 14); }
                m.Items.Add(" ", bmp, (a, b) => poner(cc));
            }
            m.Items.Add(Idioma.T("Más colores…"), null, (a, b) => { using (var d = new ColorDialog { FullOpen = true, Color = col().IsEmpty ? Color.Red : col() }) if (d.ShowDialog(this) == DialogResult.OK) poner(d.Color); });
            m.Show(p, new Point(0, p.Height));
        };
        donde.Controls.Add(p); x += 52; return p;
    }
    ComboBox Combo(Panel donde, ref int x, int ancho, IEnumerable<int> valores, int actual, string suf, Action<int> cambio) {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = cBarra, ForeColor = Color.White, Width = ancho, Location = new Point(x, (donde.Height - 24) / 2) };
        foreach (var v in valores) c.Items.Add(v + suf);
        c.SelectedItem = actual + suf; if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0;
        c.SelectedIndexChanged += (s, e) => { int v; if (int.TryParse(c.SelectedItem.ToString().Replace(suf, ""), out v)) cambio(v); lienzo.Focus(); };
        donde.Controls.Add(c); x += ancho + 10; return c;
    }
    void ArmarProps() {
        int x = 14;
        Etiqueta(props, ref x, "Color");
        swColor = Muestra(props, ref x, () => color, c => { color = c; if (sel != null) { Snapshot(); sel.C = c; cambios = true; } Refrescar(); }, false);
        Etiqueta(props, ref x, "Relleno");
        swRelleno = Muestra(props, ref x, () => relleno, c => { relleno = c; if (sel != null && (sel.T == "rect" || sel.T == "elipse")) { Snapshot(); sel.F = c; cambios = true; } Refrescar(); }, true);
        Separador(props, ref x);
        Etiqueta(props, ref x, "Grosor");
        Combo(props, ref x, 64, new[] { 1, 2, 3, 4, 5, 6, 8, 10, 12, 16, 20 }, 4, " px", v => { grosor = v; if (sel != null && !sel.EsTexto && sel.T != "numero") { Snapshot(); sel.G = v * k1; cambios = true; } lienzo.Invalidate(); });
        Etiqueta(props, ref x, "Letra");
        Combo(props, ref x, 70, new[] { 12, 14, 16, 18, 20, 24, 28, 32, 40, 48, 64, 80, 96 }, 28, " pt", v => {
            tamLetra = v;
            if (sel != null && (sel.EsTexto || sel.T == "numero")) { Snapshot(); sel.Tam = v * k1; Medir(sel); cambios = true; }
            lienzo.Invalidate();
        });
        btNegrita = BotonIcono(props, ref x, null, "Negrita", (g, r, c) => {
            if (negrita) using (var gp = VistaCaptura.Redondo(new RectangleF(4, 4, 32, 32), 7)) using (var b = new SolidBrush(cSel)) g.FillPath(b, gp);
            using (var f = new Font("Segoe UI", 13f, FontStyle.Bold)) using (var b = new SolidBrush(c)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("B", f, b, r, sf);
        }, () => { negrita = !negrita; if (sel != null && sel.EsTexto) { Snapshot(); sel.Negrita = negrita; Medir(sel); cambios = true; } btNegrita.Invalidate(); lienzo.Invalidate(); });
        Separador(props, ref x);
        Etiqueta(props, ref x, "Próximo número");
        nuNum = new NumericUpDown { Minimum = 0, Maximum = 999, Value = 1, Width = 56, BackColor = cBarra, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Location = new Point(x, (props.Height - 24) / 2) };
        nuNum.ValueChanged += (s, e) => { proximoN = (int)nuNum.Value; foreach (var b in botonesHerr) b.Key.Invalidate(); };
        props.Controls.Add(nuNum); x += 64;
    }
    void Refrescar() { swColor.Invalidate(); swRelleno.Invalidate(); foreach (var b in botonesHerr) b.Key.Invalidate(); lienzo.Invalidate(); }
    // Al elegir algo, la barra de abajo muestra sus valores
    void Cargar(Obj o) {
        if (o == null) return;
        color = o.C; if (o.T == "rect" || o.T == "elipse") relleno = o.F;
        if (o.EsTexto || o.T == "numero") { tamLetra = (float)Math.Round(o.Tam / k1); negrita = o.Negrita; }
        else if (!o.EsTrazo || o.T == "lapiz") grosor = (float)Math.Round(o.G / k1);
        swColor.Invalidate(); swRelleno.Invalidate(); btNegrita.Invalidate();
    }

    // ---------------------------------------------------------------- vista
    float KFit() { return Math.Min(1f, Math.Min((lienzo.Width - 40f) / baseImg.Width, (lienzo.Height - 40f) / baseImg.Height)); }
    RectangleF Vista() {
        float k = KFit() * zoom;
        float w = baseImg.Width * k, h = baseImg.Height * k;
        return new RectangleF(lienzo.Width / 2f + pan.X - w / 2f, lienzo.Height / 2f + pan.Y - h / 2f, w, h);
    }
    void LimitarPan() {
        float w = baseImg.Width * KFit() * zoom, h = baseImg.Height * KFit() * zoom;
        float mx = Math.Max(0, (w - lienzo.Width) / 2 + 80), my = Math.Max(0, (h - lienzo.Height) / 2 + 80);
        pan = new PointF(Math.Max(-mx, Math.Min(mx, pan.X)), Math.Max(-my, Math.Min(my, pan.Y)));
    }
    void FijarZoom(float nz, Point centro) {
        nz = Math.Max(1f, Math.Min(8f, nz));
        if (Math.Abs(nz - zoom) < 0.001f) return;
        if (nz <= 1.001f) { zoom = 1f; pan = PointF.Empty; }
        else { var img = AImagen(centro); zoom = nz; var pt = APantalla(img); pan = new PointF(pan.X + (centro.X - pt.X), pan.Y + (centro.Y - pt.Y)); LimitarPan(); }
        if (lblZoom != null) lblZoom.Text = Math.Round(zoom * 100) + "%";
        lienzo.Invalidate();
    }
    PointF AImagen(PointF p) { var v = Vista(); return new PointF((p.X - v.X) * baseImg.Width / v.Width, (p.Y - v.Y) * baseImg.Height / v.Height); }
    PointF APantalla(PointF p) { var v = Vista(); return new PointF(v.X + p.X * v.Width / baseImg.Width, v.Y + p.Y * v.Height / baseImg.Height); }
    float Escala() { var v = Vista(); return v.Width / baseImg.Width; }

    void Dibujar(object s, PaintEventArgs e) {
        if (baseImg == null || cerrado) return;
        try { var _ = baseImg.Width; } catch { return; }   // imagen ya liberada (al cerrar / borrar): no pintar
        var g = e.Graphics; var v = Vista();
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var sh = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(sh, v.X + 4, v.Y + 6, v.Width, v.Height);
        g.DrawImage(baseImg, v);
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        var st = g.Save(); g.SetClip(v); g.TranslateTransform(v.X, v.Y); g.ScaleTransform(Escala(), Escala());
        foreach (var o in objs) if (o != editando) Render(g, o);
        if (nuevo != null && arrastre == "nuevo") {
            if (nuevo.T == "recortar") using (var p = new Pen(Color.White, 2f / Escala()) { DashPattern = new[] { 4f, 3f } }) g.DrawRectangle(p, nuevo.R.X, nuevo.R.Y, nuevo.R.Width, nuevo.R.Height);
            else Render(g, nuevo);
        }
        g.Restore(st);
        // Selección: marco punteado y manijas
        if (sel != null && sel != editando) {
            var c = sel.Caja(); var a = APantalla(c.Location); var b2 = APantalla(new PointF(c.Right, c.Bottom));
            var rr = RectangleF.FromLTRB(a.X - 4, a.Y - 4, b2.X + 4, b2.Y + 4);
            if (!sel.EsLinea) using (var p = new Pen(cSel, 1.2f) { DashPattern = new[] { 4f, 3f } }) g.DrawRectangle(p, rr.X, rr.Y, rr.Width, rr.Height);
            foreach (var h in Manijas(sel)) {
                var hp = APantalla(h);
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, hp.X - 5, hp.Y - 5, 10, 10);
                using (var p = new Pen(cSel, 2f)) g.DrawEllipse(p, hp.X - 5, hp.Y - 5, 10, 10);
            }
        }
    }

    // ---------------------------------------------------------------- formas
    static void FlechaEn(Graphics g, PointF a, PointF b, float gro, Color c) {
        float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy); if (len < 0.5f) return;
        float ux = dx / len, uy = dy / len, L = Math.Min(len * 0.6f, gro * 3.2f + 7), W = L * 0.72f;
        var fin = new PointF(b.X - ux * L * 0.8f, b.Y - uy * L * 0.8f);
        using (var p = new Pen(c, gro) { StartCap = LineCap.Round, EndCap = LineCap.Flat }) g.DrawLine(p, a, fin);
        var bs = new PointF(b.X - ux * L, b.Y - uy * L);
        using (var br = new SolidBrush(c)) g.FillPolygon(br, new[] { b, new PointF(bs.X - uy * W / 2, bs.Y + ux * W / 2), new PointF(bs.X + uy * W / 2, bs.Y - ux * W / 2) });
    }
    Font FuenteDe(Obj o) { return new Font("Segoe UI", Math.Max(4, o.Tam), o.Negrita ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
    void Medir(Obj o) {
        if (o.T == "numero") { var cen = new PointF(o.R.X + o.R.Width / 2, o.R.Y + o.R.Height / 2); float d = o.Tam * 1.5f; o.R = new RectangleF(cen.X - d / 2, cen.Y - d / 2, d, d); return; }
        if (!o.EsTexto) return;
        using (var f = FuenteDe(o)) {
            var sz = TextRenderer.MeasureText(o.Texto.Length == 0 ? " " : o.Texto, f, Size.Empty, TextFormatFlags.NoPadding);
            float pad = o.T == "globo" ? o.Tam * 0.45f : 0;
            o.R = new RectangleF(o.R.X, o.R.Y, sz.Width + pad * 2, sz.Height + pad * 2);
        }
    }
    void Render(Graphics g, Obj o) {
        switch (o.T) {
            case "rect": case "elipse": {
                var r = o.R;
                if (!o.F.IsEmpty) using (var b = new SolidBrush(o.F)) { if (o.T == "rect") g.FillRectangle(b, r); else g.FillEllipse(b, r); }
                using (var p = new Pen(o.C, o.G) { LineJoin = LineJoin.Miter }) { if (o.T == "rect") g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); else g.DrawEllipse(p, r); }
                break; }
            case "linea": using (var p = new Pen(o.C, o.G) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, o.A, o.B); break;
            case "flecha": FlechaEn(g, o.A, o.B, o.G, o.C); break;
            case "lapiz": if (o.P.Count > 1) using (var p = new Pen(o.C, o.G) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(p, o.P.ToArray()); break;
            case "resaltar": if (o.P.Count > 1) using (var p = new Pen(Color.FromArgb(95, o.C), o.G * 4.5f) { StartCap = LineCap.Square, EndCap = LineCap.Square, LineJoin = LineJoin.Round }) g.DrawLines(p, o.P.ToArray()); break;
            case "pixelar": {
                var r = Rectangle.Round(o.R); r.Intersect(new Rectangle(0, 0, baseImg.Width, baseImg.Height)); if (r.Width < 2 || r.Height < 2) break;
                int bloque = Math.Max(6, Math.Min(r.Width, r.Height) / 8);
                using (var chico = new Bitmap(Math.Max(1, r.Width / bloque), Math.Max(1, r.Height / bloque))) {
                    using (var gc = Graphics.FromImage(chico)) { gc.InterpolationMode = InterpolationMode.HighQualityBilinear; gc.DrawImage(baseImg, new Rectangle(0, 0, chico.Width, chico.Height), r, GraphicsUnit.Pixel); }
                    var im = g.InterpolationMode; var po = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(chico, r);
                    g.InterpolationMode = im; g.PixelOffsetMode = po;
                }
                break; }
            case "texto": using (var f = FuenteDe(o)) using (var gp = new GraphicsPath()) {
                gp.AddString(o.Texto, f.FontFamily, (int)f.Style, f.Size, o.R.Location, StringFormat.GenericTypographic);
                Color borde = o.C.GetBrightness() > 0.5f ? Color.FromArgb(200, 0, 0, 0) : Color.FromArgb(200, 255, 255, 255);
                using (var p = new Pen(borde, Math.Max(2, o.Tam / 7f)) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                using (var b = new SolidBrush(o.C)) g.FillPath(b, gp);
                break; }
            case "globo": using (var f = FuenteDe(o)) {
                float pad = o.Tam * 0.45f; var r = o.R;
                PointF cola = o.ColaSet ? o.Cola : ColaDefecto(o);
                using (var b = new SolidBrush(o.C)) {
                    // 1) la cola PRIMERO (su base metida dentro del globo), 2) el globo ENCIMA tapa la base
                    //    -> queda una sola figura, sin costura, y solo sobresale la punta.
                    float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                    float dx = cola.X - cx, dy = cola.Y - cy; float len = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (len > 1) {
                        float ux = dx / len, uy = dy / len;
                        float tx = Math.Abs(ux) < 1e-4f ? float.MaxValue : (r.Width / 2) / Math.Abs(ux);
                        float ty = Math.Abs(uy) < 1e-4f ? float.MaxValue : (r.Height / 2) / Math.Abs(uy);
                        float tt = Math.Min(tx, ty);
                        var baseC = new PointF(cx + ux * (tt * 0.4f), cy + uy * (tt * 0.4f));   // base bien adentro
                        float anchoBase = Math.Min(o.Tam * 1.2f, Math.Max(o.Tam * 0.6f, len * 0.7f));
                        var perp = new PointF(-uy, ux);
                        g.FillPolygon(b, new[] { new PointF(baseC.X + perp.X * anchoBase / 2, baseC.Y + perp.Y * anchoBase / 2), cola, new PointF(baseC.X - perp.X * anchoBase / 2, baseC.Y - perp.Y * anchoBase / 2) });
                    }
                    using (var gp = VistaCaptura.Redondo(r, Math.Min(r.Height / 2, o.Tam * 0.4f))) g.FillPath(b, gp);
                }
                bool claro = o.C.GetBrightness() > 0.6f;
                // El texto se dibuja con GraphicsPath (GDI+) para que respete el zoom/pan del lienzo;
                // TextRenderer (GDI) ignora la transformación y dejaba el texto fuera del globo.
                using (var gp = new GraphicsPath()) {
                    gp.AddString(o.Texto, f.FontFamily, (int)f.Style, f.Size, new PointF(r.X + pad, r.Y + pad), StringFormat.GenericTypographic);
                    using (var b = new SolidBrush(claro ? Color.Black : Color.White)) g.FillPath(b, gp);
                }
                break; }
            case "numero": {
                var r = o.R;
                using (var b = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(b, r.X + r.Width * 0.04f, r.Y + r.Height * 0.07f, r.Width, r.Height);
                using (var b = new SolidBrush(o.C)) g.FillEllipse(b, r);
                using (var p = new Pen(Color.White, Math.Max(1.5f, r.Width * 0.06f))) g.DrawEllipse(p, r);
                bool claro = o.C.GetBrightness() > 0.6f;
                using (var f = new Font("Segoe UI", Math.Max(4, r.Height * (o.N > 9 ? 0.42f : 0.52f)), FontStyle.Bold, GraphicsUnit.Pixel)) using (var b = new SolidBrush(claro ? Color.Black : Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(o.N.ToString(), f, b, new RectangleF(r.X, r.Y + r.Height * 0.03f, r.Width, r.Height), sf);
                break; }
        }
    }
    PointF ColaDefecto(Obj o) { return new PointF(o.R.X + o.Tam * 0.85f, o.R.Bottom + o.Tam * 0.6f); }
    List<PointF> Manijas(Obj o) {
        var l = new List<PointF>();
        if (o.EsLinea) { l.Add(o.A); l.Add(o.B); return l; }
        if (o.T == "globo") { l.Add(o.ColaSet ? o.Cola : ColaDefecto(o)); return l; }   // manija = punta de la flecha
        if (o.EsTrazo || o.EsTexto) return l;
        var r = o.R; float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        if (o.T == "numero") { l.Add(new PointF(r.Right, r.Bottom)); return l; }
        l.AddRange(new[] { new PointF(r.X, r.Y), new PointF(cx, r.Y), new PointF(r.Right, r.Y), new PointF(r.Right, cy), new PointF(r.Right, r.Bottom), new PointF(cx, r.Bottom), new PointF(r.X, r.Bottom), new PointF(r.X, cy) });
        return l;
    }
    static float DistSeg(PointF p, PointF a, PointF b) {
        float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
        float t = l2 < 0.001f ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
        float x = a.X + t * dx - p.X, y = a.Y + t * dy - p.Y; return (float)Math.Sqrt(x * x + y * y);
    }
    bool Toca(Obj o, PointF p, float tol) {
        if (o.EsLinea) return DistSeg(p, o.A, o.B) <= tol + o.G / 2;
        if (o.EsTrazo) { float w = o.T == "resaltar" ? o.G * 2.3f : o.G / 2; for (int i = 1; i < o.P.Count; i++) if (DistSeg(p, o.P[i - 1], o.P[i]) <= tol + w) return true; return false; }
        var r = RectangleF.Inflate(o.R, tol, tol);
        if (!r.Contains(p)) return false;
        if ((o.T == "rect" || o.T == "elipse") && o.F.IsEmpty) { var adentro = RectangleF.Inflate(o.R, -tol - o.G / 2, -tol - o.G / 2); return adentro.Width <= 0 || adentro.Height <= 0 || !adentro.Contains(p); }
        return true;
    }
    Obj Debajo(PointF p) { float tol = 6 / Escala(); for (int i = objs.Count - 1; i >= 0; i--) if (Toca(objs[i], p, tol)) return objs[i]; return null; }
    int ManijaEn(Point pv) {
        if (sel == null) return -1; var l = Manijas(sel);
        for (int i = 0; i < l.Count; i++) { var hp = APantalla(l[i]); if (Math.Abs(hp.X - pv.X) <= 8 && Math.Abs(hp.Y - pv.Y) <= 8) return i; }
        return -1;
    }

    // ---------------------------------------------------------------- mouse
    void Abajo(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && (espacio || herramienta == "mano"))) {
            if (tb != null) FijarTexto();
            paneando = true; panDesde = e.Location; panBase = pan; lienzo.Cursor = Cursors.SizeAll; lienzo.Focus(); return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (tb != null) { FijarTexto(); return; }
        lienzo.Focus();
        var p = AImagen(e.Location);
        int hm = ManijaEn(e.Location);
        if (hm >= 0) { Snapshot(); arrastre = "h" + hm; pIni = p; return; }
        if (herramienta != "lapiz" && herramienta != "resaltar" && herramienta != "recortar" || herramienta == "seleccionar") {
            var o = Debajo(p);
            if (o != null) { sel = o; Cargar(o); Snapshot(); arrastre = "mover"; pIni = p; lienzo.Invalidate(); return; }
        }
        sel = null;
        if (herramienta == "seleccionar") { lienzo.Invalidate(); return; }
        if (herramienta == "texto" || herramienta == "globo") {
            var o = new Obj { T = herramienta, C = color, Tam = tamLetra * k1, Negrita = negrita, R = new RectangleF(p.X, p.Y, 10, 10) };
            EditarTexto(o, true); return;
        }
        if (herramienta == "numero") {
            Snapshot();
            var o = new Obj { T = "numero", C = color, Tam = tamLetra * k1, N = proximoN, R = new RectangleF(p.X, p.Y, 0, 0) }; Medir(o);
            objs.Add(o); sel = o; proximoN++; nuNum.Value = Math.Min(999, proximoN); cambios = true; lienzo.Invalidate(); return;
        }
        Snapshot();
        nuevo = new Obj { T = herramienta, C = color, F = (herramienta == "rect" || herramienta == "elipse") ? relleno : Color.Empty, G = grosor * k1, A = p, B = p, R = new RectangleF(p, SizeF.Empty) };
        nuevo.P.Add(p); arrastre = "nuevo"; pIni = p;
    }
    void Mover(object s, MouseEventArgs e) {
        if (paneando) { pan = new PointF(panBase.X + (e.Location.X - panDesde.X), panBase.Y + (e.Location.Y - panDesde.Y)); LimitarPan(); lienzo.Invalidate(); return; }
        var p = AImagen(e.Location);
        if (arrastre == null) {
            int hm = ManijaEn(e.Location);
            if (hm >= 0) lienzo.Cursor = sel.EsLinea || sel.T == "numero" || sel.T == "globo" ? Cursors.SizeAll : (hm % 4 == 0 ? Cursors.SizeNWSE : hm % 4 == 2 ? Cursors.SizeNESW : hm % 4 == 1 ? Cursors.SizeNS : Cursors.SizeWE);
            else if ((herramienta != "lapiz" && herramienta != "resaltar" && herramienta != "recortar") && Debajo(p) != null) lienzo.Cursor = Cursors.SizeAll;
            else lienzo.Cursor = (espacio || herramienta == "mano") ? Cursors.Hand : herramienta == "seleccionar" ? Cursors.Default : (herramienta == "texto" || herramienta == "globo") ? Cursors.IBeam : Cursors.Cross;
            return;
        }
        if (arrastre == "nuevo") {
            if (nuevo.EsTrazo) nuevo.P.Add(p);
            else if ((ModifierKeys & Keys.Shift) != 0 && !nuevo.EsLinea) { float d = Math.Max(Math.Abs(p.X - pIni.X), Math.Abs(p.Y - pIni.Y)); p = new PointF(pIni.X + Math.Sign(p.X - pIni.X) * d, pIni.Y + Math.Sign(p.Y - pIni.Y) * d); }
            nuevo.B = p; nuevo.R = Norm(pIni, p);
        } else if (arrastre == "mover") {
            sel.Mover(p.X - pIni.X, p.Y - pIni.Y); pIni = p; cambios = true;
        } else if (arrastre.StartsWith("h")) {
            int h = int.Parse(arrastre.Substring(1));
            if (sel.T == "globo") { sel.Cola = p; sel.ColaSet = true; }
            else if (sel.EsLinea) { if (h == 0) sel.A = p; else sel.B = p; }
            else if (sel.T == "numero") { var c = new PointF(sel.R.X + sel.R.Width / 2, sel.R.Y + sel.R.Height / 2); float d = Math.Max(10, 2 * Math.Max(Math.Abs(p.X - c.X), Math.Abs(p.Y - c.Y)) / 1.41f); sel.Tam = d / 1.5f; sel.R = new RectangleF(c.X - d / 2, c.Y - d / 2, d, d); }
            else {
                float l = sel.R.Left, t = sel.R.Top, r = sel.R.Right, b = sel.R.Bottom;
                if (h == 0 || h == 6 || h == 7) l = p.X; if (h == 2 || h == 3 || h == 4) r = p.X;
                if (h == 0 || h == 1 || h == 2) t = p.Y; if (h == 4 || h == 5 || h == 6) b = p.Y;
                sel.R = Norm(new PointF(l, t), new PointF(r, b));
            }
            cambios = true;
        }
        lienzo.Invalidate();
    }
    void Arriba(object s, MouseEventArgs e) {
        if (paneando) { paneando = false; lienzo.Cursor = (espacio || herramienta == "mano") ? Cursors.Hand : (herramienta == "seleccionar" ? Cursors.Default : Cursors.Cross); return; }
        if (arrastre == "nuevo" && nuevo != null) {
            var n = nuevo; nuevo = null; bool vale = n.EsTrazo ? n.P.Count > 1 : (n.EsLinea ? Math.Abs(n.A.X - n.B.X) + Math.Abs(n.A.Y - n.B.Y) > 3 : n.R.Width > 3 && n.R.Height > 3);
            if (!vale) { if (deshacer.Count > 0) deshacer.Pop(); }
            else if (n.T == "recortar") {
                var r = Rectangle.Round(n.R); r.Intersect(new Rectangle(0, 0, baseImg.Width, baseImg.Height));
                if (r.Width > 4 && r.Height > 4) { var nb = baseImg.Clone(r, baseImg.PixelFormat); todas.Add(nb); baseImg = nb; foreach (var o in objs) o.Mover(-r.X, -r.Y); sel = null; cambios = true; }
            } else { objs.Add(n); sel = n.EsTrazo ? null : n; cambios = true; }
        }
        arrastre = null; lienzo.Invalidate();
    }
    void DobleClic(object s, MouseEventArgs e) {
        var o = Debajo(AImagen(e.Location));
        if (o != null && o.EsTexto) { arrastre = null; if (deshacer.Count > 0) deshacer.Pop(); EditarTexto(o, false); }
    }

    // ---------------------------------------------------------------- texto
    void EditarTexto(Obj o, bool esNuevo) {
        editando = o; editandoNuevo = esNuevo; sel = null;
        var pv = APantalla(o.R.Location); float k = Escala();
        tb = new TextBox { Multiline = true, Location = Point.Round(pv), Font = new Font("Segoe UI", Math.Max(9, o.Tam * k), o.Negrita ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel),
                           ForeColor = o.T == "globo" ? (o.C.GetBrightness() > 0.6f ? Color.Black : Color.White) : o.C, BackColor = o.T == "globo" ? o.C : Color.FromArgb(30, 30, 34), BorderStyle = BorderStyle.FixedSingle, Text = o.Texto, ScrollBars = ScrollBars.None };
        Action ajustar = () => { var sz = TextRenderer.MeasureText(tb.Text + "W", tb.Font); tb.Size = new Size(Math.Max(120, sz.Width + 16), Math.Max(tb.Font.Height + 10, sz.Height + 10)); };
        tb.TextChanged += (s, e) => ajustar(); ajustar();
        tb.KeyDown += (s, e) => {
            if (e.KeyCode == Keys.Enter && !e.Shift) { FijarTexto(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) { var t = tb; tb = null; editando = null; lienzo.Controls.Remove(t); t.Dispose(); lienzo.Invalidate(); e.SuppressKeyPress = true; }
        };
        tb.LostFocus += (s, e) => FijarTexto();
        lienzo.Controls.Add(tb); tb.Focus(); tb.SelectAll(); lienzo.Invalidate();
    }
    void FijarTexto() {
        var t = tb; if (t == null) return; tb = null;
        var o = editando; editando = null; string txt = t.Text.TrimEnd();
        lienzo.Controls.Remove(t); t.Dispose();
        if (o == null) return;
        if (txt.Trim().Length == 0) { if (!editandoNuevo) { Snapshot(); objs.Remove(o); cambios = true; } lienzo.Invalidate(); return; }
        if (txt != o.Texto || editandoNuevo) {
            Snapshot(); o.Texto = txt; Medir(o);
            if (editandoNuevo) objs.Add(o);
            cambios = true;
        }
        sel = o; lienzo.Invalidate();
    }

    // ---------------------------------------------------------------- deshacer, copiar, guardar
    void Snapshot() {
        deshacer.Push(new Estado { B = baseImg, L = objs.Select(o => o.Clon()).ToList() });
        if (deshacer.Count > 80) { var arr = deshacer.ToArray(); deshacer.Clear(); for (int i = arr.Length - 2; i >= 0; i--) deshacer.Push(arr[i]); }
    }
    void Deshacer() {
        if (deshacer.Count == 0) return;
        var e = deshacer.Pop(); baseImg = e.B; objs = e.L; sel = null; cambios = true; lienzo.Invalidate();
    }
    Bitmap Final() {
        var b = new Bitmap(baseImg.Width, baseImg.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b)) {
            g.DrawImage(baseImg, 0, 0, baseImg.Width, baseImg.Height);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            foreach (var o in objs) Render(g, o);
        }
        return b;
    }
    void Copiar() { try { using (var f = Final()) Clipboard.SetImage(f); if (Capturas.Avisar != null) Capturas.Avisar(Idioma.T("Imagen copiada al portapapeles.")); } catch { } }
    void Guardar() {
        if (tb != null) FijarTexto();
        try { using (var f = Final()) { f.Save(ruta, ImageFormat.Png); cambios = false; try { Clipboard.SetImage(f); } catch { } } } catch (Exception e) { MessageBox.Show(this, e.Message, "Radar PC"); }
    }
    void GuardarComo() {
        if (tb != null) FijarTexto();
        using (var d = new SaveFileDialog { Filter = "PNG|*.png|JPG|*.jpg", FileName = Path.GetFileNameWithoutExtension(ruta), InitialDirectory = Path.GetDirectoryName(ruta) }) {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            using (var f = Final()) f.Save(d.FileName, d.FilterIndex == 2 ? ImageFormat.Jpeg : ImageFormat.Png); cambios = false;
        }
    }
}


// ============================================================ Atajos de teclado globales (funcionan aunque Radar PC no esté en primer plano)
public class Atajos : NativeWindow, IDisposable {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    const uint ALT = 1, CTRL = 2, SIN_REPETIR = 0x4000;
    readonly Dictionary<int, Action> acciones = new Dictionary<int, Action>();
    public List<string> Fallaron = new List<string>();
    public Atajos() { CreateHandle(new CreateParams()); }
    // tecla: letra (A..Z). Devuelve false si otro programa ya usa esa combinación
    public bool Agregar(char tecla, Action a) {
        int id = acciones.Count + 1;
        if (!RegisterHotKey(Handle, id, CTRL | ALT | SIN_REPETIR, (uint)char.ToUpper(tecla))) { Fallaron.Add("Ctrl+Alt+" + char.ToUpper(tecla)); return false; }
        acciones[id] = a; return true;
    }
    // atajo con solo Alt (ej. Alt+S)
    public bool AgregarAlt(char tecla, Action a) {
        int id = acciones.Count + 1;
        if (!RegisterHotKey(Handle, id, ALT | SIN_REPETIR, (uint)char.ToUpper(tecla))) { Fallaron.Add("Alt+" + char.ToUpper(tecla)); return false; }
        acciones[id] = a; return true;
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x0312) { Action a; if (acciones.TryGetValue(m.WParam.ToInt32(), out a)) try { a(); } catch (Exception e) { Log.Error("atajo: " + e.Message); } }
        base.WndProc(ref m);
    }
    public void Dispose() { foreach (var id in acciones.Keys) UnregisterHotKey(Handle, id); acciones.Clear(); DestroyHandle(); }
}

// Enganche de teclado de bajo nivel: captura combinaciones con Alt (ej. Alt+S) que RegisterHotKey a veces no toma
// Enganche global de una sola tecla sin modificadores (se usa para cancelar la cuenta regresiva con Esc).
public class GanchoTecla : IDisposable {
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc cb, IntPtr mod, uint hilo);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
    delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
    Proc cb; IntPtr hook; readonly int vkTecla; readonly Action accion;
    public GanchoTecla(int vk, Action a) {
        vkTecla = vk; accion = a; cb = Callback;
        try { hook = SetWindowsHookEx(13, cb, GetModuleHandle(null), 0); } catch { }
    }
    IntPtr Callback(int code, IntPtr w, IntPtr l) {
        if (code >= 0 && (w.ToInt32() == 0x100 || w.ToInt32() == 0x104)) {
            int vk = System.Runtime.InteropServices.Marshal.ReadInt32(l);
            if (vk == vkTecla) { try { accion(); } catch (Exception e) { Log.Error("gancho tecla: " + e.Message); } return (IntPtr)1; }
        }
        return CallNextHookEx(hook, code, w, l);
    }
    public void Dispose() { try { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); } catch { } hook = IntPtr.Zero; }
}
// Detecta un doble toque de Alt (apretar y soltar Alt dos veces seguidas, sin usarlo como modificador).
public class GanchoDobleAlt : IDisposable {
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc cb, IntPtr mod, uint hilo);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
    delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
    Proc cb; IntPtr hook; readonly Action accion;
    bool altActiva, usoOtra; DateTime ultimoTap = DateTime.MinValue;
    public GanchoDobleAlt(Action a) { accion = a; cb = Callback; try { hook = SetWindowsHookEx(13, cb, GetModuleHandle(null), 0); } catch { } }
    static bool EsAlt(int vk) { return vk == 0x12 || vk == 0xA4 || vk == 0xA5; }
    IntPtr Callback(int code, IntPtr w, IntPtr l) {
        if (code >= 0) {
            int msg = w.ToInt32(); int vk = System.Runtime.InteropServices.Marshal.ReadInt32(l);
            if (msg == 0x100 || msg == 0x104) { if (EsAlt(vk)) { if (!altActiva) { altActiva = true; usoOtra = false; } } else usoOtra = true; }
            else if (msg == 0x101 || msg == 0x105) {
                if (EsAlt(vk)) {
                    altActiva = false;
                    if (!usoOtra) {
                        var now = DateTime.UtcNow;
                        if ((now - ultimoTap).TotalMilliseconds <= 450) { ultimoTap = DateTime.MinValue; try { accion(); } catch (Exception e) { Log.Error("doble alt: " + e.Message); } }
                        else ultimoTap = now;
                    }
                }
            }
        }
        return CallNextHookEx(hook, code, w, l);
    }
    public void Dispose() { try { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); } catch { } hook = IntPtr.Zero; }
}
public class GanchoTeclado : IDisposable {
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc cb, IntPtr mod, uint hilo);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern short GetKeyState(int vk);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
    delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
    Proc cb; IntPtr hook;
    readonly int tecla; readonly Action accion;   // tecla = virtual-key (ej. 'S')
    public GanchoTeclado(char t, Action a) {
        tecla = char.ToUpper(t); accion = a; cb = Callback;
        try { hook = SetWindowsHookEx(13, cb, GetModuleHandle(null), 0); } catch { }
    }
    IntPtr Callback(int code, IntPtr w, IntPtr l) {
        if (code >= 0) {
            int msg = w.ToInt32();
            if (msg == 0x100 || msg == 0x104) {   // WM_KEYDOWN / WM_SYSKEYDOWN
                int vk = System.Runtime.InteropServices.Marshal.ReadInt32(l);
                bool alt = (GetKeyState(0x12) & 0x8000) != 0;   // VK_MENU (Alt)
                bool ctrl = (GetKeyState(0x11) & 0x8000) != 0, win = (GetKeyState(0x5B) & 0x8000) != 0 || (GetKeyState(0x5C) & 0x8000) != 0;
                if (vk == tecla && alt && !ctrl && !win) {
                    try { accion(); } catch (Exception e) { Log.Error("gancho teclado: " + e.Message); }
                    return (IntPtr)1;   // no dejar pasar la tecla (evita que se abra un menú)
                }
            }
        }
        return CallNextHookEx(hook, code, w, l);
    }
    public void Dispose() { try { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); } catch { } hook = IntPtr.Zero; }
}


// ============================================================ Esquina activa: mouse en una esquina → vista de tareas (Win+Tab)
public static class EsquinaActiva {
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    static System.Windows.Forms.Timer t; static Config cfg; static Func<bool> bloqueada;
    static DateTime desde = DateTime.MinValue; static bool disparada;
    public static void Iniciar(Config c, Func<bool> enJuego) {
        cfg = c; bloqueada = enJuego;
        if (t != null) return;
        t = new System.Windows.Forms.Timer { Interval = 40 };
        t.Tick += (s, e) => Revisar();
        t.Start();
    }
    static void Revisar() {
        string esq = cfg.S("esquina_activa");
        if (string.IsNullOrEmpty(esq) || esq == "ninguna") { desde = DateTime.MinValue; disparada = false; return; }
        var p = Cursor.Position; bool en = false;
        foreach (var sc in Screen.AllScreens) {
            var b = sc.Bounds; int x = esq.EndsWith("der") ? b.Right - 1 : b.Left, y = esq.StartsWith("abajo") ? b.Bottom - 1 : b.Top;
            if (Math.Abs(p.X - x) <= 2 && Math.Abs(p.Y - y) <= 2) { en = true; break; }
        }
        if (!en) { desde = DateTime.MinValue; disparada = false; return; }
        if (disparada || (bloqueada != null && bloqueada())) return;
        if (desde == DateTime.MinValue) { desde = DateTime.UtcNow; return; }
        // Hay que quedarse un instante: así no se dispara al pasar de un monitor a otro
        if ((DateTime.UtcNow - desde).TotalMilliseconds < 250) return;
        disparada = true;
        keybd_event(0x5B, 0, 0, UIntPtr.Zero); keybd_event(0x09, 0, 0, UIntPtr.Zero);
        keybd_event(0x09, 0, 2, UIntPtr.Zero); keybd_event(0x5B, 0, 2, UIntPtr.Zero);
    }
}
