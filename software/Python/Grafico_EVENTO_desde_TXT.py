"""
Se mostrará la grafica a partir de un archivo que contiene los datos de un evento
Pide el archivo por dialogo
Puede pintar hasta los 8 canales si los tuviera el archivo de eventos
"""

from tkinter import filedialog
import matplotlib.pyplot as plt


fig = None
ax1 = None
ruta_capturas = "capturas/"                 #Para configurar donde grabar las capturas


segundos = []                       # Almacen para los datos del gráfico de medidas
Valores = []                        # Array de Arrays ([[DAtos canal 1], [Datos canal 2, ....]]) 
Fecha_evento =""
num_canales = 0
MostrarCanales = [True,True,True,True,True,True,True,True]
TiposLineasCanales = ['.-', '*-', 's-', 'v-', '+-', '^-', '.-', 'v-']
Colores = ['tab:blue', 'tab:orange', 'tab:green', 'tab:red', 'tab:purple', 'tab:brown', 'tab:pink', 'tab:olive']
lines = None
Fecha_evento = ''
EtiquetasCanales =[]
 
 
def opcionesgrafico(event):
    """Es la función que ejecuta el escuchador al pulsar una tecla
    mientras se está mostrando el gráfico"""

    global MostrarCanales

    if (event.key == '1'):
        MostrarCanales[0] = not MostrarCanales[0]
        repintar_grafico()
    if (event.key == '2'):
        MostrarCanales[1] = not MostrarCanales[1]
        repintar_grafico()
    if (event.key == '3'):
        MostrarCanales[2] = not MostrarCanales[2]
        repintar_grafico()
    if (event.key == '4'):
        MostrarCanales[3] = not MostrarCanales[3]
        repintar_grafico()
    if (event.key == '5'):
        MostrarCanales[4] = not MostrarCanales[4]
        repintar_grafico()
    elif (event.key == '6'):
        MostrarCanales[5] = not MostrarCanales[5]
        repintar_grafico()
    elif (event.key == '7'):
        MostrarCanales[6] = not MostrarCanales[6]
        repintar_grafico()
    elif (event.key == '8'):
        MostrarCanales[7] = not MostrarCanales[7]
        repintar_grafico()





def rellenar_datos_instantaneos():
    """Es la función que desde las lineas cargadas de un archivo de eventos, recoge los datos instantaneos para contruir las graficas.
    """
    global segundos
    global Tension
    global Fecha_evento
    global num_canales
    global lines

    for line in lines:
        if (line != ''):
            cadena_sin_espacios = " ".join(line.split())                        # Eliminar espacios seguidos. Deja solo uno
            cadena_sin_espacios = cadena_sin_espacios.replace(',','.')   
            try:
                columnas = cadena_sin_espacios.split(' ')                       # Delimitador es ' '. Datos de los canales  
            except:
                continue
            else:
                segundos.append(float(columnas[0]) / 1000000)
                for canal in range (1, num_canales + 1):
                    Valores[canal - 1].append(float(columnas[canal]))



def resetear_variables():
    global fig
    global ax1
    global MostrarCanales
    global segundos
    global Valores
    global EtiquetasCanales
    
    fig = None 
    ax1 = None
    MostrarCanales = [1,1,1,1,1,1,1,1]
    segundos.clear()
    Valores.clear()
    EtiquetasCanales.clear()




def repintar_grafico():
    global fig
    global ax1
    global segundos
    global Valores
    global num_canales
    global TiposLineasCanales
    global Fecha_evento
    global EtiquetasCanales
    
    plt.subplot(1, 1, 1)
    plt.sca(ax1)
    plt.cla()

    ax1.set_title('Mediciones durante evento de fecha: ' + Fecha_evento + "  (5 seg. antes y 10 seg. despues)")
    ax1.set_xlabel('seg')
    ax1.set_ylabel('Valores de los canales (Voltios o Amperios)')
    for canal in range (0, num_canales):
        Etiqueta = EtiquetasCanales[canal]
        if MostrarCanales[canal]:
            ax1.plot(segundos, Valores[canal], TiposLineasCanales[canal], label=Etiqueta, color=Colores[canal-1])
        else:
            ax1.plot(0, 0, TiposLineasCanales[canal], label=Etiqueta, color=Colores[canal-1])
    ax1.legend(loc='upper left')
    
    plt.grid()
    plt.legend()
    # fig.tight_layout()  # otherwise the right y-label is slightly clipped
    fig.canvas.draw()




def crear_grafico(archivo):
    global fig
    global ax1
    global lines
    global segundos
    global Valores
    global num_canales
    global Fecha_evento
    global EtiquetasCanales


    #keyboard.hook(opcionesgrafico)
    
    resetear_variables()

    data = open(archivo,'r').read()
    lines = data.split('\n')
    lines.pop(0)
    Fecha_evento = lines.pop(0)
    num_canales = 0
    cadena_sin_espacios = " ".join(lines[0].split())
    for letra in cadena_sin_espacios:
        if (letra == ' '):
            num_canales += 1

    columnas = cadena_sin_espacios.split(' ')                       # Delimitador es ' '. Datos de los canales  
    for canal in range (1, num_canales + 1):
        EtiquetasCanales.append(str(canal) + ': ' + str(columnas[canal]))

    #Construyo el array para los Valores
    for canal in range (1, num_canales + 1):
        Valores.append([])
    lines.pop(0)
    rellenar_datos_instantaneos()

    fig, ax1 = plt.subplots(1,1)
    ax1.set_title('Mediciones durante evento de fecha: ' + Fecha_evento + "  (5 seg. antes y 10 seg. despues)")
    ax1.set_xlabel('seg')
    ax1.set_ylabel('Valores de los canales (Voltios o Amperios)')
    
    
    for canal in range (0, num_canales):
        Etiqueta = EtiquetasCanales[canal]
        ax1.plot(segundos, Valores[canal], TiposLineasCanales[canal], label=Etiqueta, color=Colores[canal])
    
    ax1.legend(loc='upper left')
    
    plt.grid()
    plt.legend()
    fig.canvas.mpl_connect('key_press_event', opcionesgrafico)
    # fig.tight_layout()  # otherwise the right y-label is slightly clipped
    plt.show()





if __name__ == '__main__':
    # Mostrar el diálogo para abrir un archivo.
    while True:
        segundos = []                       # Almacen para los datos del gráfico de medidas
        Valores = []
        Fecha_evento =""
        filename = filedialog.askopenfilename(initialdir=ruta_capturas, filetypes = [('Evento (*.txt)','EVENTO*.txt')])
        if len(filename) == 0:
            break
        crear_grafico(filename)
    print ('Se acabó')

