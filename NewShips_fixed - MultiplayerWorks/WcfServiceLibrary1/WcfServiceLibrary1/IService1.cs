using Model;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.ServiceModel;
using WcfServiceLibrary1;

namespace WcfServiceLibrary1
{
    // ══════════════════════════════════════════════════════
    //  CALLBACK CONTRACT  (server → client push)
    // ══════════════════════════════════════════════════════

    [ServiceContract]
    public interface IBattleshipCallback
    {
        [OperationContract(IsOneWay = true)]
        void OnOpponentJoined(string opponentName);

        [OperationContract(IsOneWay = true)]
        void OnGameStarted(GameStateDto initialState);

        [OperationContract(IsOneWay = true)]
        void OnShotFired(AttackResultDto result);

        [OperationContract(IsOneWay = true)]
        void OnGameOver(string winnerUsername);

        [OperationContract(IsOneWay = true)]
        void OnYourTurn();

        [OperationContract(IsOneWay = true)]
        void OnOpponentDisconnected();
    }

    // ══════════════════════════════════════════════════════
    //  EXISTING AUTH SERVICE CONTRACT  (unchanged)
    // ══════════════════════════════════════════════════════

    [ServiceContract]
    public interface IService1
    {
        [OperationContract]
        RegisterResult Register(string username, string password, string email);

        [OperationContract]
        LoginResult Login(string username, string password);

        [OperationContract]
        bool PlaceShip(string token, int x, int y);

        // ── Stats (new — called by LeaderboardPage) ───────
        [OperationContract]
        PlayerStatsDto GetMyStats(string username);

        [OperationContract]
        List<PlayerStatsDto> GetLeaderboard(int topN);
    }

    // ══════════════════════════════════════════════════════
    //  GAME SERVICE CONTRACT  (duplex — new)
    // ══════════════════════════════════════════════════════

    [ServiceContract(
        SessionMode = SessionMode.Required,
        CallbackContract = typeof(IBattleshipCallback))]
    public interface IBattleshipService
    {
        [OperationContract]
        JoinGameResponseDto JoinGame(string username);

        [OperationContract]
        bool PlaceShips(List<ShipPlacementDto> ships);

        [OperationContract]
        AttackResultDto FireShot(int row, int col);

        [OperationContract]
        GameStateDto GetGameState();

        [OperationContract(IsOneWay = true)]
        void LeaveGame();
    }
}
