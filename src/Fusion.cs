// Radar PC — juntar las notas y los recordatorios de dos PC sin perder nada.
// Cada cosa lleva la hora de su último cambio y gana la más nueva. Si una nota cambió en las dos PC desde la última vez, quedan las dos versiones.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

public class Fusion {
    public class Cosa { public long Mod; public string Linea; }   // Linea null: se borró
    public Dictionary<string, Cosa> Notas = new Dictionary<string, Cosa>(), Recs = new Dictionary<string, Cosa>(); public List<string> Claves = new List<string>();
    const int VERSION = 1; const int DIAS_BORRADAS = 180;
    public class Nueva : Exception { }   // el archivo lo escribió un Radar PC más nuevo

    public static Fusion DeEstaPC(Config cfg) {
        var f = new Fusion { Claves = cfg.Lista("notas_claves") };
        foreach (var s in cfg.Lista("notas_borradas")) Poner(f.Notas, s, true); foreach (var s in cfg.Lista("notas")) { var p = s.Split('|'); if (p.Length < 5) continue; var n = global::Notas.Leer(s); if (n != null) f.Notas[n.Id] = new Cosa { Mod = n.Mod, Linea = global::Notas.Linea(n) }; }
        var vivos = new HashSet<string>(cfg.Lista("recordatorios"));
        foreach (var s in cfg.Lista("recordatorios_mod")) { int i = s.IndexOf('|'); long m; if (i < 1 || s.Length < i + 3 || !long.TryParse(s.Substring(0, i), out m)) continue; string l = s.Substring(i + 3); bool fue = s[i + 1] == '1'; if (fue == vivos.Contains(l)) continue; f.Recs[l] = new Cosa { Mod = m, Linea = fue ? null : l }; }
        foreach (var l in vivos) if (!f.Recs.ContainsKey(l)) f.Recs[l] = new Cosa { Mod = 1, Linea = l };
        return f;
    }
    static void Poner(Dictionary<string, Cosa> d, string s, bool borrada) { int i = s.IndexOf('|'); long m; if (i > 0 && long.TryParse(s.Substring(i + 1), out m)) d[s.Substring(0, i)] = new Cosa { Mod = m }; }

    public static Fusion DeTexto(string json) {
        var f = new Fusion(); if (string.IsNullOrWhiteSpace(json)) return f; var d = new JavaScriptSerializer { MaxJsonLength = 50000000 }.DeserializeObject(json) as Dictionary<string, object>; if (d == null) return f;
        object v; if (d.TryGetValue("v", out v) && Convert.ToInt32(v) > VERSION) throw new Nueva();
        foreach (var s in L(d, "notasB")) Poner(f.Notas, s, true); foreach (var s in L(d, "notas")) { var n = global::Notas.Leer(s); if (n != null) f.Notas[n.Id] = new Cosa { Mod = n.Mod, Linea = global::Notas.Linea(n) }; }
        foreach (var k in new[] { "recsB", "recs" }) foreach (var s in L(d, k)) { int i = s.IndexOf('|'); long m; if (i > 0 && long.TryParse(s.Substring(0, i), out m)) { string l = s.Substring(i + 1); f.Recs[l] = new Cosa { Mod = m, Linea = k == "recs" ? l : null }; } }
        f.Claves = L(d, "claves"); return f;
    }
    static List<string> L(Dictionary<string, object> d, string k) { object o; var r = new List<string>(); if (d.TryGetValue(k, out o) && o is IList) foreach (var x in (IList)o) if (x is string) r.Add((string)x); return r; }
    // Siempre en el mismo orden: dos PC con lo mismo escriben exactamente el mismo texto
    public string Texto() {
        Func<Dictionary<string, Cosa>, bool, IEnumerable<KeyValuePair<string, Cosa>>> q = (d, b) => d.Where(x => (x.Value.Linea == null) == b).OrderBy(x => x.Key, StringComparer.Ordinal);
        return new JavaScriptSerializer { MaxJsonLength = 50000000 }.Serialize(new Dictionary<string, object> { { "v", VERSION }, { "claves", Claves.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray() },
            { "notas", q(Notas, false).Select(x => x.Value.Linea).ToArray() }, { "notasB", q(Notas, true).Select(x => x.Key + "|" + x.Value.Mod).ToArray() }, { "recs", q(Recs, false).Select(x => x.Value.Mod + "|" + x.Key).ToArray() }, { "recsB", q(Recs, true).Select(x => x.Value.Mod + "|" + x.Key).ToArray() } });
    }
    public static Dictionary<string, long> Base(Config cfg, string donde) { var r = new Dictionary<string, long>(); foreach (var s in cfg.Lista(donde)) { int i = s.IndexOf('|'); long m; if (i > 0 && long.TryParse(s.Substring(i + 1), out m)) r[s.Substring(0, i)] = m; } return r; }
    public object[] ComoBase() { return Notas.Select(x => (object)(x.Key + "|" + x.Value.Mod)).ToArray(); }

