using System.Collections.Generic;
using System.ServiceModel;
using WcfServiceLibrary1;

namespace WcfServiceLibrary1
{
    // ══════════════════════════════════════════════════
    //  CALLBACK CONTRACT
    //  Methods the server calls ON the client (push)
    // ══════════════════════════════════════════════════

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

    // ══════════════════════════════════════════════════
    //  SERVICE CONTRACT
    //  Methods the client calls ON the server
    // ══════════════════════════════════════════════════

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
