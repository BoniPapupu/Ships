using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WcfServiceLibrary1;
using System.Windows.Navigation;

namespace NewShips
{
    public partial class PlayMenu : UserControl
    {
        public PlayMenu()
        {
            InitializeComponent();
        }

        private async void Unranked_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "Connecting...";
            try
            {
                var client = new BattleshipClient();
                client.Connect();
                ((App)Application.Current).GameClient = client;

                // Navigate to placement when opponent joins
                client.OnOpponentJoined += name =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        try
                        {
                            // Get the parent page directly
                            var page = Window.GetWindow(this)
                                             ?.Content as Frame;
                            if (page != null)
                            {
                                page.Navigate(new ShipPlacementPage(vsAI: false));
                            }
                            else
                            {
                                // Fallback — find the Main frame in MainWindow
                                var mainWindow = Window.GetWindow(this) as MainWindow;
                                if (mainWindow != null)
                                {
                                    mainWindow.Main.Navigate(new ShipPlacementPage(vsAI: false));
                                }
                            }
                            this.Visibility = Visibility.Collapsed;
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Navigation error: " + ex.Message);
                        }
                    });
                };

                var response = await client.JoinGameAsync(Session.Username);

                if (!response.Success)
                {
                    StatusText.Text = "Failed: " + response.Message;
                    MessageBox.Show("Failed: " + response.Message);
                    return;
                }

                if (response.Phase == GamePhase.PlacingShips)
                {
                    // We are player 2 — opponent already waiting, go straight to placement
                    var nav = NavigationHelper.GetNavigationService(this);
                    nav?.Navigate(new ShipPlacementPage(vsAI: false));
                    this.Visibility = Visibility.Collapsed;
                }
                else
                {
                    // We are player 1 — wait for opponent
                    StatusText.Text = "Waiting for opponent...";
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "Error: " + ex.Message;
                MessageBox.Show(ex.Message + "\n\n" + ex.InnerException?.Message, "Error");
            }
        }

        private void Ranked_Click(object sender, RoutedEventArgs e)
        {
            // Same as unranked for now — ranked can be extended later
            var nav = NavigationHelper.GetNavigationService(this);
            nav?.Navigate(new ShipPlacementPage(vsAI: false));
            this.Visibility = Visibility.Collapsed;
        }

        private void AI_Click(object sender, RoutedEventArgs e)
        {
            var nav = NavigationHelper.GetNavigationService(this);
            nav?.Navigate(new ShipPlacementPage(vsAI: true));
            this.Visibility = Visibility.Collapsed;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            this.Visibility = Visibility.Collapsed;
        }
    }

    // Helper: walks up the visual tree to find a NavigationService
    public static class NavigationHelper
    {
        public static System.Windows.Navigation.NavigationService
            GetNavigationService(System.Windows.DependencyObject obj)
        {
            var parent = obj;
            while (parent != null)
            {
                if (parent is System.Windows.Controls.Frame f)
                    return f.NavigationService;
                if (parent is System.Windows.Controls.Page p)
                    return p.NavigationService;
                parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
            }
            return null;
        }
    }
}
