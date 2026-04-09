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
    /// Interaction logic for SignUp.xaml
    /// </summary>
    public partial class SignUp : Page
    {
        public SignUp()
        {
            InitializeComponent();
            
        }

        private async void SignUp_Button(object sender, RoutedEventArgs e)
        {
            if (RepeatPasswordBox.Password != PasswordBox.Password)
            {
                MessageBox.Show("Passwords do not match");
                return;
            }

            var client = new ServShipsRef1.Service1Client();

            var result = await client.RegisterAsync(
                UsernameBox.Text,
                PasswordBox.Password,
                GmailBox.Text
                
            );

            MessageBox.Show(result.Message);

            if (result.Success)
            {
                NavigationService.Navigate(new Page1());
            }
        }
        private void Password_Changed(object sender, RoutedEventArgs e)
        {
            PasswordBlock.Visibility = string.IsNullOrWhiteSpace(PasswordBox.Password) ? Visibility.Visible : Visibility.Collapsed;
        }
        private void TextBlock_Changed(object sender, TextChangedEventArgs e)
        {
            UsernameBlock.Visibility = string.IsNullOrWhiteSpace(UsernameBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        }
        private void GmailBlock_Changed(object sender, TextChangedEventArgs e)
        {
            GmailBlock.Visibility = string.IsNullOrWhiteSpace(GmailBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        }   
        private void RepeatPassword_Changed(object sender, RoutedEventArgs e)
        {
            RepeatPasswordBlock.Visibility = string.IsNullOrWhiteSpace(RepeatPasswordBox.Password) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SignUp_Navigate(object sender, RoutedEventArgs e)
        {
            SignUpFrame.Navigate(new Page1());
        }

        
    }
}
