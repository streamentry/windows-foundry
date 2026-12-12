using System.Globalization;

namespace __PASCAL__.Core;

public static class TextCounter
{
    public static int Count(string text) => new StringInfo(text).LengthInTextElements;
}
