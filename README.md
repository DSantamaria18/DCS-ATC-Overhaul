# DCS ATC Overhaul

ATC por voz en español para DCS World. Hablas con Rodadura, Torre, Aproximación, ATIS, AWACS, cisternas y JTAC por SRS, y te contestan con su propia voz.

Es un fork de **[DCS Theatre Control](https://github.com/Iceman1991/DCS-ATC-Release)**, el proyecto original en el que se basa todo el motor de ATC. Este fork añade el idioma de radio desacoplado, empezando por el español, y lo adapta a las misiones de nuestro escuadrón (generadas con DCS Retribution). Las novedades del proyecto original se siguen incorporando.

> **En desarrollo.** El español todavía está en sus primeras fases: solo hay unas pocas frases de ejemplo y aún no hay versión publicada del fork. La radio en inglés funciona igual que en el original.

## Qué cambia respecto al original

- **Idioma de radio desacoplado.** El motor sigue pensando en inglés y solo se traduce en los bordes:
  - **Entrada (piloto → motor):** tablas de variantes en español (`lang/es/entrada.jsonc`) que convierten lo que dices en la frase inglesa que el motor ya entiende. Lo que digas en inglés se sigue entendiendo.
  - **Salida (controlador → piloto):** tablas (`lang/es/salida.jsonc`) que pasan la respuesta del controlador al español antes del texto y la voz.
- **Ajuste `RadioLanguage`** en `config.jsonc`: `"en"` (por defecto, igual que el original) o `"es"`. Si faltan las tablas de un idioma, la radio queda en inglés.
- Puedes editar las tablas sin recompilar: un archivo con el mismo nombre en `lang\es\` dentro de la carpeta de instalación tiene prioridad sobre el incluido en el programa.
- Pruebas automáticas en Windows (GitHub Actions) en cada cambio.

### Hoja de ruta

1. Tablas completas de Rodadura y Torre en español.
2. Reconocimiento de voz multilingüe (modelo Whisper multilingüe en lugar de `small.en`) con vocabulario de radio en español.
3. Voces Piper en español para los controladores.
4. Resto de estaciones (Aproximación, AWACS, cisternas, JTAC, portaaviones) y nuevas funciones para el escuadrón.

## Funciones heredadas del original

- Cada aeródromo del mapa con su propia frecuencia (ATIS, Rodadura, Torre, Salidas, Aproximación). Pista según el viento y el terreno, ILS donde lo hay. Frecuencias propias en `frequencies.jsonc`.
- Procedimientos militares de radio: tú notificas (initial, overhead, base, final, ball…) y el controlador reacciona; si no notificas, te lo pide una vez y luego vienen las consecuencias (motor y al aire, wave off, sin autorización).
- Rodadura, Torre y Aproximación completas: puesta en marcha, rodaje y conflictos, autorizaciones de despegue y aterrizaje, circuito, vectores radar, esperas, avisos de tráfico, ILS con mal tiempo.
- Espacio aéreo: zona de control por aeródromo, tránsito, Centro y GCI, procedimientos propios por aeródromo en `charts.jsonc`.
- Helicópteros y CSAR, emergencias (mayday y pan-pan con prioridad), nota de aterrizaje, debriefing y libro de vuelo.
- Portaaviones (Marshal, Torre y LSO, Case I y Case III), AWACS de la misión (picture, bogey dope, declare, combate aéreo con brevity ATP 1-02.1), cisternas y JTAC/FAC(A) con 9-line.
- Tráfico IA de la misión que habla con el ATC, órdenes por voz a tus extremos IA, jefe de mecánicos por intercomunicador.
- Tres formas de hablar: voz por SRS, rueda de radio (teclado o HOTAS, también en VR) y menú F10.
- Multijugador (como anfitrión) y servidor dedicado, mapa de situación en el navegador (`http://localhost:18600/`).
- Funciona junto a DCS Retribution y DCS Liberation.

El detalle de todas las llamadas está en el manual del original: [English](docs/MANUAL.md) · [Deutsch](docs/ANLEITUNG.md). Todavía no hay manual en español.

## Requisitos

- Windows 10/11 de 64 bits y DCS World.
- SRS (DCS-SimpleRadio-Standalone), en cualquier carpeta o unidad. Se detecta solo o lo eliges en los ajustes.
- Micrófono y unos 1,2 GB de disco. El reconocimiento de voz usa la tarjeta gráfica dedicada si la hay (Vulkan: NVIDIA, AMD o Intel) y si no, la CPU.
- Para compilar: .NET 8 SDK.

## Instalación

Este fork todavía no publica instalador. Mientras tanto:

1. Compila el programa (ver [Código fuente](#código-fuente)). El instalador se genera con `installer\build.cmd` y necesita además el modelo de Whisper y las voces de Piper en `models\`, y whisper.cpp y Piper en `tools\` (no están en el repositorio por su tamaño; las fuentes están en `installer/THIRD-PARTY-NOTICES.txt`).
2. Cierra DCS y ejecuta `DCS-Theatre-Control-Setup.exe`. No necesita permisos de administrador, solo un aviso de Windows para `MissionScripting.lua`. SmartScreen puede quejarse porque el instalador no está firmado: «Más información» y «Ejecutar de todas formas».
3. Al final eliges las teclas de la rueda de radio y del push-to-talk, y se abre la ventana de ajustes (voces, velocidad, altímetro hPa/inHg, luces de pista, alcance del AWACS).
4. Para la radio en español, pon `"RadioLanguage": "es"` en `config.jsonc`.
5. **Pon `"UpdateCheck": false`** en `config.jsonc`. La comprobación de actualizaciones todavía apunta a las versiones del proyecto original y, si actualizas desde la app, sustituirías este fork por la versión original.

A partir de ahí el programa arranca con cada misión. Con la instalación «Personalizada» puedes quitar módulos que no uses (ATC, Centro, Range, AWACS, cisterna, JTAC, portaaviones, radio IA, personal de tierra), por ejemplo si un jugador real hace de AWACS o de Torre.

## Errores y problemas

Abre una [issue](../../issues) en este repositorio con una descripción breve. Herramientas útiles en la ventana de ajustes:

- **Advanced → Diagnostics → Create installation report**: versión, Windows y componentes de voz presentes.
- **Advanced → Diagnostics → Start radio self-test** y di «Radio check»: comprueba micrófono, Whisper, síntesis de voz y el puerto de SRS.
- **Create diagnostics zip**: reúne logs y configuración. Los logs pueden incluir indicativos y transcripciones de radio, así que revisa el archivo antes de compartirlo.

Los problemas del motor que también ocurran en inglés con la versión original conviene reportarlos en el proyecto original.

## Tecnología

Todo funciona en tu PC por defecto:

| Uso | Software | Modelo | Licencia |
|---|---|---|---|
| Reconocimiento de voz | whisper.cpp | OpenAI Whisper `small.en` (multilingüe previsto) | MIT |
| Voces | Piper con ONNX Runtime y espeak-ng | piper-voices: ryan, joe, alan, ljspeech, bryce (voces en español previstas) | según la voz; ryan es CC BY-NC-SA 4.0 (no comercial) |
| Sonido de radio, audio | FFmpeg, NAudio | | GPL-3.0, MIT |

Los controladores no son un chatbot ni usan un LLM: cada respuesta sale de reglas fijas en el código que siguen fraseología y procedimientos reales (FAA JO 7110.65, AIM, ICAO Doc 4444, CV NATOPS, ATP 1-02.1, ATP-56 y otros). El reconocimiento de voz solo convierte tu llamada en texto. Tanto el original como este fork se desarrollan con ayuda de un asistente de programación con IA (Claude, de Anthropic).

## Código fuente

La aplicación es C# (.NET 8, `src/DcsTheatreControl`); el hook de DCS y los scripts de misión son Lua (`mod/`, `mission/`, `export/`). Además hay pruebas (`tests/`), el instalador (`installer/`) y las tablas de idioma (`lang/`).

- Compilar: `dotnet build src/DcsTheatreControl -c Release`
- Pruebas: `tests\alle.cmd` (las suites de C#, el script de parcheo y, si hay DCS instalado, las suites de Lua; con una instalación de DCS en otra ruta, define `DCS_ROOT`). En GitHub Actions se ejecuta `DcsTheatreControl.exe --selftest` en cada push.
- Instalador: `installer\build.cmd` (Inno Setup 6 y FFmpeg en el PATH).

## Licencia

GNU GPL 3.0, ver [LICENSE](LICENSE). Este fork se distribuye bajo la misma licencia que el proyecto original. El software de terceros incluido mantiene su propia licencia (Whisper/whisper.cpp, Piper y piper-voices, FFmpeg, espeak-ng, NAudio), ver `installer/THIRD-PARTY-NOTICES.txt`.

Proyecto no oficial de aficionados, sin relación con Eagle Dynamics ni con el proyecto SRS.

## Créditos

Todo el motor de ATC, los procedimientos, las voces y el instalador vienen de **[DCS Theatre Control](https://github.com/Iceman1991/DCS-ATC-Release)**. Si te gusta, apoya el proyecto original.
