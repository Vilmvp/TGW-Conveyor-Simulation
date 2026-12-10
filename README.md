# Conveyor Lane Selection Simulator

C#/.NET console application for the TGW Logistics lane-selection exercise.

## Requirements

- .NET 10 SDK
- No external packages or services

## Run

From the directory containing `TGW.Conveyor.csproj`:

```powershell
dotnet run
```

To run the built-in checks:

```powershell
dotnet run -- --self-test
```

## Inputs

The application prompts for:

1. Number of regular destinations (`1` to `n`; destination `0` is reserved for unsuccessful diversions).
2. Lane-selection strategy: `1` for round robin or `2` for random.
3. Number of consecutive loads assigned the same destination.
4. Diversion failure probability, from `0` to `100` percent.
5. Total number of loads.
6. Tote percentage and carton percentage, which must add up to `100`.

## Behavior and assumptions

- The selection strategy chooses an **intended** destination in the range `1..n`. Destination `0` is never selected by a strategy.
- A new destination is selected once per group of consecutive loads. All loads in that group share the intended destination.
- Diversion failure is evaluated independently for each load. On failure, the **reached** destination is `0`; otherwise, it is the intended destination.
- Round robin advances once per group. Random selection gives every regular destination equal probability for each group.
- The requested tote/carton ratio is converted to whole load counts using nearest-integer rounding, and load types are shuffled. The actual achieved ratio is reported.
- A tote has 1–10 distinct SKUs and 1–20 items total. Each distinct SKU has at least one item, and quantities may exceed one.
- A carton has one SKU and 1–40 items.
- Routing percentages and tote/carton counts are based on **reached** destinations. Averages are calculated over totes or cartons respectively; if a type is absent, its average is shown as `N/A`.

## Code organization

All types are currently in `Program.cs`:

- `IDestinationSelectionStrategy`, `RoundRobinStrategy`, `RandomStrategy`: interchangeable lane-selection policies.
- `Load`, `LoadType`, `LoadFactory`: load types and SKU/item generation.
- `ConveyorSimulator`: grouping, selection and diversion outcome.
- `Program`: input validation, execution and reporting.
- `SelfTests`: seven checks covering the main behaviors.

## Example

Inputs (one per prompt):

```text
3
1
2
0
6
50
50
```

With these settings, the selected and reached destinations are both:

```text
1, 1, 2, 2, 3, 3
```

Each regular destination receives two loads (33.33% of the total); destination `0` receives none. Generated SKUs, item quantities and tote/carton order vary between runs.

## Validation

The built-in checks verify round-robin ordering, whole-load type allocation, tote/carton constraints, consecutive destination grouping, 100% diversion failure handling, and valid random destinations.

The application was also run manually using 60 loads with each selection strategy; destination totals and load-type distributions were checked against the configured inputs. The built-in checks passed on the development machine.
