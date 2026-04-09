using WcfServiceLibrary1;
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Linq;
using System.ServiceModel;


namespace BattleShip.Server
{
    // ═══════════════════════════════════════════════════════════════
    //  Internal game session – holds state for one match (2 players)
    // ═══════════════════════════════════════════════════════════════

    internal class GameSession
    {
        public int SessionId { get; } = _nextId++;
        public string Player1 { get; set; }   // username
        public string Player2 { get; set; }
        public IBattleshipCallback Callback1 { get; set; }
        public IBattleshipCallback Callback2 { get; set; }

        // 10×10 boards: true = ship cell
        public bool[,] Board1 = new bool[10, 10];
        public bool[,] Board2 = new bool[10, 10];

        // Shots fired BY each player (hits/misses on opponent)
        public CellState[,] ShotsBy1 = new CellState[10, 10];
        public CellState[,] ShotsBy2 = new CellState[10, 10];

        public List<ShipPlacementDto> Ships1 = new List<ShipPlacementDto>();
        public List<ShipPlacementDto> Ships2 = new List<ShipPlacementDto>();

        // Track which ships are still alive (not fully sunk)
        public HashSet<ShipType> AliveShips1 = new HashSet<ShipType>();
        public HashSet<ShipType> AliveShips2 = new HashSet<ShipType>();

        public bool Player1Ready { get; set; }
        public bool Player2Ready { get; set; }

        public GamePhase Phase { get; set; } = GamePhase.WaitingForPlayers;
        public string CurrentTurn { get; set; }  // username

        private static int _nextId = 1;

        // ── Helpers ──────────────────────────────────────────────

        public string Opponent(string username) =>
            username == Player1 ? Player2 : Player1;

        public IBattleshipCallback CallbackFor(string username) =>
            username == Player1 ? Callback1 : Callback2;

        public IBattleshipCallback OpponentCallback(string username) =>
            username == Player1 ? Callback2 : Callback1;

        public bool[,] BoardOf(string username) =>
            username == Player1 ? Board1 : Board2;

        public bool[,] OpponentBoard(string username) =>
            username == Player1 ? Board2 : Board1;

        public CellState[,] ShotsOf(string username) =>
            username == Player1 ? ShotsBy1 : ShotsBy2;

        public HashSet<ShipType> AliveShipsOf(string username) =>
            username == Player1 ? AliveShips1 : AliveShips2;

        public List<ShipPlacementDto> ShipsOf(string username) =>
            username == Player1 ? Ships1 : Ships2;

        public bool IsReady(string username) =>
            username == Player1 ? Player1Ready : Player2Ready;

        public void SetReady(string username)
        {
            if (username == Player1) Player1Ready = true;
            else Player2Ready = true;
        }

