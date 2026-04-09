using System;
using System.Collections.Generic;
using System.ServiceModel;
using BusinessLogic.Users;
using System.Linq;
using Model;
using ViewDB;
using WcfServiceLibrary1;

namespace WcfServiceLibrary1
{
    // ══════════════════════════════════════════════════════
    //  EXISTING AUTH SERVICE  — only GetMyStats / GetLeaderboard added
    // ══════════════════════════════════════════════════════

    public class Service1 : IService1
    {
        private readonly UserManager _userManager = UserManager.Instance;
        private readonly StatsDB _statsDb = new StatsDB();

        public RegisterResult Register(string username, string password, string email)
        {
            try
            {
                _userManager.Register(username, password, email);
                return new RegisterResult { Success = true, Message = "User registered successfully" };
            }
            catch (Exception ex)
            {
                return new RegisterResult { Success = false, Message = ex.Message };
            }
        }

        public LoginResult Login(string username, string password)
        {
            return _userManager.Login(username, password);
        }

        public bool PlaceShip(string token, int x, int y)
        {
            var user = _userManager.GetUserByToken(token);
            return user != null;
        }

        // ── NEW: stats endpoints ──────────────────────────

        public PlayerStatsDto GetMyStats(string username)
        {
            return _statsDb.GetStats(username) ?? new PlayerStatsDto { Username = username };
        }

        public List<PlayerStatsDto> GetLeaderboard(int topN)
        {
            return _statsDb.GetLeaderboard(topN);
        }
    }

    // ══════════════════════════════════════════════════════
    //  BATTLESHIP GAME SERVICE  (duplex, per-session)
    // ══════════════════════════════════════════════════════

    [ServiceBehavior(
        InstanceContextMode = InstanceContextMode.PerSession,
        ConcurrencyMode = ConcurrencyMode.Reentrant)]
    public class BattleshipService : IBattleshipService
    {
        private static readonly object _lock = new object();
        private static GameSession _waitingSession = null;
        private static readonly Dictionary<string, GameSession> _sessions
            = new Dictionary<string, GameSession>();

        private static readonly StatsDB _statsDb = new StatsDB();

        private IBattleshipCallback _callback;
        private string _username;
        private GameSession _session;

        // ── JoinGame ──────────────────────────────────────

        public JoinGameResponseDto JoinGame(string username)
        {
            _callback = OperationContext.Current
                            .GetCallbackChannel<IBattleshipCallback>();
            _username = username;

            lock (_lock)
            {
                // Reconnect
                if (_sessions.TryGetValue(username, out var existing))
                {
                    _session = existing;
                    if (existing.Player1 == username) existing.Callback1 = _callback;
                    else existing.Callback2 = _callback;
                    return new JoinGameResponseDto
                    {
                        Success = true,
                        Message = "Reconnected.",
                        GameSessionId = existing.SessionId,
                        YourUsername = username,
                        OpponentName = existing.Opponent(username),
                        Phase = existing.Phase
                    };
                }

                if (_waitingSession == null)
                {
                    _session = new GameSession { Player1 = username, Callback1 = _callback };
                    _waitingSession = _session;
                    _sessions[username] = _session;
                    return new JoinGameResponseDto
                    {
                        Success = true,
                        Message = "Waiting for opponent...",
                        GameSessionId = _session.SessionId,
                        YourUsername = username,
                        Phase = GamePhase.WaitingForPlayers
                    };
                }
                else
                {
                    _session = _waitingSession;
                    _session.Player2 = username;
                    _session.Callback2 = _callback;
                    _session.Phase = GamePhase.PlacingShips;
                    _waitingSession = null;
                    _sessions[username] = _session;

                    SafeCallback(_session.Callback1, cb => cb.OnOpponentJoined(username));

                    return new JoinGameResponseDto
                    {
                        Success = true,
                        Message = $"Joined vs {_session.Player1}!",
                        GameSessionId = _session.SessionId,
                        YourUsername = username,
                        OpponentName = _session.Player1,
                        Phase = GamePhase.PlacingShips
                    };
                }
            }
        }

        // ── PlaceShips ────────────────────────────────────

        public bool PlaceShips(List<ShipPlacementDto> ships)
        {
            if (_session == null || _session.Phase != GamePhase.PlacingShips) return false;
            if (ships == null || ships.Count != 5) return false;

            var board = new bool[10, 10];
            foreach (var ship in ships)
            {
                foreach (var (r, c) in ship.GetCells())
                {
                    if (r < 0 || r > 9 || c < 0 || c > 9) return false;
                    if (board[r, c]) return false;
                    board[r, c] = true;
                }
            }

            lock (_lock)
            {
                var b = _session.BoardOf(_username);
                for (int r = 0; r < 10; r++)
                    for (int c = 0; c < 10; c++)
                        b[r, c] = board[r, c];

                _session.ShipsOf(_username).AddRange(ships);

                var alive = _session.AliveShipsOf(_username);
                alive.Clear();
                foreach (var s in ships) alive.Add(s.Type);

                _session.SetReady(_username);

                if (_session.Player1Ready && _session.Player2Ready)
                {
                    _session.Phase = GamePhase.InProgress;
                    _session.CurrentTurn = _session.Player1;

                    SafeCallback(_session.Callback1,
                        cb => cb.OnGameStarted(BuildState(_session.Player1)));
                    SafeCallback(_session.Callback2,
                        cb => cb.OnGameStarted(BuildState(_session.Player2)));
                    SafeCallback(_session.Callback1, cb => cb.OnYourTurn());
                }
            }
            return true;
        }

