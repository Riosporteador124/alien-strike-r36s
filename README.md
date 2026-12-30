<h1 align="center">Alien Strike: Blasting the Intruders</h1>
<p align="center"><strong>Port por Dani · R36S y R36S Max</strong><br>PC · Run &amp; Gun · R3 · 40–60 FPS</p>
<p align="center"><a href="https://github.com/Riosporteador124/alien-strike-r36s/releases/tag/r3"><img src="portada.webp" width="760" alt="Alien Strike · Blasting the Intruders · Port de PortsDani para R36S"></a></p>
<p align="center">
  <a href="https://github.com/Riosporteador124/alien-strike-r36s/releases/download/r3/ALIEN_STRIKE_PC_ADAPTADOR_DANI.zip"><img src="https://img.shields.io/badge/Descargar_R3-ZIP-C33424?style=for-the-badge" alt="Descargar el adaptador R3"></a>
  <a href="https://store.steampowered.com/app/2876150/?l=spanish"><img src="https://img.shields.io/badge/Steam-Juego_de_PC-174D72?style=for-the-badge" alt="Comprar en Steam"></a>
  <a href="https://www.gog.com/dreamlist/game/alien-strike-blasting-the-intruders"><img src="https://img.shields.io/badge/GOG_Dreamlist-Votar-7638A4?style=for-the-badge" alt="Votar en GOG Dreamlist"></a>
  <a href="https://riosporteador124.github.io/ports-by-dani/#ports"><img src="https://img.shields.io/badge/Cat%C3%A1logo-Ports-087F73?style=for-the-badge" alt="Catálogo de ports"></a>
</p>
<p align="center"><a href="#instalación">Instalación</a> · <a href="#controles">Controles</a> · <a href="#pantalla-y-rendimiento">Pantalla</a> · <a href="#código-del-port">Código</a> · <a href="https://github.com/Riosporteador124/alien-strike-r36s/releases/tag/r3">Ver release</a></p>

Corre, salta y dispara en ocho direcciones para defender la ciudad de una invasión alienígena. R3 adapta los controles y la interfaz a las pantallas de la familia R36S.

> [!IMPORTANT]
> Necesitas tu propia instalación de **Windows x64, versión 0.9.7**. El preparador verifica los archivos mediante SHA-256. Antes de comprar, comprueba que puedes conseguir esa revisión. La versión que distribuye la tienda puede cambiar.

