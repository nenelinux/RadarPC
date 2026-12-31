// Radar PC — leer y recortar videos MP4 con Media Foundation (viene con Windows, no hay que instalar nada).
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// De dónde salen los cuadros. Se crea y se usa siempre en el mismo hilo
public interface IFuenteVideo : IDisposable {
    int Ancho { get; } int Alto { get; } double Dur { get; } double Fps { get; }
    void Ir(double seg);                          // salta cerca (antes) de ese momento
    bool Leer(out double seg, Bitmap destino);    // cuadro siguiente; false = se terminó. destino: 32 bpp del tamaño del video, o null para saltearlo
}

static class MF {
    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFAttributes {
        void a1(); void a2(); void a3(); void a4(); [PreserveSig] int GetUINT32([In] ref Guid k, out int v); [PreserveSig] int GetUINT64([In] ref Guid k, out long v); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15();
        void a16(); void a17(); void a18(); [PreserveSig] int SetUINT32([In] ref Guid k, int v); [PreserveSig] int SetUINT64([In] ref Guid k, long v); void a21(); [PreserveSig] int SetGUID([In] ref Guid k, [In] ref Guid v); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); void a30();
    }
    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaType {
        void a1(); void a2(); void a3(); void a4(); [PreserveSig] int GetUINT32([In] ref Guid k, out int v); [PreserveSig] int GetUINT64([In] ref Guid k, out long v); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15();
        void a16(); void a17(); void a18(); [PreserveSig] int SetUINT32([In] ref Guid k, int v); [PreserveSig] int SetUINT64([In] ref Guid k, long v); void a21(); [PreserveSig] int SetGUID([In] ref Guid k, [In] ref Guid v); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); void a30();
    }
    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaBuffer { [PreserveSig] int Lock(out IntPtr p, out int max, out int cur); [PreserveSig] int Unlock(); void a3(); [PreserveSig] int SetCurrentLength(int n); void a5(); }
    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFSample {
        void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15();
        void a16(); void a17(); void a18(); void a19(); void a20(); void a21(); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); void a30();
        void b1(); void b2(); void b3(); [PreserveSig] int SetSampleTime(long t); void b5(); [PreserveSig] int SetSampleDuration(long d); void b7(); void b8(); [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer b); [PreserveSig] int AddBuffer(IMFMediaBuffer b);
    }
    [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFSourceReader {
        void a1(); [PreserveSig] int SetStreamSelection(uint i, [MarshalAs(UnmanagedType.Bool)] bool s); [PreserveSig] int GetNativeMediaType(uint i, uint n, out IMFMediaType t); [PreserveSig] int GetCurrentMediaType(uint i, out IMFMediaType t);
        [PreserveSig] int SetCurrentMediaType(uint i, IntPtr res, IMFMediaType t); [PreserveSig] int SetCurrentPosition([In] ref Guid fmt, [In] ref PV pos);
        [PreserveSig] int ReadSample(uint i, uint ctrl, out uint real, out uint flags, out long ts, out IMFSample s); void a8(); void a9(); [PreserveSig] int GetPresentationAttribute(uint i, [In] ref Guid k, out PV v);
    }
    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFSinkWriter {
        [PreserveSig] int AddStream(IMFMediaType t, out int idx); [PreserveSig] int SetInputMediaType(int idx, IMFMediaType t, IntPtr enc); [PreserveSig] int BeginWriting(); [PreserveSig] int WriteSample(int idx, IMFSample s);
        void a5(); void a6(); void a7(); void a8(); [PreserveSig] int FinalizeEscritura();
    }
    [StructLayout(LayoutKind.Explicit, Size = 24)] public struct PV { [FieldOffset(0)] public short vt; [FieldOffset(8)] public long v; }
    [DllImport("mfplat.dll")] public static extern int MFStartup(int ver, int flags);
    [DllImport("mfplat.dll")] public static extern int MFShutdown();
    [DllImport("mfplat.dll")] public static extern int MFCreateMediaType(out IMFMediaType t);
    [DllImport("mfplat.dll")] public static extern int MFCreateSample(out IMFSample s);
    [DllImport("mfplat.dll")] public static extern int MFCreateMemoryBuffer(int n, out IMFMediaBuffer b);
    [DllImport("mfplat.dll")] public static extern int MFCreateAttributes(out IMFAttributes a, int n);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] public static extern int MFCreateSourceReaderFromURL(string url, IMFAttributes a, out IMFSourceReader r);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] public static extern int MFCreateSinkWriterFromURL(string url, IntPtr bs, IMFAttributes a, out IMFSinkWriter w);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] public static extern void Copiar(IntPtr d, IntPtr s, IntPtr n);
    public static Guid TIPO = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), SUBTIPO = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), VIDEO = new Guid("73646976-0000-0010-8000-00AA00389B71"), H264 = new Guid("34363248-0000-0010-8000-00AA00389B71"), RGB32 = new Guid("00000016-0000-0010-8000-00AA00389B71"),
        TAM = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), FPS = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"), PASO = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"), ENTREL = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"), ASPECTO = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"),
        TASA = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), DURACION = new Guid("6c990d33-bb8e-477a-8598-0d5d96fcd88a"), CONVERTIR = new Guid("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"), HW = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");
    public static void Ver(int hr, string que) { if (hr < 0) throw new Exception(que + " (0x" + hr.ToString("X8") + ")"); }
    public static void Soltar(object o) { try { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); } catch { } }
}

