using System.Globalization;

namespace TableCleaner.Core;

public static class TextCounter
{
    public static int Count(string text) => new StringInfo(text).LengthInTextElements;
}