    // a: esta PC. b: Drive. antes: cómo estaba cada nota la última vez que esta PC leyó Drive. subido: lo último que subió y todavía no confirmó
    public static Fusion Juntar(Fusion a, Fusion b, Dictionary<string, long> antes, Dictionary<string, long> subido, long ahora) {
        var r = new Fusion { Claves = a.Claves.Union(b.Claves).ToList() };
        foreach (var id in a.Notas.Keys.Union(b.Notas.Keys)) {
            Cosa x, y; a.Notas.TryGetValue(id, out x); b.Notas.TryGetValue(id, out y); if (x == null || y == null) { r.Notas[id] = x ?? y; continue; }
            if (x.Mod == y.Mod) { r.Notas[id] = x.Linea == null || (y.Linea != null && string.CompareOrdinal(x.Linea, y.Linea) < 0) ? y : x; continue; }
            var gana = x.Mod > y.Mod ? x : y; var pierde = gana == x ? y : x; long m0, m1; bool dos = !(antes.TryGetValue(id, out m0) && (x.Mod == m0 || y.Mod == m0)) && !(subido.TryGetValue(id, out m1) && y.Mod == m1);
            if (dos && pierde.Linea != null) {
                if (gana.Linea == null) gana = Con(pierde, id, gana.Mod + 1);   // en una PC se borró y en la otra se siguió escribiendo: no se pierde
                else if (!Igual(gana, pierde)) { string otro = Guid.NewGuid().ToString("N"); r.Notas[otro] = Con(pierde, otro, ahora); }
            }
            r.Notas[id] = gana;
        }
        foreach (var k in a.Recs.Keys.Union(b.Recs.Keys)) { Cosa x, y; a.Recs.TryGetValue(k, out x); b.Recs.TryGetValue(k, out y); r.Recs[k] = x == null ? y : y == null ? x : x.Mod == y.Mod ? (x.Linea == null ? x : y) : x.Mod > y.Mod ? x : y; }
        long viejo = ahora - TimeSpan.FromDays(DIAS_BORRADAS).Ticks; foreach (var d in new[] { r.Notas, r.Recs }) foreach (var k in d.Where(q => q.Value.Linea == null && q.Value.Mod < viejo).Select(q => q.Key).ToList()) d.Remove(k);
        // Una contraseña que ya no abre ninguna nota no hace falta
        r.Claves = r.Claves.Where(c => r.Notas.Values.Any(q => q.Linea != null && q.Linea.Contains("|" + c.Split(';')[0] + ":"))).ToList(); return r;
    }
    static Cosa Con(Cosa c, string id, long mod) { var n = global::Notas.Leer(c.Linea); n.Id = id; n.Mod = mod; return new Cosa { Mod = mod, Linea = global::Notas.Linea(n) }; }
    static bool Igual(Cosa a, Cosa b) { var x = global::Notas.Leer(a.Linea); var y = global::Notas.Leer(b.Linea); return global::Notas.Cuerpo(x) == global::Notas.Cuerpo(y); }

    public void Aplicar(Config cfg, bool conRecs) {
        Func<IEnumerable<string>, object> o = q => q.Select(x => (object)x).ToArray();
        var c = new Dictionary<string, object> { { "notas", o(Notas.Values.Where(x => x.Linea != null).Select(x => x.Linea)) }, { "notas_borradas", o(Notas.Where(x => x.Value.Linea == null).Select(x => x.Key + "|" + x.Value.Mod)) }, { "notas_claves", o(Claves) } };
        if (conRecs) { c["recordatorios"] = o(Recs.Where(x => x.Value.Linea != null).Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal)); c["recordatorios_mod"] = o(Recs.Select(x => x.Value.Mod + "|" + (x.Value.Linea == null ? "1" : "0") + "|" + x.Key)); }
        cfg.SetVarios(c);
    }
}