        // ── FireShot ──────────────────────────────────────

        public AttackResultDto FireShot(int row, int col)
        {
            if (_session == null || _session.Phase != GamePhase.InProgress)
                return new AttackResultDto { Message = "Not in game." };
            if (_session.CurrentTurn != _username)
                return new AttackResultDto { Message = "Not your turn." };
            if (row < 0 || row > 9 || col < 0 || col > 9)
                return new AttackResultDto { Message = "Invalid cell." };

            lock (_lock)
            {
                var myShots = _session.ShotsOf(_username);
                var oppBoard = _session.OpponentBoard(_username);

                if (myShots[row, col] != CellState.Empty)
                    return new AttackResultDto { Message = "Already fired here." };

                bool isHit = oppBoard[row, col];
                bool isSunk = false;
                ShipType? sunkType = null;

                myShots[row, col] = isHit ? CellState.Hit : CellState.Miss;

                if (isHit)
                {
                    string opp = _session.Opponent(_username);
                    foreach (var ship in _session.ShipsOf(opp))
                    {
                        var cells = ship.GetCells();
                        if (!cells.Any(cell => cell.row == row && cell.col == col)) continue;
                        if (cells.All(cell => myShots[cell.row, cell.col] == CellState.Hit))
                        {
                            isSunk = true;
                            sunkType = ship.Type;
                            foreach (var cell in cells)
                                myShots[cell.row, cell.col] = CellState.Sunk;
                            _session.AliveShipsOf(opp).Remove(ship.Type);
                        }
                        break;
                    }
                }

                bool gameOver = isHit &&
                    _session.AliveShipsOf(_session.Opponent(_username)).Count == 0 &&
                    _session.ShipsOf(_session.Opponent(_username)).Count > 0;

                var result = new AttackResultDto
                {
                    Row = row,
                    Col = col,
                    IsHit = isHit,
                    IsSunk = isSunk,
                    SunkShipType = sunkType,
                    IsGameOver = gameOver,
                    AttackerName = _username,
                    Message = gameOver ? $"{_username} wins!"
                            : isSunk ? $"Sunk {sunkType}!"
                            : isHit ? "Hit!" : "Miss!"
                };

                SafeCallback(_session.Callback1, cb => cb.OnShotFired(result));
                SafeCallback(_session.Callback2, cb => cb.OnShotFired(result));

                if (gameOver)
                {
                    _session.Phase = GamePhase.GameOver;
                    _statsDb.SaveResult(_username, _session.Opponent(_username));
                    SafeCallback(_session.Callback1, cb => cb.OnGameOver(_username));
                    SafeCallback(_session.Callback2, cb => cb.OnGameOver(_username));
                    Cleanup();
                }
                else
                {
                    _session.CurrentTurn = _session.Opponent(_username);
                    SafeCallback(_session.OpponentCallback(_username), cb => cb.OnYourTurn());
                }
                return result;
            }
        }

        // ── GetGameState / LeaveGame ──────────────────────

        public GameStateDto GetGameState()
        {
            if (_session == null) return null;
            return BuildState(_username);
        }

        public void LeaveGame()
        {
            if (_session == null) return;
            lock (_lock)
            {
                SafeCallback(_session.OpponentCallback(_username),
                    cb => cb.OnOpponentDisconnected());
                Cleanup();
            }
        }

        // ── Helpers ───────────────────────────────────────

        private GameStateDto BuildState(string username)
        {
            var incoming = username == _session.Player1 ? _session.ShotsBy2 : _session.ShotsBy1;
            var myShots = _session.ShotsOf(username);
            var myBoard = _session.BoardOf(username);

            var yourBoard = new CellState[10][];
            for (int r = 0; r < 10; r++)
            {
                yourBoard[r] = new CellState[10];
                for (int c = 0; c < 10; c++)
                {
                    if (incoming[r, c] == CellState.Hit || incoming[r, c] == CellState.Sunk)
                        yourBoard[r][c] = incoming[r, c];
                    else if (myBoard[r, c])
                        yourBoard[r][c] = CellState.Ship;
                }
            }

            var oppBoard = new CellState[10][];
            for (int r = 0; r < 10; r++)
            {
                oppBoard[r] = new CellState[10];
                for (int c = 0; c < 10; c++)
                    oppBoard[r][c] = myShots[r, c];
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

        private void SafeCallback(IBattleshipCallback cb, Action<IBattleshipCallback> action)
        {
            if (cb == null) return;
            try
            {
                var ch = cb as ICommunicationObject;
                if (ch?.State == CommunicationState.Faulted ||
                    ch?.State == CommunicationState.Closed) return;
                action(cb);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Callback] {ex.Message}");
            }
        }

        private void Cleanup()
        {
            if (_session == null) return;
            _sessions.Remove(_session.Player1 ?? "");
            _sessions.Remove(_session.Player2 ?? "");
            if (_waitingSession == _session) _waitingSession = null;
            _session = null;
        }
    }
}
