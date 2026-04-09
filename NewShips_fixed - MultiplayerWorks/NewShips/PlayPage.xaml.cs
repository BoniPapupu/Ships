using System;
using System.Windows;
using System.Windows.Controls;
using WcfServiceLibrary1;

namespace NewShips
{
    public partial class PlayPage : Page
    {
        public PlayPage()
        {
            InitializeComponent();
            this.Loaded += PlayPage_Loaded;
        }

        private async void PlayPage_Loaded(object sender, RoutedEventArgs e)
        {
            UsernameLabel.Text = Session.Username ?? "Unknown";
            await LoadStats();
        }

        private async System.Threading.Tasks.Task LoadStats()
        {
            try
            {
                var client = new ServShipsRef1.Service1Client();
                var stats = await client.GetMyStatsAsync(Session.Username);
                if (stats != null)
                {
                    WinsLabel.Text = stats.Wins.ToString();
                    LossesLabel.Text = stats.Losses.ToString();
                    WinRateLabel.Text = stats.WinRate + "%";
                }
            }
            catch { /* server may not have stats yet */ }
        }

       
        private void PlayButton_Click(object sender, RoutedEventArgs e)
        {
            // Show game mode selector (Unranked / Ranked / vs AI)
            PlayMenuControl.Visibility = Visibility.Visible;
        }

        private void PlayAIButton_Click(object sender, RoutedEventArgs e)
        {
            // Skip matchmaking, go straight to AI game
            NavigationService.Navigate(new ShipPlacementPage(vsAI: true));
        }

        private void StatsButton_Click(object sender, RoutedEventArgs e)
        {
            NavigationService.Navigate(new LeaderboardPage());
        }

        private void QuitButton_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}