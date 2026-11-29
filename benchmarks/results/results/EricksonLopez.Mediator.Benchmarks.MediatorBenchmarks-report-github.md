```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 2.69GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.100
  [Host]    : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 8.0  : .NET 8.0.34 (8.0.34, 8.0.3426.52217), X64 RyuJIT x86-64-v3
  .NET 9.0  : .NET 9.0.23 (9.0.23, 9.0.2326.52216), X64 RyuJIT x86-64-v3
  ShortRun  : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3


```
| Method                           | Job       | Runtime   | IterationCount | LaunchCount | WarmupCount | Mean        | Error      | StdDev    | Ratio     | RatioSD  | Gen0   | Allocated | Alloc Ratio |
|--------------------------------- |---------- |---------- |--------------- |------------ |------------ |------------:|-----------:|----------:|----------:|---------:|-------:|----------:|------------:|
| DirectCall                       | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |   0.6212 ns |  0.0272 ns | 0.0242 ns |     34.01 |    11.45 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  21.3813 ns |  0.0468 ns | 0.0365 ns |  1,170.68 |   391.69 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  15.4768 ns |  0.0978 ns | 0.0867 ns |    847.40 |   283.44 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  53.4774 ns |  0.2648 ns | 0.2348 ns |  2,928.03 |   979.32 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 180.5134 ns |  0.7273 ns | 0.6448 ns |  9,883.59 | 3,305.60 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  38.4049 ns |  0.2624 ns | 0.2326 ns |  2,102.77 |   703.36 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 203.2105 ns |  1.3042 ns | 1.2199 ns | 11,126.32 | 3,721.00 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 189.4478 ns |  1.3580 ns | 1.2703 ns | 10,372.77 | 3,469.13 | 0.0114 |     192 B |          NA |
| NestedSend                       | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  73.9208 ns |  0.6344 ns | 0.5624 ns |  4,047.36 | 1,353.94 | 0.0014 |      24 B |          NA |
| DirectCall                       | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |   0.0209 ns |  0.0098 ns | 0.0087 ns |      1.14 |     0.62 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  25.8962 ns |  0.1500 ns | 0.1330 ns |  1,417.88 |   474.25 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  24.9340 ns |  0.1601 ns | 0.1337 ns |  1,365.20 |   456.72 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  55.8351 ns |  0.1960 ns | 0.1637 ns |  3,057.12 | 1,022.65 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 256.3924 ns |  1.6477 ns | 1.4606 ns | 14,038.17 | 4,695.54 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  62.2858 ns |  0.4294 ns | 0.3585 ns |  3,410.32 | 1,140.92 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 225.8770 ns |  1.1450 ns | 1.0710 ns | 12,367.37 | 4,135.79 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 153.5470 ns |  1.5347 ns | 1.4355 ns |  8,407.11 | 2,812.28 | 0.0119 |     200 B |          NA |
| NestedSend                       | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  90.0996 ns |  0.7012 ns | 0.6216 ns |  4,933.20 | 1,650.19 | 0.0014 |      24 B |          NA |
| DirectCall                       | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |   0.6226 ns |  0.0048 ns | 0.0037 ns |     34.09 |    11.41 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  23.4564 ns |  0.2796 ns | 0.2479 ns |  1,284.30 |   429.74 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  18.2350 ns |  0.1424 ns | 0.1262 ns |    998.41 |   333.98 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  45.7831 ns |  0.6063 ns | 0.5671 ns |  2,506.75 |   838.80 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 234.8808 ns |  1.9144 ns | 1.6971 ns | 12,860.35 | 4,301.97 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  54.4020 ns |  0.3693 ns | 0.3274 ns |  2,978.66 |   996.33 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 216.3900 ns |  0.3788 ns | 0.3358 ns | 11,847.93 | 3,962.39 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 200.0956 ns |  0.6610 ns | 0.5860 ns | 10,955.77 | 3,664.12 | 0.0114 |     192 B |          NA |
| NestedSend                       | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  78.3279 ns |  0.4652 ns | 0.4124 ns |  4,288.66 | 1,434.46 | 0.0014 |      24 B |          NA |
| DirectCall                       | ShortRun  | .NET 10.0 | 3              | 1           | 3           |   0.3318 ns |  0.5441 ns | 0.0298 ns |     18.17 |     6.30 |      - |         - |          NA |
| SendCommand_NoBehaviors          | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  20.4181 ns |  1.1874 ns | 0.0651 ns |  1,117.94 |   377.46 |      - |         - |          NA |
| SendQuery_NoBehaviors            | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  15.5751 ns |  1.6053 ns | 0.0880 ns |    852.78 |   287.95 |      - |         - |          NA |
| SendCommand_OneBehavior          | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  50.4193 ns |  0.7133 ns | 0.0391 ns |  2,760.59 |   932.04 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 174.7843 ns | 12.2827 ns | 0.6733 ns |  9,569.90 | 3,231.18 |      - |         - |          NA |
| PublishNotification_OneHandler   | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  38.7598 ns |  4.0710 ns | 0.2231 ns |  2,122.20 |   716.58 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 201.7219 ns | 13.3524 ns | 0.7319 ns | 11,044.81 | 3,729.14 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 186.9652 ns | 20.1090 ns | 1.1022 ns | 10,236.84 | 3,456.59 | 0.0114 |     192 B |          NA |
| NestedSend                       | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  69.8687 ns |  9.4201 ns | 0.5163 ns |  3,825.50 | 1,291.81 | 0.0014 |      24 B |          NA |
