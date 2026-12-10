using System.Globalization;

namespace Tgw.Conveyor;

internal static class Program
{
    private static void Main(string[] args)
    {
        if (args.Contains("--self-test"))
        {
            SelfTests.Run();
            return;
        }

        Console.WriteLine("TGW conveyor destination simulator");
        Console.WriteLine("Destination 0 is the fallback route when a diversion fails.\n");

        int destinationCount = ReadInt("Number of selectable destinations (1..n): ", 1);
        int strategyChoice = ReadInt("Strategy [1 = Round robin, 2 = Random]: ", 1, 2);
        int consecutiveLoads = ReadInt("Consecutive loads with the same selected destination: ", 1);
        double failurePercent = ReadPercent("Diversion failure percentage (0-100): ");
        int loadCount = ReadInt("Number of loads to simulate: ", 1);

        Console.WriteLine("\nLoad-type distribution (percentages must total 100):");
        double totePercent;
        double cartonPercent;
        while (true)
        {
            totePercent = ReadPercent("Totes (%): ");
            cartonPercent = ReadPercent("Cartons (%): ");
            if (Math.Abs((totePercent + cartonPercent) - 100.0) < 0.000001)
                break;
            Console.WriteLine("Tote and carton percentages must add up to 100. Please retry.");
        }

        var random = new Random();
        IDestinationSelectionStrategy strategy = strategyChoice == 1
            ? new RoundRobinStrategy(destinationCount)
            : new RandomStrategy(destinationCount, random);

        List<Load> loads = LoadFactory.Create(loadCount, totePercent, random);
        List<RoutingResult> results = ConveyorSimulator.Route(
            loads, strategy, consecutiveLoads, failurePercent, random);

        PrintResults(results, destinationCount, totePercent, cartonPercent);
    }

    private static int ReadInt(string prompt, int minimum, int maximum = int.MaxValue)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();
            if (input is null)
                throw new EndOfStreamException("The input stream was closed.");
            if (int.TryParse(input, out int value) && value >= minimum && value <= maximum)
                return value;
            Console.WriteLine($"Enter a whole number between {minimum} and {maximum}.");
        }
    }

    private static double ReadPercent(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();
            if (input is null)
                throw new EndOfStreamException("The input stream was closed.");

            // Accept both 12.5 and 12,5 for percentages.
            string normalized = input.Trim().Replace(',', '.');
            bool parsed = double.TryParse(
                normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out double value);
            if (parsed && double.IsFinite(value) && value >= 0 && value <= 100)
                return value;
            Console.WriteLine("Enter a percentage from 0 to 100.");
        }
    }

    private static void PrintResults(
        IReadOnlyList<RoutingResult> results,
        int destinationCount,
        double requestedTotePercent,
        double requestedCartonPercent)
    {
        Console.WriteLine("\n--- Load-by-load routing ---");
        foreach (RoutingResult result in results)
        {
            Load load = result.Load;
            string skuDetails = string.Join(", ", load.SkuQuantities.Select(
                sku => $"{sku.Key}x{sku.Value}"));
            Console.WriteLine(
                $"Load {load.Id,3} | {load.Type,-6} | selected {result.SelectedDestination,2} " +
                $"| reached {result.ReachedDestination,2} | SKUs {load.SkuCount,2} " +
                $"| items {load.ItemCount,2} | {skuDetails}");
        }

        Console.WriteLine("\n--- Destination statistics ---");
        Console.WriteLine("Dest | Loads | Reached % | Totes | Cartons");
        for (int destination = 0; destination <= destinationCount; destination++)
        {
            RoutingResult[] matching = results
                .Where(r => r.ReachedDestination == destination).ToArray();
            int toteCount = matching.Count(r => r.Load.Type == LoadType.Tote);
            int cartonCount = matching.Length - toteCount;
            double reachedPercentage = 100.0 * matching.Length / results.Count;
            Console.WriteLine(
                $"{destination,4} | {matching.Length,5} | {reachedPercentage,8:F2}% | " +
                $"{toteCount,5} | {cartonCount,7}");
        }

        Load[] totes = results.Select(r => r.Load)
            .Where(load => load.Type == LoadType.Tote).ToArray();
        Load[] cartons = results.Select(r => r.Load)
            .Where(load => load.Type == LoadType.Carton).ToArray();

        Console.WriteLine("\n--- Load-type statistics ---");
        Console.WriteLine($"Requested type mix: {requestedTotePercent:F2}% totes, " +
                          $"{requestedCartonPercent:F2}% cartons");
        Console.WriteLine($"Actual type mix: {totes.Length} totes, {cartons.Length} cartons " +
                          $"({100.0 * totes.Length / results.Count:F2}% / " +
                          $"{100.0 * cartons.Length / results.Count:F2}%)");
        Console.WriteLine("Average distinct SKUs per tote: " +
                          (totes.Length == 0 ? "N/A" : totes.Average(t => t.SkuCount).ToString("F2")));
        Console.WriteLine("Average items per carton: " +
                          (cartons.Length == 0 ? "N/A" : cartons.Average(c => c.ItemCount).ToString("F2")));
        Console.WriteLine($"Observed diversion failures (destination 0): " +
                          $"{results.Count(r => r.ReachedDestination == 0)} / {results.Count}");
    }
}

