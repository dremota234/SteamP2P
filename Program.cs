using System;
using System.Threading;
using Test2.SteamScout.Core.Interfaces;
using Test2.SteamScout.Core.Services;
using Test2.SteamScout.Core.VPN;

namespace Test2.SteamScout
{
    internal class Program
    {
        private static ISteamP2PManager? _p2pManager;
        private static SteamVPNTunnel? _vpnTunnel;
        private static bool _isRunning = true;
        private static readonly CancellationTokenSource _cts = new();

        static void Main(string[] args)
        {
            Console.Title = "Steam VPN Tunneler";
            try
            {
                Console.WriteLine("[INIT] Создание SteamP2PManager...");
                _p2pManager = new SteamP2PManager();

                Console.WriteLine("[INIT] Инициализация Steamworks API...");
                if (!_p2pManager.Initialize())
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("[ERROR] Не удалось инициализировать Steam API");
                    Console.ResetColor();
                    Console.WriteLine("Возможные причины:");
                    Console.WriteLine("  • Steam клиент не запущен");
                    Console.WriteLine("  • Вы не вошли в аккаунт Steam");
                    Console.WriteLine("  • Отсутствует или неверный steam_appid.txt");
                    Console.WriteLine("  • Steamworks.NET не соответствует версии Steam");
                    Console.WriteLine("\nНажмите любую клавишу для выхода...");
                    Console.ReadKey(true);
                    return;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
            }
        }
    }
}