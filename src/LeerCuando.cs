// Radar PC — entiende cuándo avisar a partir de un texto normal: "sacar la pizza en 20 min", "médico el lunes a las 10:30", "tomar la pastilla todos los días a las 9".
using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

public class LeerCuando {
    public DateTime Fecha; public string Rep = "", Texto = "";   // Rep: "" una vez, D todos los días, L de lunes a viernes, S cada semana, M cada mes
    static readonly string[] dias = { "domingo", "lunes", "martes", "miercoles", "jueves", "viernes", "sabado" }, diasEn = { "sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday" };
    static readonly string[] meses = { "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre" };
    const string DIA = "lunes|martes|miercoles|jueves|viernes|sabado|domingo|monday|tuesday|wednesday|thursday|friday|saturday|sunday";
    // Sin mayúsculas ni acentos, pero con el mismo largo: así las posiciones sirven para el texto original
    static string Plano(string s) {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s) { string d = c.ToString().Normalize(NormalizationForm.FormD); sb.Append(char.ToLowerInvariant(d.Length > 0 ? d[0] : c)); }
        return sb.ToString();
    }
    static int NumDia(string d) { int i = Array.IndexOf(dias, d); return i >= 0 ? i : Array.IndexOf(diasEn, d); }
    string plano, original;
    Match Sacar(string patron) {
        var m = Regex.Match(plano, patron); if (!m.Success) return null;
        string hueco = new string('\u0001', m.Length); plano = plano.Substring(0, m.Index) + hueco + plano.Substring(m.Index + m.Length); original = original.Substring(0, m.Index) + hueco + original.Substring(m.Index + m.Length); return m;
    }
    // null si no se entiende ningún momento
    public static LeerCuando De(string s, DateTime ahora) {
        try { return new LeerCuando().Leer(s ?? "", ahora); } catch { return null; }
    }
    public static string Limpiar(string s) {
        s = Regex.Replace(s.Replace('\u0001', ' '), @"\s+", " ").Trim(' ', ',', '.', ';', '-', ':');
        s = Regex.Replace(s, @"^(recordame|recordarme|recuérdame|acordame|avisame|avísame|remind me)(\s+(que|de|to|about))?\s+", "", RegexOptions.IgnoreCase).Trim(' ', ',');
        return s == "" ? "" : char.ToUpper(s[0]) + s.Substring(1);
    }
    LeerCuando Leer(string s, DateTime ahora) {
        original = s; plano = Plano(s); Match m; int? diaSem = null; DateTime? dia = null; int hh = -1, mm = 0; bool noche = false, algo = false;
        if ((m = Sacar(@"\b(?:en|dentro de|in)\s+(?:(media hora|half an hour)|(\d{1,4}|un|una|an|a)\s*(min(?:utos?|utes?|s)?|h(?:oras?|ours?|rs?|s)?|dias?|days?|semanas?|weeks?)\b(?:\s+y\s+(media)|\s+(?:y\s+|and\s+)?(\d{1,2})\s*min(?:utos?|utes?|s)?)?)(?![a-z])")) != null) {
            if (m.Groups[1].Success) Fecha = ahora.AddMinutes(30);
            else {
                int n; if (!int.TryParse(m.Groups[2].Value, out n)) n = 1; char u = m.Groups[3].Value[0]; Fecha = u == 'm' ? ahora.AddMinutes(n) : u == 'h' ? ahora.AddHours(n) : u == 'd' ? ahora.AddDays(n) : ahora.AddDays(7 * n);
                if (m.Groups[4].Success && u == 'h') Fecha = Fecha.AddMinutes(30); if (m.Groups[5].Success) Fecha = Fecha.AddMinutes(int.Parse(m.Groups[5].Value));
            }
            Texto = Limpiar(original); return this;
        }
        if (Sacar(@"\b(?:todos los dias|cada dia|every day|daily)\b") != null) { Rep = "D"; algo = true; }
        else if (Sacar(@"\b(?:de lunes a viernes|(?:los\s+)?dias habiles|(?:every\s+)?weekdays?)\b") != null) { Rep = "L"; algo = true; }
        else if ((m = Sacar(@"\b(?:todos los|cada|every)\s+(" + DIA + @")\b")) != null) { Rep = "S"; diaSem = NumDia(m.Groups[1].Value); algo = true; }
        else if (Sacar(@"\b(?:cada semana|todas las semanas|every week|weekly)\b") != null) { Rep = "S"; algo = true; }
        else if (Sacar(@"\b(?:cada mes|todos los meses|every month|monthly)\b") != null) { Rep = "M"; algo = true; }
        const string FRANJA = @"\s*(am|pm|a\.m\.|p\.m\.|de la manana|de la tarde|de la noche)?";
        if ((m = Sacar(@"\b(?:a las|a la|at)\s+(\d{1,2})(?:[:.](\d{2}))?(?:\s+y\s+(media|cuarto))?(?:\s*hs?\b)?" + FRANJA)) == null) m = Sacar(@"\b(\d{1,2}):(\d{2})()(?:\s*hs?\b)?" + FRANJA);
        if (m != null) {
            hh = int.Parse(m.Groups[1].Value); mm = m.Groups[2].Success && m.Groups[2].Value != "" ? int.Parse(m.Groups[2].Value) : m.Groups[3].Value == "media" ? 30 : m.Groups[3].Value == "cuarto" ? 15 : 0; string fr = m.Groups[4].Value;
            if (hh > 23 || mm > 59) return null;
            if (fr == "pm" || fr == "p.m." || fr.EndsWith("tarde") || fr.EndsWith("noche")) { if (hh < 12) hh += 12; } else if (fr == "am" || fr == "a.m." || fr.EndsWith("manana")) { if (hh == 12) hh = 0; }
            else if (hh >= 1 && hh <= 6 && !m.Groups[2].Success) hh += 12;   // "a las 3" suele ser a la tarde
            algo = true;
        }
        if ((m = Sacar(@"\b(?:a|por|en|de) la (manana|tarde|noche)\b")) != null) { string q = m.Groups[1].Value; if (hh < 0) { hh = q == "tarde" ? 15 : q == "noche" ? 21 : 9; mm = 0; } else if (q != "manana" && hh < 12) hh += 12; algo = true; }
        if (Sacar(@"\b(?:pasado manana|day after tomorrow)\b") != null) dia = ahora.Date.AddDays(2);
        else if (Sacar(@"\b(?:manana|tomorrow)\b") != null) dia = ahora.Date.AddDays(1);
        else if (Sacar(@"\b(?:esta noche|tonight)\b") != null) { dia = ahora.Date; noche = true; }
        else if (Sacar(@"\b(?:hoy|today)\b") != null) dia = ahora.Date;
        else if ((m = Sacar(@"\b(?:el\s+)?(\d{1,2})\s+de\s+(" + string.Join("|", meses) + @")\b")) != null) dia = Fijo(ahora, int.Parse(m.Groups[1].Value), Array.IndexOf(meses, m.Groups[2].Value) + 1, 0);
        else if ((m = Sacar(@"\b(?:el\s+)?(\d{1,2})/(\d{1,2})(?:/(\d{4}|\d{2}))?\b")) != null) dia = Idioma.Ingles ? Fijo(ahora, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0) : Fijo(ahora, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
        else if (diaSem == null && (m = Sacar(@"\b(?:(?:el|este|on|next)\s+)?(?:proximo\s+)?(" + DIA + @")\b")) != null) diaSem = NumDia(m.Groups[1].Value);
        if (!algo && dia == null && diaSem == null) return null;
        if (hh < 0) { hh = noche ? 21 : 9; mm = 0; }
        var hora = new TimeSpan(hh, mm, 0);
        if (dia != null) Fecha = dia.Value + hora;
        else if (diaSem != null) { int f = (diaSem.Value - (int)ahora.DayOfWeek + 7) % 7; Fecha = ahora.Date.AddDays(f) + hora; if (Fecha <= ahora) Fecha = Fecha.AddDays(7); }
        else { Fecha = ahora.Date + hora; if (Fecha <= ahora) Fecha = Fecha.AddDays(1); }
        if (Rep == "L") while (Fecha.DayOfWeek == DayOfWeek.Saturday || Fecha.DayOfWeek == DayOfWeek.Sunday) Fecha = Fecha.AddDays(1);
        if (Fecha <= ahora) { if (Rep == "") return null; Fecha = Siguiente(Fecha, Rep, ahora); }   // ya pasó
        Texto = Limpiar(original); return this;
    }
    static DateTime? Fijo(DateTime ahora, int d, int m, int a) {
        if (a > 0 && a < 100) a += 2000; int an = a > 0 ? a : ahora.Year; var f = new DateTime(an, m, d); return a == 0 && f < ahora.Date ? f.AddYears(1) : f;
    }
    // Próxima vez de uno que se repite
    public static DateTime Siguiente(DateTime f, string rep, DateTime ahora) {
        var ini = f; int n = 0;
        do { n++; f = rep == "M" ? ini.AddMonths(n) : rep == "S" ? ini.AddDays(7 * n) : ini.AddDays(n); }
        while (f <= ahora || (rep == "L" && (f.DayOfWeek == DayOfWeek.Saturday || f.DayOfWeek == DayOfWeek.Sunday)));
        return f;
    }
    public static string NombreRep(string r) { return r == "D" ? Idioma.T("Todos los días") : r == "L" ? Idioma.T("Lunes a viernes") : r == "S" ? Idioma.T("Cada semana") : r == "M" ? Idioma.T("Cada mes") : ""; }
}
