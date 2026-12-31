using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public class OverlayForm : Form {
    // No robar el foco al juego al aparecer
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x80; // NOACTIVATE | TOOLWINDOW
            return cp;
        }
    }
}

public static class Win {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    // Encima de todo (o no), sin mover, redimensionar ni activar la ventana
    public static void SetTop(IntPtr h, bool top) { SetWindowPos(h, new IntPtr(top ? -1 : -2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
    // Mandar la ventana al fondo, debajo de todas las demás (HWND_BOTTOM), sin mover ni activar
    public static void SetBottom(IntPtr h) { SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    public static void Enfocar(IntPtr h) { try { if (IsIconic(h)) ShowWindow(h, 9); SetForegroundWindow(h); } catch { } }

    [StructLayout(LayoutKind.Sequential)] struct AccentPolicy { public int State; public int Flags; public uint Color; public int Anim; }
    [StructLayout(LayoutKind.Sequential)] struct WinCompData { public int Attr; public IntPtr Data; public int Size; }
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref WinCompData d);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

    // Fondo acrílico (Windows 10 1803+ / 11). color = ABGR
    public static int Modo = 3; // 3 = desenfoque, 4 = acrílico
    public static void SetAcrylic(IntPtr h, bool on, uint abgr) {
        AccentPolicy a = new AccentPolicy();
        a.State = on ? Modo : 0; a.Flags = 2; a.Color = abgr;
        int sz = Marshal.SizeOf(a);
        IntPtr p = Marshal.AllocHGlobal(sz);
        Marshal.StructureToPtr(a, p, false);
        WinCompData d = new WinCompData(); d.Attr = 19; d.Data = p; d.Size = sz;
        SetWindowCompositionAttribute(h, ref d);
        Marshal.FreeHGlobal(p);
    }
    // Esquinas redondeadas (solo Windows 11)
    public static void SetRounded(IntPtr h) { int v = 2; try { DwmSetWindowAttribute(h, 33, ref v, 4); } catch {} }

    // 1 = pantalla completa, 0 = no, -1 = la ventana activa es el propio overlay
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll", EntryPoint = "GetWindowLong")] static extern int GetWindowLongFs(IntPtr h, int i);
    // ¿La ventana activa está maximizada en este monitor?
    public static bool MaximizadaEn(Screen s) {
        IntPtr h = GetForegroundWindow(); if (h == IntPtr.Zero || !IsZoomed(h)) return false;
        StringBuilder sb = new StringBuilder(64); GetClassName(h, sb, 64);
        string c = sb.ToString(); if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;
        return Screen.FromHandle(h).DeviceName == s.DeviceName;
    }
    public static int FullscreenState(IntPtr self) {
        IntPtr h = GetForegroundWindow();
        if (h == IntPtr.Zero) return 0;
        if (h == self) return -1;
        StringBuilder sb = new StringBuilder(256);
        GetClassName(h, sb, 256);
        string c = sb.ToString();
        if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return 0;
        // Una ventana maximizada normal (con barra de título) no es un juego, aunque tape toda la pantalla
        // (pasa cuando la barra de tareas está oculta, por ejemplo con WacOS o con ocultar automáticamente)
        int estilo = GetWindowLongFs(h, -16);
        if (IsZoomed(h) && (estilo & 0x00C00000) == 0x00C00000) return 0;   // WS_CAPTION
        RECT r;
        if (!GetWindowRect(h, out r)) return 0;
        System.Drawing.Rectangle m = Screen.FromHandle(h).Bounds;
        return (r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom) ? 1 : 0;
    }
}