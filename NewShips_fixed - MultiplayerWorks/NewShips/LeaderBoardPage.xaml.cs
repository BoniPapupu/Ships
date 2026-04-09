using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using WcfServiceLibrary1;


namespace NewShips
{
    public partial class LeaderboardPage : Page
    {
        public LeaderboardPage()
        {
            InitializeComponent();
            this.Loaded += LeaderboardPage_Loaded;
        }

        private async void LeaderboardPage_Loaded(object sender, RoutedEventArgs e)
        {
            MyUsernameLabel.Text = Session.Username ?? "—";

            try
            {
                var client = new ServShipsRef1.Service1Client();

                // My stats
                var my = await client.GetMyStatsAsync(Session.Username);
                if (my != null)
                {
                    MyWins.Text = my.Wins.ToString();
                    MyLosses.Text = my.Losses.ToString();
                    MyTotal.Text = my.TotalGames.ToString();
                    MyWinRate.Text = my.WinRate + "%";
                }

                // Leaderboard top 20
                var board = await client.GetLeaderboardAsync(20);
                var rows = new List<LeaderboardRow>();
                for (int i = 0; i < board.Count(); i++)
                {
                    var p = board[i];
                    rows.Add(new LeaderboardRow
                    {
                        Rank = $"#{i + 1}",
                        Username = p.Username,
                        Wins = p.Wins,
                        Losses = p.Losses,
                        TotalGames = p.TotalGames,
                        WinRateStr = p.WinRate + "%"
                    });
                }
                LeaderboardList.ItemsSource = rows;
            }
            catch
            {
                MyWins.Text = MyLosses.Text = MyTotal.Text = "—";
                MyWinRate.Text = "—";
            }
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            NavigationService.Navigate(new PlayPage());
        }
    }

    public class LeaderboardRow
    {
        public string Rank { get; set; }
        public string Username { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int TotalGames { get; set; }
        public string WinRateStr { get; set; }
    }
}
