namespace FastBip.Services;

/// <summary>
/// Each store employee gets a fixed block of 30 order numbers. The first
/// employee gets 21–50, the second 51–80, and so on. Numbers 1–20 stay free
/// for physical Bippers.
/// </summary>
public static class OrderRanges
{
    public const int FirstStart = 21;
    public const int BlockSize = 30;

    /// <summary>The Pro plan allows 50 employees per workspace.</summary>
    public const int MaxBlocks = 50;

    public const int LastEnd = FirstStart + BlockSize * MaxBlocks - 1;

    public static int EndFor(int start) => start + BlockSize - 1;

    /// <summary>Next unused block start, or null when every block is in use.</summary>
    public static int? NextFreeStart(IEnumerable<int> usedStarts)
    {
        var used = usedStarts.Where(start => start > 0).ToHashSet();

        for (var index = 0; index < MaxBlocks; index++)
        {
            var start = FirstStart + index * BlockSize;
            if (!used.Contains(start))
                return start;
        }

        return null;
    }
}
