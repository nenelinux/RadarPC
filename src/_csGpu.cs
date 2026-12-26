using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;

public static class GpuTemp {
    [StructLayout(LayoutKind.Sequential)] struct ADAPTERINFO { public uint hAdapter; public uint LuidLow; public int LuidHigh; public uint NumOfSources; public int Precise; }
    [StructLayout(LayoutKind.Sequential)] struct ENUMADAPTERS2 { public uint NumAdapters; public IntPtr pAdapters; }
    [StructLayout(LayoutKind.Sequential)] struct QUERYADAPTERINFO { public uint hAdapter; public int Type; public IntPtr pData; public uint DataSize; }
    [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref ENUMADAPTERS2 p);
    [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref QUERYADAPTERINFO p);

    static List<uint> handles = null;

    static void Init() {
        handles = new List<uint>();
        ENUMADAPTERS2 e = new ENUMADAPTERS2();
        if (D3DKMTEnumAdapters2(ref e) != 0 || e.NumAdapters == 0) return;
        int sz = Marshal.SizeOf(typeof(ADAPTERINFO));
        e.pAdapters = Marshal.AllocHGlobal(sz * (int)e.NumAdapters);
        try {
            if (D3DKMTEnumAdapters2(ref e) != 0) return;
            for (int i = 0; i < e.NumAdapters; i++) {
                ADAPTERINFO a = (ADAPTERINFO)Marshal.PtrToStructure(new IntPtr(e.pAdapters.ToInt64() + i * sz), typeof(ADAPTERINFO));
                handles.Add(a.hAdapter);
            }
        } finally { Marshal.FreeHGlobal(e.pAdapters); }
    }

    // Devuelve la temperatura más alta entre las placas (en °C), o -1 si no se puede leer
    public static double Read() {
        try {
            if (handles == null) Init();
            double best = -1;
            IntPtr buf = Marshal.AllocHGlobal(256);
            try {
                foreach (uint h in handles) {
                    for (int b = 0; b < 256; b++) Marshal.WriteByte(buf, b, 0);
                    QUERYADAPTERINFO q = new QUERYADAPTERINFO();
                    q.hAdapter = h; q.Type = 62; q.pData = buf; q.DataSize = 64; // KMTQAITYPE_ADAPTERPERFDATA
                    if (D3DKMTQueryAdapterInfo(ref q) != 0) continue;
                    uint t = (uint)Marshal.ReadInt32(buf, 56); // décimas de °C
                    double c = t / 10.0;
                    if (c > 5 && c < 130 && c > best) best = c;
                }
            } finally { Marshal.FreeHGlobal(buf); }
            return best;
        } catch { return -1; }
    }
}