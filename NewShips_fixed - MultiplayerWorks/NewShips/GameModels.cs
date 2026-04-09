using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace WcfServiceLibrary1
{
    // ─────────────────────────────────────────
    //  Enums
    // ─────────────────────────────────────────

    [DataContract]
    public enum CellState
    {
        [EnumMember] Empty = 0,
        [EnumMember] Ship = 1,
        [EnumMember] Hit = 2,
        [EnumMember] Miss = 3,
        [EnumMember] Sunk = 4
    }

    [DataContract]
    public enum ShipType
    {
        [EnumMember] Carrier = 5,   // size 5
        [EnumMember] Battleship = 4,   // size 4
        [EnumMember] Submarine = 3,   // size 3
        [EnumMember] Destroyer1 = 2,   // size 2
        [EnumMember] Destroyer2 = 2    // size 2
    }

    [DataContract]
    public enum Orientation
    {
        [EnumMember] Horizontal = 0,
        [EnumMember] Vertical = 1
    }

    [DataContract]
    public enum GamePhase
    {
        [EnumMember] WaitingForPlayers = 0,
        [EnumMember] PlacingShips = 1,
        [EnumMember] InProgress = 2,
        [EnumMember] GameOver = 3
    }

    // ─────────────────────────────────────────
    //  Ship placement DTO  (client → server)
    // ─────────────────────────────────────────

    [DataContract]
    public class ShipPlacementDto
    {
        [DataMember] public ShipType Type { get; set; }
        [DataMember] public int StartRow { get; set; }   // 0–9  (A=0 … J=9)
        [DataMember] public int StartCol { get; set; }   // 0–9  (1=0 … 10=9)
        [DataMember] public Orientation Orientation { get; set; }

        // Derived helper – returns all cells this ship occupies
        public List<(int row, int col)> GetCells()
        {
            var cells = new List<(int, int)>();
            int size = (int)Type;
            for (int i = 0; i < size; i++)
            {
                int r = Orientation == Orientation.Vertical ? StartRow + i : StartRow;
                int c = Orientation == Orientation.Horizontal ? StartCol + i : StartCol;
                cells.Add((r, c));
            }
            return cells;
        }
    }

    // ─────────────────────────────────────────
    //  Attack result  (server → both clients)
    // ─────────────────────────────────────────

    [DataContract]
    public class AttackResultDto
    {
        [DataMember] public int Row { get; set; }
        [DataMember] public int Col { get; set; }
        [DataMember] public bool IsHit { get; set; }
        [DataMember] public bool IsSunk { get; set; }
        [DataMember] public ShipType? SunkShipType { get; set; }
        [DataMember] public bool IsGameOver { get; set; }
        [DataMember] public string AttackerName { get; set; }
        [DataMember] public string Message { get; set; }
    }

    // ─────────────────────────────────────────
    //  Player / lobby info
    // ─────────────────────────────────────────

    [DataContract]
    public class PlayerInfoDto
    {
        [DataMember] public string Username { get; set; }
        [DataMember] public int PlayerId { get; set; }
        [DataMember] public bool IsReady { get; set; }
        [DataMember] public int ShipsPlaced { get; set; }
    }

    // ─────────────────────────────────────────
    //  Join response
    // ─────────────────────────────────────────

    [DataContract]
    public class JoinGameResponseDto
    {
        [DataMember] public bool Success { get; set; }
        [DataMember] public string Message { get; set; }
        [DataMember] public int GameSessionId { get; set; }
        [DataMember] public string YourUsername { get; set; }
        [DataMember] public string OpponentName { get; set; }  // null if waiting
        [DataMember] public GamePhase Phase { get; set; }
    }

    // ─────────────────────────────────────────
    //  Game state snapshot  (full board sync)
    // ─────────────────────────────────────────

    [DataContract]
    public class GameStateDto
    {
        [DataMember] public GamePhase Phase { get; set; }
        [DataMember] public string CurrentTurn { get; set; }  // username whose turn it is
        [DataMember] public string YourUsername { get; set; }
        [DataMember] public string OpponentName { get; set; }

        // Your board – full info (ships + hits)
        [DataMember] public CellState[][] YourBoard { get; set; }

        // Opponent board – only hits/misses revealed
        [DataMember] public CellState[][] OpponentBoard { get; set; }

        [DataMember] public List<ShipPlacementDto> YourShips { get; set; }

        [DataMember] public int YourShipsRemaining { get; set; }
        [DataMember] public int OpponentShipsRemaining { get; set; }
    }

    // ─────────────────────────────────────────
    //  Stats / leaderboard
    // ─────────────────────────────────────────

    [DataContract]
    public class PlayerStatsDto
    {
        [DataMember] public string Username { get; set; }
        [DataMember] public int Wins { get; set; }
        [DataMember] public int Losses { get; set; }
        [DataMember] public int TotalGames { get; set; }
        [DataMember] public double WinRate { get; set; }
    }
}
