using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;
using WcfServiceLibrary1;

namespace NewShips
{
    // ══════════════════════════════════════════════════════
    //  CALLBACK HANDLER  — server pushes arrive here
    // ══════════════════════════════════════════════════════

    [CallbackBehavior(ConcurrencyMode = ConcurrencyMode.Reentrant,
                      UseSynchronizationContext = false)]
    public class BattleshipCallbackHandler : IBattleshipCallback
    {
        public event Action<string> OpponentJoined;
        public event Action<GameStateDto> GameStarted;
        public event Action<AttackResultDto> ShotFired;
        public event Action<string> GameOver;
        public event Action YourTurn;
        public event Action OpponentDisconnected;

        void IBattleshipCallback.OnOpponentJoined(string n) => OpponentJoined?.Invoke(n);
        void IBattleshipCallback.OnGameStarted(GameStateDto s) => GameStarted?.Invoke(s);
        void IBattleshipCallback.OnShotFired(AttackResultDto r) => ShotFired?.Invoke(r);
        void IBattleshipCallback.OnGameOver(string w) => GameOver?.Invoke(w);
        void IBattleshipCallback.OnYourTurn() => YourTurn?.Invoke();
        void IBattleshipCallback.OnOpponentDisconnected() => OpponentDisconnected?.Invoke();
    }

    // ══════════════════════════════════════════════════════
    //  CLIENT PROXY
    // ══════════════════════════════════════════════════════

    public class BattleshipClient : IDisposable
    {
        private const string SERVER = "net.tcp://localhost:8001/BattleshipGame";

        private DuplexChannelFactory<IBattleshipService> _factory;
        private IBattleshipService _proxy;

        public BattleshipCallbackHandler Callbacks { get; } = new BattleshipCallbackHandler();
        public bool IsConnected { get; private set; }
        public string MyUsername { get; private set; }

        // Re-exposed events for convenient subscription in GamePage
        public event Action<string> OnOpponentJoined { add => Callbacks.OpponentJoined += value; remove => Callbacks.OpponentJoined -= value; }
        public event Action<GameStateDto> OnGameStarted { add => Callbacks.GameStarted += value; remove => Callbacks.GameStarted -= value; }
        public event Action<AttackResultDto> OnShotFired { add => Callbacks.ShotFired += value; remove => Callbacks.ShotFired -= value; }
        public event Action<string> OnGameOver { add => Callbacks.GameOver += value; remove => Callbacks.GameOver -= value; }
        public event Action OnYourTurn { add => Callbacks.YourTurn += value; remove => Callbacks.YourTurn -= value; }
        public event Action OnOpponentDisconnected { add => Callbacks.OpponentDisconnected += value; remove => Callbacks.OpponentDisconnected -= value; }

        // ── Connection ────────────────────────────────────

        public void Connect()
        {
            if (IsConnected) return;

            var binding = new NetTcpBinding
            {
                Security = { Mode = SecurityMode.None },
                MaxReceivedMessageSize = 1_048_576,
                SendTimeout = TimeSpan.FromSeconds(30),
                ReceiveTimeout = TimeSpan.FromMinutes(30),
                OpenTimeout = TimeSpan.FromSeconds(15),
                CloseTimeout = TimeSpan.FromSeconds(15),
                ReliableSession = { Enabled = true, InactivityTimeout = TimeSpan.FromMinutes(10) }
            };

            var context = new InstanceContext(Callbacks);
            _factory = new DuplexChannelFactory<IBattleshipService>(
                              context, binding, new EndpointAddress(SERVER));
            _proxy = _factory.CreateChannel();
            ((ICommunicationObject)_proxy).Open();
            IsConnected = true;
        }

        public void Disconnect()
        {
            if (!IsConnected) return;
            try { _proxy?.LeaveGame(); } catch { }
            CloseChannel();
            IsConnected = false;
        }

        // ── Async game methods ────────────────────────────

        public Task<JoinGameResponseDto> JoinGameAsync(string username)
        {
            MyUsername = username;
            return Task.Run(() => _proxy.JoinGame(username));
        }

        public Task<bool> PlaceShipsAsync(List<ShipPlacementDto> ships) =>
            Task.Run(() => _proxy.PlaceShips(ships));

        public Task<AttackResultDto> FireShotAsync(int row, int col) =>
            Task.Run(() => _proxy.FireShot(row, col));

        public Task<GameStateDto> GetGameStateAsync() =>
            Task.Run(() => _proxy.GetGameState());

        public void LeaveGame()
        {
            try { _proxy?.LeaveGame(); } catch { }
        }

        // ── Cleanup ───────────────────────────────────────

        public void Dispose() => Disconnect();

        private void CloseChannel()
        {
            try
            {
                var ch = _proxy as ICommunicationObject;
                if (ch?.State == CommunicationState.Opened) ch.Close();
                else ch?.Abort();
            }
            catch { _factory?.Abort(); }
            finally
            {
                try { _factory?.Close(); } catch { _factory?.Abort(); }
                _proxy = null;
                _factory = null;
            }
        }
    }
}