public class LectorMF : IFuenteVideo {
    const uint PISTA = 0xFFFFFFFC, TODAS = 0xFFFFFFFE, FUENTE = 0xFFFFFFFF;
    MF.IMFSourceReader r; int anBuf, alBuf; bool alReves; bool iniciado;
    public int Ancho { get; private set; } public int Alto { get; private set; } public double Dur { get; private set; } public double Fps { get; private set; }
    public LectorMF(string ruta) {
        try {
            MF.Ver(MF.MFStartup(0x20070, 0), "Media Foundation"); iniciado = true;
            MF.IMFAttributes at; MF.MFCreateAttributes(out at, 1); at.SetUINT32(ref MF.CONVERTIR, 1);
            MF.Ver(MF.MFCreateSourceReaderFromURL(ruta, at, out r), "No se pudo abrir el video"); MF.Soltar(at);
            r.SetStreamSelection(TODAS, false); MF.Ver(r.SetStreamSelection(PISTA, true), "El archivo no tiene video");
            MF.IMFMediaType nat; MF.Ver(r.GetNativeMediaType(PISTA, 0, out nat), "Formato de video"); long tam, fps; nat.GetUINT64(ref MF.TAM, out tam); Ancho = (int)(tam >> 32); Alto = (int)(tam & 0xFFFFFFFF);
            Fps = nat.GetUINT64(ref MF.FPS, out fps) >= 0 && (fps & 0xFFFFFFFF) > 0 ? (fps >> 32) / (double)(fps & 0xFFFFFFFF) : 30; if (Fps < 1 || Fps > 240) Fps = 30; MF.Soltar(nat);
            MF.IMFMediaType t; MF.MFCreateMediaType(out t); t.SetGUID(ref MF.TIPO, ref MF.VIDEO); t.SetGUID(ref MF.SUBTIPO, ref MF.RGB32); MF.Ver(r.SetCurrentMediaType(PISTA, IntPtr.Zero, t), "No se puede leer este formato"); MF.Soltar(t);
            LeerFormato();
            MF.PV d; Dur = r.GetPresentationAttribute(FUENTE, ref MF.DURACION, out d) >= 0 ? d.v / 1e7 : 0; if (Ancho < 2 || Alto < 2 || Dur <= 0) throw new Exception("El video está vacío o dañado");
        } catch { Dispose(); throw; }
    }
    // El tamaño del cuadro decodificado puede venir redondeado (por ejemplo 1088 en vez de 1080): lo que sobra no se usa
    void LeerFormato() {
        MF.IMFMediaType c; MF.Ver(r.GetCurrentMediaType(PISTA, out c), "Formato de video"); long tam; c.GetUINT64(ref MF.TAM, out tam); anBuf = (int)(tam >> 32); alBuf = (int)(tam & 0xFFFFFFFF);
        int paso; alReves = c.GetUINT32(ref MF.PASO, out paso) >= 0 && paso < 0; MF.Soltar(c);
    }
    public void Ir(double seg) { var p = new MF.PV { vt = 20, v = (long)(Math.Max(0, Math.Min(seg, Dur)) * 1e7) }; Guid g = Guid.Empty; MF.Ver(r.SetCurrentPosition(ref g, ref p), "No se pudo mover en el video"); }
    public bool Leer(out double seg, Bitmap destino) {
        seg = 0;
        while (true) {
            uint real, flags; long ts; MF.IMFSample s; int hr = r.ReadSample(PISTA, 0, out real, out flags, out ts, out s); if (hr < 0 || (flags & 1) != 0) { MF.Soltar(s); MF.Ver(hr < 0 ? hr : -1, "Se cortó la lectura del video"); }
            if ((flags & 0x20) != 0) LeerFormato();   // cambió el formato en el medio
            if ((flags & 2) != 0) { MF.Soltar(s); return false; }
            if (s == null) continue;
            seg = ts / 1e7;
            try {
                if (destino == null) return true;
                MF.IMFMediaBuffer b; MF.Ver(s.ConvertToContiguousBuffer(out b), "Cuadro de video"); IntPtr p; int mx, cur; MF.Ver(b.Lock(out p, out mx, out cur), "Cuadro de video");
                try {
                    int filas = Math.Min(Math.Min(Alto, alBuf), destino.Height), largo = Math.Min(Math.Min(Ancho, anBuf), destino.Width) * 4, paso = anBuf * 4; if ((long)paso * alBuf > cur) throw new Exception("Cuadro de video incompleto");
                    var bd = destino.LockBits(new Rectangle(0, 0, destino.Width, destino.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                    try { for (int y = 0; y < filas; y++) MF.Copiar((IntPtr)((long)bd.Scan0 + (long)y * bd.Stride), (IntPtr)((long)p + (long)(alReves ? alBuf - 1 - y : y) * paso), (IntPtr)largo); } finally { destino.UnlockBits(bd); }
                } finally { b.Unlock(); MF.Soltar(b); }
                return true;
            } finally { MF.Soltar(s); }
        }
    }
    public void Dispose() { MF.Soltar(r); r = null; if (iniciado) { iniciado = false; try { MF.MFShutdown(); } catch { } } }
}

// Escribe un MP4 (H.264) cuadro por cuadro
public class EscritorMF : IDisposable {
    MF.IMFSinkWriter w; int idx, an, al, fps; bool abierto;
    public EscritorMF(string ruta, int ancho, int alto, double cuadros) {
        an = ancho & ~1; al = alto & ~1; fps = Math.Max(1, (int)Math.Round(cuadros)); MF.Ver(MF.MFStartup(0x20070, 0), "Media Foundation"); abierto = true;
        try {
            MF.IMFAttributes at; MF.MFCreateAttributes(out at, 1); at.SetUINT32(ref MF.HW, 1); MF.Ver(MF.MFCreateSinkWriterFromURL(ruta, IntPtr.Zero, at, out w), "No se pudo crear el video"); MF.Soltar(at);
            var sal = Tipo(MF.H264); sal.SetUINT32(ref MF.TASA, Math.Max(4000000, Math.Min(16000000, an * al * 4))); MF.Ver(w.AddStream(sal, out idx), "Formato de salida"); MF.Soltar(sal);
            var ent = Tipo(MF.RGB32); MF.Ver(w.SetInputMediaType(idx, ent, IntPtr.Zero), "Formato de entrada"); MF.Soltar(ent); MF.Ver(w.BeginWriting(), "No se pudo empezar a guardar");
        } catch { Dispose(); throw; }
    }
    MF.IMFMediaType Tipo(Guid sub) {
        MF.IMFMediaType t; MF.MFCreateMediaType(out t); t.SetGUID(ref MF.TIPO, ref MF.VIDEO); t.SetGUID(ref MF.SUBTIPO, ref sub); t.SetUINT32(ref MF.ENTREL, 2);
        t.SetUINT64(ref MF.TAM, ((long)an << 32) | (uint)al); t.SetUINT64(ref MF.FPS, ((long)fps << 32) | 1u); t.SetUINT64(ref MF.ASPECTO, (1L << 32) | 1u); return t;
    }
    public void Escribir(Bitmap b, double seg, double dura) {
        MF.IMFMediaBuffer buf; int bytes = an * al * 4; MF.Ver(MF.MFCreateMemoryBuffer(bytes, out buf), "Memoria"); MF.IMFSample s = null;
        try {
            IntPtr d; int mx, cur; MF.Ver(buf.Lock(out d, out mx, out cur), "Memoria"); var bd = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try { for (int y = 0; y < al; y++) MF.Copiar((IntPtr)((long)d + (long)(al - 1 - y) * an * 4), (IntPtr)((long)bd.Scan0 + (long)y * bd.Stride), (IntPtr)(an * 4)); } finally { b.UnlockBits(bd); buf.Unlock(); }   // RGB32 va de abajo hacia arriba
            buf.SetCurrentLength(bytes); MF.MFCreateSample(out s); s.AddBuffer(buf); s.SetSampleTime((long)(seg * 1e7)); s.SetSampleDuration((long)(dura * 1e7)); MF.Ver(w.WriteSample(idx, s), "No se pudo guardar un cuadro");
        } finally { MF.Soltar(s); MF.Soltar(buf); }
    }
    public void Terminar() { MF.Ver(w.FinalizeEscritura(), "No se pudo terminar el video"); }
    public void Dispose() { MF.Soltar(w); w = null; if (abierto) { abierto = false; try { MF.MFShutdown(); } catch { } } }
}
