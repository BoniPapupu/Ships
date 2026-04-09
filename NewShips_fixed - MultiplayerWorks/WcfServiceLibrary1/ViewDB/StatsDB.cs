using System;
using System.Collections.Generic;
using System.Data.OleDb;
using WcfServiceLibrary1;
using Model;

namespace ViewDB
{
    /// <summary>
    /// Handles PlayerStats table in the Access DB.
    /// Table DDL (run once in Access):
    ///
    ///   CREATE TABLE PlayerStats (
    ///       Username   TEXT(50)  NOT NULL,
    ///       Wins       INTEGER   DEFAULT 0,
    ///       Losses     INTEGER   DEFAULT 0,
    ///       TotalGames INTEGER   DEFAULT 0,
    ///       CONSTRAINT PK_Stats PRIMARY KEY (Username)
    ///   );
    /// </summary>
    public class StatsDB : BaseDB
    {
        // ── Read ──────────────────────────────────────────

        public PlayerStatsDto GetStats(string username)
        {
            string sql = "SELECT Username, Wins, Losses, TotalGames " +
                         "FROM PlayerStats WHERE Username = ?";
            command.Parameters.Clear();
            command.Parameters.AddWithValue("?", username);
            command.CommandText = sql;

            try
            {
                connection.Open();
                reader = command.ExecuteReader();
                if (reader.Read())
                {
                    int wins = Convert.ToInt32(reader["Wins"]);
                    int loss = Convert.ToInt32(reader["Losses"]);
                    int total = Convert.ToInt32(reader["TotalGames"]);
                    return new PlayerStatsDto
                    {
                        Username = reader["Username"].ToString(),
                        Wins = wins,
                        Losses = loss,
                        TotalGames = total,
                        WinRate = total > 0
                            ? Math.Round((double)wins / total * 100, 1) : 0
                    };
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[StatsDB] GetStats: " + ex.Message);
            }
            finally
            {
                reader?.Close();
                if (connection.State == System.Data.ConnectionState.Open)
                    connection.Close();
            }
            return null;
        }

        public List<PlayerStatsDto> GetLeaderboard(int topN)
        {
            var list = new List<PlayerStatsDto>();
            string sql = $"SELECT TOP {topN} Username, Wins, Losses, TotalGames " +
                          "FROM PlayerStats ORDER BY Wins DESC";
            command.CommandText = sql;
            command.Parameters.Clear();

            try
            {
                connection.Open();
                reader = command.ExecuteReader();
                while (reader.Read())
                {
                    int wins = Convert.ToInt32(reader["Wins"]);
                    int total = Convert.ToInt32(reader["TotalGames"]);
                    list.Add(new PlayerStatsDto
                    {
                        Username = reader["Username"].ToString(),
                        Wins = wins,
                        Losses = Convert.ToInt32(reader["Losses"]),
                        TotalGames = total,
                        WinRate = total > 0
                            ? Math.Round((double)wins / total * 100, 1) : 0
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[StatsDB] GetLeaderboard: " + ex.Message);
            }
            finally
            {
                reader?.Close();
                if (connection.State == System.Data.ConnectionState.Open)
                    connection.Close();
            }
            return list;
        }

        // ── Write ─────────────────────────────────────────

        public void SaveResult(string winner, string loser)
        {
            try
            {
                connection.Open();
                Upsert(winner, isWin: true);
                Upsert(loser, isWin: false);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[StatsDB] SaveResult: " + ex.Message);
            }
            finally
            {
                if (connection.State == System.Data.ConnectionState.Open)
                    connection.Close();
            }
        }

        private void Upsert(string username, bool isWin)
        {
            // Check existence
            var check = new OleDbCommand(
                "SELECT COUNT(*) FROM PlayerStats WHERE Username = ?", connection);
            check.Parameters.AddWithValue("?", username);
            int count = Convert.ToInt32(check.ExecuteScalar());

            if (count == 0)
            {
                var ins = new OleDbCommand(
                    "INSERT INTO PlayerStats (Username, Wins, Losses, TotalGames) " +
                    "VALUES (?, ?, ?, 1)", connection);
                ins.Parameters.AddWithValue("?", username);
                ins.Parameters.AddWithValue("?", isWin ? 1 : 0);
                ins.Parameters.AddWithValue("?", isWin ? 0 : 1);
                ins.ExecuteNonQuery();
            }
            else
            {
                string col = isWin ? "Wins" : "Losses";
                var upd = new OleDbCommand(
                    $"UPDATE PlayerStats SET [{col}] = [{col}] + 1, " +
                    "TotalGames = TotalGames + 1 WHERE Username = ?", connection);
                upd.Parameters.AddWithValue("?", username);
                upd.ExecuteNonQuery();
            }
        }

        protected override Base NewEntity() => null;
    }
}