// Strategy pattern: adding a new selection policy does not require changing the simulator.
internal interface IDestinationSelectionStrategy
{
    int NextDestination(); // Must return 1..n. Destination 0 is never selected here.
}

internal sealed class RoundRobinStrategy : IDestinationSelectionStrategy
{
    private readonly int _destinationCount;
    private int _lastDestination;

    public RoundRobinStrategy(int destinationCount)
    {
        if (destinationCount < 1)
            throw new ArgumentOutOfRangeException(nameof(destinationCount));
        _destinationCount = destinationCount;
    }

    public int NextDestination()
    {
        _lastDestination = _lastDestination % _destinationCount + 1;
        return _lastDestination;
    }
}

internal sealed class RandomStrategy : IDestinationSelectionStrategy
{
    private readonly int _destinationCount;
    private readonly Random _random;

    public RandomStrategy(int destinationCount, Random random)
    {
        if (destinationCount < 1)
            throw new ArgumentOutOfRangeException(nameof(destinationCount));
        _destinationCount = destinationCount;
        _random = random;
    }

    public int NextDestination() => _random.Next(_destinationCount) + 1;
}

internal enum LoadType { Tote, Carton }

internal sealed record Load(
    int Id,
    LoadType Type,
    IReadOnlyDictionary<string, int> SkuQuantities)
{
    public int SkuCount => SkuQuantities.Count;
    public int ItemCount => SkuQuantities.Values.Sum();
}

internal sealed record RoutingResult(
    Load Load, int SelectedDestination, int ReachedDestination);

internal static class LoadFactory
{
    public static List<Load> Create(int count, double totePercent, Random random)
    {
        if (count < 1 || totePercent < 0 || totePercent > 100)
            throw new ArgumentOutOfRangeException(nameof(count));

        // For a finite number of loads, use the closest whole-number type split.
        int toteCount = (int)Math.Round(
            count * totePercent / 100.0, MidpointRounding.AwayFromZero);
        var types = Enumerable.Repeat(LoadType.Tote, toteCount)
            .Concat(Enumerable.Repeat(LoadType.Carton, count - toteCount)).ToArray();

        // Shuffle types so they are not artificially clustered.
        for (int i = types.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (types[i], types[j]) = (types[j], types[i]);
        }

        var loads = new List<Load>(count);
        for (int i = 0; i < count; i++)
            loads.Add(CreateOne(i + 1, types[i], random));
        return loads;
    }

