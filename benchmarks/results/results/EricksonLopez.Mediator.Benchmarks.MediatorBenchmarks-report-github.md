```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 2.70GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.100
  [Host]    : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 8.0  : .NET 8.0.34 (8.0.34, 8.0.3426.52217), X64 RyuJIT x86-64-v3
  .NET 9.0  : .NET 9.0.23 (9.0.23, 9.0.2326.52216), X64 RyuJIT x86-64-v3
  ShortRun  : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3


```
| Method                           | Job       | Runtime   | IterationCount | LaunchCount | WarmupCount | Mean        | Error      | StdDev    | Ratio  | RatioSD | Gen0   | Allocated | Alloc Ratio |
|--------------------------------- |---------- |---------- |--------------- |------------ |------------ |------------:|-----------:|----------:|-------:|--------:|-------:|----------:|------------:|
| DirectCall                       | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |   0.6006 ns |  0.0198 ns | 0.0155 ns |   1.81 |    0.06 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  22.6660 ns |  0.1267 ns | 0.1058 ns |  68.39 |    1.25 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  17.6915 ns |  0.0619 ns | 0.0549 ns |  53.38 |    0.96 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  50.5391 ns |  0.2832 ns | 0.2510 ns | 152.49 |    2.79 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 175.4289 ns |  1.1466 ns | 1.0725 ns | 529.30 |    9.87 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  40.9414 ns |  0.2299 ns | 0.2038 ns | 123.53 |    2.26 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 199.4539 ns |  0.8668 ns | 0.7684 ns | 601.79 |   10.88 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     | 184.2252 ns |  0.7838 ns | 0.7332 ns | 555.84 |   10.06 | 0.0114 |     192 B |          NA |
| NestedSend                       | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  71.8395 ns |  0.8744 ns | 0.8179 ns | 216.75 |    4.52 | 0.0014 |      24 B |          NA |
| DirectCall                       | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |   0.3315 ns |  0.0078 ns | 0.0061 ns |   1.00 |    0.03 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  25.6514 ns |  0.0557 ns | 0.0521 ns |  77.39 |    1.38 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  24.7530 ns |  0.0481 ns | 0.0402 ns |  74.68 |    1.33 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  64.6656 ns |  0.7303 ns | 0.6831 ns | 195.11 |    3.99 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 253.9553 ns |  2.4833 ns | 2.3228 ns | 766.23 |   15.15 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  58.4485 ns |  0.1149 ns | 0.0897 ns | 176.35 |    3.13 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 223.3284 ns |  0.5634 ns | 0.5270 ns | 673.82 |   12.01 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 148.4153 ns |  0.4916 ns | 0.3838 ns | 447.80 |    8.00 | 0.0119 |     200 B |          NA |
| NestedSend                       | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  92.0972 ns |  0.3537 ns | 0.3135 ns | 277.87 |    5.00 | 0.0014 |      24 B |          NA |
| DirectCall                       | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |   0.6338 ns |  0.0225 ns | 0.0188 ns |   1.91 |    0.06 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  23.4033 ns |  0.2885 ns | 0.2698 ns |  70.61 |    1.48 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  18.0990 ns |  0.1470 ns | 0.1303 ns |  54.61 |    1.04 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  66.9768 ns |  0.4560 ns | 0.4042 ns | 202.08 |    3.76 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 230.8299 ns |  0.5628 ns | 0.5264 ns | 696.46 |   12.41 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  53.7109 ns |  0.3067 ns | 0.2869 ns | 162.06 |    2.99 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 219.1796 ns |  0.5588 ns | 0.5227 ns | 661.30 |   11.79 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 202.2453 ns |  1.9274 ns | 1.8029 ns | 610.21 |   12.01 | 0.0114 |     192 B |          NA |
| NestedSend                       | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  76.6385 ns |  0.2752 ns | 0.2149 ns | 231.23 |    4.14 | 0.0014 |      24 B |          NA |
| DirectCall                       | ShortRun  | .NET 10.0 | 3              | 1           | 3           |   0.2983 ns |  0.1200 ns | 0.0066 ns |   0.90 |    0.02 |      - |         - |          NA |
| SendCommand_NoBehaviors          | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  20.2903 ns |  0.3130 ns | 0.0172 ns |  61.22 |    1.10 |      - |         - |          NA |
| SendQuery_NoBehaviors            | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  15.6077 ns |  2.9184 ns | 0.1600 ns |  47.09 |    0.93 |      - |         - |          NA |
| SendCommand_OneBehavior          | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  51.0405 ns |  1.0097 ns | 0.0553 ns | 154.00 |    2.76 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 173.1691 ns |  7.1011 ns | 0.3892 ns | 522.48 |    9.39 |      - |         - |          NA |
| PublishNotification_OneHandler   | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  38.5973 ns |  3.1126 ns | 0.1706 ns | 116.45 |    2.13 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 201.2513 ns | 28.1394 ns | 1.5424 ns | 607.21 |   11.52 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | ShortRun  | .NET 10.0 | 3              | 1           | 3           | 184.3959 ns | 21.4187 ns | 1.1740 ns | 556.36 |   10.37 | 0.0114 |     192 B |          NA |
| NestedSend                       | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  71.4934 ns | 16.7636 ns | 0.9189 ns | 215.71 |    4.49 | 0.0014 |      24 B |          NA |
