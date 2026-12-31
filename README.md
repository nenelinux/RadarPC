# Radar PC

**Monitor de hardware para Windows** con un panel de vidrio en el escritorio y una barra tipo **notch** (estilo Mac) arriba de la pantalla. CPU, GPU, RAM, temperaturas, red, FPS y ping, más un montón de herramientas rápidas: capturas, portapapeles, clima, calendario, recordatorios y comandos del sistema.

**[Ver la página y descargar](https://nenelinux.github.io/RadarPC/)**

Los ojitos del logo son los de **Bindi**, la gatita que cuida tu PC. 🐾

![Panel de Radar PC](docs/img/panel.png)

---

## 📋 Qué es y qué hace (resumen completo)

Radar PC es **un solo `.exe`, sin instalar nada** (usa .NET Framework 4.8, ya incluido en Windows 10 y 11). Vive en la bandeja del sistema y te da dos cosas: un **panel** con el estado de tu PC y un **notch** lleno de herramientas.

### 🖥️ El panel de vidrio (escritorio)
Un panel translúcido (efecto acrílico/mica) que muestra en tiempo real:
- **CPU y GPU**: uso y temperatura (en naranja desde 70°, rojo desde 85°).
- **RAM y VRAM**: uso de memoria.
- **Red**: velocidad de bajada y subida, más el total descargado/subido.
- **Discos**: espacio libre y porcentaje usado de cada unidad.
- **Batería** (en notebooks) y **FPS** del juego que tengas en primer plano.
- Mini-gráficos de historial para ver cómo venían los valores.

Se puede mostrar **siempre** o **solo al jugar**, y se adapta si una ventana lo tapa.

### 🎮 Widgets separados al jugar
Al abrir un juego en pantalla completa, el panel se puede **separar en widgets chicos e independientes** (CPU, GPU, FPS, Red, Clima y Discos) con una animación; al cerrar el juego se vuelven a unir en uno solo. Cada widget se **arrastra por separado** y recuerda su lugar, tiene **barra de historial (sparkline)** y **fondo acrílico/mica**. Es opcional (se activa en *Widget de escritorio → Al jugar*).

![Widgets separados al jugar](docs/img/widgets-separados.png)

### 🔔 El notch (barra superior estilo Mac)
Una barrita arriba de la pantalla que se abre al pasar el mouse. La barra cerrada puede mostrar hora, clima y temperaturas. Al abrirse tiene solapas:

- **Inicio** — buscador de archivos de la PC + herramientas de captura: **área**, **ventana**, **pantalla completa** y **texto por OCR**; **¿Qué suena?** reconoce la canción que está sonando en la PC (artista y tema); además **grabación de pantalla** con selector de demora.
- **Clima** — pronóstico **animado** por hora y por día.
- **Calendario** — con **feriados de Argentina** y sincronización opcional con **Google Calendar**.
- **Recordatorios** y **temporizadores**.
- **Notas** rápidas.
- **Copiados** — historial del portapapeles (texto e imágenes), con opción de anclar.
- **Bandeja** — para guardar los archivos y fotos que más usás (arrastrás y soltás en el notch).
- **Sistema** — barra para ejecutar comandos de **CMD** (con opción de administrador) y programador de **apagado / reinicio / suspensión**, con captura de pantalla previa opcional.
- **Casa** — control de luces **WiZ** (se encuentran solas en el wifi, sin configurar nada).
- **Música** — muestra lo que estás escuchando y la **letra** de la canción.

### ⌨️ Atajos globales
- `Alt + Espacio` → abre Inicio directo en el buscador.
- Doble `Alt` → abre la solapa Sistema lista para escribir un comando.
- `Ctrl + Alt + A / W / T / C / R` → captura de área, ventana, texto, color y grabación.
- Y más, todos configurables.

### ⚙️ Otras cualidades
- **Multi-monitor** (un notch por pantalla si querés).
- Temas **claro/oscuro** y colores personalizables.
- Animaciones **al ritmo del refresco** del monitor (60–170 Hz) y un medidor de rendimiento para diagnóstico.
- **Español e inglés**.

---

## 🖼️ Capturas

La barra cerrada del notch (hora, clima, red y temperaturas):

![Barra colapsada del notch](docs/img/barra.png)

Algunas solapas:

| | |
|---|---|
| **Inicio** — buscador + capturas | **Clima** |
| ![Inicio](docs/img/notch-inicio.png) | ![Clima](docs/img/clima.png) |
| **Sistema** | **Casa** (luces WiZ) |
| ![Sistema](docs/img/sistema.png) | ![Casa](docs/img/casa.png) |
| **Música** | |
| ![Música](docs/img/musica.png) | |

Y la barra puede mostrar la **letra** de lo que estás escuchando, sincronizada:

![Letra en la barra](docs/img/letra.png)

---

## 🚀 Instalación

Descargá la última versión desde [**Releases**](../../releases) y ejecutá **RadarPCSetup.exe**. No necesita instalar nada más.

> ℹ️ Como el `.exe` no está firmado, Windows SmartScreen puede avisar. Hacé clic en **Más información → Ejecutar de todas formas**.

## 🔧 Compilar desde el código

Doble clic en **`Compilar.bat`**: usa el compilador de C# que ya trae Windows, no hace falta instalar Visual Studio. El resultado queda en `build\RadarPC.exe`.

Hecho en **C#** (Windows Forms + GDI+, ventanas por capas con `UpdateLayeredWindow`).

> No hace falta ninguna clave para compilar. Los eventos de Google Calendar se leen, si querés, con la dirección secreta iCal de tu calendario.

---

## ☕ Apoyá el proyecto

Radar PC es gratis. Si te sirve y querés invitarme un cafecito, se agradece un montón:

**[☕ Invitame un café en Cafecito](https://cafecito.app/nenelinux)**

---

## Autor

Ricardo Rueda

## Licencia

MIT — ver [LICENSE](LICENSE).
