using System;
using System.ServiceModel;

namespace WcfServiceLibrary1
{
    class Program
    {
        static void Main(string[] args)
        {
            ServiceHost authHost = null;
            ServiceHost gameHost = null;

            try
            {
                Console.Title = "Battle Thunder — Server";
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("══════════════════════════════════════════");
                Console.WriteLine("       BATTLE THUNDER SERVER");
                Console.WriteLine("══════════════════════════════════════════");
                Console.ResetColor();

                // ── Start Auth Service ────────────────────────────
                Console.Write("Starting auth service... ");
                authHost = new ServiceHost(typeof(Service1));
                authHost.Open();
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("STARTED");
                Console.ResetColor();
                Console.WriteLine("  → http://localhost:8733/Design_Time_Addresses/WcfServiceLibrary1/Service1/");

                // ── Start Game Service ────────────────────────────
                Console.Write("Starting game service... ");
                gameHost = new ServiceHost(typeof(BattleshipService));
                gameHost.Open();
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("STARTED");
                Console.ResetColor();
                Console.WriteLine("  → net.tcp://localhost:8001/BattleshipGame");

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("\n══════════════════════════════════════════");
                Console.WriteLine("  Both services running!");
                Console.WriteLine("  Waiting for players to connect...");
                Console.WriteLine("══════════════════════════════════════════");
                Console.ResetColor();
                Console.WriteLine("\nPress ENTER to stop the server.");
                Console.ReadLine();
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n✘ ERROR: " + ex.Message);
                if (ex.InnerException != null)
                    Console.WriteLine("  Inner: " + ex.InnerException.Message);
                Console.ResetColor();
                Console.WriteLine("\nPress ENTER to exit.");
                Console.ReadLine();
            }
            finally
            {
                Console.Write("Stopping services... ");
                try { authHost?.Close(); } catch { authHost?.Abort(); }
                try { gameHost?.Close(); } catch { gameHost?.Abort(); }
                Console.WriteLine("Done.");
            }
        }
    }
}
