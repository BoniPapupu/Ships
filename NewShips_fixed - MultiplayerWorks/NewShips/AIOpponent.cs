using System;
using System.Collections.Generic;
using System.Linq;
using WcfServiceLibrary1;

namespace NewShips
{
    /// <summary>
    /// AI opponent with two modes:
    ///   Hunt  – fires randomly until it gets a hit
    ///   Target – then works along the axis to sink the ship
    /// </summary>
    public class AIOpponent
    {
        // ── AI's own board (so the player can shoot it) ───────────
        private readonly bool[,] _aiBoard = new bool[10, 10];
        private readonly List<ShipPlacementDto> _aiShips = new List<ShipPlacementDto>();
        private readonly bool[,] _aiHit = new bool[10, 10];

        // ── Player's board (so AI can shoot intelligently) ────────
        private readonly HashSet<(int r, int c)> _firedAt = new HashSet<(int, int)>();
        private readonly List<(int r, int c)> _hitQueue = new List<(int, int)>();
        private readonly Random _rng = new Random();

        // ── Hunt/target state ─────────────────────────────────────
        private (int r, int c)? _firstHit = null;
        private (int r, int c)? _lastHit = null;
        private int? _axisDir = null;   // 0=row(horiz) 1=col(vert)
        private int _direction = 1;      // +1 / -1 along axis
        private bool _reversed = false;

        public AIOpponent(List<ShipPlacementDto> playerShips)
        {
            // We don't need playerShips here — AI just fires blind
            // but we still accept them so GamePage can pass them cleanly
            PlaceAIShips();
        }

        // ── Place AI ships randomly ───────────────────────────────

        private void PlaceAIShips()
        {
            var types = new[]
            {
                ShipType.Carrier,
                ShipType.Battleship,
                ShipType.Submarine,
                ShipType.Destroyer1,
                ShipType.Destroyer2
            };

            foreach (var type in types)
            {
                int size = (int)type;
                while (true)
                {
                    bool horiz = _rng.Next(2) == 0;
                    int r = _rng.Next(10);
                    int c = _rng.Next(10);

                    var dto = new ShipPlacementDto
                    {
                        Type = type,
                        StartRow = r,
                        StartCol = c,
                        Orientation = horiz ? WcfServiceLibrary1.Orientation.Horizontal
                                            : WcfServiceLibrary1.Orientation.Vertical
                    };

                    var cells = dto.GetCells();
                    bool valid = cells.All(cell =>
                        cell.row >= 0 && cell.row < 10 &&
                        cell.col >= 0 && cell.col < 10 &&
                        !_aiBoard[cell.row, cell.col]);

                    if (!valid) continue;

                    foreach (var (cr, cc) in cells)
                        _aiBoard[cr, cc] = true;

                    _aiShips.Add(dto);
                    break;
                }
            }
        }

        // ── Player fires at AI ────────────────────────────────────

        /// <summary>
        /// Called when the player fires at (r, c) on the AI's board.
        /// Returns true if hit. Sets sunk=true and sunkType if a ship sinks.
        /// </summary>
        public bool ReceiveShot(int r, int c,
                                out bool sunk, out ShipType? sunkType)
        {
            sunk = false;
            sunkType = null;

            _aiHit[r, c] = true;
            bool hit = _aiBoard[r, c];
            if (!hit) return false;

            // Check if this sinks a ship
            foreach (var ship in _aiShips)
            {
                var cells = ship.GetCells();
                if (!cells.Any(cell => cell.row == r && cell.col == c)) continue;
                if (cells.All(cell => _aiHit[cell.row, cell.col]))
                {
                    sunk = true;
                    sunkType = ship.Type;
                }
                break;
            }
            return true;
        }

        public bool AllSunk() =>
            _aiShips.All(s => s.GetCells().All(c => _aiHit[c.row, c.col]));

        // ── AI fires at player ────────────────────────────────────