**[Comprar el juego en Steam](https://store.steampowered.com/app/2876150/?l=spanish)** · **[Votar por el juego en GOG Dreamlist](https://www.gog.com/dreamlist/game/alien-strike-blasting-the-intruders)**  
La ficha de GOG recoge votos para solicitar el juego. El ZIP de PortsDani incluye el adaptador, los preparadores y las bibliotecas de compatibilidad. Los datos originales los aporta cada jugador.

## Ficha técnica

| Componente | Requisito |
| --- | --- |
| Juego de origen | Alien Strike 0.9.7 · Unity 2022.3.62f2 Mono |
| Sistema | Linux AArch64 con soporte ARMhf, GLES 3 y controles de PortMaster |
| Preparador | Consola de 64 bits o PC con Windows |
| Ejecución | Unity Mono ARMv7 y bibliotecas de 32 bits |
| Espacio adicional | 4 GiB para instalar desde cero · 700 MB para actualizar desde R2 |

## Instalación

1. [Descarga ALIEN_STRIKE_PC_ADAPTADOR_DANI.zip](https://github.com/Riosporteador124/alien-strike-r36s/releases/download/r3/ALIEN_STRIKE_PC_ADAPTADOR_DANI.zip) y extráelo en `ports/`. Deja juntos `Alien Strike - Blasting the Intruders.sh` y la carpeta `alienstrike/`.
2. Copia las dos carpetas de la misma instalación de Windows. Conserva los nombres, los espacios y las subcarpetas.

| Carpeta de PC | Destino dentro de `ports/` |
| --- | --- |
| `Alien Strike - Blasting the Intruders_Data/` | `alienstrike/gamedata/Alien Strike - Blasting the Intruders_Data/` |
| `MonoBleedingEdge/etc/` | `alienstrike/gamedata/MonoBleedingEdge/etc/` |

3. Conecta la consola a Internet para obtener los componentes de Unity y abre **Ports → Alien Strike**. Durante la preparación puedes cancelar con **Select + Start**. El siguiente inicio reutiliza las etapas terminadas.
4. Cuando hayas comprobado que el juego arranca, puedes retirar la copia de `gamedata/`. Guarda los originales en el PC y conserva `game/` y `saves/` en la consola.

<details>
<summary><strong>Preparar en Windows o sin conexión</strong></summary>

En Windows, extrae el ZIP en una ruta corta y copia las carpetas indicadas en el paso 2. Ejecuta `alienstrike/Preparar en Windows.cmd`. Al terminar, copia el lanzador y la carpeta completa a `ports/`.

Para preparar sin conexión, descarga antes los dos instaladores oficiales de Unity 2022.3.62f2. Colócalos directamente en `alienstrike/gamedata/` con sus nombres originales y sin ejecutarlos.

- [Módulo de Android](https://download.unity3d.com/download_unity/7670c08855a9/TargetSupportInstaller/UnitySetup-Android-Support-for-Editor-2022.3.62f2.exe)
- [Editor de Windows x64](https://download.unity3d.com/download_unity/7670c08855a9/Windows64EditorInstaller/UnitySetup64-2022.3.62f2.exe)

</details>

## Actualizar desde R2

Si ya preparaste la edición 0.9.7 con R2, haz una copia de seguridad de `alienstrike/saves/` y deja 700 MB libres. Extrae R3 sobre la instalación conservando **game** y **saves**. Abre el juego desde Ports o ejecuta el preparador de Windows. R3 actualiza la biblioteca de la interfaz sin pedir otra vez los datos originales.

## Controles

| Acción | Botón |
| --- | --- |
| Empezar en la pantalla de título | Start |
| Moverse | Cruceta o stick izquierdo |
| Confirmar y saltar | Botón frontal inferior |
| Disparar | Botón frontal izquierdo |
| Mostrar u ocultar los FPS | R3 |
| Cancelar la preparación | Select + Start |

## Pantalla y rendimiento

| Modelo | Imagen |
| --- | --- |
| R36S y pantallas 4:3 | La escena ocupa toda la pantalla sin recortes. Los elementos se ven más altos que en 16:9. |
| R36S Max con panel 720 × 720 | Imagen 16:9 centrada, con franjas arriba y abajo. |

El escenario se dibuja a 480 × 270 y la interfaz a 640 × 360 para mejorar la legibilidad. Dani reporta un rendimiento de **40–60 FPS** con el límite configurado en 60 FPS. Pulsa R3 para consultar el rendimiento real durante la partida.

La distribución incluye un perfil para RK3326 con Mali 11.7 y ArkOS4Clone 20261008. Quedan por verificar el arranque físico con ese perfil, la preparación completa en consola y las fases posteriores a la primera.

## Solución de problemas

| Problema | Qué revisar |
| --- | --- |
| El preparador rechaza los datos | Comprueba la versión 0.9.7 y la estructura de ambas carpetas. |
| La preparación se detiene | Revisa el espacio, la conexión o los dos instaladores locales. Consulta `alienstrike/reports/instalacion.log`. |
| El juego se cierra | Comprueba ARMhf y GLES 3. Conserva `alienstrike/log.txt` y `alienstrike/reports/ports.log`. |

[Informar de un problema](https://github.com/Riosporteador124/alien-strike-r36s/issues/new) · Incluye el modelo, el sistema, el método de preparación y la pantalla donde ocurrió el fallo. Revisa los registros antes de compartirlos.

<details>
<summary><strong>Comprobar la descarga en PowerShell</strong></summary>

```powershell
Get-FileHash .\ALIEN_STRIKE_PC_ADAPTADOR_DANI.zip -Algorithm SHA256
```

SHA-256 esperado · `18cda5aa71121b3cfa01d957441da6ddbec547d1b4c6e7953f275176f9677429`

</details>

## Código del port

Los archivos de [código](codigo/) permiten consultar la adaptación. Para instalarla usa el ZIP de la release, que contiene también los componentes ejecutables.

| Componente | Fuentes |
| --- | --- |
| Inicio | [Lanzador](codigo/alienstrike/launch.sh) · [Compatibilidad](codigo/alienstrike/compat/) |
| Preparación | [Preparador](codigo/alienstrike/preparar.py) · [Herramientas](codigo/alienstrike/tools/) |
| Controles y Unity | [AlienPad.cs](codigo/alienstrike/source/AlienPad.cs) · [Program.cs](codigo/alienstrike/source/Program.cs) |
| Gráficos | [Pantalla](codigo/alienstrike/source/display.c) · [Fotogramas](codigo/alienstrike/source/frames.c) |

## Créditos y licencias

**[Dani](https://github.com/Riosporteador124)** · Adaptación para consolas portátiles.  
**Combo Game Studio** · Desarrollo del juego original.

Proyecto independiente de PortsDani. El juego y sus recursos pertenecen a sus titulares. Consulta los [avisos de terceros](avisos/), incluidos [PortMaster-Unity](avisos/PortMaster-Unity.txt), [Mono.Cecil](avisos/Mono.Cecil.txt) y [SDL2](avisos/SDL2.txt).

<p align="center"><a href="https://github.com/Riosporteador124/alien-strike-r36s/releases/download/r3/ALIEN_STRIKE_PC_ADAPTADOR_DANI.zip"><strong>Descargar R3</strong></a> · <a href="https://riosporteador124.github.io/ports-by-dani/#ports">Más ports de Dani</a></p>