    private static Load CreateOne(int id, LoadType type, Random random)
    {
        if (type == LoadType.Carton)
        {
            string sku = $"SKU-{random.Next(1, 10_001):D5}";
            return new Load(id, type, new Dictionary<string, int>
            {
                [sku] = random.Next(1, 41) // 1..40 items, exactly one SKU
            });
        }

        int itemCount = random.Next(1, 21);                 // 1..20 items
        int skuCount = random.Next(1, Math.Min(10, itemCount) + 1);
        var skuQuantities = new Dictionary<string, int>();
        while (skuQuantities.Count < skuCount)
        {
            string sku = $"SKU-{random.Next(1, 10_001):D5}";
            skuQuantities.TryAdd(sku, 1); // Each chosen SKU starts with 1 item.
        }

        string[] skuNames = skuQuantities.Keys.ToArray();
        for (int i = skuCount; i < itemCount; i++)
            skuQuantities[skuNames[random.Next(skuNames.Length)]]++;

        return new Load(id, type, skuQuantities);
    }
}

internal static class ConveyorSimulator
{
    public static List<RoutingResult> Route(
        IReadOnlyList<Load> loads,
        IDestinationSelectionStrategy selectionStrategy,
        int consecutiveLoads,
        double failurePercent,
        Random random)
    {
        if (consecutiveLoads < 1)
            throw new ArgumentOutOfRangeException(nameof(consecutiveLoads));
        if (failurePercent < 0 || failurePercent > 100)
            throw new ArgumentOutOfRangeException(nameof(failurePercent));

        var results = new List<RoutingResult>(loads.Count);
        int selectedDestination = 0;
        for (int i = 0; i < loads.Count; i++)
        {
            // Select a new destination only at the start of each group.
            if (i % consecutiveLoads == 0)
                selectedDestination = selectionStrategy.NextDestination();

            // Each load independently may fail to divert and then goes to 0.
            bool failed = random.NextDouble() * 100.0 < failurePercent;
            int reachedDestination = failed ? 0 : selectedDestination;
            results.Add(new RoutingResult(loads[i], selectedDestination, reachedDestination));
        }
        return results;
    }
}

internal static class SelfTests
{
    public static void Run()
    {
        var roundRobin = new RoundRobinStrategy(3);
        int[] sequence = Enumerable.Range(0, 7)
            .Select(_ => roundRobin.NextDestination()).ToArray();
        Check(sequence.SequenceEqual(new[] { 1, 2, 3, 1, 2, 3, 1 }),
              "round-robin order");

        var random = new Random(42);
        List<Load> loads = LoadFactory.Create(7, 40, random);
        Check(loads.Count(l => l.Type == LoadType.Tote) == 3,
              "type percentages rounded to whole loads");
        Check(loads.Where(l => l.Type == LoadType.Tote).All(l =>
              l.SkuCount is >= 1 and <= 10 && l.ItemCount is >= 1 and <= 20),
              "tote limits");
        Check(loads.Where(l => l.Type == LoadType.Carton).All(l =>
              l.SkuCount == 1 && l.ItemCount is >= 1 and <= 40),
              "carton limits");

        var grouped = ConveyorSimulator.Route(loads, new RoundRobinStrategy(3),
            2, 0, new Random(123));
        Check(grouped.Select(r => r.ReachedDestination)
              .SequenceEqual(new[] { 1, 1, 2, 2, 3, 3, 1 }),
              "two consecutive loads per destination, zero failures");

        var failed = ConveyorSimulator.Route(loads, new RoundRobinStrategy(3),
            2, 100, new Random(123));
        Check(failed.All(r => r.ReachedDestination == 0 && r.SelectedDestination > 0),
              "failed diversions go to destination zero");

        var uniformRandom = new RandomStrategy(6, new Random(123));
        Check(Enumerable.Range(0, 1000).All(_ =>
              uniformRandom.NextDestination() is >= 1 and <= 6),
              "random strategy always selects a valid non-zero destination");

        Console.WriteLine("All 7 self-tests passed.");
    }

    private static void Check(bool success, string label)
    {
        if (!success)
            throw new InvalidOperationException("Failed: " + label);
    }
}
