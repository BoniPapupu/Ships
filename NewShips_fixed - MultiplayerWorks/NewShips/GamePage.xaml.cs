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
    public partial class GamePage : Page
    {
        // ── Layout ───────────────────────────────────────────────
        private const int ROWS = 10;
        private const int COLS = 10;
        private const int CELL_SIZE = 40;
        private const int HEADER = 24;
        private static readonly string[] ROW_LABELS = { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J" };

        // ── Game state ───────────────────────────────────────────
        private readonly bool _vsAI;
        private readonly List<ShipPlacementDto> _myShips;
        private BattleshipClient _client;
        private AIOpponent _ai;

        private Rectangle[,] _myCells = new Rectangle[ROWS, COLS];
        private Rectangle[,] _enemyCells = new Rectangle[ROWS, COLS];
        private (int r, int c)? _selected;

        private int _hits, _misses, _sunkCount;
        private bool _myTurn;

        // Ship tracking for fleet status
        private static readonly (string Name, ShipType Type)[] SHIP_DEFS =
        {
            ("Carrier",    ShipType.Carrier),
            ("Battleship", ShipType.Battleship),
            ("Submarine",  ShipType.Submarine),
            ("Destroyer",  ShipType.Destroyer1),
            ("Destroyer",  ShipType.Destroyer2),
        };
        private Dictionary<ShipType, TextBlock> _fleetLabels = new Dictionary<ShipType, TextBlock>();

        // ── Constructor ──────────────────────────────────────────

        public GamePage(List<ShipPlacementDto> myShips, bool vsAI)
        {
            InitializeComponent();
            _myShips = myShips;
            _vsAI = vsAI;

            this.Loaded += GamePage_Loaded;
        }

        private async void GamePage_Loaded(object sender, RoutedEventArgs e)
        {
            BuildBoard(MyBoardHost, _myCells, clickable: false);
            BuildBoard(EnemyBoardHost, _enemyCells, clickable: true);
            PaintMyShips();
            BuildFleetStatus();
            SoundManager.Load();
            AddChatMessage("System", "Battle started. Good luck, Commander.", isSystem: true);

            if (_vsAI)
                await StartAIGame();
            else
                await StartMultiplayerGame();
            var pulse = new System.Windows.Media.Animation.DoubleAnimation
            {
                From = 1.0,
                To = 0.2,
                Duration = TimeSpan.FromSeconds(1),
                AutoReverse = true,
                RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
            };
            StatusDot.BeginAnimation(UIElement.OpacityProperty, pulse);
        }

        // ── Board construction ────────────────────────────────────

        private void BuildBoard(Grid host, Rectangle[,] cells, bool clickable)
        {
            var grid = new Grid();
            for (int i = 0; i <= COLS; i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition
                { Width = new GridLength(i == 0 ? HEADER : CELL_SIZE) });
            for (int i = 0; i <= ROWS; i++)
                grid.RowDefinitions.Add(new RowDefinition
                { Height = new GridLength(i == 0 ? HEADER : CELL_SIZE) });

            for (int c = 0; c < COLS; c++)
            {
                var tb = MakeHeader((c + 1).ToString());
                Grid.SetRow(tb, 0); Grid.SetColumn(tb, c + 1);
                grid.Children.Add(tb);
            }
            for (int r = 0; r < ROWS; r++)
            {
                var tb = MakeHeader(ROW_LABELS[r]);
                Grid.SetRow(tb, r + 1); Grid.SetColumn(tb, 0);
                grid.Children.Add(tb);
            }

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
                    };
                    if (clickable)
                    {
                        cell.Cursor = Cursors.Hand;
                        cell.MouseLeftButtonDown += EnemyCell_Click;
                        cell.MouseEnter += EnemyCell_Hover;
                        cell.MouseLeave += EnemyCell_UnHover;
                    }
                    Grid.SetRow(cell, r + 1); Grid.SetColumn(cell, c + 1);
                    grid.Children.Add(cell);
                    cells[r, c] = cell;
                }
            }
            host.Children.Clear();
            host.Children.Add(grid);
        }

        private TextBlock MakeHeader(string t) => new TextBlock
        {
            Text = t,
            Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0x5A, 0x6A)),
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        private void PaintMyShips()
        {
            foreach (var ship in _myShips)
            {
                foreach (var (r, c) in ship.GetCells())
                {
                    _myCells[r, c].Fill = new SolidColorBrush(Color.FromRgb(0x2A, 0x3A, 0x2A));
                    _myCells[r, c].Stroke = new SolidColorBrush(Color.FromRgb(0x3A, 0x5A, 0x3A));
                }
            }
        }

        private void BuildFleetStatus()
        {
            FleetStatusPanel.Children.Clear();
            foreach (var (name, type) in SHIP_DEFS)
            {
                var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                var dot = new Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Fill = new SolidColorBrush(Color.FromRgb(0x6A, 0xAA, 0x6A)),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var lbl = new TextBlock
                {
                    Text = name,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x9A, 0xAA)),
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center
                };
                row.Children.Add(dot);
                row.Children.Add(lbl);
                FleetStatusPanel.Children.Add(row);
                _fleetLabels[type] = lbl;   // store for sunk update
            }
        }

        // ── Multiplayer ───────────────────────────────────────────

        private async System.Threading.Tasks.Task StartMultiplayerGame()
        {
            SetStatus("DEPLOYING FLEET...", "#FFC8A96E");
            try
            {
                _client = ((App)Application.Current).GameClient;
                if (_client == null)
                {
                    SetStatus("ERROR: No game client found.", "#FFC84040");
                    return;
                }

                // Subscribe to shot/game callbacks
                _client.OnShotFired += res => Dispatcher.Invoke(() => OnShotFired(res));
                _client.OnGameOver += winner => Dispatcher.Invoke(() => ShowGameOver(winner));
                _client.OnYourTurn += () => Dispatcher.Invoke(() => SetMyTurn(true));
                _client.OnOpponentDisconnected += () => Dispatcher.Invoke(() => OnOpponentLeft());

                // Show waiting overlay — hide when game starts
                WaitingOverlay.Visibility = Visibility.Visible;
                StartDotAnimation();

                _client.OnGameStarted += state => Dispatcher.Invoke(() =>
                {
                    WaitingOverlay.Visibility = Visibility.Collapsed;
                    OpponentLabel.Text = state.OpponentName ?? "Opponent";
                    SetStatus("BATTLE IN PROGRESS", "#FFC8A96E");
                    AddChatMessage("System", "Both fleets deployed. Battle begins!", isSystem: true);
                });

                // Send ships to server — when BOTH players send, OnGameStarted fires
                await _client.PlaceShipsAsync(_myShips);
            }
            catch (Exception ex)
            {
                SetStatus("ERROR: " + ex.Message, "#FFC84040");
            }
        }

        private void StartDotAnimation()
        {
            int step = 0;
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            timer.Tick += (s, e) =>
            {
                step = (step + 1) % 3;
                Dot1.Opacity = step == 0 ? 1.0 : 0.3;
                Dot2.Opacity = step == 1 ? 1.0 : 0.3;
                Dot3.Opacity = step == 2 ? 1.0 : 0.3;
            };
            timer.Start();
        }

        private void OnOpponentJoined(string name)
        {
            OpponentLabel.Text = name;
            AddChatMessage("System", $"{name} has joined the battle.", isSystem: true);
        }

        private void OnGameStarted(GameStateDto state)
        {
            SetStatus("BATTLE IN PROGRESS", "#FFC8A96E");
            bool myTurn = state.CurrentTurn == Session.Username;
            SetMyTurn(myTurn);
            AddChatMessage("System", "All ships deployed. Battle begins!", isSystem: true);
        }

        private void OnShotFired(AttackResultDto result)
        {
            bool iMadeShot = result.AttackerName == Session.Username;

            if (iMadeShot)
            {
                // Update enemy board
                ApplyShotToBoard(_enemyCells, result.Row, result.Col, result.IsHit, result.IsSunk);
                if (result.IsHit) _hits++; else _misses++;
                if (result.IsSunk) _sunkCount++;
                UpdateCombatLog();
                AddChatMessage("You", result.Message, isSystem: false);

                // ← ADD HERE (your shots)
                if (result.IsSunk) SoundManager.PlaySunk();
                else if (result.IsHit) SoundManager.PlayExplosion();
                else SoundManager.PlaySplash();
            }
            else
            {
                // Update my board
                ApplyShotToBoard(_myCells, result.Row, result.Col, result.IsHit, result.IsSunk);
                AddChatMessage(result.AttackerName, result.Message, isSystem: false);
                if (result.IsSunk && result.SunkShipType.HasValue)
                    MarkShipSunk(result.SunkShipType.Value);

                // ← ADD HERE (opponent's shots)
                if (result.IsSunk) SoundManager.PlaySunk();
                else if (result.IsHit) SoundManager.PlayExplosion();
                else SoundManager.PlaySplash();
            }
        }

        private void OnOpponentLeft()
        {
            SetStatus("OPPONENT DISCONNECTED", "#FFC84040");
            AddChatMessage("System", "Opponent disconnected. You win!", isSystem: true);
            ShowGameOver(Session.Username);
        }

        // ── AI Game ───────────────────────────────────────────────

        private async System.Threading.Tasks.Task StartAIGame()
        {
            _ai = new AIOpponent(_myShips);
            OpponentLabel.Text = "AI COMMANDER";
            SetStatus("BATTLE IN PROGRESS", "#FFC8A96E");
            AddChatMessage("System", "AI opponent ready. You go first!", isSystem: true);
            SetMyTurn(true);
        }

        // ── Cell interaction ──────────────────────────────────────

        private void EnemyCell_Hover(object sender, MouseEventArgs e)
        {
            if (!_myTurn || sender is not Rectangle cell) return;
            var (r, c) = ((int, int))cell.Tag;
            if (cell.Fill is SolidColorBrush b &&
                (b.Color == Color.FromRgb(0x8B, 0x20, 0x20) ||
                 b.Color == Color.FromRgb(0x1A, 0x2A, 0x3A) ||
                 b.Color == Color.FromRgb(0x5A, 0x10, 0x10))) return;
            cell.Fill = new SolidColorBrush(Color.FromArgb(0xAA, 0xC8, 0xA9, 0x6E));
        }

        private void EnemyCell_UnHover(object sender, MouseEventArgs e)
        {
            if (sender is not Rectangle cell) return;
            var (r, c) = ((int, int))cell.Tag;
            // Only reset if not a hit/miss/sunk
            var col = (cell.Fill as SolidColorBrush)?.Color ?? Colors.Transparent;
            if (col == Color.FromArgb(0xAA, 0xC8, 0xA9, 0x6E))
                cell.Fill = new SolidColorBrush(Color.FromRgb(0x14, 0x1A, 0x26));

            // Restore selection highlight
            if (_selected.HasValue && _selected.Value == (r, c))
                cell.Fill = new SolidColorBrush(Color.FromArgb(0xCC, 0xC8, 0xA9, 0x6E));
        }

        private void EnemyCell_Click(object sender, MouseButtonEventArgs e)
        {
            if (!_myTurn || sender is not Rectangle cell) return;
            var (r, c) = ((int, int))cell.Tag;

            // Don't re-select already fired cells
            var col = (cell.Fill as SolidColorBrush)?.Color ?? Colors.Transparent;
            if (col == Color.FromRgb(0x8B, 0x20, 0x20) ||
                col == Color.FromRgb(0x1A, 0x2A, 0x3A) ||
                col == Color.FromRgb(0x5A, 0x10, 0x10)) return;

            // Deselect old
            if (_selected.HasValue)
            {
                var (or, oc) = _selected.Value;
                _enemyCells[or, oc].Fill = new SolidColorBrush(Color.FromRgb(0x14, 0x1A, 0x26));
            }

            _selected = (r, c);
            cell.Fill = new SolidColorBrush(Color.FromArgb(0xCC, 0xC8, 0xA9, 0x6E));
            FireButton.IsEnabled = true;
        }

        // ── Fire ─────────────────────────────────────────────────

        private async void Fire_Click(object sender, RoutedEventArgs e)
        {
            if (!_selected.HasValue || !_myTurn) return;

            var (r, c) = _selected.Value;
            _selected = null;
            FireButton.IsEnabled = false;
            SetMyTurn(false);
            SoundManager.PlayCannon();
            if (_vsAI)
                await FireAI(r, c);
            else
                await FireMultiplayer(r, c);
        }

        private async System.Threading.Tasks.Task FireMultiplayer(int r, int c)
        {
            try
            {
                var result = await _client.FireShotAsync(r, c);
                // UI updates come via OnShotFired callback
            }
            catch (Exception ex)
            {
                AddChatMessage("System", "Fire error: " + ex.Message, isSystem: true);
                SetMyTurn(true);
            }
        }

        private async System.Threading.Tasks.Task FireAI(int r, int c)
        {
            // My shot
            bool hit = _ai.ReceiveShot(r, c, out bool sunk, out ShipType? sunkType);
            ApplyShotToBoard(_enemyCells, r, c, hit, sunk);
            if (hit) _hits++; else _misses++;
            if (sunk) _sunkCount++;
            UpdateCombatLog();

            // ← My shot sounds
            if (sunk) SoundManager.PlaySunk();
            else if (hit) SoundManager.PlayExplosion();
            else SoundManager.PlaySplash();

            string msg = sunk ? $"You sunk the AI's {sunkType}!"
                       : hit ? "Hit!"
                       : "Miss.";
            AddChatMessage("You", msg, false);

            if (_ai.AllSunk())
            {
                ShowGameOver(Session.Username);
                return;
            }

            // AI's turn — short delay for feel
            SetStatus("AI IS THINKING...", "#FF6A7A8A");
            await System.Threading.Tasks.Task.Delay(900);

            var (ar, ac) = _ai.ChooseTarget();
            bool aiHit = IsMyShipAt(ar, ac);
            ApplyShotToBoard(_myCells, ar, ac, aiHit, false);
            _ai.ReportResult(ar, ac, aiHit, AllMyShipsSunk());

            // ← AI shot sounds
            if (aiHit) SoundManager.PlayExplosion();
            else SoundManager.PlaySplash();

            string aiMsg = aiHit ? $"AI hit your fleet at {ROW_LABELS[ar]}{ac + 1}!"
                                 : $"AI missed at {ROW_LABELS[ar]}{ac + 1}.";
            AddChatMessage("AI", aiMsg, false);

            if (AllMyShipsSunk())
            {
                ShowGameOver("AI COMMANDER");
                return;
            }

            SetMyTurn(true);
        }

        private bool IsMyShipAt(int r, int c)
        {
            return _myShips.Any(s => s.GetCells().Any(cell => cell.row == r && cell.col == c));
        }

        private bool AllMyShipsSunk()
        {
            foreach (var ship in _myShips)
                foreach (var (r, c) in ship.GetCells())
                {
                    var col = (_myCells[r, c].Fill as SolidColorBrush)?.Color ?? Colors.Transparent;
                    if (col != Color.FromRgb(0x8B, 0x20, 0x20) && col != Color.FromRgb(0x5A, 0x10, 0x10))
                        return false;
                }
            return true;
        }

        // ── Board update helpers ──────────────────────────────────

        private void ApplyShotToBoard(Rectangle[,] board, int r, int c,
                                      bool isHit, bool isSunk)
        {
            if (isSunk)
                board[r, c].Fill = new SolidColorBrush(Color.FromRgb(0x5A, 0x10, 0x10));
            else if (isHit)
                board[r, c].Fill = new SolidColorBrush(Color.FromRgb(0x8B, 0x20, 0x20));
            else
                board[r, c].Fill = new SolidColorBrush(Color.FromRgb(0x1A, 0x2A, 0x3A));

            board[r, c].Stroke = new SolidColorBrush(isHit
                ? Color.FromRgb(0xC8, 0x40, 0x40)
                : Color.FromRgb(0x2A, 0x4A, 0x6A));
        }

        private void MarkShipSunk(ShipType type)
        {
            if (_fleetLabels.TryGetValue(type, out var lbl))
            {
                lbl.Foreground = new SolidColorBrush(Color.FromRgb(0xC8, 0x40, 0x40));
                lbl.TextDecorations = TextDecorations.Strikethrough;
            }
        }

        private void UpdateCombatLog()
        {
            HitsLabel.Text = _hits.ToString();
            MissesLabel.Text = _misses.ToString();
            SunkLabel.Text = _sunkCount.ToString();
        }

        // ── Chat ─────────────────────────────────────────────────

        private void ChatInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) SendChat();
        }

        private void SendChat_Click(object sender, RoutedEventArgs e) => SendChat();

        private async void SendChat()
        {
            string msg = ChatInput.Text.Trim();
            if (string.IsNullOrEmpty(msg)) return;
            ChatInput.Text = "";

            AddChatMessage(Session.Username, msg, false);

            if (!_vsAI && _client != null)
            {
                // Chat via WCF — extend IBattleshipService with SendChatMessage if desired
                // For now it's local only; to enable network chat add it to the service contract
            }
        }

        private void AddChatMessage(string from, string message, bool isSystem)
        {
            var line = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) };
            var name = new TextBlock
            {
                Text = from,
                Foreground = isSystem
                    ? new SolidColorBrush(Color.FromRgb(0x6A, 0x7A, 0x8A))
                    : from == Session.Username
                        ? new SolidColorBrush(Color.FromRgb(0xC8, 0xA9, 0x6E))
                        : new SolidColorBrush(Color.FromRgb(0xC8, 0x40, 0x40)),
                FontSize = 12,
                FontWeight = FontWeights.Bold
            };
            var sep = new TextBlock { Text = " — ", Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0x5A, 0x6A)), FontSize = 12 };
            var body = new TextBlock { Text = message, Foreground = new SolidColorBrush(Color.FromRgb(0x6A, 0x8A, 0xAA)), FontSize = 12, TextWrapping = TextWrapping.Wrap };

            line.Children.Add(name);
            line.Children.Add(sep);
            line.Children.Add(body);
            ChatPanel.Children.Add(line);
            ChatScroll.ScrollToBottom();
        }

        // ── Turn / status helpers ─────────────────────────────────

        private void SetMyTurn(bool myTurn)
        {
            _myTurn = myTurn;
            SetStatus(myTurn ? "YOUR TURN — SELECT TARGET" : "OPPONENT'S TURN",
                      myTurn ? "#FFC8A96E" : "#FF6A7A8A");
            foreach (Rectangle cell in _enemyCells)
                cell.Cursor = myTurn ? Cursors.Hand : Cursors.Arrow;
        }

        private void SetStatus(string text, string hexColor)
        {
            StatusLabel.Text = text;
            StatusLabel.Foreground = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(hexColor));
        }

        // ── Game over ─────────────────────────────────────────────

        private void ShowGameOver(string winner)
        {
            bool iWon = winner == Session.Username;
            GameOverTitle.Text = iWon ? "VICTORY" : "DEFEAT";
            GameOverTitle.Foreground = new SolidColorBrush(
                iWon ? Color.FromRgb(0xC8, 0xA9, 0x6E) : Color.FromRgb(0xC8, 0x40, 0x40));
            GameOverSub.Text = iWon
                ? "Enemy fleet destroyed. Well played, Commander."
                : $"{winner} sunk your entire fleet.";
            GameOverOverlay.Visibility = Visibility.Visible;
        }

        private void ReturnToMenu_Click(object sender, RoutedEventArgs e)
        {
            _client?.Disconnect();
            NavigationService.Navigate(new PlayPage());
        }

        private void Surrender_Click(object sender, RoutedEventArgs e)
        {
            _client?.LeaveGame();
            ShowGameOver(_vsAI ? "AI COMMANDER" : "Opponent");
        }
    }
}

