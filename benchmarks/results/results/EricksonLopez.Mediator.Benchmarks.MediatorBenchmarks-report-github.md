```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.17GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 10.0.405
  [Host]    : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  .NET 10.0 : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  ShortRun  : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Runtime=.NET 10.0  

```
| Method                           | Job       | Toolchain | IterationCount | LaunchCount | WarmupCount | Mean          | Error         | StdDev     | Ratio    | RatioSD  | Gen0   | Allocated | Alloc Ratio |
|--------------------------------- |---------- |---------- |--------------- |------------ |------------ |--------------:|--------------:|-----------:|---------:|---------:|-------:|----------:|------------:|
| DirectCall                       | .NET 10.0 | net10.0   | Default        | Default     | Default     |     0.2245 ns |     0.0362 ns |  0.0338 ns |     1.02 |     0.22 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 10.0 | net10.0   | Default        | Default     | Default     |    27.0555 ns |     0.4146 ns |  0.3878 ns |   123.18 |    18.95 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 10.0 | net10.0   | Default        | Default     | Default     |    20.5342 ns |     0.3360 ns |  0.2978 ns |    93.49 |    14.38 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 10.0 | net10.0   | Default        | Default     | Default     |    36.9377 ns |     0.3722 ns |  0.3299 ns |   168.17 |    25.81 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 10.0 | net10.0   | Default        | Default     | Default     |    93.0277 ns |     1.4813 ns |  1.3856 ns |   423.54 |    65.17 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 10.0 | net10.0   | Default        | Default     | Default     |    27.9600 ns |     0.5409 ns |  0.5313 ns |   127.30 |    19.64 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 10.0 | net10.0   | Default        | Default     | Default     |    54.7148 ns |     0.7322 ns |  0.6491 ns |   249.11 |    38.27 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 10.0 | net10.0   | Default        | Default     | Default     | 1,488.5866 ns |    19.4832 ns | 18.2246 ns | 6,777.34 | 1,041.30 | 0.0973 |    1634 B |          NA |
| NestedSend                       | .NET 10.0 | net10.0   | Default        | Default     | Default     |    89.7628 ns |     0.4183 ns |  0.3708 ns |   408.68 |    62.63 | 0.0014 |      24 B |          NA |
|                                  |           |           |                |             |             |               |               |            |          |          |        |           |             |
| DirectCall                       | ShortRun  | Default   | 3              | 1           | 3           |     0.2226 ns |     0.5255 ns |  0.0288 ns |     1.01 |     0.16 |      - |         - |          NA |
| SendCommand_NoBehaviors          | ShortRun  | Default   | 3              | 1           | 3           |    30.2587 ns |     3.7020 ns |  0.2029 ns |   137.42 |    14.93 |      - |         - |          NA |
| SendQuery_NoBehaviors            | ShortRun  | Default   | 3              | 1           | 3           |    20.6698 ns |     5.1382 ns |  0.2816 ns |    93.87 |    10.25 |      - |         - |          NA |
| SendCommand_OneBehavior          | ShortRun  | Default   | 3              | 1           | 3           |    36.9169 ns |     6.8392 ns |  0.3749 ns |   167.65 |    18.25 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | ShortRun  | Default   | 3              | 1           | 3           |    99.2372 ns |    15.0748 ns |  0.8263 ns |   450.67 |    49.01 |      - |         - |          NA |
| PublishNotification_OneHandler   | ShortRun  | Default   | 3              | 1           | 3           |    26.2149 ns |    12.5767 ns |  0.6894 ns |   119.05 |    13.20 | 0.0014 |      24 B |          NA |
| PublishNotification_FiveHandlers | ShortRun  | Default   | 3              | 1           | 3           |    55.7758 ns |     3.7090 ns |  0.2033 ns |   253.30 |    27.49 | 0.0072 |     120 B |          NA |
| PublishNotification_Parallel     | ShortRun  | Default   | 3              | 1           | 3           | 1,556.6280 ns | 1,035.4053 ns | 56.7541 ns | 7,069.26 |   799.13 | 0.0973 |    1635 B |          NA |
| NestedSend                       | ShortRun  | Default   | 3              | 1           | 3           |    91.9226 ns |    14.8552 ns |  0.8143 ns |   417.46 |    45.41 | 0.0014 |      24 B |          NA |