        public int ShipsRemaining(string username)
        {
            // Count ship cells not yet hit
            var board = BoardOf(username);
            var shots = username == Player1 ? ShotsBy2 : ShotsBy1; // shots AT this player
            int alive = 0;
            for (int r = 0; r < 10; r++)
                for (int c = 0; c < 10; c++)
                    if (board[r, c] && shots[r, c] != CellState.Hit && shots[r, c] != CellState.Sunk)
                        alive++;
            return alive;
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  SERVICE IMPLEMENTATION
    // ═══════════════════════════════════════════════════════════════

    [ServiceBehavior(
        InstanceContextMode = InstanceContextMode.PerSession,
        ConcurrencyMode = ConcurrencyMode.Reentrant)]
    public class BattleshipService : IBattleshipService
    {
        // ── Access DB connection string ───────────────────────────
        // ⚠️ Update the path to match where your .accdb file lives
        private const string DB_PATH =
            @"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=C:\BattleShip\BattleShipDB.accdb;";

        // ── Shared lobby state (static = shared across all sessions) ──
        private static readonly object _lobbyLock = new object();
        private static GameSession _waitingSession = null;          // session waiting for player 2
        private static readonly Dictionary<string, GameSession> _activeSessions
            = new Dictionary<string, GameSession>();  // username → session

        // ── Per-session state ─────────────────────────────────────
        private IBattleshipCallback _callback;
        private string _myUsername;
        private GameSession _session;

        // ═════════════════════════════════════════════════════════
        //  JoinGame
        // ═════════════════════════════════════════════════════════

        public JoinGameResponseDto JoinGame(string username)
        {
            _callback = OperationContext.Current.GetCallbackChannel<IBattleshipCallback>();
            _myUsername = username;
            try
            {
                lock (_lobbyLock)
                {
                    // Already in a session? (reconnect)
                    if (_activeSessions.TryGetValue(username, out var existing))
                    {
                        _session = existing;
                        // Refresh callback in case client reconnected
                        if (existing.Player1 == username) existing.Callback1 = _callback;
                        else existing.Callback2 = _callback;

                        return new JoinGameResponseDto
                        {
                            Success = true,
                            Message = "Reconnected to existing game.",
                            GameSessionId = existing.SessionId,
                            YourUsername = username,
                            OpponentName = existing.Opponent(username),
                            Phase = existing.Phase
                        };
                    }

                    if (_waitingSession == null)
                    {
                        // First player – create session and wait
                        _session = new GameSession
                        {
                            Player1 = username,
                            Callback1 = _callback,
                            Phase = GamePhase.WaitingForPlayers
                        };
                        _waitingSession = _session;
                        _activeSessions[username] = _session;

                        return new JoinGameResponseDto
                        {
                            Success = true,
                            Message = "Waiting for an opponent...",
                            GameSessionId = _session.SessionId,
                            YourUsername = username,
                            OpponentName = null,
                            Phase = GamePhase.WaitingForPlayers
                        };
                    }
                    else
                    {
                        // Second player – fill the waiting session
                        _session = _waitingSession;
                        _session.Player2 = username;
                        _session.Callback2 = _callback;
                        _session.Phase = GamePhase.PlacingShips;
                        _waitingSession = null;
                        _activeSessions[username] = _session;

                        // Notify player 1 that opponent joined
                        SafeCallback(_session.Callback1,
                            cb => cb.OnOpponentJoined(username));

                        return new JoinGameResponseDto
                        {
                            Success = true,
                            Message = $"Joined game against {_session.Player1}!",
                            GameSessionId = _session.SessionId,
                            YourUsername = username,
                            OpponentName = _session.Player1,
                            Phase = GamePhase.PlacingShips
                        };
                    }

                }

            }
            catch (Exception ex)
            {
                Console.WriteLine("[JoinGame ERROR] " + ex.Message);
                Console.WriteLine(ex.StackTrace);
                return new JoinGameResponseDto
                {
                    Success = false,
                    Message = ex.Message
                };
            }
        }

        // ═════════════════════════════════════════════════════════
        //  PlaceShips
        // ═════════════════════════════════════════════════════════

        public bool PlaceShips(List<ShipPlacementDto> ships)
        {
            if (_session == null || _session.Phase != GamePhase.PlacingShips)
                return false;

            // Validate: must have exactly 5 ships
            if (ships == null || ships.Count != 5)
                return false;

            // Validate sizes
            var expected = new[] { ShipType.Carrier, ShipType.Battleship,
                                   ShipType.Submarine, ShipType.Destroyer1, ShipType.Destroyer2 };
            var submitted = ships.Select(s => s.Type).OrderBy(t => t).ToList();
            if (!submitted.SequenceEqual(expected.OrderBy(t => t)))
                return false;

            // Build board and check for overlaps / out-of-bounds
            var board = new bool[10, 10];
            foreach (var ship in ships)
            {
                var cells = ship.GetCells();
                foreach (var (r, c) in cells)
                {
                    if (r < 0 || r > 9 || c < 0 || c > 9) return false;  // out of bounds
                    if (board[r, c]) return false;                          // overlap
                    board[r, c] = true;
                }
            }

            lock (_lobbyLock)
            {
                // Copy board into session
                var sessionBoard = _session.BoardOf(_myUsername);
                for (int r = 0; r < 10; r++)
                    for (int c = 0; c < 10; c++)
                        sessionBoard[r, c] = board[r, c];

                _session.ShipsOf(_myUsername).Clear();
                _session.ShipsOf(_myUsername).AddRange(ships);

                // Track alive ships
                var alive = _session.AliveShipsOf(_myUsername);
                alive.Clear();
                foreach (var s in ships) alive.Add(s.Type);

                _session.SetReady(_myUsername);

                // If BOTH ready → start game
                if (_session.Player1Ready && _session.Player2Ready)
                {
                    _session.Phase = GamePhase.InProgress;
                    _session.CurrentTurn = _session.Player1; // P1 goes first

                    var stateFor1 = BuildGameState(_session.Player1);
                    var stateFor2 = BuildGameState(_session.Player2);

                    SafeCallback(_session.Callback1, cb => cb.OnGameStarted(stateFor1));
                    SafeCallback(_session.Callback2, cb => cb.OnGameStarted(stateFor2));

                    // Tell player 1 it's their turn
                    SafeCallback(_session.Callback1, cb => cb.OnYourTurn());
                }
            }
            return true;
        }

        // ═════════════════════════════════════════════════════════
        //  FireShot
        // ═════════════════════════════════════════════════════════

        public AttackResultDto FireShot(int row, int col)
        {
            if (_session == null || _session.Phase != GamePhase.InProgress)
                return new AttackResultDto { Message = "Not in an active game." };

            if (_session.CurrentTurn != _myUsername)
                return new AttackResultDto { Message = "It's not your turn!" };

            if (row < 0 || row > 9 || col < 0 || col > 9)
                return new AttackResultDto { Message = "Invalid cell." };

            lock (_lobbyLock)
            {
                var myShots = _session.ShotsOf(_myUsername);
                var opponentBoard = _session.OpponentBoard(_myUsername);

                if (myShots[row, col] != CellState.Empty)
                    return new AttackResultDto { Message = "Already fired here!" };

                bool isHit = opponentBoard[row, col];
                bool isSunk = false;
                ShipType? sunkType = null;

                myShots[row, col] = isHit ? CellState.Hit : CellState.Miss;

                // Check if a ship is fully sunk
                if (isHit)
                {
                    var opponentShips = _session.ShipsOf(_session.Opponent(_myUsername));
                    foreach (var ship in opponentShips)
                    {
                        var cells = ship.GetCells();
                        if (!cells.Any(cell => cell.row == row && cell.col == col)) continue;

                        // Check if ALL cells of this ship are hit
                        bool allHit = cells.All(cell => myShots[cell.row, cell.col] == CellState.Hit);
                        if (allHit)
                        {
                            isSunk = true;
                            sunkType = ship.Type;
                            // Mark cells as Sunk
                            foreach (var cell in cells)
                                myShots[cell.row, cell.col] = CellState.Sunk;

                            _session.AliveShipsOf(_session.Opponent(_myUsername)).Remove(ship.Type);
                        }
                        break;
                    }
                }

                // Check win condition
                bool gameOver = _session.AliveShipsOf(_session.Opponent(_myUsername)).Count == 0
                             && _session.ShipsOf(_session.Opponent(_myUsername)).Count > 0;

                var result = new AttackResultDto
                {
                    Row = row,
                    Col = col,
                    IsHit = isHit,
                    IsSunk = isSunk,
                    SunkShipType = sunkType,
                    IsGameOver = gameOver,
                    AttackerName = _myUsername,
                    Message = gameOver ? $"{_myUsername} wins!"
                                 : isSunk ? $"You sunk a {sunkType}!"
                                 : isHit ? "Hit!"
                                 : "Miss!"
                };

                // Push result to BOTH players
                SafeCallback(_session.Callback1, cb => cb.OnShotFired(result));
                SafeCallback(_session.Callback2, cb => cb.OnShotFired(result));

                if (gameOver)
                {
                    _session.Phase = GamePhase.GameOver;
                    SaveMatchResult(_myUsername, _session.Opponent(_myUsername));
                    SafeCallback(_session.Callback1, cb => cb.OnGameOver(_myUsername));
                    SafeCallback(_session.Callback2, cb => cb.OnGameOver(_myUsername));
                    CleanupSession();
                }
                else
                {
                    // Switch turn
                    _session.CurrentTurn = _session.Opponent(_myUsername);
                    SafeCallback(_session.OpponentCallback(_myUsername), cb => cb.OnYourTurn());
                }

                return result;
            }
        }

        // ═════════════════════════════════════════════════════════
        //  GetGameState  (full board snapshot)
        // ═════════════════════════════════════════════════════════

        public GameStateDto GetGameState()
        {
            if (_session == null) return null;
            return BuildGameState(_myUsername);
        }

        // ═════════════════════════════════════════════════════════
        //  Stats & Leaderboard  (Access DB)
        // ═════════════════════════════════════════════════════════

        public PlayerStatsDto GetMyStats(string username)
        {
            try
            {
                using (var conn = new OleDbConnection(DB_PATH))
                {
                    conn.Open();
                    var cmd = new OleDbCommand(
                        "SELECT Wins, Losses, TotalGames FROM PlayerStats WHERE Username = ?", conn);
                    cmd.Parameters.AddWithValue("?", username);
                    using (var rdr = cmd.ExecuteReader())
                    {
                        if (rdr.Read())
                        {
                            int wins = rdr.GetInt32(0);
                            int losses = rdr.GetInt32(1);
                            int total = rdr.GetInt32(2);
                            return new PlayerStatsDto
                            {
                                Username = username,
                                Wins = wins,
                                Losses = losses,
                                TotalGames = total,
                                WinRate = total > 0 ? Math.Round((double)wins / total * 100, 1) : 0
                            };
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DB] GetMyStats error: {ex.Message}");
            }
            return new PlayerStatsDto { Username = username };
        }

        public List<PlayerStatsDto> GetLeaderboard(int topN)
        {
            var list = new List<PlayerStatsDto>();
            try
            {
                using (var conn = new OleDbConnection(DB_PATH))
                {
                    conn.Open();
                    var cmd = new OleDbCommand(
                        $"SELECT TOP {topN} Username, Wins, Losses, TotalGames FROM PlayerStats ORDER BY Wins DESC",
                        conn);
                    using (var rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            int wins = rdr.GetInt32(1);
                            int total = rdr.GetInt32(3);
                            list.Add(new PlayerStatsDto
                            {
                                Username = rdr.GetString(0),
                                Wins = wins,
                                Losses = rdr.GetInt32(2),
                                TotalGames = total,
                                WinRate = total > 0 ? Math.Round((double)wins / total * 100, 1) : 0
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DB] GetLeaderboard error: {ex.Message}");
            }
            return list;
        }

        // ═════════════════════════════════════════════════════════
        //  LeaveGame
        // ═════════════════════════════════════════════════════════

        public void LeaveGame()
        {
            if (_session == null) return;
            lock (_lobbyLock)
            {
                SafeCallback(_session.OpponentCallback(_myUsername),
                    cb => cb.OnOpponentDisconnected());
                CleanupSession();
            }
        }

        // ═════════════════════════════════════════════════════════
        //  Private helpers
        // ═════════════════════════════════════════════════════════

        private GameStateDto BuildGameState(string username)
        {
            var myBoard = _session.BoardOf(username);
            var myShots = _session.ShotsOf(username);
            // Shots fired AT the opponent (what we see of their board)
            var oppShots = username == _session.Player1 ? _session.ShotsBy1 : _session.ShotsBy2;

            // Your board: show everything (ship cells + incoming hits)
            var incomingShots = username == _session.Player1 ? _session.ShotsBy2 : _session.ShotsBy1;
            var yourBoard = new CellState[10][];
            for (int r = 0; r < 10; r++)
            {
                yourBoard[r] = new CellState[10];
                for (int c = 0; c < 10; c++)
                {
                    if (incomingShots[r, c] == CellState.Hit || incomingShots[r, c] == CellState.Sunk)
                        yourBoard[r][c] = incomingShots[r, c];
                    else if (myBoard[r, c])
                        yourBoard[r][c] = CellState.Ship;
                    else
                        yourBoard[r][c] = CellState.Empty;
                }
            }

            // Opponent board: only reveal hits/misses (fog of war)
            var oppBoard = new CellState[10][];
            for (int r = 0; r < 10; r++)
            {
                oppBoard[r] = new CellState[10];
                for (int c = 0; c < 10; c++)
                    oppBoard[r][c] = myShots[r, c];  // Empty, Hit, Miss, or Sunk only
            }

            return new GameStateDto
            {
                Phase = _session.Phase,
                CurrentTurn = _session.CurrentTurn,
                YourUsername = username,
                OpponentName = _session.Opponent(username),
                YourBoard = yourBoard,
                OpponentBoard = oppBoard,
                YourShips = _session.ShipsOf(username),
                YourShipsRemaining = _session.ShipsRemaining(username),
                OpponentShipsRemaining = _session.ShipsRemaining(_session.Opponent(username))
            };
        }

        /// <summary>
        /// Saves match result to Access DB.
        /// Assumes a PlayerStats table with columns:
        ///   Username (Text), Wins (Number), Losses (Number), TotalGames (Number)
        /// </summary>
        private void SaveMatchResult(string winner, string loser)
        {
            try
            {
                using (var conn = new OleDbConnection(DB_PATH))
                {
                    conn.Open();
                    UpsertStats(conn, winner, isWin: true);
                    UpsertStats(conn, loser, isWin: false);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DB] SaveMatchResult error: {ex.Message}");
            }
        }

        private void UpsertStats(OleDbConnection conn, string username, bool isWin)
        {
            // Check if row exists
            var check = new OleDbCommand(
                "SELECT COUNT(*) FROM PlayerStats WHERE Username = ?", conn);
            check.Parameters.AddWithValue("?", username);
            int count = (int)check.ExecuteScalar();

            if (count == 0)
            {
                // Insert new row
                var insert = new OleDbCommand(
                    "INSERT INTO PlayerStats (Username, Wins, Losses, TotalGames) VALUES (?, ?, ?, 1)",
                    conn);
                insert.Parameters.AddWithValue("?", username);
                insert.Parameters.AddWithValue("?", isWin ? 1 : 0);
                insert.Parameters.AddWithValue("?", isWin ? 0 : 1);
                insert.ExecuteNonQuery();
            }
            else
            {
                // Update existing
                string col = isWin ? "Wins" : "Losses";
                var update = new OleDbCommand(
                    $"UPDATE PlayerStats SET {col} = {col} + 1, TotalGames = TotalGames + 1 WHERE Username = ?",
                    conn);
                update.Parameters.AddWithValue("?", username);
                update.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Calls a callback method safely – swallows channel faults
        /// so one dead client can't crash the server.
        /// </summary>
        private void SafeCallback(IBattleshipCallback callback, Action<IBattleshipCallback> action)
        {
            if (callback == null) return;
            try
            {
                var channel = callback as ICommunicationObject;
                if (channel != null &&
                    (channel.State == CommunicationState.Faulted ||
                     channel.State == CommunicationState.Closed))
                    return;
                action(callback);
            }
            catch (CommunicationException ex)
            {
                Console.WriteLine($"[WCF] Callback failed: {ex.Message}");
            }
            catch (TimeoutException ex)
            {
                Console.WriteLine($"[WCF] Callback timeout: {ex.Message}");
            }
        }

        private void CleanupSession()
        {
            if (_session == null) return;
            _activeSessions.Remove(_session.Player1 ?? "");
            _activeSessions.Remove(_session.Player2 ?? "");
            if (_waitingSession == _session) _waitingSession = null;
            _session = null;
        }
    }
}
