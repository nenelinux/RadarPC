// Radar PC — grabación de pantalla propia (MP4 H.264 con Media Foundation de Windows, sin instalar nada)
// Antes se usaba la Xbox Game Bar (Win+Alt+R), pero en muchas PC está apagada o no graba el escritorio, y no quedaba ningún archivo.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public static class Grabadora {
    // ---- Media Foundation (solo lo necesario; el orden de los métodos respeta las tablas COM)
    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFAttributes {
        void GetItem(); void GetItemType(); void CompareItem(); void Compare();
        void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
        void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown(); void SetItem(); void DeleteItem(); void DeleteAllItems();
        void SetUINT32([In] ref Guid k, int v); void SetUINT64([In] ref Guid k, long v); void SetDouble(); void SetGUID([In] ref Guid k, [In] ref Guid v);
        void SetString(); void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount(); void GetItemByIndex(); void CopyAllItems();
    }
    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaType {
        void GetItem(); void GetItemType(); void CompareItem(); void Compare();
        void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
        void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown(); void SetItem(); void DeleteItem(); void DeleteAllItems();
        void SetUINT32([In] ref Guid k, int v); void SetUINT64([In] ref Guid k, long v); void SetDouble(); void SetGUID([In] ref Guid k, [In] ref Guid v);
        void SetString(); void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount(); void GetItemByIndex(); void CopyAllItems();
        void GetMajorType(); void IsCompressedFormat(); void IsEqual(); void GetRepresentation(); void FreeRepresentation();
    }
    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaBuffer { void Lock(out IntPtr p, out int max, out int cur); void Unlock(); void GetCurrentLength(); void SetCurrentLength(int n); void GetMaxLength(); }
    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSample {
        void GetItem(); void GetItemType(); void CompareItem(); void Compare();
        void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
        void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown(); void SetItem(); void DeleteItem(); void DeleteAllItems();
        void SetUINT32(); void SetUINT64(); void SetDouble(); void SetGUID(); void SetString(); void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount(); void GetItemByIndex(); void CopyAllItems();
        void GetSampleFlags(); void SetSampleFlags(); void GetSampleTime(); void SetSampleTime(long t); void GetSampleDuration(); void SetSampleDuration(long d);
        void GetBufferCount(); void GetBufferByIndex(); void ConvertToContiguousBuffer(); void AddBuffer(IMFMediaBuffer b);
    }
    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSinkWriter {
        void AddStream(IMFMediaType t, out int idx); void SetInputMediaType(int idx, IMFMediaType t, IntPtr enc); void BeginWriting(); void WriteSample(int idx, IMFSample s);
        void SendStreamTick(); void PlaceMarker(); void NotifyEndOfSegment(); void Flush(); void FinalizeEscritura();
    }
    [DllImport("mfplat.dll")] static extern int MFStartup(int ver, int flags);
    [DllImport("mfplat.dll")] static extern int MFShutdown();
    [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMFMediaType t);
    [DllImport("mfplat.dll")] static extern int MFCreateSample(out IMFSample s);
    [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int n, out IMFMediaBuffer b);
    [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IMFAttributes a, int n);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string url, IntPtr bs, IMFAttributes attr, out IMFSinkWriter w);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void Copiar(IntPtr d, IntPtr s, IntPtr n);

    static Guid MF_MT_MAJOR_TYPE = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), MFMediaType_Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
    static Guid MF_MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), H264 = new Guid("34363248-0000-0010-8000-00AA00389B71"), RGB32 = new Guid("00000016-0000-0010-8000-00AA00389B71");
    static Guid MF_MT_AVG_BITRATE = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), MF_MT_INTERLACE_MODE = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    static Guid MF_MT_FRAME_SIZE = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), MF_MT_FRAME_RATE = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    static Guid MF_MT_PIXEL_ASPECT_RATIO = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), MF_HW = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");

    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int cbSize, flags; public IntPtr hCursor; public Point pt; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO ci);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr icon, int w, int h, int step, IntPtr br, int flags);

    public static bool Grabando { get { return hilo != null; } }
    public static string UltimoArchivo;
    public static Action<string> Terminado;   // ruta del video (null si falló)
    public static Action<string> Error;
    static Thread hilo; static volatile bool parar; static volatile bool cancelado;
    public static DateTime Inicio;
    public static void Cancelar() { cancelado = true; parar = true; }   // termina sin guardar el video

    public static string Carpeta() {
        string c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Radar PC");
        Directory.CreateDirectory(c); return c;
    }
    // Graba el monitor donde está el mouse, a 30 cuadros por segundo
    public static void Empezar() { Empezar(Screen.FromPoint(Cursor.Position).Bounds); }
    public static void Empezar(Rectangle sc) {
        if (hilo != null) return;
        if (sc.Width < 8 || sc.Height < 8) sc = Screen.FromPoint(Cursor.Position).Bounds;   // región inválida: pantalla entera
        string ruta = Path.Combine(Carpeta(), "Grabación " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".mp4");
        parar = false; cancelado = false; Inicio = DateTime.Now;
        hilo = new Thread(() => Trabajar(sc, ruta)) { IsBackground = true, Name = "Grabadora", Priority = ThreadPriority.AboveNormal };
        hilo.SetApartmentState(ApartmentState.MTA); hilo.Start();
    }
    public static void Detener() { parar = true; }

    static void Trabajar(Rectangle sc, string ruta) {
        int W = sc.Width & ~1, H = sc.Height & ~1, fps = 30; string error = null; bool hayCuadros = false;
        IMFSinkWriter w = null;
        try {
            MFStartup(0x20070, 0);
            IMFAttributes at; MFCreateAttributes(out at, 1); at.SetUINT32(ref MF_HW, 1);
            int hr = MFCreateSinkWriterFromURL(ruta, IntPtr.Zero, at, out w); if (hr < 0) throw new Exception("No se pudo crear el video (0x" + hr.ToString("X8") + ")");
            IMFMediaType sal; MFCreateMediaType(out sal);
            sal.SetGUID(ref MF_MT_MAJOR_TYPE, ref MFMediaType_Video); sal.SetGUID(ref MF_MT_SUBTYPE, ref H264);
            sal.SetUINT32(ref MF_MT_AVG_BITRATE, Math.Max(4000000, Math.Min(16000000, W * H * 4)));
            sal.SetUINT32(ref MF_MT_INTERLACE_MODE, 2);
            sal.SetUINT64(ref MF_MT_FRAME_SIZE, ((long)W << 32) | (uint)H); sal.SetUINT64(ref MF_MT_FRAME_RATE, ((long)fps << 32) | 1u); sal.SetUINT64(ref MF_MT_PIXEL_ASPECT_RATIO, (1L << 32) | 1u);
            int idx; w.AddStream(sal, out idx);
            IMFMediaType ent; MFCreateMediaType(out ent);
            ent.SetGUID(ref MF_MT_MAJOR_TYPE, ref MFMediaType_Video); ent.SetGUID(ref MF_MT_SUBTYPE, ref RGB32);
            ent.SetUINT32(ref MF_MT_INTERLACE_MODE, 2);
            ent.SetUINT64(ref MF_MT_FRAME_SIZE, ((long)W << 32) | (uint)H); ent.SetUINT64(ref MF_MT_FRAME_RATE, ((long)fps << 32) | 1u); ent.SetUINT64(ref MF_MT_PIXEL_ASPECT_RATIO, (1L << 32) | 1u);
            w.SetInputMediaType(idx, ent, IntPtr.Zero);
            w.BeginWriting();
            int bytes = W * H * 4; var reloj = Stopwatch.StartNew(); long cuadro = 0, ultimoT = -1;
            using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppRgb))
            using (var g = Graphics.FromImage(bmp)) {
                while (!parar) {
                    long t = reloj.ElapsedTicks * 10000000L / Stopwatch.Frequency;   // en unidades de 100 ns
                    g.CopyFromScreen(sc.X, sc.Y, 0, 0, new Size(W, H), CopyPixelOperation.SourceCopy);
                    try {   // el puntero del mouse, para que se vea en el video
                        var ci = new CURSORINFO { cbSize = Marshal.SizeOf(typeof(CURSORINFO)) };
                        if (GetCursorInfo(ref ci) && ci.flags == 1) { IntPtr hdc = g.GetHdc(); DrawIconEx(hdc, ci.pt.X - sc.X - 2, ci.pt.Y - sc.Y - 2, ci.hCursor, 0, 0, 0, IntPtr.Zero, 3); g.ReleaseHdc(hdc); }
                    } catch { }
                    IMFMediaBuffer buf; MFCreateMemoryBuffer(bytes, out buf);
                    IntPtr dst; int mx, cur; buf.Lock(out dst, out mx, out cur);
                    var bd = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                    try { for (int y = 0; y < H; y++) Copiar((IntPtr)((long)dst + (long)(H - 1 - y) * W * 4), (IntPtr)((long)bd.Scan0 + (long)y * bd.Stride), (IntPtr)(W * 4)); }   // RGB32 va de abajo hacia arriba
                    finally { bmp.UnlockBits(bd); }
                    buf.Unlock(); buf.SetCurrentLength(bytes);
                    IMFSample smp; MFCreateSample(out smp); smp.AddBuffer(buf);
                    if (t <= ultimoT) t = ultimoT + 1; ultimoT = t;
                    smp.SetSampleTime(t); smp.SetSampleDuration(10000000L / fps);
                    w.WriteSample(idx, smp); hayCuadros = true;
                    Marshal.ReleaseComObject(smp); Marshal.ReleaseComObject(buf);
                    cuadro++;
                    long prox = cuadro * Stopwatch.Frequency / fps - reloj.ElapsedTicks;
                    int ms = (int)(prox * 1000 / Stopwatch.Frequency); if (ms > 0) Thread.Sleep(ms);
                }
            }
            w.FinalizeEscritura();
        } catch (Exception e) { error = e.Message; Log.Error("grabadora: " + e); }
        finally {
            try { if (w != null) Marshal.ReleaseComObject(w); } catch { }
            try { MFShutdown(); } catch { }
            hilo = null;
        }
        bool ok = !cancelado && error == null && hayCuadros && File.Exists(ruta) && new FileInfo(ruta).Length > 0;
        if (cancelado) { try { if (File.Exists(ruta)) File.Delete(ruta); } catch { } }   // cancelado: se descarta el video, sin aviso
        else if (ok) { UltimoArchivo = ruta; if (Terminado != null) Terminado(ruta); }
        else { try { if (File.Exists(ruta) && new FileInfo(ruta).Length == 0) File.Delete(ruta); } catch { } if (Error != null) Error(error ?? "No se guardó ningún cuadro."); }
    }
}
