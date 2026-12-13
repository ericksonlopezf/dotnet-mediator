```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6973P-C 3.93GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.100
  [Host]    : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  .NET 10.0 : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  .NET 8.0  : .NET 8.0.34 (8.0.34, 8.0.3426.52217), X64 RyuJIT x86-64-v4
  .NET 9.0  : .NET 9.0.23 (9.0.23, 9.0.2326.52216), X64 RyuJIT x86-64-v4
  ShortRun  : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4


```
| Method                           | Job       | Runtime   | IterationCount | LaunchCount | WarmupCount | Mean        | Error      | StdDev    | Median      | Ratio  | RatioSD | Gen0   | Allocated | Alloc Ratio |
|--------------------------------- |---------- |---------- |--------------- |------------ |------------ |------------:|-----------:|----------:|------------:|-------:|--------:|-------:|----------:|------------:|
| DirectCall                       | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |   0.2849 ns |  0.0483 ns | 0.0707 ns |   0.2543 ns |   0.53 |    0.15 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  13.5026 ns |  0.1380 ns | 0.1152 ns |  13.4880 ns |  25.23 |    3.31 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |   9.1573 ns |  0.0402 ns | 0.0314 ns |   9.1476 ns |  17.11 |    2.24 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  24.5043 ns |  0.2644 ns | 0.2207 ns |  24.4937 ns |  45.79 |    6.01 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  81.4888 ns |  0.2224 ns | 0.1857 ns |  81.4244 ns | 152.27 |   19.94 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  25.6739 ns |  0.2202 ns | 0.1719 ns |  25.6629 ns |  47.98 |    6.29 | 0.0003 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  67.6890 ns |  1.3740 ns | 2.5468 ns |  66.9811 ns | 126.49 |   17.21 | 0.0014 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  89.9866 ns |  1.7879 ns | 1.9130 ns |  89.3416 ns | 168.15 |   22.29 | 0.0023 |     192 B |          NA |
| NestedSend                       | .NET 10.0 | .NET 10.0 | Default        | Default     | Default     |  42.4321 ns |  0.8925 ns | 1.5632 ns |  41.9721 ns |  79.29 |   10.77 | 0.0002 |      24 B |          NA |
| DirectCall                       | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |   0.5452 ns |  0.0628 ns | 0.0794 ns |   0.5212 ns |   1.02 |    0.20 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  17.5343 ns |  0.1674 ns | 0.1398 ns |  17.5948 ns |  32.77 |    4.30 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  15.8975 ns |  0.3587 ns | 0.4537 ns |  15.8311 ns |  29.71 |    3.98 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  35.8272 ns |  0.7305 ns | 1.2405 ns |  35.5946 ns |  66.95 |    9.06 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 166.0795 ns |  1.1003 ns | 0.8590 ns | 166.2393 ns | 310.35 |   40.68 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  35.6037 ns |  0.6857 ns | 0.6078 ns |  35.3673 ns |  66.53 |    8.78 | 0.0002 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  88.5652 ns |  1.7583 ns | 2.4068 ns |  88.8684 ns | 165.50 |   22.11 | 0.0014 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     | 107.7850 ns |  2.1855 ns | 2.6840 ns | 107.1603 ns | 201.41 |   26.82 | 0.0024 |     200 B |          NA |
| NestedSend                       | .NET 8.0  | .NET 8.0  | Default        | Default     | Default     |  52.5970 ns |  0.7300 ns | 0.6096 ns |  52.4735 ns |  98.29 |   12.92 | 0.0002 |      24 B |          NA |
| DirectCall                       | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |   0.3073 ns |  0.0594 ns | 0.0907 ns |   0.2615 ns |   0.57 |    0.18 |      - |         - |          NA |
| SendCommand_NoBehaviors          | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  14.2741 ns |  0.1354 ns | 0.1131 ns |  14.2676 ns |  26.67 |    3.50 |      - |         - |          NA |
| SendQuery_NoBehaviors            | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  11.1047 ns |  0.2739 ns | 0.5469 ns |  10.8976 ns |  20.75 |    2.90 |      - |         - |          NA |
| SendCommand_OneBehavior          | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  31.5064 ns |  0.6742 ns | 0.5977 ns |  31.3746 ns |  58.87 |    7.79 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 143.6553 ns |  2.9369 ns | 5.2959 ns | 141.6634 ns | 268.44 |   36.47 |      - |         - |          NA |
| PublishNotification_OneHandler   | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  35.3717 ns |  0.4050 ns | 0.3382 ns |  35.4039 ns |  66.10 |    8.68 | 0.0002 |      24 B |          NA |
| PublishNotification_FiveHandlers | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  81.5169 ns |  1.6614 ns | 2.3827 ns |  80.4022 ns | 152.33 |   20.41 | 0.0014 |     120 B |          NA |
| PublishNotification_Parallel     | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     | 102.8636 ns |  1.9945 ns | 1.7681 ns | 102.9233 ns | 192.22 |   25.37 | 0.0023 |     192 B |          NA |
| NestedSend                       | .NET 9.0  | .NET 9.0  | Default        | Default     | Default     |  45.4880 ns |  0.7175 ns | 0.6361 ns |  45.3942 ns |  85.00 |   11.19 | 0.0002 |      24 B |          NA |
| DirectCall                       | ShortRun  | .NET 10.0 | 3              | 1           | 3           |   0.1568 ns |  0.2439 ns | 0.0134 ns |   0.1590 ns |   0.29 |    0.04 |      - |         - |          NA |
| SendCommand_NoBehaviors          | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  13.4837 ns |  6.3220 ns | 0.3465 ns |  13.4730 ns |  25.20 |    3.36 |      - |         - |          NA |
| SendQuery_NoBehaviors            | ShortRun  | .NET 10.0 | 3              | 1           | 3           |   9.0283 ns |  7.0163 ns | 0.3846 ns |   8.8285 ns |  16.87 |    2.30 |      - |         - |          NA |
| SendCommand_OneBehavior          | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  29.0239 ns |  6.0339 ns | 0.3307 ns |  29.1148 ns |  54.24 |    7.16 |      - |         - |          NA |
| SendCommand_FiveBehaviors        | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  83.4112 ns |  8.9567 ns | 0.4909 ns |  83.3340 ns | 155.87 |   20.54 |      - |         - |          NA |
| PublishNotification_OneHandler   | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  26.9895 ns |  0.9669 ns | 0.0530 ns |  27.0150 ns |  50.43 |    6.64 | 0.0002 |      24 B |          NA |
| PublishNotification_FiveHandlers | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  66.3850 ns | 49.2533 ns | 2.6997 ns |  65.4340 ns | 124.05 |   16.86 | 0.0014 |     120 B |          NA |
| PublishNotification_Parallel     | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  89.9840 ns | 19.4107 ns | 1.0640 ns |  90.4713 ns | 168.15 |   22.21 | 0.0023 |     192 B |          NA |
| NestedSend                       | ShortRun  | .NET 10.0 | 3              | 1           | 3           |  44.0478 ns | 18.7179 ns | 1.0260 ns |  44.0635 ns |  82.31 |   10.96 | 0.0002 |      24 B |          NA |
