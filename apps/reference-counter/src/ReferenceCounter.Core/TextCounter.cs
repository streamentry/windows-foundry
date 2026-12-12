using System.Globalization;

namespace ReferenceCounter.Core;

public static class TextCounter
{
    public static int Count(string text) => new StringInfo(text).LengthInTextElements;
}
