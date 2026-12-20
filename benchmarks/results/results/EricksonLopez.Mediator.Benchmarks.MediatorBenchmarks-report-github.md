```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 3.06GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]    : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  .NET 8.0  : .NET 8.0.34 (8.0.34, 8.0.3426.52217), X64 RyuJIT x86-64-v3
  .NET 9.0  : .NET 9.0.23 (9.0.23, 9.0.2326.52216), X64 RyuJIT x86-64-v3
  ShortRun  : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3


```
| Method                           | Job       | Runtime   | IterationCount | LaunchCount | WarmupCount | Mean        | Error      | StdDev    | Ratio  | RatioSD | Gen0   | Allocated | Alloc Ratio |
|--------------------------------- |---------- |---------- |--------------- |------------ |------------ |------------:|-----------:|----------:|-------:|--------:|-------:|----------:|------------:|
| DirectCall                       | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |   0.5876 ns |  0.0062 ns | 0.0052 ns |   2.23 |    0.04 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  21.2667 ns |  0.2445 ns | 0.2287 ns |  80.74 |    1.49 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  15.6985 ns |  0.0407 ns | 0.0340 ns |  59.60 |    0.92 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  51.4934 ns |  0.1346 ns | 0.1193 ns | 195.51 |    3.02 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 173.3522 ns |  0.6413 ns | 0.5998 ns | 658.18 |   10.31 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  37.1722 ns |  0.2705 ns | 0.2398 ns | 141.13 |    2.33 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 193.1656 ns |  0.7779 ns | 0.6496 ns | 733.40 |   11.47 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 178.9051 ns |  0.9394 ns | 0.8328 ns | 679.26 |   10.83 | 0.0114 |     192 B |          NA |
| NestedSend                       | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  66.9347 ns |  0.4112 ns | 0.3645 ns | 254.13 |    4.11 | 0.0014 |      24 B |          NA |
| DirectCall                       | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |   0.2634 ns |  0.0051 ns | 0.0042 ns |   1.00 |    0.02 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  25.7716 ns |  0.2664 ns | 0.2492 ns |  97.85 |    1.76 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  25.0394 ns |  0.1062 ns | 0.0887 ns |  95.07 |    1.49 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  59.5228 ns |  1.1773 ns | 1.1012 ns | 225.99 |    5.33 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 256.8276 ns |  1.4137 ns | 1.3223 ns | 975.11 |   15.69 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  57.5512 ns |  0.3749 ns | 0.3131 ns | 218.51 |    3.53 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 221.3699 ns |  0.5964 ns | 0.4980 ns | 840.49 |   12.99 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 151.8942 ns |  1.5031 ns | 1.3325 ns | 576.70 |   10.09 | 0.0119 |     200 B |          NA |
| NestedSend                       | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  94.4752 ns |  0.7492 ns | 0.7008 ns | 358.70 |    6.06 | 0.0014 |      24 B |          NA |
| DirectCall                       | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |   0.6361 ns |  0.0378 ns | 0.0354 ns |   2.42 |    0.14 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  23.5384 ns |  0.1010 ns | 0.0945 ns |  89.37 |    1.41 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  18.0321 ns |  0.0503 ns | 0.0393 ns |  68.46 |    1.06 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  45.0153 ns |  0.0722 ns | 0.0564 ns | 170.91 |    2.62 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 236.1230 ns |  0.7186 ns | 0.6370 ns | 896.50 |   13.92 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  54.2434 ns |  0.4268 ns | 0.3783 ns | 205.95 |    3.44 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 213.2238 ns |  0.4847 ns | 0.4297 ns | 809.56 |   12.49 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 195.7083 ns |  0.6049 ns | 0.5362 ns | 743.06 |   11.54 | 0.0114 |     192 B |          NA |
| NestedSend                       | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  75.9164 ns |  0.2694 ns | 0.2249 ns | 288.24 |    4.49 | 0.0014 |      24 B |          NA |
| DirectCall                       | ShortRun  | .NET 10.0 | 3              | 1           | 3           |   0.4533 ns |  2.0826 ns | 0.1142 ns |   1.72 |    0.36 |      - |         - |          NA |
| SendCommand_NoBehaviors          | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  20.4626 ns |  1.1118 ns | 0.0609 ns |  77.69 |    1.22 |      - |         - |          NA |
| SendQuery_NoBehaviors            | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  15.5781 ns |  1.7993 ns | 0.0986 ns |  59.15 |    0.97 |      - |         - |          NA |
| SendCommand_OneBehavior          | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  49.8714 ns |  5.1787 ns | 0.2839 ns | 189.35 |    3.06 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 176.2488 ns |  1.3276 ns | 0.0728 ns | 669.17 |   10.35 |      - |         - |          NA |
| PublishNotification_OneHandler   | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  39.3462 ns |  8.0355 ns | 0.4405 ns | 149.39 |    2.69 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 193.3809 ns | 17.9669 ns | 0.9848 ns | 734.22 |   11.76 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 180.2786 ns |  5.7139 ns | 0.3132 ns | 684.47 |   10.63 | 0.0114 |     192 B |          NA |
| NestedSend                       | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  69.9201 ns |  8.6802 ns | 0.4758 ns | 265.47 |    4.37 | 0.0014 |      24 B |          NA |
