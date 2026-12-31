// Radar PC — mezclador: volumen de cada aplicación que usa la salida de audio actual (lo mismo que el "Mezclador de volumen" de Windows).
// Los objetos de audio se crean y se sueltan en cada llamada, siempre en el hilo que los usa.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

public static class Mezclador {
    public class App { public string Clave = "", Nombre = "", Ruta = ""; public int Volumen; public bool Mudo, Sonando, Sistema; public Bitmap Icono; public int Pid; }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerador { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devs); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDispositivo dev); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDispositivo { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2 {
        [PreserveSig] int GetAudioSessionControl(IntPtr id, int flags, out IntPtr c); [PreserveSig] int GetSimpleAudioVolume(IntPtr id, int flags, out IntPtr v);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
    }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, out IAudioSessionControl2 s); }
    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2 {
        [PreserveSig] int GetState(out int estado);
        [PreserveSig] int GetDisplayName(out IntPtr s); [PreserveSig] int SetDisplayName(IntPtr s, ref Guid ctx); [PreserveSig] int GetIconPath(out IntPtr s); [PreserveSig] int SetIconPath(IntPtr s, ref Guid ctx);
        [PreserveSig] int GetGroupingParam(out Guid g); [PreserveSig] int SetGroupingParam(ref Guid g, ref Guid ctx); [PreserveSig] int RegisterAudioSessionNotification(IntPtr n); [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
        [PreserveSig] int GetSessionIdentifier(out IntPtr s); [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr s);
        [PreserveSig] int GetProcessId(out int pid); [PreserveSig] int IsSystemSoundsSession(); [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool b);
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume {
        [PreserveSig] int SetMasterVolume(float v, ref Guid ctx); [PreserveSig] int GetMasterVolume(out float v);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }
    static void Soltar(object o) { try { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); } catch { } }

    // Recorre las aplicaciones con audio: (clave, pid, es "sonidos del sistema", está sonando, volumen)
    static void Recorrer(Action<string, string, int, bool, bool, ISimpleAudioVolume> con) {
        object en = null, mg = null; IDispositivo d = null; IAudioSessionEnumerator le = null;
        try {
            en = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
            if (((IEnumerador)en).GetDefaultAudioEndpoint(0, 1, out d) != 0 || d == null) return;
            Guid iid = typeof(IAudioSessionManager2).GUID; if (d.Activate(ref iid, 23, IntPtr.Zero, out mg) != 0 || mg == null) return;
            if (((IAudioSessionManager2)mg).GetSessionEnumerator(out le) != 0 || le == null) return;
            int n; le.GetCount(out n);
            for (int i = 0; i < n; i++) {
                IAudioSessionControl2 s = null;
                try {
                    if (le.GetSession(i, out s) != 0 || s == null) continue;
                    int est; s.GetState(out est); if (est == 2) continue;   // 2 = la aplicación ya se cerró
                    bool sis = s.IsSystemSoundsSession() == 0; int pid; s.GetProcessId(out pid);
                    string ruta = sis ? "" : Procesos.RutaDe(pid); if (!sis && pid == 0) continue;
                    string clave = sis ? "*sistema" : ruta != "" ? ruta.ToLowerInvariant() : "pid:" + pid;   // un navegador usa varios procesos: se juntan por programa
                    con(clave, ruta, pid, sis, est == 1, (ISimpleAudioVolume)s);
                } catch { } finally { Soltar(s); }
            }
        } finally { Soltar(le); Soltar(mg); Soltar(d); Soltar(en); }
    }
    // Llamar desde un hilo de fondo: la primera vez lee nombres e íconos del disco. null = no se pudo leer
    public static List<App> Leer() {
        var l = new List<App>();
        try {
            Recorrer((clave, ruta, pid, sis, suena, v) => {
                float f; bool m; v.GetMasterVolume(out f); v.GetMute(out m); int vol = (int)Math.Round(f * 100);
                var a = l.FirstOrDefault(z => z.Clave == clave);
                if (a == null) l.Add(new App { Clave = clave, Ruta = ruta, Pid = pid, Sistema = sis, Sonando = suena, Volumen = vol, Mudo = m });
                else { if (suena && !a.Sonando) a.Volumen = vol; a.Sonando |= suena; a.Mudo &= m; }
            });
        } catch (Exception e) { Log.Error("mezclador: " + e.Message); return null; }
        foreach (var a in l) {
            if (a.Sistema) { a.Nombre = Idioma.T("Sonidos del sistema"); continue; }
            var g = new Procesos.Grupo { Clave = a.Clave, Ruta = a.Ruta, Nombre = a.Ruta != "" ? System.IO.Path.GetFileName(a.Ruta) : "PID " + a.Pid };
            Procesos.Completar(g); a.Nombre = g.Nombre; a.Icono = g.Icono;
        }
        return l;
    }

    // ---- Cambios: se aplican en un hilo de fondo y, si se arrastra rápido, solo cuenta el último valor de cada aplicación
    static readonly Dictionary<string, KeyValuePair<int, bool>> pend = new Dictionary<string, KeyValuePair<int, bool>>(); static bool aplicando;
    public static void Poner(string clave, int vol, bool mudo) {
        lock (pend) { pend[clave] = new KeyValuePair<int, bool>(Math.Max(0, Math.Min(100, vol)), mudo); if (aplicando) return; aplicando = true; }
        ThreadPool.QueueUserWorkItem(_ => {
            while (true) {
                Dictionary<string, KeyValuePair<int, bool>> hay;
                lock (pend) { if (pend.Count == 0) { aplicando = false; return; } hay = new Dictionary<string, KeyValuePair<int, bool>>(pend); pend.Clear(); }
                try { Recorrer((c, ruta, pid, sis, suena, v) => { KeyValuePair<int, bool> q; if (!hay.TryGetValue(c, out q)) return; Guid g = Guid.Empty; v.SetMasterVolume(q.Key / 100f, ref g); v.SetMute(q.Value, ref g); }); }
                catch (Exception e) { Log.Error("mezclador: " + e.Message); }
            }
        });
    }
}
