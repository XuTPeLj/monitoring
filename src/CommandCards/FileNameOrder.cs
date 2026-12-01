namespace CommandCards;

internal static class FileNameOrder
{
    public static int Compare(string? left, string? right)
    {
        var a = left ?? "";
        var b = right ?? "";
        var ia = 0;
        var ib = 0;
        while (ia < a.Length && ib < b.Length)
        {
            if (char.IsDigit(a[ia]) && char.IsDigit(b[ib]))
            {
                var cmp = CompareDigits(a, ref ia, b, ref ib);
                if (cmp != 0)
                    return cmp;

                continue;
            }

            var cmpChar = string.Compare(a, ia, b, ib, 1, StringComparison.OrdinalIgnoreCase);
            if (cmpChar != 0)
                return cmpChar;

            ia++;
            ib++;
        }

        return (a.Length - ia).CompareTo(b.Length - ib);
    }

    private static int CompareDigits(string left, ref int leftIndex, string right, ref int rightIndex)
    {
        var leftStart = leftIndex;
        var rightStart = rightIndex;
        while (leftIndex < left.Length && char.IsDigit(left[leftIndex]))
            leftIndex++;
        while (rightIndex < right.Length && char.IsDigit(right[rightIndex]))
            rightIndex++;

        var leftDigits = left.AsSpan(leftStart, leftIndex - leftStart).TrimStart('0');
        var rightDigits = right.AsSpan(rightStart, rightIndex - rightStart).TrimStart('0');
        if (leftDigits.IsEmpty)
            leftDigits = "0".AsSpan();
        if (rightDigits.IsEmpty)
            rightDigits = "0".AsSpan();

        var cmp = leftDigits.Length.CompareTo(rightDigits.Length);
        if (cmp != 0)
            return cmp;

        cmp = leftDigits.CompareTo(rightDigits, StringComparison.Ordinal);
        if (cmp != 0)
            return cmp;

        return (leftIndex - leftStart).CompareTo(rightIndex - rightStart);
    }
}
