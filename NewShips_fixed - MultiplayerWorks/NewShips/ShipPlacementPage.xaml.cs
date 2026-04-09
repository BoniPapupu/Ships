using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using WcfServiceLibrary1;
namespace NewShips
{
    public partial class ShipPlacementPage : Page
    {
        // ── Constants ────────────────────────────────────────────
        private const int ROWS = 10;
        private const int COLS = 10;
        private const int CELL_SIZE = 44;
        private const int HEADER = 28;

        private static readonly string[] ROW_LABELS = { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J" };

        // ── State ────────────────────────────────────────────────
        private readonly bool _vsAI;
        private bool _isHorizontal = true;
        private ShipViewModel _selectedShip = null;

        private Rectangle[,] _cells = new Rectangle[ROWS, COLS];
        private CellState[,] _boardState = new CellState[ROWS, COLS];
        private List<ShipPlacementDto> _placed = new List<ShipPlacementDto>();

        private List<ShipViewModel> _ships;

        public ShipPlacementPage(bool vsAI)
        {
            InitializeComponent();
            _vsAI = vsAI;
            ModeLabel.Text = vsAI ? "MODE: VS AI" : "MODE: MULTIPLAYER";
            this.KeyDown += Page_KeyDown;
            this.Focusable = true;

            BuildShipList();
            BuildBoard();
            ShipRack.ItemsSource = _ships;
        }

        // ── Ship list ─────────────────────────────────────────────

        private void BuildShipList()
        {
            _ships = new List<ShipViewModel>
            {
                new ShipViewModel { Name = "Carrier    (5)",  Size = 5, Type = ShipType.Carrier    },
                new ShipViewModel { Name = "Battleship (4)",  Size = 4, Type = ShipType.Battleship },
                new ShipViewModel { Name = "Submarine  (3)",  Size = 3, Type = ShipType.Submarine  },
                new ShipViewModel { Name = "Destroyer  (2)",  Size = 2, Type = ShipType.Destroyer1 },
                new ShipViewModel { Name = "Destroyer  (2)",  Size = 2, Type = ShipType.Destroyer2 },
            };
            foreach (var s in _ships)
                s.Cells = Enumerable.Range(0, s.Size).Select(_ => new object()).ToList();
        }

        // ── Board construction ────────────────────────────────────

        private void BuildBoard()
        {
            var grid = new Grid();
            // +1 for header row/col
            for (int i = 0; i <= COLS; i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 0 ? HEADER : CELL_SIZE) });
            for (int i = 0; i <= ROWS; i++)
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(i == 0 ? HEADER : CELL_SIZE) });

            // Column headers (1–10)
            for (int c = 0; c < COLS; c++)
            {
                var tb = MakeHeaderLabel((c + 1).ToString());
                Grid.SetRow(tb, 0); Grid.SetColumn(tb, c + 1);
                grid.Children.Add(tb);
            }
            // Row headers (A–J)
            for (int r = 0; r < ROWS; r++)
            {
                var tb = MakeHeaderLabel(ROW_LABELS[r]);
                Grid.SetRow(tb, r + 1); Grid.SetColumn(tb, 0);
                grid.Children.Add(tb);
            }

            // Cells
            for (int r = 0; r < ROWS; r++)
            {
                for (int c = 0; c < COLS; c++)
                {
                    var cell = new Rectangle
                    {
                        Fill = new SolidColorBrush(Color.FromRgb(0x14, 0x1A, 0x26)),
                        Stroke = new SolidColorBrush(Color.FromRgb(0x1E, 0x25, 0x35)),
                        StrokeThickness = 1,
                        Margin = new Thickness(1),
                        Tag = (r, c),
                        Cursor = Cursors.Hand
                    };
                    cell.MouseLeftButtonDown += Cell_Click;
                    cell.MouseEnter += Cell_Hover;
                    cell.MouseLeave += Cell_UnHover;

                    Grid.SetRow(cell, r + 1); Grid.SetColumn(cell, c + 1);
                    grid.Children.Add(cell);
                    _cells[r, c] = cell;
                }
            }

            BoardHost.Children.Add(grid);
        }

        private TextBlock MakeHeaderLabel(string text) => new TextBlock
        {
            Text = text,
            Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0x5A, 0x6A)),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        // ── Input ────────────────────────────────────────────────

        private void ShipItem_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is ShipViewModel vm)
            {
                if (vm.Placed) return;
                _selectedShip = vm;
                PlacementStatus.Text = $"Placing: {vm.Name.Trim()}  |  Press R to rotate";
                PlacementStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xC8, 0xA9, 0x6E));
            }
        }

        private void Page_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.R) ToggleOrientation();
        }

        private void Rotate_Click(object sender, RoutedEventArgs e) => ToggleOrientation();

        private void ToggleOrientation()
        {
            _isHorizontal = !_isHorizontal;
            PlacementStatus.Text = $"Orientation: {(_isHorizontal ? "HORIZONTAL →" : "VERTICAL ↓")}";
        }

        private void Cell_Hover(object sender, MouseEventArgs e)
        {
            if (_selectedShip == null || sender is not Rectangle cell) return;
            var (r, c) = ((int, int))cell.Tag;
            HighlightPreview(r, c);
        }

        private void Cell_UnHover(object sender, MouseEventArgs e)
        {
            if (_selectedShip == null) return;
            RefreshBoard();
        }

        private void Cell_Click(object sender, MouseButtonEventArgs e)
        {
            if (_selectedShip == null || sender is not Rectangle cell) return;
            var (r, c) = ((int, int))cell.Tag;
            TryPlaceShip(r, c);
        }

        // ── Placement logic ───────────────────────────────────────

        private void TryPlaceShip(int row, int col)
        {
            int size = _selectedShip.Size;
            var cells = GetShipCells(row, col, size);
            if (cells == null) return;   // out of bounds or overlaps

            // Mark board state
            foreach (var (r, c) in cells)
                _boardState[r, c] = CellState.Ship;

            _placed.Add(new ShipPlacementDto
            {
                Type = _selectedShip.Type,
                StartRow = row,
                StartCol = col,
                Orientation = _isHorizontal ? WcfServiceLibrary1.Orientation.Horizontal
                                            : WcfServiceLibrary1.Orientation.Vertical
            });

            _selectedShip.Placed = true;
            _selectedShip = null;

            RefreshBoard();
            UpdateStatus();
        }

        private List<(int r, int c)> GetShipCells(int row, int col, int size)
        {
            var cells = new List<(int, int)>();
            for (int i = 0; i < size; i++)
            {
                int r = _isHorizontal ? row : row + i;
                int c = _isHorizontal ? col + i : col;
                if (r >= ROWS || c >= COLS) return null;
                if (_boardState[r, c] == CellState.Ship) return null;
                cells.Add((r, c));
            }
            return cells;
        }

        private void HighlightPreview(int row, int col)
        {
            RefreshBoard();
            if (_selectedShip == null) return;
            var cells = GetShipCells(row, col, _selectedShip.Size);
            bool valid = cells != null;
            var color = valid
                ? Color.FromArgb(0xAA, 0x2A, 0x6A, 0x2A)   // green preview
                : Color.FromArgb(0xAA, 0x6A, 0x1A, 0x1A);  // red invalid

            if (cells != null)
                foreach (var (r, c) in cells)
                    _cells[r, c].Fill = new SolidColorBrush(color);
            else
            {
                // Just highlight the hovered cell red
                if (row < ROWS && col < COLS)
                    _cells[row, col].Fill = new SolidColorBrush(color);
            }
        }

        private void RefreshBoard()
        {
            for (int r = 0; r < ROWS; r++)
            {
                for (int c = 0; c < COLS; c++)
                {
                    _cells[r, c].Fill = _boardState[r, c] == CellState.Ship
                        ? new SolidColorBrush(Color.FromRgb(0x2A, 0x3A, 0x2A))
                        : new SolidColorBrush(Color.FromRgb(0x14, 0x1A, 0x26));
                    _cells[r, c].Stroke = _boardState[r, c] == CellState.Ship
                        ? new SolidColorBrush(Color.FromRgb(0x3A, 0x5A, 0x3A))
                        : new SolidColorBrush(Color.FromRgb(0x1E, 0x25, 0x35));
                }
            }
        }
        private void Random_Click(object sender, RoutedEventArgs e)
        {
            Clear_Click(sender, e);

            var rng = new Random();

            foreach (var ship in _ships)
            {
                while (true)
                {
                    bool horiz = rng.Next(2) == 0;
                    int r = rng.Next(10);
                    int c = rng.Next(10);
                    int size = ship.Size;

                    if (horiz && c + size > 10) continue;
                    if (!horiz && r + size > 10) continue;

                    // Check overlaps
                    bool overlap = false;
                    for (int i = 0; i < size; i++)
                    {
                        int cr = horiz ? r : r + i;
                        int cc = horiz ? c + i : c;
                        if (_boardState[cr, cc] == CellState.Ship) { overlap = true; break; }
                    }
                    if (overlap) continue;

                    // Place directly without needing _selectedShip
                    for (int i = 0; i < size; i++)
                    {
                        int cr = horiz ? r : r + i;
                        int cc = horiz ? c + i : c;
                        _boardState[cr, cc] = CellState.Ship;
                    }

                    _placed.Add(new ShipPlacementDto
                    {
                        Type = ship.Type,
                        StartRow = r,
                        StartCol = c,
                        Orientation = horiz ? WcfServiceLibrary1.Orientation.Horizontal
                                            : WcfServiceLibrary1.Orientation.Vertical
                    }); 

                    ship.Placed = true;
                    break;
                }
            }

            RefreshBoard();
            UpdateStatus();
        }
        private void UpdateStatus()
        {
            int placed = _placed.Count;
            int total = _ships.Count;
            bool allPlaced = placed == total;

            PlacementStatus.Text = allPlaced
                ? "All ships placed! Ready for battle."
                : $"{placed}/{total} ships placed";
            PlacementStatus.Foreground = allPlaced
                ? new SolidColorBrush(Color.FromRgb(0x6A, 0xAA, 0x6A))
                : new SolidColorBrush(Color.FromRgb(0x4A, 0x5A, 0x6A));

            ReadyButton.IsEnabled = allPlaced;
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            _boardState = new CellState[ROWS, COLS];
            _placed.Clear();
            foreach (var s in _ships) s.Placed = false;
            _selectedShip = null;
            ShipRack.Items.Refresh();
            RefreshBoard();
            UpdateStatus();
            PlacementStatus.Text = "Board cleared. Place all ships.";
            PlacementStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0x5A, 0x6A));
        }

        // ── Ready → navigate to game ──────────────────────────────

        private async void Ready_Click(object sender, RoutedEventArgs e)
        {
            ReadyButton.IsEnabled = false;
            ReadyButton.Content = _vsAI ? "STARTING..." : "WAITING FOR OPPONENT...";

            NavigationService.Navigate(new GamePage(_placed, _vsAI));
        }
    }

    // ── ViewModel for ship rack ───────────────────────────────────

    public class ShipViewModel : System.ComponentModel.INotifyPropertyChanged
    {
        public string Name { get; set; }
        public int Size { get; set; }
        public ShipType Type { get; set; }
        public List<object> Cells { get; set; }

        private bool _placed;
        public bool Placed
        {
            get => _placed;
            set { _placed = value; OnPropertyChanged(nameof(Placed)); }
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string n) =>
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(n));
    }

}
