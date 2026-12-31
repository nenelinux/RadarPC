// Radar PC — Integración con Windows para la solapa Sistema: tema claro/oscuro.
using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

static class SistemaWin {
    const string TEMA = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public static bool TemaClaro() {
        try { using (var k = Registry.CurrentUser.OpenSubKey(TEMA)) { var v = k != null ? k.GetValue("AppsUseLightTheme") : null; if (v is int) return (int)v == 1; } } catch { }
        return false;
    }
    [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr res);
    public static void AlternarTema() {
        try {
            int nv = TemaClaro() ? 0 : 1;
            using (var k = Registry.CurrentUser.CreateSubKey(TEMA)) { k.SetValue("AppsUseLightTheme", nv, RegistryValueKind.DWord); k.SetValue("SystemUsesLightTheme", nv, RegistryValueKind.DWord); }
            IntPtr r; SendMessageTimeout((IntPtr)0xFFFF, 0x001A, IntPtr.Zero, "ImmersiveColorSet", 0x0002, 200, out r);   // WM_SETTINGCHANGE
        } catch { }
    }
}
