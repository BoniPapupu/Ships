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
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Timers;


namespace NewShips
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {

        private readonly List<string> _images = new List<string>
        {
            "Photos/warthunder2.1.png",
            "Photos/warthunder3.jpg",
            "Photos/warthunder7.png"
        };

        private int _currentIndex = 0;
        private readonly Timer _timer;

        public MainWindow()
        {
            InitializeComponent();

            //// Show first image with fade-in
            //ShowImage(_currentIndex, true);
            //DispatcherTimer timer2 = new DispatcherTimer
            //{
            //    Interval = TimeSpan.FromSeconds(0.5)
            //};
            //timer2.Tick += showPlay;
            //timer2.Start();

            
            //// Timer to change image every 5 seconds
            //_timer = new Timer(5000);
            //_timer.Elapsed += Timer_Elapsed;
            //_timer.Start();
            Main.Navigate(new Page1());
        }

        private void showPlay(object sender, EventArgs e)
        {
            ((DispatcherTimer)sender).Stop();
            Main.Navigate(new PlayPage());
        }
        private void Timer_Elapsed(object sender, ElapsedEventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _currentIndex = (_currentIndex + 1) % _images.Count;
                ShowImage(_currentIndex);
            });
        }
        
        private void ShowImage(int index, bool first = false)
        {
            SlideshowImage.Source = new BitmapImage(new Uri(_images[index], UriKind.Relative));

            // Animate opacity from 0 → 1
            var fadeIn = new DoubleAnimation
            {
                From = first ? 1 : 0.75,
                To = 1,
                Duration = TimeSpan.FromSeconds(1)
            };

            SlideshowImage.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        }

    }

}