        /// <summary>
        /// Returns the AI's chosen (row, col) target using hunt/target strategy.
        /// The caller is responsible for applying the result to the player's board.
        /// </summary>
        public (int r, int c) ChooseTarget()
        {
            (int r, int c) shot;

            if (_firstHit == null)
                shot = HuntMode();
            else
                shot = TargetMode();

            _firedAt.Add(shot);
            return shot;
        }

        /// <summary>
        /// Called back by GamePage to tell the AI whether its last shot was a hit.
        /// </summary>
        public void ReportResult(int r, int c, bool hit, bool sunk)
        {
            if (!hit)
            {
                // Miss — reverse direction or give up on this ship
                if (_firstHit != null)
                {
                    if (!_reversed)
                    {
                        _reversed = true;
                        _direction = -_direction;
                        _lastHit = _firstHit;
                    }
                    else
                    {
                        // Gave up: ship might be sunk already, reset
                        ResetTargeting();
                    }
                }
                return;
            }

            if (sunk)
            {
                ResetTargeting();
                return;
            }

            if (_firstHit == null)
            {
                _firstHit = (r, c);
                _lastHit = (r, c);
                _axisDir = null;
                _reversed = false;
            }
            else
            {
                if (_axisDir == null)
                    _axisDir = (r != _firstHit.Value.r) ? 1 : 0;
                _lastHit = (r, c);
            }
        }

        private void ResetTargeting()
        {
            _firstHit = null;
            _lastHit = null;
            _axisDir = null;
            _direction = 1;
            _reversed = false;
        }

        // ── Hunt mode: checkerboard pattern ──────────────────────

        private (int r, int c) HuntMode()
        {
            // Prefer checkerboard (every other cell) for efficiency
            var candidates = new List<(int, int)>();
            for (int r = 0; r < 10; r++)
                for (int c = 0; c < 10; c++)
                    if (!_firedAt.Contains((r, c)) && (r + c) % 2 == 0)
                        candidates.Add((r, c));

            if (candidates.Count == 0)
            {
                // Fall back to any unfired cell
                for (int r = 0; r < 10; r++)
                    for (int c = 0; c < 10; c++)
                        if (!_firedAt.Contains((r, c)))
                            candidates.Add((r, c));
            }

            return candidates[_rng.Next(candidates.Count)];
        }

        // ── Target mode: follow hit axis ──────────────────────────

        private (int r, int c) TargetMode()
        {
            if (_lastHit == null) return HuntMode();

            var (lr, lc) = _lastHit.Value;

            // Try to determine axis from first and last hit
            if (_axisDir == null)
            {
                // Try both directions from first hit
                var options = new List<(int, int)>();
                foreach (var (dr, dc) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                {
                    int nr = lr + dr, nc = lc + dc;
                    if (InBounds(nr, nc) && !_firedAt.Contains((nr, nc)))
                        options.Add((nr, nc));
                }
                if (options.Count > 0)
                    return options[_rng.Next(options.Count)];
                return HuntMode();
            }

            // Known axis — continue along it
            int stepR = _axisDir == 1 ? _direction : 0;
            int stepC = _axisDir == 0 ? _direction : 0;

            int nextR = lr + stepR;
            int nextC = lc + stepC;

            if (InBounds(nextR, nextC) && !_firedAt.Contains((nextR, nextC)))
                return (nextR, nextC);

            // Hit boundary or already fired — reverse
            _direction = -_direction;
            _lastHit = _firstHit;
            _reversed = true;

            var (fr, fc) = _firstHit.Value;
            nextR = fr - stepR;   // opposite direction from first hit
            nextC = fc - stepC;

            if (InBounds(nextR, nextC) && !_firedAt.Contains((nextR, nextC)))
                return (nextR, nextC);

            // Give up and hunt
            ResetTargeting();
            return HuntMode();
        }

        private static bool InBounds(int r, int c) =>
            r >= 0 && r < 10 && c >= 0 && c < 10;
    }
}
