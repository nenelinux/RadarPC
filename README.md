# Radar PC

**Monitor de hardware para Windows** con un panel de vidrio en el escritorio y una barra tipo **notch** (estilo Mac) arriba de la pantalla. CPU, GPU, RAM, temperaturas, red, FPS y ping, más un montón de herramientas rápidas: capturas, portapapeles, clima, calendario, recordatorios y comandos del sistema.

**[Ver la página y descargar](https://nenelinux.github.io/RadarPC/)**

Los ojitos del logo son los de **Bindi**, la gatita que cuida tu PC. 🐾

<img src="docs/img/widget-gris.webp" width="290" alt="Widget de Radar PC">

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

### 🔔 El notch (barra superior estilo Mac)
Una barrita arriba de la pantalla que se abre al pasar el mouse. La barra cerrada puede mostrar hora, clima y temperaturas. Al abrirse tiene solapas:

- **Inicio** — buscador de archivos de la PC + herramientas de captura: **área**, **ventana**, **pantalla completa** y **texto por OCR**; **¿Qué suena?** reconoce la canción que está sonando en la PC (artista y tema); además **grabación de pantalla** con selector de demora.
- **Clima** — pronóstico **animado** por hora y por día.
- **Calendario** — con **feriados de Argentina** y sincronización opcional con **Google Calendar**.
- **Recordatorios** y **temporizadores**.
- **Notas** de colores con buscador. Las privadas se ocultan con contraseña y, si querés, las notas y los recordatorios se sincronizan entre tus PC con tu Google Drive.
- **Copiados** — historial del portapapeles (texto e imágenes), con opción de anclar y de guardar un texto como nota.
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

La barra cerrada del notch:

![Barra cerrada del notch](docs/img/barra-aviso.webp)

Algunas solapas:

| | |
|---|---|
| **Inicio** | **Clima** |
| ![Inicio](docs/img/inicio-negro.webp) | ![Clima](docs/img/clima-negro.webp) |
| **Notas** | **Notas ocultas** |
| ![Notas](docs/img/notas-negro.webp) | ![Notas ocultas](docs/img/notas-ocultas.webp) |
| **Copiados** | **Casa** |
| ![Copiados](docs/img/copiados-negro.webp) | ![Casa](docs/img/casa-negro.webp) |

Las capturas usan datos, canciones y archivos de ejemplo.

---

## 🚀 Instalación

Descargá la última versión desde [**Releases**](../../releases) y ejecutá **RadarPCSetup.exe**. No necesita instalar nada más.

> ℹ️ Como el `.exe` no está firmado, Windows SmartScreen puede avisar. Hacé clic en **Más información → Ejecutar de todas formas**.

## 🔧 Compilar desde el código

Doble clic en **`Compilar.bat`**: usa el compilador de C# que ya trae Windows, no hace falta instalar Visual Studio. El resultado queda en `build\RadarPC.exe`.

Hecho en **C#** (Windows Forms + GDI+, ventanas por capas con `UpdateLayeredWindow`).

> No hace falta ninguna clave para compilar. Solo la sincronización con Google Drive necesita un cliente OAuth propio: bajá el `client_secret….json` de tu proyecto de Google, guardalo en la carpeta `privado` y cambiá el ID en `src/Sincro.cs`. Sin eso, todo lo demás funciona igual. Los eventos de Google Calendar se leen, si querés, con la dirección secreta iCal de tu calendario.

---

## ☕ Apoyá el proyecto

Radar PC es gratis. Si te sirve y querés invitarme un cafecito, se agradece un montón:

**[☕ Invitame un café en Cafecito](https://cafecito.app/nenelinux)**

---

## Autor

Ricardo Rueda

## Licencia

MIT — ver [LICENSE](LICENSE).
