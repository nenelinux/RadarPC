# Radar PC

**Monitor de hardware para Windows** con un panel de vidrio en el escritorio y una barra tipo **notch** (estilo Mac) arriba de la pantalla. CPU, GPU, RAM, temperaturas, red, FPS y ping, más un montón de herramientas rápidas: capturas, portapapeles, clima, calendario, recordatorios y comandos del sistema.

**[Ver la página y descargar](https://nenelinux.github.io/RadarPC/)**

Los ojitos del logo son los de **Bindi**, la gatita que cuida tu PC. 🐾

![Radar PC con el tema Transparente](docs/img/fondo-aurora.webp)

**[▶ Ver el video, medio minuto](https://nenelinux.github.io/RadarPC/#video)**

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

### 🎮 Notch gamer: para jugar con un solo monitor
No hace falta un segundo monitor. Mientras jugás, Radar PC se achica a una **barra fina arriba del juego** con FPS, CPU, GPU, temperaturas, memoria, red y hora. Los clics la atraviesan, así que no molesta, y al cerrar el juego vuelve todo a la normalidad.

![Notch gamer arriba de un juego: FPS, procesador, placa de video, memoria, red y hora](docs/img/notch-gamer.webp)

Para activarlo: clic derecho en el widget → **Modo notch al jugar**. Si un juego la tapa, ponelo en ventana sin bordes.

### 🖥️ Tablero Bento: para jugar con dos monitores
Al abrir un juego, el otro monitor se convierte en un **tablero** con FPS (actual, promedio, mínimo y milisegundos por cuadro), CPU, GPU, red, RAM, discos y clima. Al cerrar el juego vuelve tu fondo de pantalla.

![Tablero de vidrio sobre una aurora](docs/img/bento-aurora.webp)

| | |
|---|---|
| **Gris oscuro** | **Oscuro con grano** |
| ![Tablero gris oscuro](docs/img/bento-gris.webp) | ![Tablero oscuro con grano](docs/img/bento-grano.webp) |

El diseño se cambia con **clic derecho en el tablero**, sin salir del juego. También podés elegir **widgets sueltos**, que se mueven y cambian de tamaño por separado. Se activa en *Configuración → Widget de escritorio → Al jugar*.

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
- **Casa** — control de luces **WiZ** (se encuentran solas en el wifi) y de luces y enchufes **Smart Life**. Viene apagada: se activa en *Configuración → Notch*.
- **Música** — muestra lo que estás escuchando y la **letra** de la canción.

### ⌨️ Atajos globales
- `Alt + Espacio` → abre Inicio directo en el buscador.
- Doble `Alt` → abre la solapa Sistema lista para escribir un comando.
- `Ctrl + Alt + A / W / T / C / R` → captura de área, ventana, texto, color y grabación.
- Y más, todos configurables.

### ⚙️ Otras cualidades
- **Multi-monitor** (un notch por pantalla si querés).
- Tema **Transparente**: el notch y el widget muestran desenfocado tu fondo de pantalla o la ventana que tengan detrás. Además hay temas Horizonte, Clásico, Paneles y uno que copia el color de la barra de tareas.
- El notch puede ir **arriba en el centro o en cualquiera de las cuatro esquinas**.
- Animaciones **al ritmo del refresco** del monitor (60–170 Hz) y un medidor de rendimiento para diagnóstico.
- **Español e inglés**.

---

## 🔄 Las mismas notas en todas tus PC

1. Abrí **Configuración → General** y buscá *Tus notas en todas tus PC*.
2. Tocá **Conectar con Google**. Se abre tu navegador.
3. Elegí tu cuenta y aceptá. Si aparece una casilla para Google Drive, dejala tildada.
4. Instalá Radar PC en tu otra PC y repetí los pasos con la misma cuenta.

Lo que escribas en una aparece en las otras en un minuto, más o menos. Las notas se guardan en tu propio Google Drive, en una carpeta que solo usa Radar PC. Las notas ocultas viajan cifradas.

---

## 🖼️ Capturas

La barra cerrada del notch:

![Barra cerrada del notch](docs/img/barra-aviso.webp)

Algunas solapas:

| | |
|---|---|
| **Inicio** | **Clima** |
| ![Inicio](docs/img/inicio-transparente.webp) | ![Clima](docs/img/clima-transparente.webp) |
| **Notas** | **Notas ocultas** |
| ![Notas](docs/img/notas-transparente.webp) | ![Notas ocultas](docs/img/notas-ocultas.webp) |
| **Copiados** | **Casa** |
| ![Copiados](docs/img/copiados-transparente.webp) | ![Casa](docs/img/casa-transparente.webp) |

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
