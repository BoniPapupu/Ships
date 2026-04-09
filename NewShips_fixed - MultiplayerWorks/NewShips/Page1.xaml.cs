using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace NewShips
{
    /// <summary>
    /// Interaction logic for Page1.xaml
    /// </summary>
    public partial class Page1 : Page
    {
        
        public Page1()
        { 
            InitializeComponent();  
        }

        private async void Login_Button(object sender, RoutedEventArgs e)
        {
            var client = new ServShipsRef1.Service1Client();

            var result = await client.LoginAsync(
                UsernameBox.Text,
                PasswordBox.Password
            );

            MessageBox.Show(result.Message);

            if (result.Success)
            {
                Session.UserId = result.UserId;
                Session.Username = result.Username;
                Session.Token = result.Token;

                // Navigate to your play menu / game
                NavigationService.Navigate(new PlayPage());
            }
            bool placed = await client.PlaceShipAsync(Session.Token, 3, 5);
            MessageBox.Show("PlaceShip test result: " + placed);
        }
        private void Password_Changed(object sender, RoutedEventArgs e)
        {
            PasswordBlock.Visibility = string.IsNullOrWhiteSpace(PasswordBox.Password) ?  Visibility.Visible : Visibility.Collapsed;
        }

        private void TextBlock_Changed(object sender, TextChangedEventArgs e)
        {
            UsernameBlock.Visibility = string.IsNullOrWhiteSpace(UsernameBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Login_Navigate(object sender, RoutedEventArgs e)
        {
            Login.Navigate(new SignUp());
        }
        
    }
}
