// Radar PC — configuración (config.json compatible con Monitor Overlay)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

public class Config {
    public Dictionary<string, object> V = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    public static string Carpeta {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RadarPC"); }
    }
    public static string Ruta { get { return Path.Combine(Carpeta, "config.json"); } }

    static Dictionary<string, object> Defaults() {
        var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        // Valores de fábrica
        d["monitor_index"] = 1;
        d["notch_sistema"] = true;
        d["posicion"] = "arriba-derecha";
        d["margen"] = 20;
        d["refresco_ms"] = 1000;
        d["mostrar_siempre"] = true;
        d["siempre_encima"] = false;
        d["color_texto"] = "#FFFFFF";
        d["color_etiqueta"] = "#A3AEBB";
        d["color_pista"] = "#2A3039";
        d["color_acento1"] = "#4FC3F7";
        d["color_acento2"] = "#7C8CFF";
        d["color_advertencia"] = "#FFB547";
        d["color_critico"] = "#FF5A5F";
        d["unidad_red"] = "Mbps";
        d["tema"] = "oscuro";
        d["sombra"] = true;
        d["modo_notch"] = false; d["estilo_notch_juego"] = "tira"; d["notch_estilo"] = "notch"; d["notch_tema"] = "clasico"; d["notch_lugar"] = "arriba"; d["notch_cielo"] = false; d["notch_centro"] = "fecha"; d["notch_proximo"] = true; d["notch_tamano"] = 100; d["notch_rueda"] = true; d["notch_bindi"] = "aveces";
        d["opacidad_notch"] = 0.53;
        d["efecto_panel"] = "acrilico";
        d["nivel_desenfoque"] = 4;
        d["relieve"] = false;
        d["borde_panel"] = true;
        d["borde_notch"] = false;
        d["color_fondo"] = "#08090B";
        d["mostrar_fps"] = true;
        d["modo_notch_tapado"] = true;
        d["mostrar_encabezado"] = false;
        d["ancho_panel"] = 290;
        d["escala"] = 1;
        d["transparencia_vidrio"] = 0.69;
        d["brillo_panel"] = 0;   // -1 más oscuro, 1 más claro
        d["fuente_etiqueta"] = "Segoe UI Variable Text";
        d["alarma_sonido"] = true;
        d["alarma_notificacion"] = true;
        d["alarma_mostrar_panel"] = true;
        d["alarma_segundos"] = 5;
        d["limite_cpu_temp"] = new object[] { 80, 90 };
        d["limite_gpu_temp"] = new object[] { 80, 88 };
        d["limite_cpu_uso"] = null;
        d["limite_ram_uso"] = new object[] { 85, 95 };
        d["limite_vram_uso"] = new object[] { 90, 98 };
        d["metricas"] = new object[] { "cpu_uso", "cpu_temp", "gpu_uso", "gpu_temp", "vram_uso", "ram_uso", "ram_gb", "red_bajada", "red_subida", "total_bajado", "total_subido", "bateria" };
        d["solo_clima_fuera_de_juego"] = true;
        d["solo_clima_red"] = true; d["solo_clima_calendario"] = true; d["no_juegos"] = ""; d["juegos_en_navegador"] = false; d["estilo_panel"] = "clasico"; d["solo_clima_temps"] = true; d["notch_escritorio"] = true; d["notch_monitor"] = -2; d["carpeta_capturas"] = ""; d["recortar_al_grabar"] = true; d["google_ics"] = ""; d["recordatorios"] = new object[0]; d["notas"] = new object[0]; d["notch_ocultar_maximizada"] = true; d["atajos"] = true; d["notch_avisos"] = true; d["tuya_id"] = ""; d["tuya_secreto"] = ""; d["tuya_region"] = "us"; d["casa_nombres"] = ""; d["casa_grupos"] = ""; d["notch_casa"] = false; d["esquina_activa"] = "ninguna"; d["notch_hora"] = false; d["notch_clima"] = true; d["notch_temps"] = true; d["notch_adaptativo"] = true; d["notch_retardo_ms"] = 1000; d["notch_aviso_musica"] = true; d["notch_capturas"] = true; d["portapapeles"] = true; d["portapapeles_max"] = 1000; d["portapapeles_dias"] = 0; d["accesos"] = "";
        d["musica"] = false;
        d["musica_letra"] = true; d["musica_letra_notch"] = true;
        d["musica_letra_ajuste_ms"] = 0;
        d["musica_ocultar_pausa_s"] = 60;
        d["musica_ignorar_navegadores"] = true;
        d["musica_portada_internet"] = true;
        // El clima viene apagado: al activarlo se le pregunta a la persona en qué ciudad vive
        d["clima"] = false;
        d["ciudad"] = "";
        d["clima_lat"] = null;
        d["clima_lon"] = null;
        d["clima_cada_min"] = 15;
        d["clima_animacion"] = "no";
        d["acento_auto"] = true;
        d["sync_recordatorios"] = true; d["sync_token"] = ""; d["sync_correo"] = ""; d["avisar_actualizaciones"] = true; d["version_vista"] = "";
        d["iniciar_con_windows"] = true;
        d["efecto_ventana"] = "ninguno";
        d["ping_host"] = "1.1.1.1"; d["titulo"] = "RADAR PC"; d["alarma_repetir_cada_s"] = 60;
        d["mostrar_modelos"] = true; d["modo_juego"] = false; d["modo_juego_v2"] = true; d["solo_juego_procesos"] = true; d["solo_juego_volumen"] = true; d["solo_juego_v1"] = true; d["paleta"] = "personal"; d["animacion_entrada"] = true; d["ojos_bindi"] = true; d["idioma"] = "es"; d["separadores_auto"] = true; d["clima_fondo_animado"] = true; d["texto_auto"] = true; d["musica_mantener_pausa"] = true; d["notch_auto_escala"] = true; d["panel_auto_escala"] = true; d["fondo_negro_juego"] = false;
        d["juego_estilo"] = "bento";   // cómo se ven los datos al jugar: bento, bento_grano, bento_gris o sueltos
        d["fondo_negro_juego"] = true;   // solo actúa junto con "separar_juego"
        d["debajo_de_todo"] = true; d["botones_wallpaper"] = true; d["color_botones"] = "";
        d["x"] = null; d["y"] = null;
        return d;
    }

