// Radar PC — Fondo negro en TODOS los monitores mientras se juega con los widgets separados.
// No cambia el wallpaper: pone una ventana negra por monitor en el fondo (HWND_BOTTOM), encima del escritorio y
// debajo de todo lo demás. Tapa el wallpaper y los íconos; quedan a la vista el juego, los widgets, la barra de tareas
// y las ventanas abiertas. Si la app se cierra de golpe, las ventanas desaparecen y el wallpaper sigue como estaba.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class FondoJuego {
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr despues, int x, int y, int w, int a, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string nombre, IntPtr v);

    class Negro : Form {
        protected override CreateParams CreateParams {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80; return cp; }   // NOACTIVATE | TOOLWINDOW
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        public Bitmap Fondo; public BentoJuego.Tablero Tab;
        protected override void OnPaintBackground(PaintEventArgs e) { if (Fondo == null && Tab == null) base.OnPaintBackground(e); }
        protected override void OnPaint(PaintEventArgs e) {
            var b = Tab != null ? Tab.Imagen : Fondo; if (b == null) return;
            e.Graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy; e.Graphics.DrawImage(b, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
        }
        protected override void Dispose(bool d) { if (d) { if (Fondo != null) Fondo.Dispose(); if (Tab != null) Tab.Dispose(); Fondo = null; Tab = null; } base.Dispose(d); }
        public Negro(Rectangle r) {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual; BackColor = Color.Black; Bounds = r;
            MouseUp += (s, e) => { if (e.Button == MouseButtons.Right && opciones != null) BentoJuego.Menu(opciones); };
        }
        protected override void WndProc(ref Message m) {
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }   // WM_MOUSEACTIVATE -> MA_NOACTIVATE: un clic no le saca el foco al juego
            base.WndProc(ref m);
        }
    }

    static readonly List<Negro> negros = new List<Negro>();
    static Rectangle[] zonas = new Rectangle[0]; static string armado = ""; static Config opciones;
    public static bool Activo { get { return negros.Count > 0; } }

    // Se llama en cada chequeo (aprox. una vez por segundo)
    // bento: el monitor donde va el tablero de datos (vacío = widgets sueltos, con el fondo negro si está activado)
    public static void Juego(Config cfg, bool enJuego, Rectangle bento) {
        try {
            bool quiere = enJuego && cfg != null && cfg.B("separar_juego") && (!bento.IsEmpty || cfg.B("fondo_negro_juego"));
            opciones = cfg; if (!quiere) { Restaurar(); return; }
            var ahora = Screen.AllScreens.Select(s => s.Bounds).ToArray();
            string como = bento.IsEmpty ? "" : cfg.S("juego_estilo") + bento;
            if (Activo && (como != armado || !ahora.SequenceEqual(zonas))) Restaurar();   // se conectó, sacó o cambió un monitor, o se eligió otro diseño
            if (!Activo) { zonas = ahora; armado = como; FondoVidrio.Prestado = bento.IsEmpty ? "" : cfg.S("juego_estilo"); foreach (var s in Screen.AllScreens) Poner(s, bento, cfg.S("juego_estilo")); }
            else foreach (var n in negros) SetWindowPos(n.Handle, new IntPtr(1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);   // siempre al fondo
        } catch (Exception e) { Log.Error("fondo juego: " + e.Message); }
    }

    // Los números y gráficos del tablero, en cada lectura
    public static void Actualizar() {
        foreach (var n in negros) if (n.Tab != null && BentoJuego.Datos != null) try { n.Tab.Dibujar(BentoJuego.Datos()); n.Invalidate(); } catch (Exception e) { Log.Error("bento: " + e.Message); }
    }

    static void Poner(Screen s, Rectangle bento, string estilo) {
        var r = s.Bounds; var n = new Negro(r);
        if (!bento.IsEmpty) try {
            if (r == bento) { n.Tab = new BentoJuego.Tablero(r, s.WorkingArea, estilo); if (BentoJuego.Datos != null) n.Tab.Dibujar(BentoJuego.Datos()); } else n.Fondo = BentoJuego.Fondo(r.Size, estilo);
        } catch (Exception e) { Log.Error("bento: " + e.Message); }
        negros.Add(n);
        IntPtr h = n.Handle;
        SetProp(h, "NonRudeHWND", new IntPtr(1));   // que Windows no la tome por una app en pantalla completa (escondería la barra de tareas)
        // Se muestra directamente en el fondo (con Show() aparecería un instante por encima del juego)
        SetWindowPos(h, new IntPtr(1), r.X, r.Y, r.Width, r.Height, 0x0010 | 0x0040);   // NOACTIVATE | SHOWWINDOW
    }

    public static void Restaurar() {
        foreach (var n in negros) { try { n.Dispose(); } catch { } }
        negros.Clear(); armado = ""; FondoVidrio.Prestado = "";
    }
}

// ¿Sigue abierto el juego? Con Alt+Tab el juego deja de estar en pantalla completa o adelante, pero sigue abierto:
// los widgets separados y el fondo negro se mantienen hasta que se cierra (o hasta que pasa a modo ventana).
static class SesionJuego {
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    static int pidJuego; static DateTime visto; public static int Pid { get { return pidJuego; } }

    // completa: la ventana de adelante ocupa toda la pantalla; juego: además es un juego confirmado; pidFrente: de qué programa es
    public static bool Sigue(bool completa, bool juego, int pidFrente) {
        if (juego && pidFrente > 0) { pidJuego = pidFrente; visto = DateTime.UtcNow; return true; }
        if (pidJuego == 0) return false;
        bool enVentana = pidFrente == pidJuego && !completa;   // el jugador lo pasó a modo ventana
        if (!enVentana && TieneVentana(pidJuego)) { visto = DateTime.UtcNow; return true; }
        // Margen corto: algunos juegos cierran y vuelven a crear su ventana al cambiar de resolución
        if ((DateTime.UtcNow - visto).TotalSeconds < 2) return true;
        pidJuego = 0; return false;
    }

    // Una ventana minimizada también cuenta. Las de herramientas no (programas que quedan en la bandeja)
    static bool TieneVentana(int pid) {
        bool hay = false;
        EnumWindows((h, l) => {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p != (uint)pid || !IsWindowVisible(h) || (GetWindowLong(h, -20) & 0x80) != 0) return true;
            hay = true; return false;
        }, IntPtr.Zero);
        return hay;
    }
}
