using System.Collections.Generic;
using WcfServiceLibrary1;

namespace WcfServiceLibrary1
{
    internal class GameSession
    {
        private static int _nextId = 1;

        public int SessionId { get; } = _nextId++;
        public string Player1 { get; set; }
        public string Player2 { get; set; }

        public IBattleshipCallback Callback1 { get; set; }
        public IBattleshipCallback Callback2 { get; set; }

        public bool[,] Board1 = new bool[10, 10];
        public bool[,] Board2 = new bool[10, 10];
        public CellState[,] ShotsBy1 = new CellState[10, 10];
        public CellState[,] ShotsBy2 = new CellState[10, 10];

        public List<ShipPlacementDto> Ships1 = new List<ShipPlacementDto>();
        public List<ShipPlacementDto> Ships2 = new List<ShipPlacementDto>();
        public HashSet<ShipType> AliveShips1 = new HashSet<ShipType>();
        public HashSet<ShipType> AliveShips2 = new HashSet<ShipType>();

        public bool Player1Ready { get; set; }
        public bool Player2Ready { get; set; }
        public GamePhase Phase { get; set; } = GamePhase.WaitingForPlayers;
        public string CurrentTurn { get; set; }

        // ── Helpers ──────────────────────────────────────

        public string Opponent(string u) => u == Player1 ? Player2 : Player1;
        public IBattleshipCallback CallbackFor(string u) => u == Player1 ? Callback1 : Callback2;
        public IBattleshipCallback OpponentCallback(string u) => u == Player1 ? Callback2 : Callback1;

        public bool[,] BoardOf(string u) => u == Player1 ? Board1 : Board2;
        public bool[,] OpponentBoard(string u) => u == Player1 ? Board2 : Board1;
        public CellState[,] ShotsOf(string u) => u == Player1 ? ShotsBy1 : ShotsBy2;

        public HashSet<ShipType> AliveShipsOf(string u) => u == Player1 ? AliveShips1 : AliveShips2;
        public List<ShipPlacementDto> ShipsOf(string u) => u == Player1 ? Ships1 : Ships2;

        public void SetReady(string u)
        {
            if (u == Player1) Player1Ready = true;
            else Player2Ready = true;
        }

        public int ShipsRemaining(string u)
        {
            var board = BoardOf(u);
            // shots fired AT this player (by opponent)
            var incomingShots = u == Player1 ? ShotsBy2 : ShotsBy1;
            int alive = 0;
            for (int r = 0; r < 10; r++)
                for (int c = 0; c < 10; c++)
                    if (board[r, c]
                        && incomingShots[r, c] != CellState.Hit
                        && incomingShots[r, c] != CellState.Sunk)
                        alive++;
            return alive;
        }
    }
}
