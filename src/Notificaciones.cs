// Radar PC — centro de notificaciones: guarda los avisos recientes para volver a verlos en el notch.
using System;
using System.Collections.Generic;
using System.Linq;

public class NotiItem {
    public string Id, Titulo, Texto, Glifo;
    public DateTime Cuando;
    public bool EsMusica;
}

public static class Notificaciones {
    static readonly object bloqueo = new object();
    static readonly List<NotiItem> items = new List<NotiItem>();
    public static Action Cambio;
    const int Max = 60;

    public static void Agregar(string titulo, string texto, string glifo, bool musica = false) {
        if (string.IsNullOrWhiteSpace(titulo) && string.IsNullOrWhiteSpace(texto)) return;
        lock (bloqueo) {
            // evitar duplicar la misma notificación seguida
            var ult = items.Count > 0 ? items[0] : null;
            if (ult != null && ult.Titulo == titulo && ult.Texto == texto && (DateTime.Now - ult.Cuando).TotalSeconds < 3) return;
            items.Insert(0, new NotiItem { Id = Guid.NewGuid().ToString("N").Substring(0, 8), Titulo = titulo ?? "", Texto = texto ?? "", Glifo = string.IsNullOrEmpty(glifo) ? "\uE7E7" : glifo, Cuando = DateTime.Now, EsMusica = musica });
            if (items.Count > Max) items.RemoveRange(Max, items.Count - Max);
        }
        var c = Cambio; if (c != null) try { c(); } catch { }
    }
    public static List<NotiItem> Lista() { lock (bloqueo) return items.ToList(); }
    public static int Cantidad { get { lock (bloqueo) return items.Count; } }
    public static void Borrar() { lock (bloqueo) items.Clear(); var c = Cambio; if (c != null) try { c(); } catch { } }
    public static void Quitar(string id) { lock (bloqueo) items.RemoveAll(z => z.Id == id); var c = Cambio; if (c != null) try { c(); } catch { } }
}
