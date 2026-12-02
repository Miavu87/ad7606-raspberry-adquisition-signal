# Adquisión de señales eléctricas mediante Raspberry, chip AD7606 y placa de adaptación

🇬🇧 [Read in English](README.md)

![Software](https://img.shields.io/badge/software-GPL--3.0-blue)
![Hardware](https://img.shields.io/badge/hardware-CERN--OHL--S--2.0-green)

Este proyecto implementará un sistema para captura de señales eléctricas,  mediante una placa electrónica que adaptará las señales y hará de interfaz entre el chip AD7606 (placa) y una Raspberry Pi 3B. Además de la construcción de la placa, se desarrolla el software necesario para realizar las capturas de señales.

Para la comunicación con la placa, la Rpi utilizará la librería libiio y sus elementos asociados, con lo que se puede conseguir la captura de señales en la propia Rpi o en un dispositivo remoto conectado a la misma red.

Además del hardware, se desarrolla el software necesario para la captura de señales:
- Programa implementado en Python que capturará las señales y guardará las señales para visualizado posterior.
- Programa desarrollado en C# que permite visualizar las gráficas capturadas además de realizar capturas remotas de señales y visualización de las señales en tiempo real (pseudo-osciloscopio). Se desarrolla una versión para windows (con interfaz a través del framework WPF) y una versón multiplataforma (windows y linux) a través de .NET y con interfaz a través del framework Avalonia con las mismas prestaciones. 

![Placa v106](docs/images/Placa_v106_1.jpg)

![Conjunto v106](docs/images/Caja_v106_2.jpg)

![Programa C#](docs/images/Programa_csharp_avalonia.png)

<p><img src="docs/images/AD7606_1.jpg" width="300">&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;<img src="docs/images/AD7606_2.jpg" width="273"></p>

<br>

## Hardware

A lo largo del proyecto se han diseñado tres versiones de placas que ahora describiremos muy brevemente. 

En la carpeta de [`hardware`](hardware/) se incluye una descripcion más detallada de cada una de las versiones y los archivos necesarios para su construcción:
- Esquema en KiCAD.
- PCB disdeñada en KiCAD
- Device tree para la definición de pines en la Rpi. 


### Versión 5:
La tarjeta se construye con componentes THT y consta de 8 entradas:

- 6 entradas sin aislamiento galvánico. Mediante interruptor se selecciona el nivel de entrada máxima:

    - Entrada directa hasta 10 voltios.
    - Entrada con divisor de tensión y entrada máxima de 100 voltios.

- 2 entradas con aislamiento galvánico mediante transformador. Mediante interruptor se selecciona el nivel de entrada máxima:
    - Entrada hasta 100v eficaces (140 voltios de pico).
    - Entrada hasta 430v eficaces (608 voltios de pico).

Por interruptor se puede seleccionar el nivel de tierra en 0 o 2,5 voltios.

Para usos exteriores o alimentaciones se pueden sacar 2,5 voltios, 5 voltios, 3,3 voltios y 0 voltios. Existen restricciones de carga dado que esa alimentación la proporciona la RPi.

Se añaden protecciones del nivel de entrada del chip AD7606 para que no se dañe (protecciones por zener).

Las salidas de la placa E/S se conectan a un dispositivo externo mediante interfaz GPIO. Se ha instalado conector compatible con Raspberry 3.

En su [`carpeta`](hardware/Placa_v5) se incluye:
- [`Descripcion y Manual de diseño`](hardware/Placa_v5/Manual_de_diseno_Placa_v5.pdf)
- Proyecto de KiCAD: [`KiCAD`](hardware/Placa_v5/kicad/)
- Esquema: [`hardware/Placa_v5/schematic.pdf`](hardware/Placa_v1/schematic.pdf)
- PCB: [`hardware/Placa_v5/pcb.pdf`](hardware/Placa_v5/pcb.pdf)  y archivos [`PCB`](hardware/Placa_v5/kicad/pcb/)
- Ficheros de fabricación: [`Gerbers`](hardware/Placa_v5/kicad/gerber/)
- Lista de materiales:[`BOM`](hardware/Placa_v5/kicad/bom.csv)


### Version 106 (más moderna):
La tarjeta se construye con componentes SMD y constará de 8 entradas:
- Con aislamiento galvánico mediante chip AMC1200. Mediante interruptor se selecciona el nivel de entrada máxima:
    - Entrada hasta 20 Vrms (25 voltios de pico)
    - Entrada hasta 570 Vrms (800 voltios de pico)

Para posibles alimentaciones a dispositivos externos o pruebas se proporcionan puntos de tensión a 0v, 3,3v y 5v.

Se proporciona punto de conexión de 5v aislados (extraidos de chip B0505S).

Las salidas de la placa E/S se conectan a un dispositivo externo mediante interfaz GPIO. Se ha instalado conector compatible con Raspberry 3.

En su [`carpeta`](hardware/Placa_v106) se incluye:
- [`Descripcion y Manual de diseño`](hardware/Placa_v106/Manual_de_diseno_Placa_v106.pdf)
- Proyecto de KiCAD: [`KiCAD`](hardware/Placa_v106/kicad/)
- Esquema: [`hardware/Placa_v106/schematic.pdf`](hardware/Placa_v106/schematic.pdf)
- PCB: [`hardware/Placa_v106/pcb.pdf`](hardware/Placa_v106/pcb.pdf) y archivos [`PCB`](hardware/Placa_v106/kicad/pcb/)
- Ficheros de fabricación: [`Gerbers`](hardware/Placa_v106/kicad/gerber/)
- Lista de materiales:[`BOM`](hardware/Placa_v106/kicad/bom.csv)


### Versión 1 (más antigua):
Es la placa con la que se inició el proyecto y construida de manera bastante rudimentaria.

La tarjeta consta de 8 entradas:

- 6 entradas sin aislamiento galvánico. Mediante interruptor se selecciona el nivel de entrada máxima:
    - Entrada directa hasta 10 voltios.
    - Entrada con divisor de tensión y entrada máxima de 100 voltios.

- 2 entradas con aislamiento galvánico mediante transformador. Mediante interruptor se selecciona el nivel de entrada máxima:
    - Entrada hasta 100v eficaces (140 voltios de pico).
    - Entrada hasta 430v eficaces (608 voltios de pico).

Por interruptor se puede seleccionar el nivel de tierra en 0 o 2,5 voltios.

Para usos exteriores o alimentaciones se pueden sacar 2,5 voltios, 5 voltios, 3,3 voltios y 0 voltios. Existen restricciones de carga dado que esa alimentación la proporciona la RPi.

Se añaden protecciones del nivel de entrada del chip AD7606 para que no se dañe (protecciones por zener).

Las salidas de la placa E/S se conectan a un dispositivo externo mediante interfaz GPIO. Se ha instalado conector compatible con Raspberry 3.

En su [`carpeta`](hardware/Placa_v1) se incluye:
- [`Descripcion y Manual de diseño`](hardware/Placa_v1/Manual_de_diseno_Placa_v1.pdf)
- Proyecto de KiCAD: [`KiCAD`](hardware/Placa_v1/kicad/)
- Esquema: [`hardware/Placa_v1/schematic.pdf`](hardware/Placa_v1/schematic.pdf)
- PCB: [`hardware/Placa_v1/pcb.pdf`](hardware/Placa_v1/pcb.pdf) y archivos [`PCB`](hardware/Placa_v1/kicad/pcb/)
- Ficheros de fabricación: [`Gerbers`](hardware/Placa_v1/kicad/gerber/)
- Lista de materiales:[`BOM`](hardware/Placa_v1/kicad/bom.csv)


### Cajas
Por si resultara de interés, se diseñan cajas para impresión 3D de cada una de las placas, asi como para la formación de un conjunto (placa + Rpi).

![Conjunto v106](docs/images/Caja_v106_2.jpg)

Existen dos modelos de cajas: uno para las placas v1 y v5 que llevan el conector del cable de la RPi en la parte inferior y otro para la placa v106. Para cada una de las placas se incluyen dos modelos de placas (una más alta y otra más baja) por si se utilizará otro tipo chip en lugar del HW-AD7606-F4.


- En la [`carpeta para v1 y v5`](hardware/Cajas/Placas_v1_y_v5/) se incluyen los archivos creados con Blender y los archivos stl para impresora 3D.
![Caja alta para v1 y v5](docs/images/Caja_v5_3.jpg)

<br>

- En la [`carpeta para v106`](hardware/Cajas/Placas_v106/) se incluyen los archivos creados con Blender y los archivos stl para impresora 3D.
![Conjunto v106](docs/images/Caja_v106_3.jpg)

<br>

## Software

El proyecto consta de varios subproyectos de programas de software necesarios. En la carpeta de [`software`](software/) se incluyen todo lo referente a los programas, código y se incluye una descripcion más detallada de cada una de los componentes ( [`Manual y pruebas del software`](software/Manual_y_pruebas_de_software.pdf) ).

### Programa de Python

Se crea script de Python para realizar las medidas. 

En la [`carpeta de código (Python)`](software/Python) se incluye todo el código y todos los archivos de desarrollo.

El script se llama “Medidas_AD7606” y su finalidad principal será el registro de señales de señales (sobre todo eventos) por parte de la RPi evitando un ordenador dedicado para la captura. No obstante puede ser ejecutado desde cualquier PC para captura remota. Una vez realizadas las capturas se pueden visualizar sus archivos desde cualquier PC. Un resumen de sus prestaciones será:

- Para las medidas con el AD7606 se usa la librería pyadi-iio (import adi) que hace de interfaz, a traves de pylibiio, con la librería libiio (librería de C).
- La configuración de las medidas se realizará a través del archivo CONFIG.ini (seleccion de canales a grabar, relaciones de transformación, tipo de medidas, tiempos de buffer, umbrales para disparo de eventos, etc...).
- Durante las medidas se irán guardando los datos en un array de medidas FIFO (con los nanosegundos y los valores medidos por el ad7606).
- Se pueden realizar medidas por **eventos** (el sistema ante la ocurrencia de un evento, grabará un archivo con la medida del pre y el post evento) y  **continua** (se graba de manera continua)
- En las medidas por eventos, comprueba si algun canal sobrepasa el umbral y en ese caso guarda en un archivo npz (numpy comprimido) el tiempo pre-evento configurado más el tiempo post-evento configurado.
- Tanto en medida continua como por eventos comprueba, registra y muestra las variaciones de los estados / niveles de los canales. En caso de variacón se guarda registro en modo texto de las variaciones.
- Las medidas de los canales pueden ser RMS o instantáneas.
- Se crea un escuchador de teclado para interactuar durante las medidas (F para acabar y E para generar un evento ficticio).
- El programa puede ir grabando los cortes y reposiciones en un archivo llamado ESTADO_CANALES-NOMBRE-DADO_FECHA_HORA_DE_INICIO (p.e: ESTADO_CANALES-NOMBRE_14_12_2022_12_4_19.txt)
- El programa graba cada evento en un archivo llamado EVENTO-NOMBRE_DADO_FECHA_HORA_DE_INICIO (p.e: EVENTO-NOMBRE_14_12_2022_12_4_19.txt)

Se incluye una descripcion más detallada en el [`Manual y pruebas del software`](software/Manual_y_pruebas_de_software.pdf).

#### Requisitos
- Python 3.11+
- Dependencias principales (no exhaustivo): `pyadi-iio`, `numpy`, `configparser`, `loging`, `json`

![Inicio](docs/images/Programa_python_inicio_1.png)

![Capturando](docs/images/Programa_python_capturando_1.png)


### Programa de C# y multiplataforma

Programa desarrollado en C# que a través de .NET y con interfaz a través del framework Avalonia se consigue una versión multiplataforma (Windows y Linux).

En la [`carpeta de código (CSharp_Avalonia)`](software/CSharp_Avalonia) se incluye todo el código y todos los archivos de desarrollo.

Las funciones principales del programa serán:

- Ventana de configuración para construir el archivo CONFIG.ini
- Captura remota de las señales que sirve la RPi. Funciones similares al script de python pero en entorno visual.
- Visión de las señales previamente capturadas para análisis. Se utiliza la **GENIAL** librería ScottPlot (https://github.com/ScottPlot/ScottPlot) - (https://scottplot.net/).
- Monitorización continua de señales (pseudo osciloscopio).

Se incluye una descripcion más detallada en el [`Manual y pruebas del software`](software/Manual_y_pruebas_de_software.pdf).

#### Requisitos
- .NET SDK 8+
- Dependencias principales (no exhaustivo): `Àvalonia`, `ScottPlot`, `numSharp`, `libiio`


![Capturando](docs/images/Programa_csharp_capturando_1.png)

<br>

![Osciloscopio](docs/images/Programa_csharp_osciloscopio_2.png)

<br>

![Consfiguracion](docs/images/Programa_csharp_configuracion_2.png)


### Programa de C# y Windows

Programa desarrollado en C# que a través de .NET y con interfaz a través del framework WPF se consigue una versión para Windows.

En la [`carpeta de código (CSharp_WPF)`](software/CSharp_WPF) se incluye todo el código y todos los archivos de desarrollo. Se incluye una descripcion más detallada en el [`Manual y pruebas del software`](software/Manual_y_pruebas_de_software.pdf).


![Capturando](docs/images/Programa_csharp_wpf.png)

<br>

![Osciloscopio](docs/images/Programa_csharp_wpf_2.png)


#### Requisitos
- .NET SDK 8+
- Dependencias principales (no exhaustivo): `Àvalonia`, `ScottPlot`, `numSharp`, `libiio`

<br>

## Licencia

Este proyecto usa [`licencias`](/LICENSE) distintas según el contenido:

| Contenido | Carpeta | Licencia |
|---|---|---|
| Hardware (esquemáticos, PCB, Gerbers) | `hardware/` | [CERN-OHL-S v2](hardware/LICENSE) |
| Software (Python y C#) | `python/`, `csharp/` | [GPL v3](software/LICENSE) |
| Documentación e imágenes | `docs/` | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |

Las licencias son de tipo copyleft: puedes usar, modificar y vender este
proyecto, pero las versiones derivadas que distribuyas deben publicarse bajo
la misma licencia, con sus fuentes.

<br>

## Autor

José Marcos Carrera Cabañeros, [@miavu87](https://github.com/miavu87)