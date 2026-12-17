using LocalDictation.Core;
using Xunit;

namespace LocalDictation.Tests;
public class LogicTests
{
    [Fact]
    public void PreservesPathsAndPromptAsSingleArguments()
    {
        var args=Transcription.Arguments(new("whisper-cli.exe","model with spaces.bin","audio with spaces.wav","vi","API and Kubernetes"),"output name");
        Assert.Equal("model with spaces.bin",args[1]);
        Assert.Equal("audio with spaces.wav",args[3]);
        Assert.Equal("output name",args[9]);
        Assert.Equal("API and Kubernetes",args[^1]);
        Assert.Equal("--prompt",args[^2]);
    }
    [Fact]
    public void RejectsArbitraryLanguageAndControlCharacters()
    {
        Assert.Throws<ArgumentException>(()=>Transcription.Arguments(new("a","b","c","--translate",""),"out"));
        Assert.Throws<ArgumentException>(()=>Transcription.Arguments(new("a","b","c","auto","bad\nprompt"),"out"));
    }
    [Fact]
    public void PromptIsSentWithoutDiacriticsBecauseWhisperCliReadsAnsiArguments()
    {
        var args=Transcription.Arguments(new("a","b","c","auto","Nguyễn Văn An, Phạm Quốc Bảo, Trần Thị Mai, Đà Nẵng, kubectl"),"out");
        Assert.Equal("Nguyen Van An, Pham Quoc Bao, Tran Thi Mai, Da Nang, kubectl",args[^1]);
        Assert.DoesNotContain("--prompt",Transcription.Arguments(new("a","b","c","auto","日本"),"out"));
    }
}
