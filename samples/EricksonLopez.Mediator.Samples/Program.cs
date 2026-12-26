// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

[assembly: UseGlobalBehavior(typeof(RateLimitingBehavior<,>), order: -50)]

namespace Sample;

/// <summary>
/// Entry point for the official dual-mode EricksonLopez.Mediator &amp; EricksonLopez.Validation reference showcase.
/// </summary>
public static class Program
{
    /// <summary>
    /// Executes all showcase levels with <c>--all</c>/<c>-a</c> (or redirected stdin) or runs an interactive menu.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Exit code <c>0</c> on success; <c>1</c> on failure.</returns>
    public static async Task<int> Main(string[] args)
    {
        bool runAll = args.Any(static a =>
            string.Equals(a, "--all", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "-a", StringComparison.OrdinalIgnoreCase));

        var services = new ServiceCollection();
        services.AddEricksonLopezMediator();
        services.AddMediatorRateLimiting();
        services.AddSingleton<RateLimiter>(new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 50_000,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            TokensPerPeriod = 50_000,
            AutoReplenishment = true,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        }));
        services.AddMediatorHealthCheck();

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true
        });
        await using var scope = provider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        ILevel[] levels =
        [
            new Levels.Level0_Conceptual.Level00(),
            new Levels.Level1_QuickStart.Level01(mediator),
            new Levels.Level2_FullConfig.Level02(mediator),
            new Levels.Level3_RealUseCases.Level03(mediator),
            new Levels.Level4_AdvancedIntegration.Level04(mediator),
            new Levels.Level5_Processing.Level05(mediator),
            new Levels.Level6_ErrorHandling.Level06(mediator),
            new Levels.Level7_Scalability.Level07(mediator),
            new Levels.Level8_Customization.Level08(mediator),
            new Levels.Level9_Extensions.Level09(),
            new Levels.Level10_EnterpriseArchitecture.Level10(mediator),
            new Levels.Level11_Testing.Level11(),
            new Levels.Level12_ValidationAndGenerator.Level12(),
            new Levels.Level13_DiagnosticsAndCoverageGate.Level13()
        ];

        if (runAll || Console.IsInputRedirected)
        {
            return await RunAllLevelsAsync(levels).ConfigureAwait(false);
        }

        return await RunInteractiveMenuAsync(levels).ConfigureAwait(false);
    }

    private static async Task<int> RunAllLevelsAsync(ILevel[] levels)
    {
        Console.WriteLine("================================================================================");
        Console.WriteLine("  ERICKSONLOPEZ.MEDIATOR + VALIDATION - OFFICIAL REFERENCE SHOWCASE (ALL LEVELS)");
        Console.WriteLine("================================================================================\n");

        var totalStopwatch = Stopwatch.StartNew();
        try
        {
            foreach (var level in levels.OrderBy(static l => l.LevelNumber))
            {
                var sw = Stopwatch.StartNew();
                await level.RunAsync().ConfigureAwait(false);
                sw.Stop();
                Console.WriteLine($"[PASS] Level {level.LevelNumber:D2}: {level.Title} ({sw.ElapsedMilliseconds} ms)\n");
            }

            totalStopwatch.Stop();
            Console.WriteLine("================================================================================");
            Console.WriteLine($"  ALL {levels.Length} SHOWCASE LEVELS EXECUTED SUCCESSFULLY IN {totalStopwatch.ElapsedMilliseconds} ms");
            Console.WriteLine("================================================================================");
            return 0;
        }
        catch (Exception ex)
        {
            totalStopwatch.Stop();
            Console.Error.WriteLine($"\n[ERROR] Showcase failed after {totalStopwatch.ElapsedMilliseconds} ms: {ex.Message}");
            Console.Error.WriteLine(ex.StackTrace);
            return 1;
        }
    }

    private static async Task<int> RunInteractiveMenuAsync(ILevel[] levels)
    {
        while (true)
        {
            if (!Console.IsOutputRedirected)
            {
                Console.Clear();
            }

            Console.WriteLine("================================================================================");
            Console.WriteLine("  ERICKSONLOPEZ.MEDIATOR + VALIDATION - INTERACTIVE SHOWCASE");
            Console.WriteLine("================================================================================");
            foreach (var level in levels.OrderBy(static l => l.LevelNumber))
            {
                Console.WriteLine($"  [{level.LevelNumber,2}] {level.Title}");
            }
            Console.WriteLine("  [ A] Run all levels");
            Console.WriteLine("  [ Q] Quit");
            Console.Write("\nSelect option: ");

            string? input = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(input) || string.Equals(input, "Q", StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            if (string.Equals(input, "A", StringComparison.OrdinalIgnoreCase))
            {
                int code = await RunAllLevelsAsync(levels).ConfigureAwait(false);
                if (code != 0)
                {
                    return code;
                }

                Console.Write("\nPress ENTER to continue...");
                Console.ReadLine();
                continue;
            }

            if (int.TryParse(input, out int selectedNumber))
            {
                var selected = levels.FirstOrDefault(l => l.LevelNumber == selectedNumber);
                if (selected is not null)
                {
                    try
                    {
                        await selected.RunAsync().ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"[ERROR] Level {selected.LevelNumber:D2} failed: {ex.Message}");
                        return 1;
                    }

                    Console.Write("\nPress ENTER to continue...");
                    Console.ReadLine();
                    continue;
                }
            }

            Console.WriteLine("Invalid selection. Press ENTER to retry...");
            Console.ReadLine();
        }
    }
}
