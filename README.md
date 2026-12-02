# Electrical signal acquisition using a Raspberry Pi, the AD7606 chip and an adapter board

*Translated from Spanish by AI. Apologies for any possible errors.*
🇪🇸 [Leer en español](README.es.md)


![Software](https://img.shields.io/badge/software-GPL--3.0-blue)
![Hardware](https://img.shields.io/badge/hardware-CERN--OHL--S--2.0-green)

This project implements a system for capturing electrical signals, using an electronic board that conditions the signals and acts as the interface between the AD7606 chip (on the board) and a Raspberry Pi 3B. Besides building the board, the software needed to capture the signals is also developed.

To communicate with the board, the Raspberry Pi uses the libiio library and its associated components, which makes it possible to capture signals on the Raspberry Pi itself or on a remote device connected to the same network.

In addition to the hardware, the software required for signal capture is developed:
- A Python program that captures the signals and saves them for later viewing.
- A C# program that displays the captured graphs, performs remote signal captures and shows the signals in real time (pseudo-oscilloscope). Two versions are developed with the same features: a Windows version (interface built with the WPF framework) and a cross-platform version (Windows and Linux) built on .NET with the Avalonia framework.

![Board v106](docs/images/Placa_v106_1.jpg)

![Assembly v106](docs/images/Caja_v106_2.jpg)

![C# program](docs/images/Programa_csharp_avalonia.png)

<p><img src="docs/images/AD7606_1.jpg" width="300">&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;<img src="docs/images/AD7606_2.jpg" width="273"></p>

<br>

## Hardware

Three board versions have been designed throughout the project; they are described briefly below.

The [`hardware`](hardware/) folder contains a more detailed description of each version and the files needed to build it:
- KiCad schematic.
- PCB designed in KiCad.
- Device tree for the pin definitions on the Raspberry Pi.


### Version 5
The board is built with THT components and has 8 inputs:

- 6 inputs without galvanic isolation. The maximum input level is selected with a switch:

    - Direct input up to 10 volts.
    - Input with voltage divider and a maximum of 100 volts.

- 2 inputs with galvanic isolation through a transformer. The maximum input level is selected with a switch:
    - Input up to 100 V RMS (140 V peak).
    - Input up to 430 V RMS (608 V peak).

The ground level can be set to 0 or 2.5 volts with a switch.

For external use or power supply, 2.5 V, 5 V, 3.3 V and 0 V outputs are available. There are load restrictions, since this power is supplied by the Raspberry Pi.

Protections (Zener diodes) are added to the AD7606 chip inputs so that it is not damaged.

The I/O board outputs are connected to an external device through the GPIO interface. A Raspberry Pi 3 compatible connector is fitted.

Its [`folder`](hardware/Placa_v5) contains:
- [`Description and design manual`](hardware/Placa_v5/Manual_de_diseno_Placa_v5.pdf)
- KiCad project: [`KiCad`](hardware/Placa_v5/kicad/)
- Schematic: [`hardware/Placa_v5/schematic.pdf`](hardware/Placa_v5/schematic.pdf)
- PCB: [`hardware/Placa_v5/pcb.pdf`](hardware/Placa_v5/pcb.pdf) and [`PCB`](hardware/Placa_v5/kicad/pcb/) files
- Manufacturing files: [`Gerbers`](hardware/Placa_v5/kicad/gerber/)
- Bill of materials: [`BOM`](hardware/Placa_v5/kicad/bom.csv)


### Version 106 (newest)
The board is built with SMD components and has 8 inputs:
- Galvanic isolation through the AMC1200 chip. The maximum input level is selected with a switch:
    - Input up to 20 Vrms (25 V peak).
    - Input up to 570 Vrms (800 V peak).

Test points at 0 V, 3.3 V and 5 V are provided for powering external devices or for testing.

An isolated 5 V connection point is also provided (taken from a B0505S chip).

The I/O board outputs are connected to an external device through the GPIO interface. A Raspberry Pi 3 compatible connector is fitted.

Its [`folder`](hardware/Placa_v106) contains:
- [`Description and design manual`](hardware/Placa_v106/Manual_de_diseno_Placa_v106.pdf)
- KiCad project: [`KiCad`](hardware/Placa_v106/kicad/)
- Schematic: [`hardware/Placa_v106/schematic.pdf`](hardware/Placa_v106/schematic.pdf)
- PCB: [`hardware/Placa_v106/pcb.pdf`](hardware/Placa_v106/pcb.pdf) and [`PCB`](hardware/Placa_v106/kicad/pcb/) files
- Manufacturing files: [`Gerbers`](hardware/Placa_v106/kicad/gerber/)
- Bill of materials: [`BOM`](hardware/Placa_v106/kicad/bom.csv)


### Version 1 (oldest)
This is the board the project started with, built in a fairly rudimentary way.

The board has 8 inputs:

- 6 inputs without galvanic isolation. The maximum input level is selected with a switch:
    - Direct input up to 10 volts.
    - Input with voltage divider and a maximum of 100 volts.

- 2 inputs with galvanic isolation through a transformer. The maximum input level is selected with a switch:
    - Input up to 100 V RMS (140 V peak).
    - Input up to 430 V RMS (608 V peak).

The ground level can be set to 0 or 2.5 volts with a switch.

For external use or power supply, 2.5 V, 5 V, 3.3 V and 0 V outputs are available. There are load restrictions, since this power is supplied by the Raspberry Pi.

Protections (Zener diodes) are added to the AD7606 chip inputs so that it is not damaged.

The I/O board outputs are connected to an external device through the GPIO interface. A Raspberry Pi 3 compatible connector is fitted.

Its [`folder`](hardware/Placa_v1) contains:
- [`Description and design manual`](hardware/Placa_v1/Manual_de_diseno_Placa_v1.pdf)
- KiCad project: [`KiCad`](hardware/Placa_v1/kicad/)
- Schematic: [`hardware/Placa_v1/schematic.pdf`](hardware/Placa_v1/schematic.pdf)
- PCB: [`hardware/Placa_v1/pcb.pdf`](hardware/Placa_v1/pcb.pdf) and [`PCB`](hardware/Placa_v1/kicad/pcb/) files
- Manufacturing files: [`Gerbers`](hardware/Placa_v1/kicad/gerber/)
- Bill of materials: [`BOM`](hardware/Placa_v1/kicad/bom.csv)


### Enclosures
In case they are of interest, enclosures for 3D printing have been designed for each of the boards, as well as for assembling a complete unit (board + Raspberry Pi).

![Assembly v106](docs/images/Caja_v106_2.jpg)

There are two enclosure models: one for boards v1 and v5, which have the Raspberry Pi cable connector on the bottom, and another for board v106. Each board has two variants (a taller one and a shorter one) in case a different chip is used instead of the HW-AD7606-F4.


- The [`folder for v1 and v5`](hardware/Cajas/Placas_v1_y_v5/) contains the Blender files and the STL files for 3D printing.
![Tall enclosure for v1 and v5](docs/images/Caja_v5_3.jpg)

<br>

- The [`folder for v106`](hardware/Cajas/Placas_v106/) contains the Blender files and the STL files for 3D printing.
![Assembly v106](docs/images/Caja_v106_3.jpg)

<br>

## Software

The project consists of several software subprojects. The [`software`](software/) folder contains all the programs and code, together with a more detailed description of each component ([`Software manual and tests`](software/Manual_y_pruebas_de_software.pdf)).

### Python program

A Python script is provided to take the measurements.

The [`code folder (Python)`](software/Python) contains all the code and development files.

The script is called "Medidas_AD7606" and its main purpose is to record signals (especially events) on the Raspberry Pi, avoiding the need for a dedicated computer for capture. It can also be run from any PC for remote capture. Once captured, the files can be viewed from any PC. Summary of its features:

- Measurements with the AD7606 use the pyadi-iio library (`import adi`), which acts as the interface, through pylibiio, to the libiio library (a C library).
- Measurements are configured through the CONFIG.ini file (channels to record, transformation ratios, measurement type, buffer times, event trigger thresholds, etc.).
- During measurement, data are stored in a FIFO array (with the nanosecond timestamps and the values measured by the AD7606).
- Measurements can be made by **events** (when an event occurs, the system saves a file with the pre-event and post-event measurements) or **continuously** (data are recorded continuously).
- In event mode, the script checks whether any channel exceeds the threshold and, if so, saves the configured pre-event time plus the configured post-event time in an npz file (compressed NumPy).
- In both continuous and event mode, it checks, records and displays changes in channel states/levels. When a change occurs, it is logged in a text file.
- Channel measurements can be RMS or instantaneous.
- A keyboard listener allows interaction during measurement (F to finish and E to generate a fictitious event).
- The program can log outages and restorations in a file named ESTADO_CANALES-GIVEN_NAME_START_DATE_TIME (e.g. ESTADO_CANALES-NOMBRE_14_12_2022_12_4_19.txt).
- The program saves each event in a file named EVENTO-GIVEN_NAME_START_DATE_TIME (e.g. EVENTO-NOMBRE_14_12_2022_12_4_19.txt).

A more detailed description is included in the [`Software manual and tests`](software/Manual_y_pruebas_de_software.pdf).

#### Requirements
- Python 3.11+
- Main dependencies (not exhaustive): `pyadi-iio`, `numpy`, `configparser`, `logging`, `json`

![Start](docs/images/Programa_python_inicio_1.png)

![Capturing](docs/images/Programa_python_capturando_1.png)


### Cross-platform C# program

A C# program built on .NET with the Avalonia UI framework, giving a cross-platform version (Windows and Linux).

The [`code folder (CSharp_Avalonia)`](software/CSharp_Avalonia) contains all the code and development files.

The main features of the program are:

- Configuration window to build the CONFIG.ini file.
- Remote capture of the signals served by the Raspberry Pi. Features similar to the Python script, in a graphical environment.
- Viewing of previously captured signals for analysis, using the **fantastic** ScottPlot library (https://github.com/ScottPlot/ScottPlot) - (https://scottplot.net/).
- Continuous signal monitoring (pseudo-oscilloscope).

A more detailed description is included in the [`Software manual and tests`](software/Manual_y_pruebas_de_software.pdf).

#### Requirements
- .NET SDK 8+
- Main dependencies (not exhaustive): `Avalonia`, `ScottPlot`, `numSharp`, `libiio`


![Capturing](docs/images/Programa_csharp_capturando_1.png)

<br>

![Oscilloscope](docs/images/Programa_csharp_osciloscopio_2.png)

<br>

![Configuration](docs/images/Programa_csharp_configuracion_2.png)


### C# program for Windows

A C# program built on .NET with the WPF UI framework, giving a Windows-only version.

The [`code folder (CSharp_WPF)`](software/CSharp_WPF) contains all the code and development files. A more detailed description is included in the [`Software manual and tests`](software/Manual_y_pruebas_de_software.pdf).


![Capturing](docs/images/Programa_csharp_wpf.png)

<br>

![Oscilloscope](docs/images/Programa_csharp_wpf_2.png)


#### Requirements
- .NET SDK 8+
- Main dependencies (not exhaustive): `ScottPlot`, `numSharp`, `libiio`

<br>

## License

This project uses different [`licenses`](/LICENSE) depending on the content:

| Content | Folder | License |
|---|---|---|
| Hardware (schematics, PCB, Gerbers) | `hardware/` | [CERN-OHL-S v2](hardware/LICENSE) |
| Software (Python and C#) | `software/` | [GPL v3](software/LICENSE) |
| Documentation and images | `docs/` | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |

The licenses are copyleft: you may use, modify and sell this project, but any derivative versions you distribute must be released under the same license, together with their sources.

<br>

## Author

José Marcos Carrera Cabañeros, [@miavu87](https://github.com/miavu87)