    // Solo para instalaciones nuevas (y "Restablecer"): el tema transparente. A quien ya lo usaba no se le cambia nada.
    // Si la persona apagó los efectos de transparencia de Windows (o Windows los apagó por ser una PC justa), queda el clásico.
    static void TemaInicial(Dictionary<string, object> d) { if (!TransparenciaWindows) return; d["notch_tema"] = "transparente"; d["estilo_panel"] = "transparente"; }
    static bool TransparenciaWindows {
        get { try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) { object v = k == null ? null : k.GetValue("EnableTransparency"); return v == null || Convert.ToInt32(v) != 0; } } catch { return true; } }
    }

    // Valores de fábrica: se guarda la configuración por defecto (sin copiar la de Monitor Overlay)
    public static void Restablecer() {
        try {
            Directory.CreateDirectory(Carpeta);
            if (File.Exists(Ruta)) File.Copy(Ruta, Path.Combine(Carpeta, "config.anterior.json"), true);
            var d = Defaults(); TemaInicial(d);
            File.WriteAllText(Ruta, new JavaScriptSerializer().Serialize(d), new UTF8Encoding(false));
        } catch (Exception e) { Log.Error("restablecer: " + e.Message); }
    }

    public static bool Nueva;   // true si es una instalación limpia (no había configuración)
    public static Config Cargar() {
        var c = new Config();
        foreach (var kv in Defaults()) c.V[kv.Key] = kv.Value;
        try {
            Directory.CreateDirectory(Carpeta);
            string ruta = Ruta;
            Nueva = !File.Exists(ruta);
            if (!File.Exists(ruta)) {
                // Primera vez: traer la configuración de Monitor Overlay si existe
                string vieja = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorOverlay", "config.json");
                if (File.Exists(vieja)) File.Copy(vieja, ruta);
            }
            if (File.Exists(ruta)) {
                var js = new JavaScriptSerializer();
                var leido = js.DeserializeObject(File.ReadAllText(ruta, Encoding.UTF8)) as Dictionary<string, object>;
                // El instalador deja un archivo que solo dice si arranca con Windows: también es una instalación limpia
                bool limpia = leido != null && leido.Count <= 1 && (leido.Count == 0 || leido.ContainsKey("iniciar_con_windows"));
                if (limpia) { Nueva = true; TemaInicial(c.V); }
                if (leido != null) foreach (var kv in leido) c.V[kv.Key] = kv.Value;
                if (limpia) c.Guardar();
            } else { TemaInicial(c.V); c.Guardar(); }
        } catch (Exception e) { Log.Error("config: " + e.Message); }
        if (c.S("tema") == "claro") {
            c.V["color_texto"] = "#12161C"; c.V["color_etiqueta"] = "#5A6472"; c.V["color_pista"] = "#D6DCE4";
            c.V["color_acento1"] = "#0284C7"; c.V["color_acento2"] = "#6366F1";
            c.V["color_advertencia"] = "#C2410C"; c.V["color_critico"] = "#DC2626";
            if (c.D("transparencia_vidrio") < 0.7) c.V["transparencia_vidrio"] = 0.82;
        }
        return c;
    }

    public void Guardar() {
        try {
            var js = new JavaScriptSerializer();
            File.WriteAllText(Ruta, js.Serialize(V), new UTF8Encoding(false));
        } catch (Exception e) { Log.Error("guardar config: " + e.Message); }
    }
    public void Set(string k, object v) {
        // Releer del disco para no pisar valores de tema forzados
        V[k] = v;
        try {
            var js = new JavaScriptSerializer();
            Dictionary<string, object> disco = File.Exists(Ruta) ? js.DeserializeObject(File.ReadAllText(Ruta, Encoding.UTF8)) as Dictionary<string, object> : null;
            if (disco == null) disco = new Dictionary<string, object>();
            disco[k] = v;
            File.WriteAllText(Ruta, js.Serialize(disco), new UTF8Encoding(false));
        } catch (Exception e) { Log.Error("guardar clave: " + e.Message); }
    }

    public void SetVarios(Dictionary<string, object> cambios) {
        foreach (var kv in cambios) V[kv.Key] = kv.Value;
        try {
            var js = new JavaScriptSerializer();
            Dictionary<string, object> disco = File.Exists(Ruta) ? js.DeserializeObject(File.ReadAllText(Ruta, Encoding.UTF8)) as Dictionary<string, object> : null;
            if (disco == null) disco = new Dictionary<string, object>();
            foreach (var kv in cambios) disco[kv.Key] = kv.Value;
            File.WriteAllText(Ruta, js.Serialize(disco), new UTF8Encoding(false));
        } catch (Exception e) { Log.Error("guardar config: " + e.Message); }
    }
    // Valor tal como está en el disco (sin los colores que fuerza el tema claro)
    public object Crudo(string k) {
        try {
            var disco = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Ruta, Encoding.UTF8)) as Dictionary<string, object>;
            object o; if (disco != null && disco.TryGetValue(k, out o)) return o;
        } catch { }
        object v; return V.TryGetValue(k, out v) ? v : null;
    }
    public bool Has(string k) { object o; return V.TryGetValue(k, out o) && o != null; }
    public string S(string k) {
        if (k == "tema") { string t = S0(k); return t == "auto_windows" || t == "auto_fondo" ? TemaAuto.Resolver(t) : t; }
        return S0(k);
    }
    string S0(string k) { object o; return V.TryGetValue(k, out o) && o != null ? Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture) : ""; }
    public bool B(string k) { object o; if (!V.TryGetValue(k, out o) || o == null) return false; if (o is bool) return (bool)o; bool r; return bool.TryParse(Convert.ToString(o), out r) && r; }
    public double D(string k) {
        object o; if (!V.TryGetValue(k, out o) || o == null) return 0;
        try { return Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture); } catch { return 0; }
    }
    public int I(string k) { return (int)Math.Round(D(k)); }
    public double[] Par(string k) {
        object o; if (!V.TryGetValue(k, out o) || o == null) return null;
        var l = o as IList; if (l == null || l.Count < 2) return null;
        try { return new double[] { Convert.ToDouble(l[0], System.Globalization.CultureInfo.InvariantCulture), Convert.ToDouble(l[1], System.Globalization.CultureInfo.InvariantCulture) }; } catch { return null; }
    }
    public List<string> Lista(string k) {
        var r = new List<string>(); object o;
        if (V.TryGetValue(k, out o) && o is IList) foreach (var x in (IList)o) r.Add(Convert.ToString(x));
        return r;
    }
}

public static class Log {
    public static void Error(string t) {
        try {
            string ruta = Path.Combine(Config.Carpeta, "errores.log");
            Directory.CreateDirectory(Config.Carpeta);
            if (File.Exists(ruta) && new FileInfo(ruta).Length > 512 * 1024) File.Delete(ruta);
            File.AppendAllText(ruta, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + t + Environment.NewLine, Encoding.UTF8);
        } catch { }
    }
}
