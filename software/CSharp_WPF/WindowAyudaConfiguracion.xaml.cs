#pragma warning disable CA1416
#pragma warning disable IDE0090
#pragma warning disable IDE0044
#pragma warning disable IDE0028


using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;


namespace Captura_Eventos_AD7606
{
    /// <summary>
    /// Lógica de interacción para Window1.xaml
    /// </summary>
    public partial class WindowAyudaConfiguracion : Window
    {
        // VARIABLES



        public WindowAyudaConfiguracion()
        {
            InitializeComponent();
        }


        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            var ComboBox = (ComboBox)this.FindName("TextBox_placa");
            ComboBox.ItemsSource = new List<string>
            {
                "Versión 1",
                "Versión 5",
                "Versión 106"
            };
       }




        private void Aceptar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }



        private void OnPlacaChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = (ComboBox)sender;
            if (combo.SelectedItem != null) Datos_Cambiados();
        }



        private void Alto_Bajo_Changed(object sender, RoutedEventArgs e)
        {
            //RB_CH1_Alto?.SetCurrentValue(RadioButton.IsCheckedProperty, !(RB_CH1_Bajo?.IsChecked ?? false));
            //RB_CH1_Bajo?.SetCurrentValue(RadioButton.IsCheckedProperty, !(RB_CH1_Alto?.IsChecked ?? false));
            Datos_Cambiados();
        }






        private void Datos_Cambiados()
        {
            // Se ha cambiado algo
            // Obtenemos la placa seleccionada
            string PlacaSeleccionada = "";
            string cadena = "";
            
            ComboBox placa = (ComboBox)this.FindName("TextBox_placa");
            if (placa.SelectedItem != null)
            {
                PlacaSeleccionada = placa.SelectedItem.ToString();

                if (PlacaSeleccionada == "Versión 1")
                {
                    cadena = "[";
                    if (RB_CH1_Alto.IsChecked == true)
                    {
                        cadena += "11.0";
                    }
                    else
                    {
                        cadena += "1.0";
                    }

                    if (RB_CH2_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.0";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH3_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.0";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH4_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.0";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH5_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.0";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH6_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.0";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH7_Alto.IsChecked == true)
                    {
                        cadena += ", " + "133.15786";
                    }
                    else
                    {
                        cadena += ", " + "12.10526";
                    }

                    if (RB_CH8_Alto.IsChecked == true)
                    {
                        cadena += ", " + "133.15786";
                    }
                    else
                    {
                        cadena += ", " + "12.10526";
                    }
                }

                if (PlacaSeleccionada == "Versión 5")
                {
                    cadena = "[";
                    if (RB_CH1_Alto.IsChecked == true)
                    {
                        cadena += "11.2127";
                    }
                    else
                    {
                        cadena += "1.0";
                    }

                    if (RB_CH2_Alto.IsChecked == true)
                    {
                        cadena += ", " +"11.2127";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH3_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.2127";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH4_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.2127";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH5_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.2127";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH6_Alto.IsChecked == true)
                    {
                        cadena += ", " + "11.2127";
                    }
                    else
                    {
                        cadena += ", " + "1.0";
                    }

                    if (RB_CH7_Alto.IsChecked == true)
                    {
                        cadena += ", " + "69.81053";
                    }
                    else
                    {
                        cadena += ", " + "12.10526";
                    }

                    if (RB_CH8_Alto.IsChecked == true)
                    {
                        cadena += ", " + "69.81053";
                    }
                    else
                    {
                        cadena += ", " + "12.10526";
                    }
                }


                if (PlacaSeleccionada == "Versión 106")
                {
                    cadena = "[";
                    if (RB_CH1_Alto.IsChecked == true)
                    {
                        cadena += "435.211101";
                    }
                    else
                    {
                        cadena += "15.027354";
                    }

                    if (RB_CH2_Alto.IsChecked == true)
                    {
                        cadena += ", " + "435.211101";
                    }
                    else
                    {
                        cadena += ", " + "15.027354";
                    }

                    if (RB_CH3_Alto.IsChecked == true)
                    {
                        cadena += ", " + "435.211101";
                    }
                    else
                    {
                        cadena += ", " + "15.027354";
                    }

                    if (RB_CH4_Alto.IsChecked == true)
                    {
                        cadena += ", " + "435.211101";
                    }
                    else
                    {
                        cadena += ", " + "15.027354";
                    }

                    if (RB_CH5_Alto.IsChecked == true)
                    {
                        cadena += ", " + "435.211101";
                    }
                    else
                    {
                        cadena += ", " + "15.027354";
                    }

                    if (RB_CH6_Alto.IsChecked == true)
                    {
                        cadena += ", " + "435.211101";
                    }
                    else
                    {
                        cadena += ", " + "15.027354";
                    }

                    if (RB_CH7_Alto.IsChecked == true)
                    {
                        cadena += ", " + "435.211101";
                    }
                    else
                    {
                        cadena += ", " + "15.027354";
                    }

                    if (RB_CH8_Alto.IsChecked == true)
                    {
                        cadena += ", " + "435.211101";
                    }
                    else
                    {
                        cadena += ", " + "15.027354";
                    }
                }
                cadena += "]";
                TextBox_Propuesta.Text = cadena;
            }
        }

    }
}
